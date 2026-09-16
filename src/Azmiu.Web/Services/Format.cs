using Azmiu.Shared.Academic;

namespace Azmiu.Web.Services;

public static class Format
{
    private static readonly string[] Months =
        { "yanvar", "fevral", "mart", "aprel", "may", "iyun", "iyul", "avqust", "sentyabr", "oktyabr", "noyabr", "dekabr" };

    public static string Date(DateOnly date) => $"{date.Day} {Months[date.Month - 1]}";

    public static string DateWithYear(DateOnly date) => $"{date.Day} {Months[date.Month - 1]} {date.Year}";

    public static string Time(TimeOnly time) => time.ToString("HH:mm");

    public static string DateTime(DateTime utc)
    {
        var local = utc.ToAz();
        return $"{local.Day} {Months[local.Month - 1]} {local.Year}, {local:HH:mm}";
    }

    public static string Ago(DateTime utc)
    {
        var elapsed = System.DateTime.UtcNow - System.DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (elapsed.TotalMinutes < 1) return "indicə";
        if (elapsed.TotalMinutes < 60) return $"{(int)elapsed.TotalMinutes} dəq əvvəl";
        if (elapsed.TotalHours < 24) return $"{(int)elapsed.TotalHours} saat əvvəl";

        var local = utc.ToAz();
        var days = AzClock.Today.DayNumber - DateOnly.FromDateTime(local).DayNumber;
        if (days == 1) return "dünən";
        if (days < 7) return $"{days} gün əvvəl";
        return Date(DateOnly.FromDateTime(local));
    }

    public static string Initials(string? name)
    {
        var parts = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[0][..1] + parts[1][..1]).ToUpperInvariant()
        };
    }

    public static string Excerpt(string text, int max = 180)
    {
        var flat = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return flat.Length <= max ? flat : flat[..max].TrimEnd() + "…";
    }

    /// <summary>1-ci, 2-ci, 3-cü, 4-cü, 5-ci, 6-cı … — Azərbaycan dilində sıra şəkilçisi.</summary>
    public static string Ordinal(int number)
    {
        // Şəkilçi sonuncu sıfırdan fərqli sözün saitinə uyğunlaşır: bir-ci, üç-cü, altı-cı, on-cu, qırx-cı, yüz-cü.
        string[] units = { "", "ci", "ci", "cü", "cü", "ci", "cı", "ci", "ci", "cu" };
        string[] tens = { "", "cu", "ci", "cu", "cı", "ci", "cı", "ci", "ci", "cı" };

        var n = Math.Abs(number);
        var suffix = n % 10 != 0 ? units[n % 10]
            : n % 100 != 0 ? tens[n % 100 / 10]
            : "cü";
        return $"{number}-{suffix}";
    }
}
