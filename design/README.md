# Dizayn prototipləri

Tətbiqə köçürülməzdən əvvəl yeni dizaynları brauzerdə yoxlamaq üçün işlək səhifələr. Prototiplər tətbiqin **öz**
`theme.css`, `site.css`, `pages.css`, şriftlərini və `app.js` faylını yükləyir, yəni tokenlər, komponentlər və tema
düyməsi tətbiqdəkinin eynisidir. Yeni olan hər şey prototipin öz qovluğundadır.

## Necə açmaq

```powershell
node design/serve.mjs
```

Sonra brauzerdə: <http://localhost:5390/design/ana-sehife/>

- Server heç bir paket tələb etmir və yalnız `design/` ilə `src/Azmiu.Web/wwwroot/` qovluqlarını, yalnız `127.0.0.1`-də göstərir.
- Başqa port: `$env:PORT=5391; node design/serve.mjs`
- Aşağı sol küncdəki **Prototip** paneli qonaq ↔ tələbə görünüşünü dəyişir (`?auth=in` ilə də açmaq olar).
  Tema başlıqdakı düymə ilə dəyişir.

## ana-sehife — UniAz miksi

UniAz-ın giriş bölməsinin quruluşu bizim palitra və komponentlərlə:

| Nə | Haradan |
|---|---|
| Üzən tünd naviqasiya pill-i (yapışqan, altında səhifə fonu ilə keçid) | UniAz |
| 40px yuvarlaq ağ hero kartı, fonda papaq nişanı | UniAz |
| Karusel: oxlar, nöqtələr | UniAz |
| AZMİU rəngləri (göy + narıncı, azmiu.edu.az) və loqo nişanı, açıq/tünd tema, Archivo + Onest şriftləri | bizim |
| Üst/alt həftə kartı, elan kartları, dərs sətirləri, CTA, footer | bizim (dəyişməyib) |

**Karusel 3 slayddır** və hamısı Home.razor-un artıq yüklədiyi məlumatdan qurulur:

1. İndiki hero + həftə kartı
2. Sancaqlanmış rəsmi elan (həftə kartının `tone-pri` variantı ilə)
3. Son tələbə elanı (`tone-acc` variantı ilə)

Karusel 7 saniyədən bir öz-özünə dəyişir. Siçan üstündə olanda, içində fokus olanda, tab gizli olanda və ya
"hərəkəti azalt" sistem ayarında dayanır. Həmçinin var: ← → klaviatura, telefonda sürüşdürmə. Pauza düyməsi
17 sentyabrda silindi — istifadəçi slaydı özü dəyişəndə (ox, nöqtə, klaviatura, sürüşdürmə) avtomatik keçid dayanır.
Gizli slaydlar `inert`-dir — onların linkləri Tab ilə seçilmir.

### Nəyə baxmaq lazımdır

- [ ] Açıq və tünd tema
- [ ] Qonaq və tələbə başlığı (Elan yarat, istifadəçi menyusu açılır)
- [ ] 1440 / 900 / 390 px en (planşetdə burger, telefonda düymələr alt-alta və oxlar gizli)
- [ ] Aşağı sürüşdürəndə pill yuxarıda qalır, məzmun onun üstündən görünmür
- [ ] Slaydların mətni: 2-ci slayddakı "Bütün fakültələr üçün" və 3-cü slayddakı çağırış cümləsi

### Tətbiq olundu — 16 sentyabr 2026

Prototip tətbiqə köçürülüb; bu qovluq istinad üçün qalır (dizaynı tətbiqdən ayrı sınamaq lazım olsa).
Hara nə getdi:

1. **CSS** — tokenlər → `theme.css`; `.az-header.is-pill` → `site.css`; hero kartı, karusel və
   `.az-week.tone-*` → `pages.css` (responsiv qaydalar mövcud `@media` bloklarına).
2. **JS** — karusel → `app.js`. Prototipdən bir fərqlə: vəziyyət DOM atributunda yox, `WeakMap`-də saxlanılır,
   çünki Blazor-un enhanced navigation-ı DOM-u serverdəki HTML ilə birləşdirəndə `is-active` və `inert`
   atributlarını sıfırlayır. `initCarousels()` həm ilk yüklənmədə, həm də `onPageChange`-də çağırılır.
3. **SiteHeader.razor** — `class="az-header is-pill"`.
4. **Home.razor** — hero `<section class="az-hero-card" data-carousel>` içindədir; elan slaydları
   `Shared/AnnouncementSlide.razor` komponenti ilə qurulur (sancaqlanmış rəsmi elan + ən yeni tələbə elanı).
   Məlumat yoxdursa, slayd da, nöqtəsi də göstərilmir.

Prototip fayllarında `data-when`, `proto-contents` və `proto-bar` qalır — tətbiqdə onların yerini
`AuthorizeView` tutur.

`data-when`, `proto-contents` və `proto-bar` yalnız prototip üçündür — tətbiqdə onların yerini `AuthorizeView` tutur.

## menyu — UniAz üslubunda başlıq menyusu

<http://localhost:5390/design/menyu/> (`?auth=in` — tələbə görünüşü)

uniaz.info-nun başlıq menyusu bizim pill, palitra və komponentlərlə. **19 sentyabr 2026-da tətbiq olundu** (aşağıda).
Prototip tətbiqin öz CSS və `app.js` fayllarını yükləyir; `menyu.css`-dəki qaydalar indi `site.css`-də də var.

| Nə | Haradan |
|---|---|
| Pill-in içində fonsuz ağ mətn linkləri, aktiv bölmənin altında xətt | UniAz (xətt bizim narıncı) |
| «Elanlar ▾» açılan menyusu: ağ kart, yuvarlaq künclər | UniAz |
| Mobil menyu pill-in altından açılan kartdır (yan panel deyil): «MENYU» başlığı, ikon lövhəsi + başlıq + alt yazı + ox, aktiv sətir rəngli, qruplar açılır, altda tam enli düymə | UniAz |
| Burger açılanda X-ə çevrilir, fon qaralır | UniAz |
| «Kömək ▾» (FAQ, əlaqə, məxfilik, qaydalar) — indi yalnız footer və mobil menyudadır | bizim |
| Kartın başında «↑ Üst həftə» nişanı, elan saylarını göstərmək | bizim |
| Hesab qrupu (avatar, qrup, oxunmamış bildiriş sayı) | bizim |

Menyunun özü üçün **yeni JavaScript yoxdur**: masaüstü menyuları `app.js`-in `data-dropdown` mexanizmi ilə açılır
(kənara klik və Esc bağlayır), mobil kart `data-mnav-open` / `setMobileNav()` ilə, qruplar isə
`<details name="az-mnav">` ilə işləyir (eyni anda bir qrup açıq qalır).

### Nəyə baxmaq lazımdır

- [ ] Açıq və tünd tema, qonaq və tələbə
- [ ] 1440 / 1100 px: tələbənin 5 linki (Ana səhifə, Cədvəl, Elanlar, Bulud, Kömək) sağ blokla toqquşmur
- [ ] 820 px (planşet): kart burgerin altında sağdadır, başlıqdakı düymələr kartda təkrarlanmır
- [ ] 390 px: kart ekrana sığmayanda öz içində sürüşür, arxadakı səhifə sürüşmür
- [ ] Klaviatura: menyu açılanda fokus birinci sətrə keçir, Esc bağlayır və fokusu burgerə qaytarır
- [ ] Mətnlər: sətirlərin alt yazıları («Qrup cədvəli, təqvim və PDF» və s.)

### Tətbiq olundu — 19 sentyabr 2026

1. **site.css** — `menyu.css`-in `→ site.css` bölmələri; köhnə yan panelin (`.az-mnav-head`, `-scroll`, `-me`, `-auth`,
   `-sec`, `-foot`) qaydaları silindi. `.az-nav a` seçiciləri `.az-nav > a` oldu. `.az-nav` loqo ilə sağ blokun arasında
   ortalanır. 1240 px-dən dar ekranda başlıqdakı «Elan yarat» yalnız ikondur — admin hüququ tələbəyə/müəllimə əlavə
   verilir və naviqasiyada 6 link olur (1081 px-də də sığır).
2. **app.js** — `setMobileNav()` fokusu `.az-mnav-row`-a verir; `resize` həddi 960 → 1080.
3. **SiteHeader.razor** — «Elanlar ▾» və «Kömək ▾», mobil kart (`<nav class="az-mnav">`); bölmədə olanda trigger
   `is-current` alır, mobil qrup isə açıq gəlir. Admin «Admin paneli» sətrini, müəllim hesab qrupunda «Mənim cədvəlim»-i görür.
4. **Məlumat** — `Services/SiteHeaderData.cs`: həftə hamı üçün 5 dəqiqə, elan sayları istifadəçi üzrə 60 saniyə Web-in
   yaddaşında saxlanılır (API keşi yalnız anonim sorğulara işləyir, başlıq isə hər səhifədə — interaktiv səhifədə iki
   dəfə — çəkilir). Elan yaradılanda həmin istifadəçinin sayları təmizlənir (`AnnouncementCreate`).
5. **Testlər** — `HeaderMenuTests` (masaüstü menyu sayları və keçid; telefon kartı: fokus, Esc, qrup, keçiddən sonra bağlanır).

Bilinən: interaktiv səhifədə (Elanlar, Cədvəl, Profil…) dövrə qoşulan an Blazor başlığı yenidən çəkir — həmin ilk
saniyədə açılmış menyu bağlanır. İstifadəçi menyusunda da belədir; sonra açılan menyu açıq qalır.

`data-when`, `proto-contents` və `proto-bar` yalnız prototip üçündür — tətbiqdə onların yerini `AuthorizeView` tutur.

## xidmetler — UniAz-ın «Xidmətlərimiz» bölməsi

<http://localhost:5390/design/xidmetler/> (`?auth=in` — tələbə görünüşü)

uniaz.info ana səhifəsindəki «Xidmətlərimiz» hissəsi bizim xidmətlərlə. **19 sentyabr 2026-da tətbiq olundu** (aşağıda) —
indi kartları admin «Sayt məzmunu» bölməsində dəyişir; prototip ilkin dizayn üçün istinad kimi qalır (4 kartla).

| Nə | Haradan |
|---|---|
| Mərkəzdə başlıq: seyrək hərfli «XİDMƏTLƏR», qısa xətt, iri başlıq | UniAz (xətt bizim narıncı) |
| Böyük kartlar yığını: masaüstündə yapışqan, hər növbəti kart əvvəlkinin 16 px aşağısında onun üstünə çıxır; örtülən kart kiçilir və qaralır | UniAz |
| Hər kartın öz pastel rəngi və o rəngdə dairəvi düymə (oxla) | UniAz (rənglər bizim tokenlər: göy, narıncı, yaşıl, loqonun göyü) |
| Telefon və planşetdə kartlar sadəcə alt-alta, yalnız mətn | UniAz |
| Kartın sağında tətbiqin öz komponentlərindən «ekran»: həftə kartı + dərslər, təqvim günü, elan kartları, bulud faylları, bildirişlər | bizim |
| Nömrə nişanı (01 · Cədvəl) və qısa üstünlük nişanları | bizim |

### Tətbiq olundu — 19 sentyabr 2026

Qərarlar: bölməni **yalnız qonaq** görür (daxil olmuş istifadəçi bu imkanlardan onsuz da istifadə edir) və **beşinci kart —
«Bildirişlər»** (→ `/register`) əlavə olundu. Eyni gün Project V7-nin ana səhifə quruluşu da köçürüldü: «Haqqımızda»
(bloklar + bazadan sayılan rəqəmlər), rəylər (əvvəlcədən boş) və FAQ — hamısı V7 kimi admin paneldən dəyişir.

1. **Məzmun bazadadır** — `ServiceCards`, `AboutBlocks`, `Testimonials`, `FaqItems` cədvəlləri (`AddSiteContent` miqrasiyası),
   mətnlər `SiteSettings`-də «Home:» açarları ilə. İlkin məzmunu `SiteContentDefaults` bir dəfə yazır (produksiyada migrate
   işi ilə), admin silsə geri gəlmir. API: `GET /api/site-content/home` (public, keşlənir) və admin CRUD — `SiteContentController`.
2. **pages.css** — `xidmetler.css`-in bölmələri, üstəgəl «Haqqımızda», rəqəmlər, rəylər və ana səhifə FAQ-ı.
3. **app.js** — `initServiceStacks()` (ilk yüklənmə və `onPageChange`), `scroll`/`resize`/`focusin` dinləyiciləri bir dəfə.
4. **Web** — `Components/Home/` (`ServiceStack`, `ServiceVisualView`, `HomeAbout`, `HomeTestimonials`, `HomeFaq`),
   `Shared/Highlighted` (başlığın vurğulanan sözü), admin `SiteContentPanel` + ümumi `SiteItemsEditor`.
5. **Testlər** — `SiteContentTests` (API) və `HomeContentTests` (E2E: qonaq/tələbə görünüşü, admin başlığı dəyişir və rəy əlavə edir).

## sriftler — başlıq şriftinin seçimi

<http://localhost:5390/design/sriftler/>

Eyni hero müxtəlif başlıq şriftləri ilə: yuxarıdakı düymələr (və ya ← →) ilə dəyişir, yuxarıda "Ə ə" iri
şəkildə göstərilir. Səbəb: əvvəlki **Source Serif 4**-də böyük **Ə** tərs "E" kimi oxunurdu.

**Seçilən: Archivo** (16 sentyabr 2026 tətbiq olundu) — müasir qrotesk, Ə düzgün dairəvidir, mətndəki Onest
ilə kontrast yaradır və faylı serifdən 3 dəfə yüngüldür (67 KB / 223 KB). Digər variantlar (Onest, Plus
Jakarta Sans, Schibsted Grotesk, Unbounded) səhifədə qalır — başqasına keçmək `theme.css`-dəki `--kd-display`
sətrini və `fonts.css`-dəki iki `@font-face` blokunu dəyişməkdir.
