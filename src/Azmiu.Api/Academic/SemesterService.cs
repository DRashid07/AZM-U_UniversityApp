using System.Globalization;
using Azmiu.Api.Audit;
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
}

public class SemesterService : ISemesterService
{
    private const string TitleKey = "Semester.Title";
    private const string StartKey = "Semester.StartDate";
    private const string FirstWeekKey = "Semester.FirstWeek";
    private const string CacheKey = "semester-settings";

    public static readonly SemesterSettingsDto Defaults = new()
    {
        Title = "2026/2027 — payız semestri",
        StartDate = new DateOnly(2026, 9, 15),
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
            .Where(s => s.Key == TitleKey || s.Key == StartKey || s.Key == FirstWeekKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        var settings = new SemesterSettingsDto
        {
            Title = values.GetValueOrDefault(TitleKey) is { Length: > 0 } title ? title : Defaults.Title,
            StartDate = DateOnly.TryParseExact(values.GetValueOrDefault(StartKey), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
                ? start
                : Defaults.StartDate,
            FirstWeek = Enum.TryParse<WeekType>(values.GetValueOrDefault(FirstWeekKey), out var first) && first != WeekType.Both
                ? first
                : Defaults.FirstWeek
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
            FirstWeek = settings.FirstWeek == WeekType.Lower ? WeekType.Lower : WeekType.Upper
        };

        await UpsertAsync(TitleKey, normalized.Title, ct);
        await UpsertAsync(StartKey, normalized.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ct);
        await UpsertAsync(FirstWeekKey, normalized.FirstWeek.ToString(), ct);
        await _db.SaveChangesAsync(ct);

        _cache.Remove(CacheKey);

        await _audit.LogAsync(AuditActions.SemesterUpdated, "Semester", null,
            $"{normalized.Title} · başlanğıc {normalized.StartDate:dd.MM.yyyy} · {Labels.Week(normalized.FirstWeek).ToLowerInvariant()}dən", ct);

        return normalized;
    }

    public async Task<WeekInfoDto> GetWeekInfoAsync(DateOnly date, CancellationToken ct = default)
    {
        var settings = await GetAsync(ct);
        var monday = SemesterCalendar.MondayOf(date);

        return new WeekInfoDto
        {
            Date = date,
            WeekType = SemesterCalendar.WeekTypeOn(settings.StartDate, settings.FirstWeek, date),
            WeekNumber = SemesterCalendar.WeekIndex(settings.StartDate, date) + 1,
            WeekStart = monday,
            WeekEnd = monday.AddDays(6),
            SemesterTitle = settings.Title,
            SemesterStart = settings.StartDate
        };
    }

    private async Task UpsertAsync(string key, string value, CancellationToken ct)
    {
        var existing = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
            _db.SiteSettings.Add(new SiteSetting { Key = key, Value = value });
        else
            existing.Value = value;
    }
}
