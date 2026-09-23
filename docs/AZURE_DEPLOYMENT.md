# AZMİU Tələbə Portalı — Azure for Students deploy təlimatı

Project V7 (Kursolog) ilə eyni yanaşma: **Azure Container Apps (Consumption)**, Bicep, Key Vault, managed identity,
PostgreSQL Flexible Server. Bütün komandalar **PowerShell** üçündür.

## Arxitektura

```
İstifadəçi brauzeri
   │  HTTPS
   └──────────────► azmiu-web  (Container App, Blazor Server/BFF, sticky sessions)
                        │  mühitin daxili HTTPS-i (API internetə açıq deyil)
                        ▼
                    azmiu-api  (Container App, daxili ingress)
                        │
                        ├── PostgreSQL Flexible Server B1ms (paylaşılan mühitdə: public + firewall; öz mühitdə: privat VNet)
                        ├── Storage Account (Data Protection açarları + tələbə buludunun faylları)
                        └── Key Vault (secret-lər + açarları sarıyan RSA açarı, RBAC + managed identity)

azmiu-migrate (Container Apps Job) — hər deploy-dan əvvəl miqrasiya + rollar + admin, bir dəfə işləyir
Log Analytics + Application Insights + aylıq büdcə xəbərdarlıqları (25/50/75/90%)
```

V7-dən fərqlər:

- **API daxili ingress-dədir** (`apiExternal=false`). AZMİU-da brauzer API-yə birbaşa getmir: bütün çağırışları Web
  serverdə edir. Ona görə API-nin xarici ünvanı yoxdur, Web onu `https://azmiu-api.internal.<mühit-domeni>` ilə çağırır.
- Fayl yükləməsi yalnız tələbə buludundadır (PDF dərs materialları, sərbəst işlər): eyni Storage hesabında privat
  `cloud` konteyneri, managed identity ilə. Brauzerə SAS linki verilmir və CORS lazım deyil — fayl həmişə
  Web → API zənciri ilə axınla gəlir, ona görə hər endirmədə icazə yenidən yoxlanılır.
- Sessiya tokenləri (Web) PostgreSQL-də, `azmiu_web.session_tokens` cədvəlindədir (şifrələnmiş).
- `maxReplicas=1`: output cache, 2FA kodlarının təkrar istifadə qoruması və Web-in 30 saniyəlik token keşi yaddaşdadır.
- `student` profili: `minReplicas=0`. İstifadə olunmayanda compute pulu getmir, ilk sorğu isə gecikir. Ölçü (Log Analytics,
  22 sentyabr 2026): replikanın ayrılması ~13–15 s, konteyner ~3 s, .NET 2–3 s — hər tətbiq ~20 s. Web qalxan kimi API-ni
  oyadır (`Hosting/ApiWarmup`), ona görə iki açılış ardıcıl yox, üst-üstə gedir (əvvəl ~40–50 s idi).

## Təxmini xərc (student profili)

| Resurs | SKU | Aylıq (USD) |
|---|---|---|
| Container Apps ×2 + job | Consumption, 0.5 vCPU / 1 GiB, min=0 | 0–5 |
| PostgreSQL Flexible | B1ms + 32 GB | ~13–16 |
| Storage, Key Vault, VNet, Private DNS | — | ~1 |
| Log Analytics (1 GB/gün limit) | PerGB2018 | 0–3 |
| **Cəmi** | | **~15–25** |

Kursolog ilə eyni abunəlikdə iki PostgreSQL işləyəndə xərc ikiqat olur. Birini dayandırmaq üçün bölmə 9-a baxın.

---

## 1. Hazırlıq

```powershell
az login
az account set --subscription "Azure for Students"
az extension add --name containerapp --upgrade
az bicep install
.\scripts\azure\preflight.ps1 -Location polandcentral
```

### Mühit limiti (vacibdir)

Azure for Students abunəliyində **bütöv abunəlikdə cəmi bir** Container Apps mühiti ola bilər
(`MaxNumberOfGlobalEnvironmentsInSubExceeded` — region dəyişmək kömək etmir; regionlar üçün ayrıca
`MaxNumberOfRegionalEnvironmentsInSubExceeded` limiti də var). Kursolog-un `kursolog-env` mühiti həmin yeganə yeri
tutur, ona görə AZMİU onu **paylaşır**:

- `existingEnvironmentName` / `existingEnvironmentResourceGroup` doldurulanda öz mühit, VNet və Log Analytics
  yaradılmır; AZMİU-nun app-ları mövcud mühitdə, öz resurs qrupunda (`azmiu-rg`) qalxır.
- Kursolog-un tətbiqlərinə və ünvanlarına toxunulmur; AZMİU-nun app-larının logları mühit sahibinin
  workspace-inə (`kursolog-logs`) düşür.
- Baza paylaşılan mühitin VNet-ində olmadığı üçün **public endpoint + firewall** ilə işləyir. Container Apps-dan
  çıxan trafik bazaya mühitin public IP-si kimi görünmür (Azure backbone), ona görə `postgresAllowAzureServices=true`
  lazımdır — bu, `0.0.0.0` qaydasıdır, yəni **yalnız Azure daxilindən** gələn trafikə icazə verir (internetdən yox).
  Əlavə qoruma: təsadüfi güclü parol və `Ssl Mode=Require`. `postgresAllowedIps` isə konkret IP məlumdursa əlavə edilir.
- Tam təcrid istəyirsinizsə: AZMİU-ya öz VNet-i yaradıb (`existingEnvironmentName` boş) mühitin VNet-i ilə peering
  qurmaq lazımdır — PostgreSQL-in şəbəkə rejimi yaradıldıqdan sonra dəyişmir, yəni server yenidən qurulmalıdır.
- `region`: mühitin regionu ilə eyni olmalıdır (burada `swedencentral`). Abunəliyin siyasəti yalnız
  `polandcentral`, `swedencentral`, `italynorth`, `austriaeast`, `switzerlandnorth` regionlarına icazə verir.

Kvota açılsa (və ya başqa abunəlikdə), `existingEnvironmentName`-i boş qoyun: onda öz mühit + VNet + privat
PostgreSQL + öz Log Analytics-i yaradılır (V7-dəki quruluşun eynisi). Resurs adlarının suffiksində region da var,
ona görə quruluş başqa regiona köçəndə silinmiş Key Vault-un (90 gün saxlanılır) adı ilə toqquşmur.

## 2. Image-lər (GHCR)

```powershell
docker login ghcr.io -u SIZIN-GITHUB-ADINIZ      # parol yerinə write:packages icazəli PAT
$tag = git rev-parse --short HEAD
docker build -f src/Azmiu.Api/Dockerfile -t ghcr.io/sizin-github-adiniz/azmiu-api:$tag .
docker build -f src/Azmiu.Web/Dockerfile -t ghcr.io/sizin-github-adiniz/azmiu-web:$tag .
docker push ghcr.io/sizin-github-adiniz/azmiu-api:$tag
docker push ghcr.io/sizin-github-adiniz/azmiu-web:$tag
docker inspect --format='{{index .RepoDigests 0}}' ghcr.io/sizin-github-adiniz/azmiu-api:$tag
docker inspect --format='{{index .RepoDigests 0}}' ghcr.io/sizin-github-adiniz/azmiu-web:$tag
```

GHCR adları **kiçik hərflə** olmalıdır. Paketlər defolt olaraq private-dır: Container Apps onları Key Vault-dakı
`GhcrPat` ilə çəkir (`read:packages` kifayətdir).

## 3. İnfrastruktur

```powershell
Copy-Item infra\student.bicepparam.example infra\student.bicepparam
notepad infra\student.bicepparam      # ghcrUsername, image digest-ləri, e-poçtlar, SMTP
```

`infra/student.bicepparam` git-ə düşmür (`.gitignore`).

İki faza var, çünki app-lar Key Vault secret-lərinə istinad edir və onlar əvvəlcədən yazılmalıdır:

```powershell
# FAZA 1 — KV, PostgreSQL, Storage, şəbəkə, Container Apps mühiti
.\scripts\azure\provision.ps1 -ResourceGroup azmiu-rg -Location polandcentral -ParamFile infra\student.bicepparam -InfraOnly

# Secret-lər (bax bölmə 4)

# FAZA 2 — app-lar və migrate job
.\scripts\azure\provision.ps1 -ResourceGroup azmiu-rg -Location polandcentral -ParamFile infra\student.bicepparam
```

Skript əvvəlcə `what-if` göstərir və təsdiq istəyir (`-SkipWhatIf` bunu atlayır). PostgreSQL parolu soruşulur və ya
`-PostgresPassword (Read-Host -AsSecureString)` ilə verilir.

## 4. Secret-lər

```powershell
.\scripts\azure\set-secrets.ps1 -KeyVaultName <provision-çıxışındakı-KV> -PostgresFqdn <PG-FQDN> -GrantSelf
```

| Secret | Haradan |
|---|---|
| `JwtKey` | avtomatik təsadüfi (yalnız yoxdursa; `-RotateJwtKey` hamını çıxış etdirir) |
| `DbConnectionString` | PostgreSQL parolundan qurulur (`Ssl Mode=Require`) |
| `SmtpPassword` | soruşulur (Gmail üçün App Password) |
| `SeedAdminPassword` | soruşulur — ilk admin hesabının parolu |
| `GhcrPat` | soruşulur (`-SkipGhcr` — ACR istifadə edirsinizsə) |

`-GrantSelf` sizə KV-də `Key Vault Secrets Officer` rolu verir (bir dəfə lazımdır). Dəyərlər ekranda görünmür və
əmr sətrinə yazılmır (müvəqqəti fayl üzərindən).

Yeni yaradılmış Key Vault RBAC servisində bir neçə dəqiqə görünməyə bilər — rol verilməsi
`ResourceNotFound ... Microsoft.KeyVault/vaults/...` xətası verir. Skript 30 saniyəlik fasilələrlə 6 dəfə təkrar edir,
ona görə provision-dan dərhal sonra işlədilə bilər.

**`SeedAdminPassword`-u silməyin.** Migrate job ona istinad edir və secret silinsə, növbəti deploy-da job qalxmır
(V7-də belə tələ var). Mövcud adminin parolu bu secret-dən oxunmur, ona görə ilk girişdən sonra onu təsadüfi dəyərlə
əvəz etmək kifayətdir.

## 5. Miqrasiya

```powershell
.\scripts\azure\run-migration.ps1 -ResourceGroup azmiu-rg -Image ghcr.io/sizin-github-adiniz/azmiu-api@sha256:...
```

Qeyd: bu abunəlikdə region siyasəti `az containerapp job update` (tam PUT) əməliyyatını
`RequestDisallowedByAzure` ilə rədd edir. Skript bunu tutur və image-i ARM PATCH ilə yeniləyir (env, secret və
arqumentlər olduğu kimi qalır) — əlavə addım lazım deyil.

Job API image-ini `--migrate-only` ilə qaldırır: miqrasiya → rollar → admin hesabı. API startda miqrasiya etmir
(`Database__MigrateOnStartup=false`). Tətbiq olunmamış miqrasiya varsa `/health/startup` 503 qaytarır və yeni revision
trafik almır.

İlk girişdən sonra:

1. `https://<web-fqdn>/login` → admin e-poçtu və `SeedAdminPassword`
2. Başlıqdakı menyu → **Hesab təhlükəsizliyi** → iki mərhələli doğrulamanı aktivləşdirin (admin üçün tövsiyə olunur)
3. Parolu dəyişin: çıxış → "Şifrəni unutdum" (kod e-poçta gəlir)
4. **Admin paneli → Fakültələr və qruplar**: əvvəlcə fakültə, sonra qrupları yaradın. Produksiyada demo məlumat
   yoxdur, qeydiyyat forması isə qrup seçimi tələb edir — yəni qruplar yaradılmayana qədər tələbələr qeydiyyatdan
   keçə bilmir.
5. **Admin paneli → Semestr**: semestrin başlama tarixi və ilk həftənin növü (üst/alt).
6. **Admin paneli → Müəllimlər**: müəllim hesablarını burada yaradın (ad + e-poçt). Hər birinə dəvət məktubu gedir və
   şifrəni «Şifrəni unutdum» səhifəsində özləri təyin edir. Bundan sonra müəllimlər buludda fənn açıb dərs materialı
   yükləyə və sərbəst iş tapşırığı verə bilir.

## 6. Smoke test

```powershell
.\scripts\azure\smoke-test.ps1 -WebFqdn <web-fqdn>
```

Yoxlanılır: Web health (token store daxil), ana səhifədə API-dən gələn həftə məlumatı, CSP başlığı, `/login-2fa`,
`/security` → login, anonim `/admin` → 404, favicon. API xarici ingress-dədirsə, `-ApiFqdn` ilə onun health-i,
bağlı `/scalar` və `/openapi` də yoxlanılır.

## 7. Sonrakı deploy-lar

```powershell
.\scripts\azure\deploy.ps1 -ResourceGroup azmiu-rg -ImagePrefix ghcr.io/sizin-github-adiniz
```

Sıra: build + push → **migrate job (yeni image ilə)** → API → Web → smoke test. Miqrasiya uğursuz olarsa, app-lar
yenilənmir. Commit olunmamış dəyişiklik varsa, teqə `-dirty-<vaxt>` əlavə olunur.

GitHub Actions ilə: **Actions → Deploy (Azure Container Apps) → Run workflow**. Bunun üçün V7-dəki kimi OIDC tətbiqi
(`az ad app federated-credential create`, subject `repo:<owner>/<repo>:environment:production`), `production`
environment və bu dəyişənlər lazımdır:

| Variable | Dəyər |
|---|---|
| `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | OIDC tətbiqi |
| `AZURE_RESOURCE_GROUP` | `azmiu-rg` |
| `API_APP_NAME` / `WEB_APP_NAME` / `MIGRATE_JOB_NAME` | `azmiu-api` / `azmiu-web` / `azmiu-migrate` |
| `API_FQDN` | boş (API daxili ingress-dədir); `apiExternal=true` olanda API-nin FQDN-i |
| `WEB_FQDN` | Web-in FQDN-i |

Geri qayıtmaq:

```powershell
.\scripts\azure\rollback.ps1 -ResourceGroup azmiu-rg -AppName azmiu-web
.\scripts\azure\rollback.ps1 -ResourceGroup azmiu-rg -AppName azmiu-api
```

Miqrasiyalar geri qayıtmır. Rollback yalnız miqrasiya geri-uyumlu (additive) olduqda təhlükəsizdir.

## 8. Custom domain

```powershell
az containerapp show -g azmiu-rg -n azmiu-web --query properties.customDomainVerificationId -o tsv
# DNS: CNAME portal → <web-fqdn>, TXT asuid.portal → yuxarıdakı id
az containerapp hostname add -g azmiu-rg -n azmiu-web --hostname portal.SIZIN-DOMEN.az
az containerapp hostname bind -g azmiu-rg -n azmiu-web --hostname portal.SIZIN-DOMEN.az --environment azmiu-env --validation-method CNAME
```

Sonra `infra/student.bicepparam`-da `webCustomDomain` doldurub FAZA 2-ni təkrarlayın ki, məktublardakı linklər
(`Web__BaseUrl`) yeni ünvana aparsın.

### Axtarış sistemləri (SEO)

Müvəqqəti `*.azurecontainerapps.io` ünvanı qəsdən indeksləmədən kənardadır: `Seo:PublicBaseUrl` boş olduğu üçün
`robots.txt` → `Disallow: /`, `sitemap.xml` → 404. Rəsmi domenə keçdikdən **sonra** açın:

```powershell
az containerapp update -g azmiu-rg -n azmiu-web --set-env-vars Seo__PublicBaseUrl=https://portal.SIZIN-DOMEN.az
```

Yoxlama: `curl https://portal.SIZIN-DOMEN.az/robots.txt` cavabında `Sitemap:` sətri görünməlidir.

### API sənədləri

Sənədlər produksiyada bağlıdır (`/scalar` və `/openapi/*` qapalı). Lazım olsa yalnız Admin rolu üçün açın:

```powershell
az containerapp update -g azmiu-rg -n azmiu-api --set-env-vars API_DOCS_ENABLED=true
```

API daxili ingress-dədir, ona görə sənədlər internetdən onsuz da görünmür — ünvana mühit daxilindən baxılır.
`API_DOCS_VISIBILITY=public` yalnız API xarici ingress-ə çıxarılarsa məna kəsb edir və tövsiyə olunmur.

### Tələbə buludunun faylları

Dərs materialları və sərbəst işlər Storage hesabındakı privat `cloud` konteynerindədir. Bicep onu yaradır və API-nin
managed identity-sinə (`Storage Blob Data Contributor`) icazə verir; app-lara bu dəyişənlər qoyulur:

| Dəyişən | Dəyər |
|---|---|
| `Storage__Provider` | `AzureBlob` |
| `Storage__Blob__ServiceUri` | Storage hesabının blob endpoint-i |
| `Storage__Blob__Container` | `cloud` |

Anbar əlçatmaz olsa (yanlış ünvan, silinmiş icazə) `/health/startup` **Unhealthy** qaytarır və yeni revision trafik
almır. Vəziyyəti yoxlamaq:

```powershell
az storage blob list --account-name <storage-adı> --container-name cloud --auth-mode login -o table
```

Disk anbarı (`Storage:Provider=Local`) produksiyada yalnız volume ilə və `Storage:AllowLocalInProduction=true` ilə
qəbul olunur — Container Apps-da konteyner yenidən qalxanda fayllar itərdi, ona görə Azure-da həmişə Blob işlədilir.
Faylların ölçüsü: material ≤ 50 MB, sərbəst iş ≤ 25 MB (`CloudLimits`).

## 9. Dayandırma, işə salma, silmə

```powershell
.\scripts\azure\stop-start.ps1 -ResourceGroup azmiu-rg -Action stop
.\scripts\azure\stop-start.ps1 -ResourceGroup azmiu-rg -Action start
```

Dayandırılmış PostgreSQL üçün yalnız disk pulu gedir (~$4/ay). Azure onu **7 gündən sonra avtomatik işə salır**.

Kursolog ilə növbələşmək:

```powershell
# Kursolog-u dayandır, AZMİU-nu işə sal
& 'C:\Users\User\Desktop\Project V7\scripts\azure\stop-start.ps1' -ResourceGroup kursolog-rg -Action stop
.\scripts\azure\stop-start.ps1 -ResourceGroup azmiu-rg -Action start
```

Tam silmə (ikiqat təsdiqlə):

```powershell
.\scripts\azure\destroy.ps1 -ResourceGroup azmiu-rg
```

Key Vault purge protection ilə qorunur: silinəndən sonra ad 90 gün bərpa üçün saxlanılır. Yeni quruluşda başqa
`baseName` istifadə edin.

## 10. Monitorinq

```powershell
az containerapp logs show -g azmiu-rg -n azmiu-api --follow
az containerapp logs show -g azmiu-rg -n azmiu-web --type system
az containerapp job execution list -g azmiu-rg -n azmiu-migrate -o table
```

Büdcə xəbərdarlıqları (aylıq 20 USD-nin 25/50/75/90%-i) `budgetContactEmail`-ə gəlir.
