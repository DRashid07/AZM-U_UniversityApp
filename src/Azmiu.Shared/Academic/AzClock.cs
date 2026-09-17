namespace Azmiu.Shared.Academic;

/// <summary>Bakı vaxtı — "bu gün" və "bu həftə" hər yerdə eyni saat qurşağı ilə hesablanır.</summary>
public static class AzClock
{
    private static readonly TimeZoneInfo Zone = Resolve();

    private static TimeZoneInfo Resolve()
    {
        foreach (var id in new[] { "Asia/Baku", "Azerbaijan Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return TimeZoneInfo.CreateCustomTimeZone("AZT", TimeSpan.FromHours(4), "Azerbaijan Time", "AZT");
    }

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

    public static DateOnly Today => DateOnly.FromDateTime(Now);

    /// <summary>Formada yazılan Bakı vaxtını UTC-yə çevirir (son tarix hər yerdə eyni anı göstərsin).</summary>
    public static DateTime FromAz(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);

    public static DateTime ToAz(this DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local
            ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
    }
}
