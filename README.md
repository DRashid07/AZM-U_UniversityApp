# AZMİU Tələbə Portalı

Azərbaycan Memarlıq və İnşaat Universitetinin tələbələri üçün portal:

- **Üst / alt həftə** — bu günün hansı həftə olduğu semestrin başlama tarixindən avtomatik hesablanır.
- **Dərs cədvəli** — fakültə və qrup üzrə; hər dərs "hər həftə", "yalnız üst" və ya "yalnız alt" həftə kimi işarələnir.
- **Elanlar** — universitetin rəsmi elanları və tələbələrin öz yerləşdirdiyi elanlar (itirilmiş əşya, kitab, yaşayış, dərnək və s.).
- **Admin paneli** — cədvəli, qrupları, elanları və semestr ayarlarını idarə etmək.

Dizayn və quruluş **Project V7 (Kursolog)** əsasındadır: eyni tokenlər (`--kd-*`), açıq/tünd tema, Api + Blazor Web (BFF) + Shared qatları.

**Şriftlər:** başlıqlarda **Source Serif 4**, mətndə **Onest** (hər ikisi SIL OFL, saytda öz faylımızdan verilir). Hər iki şriftin `cmap` cədvəli yoxlanılıb: **Ə ə Ğ ğ I ı İ i Ö ö Ş ş Ü ü Ç ç** qlifləri şriftin özündədir, yəni söz içində şrift qarışmır. (Əvvəlki Manrope-da böyük **Ə** yox idi və ehtiyat şriftdən götürülürdü.) Manat işarəsi `₼` Onest-dədir.

## Quruluş

```
src/
  Azmiu.Api      ASP.NET Core Web API — Identity, JWT + refresh token, EF Core (PostgreSQL / SQLite)
  Azmiu.Web      Blazor Web App — cookie sessiya, tokenlər serverdə saxlanılır (BFF), SSR + InteractiveServer
  Azmiu.Shared   DTO-lar, enum-lar, üst/alt həftə hesabı (SemesterCalendar)
```

## Lokal işə salmaq (Docker lazım deyil)

Development mühitində Api SQLite faylı (`azmiu-dev.db`) yaradır və demo məlumatları doldurur.

```powershell
# 1-ci terminal
dotnet run --project src/Azmiu.Api     # http://localhost:5332  (API sənədləri: /scalar)

# 2-ci terminal
dotnet run --project src/Azmiu.Web     # http://localhost:5387
```

Demo hesablar (yalnız development):

| Rol    | E-poçt               | Şifrə        |
|--------|----------------------|--------------|
| Tələbə | telebe@azmiu.edu.az  | Telebe12345  |
| Admin  | admin@azmiu.edu.az   | Admin12345   |

## Qeydiyyat və təhlükəsizlik (V7 kimi)

- Qeydiyyatdan sonra hesab **e-poçt təsdiqlənənə qədər** girişə bağlıdır. Təsdiq linki 24 saat etibarlıdır; təsdiqsiz hesabla düzgün şifrə ilə giriş cəhdində yeni link avtomatik göndərilir.
- Development-də SMTP yoxdursa, məktub **API konsoluna** yazılır (`EMAIL (dev) -> ...`) — təsdiq linkini oradan götürün.
- Artıq qeydiyyatda olan e-poçtla qeydiyyat cəhdi eyni "link göndərildi" cavabını alır (hesabın mövcudluğu bilinmir); hesab sahibinə xəbərdarlıq məktubu gedir.
- Bot qoruması: gizli honeypot sahəsi + serverdə imzalanmış forma vaxtı (3 saniyədən tez göndərilən forma rədd edilir) + antiforgery + IP üzrə limit (5 dəqiqədə 10 qeydiyyat cəhdi).
- **Şifrəni unutdum** (`/forgot-password` → `/reset-password`): e-poçta 6 rəqəmli kod gedir, 15 dəqiqə etibarlıdır. Cavab e-poçtun qeydiyyatda olub-olmamasını bildirmir. Kod bazada şifrələnmiş saxlanılır, 5 səhv cəhddən sonra ləğv olunur, dəqiqədə ən çox bir dəfə yenilənir. Şifrə dəyişəndən sonra bütün sessiyalar bağlanır, hesab kilidi açılır və "şifrəniz dəyişdirildi" məktubu gedir.
- **Outbox (`OutboxMessages` cədvəli):** qeydiyyat sorğusu yalnız şifrəni heşləyir və bir iş yazır; hesabın yaradılması, sıfırlama kodu və məktublar arxa planda görülür. Beləcə cavab müddəti nə SMTP-dən, nə də e-poçtun qeydiyyatda olub-olmamasından asılı deyil. İşlər bazada saxlanıldığı üçün API restartında itmir, uğursuz cəhdlər artan fasilələrlə (30 s → 1 dəq → … ≤ 60 dəq, 8 cəhd) təkrarlanır. İşin məzmunu (şifrə heşi, kod, məktub mətni) Data Protection ilə şifrələnir və iş bitəndə silinir; `/health/ready` dayandırılmış və ilişib qalmış işləri göstərir.
- Telefon Azərbaycan formatında yoxlanılır və bazada `+994XXXXXXXXX` kimi saxlanılır; şifrə siyasəti həm brauzerdə, həm serverdə yoxlanılır.
- Produksiyada `Email:Smtp:Host` və `Web:BaseUrl` təyin olunmasa, API başlamır.

```json
{
  "Web": { "BaseUrl": "https://portal.azmiu.edu.az" },
  "Email": {
    "From": "no-reply@azmiu.edu.az",
    "Smtp": { "Host": "smtp.example.com", "Port": 587, "User": "...", "Password": "...", "EnableSsl": true }
  }
}
```

## PostgreSQL ilə (V7 kimi)

```powershell
docker compose up -d                   # localhost:5433
```

`src/Azmiu.Api/appsettings.local.json` (git-ə düşmür):

```json
{
  "Database": { "Provider": "Postgres", "MigrateOnStartup": true },
  "ConnectionStrings": { "DefaultConnection": "Host=localhost;Port=5433;Database=azmiu;Username=postgres;Password=postgres" }
}
```

Miqrasiyalar `src/Azmiu.Api/Data/Migrations` qovluğundadır. Model dəyişəndə:

```powershell
dotnet ef migrations add <Ad> --project src/Azmiu.Api --output-dir Data/Migrations
```

## Produksiya üçün qeydlər

- `Jwt:Key` (≥ 32 simvol), `ConnectionStrings:DefaultConnection`, `SeedAdmin:*`, `Email:Smtp:*`, `Web:BaseUrl` environment variable ilə verilməlidir.
- `DataProtection:FileSystemPath` davamlı diskə (məs. Docker volume) baxmalıdır — açarlar restartda itsə, təsdiq linkləri, sıfırlama kodları və outbox-da gözləyən işlər oxunmaz olur. API bu ayar olmadan produksiyada başlamır.
- Yeni entity əlavə edəndə Postgres üçün miqrasiya yaradın; development-dəki SQLite bazasına çatışmayan **cədvəllər** başlanğıcda avtomatik əlavə olunur (mövcud cədvələ yeni **sütun** əlavə olunubsa, `azmiu-dev.db` silinməlidir).
- Web tokenləri yaddaşda saxlayır (`InMemoryTokenStore`) — restartda sessiyalar sıfırlanır. Bir neçə instansiya üçün V7-dəki kimi Postgres token store əlavə edin.
- Tələbə elanları dərhal dərc olunur; admin istənilən elanı silə və ya sancaqlaya bilər. Bir tələbə 24 saatda ən çox 5 elan yerləşdirə bilər.

## Üst/alt həftə necə hesablanır

Admin panelində semestrin başlama tarixi və ilk həftənin növü (üst/alt) təyin olunur. Başlama tarixinin düşdüyü həftə (bazar ertəsindən) 1-ci həftədir, sonrakı hər həftə növbə ilə dəyişir. Hesab Bakı vaxtı ilə aparılır.
