using System.Globalization;
using System.Text;
using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Schedule;

public sealed record ScheduleExport(byte[] Content, string FileName, string ContentType);

public interface IScheduleTransferService
{
    /// <summary>
    /// Excel (.xlsx) və ya CSV faylını oxuyur. <paramref name="apply"/> false-dursa yalnız yoxlayır; true-dursa
    /// və xəta yoxdursa dərsləri bir tranzaksiyada yazır. Xəta olan faylın heç bir sətri yazılmır.
    /// </summary>
    Task<ServiceResult<ScheduleImportResultDto>> ImportAsync(Stream content, string? fileName, ImportMode mode, bool apply, CancellationToken ct = default);

    /// <summary>Cədvəl idxal faylının formatında: ixrac edilən faylı düzəldib geri yükləmək olur.</summary>
    Task<ScheduleExport> ExportAsync(int? groupId, bool csv, CancellationToken ct = default);

    Task<ServiceResult<CopyScheduleResultDto>> CopyAsync(CopyScheduleRequest request, CancellationToken ct = default);
}

public class ScheduleTransferService : IScheduleTransferService
{
    public const long MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxRows = 5000;
    private const int MaxReportedErrors = 100;

    private static readonly CultureInfo Az = CultureInfo.GetCultureInfo("az-Latn-AZ");

    private enum Column { Group, Day, Pair, Start, End, Subject, Type, Week, Teacher, TeacherEmail, Room, Faculty, Course }

    /// <summary>Sütun başlıqları (idxalda başlıq normallaşdırılıb bunlarla tutuşdurulur, ixracda bu sıra ilə yazılır).</summary>
    private static readonly (Column Column, string Header, string[] Aliases)[] Columns =
    {
        (Column.Group, "Qrup", new[] { "qrup", "qrupkodu", "group" }),
        (Column.Day, "Gün", new[] { "gün", "gun", "həftəgünü", "day" }),
        (Column.Pair, "Para", new[] { "para", "paranömrəsi", "pair" }),
        (Column.Start, "Başlayır", new[] { "başlayır", "baslayir", "başlama", "başlanğıc", "start" }),
        (Column.End, "Bitir", new[] { "bitir", "bitmə", "son", "end" }),
        (Column.Subject, "Fənn", new[] { "fənn", "fenn", "fənninadı", "subject" }),
        (Column.Type, "Növ", new[] { "növ", "nov", "dərsinnövü", "type" }),
        (Column.Week, "Həftə", new[] { "həftə", "hefte", "week" }),
        (Column.Teacher, "Müəllim", new[] { "müəllim", "muellim", "teacher" }),
        (Column.TeacherEmail, "Müəllim e-poçtu", new[] { "müəllimepoçtu", "muellimepoctu", "müəllimemail", "teacheremail" }),
        (Column.Room, "Otaq", new[] { "otaq", "auditoriya", "room" }),
        (Column.Faculty, "Fakültə", new[] { "fakültə", "fakulte", "faculty" }),
        (Column.Course, "Kurs", new[] { "kurs", "course" })
    };

    private static readonly Dictionary<string, int> DayWords = new(StringComparer.Ordinal)
    {
        ["bazar ertəsi"] = 1, ["be"] = 1,
        ["çərşənbə axşamı"] = 2, ["ça"] = 2,
        ["çərşənbə"] = 3, ["ç"] = 3,
        ["cümə axşamı"] = 4, ["ca"] = 4,
        ["cümə"] = 5, ["c"] = 5,
        ["şənbə"] = 6, ["ş"] = 6
    };

    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public ScheduleTransferService(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    // --- İdxal --------------------------------------------------------------

    /// <remarks>Faylda yaradılacaq qrupun <see cref="GroupId"/>-si mənfidir — tətbiq zamanı həqiqi id ilə əvəz olunur.</remarks>
    private sealed record Draft(int Row, int GroupId, string GroupCode, int Day, int Pair, TimeOnly Start, TimeOnly End,
        string Subject, LessonType Type, WeekType Week, string? Teacher, Guid? TeacherId, string? Room)
    {
        public LessonConflicts.Slot ToSlot() =>
            new(null, GroupId, GroupCode, Day, Start, End, Week, Subject, Teacher, TeacherId, Room);
    }

    /// <summary>Portalda olmayan qrup: fayldakı «Fakültə» və «Kurs» sütunlarından yaradılır.</summary>
    private sealed record NewGroup(string Code, int TempId, int FacultyId, int Course, int Row);

    /// <summary>
    /// Qrup kodunun müqayisə açarı: «it-26-1», «IT-26-1» və «İT-26-1» eyni qrupdur — əl ilə yazılan faylda kiçik «i»
    /// ikinci (nöqtəsiz «I»-li) qrup yaratmasın.
    /// </summary>
    private static string GroupKey(string code) => code.Trim().ToUpperInvariant().Replace('İ', 'I');

    public async Task<ServiceResult<ScheduleImportResultDto>> ImportAsync(Stream content, string? fileName, ImportMode mode, bool apply, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(mode))
            return ServiceResult<ScheduleImportResultDto>.Invalid("İdxal rejimi düzgün deyil.");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length == 0)
            return ServiceResult<ScheduleImportResultDto>.Invalid("Fayl boşdur.");
        if (buffer.Length > MaxFileBytes)
            return ServiceResult<ScheduleImportResultDto>.Invalid("Fayl 2 MB-dan böyük ola bilməz.");

        var read = ReadTable(buffer.ToArray(), fileName);
        if (read.Error is not null)
            return ServiceResult<ScheduleImportResultDto>.Invalid(read.Error);

        var result = new ScheduleImportResultDto();
        var (header, rows) = (read.Header!, read.Rows!);

        var map = MapHeader(header);
        var missing = new[] { Column.Group, Column.Day, Column.Pair, Column.Subject }.Where(c => !map.ContainsKey(c)).ToList();
        if (missing.Count > 0)
        {
            var names = string.Join(", ", missing.Select(c => $"«{Columns.First(x => x.Column == c).Header}»"));
            return ServiceResult<ScheduleImportResultDto>.Invalid($"Faylda {names} sütunu tapılmadı. Nümunə üçün cədvəli ixrac edin — başlıqlar oradakı kimi olmalıdır.");
        }

        if (rows.Count > MaxRows)
            return ServiceResult<ScheduleImportResultDto>.Invalid($"Faylda ən çox {MaxRows} sətir ola bilər.");

        var groups = (await _db.Groups.AsNoTracking().Select(g => new { g.Id, g.Code }).ToListAsync(ct))
            .GroupBy(g => GroupKey(g.Code))
            .ToDictionary(g => g.Key, g => (g.First().Id, g.First().Code));
        var faculties = await _db.Faculties.AsNoTracking().Select(f => new FacultyName(f.Id, f.Name)).ToListAsync(ct);
        var newGroups = new Dictionary<string, NewGroup>(StringComparer.Ordinal);
        var teachers = (await (
                from user in _db.Users
                join userRole in _db.UserRoles on user.Id equals userRole.UserId
                join role in _db.Roles on userRole.RoleId equals role.Id
                where role.Name == Roles.Teacher && user.Email != null
                select new { user.Id, user.Email, user.FullName }).ToListAsync(ct))
            .ToDictionary(t => t.Email!.ToLowerInvariant(), t => (t.Id, t.FullName));

        var drafts = new List<Draft>();
        foreach (var (rowNumber, cells) in rows)
        {
            string Cell(Column column) => map.TryGetValue(column, out var index) && index < cells.Length ? cells[index].Trim() : string.Empty;

            if (cells.All(string.IsNullOrWhiteSpace))
                continue;

            result.Rows++;
            var errors = new List<string>();

            // Yeni qrupun kodu Azərbaycan əlifbası ilə böyüdülür («it» → «İT»); mövcud qrupun kodu bazadakı kimi qalır.
            var code = Cell(Column.Group).ToUpper(Az);
            var groupId = 0;
            if (code.Length == 0)
                errors.Add("qrup yazılmayıb");
            else if (code.Length > 30)
                errors.Add("qrup kodu 30 simvoldan uzundur");
            else if (groups.TryGetValue(GroupKey(code), out var known))
                (groupId, code) = known;
            else
                groupId = ResolveNewGroup(code, Cell(Column.Faculty), Cell(Column.Course), rowNumber, faculties, newGroups, errors);

            var day = ParseDay(Cell(Column.Day));
            if (day is null)
                errors.Add($"gün tanınmadı: «{Cell(Column.Day)}» (1–6 və ya «Bazar ertəsi» … «Şənbə»)");

            var pair = ParsePair(Cell(Column.Pair));
            if (pair is null)
                errors.Add($"para 1–{SemesterCalendar.Bells.Length} olmalıdır: «{Cell(Column.Pair)}»");

            var subject = Cell(Column.Subject);
            if (subject.Length == 0)
                errors.Add("fənn yazılmayıb");
            else if (subject.Length > 150)
                errors.Add("fənnin adı 150 simvoldan uzundur");

            var type = ParseType(Cell(Column.Type));
            if (type is null)
                errors.Add($"növ tanınmadı: «{Cell(Column.Type)}» (Mühazirə / Məşğələ / Laboratoriya)");

            var week = ParseWeek(Cell(Column.Week));
            if (week is null)
                errors.Add($"həftə tanınmadı: «{Cell(Column.Week)}» (Hər həftə / Üst / Alt)");

            TimeOnly start = default, end = default;
            if (pair is { } p)
            {
                var bell = SemesterCalendar.BellFor(p);
                var startText = Cell(Column.Start);
                var endText = Cell(Column.End);
                var parsedStart = startText.Length == 0 ? bell.Start : ParseTime(startText);
                var parsedEnd = endText.Length == 0 ? (startText.Length == 0 ? bell.End : parsedStart?.AddMinutes(80)) : ParseTime(endText);

                if (parsedStart is null)
                    errors.Add($"başlama vaxtı tanınmadı: «{startText}» (məs. 08:30)");
                if (parsedEnd is null && endText.Length > 0)
                    errors.Add($"bitmə vaxtı tanınmadı: «{endText}»");
                if (parsedStart is { } s && parsedEnd is { } e)
                {
                    if (e <= s)
                        errors.Add("bitmə vaxtı başlamadan sonra olmalıdır");
                    (start, end) = (s, e);
                }
            }

            Guid? teacherId = null;
            var teacher = Cell(Column.Teacher);
            var teacherEmail = Cell(Column.TeacherEmail).ToLowerInvariant();
            if (teacherEmail.Length > 0)
            {
                if (teachers.TryGetValue(teacherEmail, out var account))
                {
                    teacherId = account.Id;
                    if (teacher.Length == 0)
                        teacher = account.FullName;
                }
                else
                {
                    errors.Add($"«{teacherEmail}» e-poçtlu müəllim hesabı yoxdur (hesabı «Müəllimlər» bölməsində yaradın)");
                }
            }
            if (teacher.Length > 120)
                errors.Add("müəllim adı 120 simvoldan uzundur");

            var room = Cell(Column.Room);
            if (room.Length > 60)
                errors.Add("otaq 60 simvoldan uzundur");

            if (errors.Count > 0)
            {
                AddError(result, rowNumber, string.Join("; ", errors));
                continue;
            }

            drafts.Add(new Draft(rowNumber, groupId, code, day!.Value, pair!.Value, start, end, subject, type!.Value, week!.Value,
                teacher.Length == 0 ? null : teacher, teacherId, room.Length == 0 ? null : room));
        }

        if (result.Rows == 0)
            return ServiceResult<ScheduleImportResultDto>.Invalid("Faylda dərs sətri yoxdur.");

        var groupIds = drafts.Select(d => d.GroupId).Distinct().ToList();
        result.Groups = drafts.Select(d => d.GroupCode).Distinct().OrderBy(c => c, StringComparer.Ordinal).ToList();
        result.NewGroups = newGroups.Values.Select(g => g.Code).OrderBy(c => c, StringComparer.Ordinal).ToList();

        // Otaq və müəllim: başqa qrupların bazadakı dərsləri («əvəz et» rejimində fayldakı qrupların köhnə dərsləri sayılmır).
        var others = (await ScheduleService.SlotsAsync(
                mode == ImportMode.ReplaceGroups ? _db.Lessons.Where(l => !groupIds.Contains(l.GroupId)) : _db.Lessons, ct))
            .ToLookup(s => s.Day);
        var placedSlots = new List<(Draft Draft, LessonConflicts.Slot Slot)>();

        // Toqquşmalar: fayl daxilində, «əlavə et» rejimində isə bazadakı dərslərlə də.
        var existing = mode == ImportMode.Merge
            ? await _db.Lessons.AsNoTracking()
                .Where(l => groupIds.Contains(l.GroupId))
                .Select(l => new { l.GroupId, l.DayOfWeek, l.PairNumber, l.WeekType, l.Subject })
                .ToListAsync(ct)
            : new();

        var placed = new List<Draft>();
        foreach (var draft in drafts)
        {
            var inFile = placed.FirstOrDefault(o => o.GroupId == draft.GroupId && o.Day == draft.Day && o.Pair == draft.Pair && Overlaps(o.Week, draft.Week));
            if (inFile is not null)
            {
                AddError(result, draft.Row, $"{draft.GroupCode}: bu para faylın {inFile.Row}-ci sətrindəki «{inFile.Subject}» ilə toqquşur");
                continue;
            }

            var inDb = existing.FirstOrDefault(o => o.GroupId == draft.GroupId && o.DayOfWeek == draft.Day && o.PairNumber == draft.Pair && Overlaps(o.WeekType, draft.Week));
            if (inDb is not null)
            {
                AddError(result, draft.Row, $"{draft.GroupCode}: bu parada artıq «{inDb.Subject}» var (qrupun cədvəlini tam əvəz etmək üçün «əvəz et» rejimini seçin)");
                continue;
            }

            var slot = draft.ToSlot();
            if (LessonConflicts.Find(slot, others[draft.Day]) is { } busy)
            {
                AddError(result, draft.Row, $"{draft.GroupCode}: {busy.Message}");
                continue;
            }

            var sibling = placedSlots
                .Where(p => p.Slot.Day == draft.Day)
                .Select(p => (p.Draft, Conflict: LessonConflicts.Check(slot, p.Slot)))
                .FirstOrDefault(p => p.Conflict is not null);
            if (sibling.Conflict is not null)
            {
                AddError(result, draft.Row, $"{draft.GroupCode}: {sibling.Conflict.Message} (faylda {sibling.Draft.Row}. sətir)");
                continue;
            }

            placed.Add(draft);
            placedSlots.Add((draft, slot));
        }

        result.Created = placed.Count;
        result.Removed = mode == ImportMode.ReplaceGroups
            ? await _db.Lessons.CountAsync(l => groupIds.Contains(l.GroupId), ct)
            : 0;

        if (!apply || result.Errors.Count > 0)
            return ServiceResult<ScheduleImportResultDto>.Ok(result);

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        if (mode == ImportMode.ReplaceGroups)
            await _db.Lessons.Where(l => groupIds.Contains(l.GroupId)).ExecuteDeleteAsync(ct);

        // Əvvəlcə yeni qruplar — dərslər onların həqiqi id-sinə bağlanır.
        var createdGroups = newGroups.ToDictionary(g => g.Value.TempId, g => new StudyGroup
        {
            Code = g.Value.Code,
            Course = g.Value.Course,
            FacultyId = g.Value.FacultyId
        });
        if (createdGroups.Count > 0)
        {
            _db.Groups.AddRange(createdGroups.Values);
            await _db.SaveChangesAsync(ct);
        }

        var now = DateTime.UtcNow;
        _db.Lessons.AddRange(placed.Select(d => new Lesson
        {
            GroupId = d.GroupId > 0 ? d.GroupId : createdGroups[d.GroupId].Id,
            DayOfWeek = d.Day,
            PairNumber = d.Pair,
            StartTime = d.Start,
            EndTime = d.End,
            Subject = d.Subject,
            LessonType = d.Type,
            WeekType = d.Week,
            Teacher = d.Teacher,
            TeacherId = d.TeacherId,
            Room = d.Room,
            CreatedAt = now
        }));
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        result.Applied = true;
        await _audit.LogAsync(AuditActions.ScheduleImported, "Lesson", null,
            $"{result.Created} dərs · {result.Groups.Count} qrup ({string.Join(", ", result.Groups.Take(10))}{(result.Groups.Count > 10 ? ", …" : string.Empty)})" +
            (result.NewGroups.Count > 0 ? $" · {result.NewGroups.Count} yeni qrup yaradıldı" : string.Empty) +
            (mode == ImportMode.ReplaceGroups ? $" · əvəz edildi, {result.Removed} köhnə dərs silindi" : " · əlavə edildi"), ct);

        return ServiceResult<ScheduleImportResultDto>.Ok(result);
    }

    private static void AddError(ScheduleImportResultDto result, int row, string message)
    {
        if (result.Errors.Count < MaxReportedErrors)
            result.Errors.Add(new ImportErrorDto { Row = row, Message = message });
    }

    private static bool Overlaps(WeekType a, WeekType b) => a == WeekType.Both || b == WeekType.Both || a == b;

    private sealed record FacultyName(int Id, string Name);

    /// <summary>
    /// Portalda olmayan qrup kodu: «Fakültə» və «Kurs» doludursa, qrup idxalla yaradılır (mənfi müvəqqəti id qaytarılır).
    /// Eyni yeni qrup faylın bir neçə sətrində ola bilər — fakültə və kurs hər yerdə eyni olmalıdır.
    /// </summary>
    private static int ResolveNewGroup(string code, string facultyText, string courseText, int row,
        List<FacultyName> faculties, Dictionary<string, NewGroup> newGroups, List<string> errors)
    {
        var key = GroupKey(code);
        if (facultyText.Length == 0 && newGroups.TryGetValue(key, out var known))
            return known.TempId;

        if (facultyText.Length == 0)
        {
            errors.Add($"«{code}» qrupu tapılmadı (yeni qrup yaratmaq üçün «Fakültə» və «Kurs» sütunlarını doldurun)");
            return 0;
        }

        var faculty = MatchFaculty(faculties, facultyText);
        var course = ParseCourse(courseText);
        if (faculty is null)
            errors.Add($"«{facultyText}» fakültəsi tapılmadı (fakültəni əvvəlcə «Qruplar» bölməsində yaradın)");
        if (course is null)
            errors.Add($"yeni «{code}» qrupu üçün kurs 1–6 olmalıdır: «{courseText}»");
        if (faculty is null || course is null)
            return 0;

        if (newGroups.TryGetValue(key, out var pending))
        {
            if (pending.FacultyId != faculty.Id || pending.Course != course)
            {
                errors.Add($"«{code}» qrupu faylın {pending.Row}. sətrində başqa fakültə və ya kursla yazılıb");
                return 0;
            }
            return pending.TempId;
        }

        var group = new NewGroup(code, -(newGroups.Count + 1), faculty.Id, course.Value, row);
        newGroups[key] = group;
        return group.TempId;
    }

    /// <summary>«Memarlıq fakültəsi», «memarlıq» və «Memarliq» eyni fakültədir.</summary>
    private static FacultyName? MatchFaculty(List<FacultyName> faculties, string text)
    {
        static string Key(string value)
        {
            var key = Fold(LessonConflicts.Normalize(value));
            return key.EndsWith(" fakultesi", StringComparison.Ordinal) ? key[..^" fakultesi".Length] : key;
        }

        var wanted = Key(text);
        return faculties.FirstOrDefault(f => Key(f.Name) == wanted);
    }

    private static int? ParseCourse(string text)
    {
        var digits = new string(text.Trim().TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var course) && course is >= 1 and <= 6
            ? course
            : null;
    }

    private sealed record Table(string[]? Header, List<(int Row, string[] Cells)>? Rows, string? Error);

    private static Table ReadTable(byte[] bytes, string? fileName)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        var isZip = bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04;
        var isOldExcel = bytes.Length > 8 && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0;

        if (isOldExcel || extension == ".xls")
            return new Table(null, null, "Köhnə .xls formatı dəstəklənmir — Excel-də faylı .xlsx kimi saxlayın.");

        return isZip || extension == ".xlsx" ? ReadExcel(bytes) : ReadCsv(bytes);
    }

    private static Table ReadExcel(byte[] bytes)
    {
        try
        {
            using var workbook = new XLWorkbook(new MemoryStream(bytes));
            var sheet = workbook.Worksheets.FirstOrDefault(s => string.Equals(s.Name, "Cədvəl", StringComparison.OrdinalIgnoreCase))
                        ?? workbook.Worksheets.First();
            var used = sheet.RangeUsed();
            if (used is null)
                return new Table(null, null, "Excel faylının birinci vərəqi boşdur.");

            var firstRow = used.FirstRow().RowNumber();
            var lastRow = used.LastRow().RowNumber();
            var width = used.LastColumn().ColumnNumber();

            string[] ReadRow(int row) => Enumerable.Range(1, width).Select(col => CellText(sheet.Cell(row, col))).ToArray();

            var rows = new List<(int, string[])>();
            for (var row = firstRow + 1; row <= lastRow; row++)
                rows.Add((row, ReadRow(row)));

            return new Table(ReadRow(firstRow), rows, null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new Table(null, null, "Excel faylı oxunmadı — fayl zədələnib və ya .xlsx deyil.");
        }
    }

    /// <summary>Excel vaxtı rəqəm (günün hissəsi), tarix və ya müddət kimi saxlaya bilər — hamısı «08:30» olur.</summary>
    private static string CellText(IXLCell cell)
    {
        var value = cell.Value;
        if (value.IsBlank)
            return string.Empty;
        if (value.IsText)
            return value.GetText();
        if (value.IsNumber)
        {
            var number = value.GetNumber();
            return number is > 0 and < 1
                ? TimeOnly.FromTimeSpan(TimeSpan.FromDays(number)).ToString("HH:mm", CultureInfo.InvariantCulture)
                : number.ToString(CultureInfo.InvariantCulture);
        }
        if (value.IsDateTime)
            return value.GetDateTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        if (value.IsTimeSpan)
            return TimeOnly.FromTimeSpan(value.GetTimeSpan()).ToString("HH:mm", CultureInfo.InvariantCulture);
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static Table ReadCsv(byte[] bytes)
    {
        string text;
        try
        {
            var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, start, bytes.Length - start);
        }
        catch (DecoderFallbackException)
        {
            return new Table(null, null, "CSV faylı UTF-8 kodlaşdırmasında deyil (ə, ş, ç hərfləri itir). Excel-də «CSV UTF-8» kimi saxlayın və ya .xlsx yükləyin.");
        }

        var lines = SplitCsv(text);
        var headerIndex = lines.FindIndex(l => l.Cells.Any(c => !string.IsNullOrWhiteSpace(c)));
        if (headerIndex < 0)
            return new Table(null, null, "CSV faylı boşdur.");

        return new Table(lines[headerIndex].Cells, lines.Skip(headerIndex + 1).ToList(), null);
    }

    /// <summary>RFC 4180 CSV; ayırıcı başlıq sətrindən seçilir (Azərbaycan Excel-i «;» yazır).</summary>
    private static List<(int Row, string[] Cells)> SplitCsv(string text)
    {
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = new[] { ';', ',', '\t' }.OrderByDescending(d => firstLine.Count(c => c == d)).First();

        var rows = new List<(int, string[])>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var inQuotes = false;
        var row = 1;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (ch == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    cell.Append(ch);
                }
                continue;
            }

            if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == delimiter)
            {
                cells.Add(cell.ToString());
                cell.Clear();
            }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
                cells.Add(cell.ToString());
                cell.Clear();
                rows.Add((row++, cells.ToArray()));
                cells.Clear();
            }
            else
            {
                cell.Append(ch);
            }
        }

        if (cell.Length > 0 || cells.Count > 0)
        {
            cells.Add(cell.ToString());
            rows.Add((row, cells.ToArray()));
        }

        return rows;
    }

    private static Dictionary<Column, int> MapHeader(string[] header)
    {
        var map = new Dictionary<Column, int>();
        for (var i = 0; i < header.Length; i++)
        {
            var key = NormalizeHeader(header[i]);
            var match = Columns.FirstOrDefault(c => c.Aliases.Contains(key));
            if (match.Aliases is not null && !map.ContainsKey(match.Column))
                map[match.Column] = i;
        }
        return map;
    }

    private static string NormalizeHeader(string value) =>
        new(value.Trim().ToLower(Az).Where(char.IsLetterOrDigit).ToArray());

    private static string NormalizeWord(string value) =>
        string.Join(' ', value.Trim().ToLower(Az).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Ə→e, ş→s … — klaviaturada Azərbaycan hərfi olmayanda yazılan «cersenbe» də tanınsın.</summary>
    private static string Fold(string value) => new(value.Select(c => c switch
    {
        'ə' => 'e', 'ç' => 'c', 'ş' => 's', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ü' => 'u',
        _ => c
    }).ToArray());

    private static int? ParseDay(string text)
    {
        var word = NormalizeWord(text);
        if (int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            return number is >= 1 and <= 6 ? number : null;

        if (DayWords.TryGetValue(word, out var day) || DayWords.TryGetValue(word.Replace(".", string.Empty).Replace(" ", string.Empty), out day))
            return day;

        // Tam adlar hərfsiz yazılıbsa (cersenbe axsami). Qısaltmalar burada yoxdur: «ç» və «c» qatlananda eyniləşir.
        var folded = Fold(word);
        foreach (var (name, value) in DayWords.Where(d => d.Key.Length > 2))
        {
            if (Fold(name) == folded)
                return value;
        }
        return null;
    }

    private static int? ParsePair(string text)
    {
        var digits = new string(text.Trim().TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pair) && pair >= 1 && pair <= SemesterCalendar.Bells.Length
            ? pair
            : null;
    }

    private static TimeOnly? ParseTime(string text)
    {
        var value = text.Trim().Replace('.', ':');
        return TimeOnly.TryParseExact(value, new[] { "H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : null;
    }

    private static LessonType? ParseType(string text) => Fold(NormalizeWord(text).Replace(".", string.Empty)) switch
    {
        "" or "muhazire" or "muh" or "lecture" => LessonType.Lecture,
        "mesgele" or "mes" or "seminar" or "praktiki" or "praktika" => LessonType.Seminar,
        "laboratoriya" or "lab" or "laboratory" => LessonType.Laboratory,
        _ => null
    };

    private static WeekType? ParseWeek(string text) => Fold(NormalizeWord(text).Replace(".", string.Empty)) switch
    {
        "" or "her" or "her hefte" or "hamisi" or "both" => WeekType.Both,
        "ust" or "ust hefte" or "upper" => WeekType.Upper,
        "alt" or "alt hefte" or "lower" => WeekType.Lower,
        _ => null
    };

    // --- İxrac --------------------------------------------------------------

    public async Task<ScheduleExport> ExportAsync(int? groupId, bool csv, CancellationToken ct = default)
    {
        var query = _db.Lessons.AsNoTracking();
        if (groupId is { } id)
            query = query.Where(l => l.GroupId == id);

        var lessons = await query
            .Select(l => new
            {
                GroupCode = l.Group!.Code,
                l.DayOfWeek, l.PairNumber, l.StartTime, l.EndTime, l.Subject, l.LessonType, l.WeekType, l.Teacher,
                TeacherEmail = l.TeacherUser != null ? l.TeacherUser.Email : null,
                l.Room,
                FacultyName = l.Group.Faculty!.Name,
                l.Group.Course
            })
            .ToListAsync(ct);

        var rows = lessons
            .OrderBy(l => l.GroupCode, StringComparer.Ordinal).ThenBy(l => l.DayOfWeek).ThenBy(l => l.PairNumber).ThenBy(l => l.WeekType)
            .Select(l => new[]
            {
                l.GroupCode,
                SemesterCalendar.DayName(l.DayOfWeek),
                l.PairNumber.ToString(CultureInfo.InvariantCulture),
                l.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                l.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                l.Subject,
                Labels.Lesson(l.LessonType),
                Labels.Week(l.WeekType),
                l.Teacher ?? string.Empty,
                l.TeacherEmail ?? string.Empty,
                l.Room ?? string.Empty,
                l.FacultyName,
                l.Course.ToString(CultureInfo.InvariantCulture)
            })
            .ToList();

        var scope = groupId is null ? "hamisi" : Ascii(lessons.FirstOrDefault()?.GroupCode ?? "qrup");
        var stamp = AzClock.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        if (csv)
        {
            var builder = new StringBuilder();
            builder.AppendJoin(';', Columns.Select(c => Quote(c.Header))).Append("\r\n");
            foreach (var row in rows)
                builder.AppendJoin(';', row.Select(Quote)).Append("\r\n");

            // BOM ilə — Excel faylı açanda Azərbaycan hərflərini düz göstərsin.
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(builder.ToString())).ToArray();
            return new ScheduleExport(bytes, $"cedvel-{scope}-{stamp}.csv", "text/csv; charset=utf-8");
        }

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Cədvəl");
        for (var c = 0; c < Columns.Length; c++)
            sheet.Cell(1, c + 1).Value = Columns[c].Header;
        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);

        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < Columns.Length; c++)
            {
                var cell = sheet.Cell(r + 2, c + 1);
                // Vaxt və para mətn kimi qalsın — Excel «08:30»-u tarixə çevirməsin.
                cell.Value = rows[r][c];
                cell.Style.NumberFormat.Format = "@";
            }
        }
        // Sabit en: AdjustToContents şrift ölçür, Linux konteynerində isə sistem şriftləri olmaya bilər.
        double[] widths = { 12, 18, 6, 10, 10, 40, 14, 12, 28, 30, 22, 36, 6 };
        for (var c = 0; c < widths.Length; c++)
            sheet.Column(c + 1).Width = widths[c];

        var help = workbook.Worksheets.Add("İzah");
        var notes = new[]
        {
            ("Qrup", "Qrup kodu (məs. MM-26-1). Vacibdir. Portalda yoxdursa, «Fakültə» və «Kurs» doldurulanda yaradılır."),
            ("Gün", "1–6 və ya Bazar ertəsi, Çərşənbə axşamı, Çərşənbə, Cümə axşamı, Cümə, Şənbə (qısa: B.e., Ç.a., Ç., C.a., C., Ş.). Vacibdir."),
            ("Para", "1–6. Vacibdir."),
            ("Başlayır / Bitir", "08:30 kimi. Boşdursa zəng cədvəli götürülür."),
            ("Fənn", "Vacibdir, ən çox 150 simvol."),
            ("Növ", "Mühazirə, Məşğələ və ya Laboratoriya. Boşdursa mühazirə."),
            ("Həftə", "Hər həftə, Üst və ya Alt. Boşdursa hər həftə."),
            ("Müəllim", "Cədvəldə görünən ad (məs. dos. A. Məmmədova)."),
            ("Müəllim e-poçtu", "Portaldakı müəllim hesabının e-poçtu — dərs onun «Mənim cədvəlim» səhifəsinə düşür. Ad boşdursa hesabdakı ad yazılır."),
            ("Otaq", "Məs. III korpus, 214. Eyni vaxtda eyni otaq və ya müəllim başqa qrupda ola bilməz — axın mühazirəsi istisnadır (fənn, müəllim və otaq eyni yazılır)."),
            ("Fakültə", "Yalnız portalda hələ olmayan qrup üçün: fakültənin adı (məs. Memarlıq fakültəsi). Belə qrup idxal zamanı yaradılır."),
            ("Kurs", "Yeni qrupun kursu, 1–6. Mövcud qrupun fakültəsi və kursu idxalla dəyişmir.")
        };
        help.Cell(1, 1).Value = "Sütun";
        help.Cell(1, 2).Value = "Nə yazılır";
        help.Row(1).Style.Font.Bold = true;
        for (var i = 0; i < notes.Length; i++)
        {
            help.Cell(i + 2, 1).Value = notes[i].Item1;
            help.Cell(i + 2, 2).Value = notes[i].Item2;
        }
        help.Column(1).Width = 20;
        help.Column(2).Width = 110;

        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return new ScheduleExport(output.ToArray(), $"cedvel-{scope}-{stamp}.xlsx",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    private static string Quote(string value) =>
        value.IndexOfAny(new[] { ';', '"', '\n', '\r', ',' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

    /// <summary>Fayl adında yalnız ASCII — bəzi brauzerlər/poçt müştəriləri «İ»-ni pozur.</summary>
    private static string Ascii(string value) =>
        new(Fold(value.ToLower(Az)).Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray());

    // --- Köçürmə ------------------------------------------------------------

    public async Task<ServiceResult<CopyScheduleResultDto>> CopyAsync(CopyScheduleRequest request, CancellationToken ct = default)
    {
        var targetIds = request.TargetGroupIds.Where(id => id != request.SourceGroupId).Distinct().ToList();
        if (targetIds.Count == 0)
            return ServiceResult<CopyScheduleResultDto>.Invalid("Mənbədən fərqli ən azı bir qrup seçin.");

        var groups = await _db.Groups.AsNoTracking()
            .Where(g => g.Id == request.SourceGroupId || targetIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Code, ct);
        if (!groups.ContainsKey(request.SourceGroupId))
            return ServiceResult<CopyScheduleResultDto>.NotFound("Mənbə qrup tapılmadı.");
        if (targetIds.Any(id => !groups.ContainsKey(id)))
            return ServiceResult<CopyScheduleResultDto>.Invalid("Hədəf qruplardan biri tapılmadı.");

        var source = await _db.Lessons.AsNoTracking().Where(l => l.GroupId == request.SourceGroupId).ToListAsync(ct);
        if (source.Count == 0)
            return ServiceResult<CopyScheduleResultDto>.Invalid($"«{groups[request.SourceGroupId]}» qrupunun cədvəli boşdur.");

        var existing = await _db.Lessons.AsNoTracking().Where(l => targetIds.Contains(l.GroupId)).ToListAsync(ct);
        if (!request.Replace)
        {
            var conflicts = (
                from target in existing
                from lesson in source
                where target.DayOfWeek == lesson.DayOfWeek && target.PairNumber == lesson.PairNumber && Overlaps(target.WeekType, lesson.WeekType)
                select $"{groups[target.GroupId]}: {SemesterCalendar.DayName(target.DayOfWeek)} {target.PairNumber}-ci para («{target.Subject}»)")
                .Distinct()
                .ToList();

            if (conflicts.Count > 0)
                return ServiceResult<CopyScheduleResultDto>.Invalid(
                    $"Hədəf qrupların cədvəlində toqquşan paralar var: {string.Join("; ", conflicts.Take(5))}{(conflicts.Count > 5 ? " …" : string.Empty)}. " +
                    "Köhnə cədvəli silib köçürmək üçün «əvəz et» seçin.");
        }

        // Köçürülən dərs mənbədəki ilə eynidir (axın sayılır), amma otaq və ya müəllim başqa qrupda məşğul ola bilər.
        var others = (await ScheduleService.SlotsAsync(
                request.Replace ? _db.Lessons.Where(l => !targetIds.Contains(l.GroupId)) : _db.Lessons, ct))
            .ToLookup(s => s.Day);
        var busy = (
                from targetId in targetIds
                from lesson in source
                let slot = new LessonConflicts.Slot(null, targetId, groups[targetId], lesson.DayOfWeek, lesson.StartTime, lesson.EndTime,
                    lesson.WeekType, lesson.Subject, lesson.Teacher, lesson.TeacherId, lesson.Room)
                let conflict = LessonConflicts.Find(slot, others[lesson.DayOfWeek])
                where conflict is not null
                select $"{groups[targetId]}: {conflict.Message}")
            .Distinct()
            .ToList();
        if (busy.Count > 0)
            return ServiceResult<CopyScheduleResultDto>.Invalid(
                string.Join(" ", busy.Take(3)) + (busy.Count > 3 ? $" (daha {busy.Count - 3} toqquşma)" : string.Empty));

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        var removed = request.Replace
            ? await _db.Lessons.Where(l => targetIds.Contains(l.GroupId)).ExecuteDeleteAsync(ct)
            : 0;

        var now = DateTime.UtcNow;
        foreach (var targetId in targetIds)
        {
            _db.Lessons.AddRange(source.Select(l => new Lesson
            {
                GroupId = targetId,
                DayOfWeek = l.DayOfWeek,
                PairNumber = l.PairNumber,
                StartTime = l.StartTime,
                EndTime = l.EndTime,
                Subject = l.Subject,
                Teacher = l.Teacher,
                TeacherId = l.TeacherId,
                Room = l.Room,
                LessonType = l.LessonType,
                WeekType = l.WeekType,
                CreatedAt = now
            }));
        }
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var targets = targetIds.Select(id => groups[id]).OrderBy(c => c, StringComparer.Ordinal).ToList();
        await _audit.LogAsync(AuditActions.ScheduleCopied, "Lesson", null,
            $"{groups[request.SourceGroupId]} → {string.Join(", ", targets)} · {source.Count} dərs" + (request.Replace ? $" · {removed} köhnə dərs silindi" : string.Empty), ct);

        return ServiceResult<CopyScheduleResultDto>.Ok(new CopyScheduleResultDto
        {
            Copied = source.Count * targetIds.Count,
            Removed = removed,
            TargetGroups = targets
        });
    }
}
