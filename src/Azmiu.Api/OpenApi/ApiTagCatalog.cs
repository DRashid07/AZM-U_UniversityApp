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
    public const string Profile = "Profil";
    public const string Notifications = "Bildirişlər";
    public const string Contact = "Əlaqə";
    public const string SiteContent = "Sayt məzmunu";
    public const string Administration = "Admin paneli";

    public static readonly IReadOnlyList<TagInfo> Tags =
    [
        new(Auth, "Qeydiyyat, e-poçt təsdiqi, giriş, parol bərpası və JWT access/refresh token dövriyyəsi.", "Hesab"),
        new(TwoFactor, "TOTP autentifikatoru: qurulma, aktivləşdirmə, söndürmə və ehtiyat kodlar.", "Hesab"),
        new(Profile, "Ad, telefon, bildiriş seçimi, şifrə və e-poçt dəyişikliyi, hesabın silinməsi və qrup dəyişmə sorğusu.", "Hesab"),
        new(Notifications, "Başlıqdakı zəngin bildirişləri: siyahı, oxunmamışların sayı və oxundu kimi işarələmə.", "Hesab"),
        new(Academic, "Fakültələr, qruplar və semestr ayarları — oxu hissəsi hamı üçün, dəyişiklik admin üçündür.", "Universitet"),
        new(Schedule, "Həftəlik dərs cədvəli, üst/alt həftə hesablaması, təqvim (.ics) və PDF ixracı, otaq və müəllim toqquşmalarının yoxlanması.", "Universitet"),
        new(Announcements, "Rəsmi və tələbə elanları: siyahı, detal, yaratma, göstərilmə müddəti, şəkil, silmə və sancaqlama.", "Universitet"),
        new(Contact, "Əlaqə forması: müraciəti hər kəs göndərir, admin siyahıya baxır və baxıldı kimi işarələyir.", "Universitet"),
        new(Cloud, "Fənlər, PDF dərs materialları və sərbəst iş tapşırıqları: müəllim yükləyir, tələbə endirir və öz işini göndərir.", "Universitet"),
        new(SiteContent, "Ana səhifənin mətnləri, xidmət kartları, «Haqqımızda» blokları, rəylər və FAQ — oxu hamı üçün, dəyişiklik admin üçündür.", "İdarəetmə"),
        new(Administration, "Audit jurnalı, müəllim hesabları, istifadəçilər (təsdiq, blok, qrup, admin hüququ), qrup sorğuları və elan şikayətləri.", "İdarəetmə")
    ];

    public static IEnumerable<(string Group, IReadOnlyList<string> TagNames)> Groups =>
        Tags.GroupBy(t => t.Group)
            .Select(g => (g.Key, (IReadOnlyList<string>)g.Select(t => t.Name).ToList()));
}
