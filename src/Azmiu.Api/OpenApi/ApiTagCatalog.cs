namespace Azmiu.Api.OpenApi;

public static class ApiTagCatalog
{
    public sealed record TagInfo(string Name, string Description, string Group);

    public const string Auth = "Autentifikasiya";
    public const string TwoFactor = "İki mərhələli doğrulama";
    public const string Academic = "Akademik struktur";
    public const string Schedule = "Dərs cədvəli";
    public const string Announcements = "Elanlar";
    public const string Cloud = "Tələbə buludu";
    public const string Administration = "Admin paneli";

    public static readonly IReadOnlyList<TagInfo> Tags =
    [
        new(Auth, "Qeydiyyat, e-poçt təsdiqi, giriş, parol bərpası və JWT access/refresh token dövriyyəsi.", "Hesab"),
        new(TwoFactor, "TOTP autentifikatoru: qurulma, aktivləşdirmə, söndürmə və ehtiyat kodlar.", "Hesab"),
        new(Academic, "Fakültələr, qruplar və semestr ayarları — oxu hissəsi hamı üçün, dəyişiklik admin üçündür.", "Universitet"),
        new(Schedule, "Həftəlik dərs cədvəli və üst/alt həftə hesablaması.", "Universitet"),
        new(Announcements, "Rəsmi və tələbə elanları: siyahı, detal, yaratma, silmə və sancaqlama.", "Universitet"),
        new(Cloud, "Fənlər, PDF dərs materialları və sərbəst iş tapşırıqları: müəllim yükləyir, tələbə endirir və öz işini göndərir.", "Universitet"),
        new(Administration, "İdarəetmə əməliyyatlarının audit jurnalı və müəllim hesabları.", "İdarəetmə")
    ];

    public static IEnumerable<(string Group, IReadOnlyList<string> TagNames)> Groups =>
        Tags.GroupBy(t => t.Group)
            .Select(g => (g.Key, (IReadOnlyList<string>)g.Select(t => t.Name).ToList()));
}
