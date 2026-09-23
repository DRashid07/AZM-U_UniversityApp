# AZMİU Tələbə Portalı

Azərbaycan Memarlıq və İnşaat Universitetinin tələbələri üçün portal:

- **Üst / alt həftə** — bu günün hansı həftə olduğu semestrin başlama tarixindən avtomatik hesablanır; semestrin sonu, imtahan sessiyası və bayram günləri də nəzərə alınır.
- **Dərs cədvəli** — fakültə və qrup üzrə; hər dərs "hər həftə", "yalnız üst" və ya "yalnız alt" həftə kimi işarələnir. Müəllim öz dərslərini bütün qruplardan bir yerdə görür. Cədvəli telefonun təqviminə (Google, Apple, Outlook — abunə ilə özü yenilənir) əlavə etmək, PDF kimi yükləmək və çap etmək olur; eyni vaxtda eyni otaq və ya müəllim iki qrupa yazıla bilmir.
- **Elanlar** — universitet lenti (rəsmi və müəllim elanları) və tələbələrin öz yerləşdirdiyi elanlar (itirilmiş əşya, kitab, yaşayış, dərnək və s.). Elanın göstərilmə müddəti və bir şəkli olur; link WhatsApp/Telegram-da önizləmə ilə açılır.
- **Tələbə buludu** — müəllim qrupu üçün fənn açır, PDF dərs materiallarını yükləyir və sərbəst iş tapşırığı verir; tələbə materialları endirir və işini son tarixə qədər göndərir.
- **Profil və bildirişlər** — ad, telefon, e-poçt və şifrə dəyişmək, qrup dəyişmə sorğusu, hesabı silmək; buluddakı yeniliklər, qiymət, son tarix xatırlatması və rəsmi elanlar saytda (başlıqdakı zəng) və e-poçtla.
- **Admin paneli** — cədvəli (Excel/CSV idxal-ixrac, başqa qruplara köçürmə), qrupları, müəllimləri, istifadəçiləri (təsdiq, blok, qrup, admin hüququ), elanları, şikayətləri, əlaqə formasının müraciətlərini, ana səhifənin məzmununu və semestr ayarlarını idarə etmək.
- **Ana səhifə** — UniAz üslubunda hero, qonaq üçün «Xidmətlər» kart yığını, V7 kimi «Haqqımızda» (bazadan sayılan rəqəmlərlə), rəylər və FAQ; mətnlərin və siyahıların hamısını admin «Sayt məzmunu» bölməsində dəyişir.
- **Kömək və qaydalar** — `/faq`, `/contact` (universitetin telefonu, e-poçtu, ünvanı və müraciət forması), `/privacy`, `/terms`. Telefonda ana ekrana tətbiq kimi əlavə olunur (PWA).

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

Development mühitində Api SQLite faylı (`azmiu-dev.db`) yaradır və demo məlumatları doldurur. Fakültələr realdır
(www.azmiu.edu.az-dakı yeddi fakültə — `DbInitializer.UniversityFaculties`), qruplar, fənlər, müəllimlər və otaqlar isə uydurmadır.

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

Demo müəllimə İT qruplarının «Ali riyaziyyat» dərsləri bağlıdır (`/schedule` → «Mənim cədvəlim»), 8–9 noyabr isə demo bayramdır.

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
  `object-src 'none'`, `form-action 'self'`. Xarici mənbə yoxdur: şriftlər və Font Awesome 6.4 (`wwwroot/lib/fontawesome`) saytın
  özündəndir — CDN açılmasa da ikonlar itmir. `img-src`-dəki `blob:` InputFile-ın şəkli brauzerdə kiçiltməsi üçündür.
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

## Müəllimin cədvəli və elanları

- **Dərs müəllim hesabına bağlanır:** admin dərs formasında «Müəllim hesabı»nı seçir (ad sahəsi boşdursa hesabdakı ad yazılır,
  «dos. A. Məmmədova» kimi dəqiqləşdirmək olar). Adla avtomatik uyğunlaşdırma yoxdur — adlar eyni yazılmaya bilər.
- Müəllim `/schedule`-a girəndə **«Mənim cədvəlim»** açılır (`GET /api/schedule/mine`): bütün qruplardakı dərsləri, hər birinin
  yanında qrup kodu. Axın mühazirəsi (eyni vaxt, fənn və otaqda bir neçə qrup) bir sətirdir. Ana səhifədəki «Bu günün dərsləri»
  də müəllimin öz dərsləridir. Müəllim eyni vaxtda iki qrupda ola bilməz — istisna axın mühazirəsidir (aşağıda «Otaq və müəllim toqquşması»).
- Müəllim hesabı silinəndə dərs qalır, sadəcə hesabdan ayrılır (`ON DELETE SET NULL`).
- **Müəllim elanı** (`Source=Teacher`) «Tələbə elanı» deyil: universitet kateqoriyaları ilə, «Universitet elanları» lentində
  «Müəllim» nişanı ilə görünür. `source=University` sorğusu rəsmi və müəllim elanlarını birlikdə qaytarır. Miqrasiya müəllimlərin
  əvvəl yazdığı elanları da bu növə keçirir.

## Qrup silinəndə

- Admin silmədən əvvəl nələrin gedəcəyini görür (`GET /api/academic/groups/{id}/usage`): dərslər, buluddakı fənlər, materiallar,
  tapşırıqlar, tələbələrin göndərdiyi işlər və qrupsuz qalacaq tələbələrin sayı.
- Tələbə hesabları silinmir. Qrupsuz tələbə ana səhifədə, cədvəldə və buludda xəbərdarlıq görür və **`/choose-group`**-da qrupunu
  özü seçir (`PUT /api/Auth/me/group`). Bu yalnız qrup boş olanda işləyir — qrupu olan tələbə başqa qrupa yalnız profildən
  sorğu göndərib admin təsdiqi ilə keçir.
- Qrup məlumatı səhifələrdə cookie-dən yox, API-dən oxunur: tələbə giriş etdikdən sonra qrupu silinsə belə, köhnə qrupun boş
  cədvəli yox, xəbərdarlıq görünür. Qrup seçiləndə cookie-dəki qrup məlumatı da yenilənir (sessiya qalır).

## Tələbə doğrulaması

- **Universitet e-poçtu** (`@azmiu.edu.az` və alt domenləri, `Registration:TrustedEmailDomains`) ilə qeydiyyat dərhal təsdiqlənir.
- Başqa ünvanla açılan hesab **«Təsdiq gözləyir»**: cədvəl və elanlara baxmaq olur, bulud, elan yerləşdirmək, şikayət və qrup
  sorğusu isə bağlıdır (API 403 qaytarır, səhifələrdə xəbərdarlıq görünür). Profildə e-poçtu universitet ünvanına dəyişmək hesabı
  dərhal təsdiqləyir.
- Admin `/admin?tab=users` → «Təsdiq gözləyənlər»: tək-tək və ya seçilənləri birlikdə təsdiqləyir; rədd etmək hesabı silir, səbəb
  məktubla gedir. Paneldəki nişan yalnız e-poçtunu təsdiqləmiş gözləyənləri sayır — qalanlarına hələ baxmağa ehtiyac yoxdur.
- Miqrasiyadan əvvəl yaranmış hesablar təsdiqli sayılır (`ApprovedAt` = qeydiyyat tarixi).

## Profil (`/profile`)

- **Şəxsi məlumat:** ad, telefon (istəyə bağlı, başqalarına görünmür) və bildirişlərin e-poçtla getməsi.
- **Şifrə:** cari şifrə ilə dəyişilir. Başqa cihazlardakı sessiyalar bağlanır, bu cihazda isə sessiya yeni tokenlərlə davam edir
  (BFF `ReplaceSessionTokensAsync`). Refresh token təkrarı yalnız **fırladılmış** token üçün bütün sessiyaları bağlayır —
  şifrə dəyişəndə ləğv olunmuş köhnə token yeni sessiyanı öldürmür.
- **E-poçt:** yeni ünvana təsdiq linki gedir (`/confirm-email-change`); link açılana qədər köhnə ünvan qalır, köhnə ünvana da
  xəbərdarlıq məktubu gedir.
- **Qrup dəyişmə:** tələbə sorğu göndərir (bir anda bir gözləyən sorğu), admin «İstifadəçilər» bölməsində təsdiqləyir və ya
  səbəb yazıb rədd edir; nəticə bildirişlə gəlir. Qrupu silinmiş tələbə isə əvvəlki kimi `/choose-group`-da özü seçir.
- **Hesabı silmək:** şifrə + «SİL» sözü. Elanlar, göndərilmiş sərbəst işlər və bildirişlər də silinir. Admin hesabı buradan
  silinmir; buludda fənni olan müəllim əvvəlcə fənlərini silməlidir.

## İstifadəçilərin idarəsi (`/admin?tab=users`)

- Axtarış (ad, e-poçt) və rol, qrup, vəziyyət (hamısı / təsdiq gözləyən / bloklanan) filtrləri.
- **Blok** (səbəb ilə): hesabın bütün sessiyaları bağlanır, API bloklanmış istifadəçinin access tokenini ən gec 1 dəqiqə ərzində
  rədd edir (`BlockedUsers` keşi, blok/açılışda dərhal yenilənir). Blok hesab kilidindən ayrıdır — şifrə bərpası onu açmır.
  Admin və öz hesabı bloklanmır.
- Tələbənin qrupunu dəyişmək, **admin hüququ** vermək və götürmək (öz hüququnu və sonuncu adminin hüququnu götürmək olmur).

## Bildirişlər

- Saytda: başlıqdakı zəng (oxunmamışların sayı) və `/notifications`; bildirişə klik onu oxunmuş edir və aid səhifəni açır.
- Hadisələr: yeni material və sərbəst iş, son tarixə **24 saat** qalanda xatırlatma (hələ işini göndərməyənlərə), qiymət və rəy,
  müəllimə yeni göndərilmiş iş, rəsmi elan (hədəf fakültə varsa, yalnız ona), hesab hadisələri (təsdiq, blok, admin hüququ,
  qrup sorğusunun nəticəsi), adminlərə yeni qrup dəyişmə sorğusu və şikayət. Təsdiq gözləyən və bloklanmış hesablara getmir.
- **E-poçt:** tələbə hadisələri profildəki seçimə görə (`EmailNotifications`, standart olaraq açıq); hesabın təsdiqi, rəddi, bloku
  və qrup sorğusunun nəticəsi həmişə gedir. Məktublar outbox ilə göndərilir.
- Xatırlatma xidməti: `Notifications:Reminders:Enabled` (standart `true`), `Notifications:Reminders:IntervalMinutes` (standart 15).
  Son tarix dəyişəndə xatırlatma yenidən planlanır. Oxunmuş bildirişlər 90 gündən sonra silinir.

## Redaktə

- **Admin:** fakültənin adı, qrupun kodu və kursu (sətirdə redaktə), **«Yeni tədris ili: kursları artır»** — bütün qrupların
  kursu bir artır (6-cı kursdakılar siyahıda göstərilir, dəyişmir).
- **Elan** (`/announcements/{id}/edit`): müəllif və admin; redaktə olunmuş elanda «redaktə olunub» qeydi görünür.
- **Bulud (müəllim):** fənnin və materialın adı, tapşırığın mətni və son tarixi. Yeni son tarix gələcəkdə olmalıdır — keçmiş
  tapşırığın müddətini uzadıb onu yenidən açmaq olar; tələbələrə bildiriş gedir və xatırlatma yenidən planlanır.

## Elan şikayətləri

- Daxil olmuş, təsdiqlənmiş istifadəçi başqasının elanına səbəb (spam, reklam, təhqir, şəxsi məlumat, digər) və şərhlə şikayət edir;
  bir elana bir dəfə.
- Admin `/admin?tab=reports`: **rədd et** (pozuntu yoxdur), **qəbul et, elan qalsın** və ya **elanı sil**. Qərar elanın bütün açıq
  şikayətlərinə aiddir, şikayətçilər nəticəni (adminin qeydi ilə) bildirişdə görür.

## Cədvəlin toplu yüklənməsi (`/admin?tab=schedule` → «Toplu idxal, ixrac və köçürmə»)

- **İxrac:** bütün cədvəl və ya bir qrup — `.xlsx` («Cədvəl» + sütunları izah edən «İzah» vərəqi) və ya `.csv` (UTF-8, `;`).
  İxrac faylı idxal formatındadır: endirib Excel-də düzəldib geri yükləmək olar.
- **İdxal:** `.xlsx` və ya CSV (UTF-8; ayırıcı `;`, `,` və ya Tab avtomatik tapılır), ən çox 2 MB və 5000 sətir. Sütunlar:
  Qrup, Gün, Para, Başlayır, Bitir, Fənn, Növ, Həftə, Müəllim, Müəllim e-poçtu, Otaq, Fakültə, Kurs (Qrup, Gün, Para, Fənn vacibdir).
  Portalda olmayan qrup **«Fakültə» və «Kurs» doldurulubsa idxal zamanı yaradılır** — universitetin real cədvəlini qrupları əvvəlcədən
  bir-bir açmadan bir faylla yükləmək olar. Mövcud qrupun fakültəsi və kursu idxalla dəyişmir.
  Gün, növ və həftə sözlə də yazıla bilər («Bazar ertəsi», «Ç.a.», «lab», «üst»); müəllim hesabı e-poçtla bağlanır.
- Əvvəlcə **«Yoxla»**: hər xəta sətir nömrəsi ilə göstərilir və heç nə yazılmır; xəta yoxdursa **«Tətbiq et»**.
  Rejim: **əlavə et** (toqquşan para xətadır) və ya **fayldakı qrupların cədvəlini əvəz et** (yeni semestr üçün). Otaq və ya müəllimi
  başqa qrupun dərsi ilə (bazada və ya faylın başqa sətrində) üst-üstə düşən sətir də xətadır.
- **Köçürmə:** seçilmiş qrupun cədvəlini başqa qruplara (məs. paralel qruplara) — köhnə cədvəli silməklə və ya silmədən.

## Cədvəlin ixracı: təqvim, PDF və çap

`/schedule`-da qrup seçiləndə (müəllimdə «Mənim cədvəlim»):

- **«Təqvimə əlavə et»** — `/calendar/groups/{id}.ics` (iCalendar, RFC 5545). Hər dərs semestr boyu təkrarlanan hadisədir:
  «hər həftə» dərsi həftəlik, üst/alt həftə dərsi iki həftədən bir (ilk tarix həftənin növünə görə seçilir), sonu semestrin son günüdür.
  Bayram günləri dərsdən çıxarılır (`EXDATE`) və ayrıca göstərilir, imtahan sessiyası da təqvimə düşür. Qrup cədvəli açıq olduğu üçün
  **abunə** linki verilir (`webcal://`, Google Təqvim üçün `cid=`): cədvəl dəyişəndə telefondakı təqvim özü yenilənir (12 saatdan bir).
  Müəllimin şəxsi cədvəli (`/calendar/mine.ics`) yalnız fayl kimi yüklənir — abunə ünvanı yoxdur; axın mühazirəsi bir hadisədir.
- **«PDF yüklə»** — `/schedule/pdf/{id}?week=ust|alt`: A4 albom, sətirlər paralar, sütunlar günlərdir. PDFsharp/MigraDoc (MIT)
  tam idarə olunan koddur; Onest şrifti (`Schedule/Fonts`, SIL OFL) API-yə daxil edilib — Linux konteynerində sistem şrifti olmasa da
  «ə, ş, ğ, ı» düzgün çıxır.
- **«Çap et»** — brauzerin çapı: başlıq, footer və düymələr gizlənir, hansı həftənin çap olunduğu bir sətirlə yazılır.

## Otaq və müəllim toqquşması

Dərs yaradılanda, dəyişdiriləndə, fayldan idxal ediləndə və başqa qrupa köçürüləndə yoxlanılır (`Schedule/LessonConflicts.cs`):
eyni gün, üst-üstə düşən saat və həftədə (üst ≠ alt, «hər həftə» hər ikisini tutur) başqa qrupun dərsi **eyni otaqda** və ya
**eyni müəllimlədirsə**, dərs yazılmır və xəta hansı qrupun hansı dərsi ilə toqquşduğunu göstərir.

- Müəllim hər iki dərsdə hesabla seçilibsə hesablar, yoxsa cədvəldə yazılan adlar müqayisə olunur. Otaq adında böyük/kiçik hərf,
  boşluq və durğu işarəsi fərq etmir («III korpus, 214» = «iii korpus 214»). Müqayisə .NET-dədir — SQLite-ın `lower()`-i «İ, Ə»-ni kiçiltmir.
- **Axın mühazirəsi** istisnadır: fənn, müəllim və otaq hər iki qrupda eynidirsə, bu bir mühazirədir və toqquşma sayılmır.
- Yoxlama əlavə olunmazdan əvvəl daxil edilmiş toqquşmalar admin panelində (`GET /api/schedule/conflicts`) siyahı kimi görünür.

## Elanların müddəti və şəkli

- **Müddət:** tələbə elanı həmişə müddətlidir — formada 1 həftə, 2 həftə, 1 ay (standart) və ya 2 ay. Rəsmi və müəllim elanı
  standart olaraq müddətsizdir, istəsə son gün seçilir (ən çox bir il). Son gün daxildir (Bakı vaxtı ilə gecəyarısına qədər).
- Müddəti bitən elan lentlərdən, ana səhifədən və sayğaclardan çıxır; linki başqaları üçün 404-dür (məs. «itirilmiş əşya»
  elanındakı telefon açıq qalmasın). Müəllif onu «Mənim elanlarım»da görür və **«Müddəti uzat»** ilə yenidən açır.
- Uzadılmayan tələbə elanı müddət bitəndən **30 gün sonra** şəkli ilə birlikdə silinir (`AnnouncementCleanupService`,
  `Announcements:Cleanup:*`); açıq şikayətləri «həll olundu» kimi bağlanır. Rəsmi elanlar silinmir.
- **Şəkil:** bir elana bir şəkil (JPEG, PNG, WebP; ən çox 5 MB). Brauzer şəkli göndərməzdən əvvəl 1600 px-ə kiçildib JPEG kimi
  yenidən çəkir; API isə faylın imzasını yoxlayır və EXIF/XMP/mətn bloklarını (GPS, cihaz, vaxt) silir — quruluşu pozuq fayl
  qəbul olunmur. Şəkil anbarda təsadüfi adla saxlanılır (`announcements/{id}/`), hər yükləmədə adı dəyişir (`?v=`), elan hansı
  yolla silinirsə silinsin, şəkli də gedir. Web onu `/media/announcements/{id}` ünvanından API-dən axınla ötürür: açıq elanın
  şəkli keşlənir, müddəti bitmişinki yalnız müəllifə və adminə verilir.

## Əlaqə, FAQ və məxfilik

- `/contact` — universitetin telefonu, e-poçtu, ünvanı və sosial şəbəkələri (`Web/Seo/University.cs` — footer da buradan oxuyur)
  və müraciət forması (mövzu: portal xətası, cədvəldə səhv, hesab, təklif, digər). Forma adi HTML POST-dur (JavaScript-siz də işləyir):
  antiforgery, honeypot, minimum doldurma vaxtı, IP üzrə 10 dəqiqədə 5 müraciət (Web) və eyni e-poçtdan saatda 5 müraciət (API).
- Müraciət adminlərə bildiriş kimi gəlir: `/admin?tab=contact` («Müraciətlər») — cavab adminin öz poçtundan yazılır (`mailto:`),
  portal kiməsə məktub göndərmir, ona görə forma spam kanalına çevrilmir.
- `/faq` — cədvəl, təqvim, hesab təsdiqi, qrup dəyişmə, elanlar və bulud haqqında suallar. `/privacy` — nə saxlanılır, kim görür,
  nə vaxt silinir. `/terms` yalnız qaydalardır; qeydiyyat forması hər ikisinə keçid verir.

## Ünvan qaydaları və link təhlükəsizliyi

Project V7-dəki qayda: ünvanlarda id yox, oxunaqlı slug görünür; köhnə linklər isə qırılmır.

| Səhifə | Kanonik ünvan | Köhnə ünvan |
|---|---|---|
| Qrupun cədvəli | `/schedule/it-26-1?week=ust` | `/schedule?group=2` — açılır, ünvan kanonikə yazılır |
| Müəllimin öz cədvəli | `/schedule?view=mine` | — |
| Elan | `/announcements/payiz-semestrinin-ders-cedveli` | `/announcements/12` — açılır, kanonikə yönlənir |

- **Slug** `Shared/Seo/Slugger.cs`-də düzəlir: «İT-26-1» → `it-26-1`, «Payız» → `payiz`. `ToLowerInvariant` «İ» və «Ə»
  hərflərini itirdiyi üçün transliterasiya açıq şəkildə edilir; tam rəqəmli slug (məs. «2026») id-li ünvanla
  qarışmasın deyə sonuna `-elan` alır.
- **Elanın slug-ı bazadadır** (`Announcements.Slug`, unikal indeks, `AddAnnouncementSlug` miqrasiyası): elan
  yaradılanda başlıqdan verilir, eyni başlıq varsa sonuna rəqəm düşür (`-2`), **başlıq redaktə olunanda dəyişmir** —
  paylaşılmış link qırılmır. Slug sütunundan əvvəlki (və demo) elanlara start zamanı verilir.
- **Qrupun slug-ı** kodundan hesablanır — qrup kodu unikaldır (`IX_Groups_Code`), ona görə ayrıca sütun lazım deyil.
- API: `GET /api/announcements/slug/{slug}` (public, keşlənir) — köhnə `GET /api/announcements/{id}` da işləyir.
  Sitemap və `link rel=canonical` slug-lı ünvanları verir.
- **Təhlükəsizlik:** ünvandan gələn slug yalnız kiçik hərf, rəqəm və tiredən ibarət ola bilər (`Slugger.IsWellFormed`)
  — başqa şey bazaya belə getmir, 404 qaytarılır. Girişdən sonrakı yönləndirmə yalnız daxili yola gedir
  (`AccountEndpoints.SafeReturnUrl`: `//host`, `\`, idarəedici simvollar rədd olunur). Admin paneldən verilən linklər
  isə `/…` və ya `https://` olmalıdır (`javascript:` və `data:` keçmir).

## Ana səhifənin məzmunu (admin «Sayt məzmunu»)

Project V7-nin SiteContent quruluşu kimi: ana səhifənin mətnləri və bölmələri koddan yox, bazadan gəlir və
`/admin?tab=sitecontent` bölməsində dəyişir. Dizaynın mənbəyi — `design/menyu`, `design/xidmetler` (UniAz).

| Bölmə | Kim görür | Nə dəyişir |
|---|---|---|
| Hero | hamı | üst yazı, başlıq, vurğulanan (narıncı) söz, mətn |
| «Xidmətlər» — yapışqan kart yığını | yalnız qonaq | kartlar: qısa ad, başlıq, mətn, ≤ 3 nişan, düymə, link, ikon, rəng, sağdakı «ekran» |
| «Haqqımızda» + rəqəmlər | hamı | başlıq, mətn, bloklar; rəqəmlər (fakültə, qrup, tələbə, aktiv elan) bazadan sayılır, sıfır olan göstərilmir |
| Rəylər | hamı | əvvəlcədən boşdur — uydurma rəy yazılmır, admin real rəy əlavə edəndə bölmə görünür |
| FAQ | hamı | qısa suallar; ətraflı, linkli cavablar `/faq` səhifəsində qalır |
| Aşağı çağırış | hamı | başlıq və mətn |

- **Saxlanma:** mətnlər `SiteSettings`-də «Home:» açarları ilə (semestr ayarları ilə eyni cədvəl), siyahılar `ServiceCards`,
  `AboutBlocks`, `Testimonials`, `FaqItems` cədvəllərində (`AddSiteContent` miqrasiyası).
- **İlkin məzmun** (5 xidmət kartı, 4 blok, 5 sual) bir dəfə yazılır — produksiyada da, migrate işi ilə. Admin silsə geri
  gəlmir (`Home:__seeded` işarəsi).
- **API:** `GET /api/site-content/home` public və keşlənir (`site-content` teqi, 300 s); admin əməliyyatları (`GET /api/site-content`,
  `PUT …/texts`, `POST/PUT/DELETE …/{services|about|testimonials|faq}`) teqi silir — qonaq yeni mətni dərhal görür.
  Web ana səhifəni tokensiz soruşur ki, daxil olmuş istifadəçi üçün də keş işləsin.
- **Təhlükəsizlik:** link yalnız portalın öz səhifəsi (`/schedule`) və ya `https://` ola bilər (`javascript:` və `//host` keçmir),
  ikon yalnız `fa-solid fa-…` formatında — CSS sinfinə başqa şey yazılmır. Hər dəyişiklik audit jurnalına düşür
  («Sayt məzmunu dəyişdirildi / silindi»).

## Telefon görünüşü (≤ 720 px)

Dizayn: `design/mobil-sayt/`. Telefonda portal **veb-sayt** kimi görünür (əvvəlki `design/mobil` tətbiq üslubunda idi —
alt zolaq, aşağıdan qalxan lövhə, üzən düymə). Qaydalar `@media screen and (max-width: 720px)` içindədir — planşet
(721–1080 px), masaüstü və çap dəyişmir.

- **Başlıq** — üstdə nazik məlumat zolağı (bu həftənin növü, tema düyməsi; səhifə ilə yuxarı gedir), altında tam enli göy
  başlıq: loqo, qonaqda «Daxil ol», daxil olmuşda zəng və «☰ Menyu» düyməsi. Başlıq yapışqandır və gizlənmir.
- **Menyu** başlığın altından ekranın sonuna qədər açılır: elan axtarışı (`GET /announcements?q=`), iri mətn linkləri,
  «+» ilə açılan «Elanlar» (saylarla, «Elan yarat») və «Kömək» qrupları, hesab bloku (profil, bildirişlər, təhlükəsizlik,
  çıxış) və ya qonaqda «Daxil ol / Qeydiyyat», altda universitetin telefonu, e-poçtu, ünvanı və sosial şəbəkələr.
  Esc bağlayır, fokus «Menyu» düyməsinə qayıdır. Planşetdə eyni menyu burgerin altındakı kartdır.
- **Çörək qırıntısı** — daxili səhifələrin başında «Ana səhifə / Elanlar / …» (`Shared/Breadcrumbs.razor`); onda «← geri»
  linki telefonda gizlənir. Footer-də «Səhifənin əvvəlinə qayıt», bütün ölçülərdə klaviatura üçün «Məzmuna keç».
- **Ana səhifə** — «indi gedən dərs» başlığın altında nazik canlı zolaqdır (geri sayım serverin verdiyi dəqiqədən,
  cihazın saat qurşağından asılı deyil). Hero tam enli zolaqdır, karusel telefonda dayanır. «Bu günün dərsləri» cədvəl
  sətirləri + «Bütün həftənin cədvəli» (`/schedule/it-26-1#gun-2`); daxil olmuşa «Tez keçidlər» (PDF, təqvim, bulud,
  bildirişlər), qonağa «Qrupunun cədvəlini tap» forması (`GET /schedule?group=ID`). Elan lentləri xəbər siyahısıdır.
- **Cədvəl** — bütün həftə alt-alta, yuxarıda yapışqan «Günə keç» linkləri (`#gun-1` … `#gun-6`, oxunan gün işarələnir).
  Köhnə `?day=3` linki həmin günə sürüşür. «Təqvimə əlavə et» menyusu düymənin altında açılır.
- **Elanlar** — alt xətli tablar, kateqoriya çipləri üfüqi lentdir, elanlar tam enli ağ zolaqda sətirlərdir (şəkil başlığın
  üstündə), «Elan yarat» başlıqda adi düymədir.
- Formalarda input 16 px-dir (Safari səhifəni yaxınlaşdırmasın).
- `<base href="/">` səbəbindən səhifə daxili `href="#..."` linkləri ana səhifəyə aparardı — «Məzmuna keç», «yuxarı qayıt»
  və «Günə keç» kliklərini `app.js` capture fazasında tutur (Blazor `defaultPrevented` klikə toxunmur).

## Səhifələr arası keçid (design/kecidler, C «Axıcı»)

Məqsəd: klikdən sonra «gözləmə» hissi olmasın.

- **Klikə dərhal cavab** — yuxarıda narıncı irəliləmə xətti (klik anında yanır, yavaşlayaraq 85 %-ə qədər dolur, yeni səhifə
  gələndə sönür) və basılan düymə/kart/tabın yüngülcə sıxılması.
- **Brauzerin öz keçidi (View Transitions)** — `@view-transition { navigation: auto; }`: köhnə səhifə yenisi gələnə qədər
  qalır, sonra başlıq və üst zolaq yerində qalaraq məzmun irəli keçiddə sağdan, geri keçiddə soldan sürüşür; elan kartının
  başlığı elan səhifəsinin başlığına «uçur»; tema düymənin yerindən dairə ilə açılır. Chrome/Edge 126+, Safari 18.2+;
  Firefox-da köhnə səhifə gözləyərkən solğunlaşır, yenisinin bölmələri yumşaq çıxır. «Hərəkəti azalt»da animasiya yoxdur.
- **Linklər adi səhifə keçididir** (`<body data-enhance-nav="false">`) — Blazor-un enhanced navigation-ında DOM dəyişməzdən
  əvvəl hadisə yoxdur, brauzerin keçidi isə yalnız adi keçiddə işləyir. `Nav.NavigateTo` hələ enhanced-dir (xətt işləyir,
  animasiya yoxdur).
- **Ön yükləmə** (`<script type="speculationrules">`, yalnız Chromium) — linkin üstünə gələndə / barmaq toxunanda səhifə
  əvvəlcədən yüklənir, klikdən sonra demək olar ki, gözləmə qalmır. Fayllar, `/account/*`, `/cloud/*` və s. yüklənmir.
- İstiqamət və elan başlığını `App.razor`-dakı `pagereveal` skripti seçir (`sessionStorage` `az_vt_from` — haradan gəlindi).
  `<link rel="expect" href="#az-footer" blocking="render">` — ilk kadr footer-ə qədər hazırdır.
- Səhifə tərk ediləndən sonra (`pagehide`) konsola xəta yazılmır: yarımçıq qalan SignalR qoşulması və kəsilən keçid səs-küydür.
- E2E: `TransitionTests` — xətt klik anında yanır, keçid irəli/geri istiqamətdədir, elan başlığı paylaşılan addır,
  «hərəkəti azalt»da keçid yoxdur.

## Düymələr (design/duymeler, D «Toxunuş» + C-nin parıltısı)

- **Basılan yerdən dalğa** — düymələr, tablar, çiplər, kartlar, siyahı və menyu sətirləri (`app.js`, `.az-ripple-host` qatı
  animasiyadan sonra silinir). Element sıxılmır — cavab dalğanın özüdür; telefonda da işləyir (orada hover yoxdur).
- **Siçanla** — yüngül çalar; dolu düymələrin üstündən bir dəfə işıq keçir (parıltı). Fokus: qalın yumşaq halqa.
- **Yüklənir** — düymənin mətni və eni dəyişmir, ortada fırlanan dairə (`is-busy`, `aria-busy`). Blazor formalarında Razor-a
  toxunulmur: son basılan düymə 1,5 s içində deaktiv olursa (`_busy`) dairə onda görünür. Adi formalarda (giriş, qrup seçimi,
  çıxış, axtarış) basılan düymədə. **Uğur** — düymə yenidən aktiv olanda həmin formada yeni yaşıl bildiriş (`Notice`) varsa,
  1,4 s yaşıl «✓». «Linki kopyala» → ikon ✓. Hamısı yalnız CSS ilə çəkilir — Blazor-un idarə etdiyi mətnə toxunulmur.

## Telefonda tətbiq kimi (PWA)

- `wwwroot/manifest.webmanifest` (ad, rənglər, 192/512 və maskable ikonlar, qısayollar) və `apple-touch-icon` — Android və iPhone-da
  «Ana ekrana əlavə et». İkonlar və link önizləməsinin şəkli (`icons/og-image.jpg`, 1200×630) AZMİU nişanından
  `node design/ikonlar/generate.mjs <playwright paketi>` ilə çəkilir.
- `wwwroot/sw.js` yalnız oflayn səhifə üçündür: internet yoxdursa brauzerin xətası əvəzinə `offline.html` göstərilir. Səhifələr və
  API cavabları **keşlənmir** — köhnə cədvəl göstərilmir. Navigation preload açıqdır: səhifə sorğusu worker-in oyanmasını gözləmir.

## Sürət və zəif internet

Ölçü (23 sentyabr 2026, Slow 3G — 400 ms, 50 KB/s, telefon, boş keş): ilk açılış ~555 KB idi, yarısı Font Awesome şriftləri.

- **Səhifələr adi keçiddir** (`data-enhance-nav="false"`, `Nav.NavigateTo(..., forceLoad: true)`). Blazor-un enhanced keçidinin
  fetch-i şəbəkə xətasında heç nə etmir — ünvan dəyişir, səhifə köhnə qalır, göstərici yoxdur. Zəif internetdə «səhifə açılmır»
  şikayəti buradan idi. İndi brauzerin öz yükləməsi, narıncı xətt və internet yoxdursa oflayn səhifə.
- **İkonlar** — `lib/fontawesome/css/subset.css` saytda işlənən ~130 ikonu kiçik şriftlərdən verir (276 KB → 16 KB, `solid`
  preload olunur). Tam şriftlər `all.min.css`-də qalır və yalnız başqa ikon göstəriləndə yüklənir (məs. admin «Sayt məzmunu»nda
  yeni ikon seçəndə). Koda yeni ikon əlavə edəndə: `cd scripts/fonts && npm install && node subset-icons.mjs`
  (`WebTests.IconSubset_CoversEveryIconInSource` unudulanı göstərir).
- **Mətn şriftləri** — `onest-az.woff2`, `archivo-az.woff2`: latın + Azərbaycan hərfləri + ₼ bir faylda
  (`scripts/fonts/subset-text.mjs`). Əvvəl latin + latin-ext bölgüsünə görə 4 fayl (130 KB) preload olunurdu, indi 2 (70 KB).
- **HTML Brotli ilə sıxılır** (Web, `CompressionLevel.Fastest`) — `/_blazor`, `/cloud`, `/media`, `/account`, `/admin` istisna
  (BREACH). Statik fayllar `MapStaticAssets` ilə onsuz da əvvəlcədən sıxılmışdır.
- **Soyuq açılış** (`minReplicas=0`): Container Apps replikanı ~15 s-də ayırır, .NET 2–3 s-də qalxır. Əvvəl Web qalxıb ilk
  səhifədə API-ni çağırırdı və API də yalnız onda qalxırdı — ~40–50 s. `Hosting/ApiWarmup` Web qalxan kimi API-nin
  `/health/live`-ını çağırır, iki açılış üst-üstə düşür. Giriş/token yeniləməsinin limiti 30 s-dir (`ApiClients:AuthTimeoutSeconds`).
- **Serverlə əlaqə kəsiləndə** interaktiv səhifədə aşağıda kiçik bildiriş çıxır (1 s gecikmə ilə, qısa kəsilmədə görünmür). Səhifəni
  bağlamır, fokusu çəkmir; internet qayıdanda (`online`) dərhal yenidən qoşulur.

## Real məlumat

- **Fakültələr** www.azmiu.edu.az-dakı yeddi fakültədir; baza boşdursa produksiyada da miqrasiya işi (`--migrate-only`) onları yaradır.
  Fakültəsi olan bazaya toxunulmur — ad və sıranı admin dəyişir.
- **Qruplar, fənlər, müəllimlər, otaqlar** açıq mənbədə yoxdur, ona görə uydurulmur: tədris şöbəsinin cədvəli Excel/CSV ilə yüklənir
  (yeni qruplar «Fakültə» və «Kurs» sütunlarından yaranır), müəllim hesabları admin panelindən açılır. Demo məlumat (`Seed:DemoData`)
  yalnız inkişaf və testlər üçündür.
- Universitetin əlaqə məlumatı (telefon, e-poçt, ünvan, sosial şəbəkələr) saytın alt hissəsindən götürülüb — `Web/Seo/University.cs`.

## Audit jurnalı

İdarəetmə əməliyyatları `AuditLogs` cədvəlində iz qoyur: kim (ad, rol, IP), nə vaxt, hansı resursla nə etdi.
Qeydlər fakültə/qrup/dərs yaradılıb-dəyişdirilib-silinəndə, cədvəl idxal və köçürüləndə, semestr dəyişəndə, elan redaktə olunub-silinib-sancaqlananda,
şikayətə qərar veriləndə, istifadəçi təsdiqlənib-rədd edilib-bloklananda, qrupu və admin hüququ dəyişəndə, həmçinin qeydiyyat,
parol bərpası və dəyişməsi, e-poçt dəyişməsi, hesabın silinməsi və 2FA hadisələrində yazılır (`AuditActions` siyahısı).

- Panel: `/admin?tab=audit` — əməliyyat növünə görə filtr və səhifələmə.
- API: `GET /api/admin/audit?page=&pageSize=&action=` (yalnız Admin).
- Qeydlər **yalnız oxunur** — silmə və redaktə endpoint-i qəsdən yoxdur. Audit yazısı əməliyyatın öz `SaveChanges`-indən
  sonra yazılır: jurnal xətası əməliyyatı geri qaytarmır, sadəcə xəbərdarlıq loqlanır.

## SEO (robots.txt, sitemap.xml və link önizləməsi)

- `GET /robots.txt` — hesab və idarəetmə yolları (`/admin`, `/security`, `/profile`, `/notifications`, `/login`, `/account/` və s.) robotlara qadağandır.
- `GET /sitemap.xml` — ana səhifə, elanlar, cədvəl, FAQ, əlaqə, məxfilik, qaydalar və elan detalları (ən çoxu 200, 10 dəqiqə keşlənir).
- **Link önizləməsi** (`Components/Shared/SeoMeta.razor`): açıq səhifələrdə `meta description`, Open Graph (`og:title`, `og:description`,
  `og:image` — mütləq ünvan, `og:url`, `og:locale=az_AZ`) və Twitter kartı. Teqlər prerenderdə HTML-ə düşür — WhatsApp, Telegram və
  Facebook JavaScript işlətmədən önizləmə qurur. Elan linkində başlıq, mətnin əvvəli və elanın şəkli (yoxdursa portalın şəkli) görünür.
  İndeksləmə söndürülü olanda da önizləmə teqləri yazılır, sadəcə `robots` «noindex» olur.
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
dotnet test tests/Azmiu.Tests          # 206 test: 2FA, hosting, keş, fakültələr, semestr təqvimi, bulud, müəllim cədvəli və elanları, qrup silmə, profil, təsdiq və blok, bildirişlər, şikayətlər, redaktə, cədvəl idxalı, cədvəlin ixracı (iCal, PDF), otaq və müəllim toqquşması, elanın müddəti və şəkli (EXIF), əlaqə forması, açıq səhifələr, audit, API sənədləri, SEO, ProductionGuard, CSP, rate limit açarı, BffTokenProvider
dotnet test tests/Azmiu.E2E.Tests      # 32 Playwright testi (Chromium lazımdır; xarici sorğular bloklanır)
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
- Yeni entity əlavə edəndə Postgres üçün miqrasiya yaradın; development-dəki SQLite bazasına çatışmayan **cədvəllər** və boş buraxıla bilən yeni **sütunlar** başlanğıcda avtomatik əlavə olunur (mövcud cədvələ **məcburi** sütun əlavə olunubsa, `azmiu-dev.db` silinməlidir — API konsolda bunu yazır).
- Produksiyada API startda miqrasiya etmir (`Database:MigrateOnStartup=false`) — miqrasiyanı `--migrate-only` edir; tətbiq olunmamış miqrasiya varsa `/health/startup` 503 qaytarır.
- Output cache, 2FA kodlarının təkrar yoxlaması və Web-in 30 saniyəlik token keşi yaddaşdadır — hazırda bir replika (`maxReplicas=1`).
- Tələbə elanları dərhal dərc olunur; admin istənilən elanı silə və ya sancaqlaya bilər. Bir tələbə 24 saatda ən çox 5 elan yerləşdirə bilər.
- Boş bazada (demo məlumatsız) fakültələri miqrasiya işi özü yaradır; ilk addım **qrupları** açmaq və ya cədvəli Excel/CSV ilə yükləməkdir (yeni qruplar «Fakültə» və «Kurs» sütunlarından yaranır) — qeydiyyat forması qrup seçimi tələb edir. Qrupu olan fakültə silinmir.
- Elan şəkilləri buludun anbarındadır (`Storage:*`, Azure-da Blob konteyneri `cloud`, `announcements/` prefiksi) — yeni konfiqurasiya lazım deyil.

## Üst/alt həftə necə hesablanır

Admin panelində semestrin başlama tarixi və ilk həftənin növü (üst/alt) təyin olunur. Başlama tarixinin düşdüyü həftə (bazar ertəsindən) 1-ci həftədir, sonrakı hər həftə növbə ilə dəyişir. Hesab Bakı vaxtı ilə aparılır.

Semestrin təqvimi də oradadır (`/admin?tab=semester`):

- **Dərslərin son günü** — bundan sonra həftə kartı «Tətil» (və ya sessiyaya qədər «İmtahan sessiyası: …») göstərir, «Bu günün
  dərsləri» çıxmır. Son gün əvvəllər saxlanılmırdı: köhnə bazada semestr standart **15 həftə** sayılır (15-ci həftənin şənbəsi),
  admin dəyişə bilər.
- **İmtahan sessiyası** (istəyə bağlı) — dərslər bitdikdən sonra; bu dövrdə kart «İmtahan sessiyası» yazır, cədvəl isə semestrin
  həftəlik şablonu kimi, tarixsiz göstərilir.
- **Bayram və qeyri-iş günləri** — bir gün və ya aralıq (ən çox 31 gün). O gün ana səhifədə «Bu gün bayramdır», cədvəldə isə günün
  kartında bayramın adı görünür və dərslər solğun olur. Dini bayramların və köçürülmüş iş günlərinin tarixi hər il dəyişdiyi üçün
  avtomatik doldurulmur — Nazirlər Kabinetinin qərarına əsasən admin daxil edir.
- API: `GET /api/schedule/week` cavabında `phase` (BeforeStart / Teaching / Exams / Break), `semesterEnd`, `totalWeeks`,
  `examStart`/`examEnd` və bu və gələn həftənin bayramları (`holidays`) var; bayramlar `GET/POST/DELETE /api/academic/holidays`.
