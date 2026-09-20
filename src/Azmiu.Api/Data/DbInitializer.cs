using Azmiu.Api.Auth;
using Azmiu.Api.Entities;
using Azmiu.Api.Seo;
using Azmiu.Api.SiteContent;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Azmiu.Api.Data;

/// <param name="SeedCore">Rolların yaradılması. Produksiyada API startda bazaya yazmır — bunu migrate job edir.</param>
public sealed record DbInitializerRun(bool Migrate, bool SeedCore, bool SeedAdmin, bool SeedDemo);

public static class DbInitializer
{
    public const string DemoStudentEmail = "telebe@azmiu.edu.az";
    public const string DemoStudentPassword = "Telebe12345";
    public const string DemoTeacherEmail = "muellim@azmiu.edu.az";
    public const string DemoTeacherPassword = "Muellim12345";

    public static async Task InitializeAsync(IServiceProvider services, DbInitializerRun run)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        if (run.Migrate)
        {
            if (db.Database.IsNpgsql())
                await db.Database.MigrateAsync();
            else if (!await db.Database.EnsureCreatedAsync())
            {
                await CreateMissingSqliteTablesAsync(db, logger);
                await AddMissingSqliteColumnsAsync(db, logger);
            }
        }

        if (run.SeedCore || run.SeedAdmin || run.SeedDemo)
            await SeedRolesAsync(sp);

        if (run.SeedCore || run.SeedDemo)
        {
            await SeedFacultiesAsync(db);
            // Ana səhifənin ilkin məzmunu (xidmətlər, «Haqqımızda», FAQ) — bir dəfə, sonra admin dəyişir.
            await SiteContentDefaults.SeedAsync(db);
        }

        if (run.SeedAdmin)
            await SeedAdminAsync(sp);

        if (run.SeedDemo)
        {
            await SeedAcademicAsync(db);
            await SeedDemoStudentAsync(sp, db);
            await SeedDemoTeacherAsync(sp, db);
            await SeedAnnouncementsAsync(sp, db);
            await SeedHolidaysAsync(db);
        }

        // Ən sonda: slug sütunundan əvvəl yaradılmış (və demo) elanlara kanonik ünvan verilir —
        // paylaşılmış id-li linklər də işləməyə davam edir.
        if (run.SeedCore || run.SeedDemo)
            await BackfillAnnouncementSlugsAsync(db, logger);
    }

    /// <summary>Demo: semestrə düşən bayram — cədvəldə və ana səhifədə «bayram günü» görünüşünü yoxlamaq üçün.</summary>
    private static async Task SeedHolidaysAsync(AppDbContext db)
    {
        if (await db.Holidays.AnyAsync())
            return;

        db.Holidays.Add(new Holiday
        {
            Name = "Zəfər Günü və Dövlət Bayrağı Günü",
            StartDate = new DateOnly(2026, 11, 8),
            EndDate = new DateOnly(2026, 11, 9)
        });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Yalnız development (SQLite): EnsureCreated mövcud bazaya yeni cədvəl əlavə etmir. Modeldə olub bazada
    /// olmayan cədvəllər (və onların indeksləri) yaradılır ki, yeni entity üçün azmiu-dev.db silinməsin.
    /// Mövcud cədvələ yeni sütun əlavə olunubsa, bu kifayət etmir — onda bazanı silin.
    /// </summary>
    private static async Task CreateMissingSqliteTablesAsync(AppDbContext db, ILogger logger)
    {
        var existing = await db.Database
            .SqlQueryRaw<string>("SELECT name AS \"Value\" FROM sqlite_master WHERE type = 'table'")
            .ToListAsync();

        var missing = db.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .OfType<string>()
            .Distinct()
            .Where(t => !existing.Contains(t, StringComparer.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (missing.Count == 0)
            return;

        var statements = System.Text.RegularExpressions.Regex
            .Split(db.Database.GenerateCreateScript(), @";\s*(?:\r?\n|$)")
            .Select(s => s.Trim())
            .Where(s => s.Length > 0);

        foreach (var statement in statements)
        {
            var target = System.Text.RegularExpressions.Regex.Match(
                statement, @"^CREATE\s+(?:TABLE\s+""(?<t>[^""]+)""|(?:UNIQUE\s+)?INDEX\s+""[^""]+""\s+ON\s+""(?<t>[^""]+)"")");
            if (target.Success && missing.Contains(target.Groups["t"].Value))
                await db.Database.ExecuteSqlRawAsync(statement);
        }

        logger.LogInformation("SQLite: çatışmayan cədvəllər yaradıldı: {Tables}", string.Join(", ", missing));
    }

    /// <summary>
    /// Yalnız development (SQLite): mövcud cədvələ əlavə olunmuş sütunlar ALTER TABLE ilə yaradılır.
    /// Boş buraxıla bilən sütun NULL ilə, məcburi sütun isə köhnə sətirlər üçün entity-nin başlanğıc dəyəri ilə
    /// (məs. <c>EmailNotifications = true</c>) əlavə olunur. Dəyəri SQL-ə yazıla bilməyən tip olarsa, bazanı silmək lazımdır.
    /// </summary>
    private static async Task AddMissingSqliteColumnsAsync(AppDbContext db, ILogger logger)
    {
        var added = new List<string>();
        foreach (var entity in db.Model.GetEntityTypes())
        {
            var table = entity.GetTableName();
            if (table is null || entity.GetSchema() is not null)
                continue;

            var store = StoreObjectIdentifier.Table(table);
            var existing = await db.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM pragma_table_info({table})")
                .ToListAsync();
            if (existing.Count == 0)
                continue;

            object? template = null;
            foreach (var property in entity.GetProperties())
            {
                var column = property.GetColumnName(store);
                if (column is null || existing.Contains(column, StringComparer.OrdinalIgnoreCase))
                    continue;

                var type = property.GetColumnType(store);
                string definition;
                if (property.IsColumnNullable(store))
                {
                    definition = "NULL";
                }
                else
                {
                    template ??= CreateTemplate(entity.ClrType);
                    var value = template is null ? null : property.PropertyInfo?.GetValue(template);
                    if (SqliteLiteral(value ?? DefaultOf(property.ClrType)) is not { } literal)
                    {
                        logger.LogWarning("SQLite: {Table}.{Column} avtomatik əlavə olunmur — azmiu-dev.db faylını silin.", table, column);
                        continue;
                    }
                    definition = $"NOT NULL DEFAULT {literal}";
                }

                // Ad parametr ola bilmir; cədvəl, sütun və tip istifadəçidən yox, EF modelindən gəlir.
                var alter = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {type} {definition}";
                await db.Database.ExecuteSqlRawAsync(alter);
                existing.Add(column);
                added.Add($"{table}.{column}");
            }
        }

        if (added.Count > 0)
            logger.LogInformation("SQLite: çatışmayan sütunlar əlavə olundu: {Columns}", string.Join(", ", added));
    }

    private static object? CreateTemplate(Type type)
    {
        try
        {
            return Activator.CreateInstance(type);
        }
        catch (MissingMethodException)
        {
            return null;
        }
    }

    private static object? DefaultOf(Type type) =>
        type.IsValueType && Nullable.GetUnderlyingType(type) is null ? Activator.CreateInstance(type) : null;

    private static string? SqliteLiteral(object? value) => value switch
    {
        bool b => b ? "1" : "0",
        Enum e => Convert.ToInt64(e, System.Globalization.CultureInfo.InvariantCulture).ToString(System.Globalization.CultureInfo.InvariantCulture),
        int or long or short or byte => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
        string s => "'" + s.Replace("'", "''") + "'",
        _ => null
    };

    private static async Task SeedRolesAsync(IServiceProvider sp)
    {
        var roleManager = sp.GetRequiredService<RoleManager<ApplicationRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new ApplicationRole(role));
        }
    }

    private static async Task SeedAdminAsync(IServiceProvider sp)
    {
        var config = sp.GetRequiredService<IConfiguration>();
        var email = config["SeedAdmin:Email"];
        var password = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = config["SeedAdmin:FullName"] ?? "AZMİU Tədris şöbəsi"
            };

            var created = await users.CreateAsync(admin, password);
            if (!created.Succeeded)
                throw new InvalidOperationException("Admin yaradılmadı: " + string.Join("; ", created.Errors.Select(e => e.Description)));
        }

        if (!await users.IsInRoleAsync(admin, Roles.Admin))
            await users.AddToRoleAsync(admin, Roles.Admin);
    }

    /// <summary>
    /// AZMİU-nun fakültələri (www.azmiu.edu.az, 2026). Baza boşdursa (yeni quraşdırma) produksiyada da yaradılır —
    /// admin qrupları dərhal əlavə edə bilir. Sonra ad və sıranı admin dəyişir; mövcud fakültələrə toxunulmur.
    /// </summary>
    public static readonly string[] UniversityFaculties =
    {
        "Memarlıq fakültəsi",
        "İnşaat fakültəsi",
        "Su təsərrüfatı və mühəndis kommunikasiya sistemləri fakültəsi",
        "Nəqliyyat fakültəsi",
        "Tikinti-iqtisad fakültəsi",
        "Mexanika və informasiya texnologiyaları fakültəsi",
        "Dizayn fakültəsi"
    };

    /// <summary>
    /// Slug sütunu əlavə olunmazdan əvvəl yaradılmış elanlara kanonik ünvan verir. Bir dəfə işləyir:
    /// sonrakı açılışlarda slugsuz sətir qalmır.
    /// </summary>
    private static async Task BackfillAnnouncementSlugsAsync(AppDbContext db, ILogger logger)
    {
        var pending = await db.Announcements.Where(a => a.Slug == null).OrderBy(a => a.Id).ToListAsync();
        if (pending.Count == 0)
            return;

        var taken = new HashSet<string>(await db.Announcements.Where(a => a.Slug != null).Select(a => a.Slug!).ToListAsync());
        foreach (var announcement in pending)
        {
            var slug = await SlugAllocator.AllocateAsync(announcement.Title, "elan",
                (candidate, _) => Task.FromResult(taken.Contains(candidate)));
            taken.Add(slug);
            announcement.Slug = slug;
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Kohne elanlara slug verildi: {Count}", pending.Count);
    }

    private static async Task SeedFacultiesAsync(AppDbContext db)
    {
        if (await db.Faculties.AnyAsync())
            return;

        for (var i = 0; i < UniversityFaculties.Length; i++)
            db.Faculties.Add(new Faculty { Name = UniversityFaculties[i], SortOrder = i + 1 });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Demo: fakültələr realdır, qruplar, fənlər, müəllimlər və otaqlar isə uydurmadır — yalnız inkişaf və testlər
    /// üçündür (produksiyada <c>Seed:DemoData</c> söndürülüdür). Real cədvəl admin paneldən və ya Excel idxalı ilə gəlir.
    /// </summary>
    private sealed record FacultySeed(string Name, string Prefix, string[] Subjects, string[] Teachers, string Building, (int Course, string Suffix)[] Groups);

    private sealed record Slot(int Day, int Pair, int Subject, LessonType Type, WeekType Week);

    private static readonly FacultySeed[] Faculties =
    {
        new("Mexanika və informasiya texnologiyaları fakültəsi", "İT",
            new[] { "Proqramlaşdırmanın əsasları", "Ali riyaziyyat", "Diskret riyaziyyat", "Fizika", "Verilənlər bazası", "Kompüter şəbəkələri", "Xarici dil (ingilis)" },
            new[] { "dos. R. Məmmədov", "prof. A. Həsənova", "dos. E. Quliyev", "b/m. N. Əliyeva", "dos. T. Kərimov", "b/m. S. İsmayılov", "b/m. L. Babayeva" },
            "III korpus", new[] { (1, "26-1"), (1, "26-2"), (2, "25-1") }),
        new("Memarlıq fakültəsi", "MM",
            new[] { "Memarlıq layihələndirmə", "Təsviri həndəsə", "Memarlıq tarixi", "Rəsm və rəngkarlıq", "Ali riyaziyyat", "Tikinti materialları", "Azərbaycan dili və nitq mədəniyyəti" },
            new[] { "prof. G. Abdullayeva", "dos. F. Rzayev", "dos. K. Nəsirova", "b/m. O. Hüseynov", "dos. İ. Cəfərova", "b/m. V. Sadıqov", "b/m. Ş. Orucova" },
            "I korpus", new[] { (1, "26-1"), (3, "24-1") }),
        new("İnşaat fakültəsi", "İN",
            new[] { "Materiallar müqaviməti", "Nəzəri mexanika", "Ali riyaziyyat", "Tikinti materialları", "Geodeziya", "Fizika", "Mühəndis qrafikası" },
            new[] { "prof. M. Səfərov", "dos. Z. Hacıyeva", "dos. B. Allahverdiyev", "b/m. X. Mustafayeva", "dos. C. Novruzov", "b/m. P. Əsgərova", "b/m. Ə. Bağırov" },
            "II korpus", new[] { (1, "26-1"), (2, "25-1") }),
        new("Nəqliyyat fakültəsi", "NK",
            new[] { "Nəqliyyat sistemləri", "Avtomobil yolları", "Ali riyaziyyat", "Fizika", "Mühəndis qrafikası", "Nəzəri mexanika", "Xarici dil (ingilis)" },
            new[] { "prof. Y. Qasımov", "dos. D. Vəliyeva", "dos. H. Nəbiyev", "b/m. R. Tağıyeva", "dos. A. Paşayev", "b/m. M. Rüstəmova", "b/m. E. Zeynalov" },
            "IV korpus", new[] { (1, "26-1") }),
        new("Su təsərrüfatı və mühəndis kommunikasiya sistemləri fakültəsi", "SM",
            new[] { "Hidravlika", "Su təchizatı və kanalizasiya", "Ali riyaziyyat", "İstilik təchizatı və ventilyasiya", "Fizika", "Mühəndis qrafikası", "Xarici dil (ingilis)" },
            new[] { "prof. N. Hacıyev", "dos. S. Məmmədli", "dos. Ü. Kazımova", "b/m. Ə. Əhmədov", "dos. L. Rəhimova", "b/m. T. Salmanov", "b/m. G. Əzizova" },
            "V korpus", new[] { (1, "26-1") }),
        new("Tikinti-iqtisad fakültəsi", "Tİ",
            new[] { "İqtisadiyyat nəzəriyyəsi", "Tikintidə menecment", "Ali riyaziyyat", "Mühasibat uçotu", "Statistika", "Smeta işi", "Xarici dil (ingilis)" },
            new[] { "prof. R. Əliyev", "dos. M. Qurbanova", "dos. F. Babayev", "b/m. Z. İbrahimova", "dos. V. Mehdiyev", "b/m. K. Sultanova", "b/m. A. Musayev" },
            "VI korpus", new[] { (1, "26-1") }),
        new("Dizayn fakültəsi", "DZ",
            new[] { "Dizaynın əsasları", "Kompozisiya", "Rəsm", "Rəngşünaslıq", "Kompüter qrafikası", "Dizayn tarixi", "Xarici dil (ingilis)" },
            new[] { "prof. Ş. Nağıyeva", "dos. E. Abbasov", "dos. N. Səlimova", "b/m. R. Həsənli", "dos. Ç. Əkbərov", "b/m. İ. Nəbiyeva", "b/m. O. Cavadov" },
            "VII korpus", new[] { (1, "26-1") })
    };

    private static readonly Slot[] WeekTemplate =
    {
        new(1, 1, 0, LessonType.Lecture, WeekType.Both),
        new(1, 2, 1, LessonType.Seminar, WeekType.Upper),
        new(1, 2, 2, LessonType.Seminar, WeekType.Lower),
        new(1, 3, 3, LessonType.Laboratory, WeekType.Both),
        new(2, 2, 4, LessonType.Lecture, WeekType.Both),
        new(2, 3, 5, LessonType.Lecture, WeekType.Upper),
        new(2, 4, 0, LessonType.Seminar, WeekType.Both),
        new(3, 1, 6, LessonType.Lecture, WeekType.Lower),
        new(3, 2, 4, LessonType.Seminar, WeekType.Both),
        new(3, 3, 1, LessonType.Laboratory, WeekType.Upper),
        new(4, 1, 1, LessonType.Lecture, WeekType.Both),
        new(4, 2, 5, LessonType.Seminar, WeekType.Both),
        new(4, 3, 3, LessonType.Seminar, WeekType.Lower),
        new(5, 2, 2, LessonType.Lecture, WeekType.Upper),
        new(5, 2, 6, LessonType.Laboratory, WeekType.Lower),
        new(5, 3, 6, LessonType.Seminar, WeekType.Both),
        new(6, 1, 0, LessonType.Seminar, WeekType.Upper)
    };

    private static async Task SeedAcademicAsync(AppDbContext db)
    {
        if (await db.Groups.AnyAsync())
            return;

        var existing = await db.Faculties.ToListAsync();
        for (var f = 0; f < Faculties.Length; f++)
        {
            var seed = Faculties[f];
            var faculty = existing.FirstOrDefault(x => x.Name == seed.Name);
            if (faculty is null)
            {
                faculty = new Faculty { Name = seed.Name };
                db.Faculties.Add(faculty);
            }

            // Demo sırası: ən çox məlumatı olan fakültə (demo tələbə, müəllim və fənn) siyahıda birinci gəlir.
            faculty.SortOrder = f + 1;

            for (var g = 0; g < seed.Groups.Length; g++)
            {
                var (course, suffix) = seed.Groups[g];
                var group = new StudyGroup { Code = $"{seed.Prefix}-{suffix}", Course = course };

                foreach (var slot in WeekTemplate)
                {
                    var subject = (slot.Subject + g * 2) % seed.Subjects.Length;
                    var (start, end) = SemesterCalendar.BellFor(slot.Pair);
                    group.Lessons.Add(new Lesson
                    {
                        DayOfWeek = slot.Day,
                        PairNumber = slot.Pair,
                        StartTime = start,
                        EndTime = end,
                        Subject = seed.Subjects[subject],
                        Teacher = seed.Teachers[subject],
                        Room = $"{seed.Building}, {(slot.Type == LessonType.Laboratory ? "lab. " : string.Empty)}{100 * (1 + (subject % 4)) + 10 + slot.Pair + g}",
                        LessonType = slot.Type,
                        WeekType = slot.Week
                    });
                }

                faculty.Groups.Add(group);
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedDemoStudentAsync(IServiceProvider sp, AppDbContext db)
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(DemoStudentEmail) is not null)
            return;

        var groupId = await db.Groups.Where(g => g.Code == "İT-26-1").Select(g => (int?)g.Id).FirstOrDefaultAsync();
        var student = new ApplicationUser
        {
            UserName = DemoStudentEmail,
            Email = DemoStudentEmail,
            EmailConfirmed = true,
            FullName = "Nərmin Quliyeva",
            GroupId = groupId
        };

        var created = await users.CreateAsync(student, DemoStudentPassword);
        if (created.Succeeded)
            await users.AddToRoleAsync(student, Roles.Student);
    }

    /// <summary>Demo müəllim: buludu inkişafda sınamaq üçün bir fənni də hazır gəlir.</summary>
    private static async Task SeedDemoTeacherAsync(IServiceProvider sp, AppDbContext db)
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var teacher = await users.FindByEmailAsync(DemoTeacherEmail);
        if (teacher is null)
        {
            teacher = new ApplicationUser
            {
                UserName = DemoTeacherEmail,
                Email = DemoTeacherEmail,
                EmailConfirmed = true,
                FullName = "Aygün Məmmədova"
            };

            var created = await users.CreateAsync(teacher, DemoTeacherPassword);
            if (!created.Succeeded)
                return;

            await users.AddToRoleAsync(teacher, Roles.Teacher);
        }

        // Müəllimin öz cədvəli boş görünməsin: İT qruplarının «Ali riyaziyyat» dərsləri onun hesabına bağlanır
        // (bu slotlar qruplar arasında toqquşmur). Köhnə dev bazasında da bir dəfə işləyir.
        if (!await db.Lessons.AnyAsync(l => l.TeacherId != null))
        {
            var lessons = await db.Lessons
                .Where(l => l.Subject == "Ali riyaziyyat" && l.Group!.Code.StartsWith("İT-"))
                .ToListAsync();
            foreach (var lesson in lessons)
            {
                lesson.TeacherId = teacher.Id;
                lesson.Teacher = "dos. A. Məmmədova";
            }
            await db.SaveChangesAsync();
        }

        if (await db.Courses.AnyAsync())
            return;

        var groupId = await db.Groups.Where(g => g.Code == "İT-26-1").Select(g => (int?)g.Id).FirstOrDefaultAsync();
        if (groupId is null)
            return;

        db.Courses.Add(new Course
        {
            TeacherId = teacher.Id,
            GroupId = groupId.Value,
            Subject = "Tikinti materialları"
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedAnnouncementsAsync(IServiceProvider sp, AppDbContext db)
    {
        if (await db.Announcements.AnyAsync())
            return;

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = (await users.GetUsersInRoleAsync(Roles.Admin)).FirstOrDefault();
        var student = await users.FindByEmailAsync(DemoStudentEmail);
        if (admin is null || student is null)
            return;

        var itFaculty = await db.Faculties.Where(f => f.Name.StartsWith("Mexanika")).Select(f => (int?)f.Id).FirstOrDefaultAsync();
        var now = DateTime.UtcNow;

        db.Announcements.AddRange(
            new Announcement
            {
                Source = AnnouncementSource.University, Category = AnnouncementCategory.Academic, IsPinned = true,
                AuthorId = admin.Id, CreatedAt = now.AddHours(-30),
                Title = "Payız semestrinin dərs cədvəli dərc olundu",
                Body = "Bütün fakültələr üzrə 2026/2027 tədris ilinin payız semestri üçün dərs cədvəli portalda yerləşdirildi.\n\n" +
                       "Semestr 15 sentyabr tarixində üst həftə ilə başlayır. Cədvəldə hər həftə keçirilən dərslər, eləcə də yalnız üst və ya yalnız alt həftəyə düşən dərslər ayrıca işarələnib.\n\n" +
                       "Cədvəldə uyğunsuzluq görsəniz, fakültənizin dekanlığına müraciət edin."
            },
            new Announcement
            {
                Source = AnnouncementSource.University, Category = AnnouncementCategory.Exam,
                AuthorId = admin.Id, CreatedAt = now.AddHours(-20),
                Title = "Akademik borcların ləğvi üzrə təkrar imtahanlar",
                Body = "Yay imtahan sessiyasından akademik borcu olan tələbələr üçün təkrar imtahanlar 22–30 sentyabr tarixlərində keçiriləcək.\n\n" +
                       "Ərizələr 19 sentyabr saat 17:00-dək dekanlıqlarda qəbul olunur. İmtahan cədvəli fakültə lövhələrində və bu bölmədə yerləşdiriləcək."
            },
            new Announcement
            {
                Source = AnnouncementSource.University, Category = AnnouncementCategory.Event,
                AuthorId = admin.Id, CreatedAt = now.AddHours(-12),
                Title = "Birinci kurs tələbələri üçün tanışlıq günü",
                Body = "18 sentyabr saat 12:00-da akt zalında birinci kurs tələbələri üçün tanışlıq günü keçiriləcək.\n\n" +
                       "Tədbirdə rektorluq, dekanlıqlar, kitabxana və tələbə təşkilatları haqqında məlumat veriləcək. İştirak hər kəs üçün açıqdır."
            },
            new Announcement
            {
                Source = AnnouncementSource.University, Category = AnnouncementCategory.Scholarship,
                AuthorId = admin.Id, CreatedAt = now.AddHours(-8),
                Title = "Təqaüd kartlarının paylanması",
                Body = "Yeni qəbul olunmuş tələbələrin təqaüd kartları 23 sentyabrdan etibarən mühasibatlıqda (I korpus, otaq 108) şəxsiyyət vəsiqəsi təqdim edilməklə verilir."
            },
            new Announcement
            {
                Source = AnnouncementSource.University, Category = AnnouncementCategory.General, FacultyId = itFaculty,
                AuthorId = admin.Id, CreatedAt = now.AddHours(-4),
                Title = "Kompüter laboratoriyası III korpusun 3-cü mərtəbəsinə köçürüldü",
                Body = "Mexanika və informasiya texnologiyaları fakültəsinin laboratoriya məşğələləri bu həftədən etibarən III korpusun 3-cü mərtəbəsində keçiriləcək. Otaq nömrələri cədvəldə yenilənib."
            },
            new Announcement
            {
                Source = AnnouncementSource.Student, Category = AnnouncementCategory.LostFound,
                AuthorId = student.Id, CreatedAt = now.AddHours(-26),
                Title = "I korpusda qara kürək çantası tapılıb",
                Body = "Bu gün 2-ci paradan sonra I korpusun 2-ci mərtəbəsində, 214 nömrəli otağın yanında qara kürək çantası tapdım. İçində konspekt dəftərləri var. Sahibi dekanlığa yaxınlaşa bilər.",
                ContactInfo = "Dekanlıq, I korpus, otaq 105"
            },
            new Announcement
            {
                Source = AnnouncementSource.Student, Category = AnnouncementCategory.StudyMaterials,
                AuthorId = student.Id, CreatedAt = now.AddHours(-16),
                Title = "Ali riyaziyyat üzrə mühazirə konspektlərini paylaşıram",
                Body = "Keçən semestrin ali riyaziyyat mühazirələrinin tam konspekti məndədir (limitlər, törəmə, inteqral). Birinci kurslara pulsuz surətini verə bilərəm.",
                ContactInfo = "İT-26-1 qrupu, fasilədə III korpus"
            },
            new Announcement
            {
                Source = AnnouncementSource.Student, Category = AnnouncementCategory.Housing,
                AuthorId = student.Id, CreatedAt = now.AddHours(-10),
                Title = "Universitetə yaxın mənzilə otaq yoldaşı axtarıram",
                Body = "Universitetə 10 dəqiqəlik məsafədə iki otaqlı mənzildə bir otaq boşdur. Qız tələbə üstünlük təşkil edir. Kommunal xərclər bölünür.",
                ContactInfo = "Portal üzərindən yazın"
            },
            new Announcement
            {
                Source = AnnouncementSource.Student, Category = AnnouncementCategory.Club,
                AuthorId = student.Id, CreatedAt = now.AddHours(-2),
                Title = "Robototexnika dərnəyinə yeni üzvlər qəbul olunur",
                Body = "Hər cümə 5-ci paradan sonra III korpusda toplaşırıq. Arduino və sensorlarla layihələr qururuq. Əvvəlcədən təcrübə tələb olunmur — maraq kifayətdir.",
                ContactInfo = "Cümə, III korpus, lab. 312"
            });

        await db.SaveChangesAsync();
    }
}
