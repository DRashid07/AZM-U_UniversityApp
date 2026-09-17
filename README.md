# AZMİU Tələbə Portalı

Azərbaycan Memarlıq və İnşaat Universitetinin tələbələri üçün portal:

- **Üst / alt həftə** — bu günün hansı həftə olduğu semestrin başlama tarixindən avtomatik hesablanır.
- **Dərs cədvəli** — fakültə və qrup üzrə; hər dərs "hər həftə", "yalnız üst" və ya "yalnız alt" həftə kimi işarələnir.
- **Elanlar** — universitetin rəsmi elanları və tələbələrin öz yerləşdirdiyi elanlar (itirilmiş əşya, kitab, yaşayış, dərnək və s.).
- **Tələbə buludu** — müəllim qrupu üçün fənn açır, PDF dərs materiallarını yükləyir və sərbəst iş tapşırığı verir; tələbə materialları endirir və işini son tarixə qədər göndərir.
- **Admin paneli** — cədvəli, qrupları, müəllimləri, elanları və semestr ayarlarını idarə etmək.

Dizayn və quruluş **Project V7 (Kursolog)** əsasındadır: eyni tokenlər (`--kd-*`), açıq/tünd tema, Api + Blazor Web (BFF) + Shared qatları.
Rənglər və loqo isə [azmiu.edu.az](https://www.azmiu.edu.az)-dandır: göy `#1C4385`, loqonun göyü `#2974B9`, narıncı `#F39313`
(`wwwroot/css/theme.css`). Loqonun nişanı vektor komponentdir: `Components/Shared/AzmiuMark.razor` (favicon da eyni formadır).

**Şriftlər:** başlıqlarda **Archivo**, mətndə **Onest** (hər ikisi SIL OFL, saytda öz faylımızdan verilir). Hər iki şriftin `cmap` cədvəli yoxlanılıb: **Ə ə Ğ ğ I ı İ i Ö ö Ş ş Ü ü Ç ç** qlifləri şriftin özündədir, yəni söz içində şrift qarışmır. (Əvvəlki Manrope-da böyük **Ə** yox idi və ehtiyat şriftdən götürülürdü.) Manat işarəsi `₼` Onest-dədir.

## Quruluş

Quruluş V7 ilə eynidir:

```
src/
  Azmiu.Api          ASP.NET Core Web API — Identity, JWT + refresh token, 2FA, bulud faylları, audit, OpenAPI/Scalar, EF Core (PostgreSQL / SQLite)
  Azmiu.Web          Blazor Web App — cookie sessiya, tokenlər serverdə (BFF), CSP, SEO, SSR + InteractiveServer
  Azmiu.Shared       DTO-lar, enum-lar, üst/alt həftə hesabı (SemesterCalendar)
tests/
  Azmiu.Tests        xUnit: API inteqrasiya (WebApplicationFactory + SQLite), Web, BffTokenProvider, ProductionGuard
  Azmiu.E2E.Tests    Playwright: API və Web ayrıca proses kimi qalxır (SQLite, Docker lazım deyil)
infra/               Bicep — Azure Container Apps, PostgreSQL, Key Vault, Storage, VNet, büdcə
scripts/azure/       preflight, provision, set-secrets, run-migration, deploy, smoke-test, rollback, stop-start, destroy
docs/                AZURE_DEPLOYMENT.md
.github/workflows/   ci.yml (build, test, E2E, zəiflik auditi, gitleaks, Docker, Bicep), deploy.yml (əl ilə)
docker-compose.yml       yalnız PostgreSQL (lokal inkişaf)
docker-compose.app.yml   bütün tətbiq konteynerlərdə, produksiya rejimində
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

| Rol     | E-poçt                | Şifrə         |
|---------|-----------------------|---------------|
| Tələbə  | telebe@azmiu.edu.az   | Telebe12345   |
| Müəllim | muellim@azmiu.edu.az  | Muellim12345  |
| Admin   | admin@azmiu.edu.az    | Admin12345    |

## Qeydiyyat və təhlükəsizlik (V7 kimi)

- Qeydiyyatdan sonra hesab **e-poçt təsdiqlənənə qədər** girişə bağlıdır. Təsdiq linki 24 saat etibarlıdır; təsdiqsiz hesabla düzgün şifrə ilə giriş cəhdində yeni link avtomatik göndərilir.
- Development-də SMTP yoxdursa, məktub **API konsoluna** yazılır (`EMAIL (dev) -> ...`) — təsdiq linkini oradan götürün.
- Artıq qeydiyyatda olan e-poçtla qeydiyyat cəhdi eyni "link göndərildi" cavabını alır (hesabın mövcudluğu bilinmir); hesab sahibinə xəbərdarlıq məktubu gedir.
- Bot qoruması: gizli honeypot sahəsi + serverdə imzalanmış forma vaxtı (3 saniyədən tez göndərilən forma rədd edilir) + antiforgery + IP üzrə limit (5 dəqiqədə 10 qeydiyyat cəhdi).
- **Şifrəni unutdum** (`/forgot-password` → `/reset-password`): e-poçta 6 rəqəmli kod gedir, 15 dəqiqə etibarlıdır. Cavab e-poçtun qeydiyyatda olub-olmamasını bildirmir. Kod bazada şifrələnmiş saxlanılır, 5 səhv cəhddən sonra ləğv olunur, dəqiqədə ən çox bir dəfə yenilənir. Şifrə dəyişəndən sonra bütün sessiyalar bağlanır, hesab kilidi açılır və "şifrəniz dəyişdirildi" məktubu gedir.
- **Outbox (`OutboxMessages` cədvəli):** qeydiyyat sorğusu yalnız şifrəni heşləyir və bir iş yazır; hesabın yaradılması, sıfırlama kodu və məktublar arxa planda görülür. Beləcə cavab müddəti nə SMTP-dən, nə də e-poçtun qeydiyyatda olub-olmamasından asılı deyil. İşlər bazada saxlanıldığı üçün API restartında itmir, uğursuz cəhdlər artan fasilələrlə (30 s → 1 dəq → … ≤ 60 dəq, 8 cəhd) təkrarlanır. İşin məzmunu (şifrə heşi, kod, məktub mətni) Data Protection ilə şifrələnir və iş bitəndə silinir; `/health/ready` dayandırılmış və ilişib qalmış işləri göstərir.
- Telefon Azərbaycan formatında yoxlanılır və bazada `+994XXXXXXXXX` kimi saxlanılır; şifrə siyasəti həm brauzerdə, həm serverdə yoxlanılır.
- Produksiya konfiqurasiyası `ProductionGuard`-da yoxlanılır: SMTP, https `Web:BaseUrl`, development JWT açarı, demo məlumat — boşluqların hamısı bir siyahıda göstərilir və API başlamır.

## İki mərhələli doğrulama (2FA)

Başlıqdakı menyu → **Hesab təhlükəsizliyi** (`/security`): QR kod (və ya açar) → autentifikator tətbiqindəki kod →
10 ehtiyat kod (bir dəfə göstərilir, `.txt` kimi yüklənə bilər). Girişdə şifrədən sonra `/login-2fa` açılır.

V7-dən götürülüb, amma iki boşluq bağlanıb:

- **Ara token API-də giriş tokeni deyil.** Şifrədən sonra verilən 5 dəqiqəlik token ayrıca audience daşıyır
  (`Azmiu.Web.2fa`) və `purpose` claim-li tokenlər JwtBearer-də rədd edilir. V7-də bu token adi access token kimi
  qəbul olunurdu: yalnız şifrəni bilən biri kodsuz `[Authorize]` endpoint-lərinə, o cümlədən `2fa/disable`-a
  müraciət edə bilirdi.
- **Kod təxminləri kilidə yazılır.** V7-də hər uğurlu şifrə yoxlaması uğursuz cəhdlər sayğacını sıfırlayırdı, yəni
  yenidən daxil olmaqla kodu limitsiz təxmin etmək olurdu. İndi 2FA açıq hesabda sayğac yalnız kod da düz olanda
  sıfırlanır: 5 səhv kod 15 dəqiqəlik kilid deməkdir. Söndürmə və ehtiyat kod yeniləmə də eyni qaydaya tabedir.

Başqa qaydalar:

- İstifadə olunmuş kod 5 dəqiqə ərzində təkrar qəbul olunmur.
- Ara token hesabın security stamp-ına bağlıdır: şifrə sıfırlananda və ya 2FA söndürüləndə gözləyən tokenlər etibarsız olur.
- Ara token brauzerdə şifrələnmiş, `HttpOnly`, `SameSite=Strict`, yalnız `/account` yolunda olan 5 dəqiqəlik cookie-dədir.
- 2FA aktiv olanda açar bir daha göstərilmir (`2fa/setup` → 409).
- Söndürmək üçün kod (və ya ehtiyat kod) tələb olunur, yeni ehtiyat kodlar üçün isə yalnız tətbiqdəki kod.
- Hər dəyişiklikdə hesab sahibinə məktub gedir.

## Web təhlükəsizliyi və hosting (V7 kimi)

- **CSP**: hər cavaba yeni nonce, inline skriptlər (tema, importmap) yalnız onunla işləyir. `frame-ancestors 'none'`,
  `object-src 'none'`, `form-action 'self'`, xarici mənbə yalnız Font Awesome (cdnjs).
- **Admin paneli** admin olmayanlara ümumiyyətlə görünmür: `/admin` → 404.
- **Sessiyalar**: development-də yaddaşda, produksiyada PostgreSQL-də (`TokenStore:Provider`), Data Protection ilə şifrələnmiş.
  Web restartı və yeni revision istifadəçiləri çıxış etdirmir.
- **Data Protection açarları**: Azure-da Blob + Key Vault (`DataProtection:BlobUri`, `KeyVaultKeyUri`), Docker-də volume (`FileSystemPath`).
- **Proxy başlıqları** yalnız etibarlı şəbəkədən (`ForwardedHeaders:KnownNetworks`) qəbul olunur.
- Serverlə əlaqə kəsiləndə AZMİU üslubunda `ReconnectModal` göstərilir.
- **API**: health `live` / `ready` (baza) / `startup` (+ outbox, gözləyən miqrasiyalar), Brotli/Gzip (auth cavablarından başqa),
  anonim GET-lər üçün output cache (fakültələr 5 dəq, cədvəl 1 dəq, elanlar 30 san), dəyişiklikdə teq ilə dərhal silinir.
- `--migrate-only` / `--bootstrap-admin`: API image-i baxım rejimində işləyib çıxır (Azure migrate job, Docker `migrate` servisi).

## Tələbə buludu

Başlıqdakı **Bulud** (`/cloud`) müəllim və tələbə üçün fərqli açılır.

**Müəllim:** qrup üzrə fənn açır → fənnə **PDF dərs materialları** yükləyir → **sərbəst iş tapşırığı** verir (başlıq, izah, son tarix)
→ gələn işləri siyahıda görür, endirir və 10 ballıq sistemdə qiymətləndirib rəy yazır.

**Tələbə:** qrupunun fənlərini görür, materialları endirir və tapşırığa öz işini göndərir. Son tarixə qədər yeni fayl köhnəsini
əvəz edir, iş geri götürülə bilir; müəllim yoxladıqdan sonra isə dəyişmir və bal ilə rəy tələbəyə görünür.

Qaydalar:

- **Fayllar:** material yalnız **PDF** (≤ 50 MB), sərbəst iş **PDF / DOCX / PPTX** (≤ 25 MB). Uzantı ilə yanaşı faylın ilk baytları
  yoxlanılır və content type serverdə təyin olunur — adı dəyişdirilmiş fayl keçmir.
- **Görünürlük:** materialı qrupun tələbələri və fənnin müəllimi görür; sərbəst işi isə **yalnız sahibi və həmin müəllim** — qrup
  yoldaşları da yox. Fayl heç vaxt birbaşa anbar linki ilə verilmir: hər endirmə API-dən keçir və icazə yenidən yoxlanılır.
- **Müəllim hesabını yalnız admin yaradır** (`/admin?tab=teachers`): ad və e-poçt yazılır, müəllimə dəvət məktubu gedir və o,
  «Şifrəni unutdum» axını ilə şifrəsini özü təyin edir. Qeydiyyat forması ilə müəllim rolunu almaq mümkün deyil.
- **Anbar:** development-də `uploads/` qovluğu, Docker-də volume, Azure-da Blob konteyneri (`cloud`, managed identity ilə).
  Produksiyada disk anbarı `Storage:AllowLocalInProduction=true` olmadan qəbul edilmir — `ProductionGuard` API-ni qaldırmır.
- Fənn və ya tapşırıq silinəndə ona bağlı bütün fayllar da anbardan silinir; fənləri olan müəllim hesabı silinmir.

## Audit jurnalı

İdarəetmə əməliyyatları `AuditLogs` cədvəlində iz qoyur: kim (ad, rol, IP), nə vaxt, hansı resursla nə etdi.
Qeydlər fakültə/qrup/dərs yaradılıb-silinəndə, semestr dəyişəndə, elan silinib-sancaqlananda, həmçinin qeydiyyat,
parol bərpası və 2FA hadisələrində yazılır (`AuditActions` siyahısı).

- Panel: `/admin?tab=audit` — əməliyyat növünə görə filtr və səhifələmə.
- API: `GET /api/admin/audit?page=&pageSize=&action=` (yalnız Admin).
- Qeydlər **yalnız oxunur** — silmə və redaktə endpoint-i qəsdən yoxdur. Audit yazısı əməliyyatın öz `SaveChanges`-indən
  sonra yazılır: jurnal xətası əməliyyatı geri qaytarmır, sadəcə xəbərdarlıq loqlanır.

## SEO (robots.txt və sitemap.xml)

- `GET /robots.txt` — hesab və idarəetmə yolları (`/admin`, `/security`, `/login`, `/account/` və s.) robotlara qadağandır.
- `GET /sitemap.xml` — ana səhifə, elanlar, cədvəl, qaydalar və elan detalları (ən çoxu 200, 10 dəqiqə keşlənir).
- **Standart olaraq indeksləmə söndürülüdür**: `Seo:PublicBaseUrl` təyin olunmayıbsa robots.txt `Disallow: /` qaytarır,
  sitemap isə 404 — müvəqqəti test hostu (məsələn `*.azurecontainerapps.io`) axtarış nəticələrinə düşmür.
  Rəsmi domenə keçəndə `Seo:PublicBaseUrl=https://portal.azmiu.edu.az` qoyun; `Seo:IndexingEnabled` ilə açıq şəkildə də idarə olunur.

## API sənədləri

- `GET /scalar` — Scalar interfeysi (AZMİU rəngləri), `GET /openapi/v1.json` — OpenAPI 3.1 sənədi.
- Endpoint-lərin izahı `OpenApi/Docs/*.cs` kataloqundadır; hər əməliyyatda rol tələbi (`x-roles`), real status kodları
  və xəta modelləri (`ErrorResponse`, `ValidationProblemDetails`) göstərilir, parol/token sahələri `x-sensitive` ilə maskalanır.
- Görünüş: inkişafda açıq, **produksiyada standart olaraq bağlı**. `ApiDocumentation:Enabled=true` (və ya `API_DOCS_ENABLED`)
  ilə açılsa, `Visibility=admin` qalarkən yalnız Admin rolu görür — brauzerdən `/docs-login` ilə, API müştəriləri Bearer token ilə.

## Testlər

```powershell
dotnet test tests/Azmiu.Tests          # 90 test: 2FA, hosting, keş, fakültələr, bulud, müəllim hesabları, audit, API sənədləri, SEO, ProductionGuard, CSP, BffTokenProvider
dotnet test tests/Azmiu.E2E.Tests      # 11 Playwright testi (Chromium lazımdır)
```

Chromium yoxdursa: `pwsh tests/Azmiu.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install chromium`.
E2E testləri API-ni `127.0.0.1:5396`, Web-i `127.0.0.1:5397` portunda, müvəqqəti SQLite bazası ilə qaldırır.

Tətbiq `dotnet run` ilə işləyirsə, `bin` qovluğu kilidlidir — testləri ayrıca qovluğa yığın:

```powershell
dotnet test tests/Azmiu.Tests --artifacts-path ..\azmiu-artifacts
```

## Docker ilə tam stek

```powershell
Copy-Item .env.example .env        # APP_DB_PASSWORD, APP_JWT_KEY, APP_SEED_ADMIN_PASSWORD doldurun
docker compose -f docker-compose.app.yml up --build
```

Sayt: <http://localhost:5487>, məktublar (Mailpit): <http://localhost:8025>, API: <http://localhost:5342>.
Produksiya rejimidir: əvvəlcə `migrate` servisi miqrasiya edib çıxır, sonra API və Web qalxır. Sessiyalar Postgres-də,
açarlar volume-dadır.

## Azure

Kursolog ilə eyni yanaşma (Container Apps, Bicep, Key Vault, GHCR). Addım-addım: [docs/AZURE_DEPLOYMENT.md](docs/AZURE_DEPLOYMENT.md).

Azure for Students abunəliyində cəmi bir Container Apps mühitinə icazə verilir, ona görə AZMİU Kursolog-un mühitini
paylaşır (`existingEnvironmentName`): app-lar öz resurs qrupundadır, mühit ortaqdır, baza isə public endpoint +
yalnız həmin mühitin çıxış IP-sinə icazə verən firewall ilə işləyir. Kvota açılanda həmin parametri boş qoymaqla
V7-dəki tam quruluş (öz mühit + VNet + privat baza) yaradılır.

```json
{
  "Web": { "BaseUrl": "https://portal.azmiu.edu.az" },
  "Email": {
    "From": "no-reply@azmiu.edu.az",
    "Smtp": { "Host": "smtp.example.com", "Port": 587, "User": "...", "Password": "...", "EnableSsl": true }
  }
}
```

## Dizayn prototipləri

Yeni dizaynlar tətbiqə köçürülməzdən əvvəl `design/` qovluğunda işlək səhifə kimi yığılır və tətbiqin real CSS/şrift/JS fayllarını istifadə edir:

```powershell
node design/serve.mjs   # http://localhost:5390/design/ana-sehife/
```

Ətraflı: [design/README.md](design/README.md).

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

- `Jwt:Key` (≥ 32 simvol), `ConnectionStrings:DefaultConnection`, `SeedAdmin:*`, `Email:Smtp:*`, `Web:BaseUrl` environment variable ilə verilməlidir. Nümunə: `appsettings.local.sample.json` (hər iki layihədə), `.env.example`.
- Data Protection açarları davamlı yerdə olmalıdır (`DataProtection:BlobUri` və ya `FileSystemPath`) — itsə, təsdiq linkləri, sıfırlama kodları, outbox işləri və sessiyalar oxunmaz olur. API də, Web də bu ayar olmadan produksiyada başlamır.
- Yeni entity əlavə edəndə Postgres üçün miqrasiya yaradın; development-dəki SQLite bazasına çatışmayan **cədvəllər** başlanğıcda avtomatik əlavə olunur (mövcud cədvələ yeni **sütun** əlavə olunubsa, `azmiu-dev.db` silinməlidir).
- Produksiyada API startda miqrasiya etmir (`Database:MigrateOnStartup=false`) — miqrasiyanı `--migrate-only` edir; tətbiq olunmamış miqrasiya varsa `/health/startup` 503 qaytarır.
- Output cache, 2FA kodlarının təkrar yoxlaması və Web-in 30 saniyəlik token keşi yaddaşdadır — hazırda bir replika (`maxReplicas=1`).
- Tələbə elanları dərhal dərc olunur; admin istənilən elanı silə və ya sancaqlaya bilər. Bir tələbə 24 saatda ən çox 5 elan yerləşdirə bilər.
- Boş bazada (demo məlumatsız) ilk addım admin panelindən **fakültə**, sonra **qrup** yaratmaqdır — qeydiyyat forması qrup seçimi tələb edir. Qrupu olan fakültə silinmir.

## Üst/alt həftə necə hesablanır

Admin panelində semestrin başlama tarixi və ilk həftənin növü (üst/alt) təyin olunur. Başlama tarixinin düşdüyü həftə (bazar ertəsindən) 1-ci həftədir, sonrakı hər həftə növbə ilə dəyişir. Hesab Bakı vaxtı ilə aparılır.
