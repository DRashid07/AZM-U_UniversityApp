using System.Globalization;
using Azmiu.Api.Audit;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Azmiu.Api.Academic;

public interface ISemesterService
{
    Task<SemesterSettingsDto> GetAsync(CancellationToken ct = default);
    Task<SemesterSettingsDto> UpdateAsync(SemesterSettingsDto settings, CancellationToken ct = default);
    Task<WeekInfoDto> GetWeekInfoAsync(DateOnly date, CancellationToken ct = default);
    Task<List<HolidayDto>> GetHolidaysAsync(CancellationToken ct = default);
    Task<ServiceResult<HolidayDto>> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteHolidayAsync(int id, CancellationToken ct = default);
}

public class SemesterService : ISemesterService
{
    private const string TitleKey = "Semester.Title";
    private const string StartKey = "Semester.StartDate";
    private const string EndKey = "Semester.EndDate";
    private const string FirstWeekKey = "Semester.FirstWeek";
    private const string ExamStartKey = "Semester.ExamStartDate";
    private const string ExamEndKey = "Semester.ExamEndDate";
    private const string CacheKey = "semester-settings";
    private const string HolidaysCacheKey = "semester-holidays";
    private const string DateFormat = "yyyy-MM-dd";

    private static readonly string[] Keys = { TitleKey, StartKey, EndKey, FirstWeekKey, ExamStartKey, ExamEndKey };

    public static readonly SemesterSettingsDto Defaults = new()
    {
        Title = "2026/2027 — payız semestri",
        StartDate = new DateOnly(2026, 9, 15),
        EndDate = SemesterCalendar.DefaultEnd(new DateOnly(2026, 9, 15)),
        FirstWeek = WeekType.Upper
    };

    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly IAuditService _audit;

    public SemesterService(AppDbContext db, IMemoryCache cache, IAuditService audit)
    {
        _db = db;
        _cache = cache;
        _audit = audit;
    }

    public async Task<SemesterSettingsDto> GetAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey, out SemesterSettingsDto? cached) && cached is not null)
            return cached;

        var values = await _db.SiteSettings
            .Where(s => Keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        var start = ParseDate(values.GetValueOrDefault(StartKey)) ?? Defaults.StartDate;
        var examStart = ParseDate(values.GetValueOrDefault(ExamStartKey));
        var examEnd = ParseDate(values.GetValueOrDefault(ExamEndKey));

        var settings = new SemesterSettingsDto
        {
            Title = values.GetValueOrDefault(TitleKey) is { Length: > 0 } title ? title : Defaults.Title,
            StartDate = start,
            // Son gün əvvəllər saxlanılmırdı: köhnə bazada semestr standart 15 həftə sayılır, admin dəyişə bilər.
            EndDate = ParseDate(values.GetValueOrDefault(EndKey)) is { } end && end > start ? end : SemesterCalendar.DefaultEnd(start),
            FirstWeek = Enum.TryParse<WeekType>(values.GetValueOrDefault(FirstWeekKey), out var first) && first != WeekType.Both
                ? first
                : Defaults.FirstWeek,
            ExamStartDate = examStart is not null && examEnd is not null ? examStart : null,
            ExamEndDate = examStart is not null && examEnd is not null ? examEnd : null
        };

        _cache.Set(CacheKey, settings, TimeSpan.FromMinutes(5));
        return settings;
    }

    public async Task<SemesterSettingsDto> UpdateAsync(SemesterSettingsDto settings, CancellationToken ct = default)
    {
        var normalized = new SemesterSettingsDto
        {
            Title = settings.Title.Trim(),
            StartDate = settings.StartDate,
            EndDate = settings.EndDate,
            FirstWeek = settings.FirstWeek == WeekType.Lower ? WeekType.Lower : WeekType.Upper,
            ExamStartDate = settings.ExamStartDate,
            ExamEndDate = settings.ExamEndDate
        };

        await UpsertAsync(TitleKey, normalized.Title, ct);
        await UpsertAsync(StartKey, FormatDate(normalized.StartDate), ct);
        await UpsertAsync(EndKey, FormatDate(normalized.EndDate), ct);
        await UpsertAsync(FirstWeekKey, normalized.FirstWeek.ToString(), ct);
        await UpsertAsync(ExamStartKey, normalized.ExamStartDate is { } examStart ? FormatDate(examStart) : string.Empty, ct);
        await UpsertAsync(ExamEndKey, normalized.ExamEndDate is { } examEnd ? FormatDate(examEnd) : string.Empty, ct);
        await _db.SaveChangesAsync(ct);

        _cache.Remove(CacheKey);

        var exams = normalized.ExamStartDate is { } es && normalized.ExamEndDate is { } ee
            ? $" · sessiya {es:dd.MM.yyyy}–{ee:dd.MM.yyyy}"
            : string.Empty;
        await _audit.LogAsync(AuditActions.SemesterUpdated, "Semester", null,
            $"{normalized.Title} · {normalized.StartDate:dd.MM.yyyy}–{normalized.EndDate:dd.MM.yyyy} · " +
            $"{Labels.Week(normalized.FirstWeek).ToLowerInvariant()}dən{exams}", ct);

        return normalized;
    }

    public async Task<WeekInfoDto> GetWeekInfoAsync(DateOnly date, CancellationToken ct = default)
    {
        var settings = await GetAsync(ct);
        var holidays = await GetHolidaysAsync(ct);
        var monday = SemesterCalendar.MondayOf(date);

        // Cədvəl bu və ya gələn həftənin tarixlərini göstərir — hər ikisinin bayramları lazımdır.
        var until = monday.AddDays(13);

        return new WeekInfoDto
        {
            Date = date,
            WeekType = SemesterCalendar.WeekTypeOn(settings.StartDate, settings.FirstWeek, date),
            WeekNumber = SemesterCalendar.WeekIndex(settings.StartDate, date) + 1,
            WeekStart = monday,
            WeekEnd = monday.AddDays(6),
            SemesterTitle = settings.Title,
            SemesterStart = settings.StartDate,
            SemesterEnd = settings.EndDate,
            TotalWeeks = SemesterCalendar.WeekIndex(settings.StartDate, settings.EndDate) + 1,
            ExamStart = settings.ExamStartDate,
            ExamEnd = settings.ExamEndDate,
            Phase = SemesterCalendar.PhaseOn(date, settings.StartDate, settings.EndDate, settings.ExamStartDate, settings.ExamEndDate),
            Holidays = holidays.Where(h => h.EndDate >= monday && h.StartDate <= until).ToList()
        };
    }

    public async Task<List<HolidayDto>> GetHolidaysAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(HolidaysCacheKey, out List<HolidayDto>? cached) && cached is not null)
            return cached;

        var holidays = await _db.Holidays
            .AsNoTracking()
            .OrderBy(h => h.StartDate)
            .Select(h => new HolidayDto { Id = h.Id, Name = h.Name, StartDate = h.StartDate, EndDate = h.EndDate })
            .ToListAsync(ct);

        _cache.Set(HolidaysCacheKey, holidays, TimeSpan.FromMinutes(5));
        return holidays;
    }

    public async Task<ServiceResult<HolidayDto>> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken ct = default)
    {
        var name = request.Name.Trim();
        var end = request.EndDate ?? request.StartDate;

        // Üst-üstə düşən qeyd çox vaxt eyni bayramın ikinci dəfə yazılmasıdır.
        var overlap = await _db.Holidays
            .Where(h => h.StartDate <= end && h.EndDate >= request.StartDate)
            .Select(h => h.Name)
            .FirstOrDefaultAsync(ct);
        if (overlap is not null)
            return ServiceResult<HolidayDto>.Invalid($"Bu tarixlər «{overlap}» qeydi ilə üst-üstə düşür.");

        var holiday = new Holiday { Name = name, StartDate = request.StartDate, EndDate = end };
        _db.Holidays.Add(holiday);
        await _db.SaveChangesAsync(ct);
        _cache.Remove(HolidaysCacheKey);

        await _audit.LogAsync(AuditActions.HolidayCreated, "Holiday", holiday.Id.ToString(), $"{name} · {Describe(holiday)}", ct);

        return ServiceResult<HolidayDto>.Ok(new HolidayDto { Id = holiday.Id, Name = name, StartDate = holiday.StartDate, EndDate = end });
    }

    public async Task<ServiceResult<bool>> DeleteHolidayAsync(int id, CancellationToken ct = default)
    {
        var holiday = await _db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (holiday is null)
            return ServiceResult<bool>.NotFound("Qeyd tapılmadı.");

        _db.Holidays.Remove(holiday);
        await _db.SaveChangesAsync(ct);
        _cache.Remove(HolidaysCacheKey);

        await _audit.LogAsync(AuditActions.HolidayDeleted, "Holiday", id.ToString(), $"{holiday.Name} · {Describe(holiday)}", ct);
        return ServiceResult<bool>.Ok(true);
    }

    private static string Describe(Holiday holiday) =>
        holiday.StartDate == holiday.EndDate
            ? holiday.StartDate.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
            : $"{holiday.StartDate:dd.MM.yyyy}–{holiday.EndDate:dd.MM.yyyy}";

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static string FormatDate(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    private async Task UpsertAsync(string key, string value, CancellationToken ct)
    {
        var existing = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
            _db.SiteSettings.Add(new SiteSetting { Key = key, Value = value });
        else
            existing.Value = value;
    }
}
