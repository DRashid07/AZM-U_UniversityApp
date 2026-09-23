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

## mobil — telefon görünüşü

> **22 sentyabr 2026-da `mobil-sayt` ilə əvəz olundu** — istifadəçi bu variantı telefonda «tətbiq dizaynı» saydı,
> sayt üçün yeni görünüş istədi. Aşağıdakı mətn tarixçə üçün qalır.

<http://localhost:5390/design/mobil/> (`?auth=out` — qonaq görünüşü). **Telefon prototipidir:** brauzerdə cihaz
rejimini açın (F12 → telefon ikonu, 390 × 844) və ya pəncərəni 720 px-dən dar edin.

Səbəb: telefonda bütün naviqasiya yalnız yuxarıdakı burgerdən keçirdi — hər keçid üçün əl ekranın yuxarısına
uzanır, açılan kart isə (6 sətir + alt yazılar + hesab qrupu) 390 px-lik ekrana sığmır və sürüşdürülməli olurdu.
Səhifələrin özü isə masaüstü quruluşunu kiçildirdi: cədvəl altı kart, elanlar sətirlərə bölünmüş filtrlər.

| Nə | Haradan |
|---|---|
| Alt naviqasiya zolağı: Ana səhifə · Cədvəl · Elanlar · Bulud (qonaqda Giriş) · Menyu | yeni (iOS/Android tətbiq üslubu) |
| Menyu aşağıdan qalxan lövhədir: tutacaq, barmaqla dartıb bağlamaq, yapışqan baş və alt | yeni |
| Menyunun içi: hesab sətri + 4 tez əməl lövhəsi + bir sətirlik bölmələr (say sağda nişanda) + «Kömək» çipləri | yeni (sətirlərin ikon lövhəsi və dili UniAz menyusundan qalır) |
| Başlıq aşağı sürüşəndə gizlənir, yuxarı sürüşəndə qayıdır; burgerin yerində üst/alt həftə nişanı | yeni |
| «İndi gedən dərs» kartı: qalan vaxt, zolaq, növbəti dərs — pill/footer ilə eyni göy qradiyent | yeni |
| Həftə lenti (B.e … Ş, nöqtələr para sayıdır) | yeni |
| Cədvəl telefonda bir gündür: lentdən seçilir, sağa-sola sürüşdürülür, «Bütün həftəyə bax» köhnə görünüşü açır | yeni |
| Qrup seçimi, ixrac və elan filtrləri açılan menyu yox, alt lövhədir | yeni |
| Elanlarda yapışqan axtarış, üfüqi çip lenti və üzən «Elan yarat» düyməsi | yeni |
| Rənglər, tokenlər, kart/pill/nişan komponentləri, açıq-tünd tema, Archivo + Onest | bizim (dəyişməyib) |
| Planşet (721–1080 px) və masaüstü | **dəyişmir** — bütün yeni qaydalar `@media (max-width: 720px)` içindədir |

### Qərar verilməli olanlar

1. **Alt zolağın 4-cü yeri:** indi «Bulud» (tələbə/müəllim), qonaqda «Giriş». Alternativ: «Bildirişlər».
2. **Menyuda alt yazılar:** telefonda gizlənir (sətir 50 px), planşetdə qalır. Hamısını saxlamaq da olar — lövhə
   o zaman sürüşür.
3. **«Elanlar» və «Kömək» qrupları** telefonda açılmır: alt bölmələr elanlar səhifəsinin öz tablarındadır,
   kömək isə çip sətridir. Köhnə `<details>` qruplarını saxlamaq variantı da var.
4. **Başlığın gizlənməsi** (aşağı sürüşəndə) — istəmirsinizsə, bir CSS qaydası ilə söndürülür.
5. Qonaq telefonda başlıqda «Daxil ol / Qeydiyyat» görmür (indiki `az-hide-sm` qaydası) — onların yeri alt
   zolaqdakı «Giriş» və menyudakı lövhələrdir.

### Nəyə baxmaq lazımdır

- [ ] 390 px və 360 px: menyu lövhəsi sürüşmədən sığır, ekranın altındakı düymələr barmaqla rahat çatılır
- [ ] Açıq və tünd tema, qonaq və tələbə
- [ ] Aşağı sürüşəndə başlıq gizlənir, yapışqan filtr zolağı yuxarı qalxır, alt zolaq yerində qalır
- [ ] Lövhəni tutacaqdan aşağı dartmaq bağlayır; pərdə və Esc də bağlayır
- [ ] Cədvəldə gün lentini və sağa-sola sürüşdürməyi yoxlayın; şənbə (dərssiz gün) vəziyyəti
- [ ] 820 px (planşet) və 1440 px: hər şey əvvəlki kimidir — alt zolaq, lövhə və «indi» kartı görünmür
- [ ] Mətnlər: «İndi gedir / 42 dəqiqə qalıb», bölmə adları (BÖLMƏLƏR, HESAB, KÖMƏK), tez əməl lövhələrinin adları

### Tətbiq ediləndə hara nə gedir

1. **`App.razor`** — viewport meta-sına `viewport-fit=cover` (təhlükəsiz sahə hesablansın).
2. **`site.css`** — `mobil.css`-in `→ site.css` bölmələri: ölçü dəyişənləri, başlığın telefon variantı,
   `.az-tabbar`, `.az-mnav`-ın lövhə variantı, `.az-sheet`.
3. **`pages.css`** — `→ pages.css` bölmələri: `.az-now`, `.az-daystrip`, `.az-subbar`, cədvəlin bir gün
   görünüşü, elan kartı və `.az-fab`, formalar (16 px input, yapışqan əməl zolağı) və `.az-table.is-cards`.
4. **`app.js`** — `mobil.js`-in ilk üç bölməsi: sürüşmə (başlığın gizlənməsi), lövhəni dartıb bağlamaq,
   `data-sheet` lövhələri. Gün lenti/paneli `initDayPane()` kimi `onPageChange`-ə də bağlanmalıdır.
5. **`SiteHeader.razor`** — alt zolaq (`.az-tabbar`, `Section`-a görə aktiv), başlıqdakı həftə nişanı,
   menyuda: tutacaq, hesab sətri linkdir, tez əməllər, bölmə adları, say nişanları, «Kömək» çipləri,
   altda tema + çıxış. Sayları `SiteHeaderData` onsuz da verir.
6. **`Home.razor`** — `.az-now` kartı (bugünkü dərslərdən: indiki/növbəti para) və `.az-daystrip`.
7. **`Schedule.razor`** — telefonda `.az-subbar` + gün paneli; qrup/həftə seçimi və ixrac lövhələrə keçir.
8. **`Announcements.razor`** — yapışqan axtarış zolağı, filtr lövhəsi, `.az-fab`.
9. **Testlər** — `HeaderMenuTests`-ə telefon ölçüsündə: alt zolaqdan keçid, lövhənin açılıb-bağlanması,
   cədvəldə gün dəyişmə.

### Tətbiq olundu — 21 sentyabr 2026

Prototip tətbiqə köçürüldü; bu qovluq istinad üçün qalır. Hara nə getdi:

1. **`App.razor`** — viewport meta-sına `viewport-fit=cover`.
2. **`site.css`** — sonunda «TELEFON (≤ 720 px)» bölməsi: ölçü dəyişənləri (`--az-tabbar-h`, `--az-safe-b`,
   `--az-sub-top`), başlığın telefon variantı və gizlənməsi, `.az-tabbar`, `.az-mnav`-ın lövhə variantı,
   ixrac menyusunun lövhəyə çevrilməsi. Menyunun köhnə `<details>` qaydaları (`.az-mnav-group`, `.az-mnav-sub`,
   `.az-mnav-kicker`) silindi; yerinə `.az-mnav-grab`, `.az-mnav-close`, `.az-mnav-sec`, `.az-mnav-quick`,
   `.az-quick-tile`, `.az-mnav-chips`, `.az-mnav-foot`, `.az-mnav-row .n` gəldi.
3. **`pages.css`** — sonunda eyni adlı bölmə: `.az-now`, `.az-daystrip`, cədvəlin bir gün görünüşü və `.az-day-nav`,
   dərs sətrinin/elan kartının telefon ölçüləri, `.az-fab`, 16 px input. Ana səhifə və cədvəl telefonda
   `display: flex` + `order` ilə yenidən sıralanır (`.az-home`, `.az-sched`).
4. **`app.js`** — dörd yeni hissə: sürüşəndə başlığın gizlənməsi (`html[data-chrome]`), lövhəni barmaqla dartıb
   bağlamaq, günü sağa-sola sürüşdürmək (seçilmiş kartdakı ‹ › düyməsinə klikləyir) və `initNowCard()` geri sayımı.
   `setMobileNav()` fokusu indi ilk mənalı yerə verir (qonaqda «Daxil ol» lövhəsi).
5. **`SiteHeader.razor`** — alt naviqasiya zolağı (beş yer: qonaqda «Giriş», yalnız-admin hesabda «Admin»),
   başlıqdakı üst/alt həftə nişanı, menyu lövhəsi: tutacaq, hesab sətri (profilə link), dörd tez əməl,
   «Bölmələr / Hesab / Kömək» bölmələri, say nişanları, çiplər, altda tema + çıxış.
6. **`Home.razor`** — `.az-now` kartı (indi gedən dərs, yoxsa bu gün qalan ilk dərs; geri sayım serverin verdiyi
   dəqiqədən sayılır, cihazın saatından asılı deyil) və günlər lenti (`?day=N` ilə cədvələ keçir).
7. **`Schedule.razor`** — `?day=` parametri, `_day` (telefonda göstərilən gün), günlər lenti və hər gün kartında
   ‹ › düymələri. Gün seçimi Blazor-un vəziyyətindədir — enhanced navigation onu sıfırlamır.
8. **`Announcements.razor`** — üzən «Elan yarat» düyməsi (`.az-fab`).
9. **`SemesterCalendar`** — `DayShortNames` / `DayShort(int)` (B.e, Ç.a, Ç, C.a, C, Ş).
10. **Testlər** — `HeaderMenuTests`: telefonda alt zolaq + lövhə (qonaq: fokus, Esc, çiplə keçid; tələbə: hesab
    sətri, tez əməllər, saylar, keçiddə bağlanma) və cədvəldə bir gün + ox/lent ilə gün dəyişmə.
    Unit 206, E2E 32 — hamısı keçir.

**Prototipdən fərqlər (qərar):**

- **Qrup seçimi lövhə deyil** — fakültə/qrup telefonda da `<select>` olaraq qalır: iOS və Android onları öz
  seçici pəncərəsi ilə açır, bu isə lövhədən rahatdır. Alət kartı yığcamlaşdırıldı (etiketlər gizli, iki sütun).
- **Elanların filtr lövhəsi qoyulmadı** — kateqoriya çipləri artıq üfüqi lentdir, əlavə lövhə lazım olmadı.
  Axtarış zolağı da yapışqan deyil (yapışqan başlıq + zolaq telefonda ekranın üçdə birini yeyirdi).
- **Admin cədvəlləri** hələ də üfüqi sürüşür (`.az-table.is-cards` tətbiq olunmadı) — hər `<td>`-yə `data-label`
  lazımdır, bu ayrıca işdir.
- **«İndi gedən dərs» kartı** yalnız dərs günü və dərs saatlarında görünür; axşam və ya dərssiz gündə göstərilmir.

**Yol boyu düzəldilən səhv:** `pages.css`-dəki ikinci `.az-stats` (ana səhifənin «Haqqımızda» rəqəmləri) birincisini
üstələyirdi və **elanlar səhifəsindəki saylar göy qradiyent bloka çevrilirdi**. İndi o blok `.az-home-stats`-dır
(`HomeAbout.razor` da yeniləndi).

### Prototipdə tapılan səhv (21 sentyabrda düzəldildi)

`pages.css`-də **`.az-stats` iki dəfə təyin olunmuşdu**: siyahı başlığındakı kiçik rəqəmlər və ana səhifənin
«Haqqımızda» rəqəmləri (göy qradiyent kart). İkincisi sonra gəldiyi üçün elanlar səhifəsindəki saylar da
qradiyent bloka çevrilirdi. İndi ana səhifənin bloku `.az-home-stats`-dır.

`data-when`, `data-screen`, `proto-bar` və `mobil.js`-in "yalnız prototip" bölməsi tətbiqə köçürülmür —
orada `AuthorizeView` və Blazor-un öz məlumatı olacaq.

## mobil-sayt — telefonda veb-sayt görünüşü

<http://localhost:5390/design/mobil-sayt/> (`?auth=out` — qonaq, `?screen=schedule` / `?screen=announcements` — digər
ekranlar). Bu da **telefon prototipidir**: cihaz rejimini açın (390 × 844) və ya pəncərəni 720 px-dən dar edin.
Aşağıdakı **Prototip** panelində qonaq/tələbə və ekranlar (Ana · Cədvəl · Elanlar) dəyişir.

Səbəb: `mobil` (21 sentyabrda tətbiq olundu) telefonu **tətbiq** kimi qurmuşdu — alt naviqasiya zolağı, aşağıdan qalxan
lövhə, üzən düymə, sürüşəndə gizlənən başlıq, sağa-sola sürüşdürülən bir gün. Brauzerdə açılan sayt üçün bu yad görünür.
Bu variant **eyni məlumatı və funksiyaları** saxlayır, amma veb-saytın dili ilə verir.

| Tətbiq üslubu (`mobil`, indi tətbiqdədir) | Sayt üslubu (`mobil-sayt`) |
|---|---|
| Alt naviqasiya zolağı (5 ikon) | Yoxdur. Naviqasiya yuxarıdadır: tam enli göy başlıq + «☰ Menyu» yazılı düymə |
| Üzən pill, aşağı sürüşəndə gizlənir | Tam enli başlıq həmişə yerindədir; üstündə nazik **üst məlumat zolağı** (üst/alt həftə + tema) — səhifə ilə yuxarı gedir |
| Menyu aşağıdan qalxan lövhədir: tutacaq, dartıb bağlamaq, tez əməl lövhələri | Başlığın altından açılan **sayt menyusu**: elan axtarışı, iri mətn linkləri, «+» ilə açılan alt bölmələr (Elanlar, Kömək), alt xətli linkləri olan hesab bloku, altda universitetin telefonu/e-poçtu/ünvanı, sosial şəbəkələr və tema |
| Qonaq başlıqda heç nə görmür, «Giriş» alt zolaqdadır | Qonaq başlıqda **«Daxil ol»** görür, «Qeydiyyat» menyudadır |
| «İndi gedən dərs» — göy qradiyent kart | Başlığın altında nazik yaşıl **canlı zolaq** («● İNDİ GEDİR · 42 dəqiqə qalıb»), altında irəliləmə xətti |
| Hero karuseli, həftə kartı | Hero tam enli ağ zolaqdır, karusel telefonda dayanır, həftə kartı gizlənir (həftə üst zolaqdadır) |
| Günlər lenti + bir gün, sağa-sola sürüşdürmək | Cədvəl **bütün həftədir** (günlər alt-alta), yuxarıda yapışqan **«Günə keç»** lövbər linkləri — oxunan gün narıncı xətlə işarələnir |
| Hər dərs ayrı kartdır | Günün dərsləri bir ağ blokdadır, sətirlər arasında xətt var; dərsin növü rəngli kiçik başlıqdır |
| Tez əməl lövhələri (menyuda) | Ana səhifədə **«Tez keçidlər»** link siyahısı (PDF, təqvim, bulud, bildirişlər) |
| — | Qonaq üçün ana səhifədə **«Qrupunun cədvəlini tap»** forması (adi GET forması, JS yoxdur) |
| Elan kartları, üzən «Elan yarat» | Elanlar **xəbər siyahısıdır**: tam enli ağ zolaq, SANCAQLANIB · RƏSMİ · TƏDRİS başlıq sətri, şəkil başlığın üstündə; «Elan yarat» başlıqda adi düymədir; tablar alt xətlidir |
| — | Daxili səhifələrdə **çörək qırıntısı** (Ana səhifə / Dərs cədvəli / 844A5), linklər alt xətlidir |
| — | Footer-də **«Səhifənin əvvəlinə qayıt»**, linklər iki sütunda; bütün ölçülərdə klaviatura üçün **«Məzmuna keç»** |
| Rənglər, tokenlər, Archivo + Onest, açıq/tünd tema | **dəyişmir** |
| Planşet (721–1080 px) və masaüstü | **dəyişmir**. Yeganə istisna menyunun içidir (eyni markup) — planşetdə o yenə burgerin altındakı kartdır |

**Markup-ın çoxu olduğu kimi qalır.** Cədvəl, elanlar, dərs sətri, həftə kartı, «indi» kartı və footer tətbiqin indiki
markup-ıdır — yalnız telefon CSS-i dəyişir. Yeni markup bunlardır: üst zolaq, «Menyu» yazısı, sayt menyusu, çörək qırıntısı,
«Günə keç», «Tez keçidlər», «Cədvəlini tap», «Bütün həftənin cədvəli» linki, «yuxarı qayıt», «məzmuna keç».

**Yol boyu tapılan səhv (indiki tətbiqdə də var):** cədvəldə telefonda həftə seçimi (Üst/Alt/Hamısı) yarım endə sıxılır.
`pages.css`-dəki `.az-sched-tools .az-field:nth-of-type(3)` qaydası `<div>`-ə düşmür, çünki sahələr `label, label, div`-dir
(`nth-of-type` teq üzrə sayır). Prototipdə `> div.az-field` ilə düzəldilib.

### Qərar verilməli olanlar

1. **«Tez keçidlər» və «Qrupunun cədvəlini tap»** indi yalnız telefondadır. Masaüstündə də göstərmək olar (xüsusən qonağın formasını).
2. **Çörək qırıntısı** yalnız telefondadır. Masaüstündə də faydalıdır (bir CSS qaydası).
3. **Hero karuseli** telefonda dayanır, yalnız 1-ci slayd görünür (elan slaydları aşağıdakı lentdə onsuz da var). Saxlamaq da olar.
4. **Üst məlumat zolağı** yalnız telefondadır. Alternativ: həftəni başlıqdakı kiçik nişanda saxlamaq (zolaqsız 36 px qazanılır).
5. **«İndi gedən dərs» zolağı** ana səhifənin ən başındadır. Alternativ: hero-dan sonra, «Bu günün dərsləri» bölməsinin içində.
6. **Kateqoriya çipləri** elanlarda üfüqi lent olaraq qalıb. Alternativ: açılan «Kateqoriya ▸» filtri (`<details>`) — amma o masaüstünü də dəyişir.

### Nəyə baxmaq lazımdır

- [ ] 390 və 360 px: üfüqi sürüşmə yoxdur (yoxlanıb: 0 px), başlıqda «Daxil ol» + «Menyu» sığır
- [ ] Açıq və tünd tema, qonaq və tələbə
- [ ] Menyu: aşağı sürüşdürüb açanda da başlığın altından açılır; Esc bağlayır, fokus burgerə qayıdır; «Elanlar +» açılır, eyni anda bir qrup açıq qalır
- [ ] Cədvəl: «Günə keç» başlığın altında yapışır, linklər günə hamar sürüşdürür, oxunan gün narıncı xətlə işarələnir; «Bu gün» narıncıdır
- [ ] Ana səhifədə «Bütün həftənin cədvəli» cədvəlin bugünkü gününə (`#gun-2`) aparır
- [ ] Elanlar: tablar alt xətlidir, şəkilli elanda şəkil başlığın üstündədir, səhifələmə düymələri kənarlardadır
- [ ] 820 px (planşet): menyu sağda kartdır, sətirlər yeni görünüşdədir; 1440 px: heç nə dəyişməyib
- [ ] Mətnlər: «Səhifənin əvvəlinə qayıt», «Qrupunun cədvəlini tap», «Tez keçidlər», «Günə keç»

### Tətbiq ediləndə hara nə gedir

1. **Silinir** (`site.css` və `pages.css`-in «TELEFON (≤ 720 px) — design/mobil» bölmələrindən): `.az-tabbar`, `.az-mnav`-ın lövhə
   variantı və `.az-mnav-grab/-quick/-chips/-sec`, gizlənən başlıq (`data-chrome`), `.az-header-week`, `.az-fab`, `.az-daystrip`,
   `.az-day-nav`, bir gün filtri (`.az-days > .az-day.is-on`), ixrac lövhəsi, `--az-tabbar-h` və `--az-sub-top` dəyişənləri.
   `sayt.css`-in «ləğv» bölməsi köçürülmür — bu qaydalar sadəcə yox olur.
2. **`site.css`** — `sayt.css`-in `→ site.css` bölmələri: `--az-head-h`, `.az-skip`, `.az-topbar`, başlığın telefon variantı və
   `.az-burger-label`, `.az-sitenav` (telefon + planşet), `.az-crumbs`, `.az-linklist`, footer və `.az-totop`.
3. **`pages.css`** — `→ pages.css` bölmələri: hero zolağı, `.az-now`-ın zolaq variantı, «Bu gün» bölməsi, `.az-more`,
   `.az-quicklinks` / `.az-finder`, dərs sətri, cədvəl (callout, forma, ixrac menyusu, `.az-jump`, günlər) və elanlar.
   `.az-home > .az-now` `order: -5` alır, qalan `order` qaydaları silinir; `.az-sched` artıq flex deyil.
4. **`app.js`** — silinir: sürüşəndə başlığın gizlənməsi, lövhəni dartıb bağlamaq, günü sağa-sola sürüşdürmək.
   Əlavə olunur: `sayt.js`-in ilk iki bölməsi. Menyunun yeri (`--az-menu-top`) və fokusu `setMobileNav()`-ə keçir, bağlayan
   seçici `.az-mnav a, .az-sitenav a` olur; `initJumpNav()` (oxunan gün, hamar keçid) `onPageChange`-ə də bağlanır.
   Karusel: `initCarousels()` telefonda (≤ 720 px) avtomatik keçidi başlatmır — yoxsa `inert` görünən 1-ci slayda düşər.
   `initNowCard()` dəyişmir.
5. **`SiteHeader.razor`** — başda `.az-skip` və `.az-topbar` (`_week` onsuz da var). «Daxil ol»-dan `az-hide-sm` götürülür
   (yerinə `az-header-login`), burgerə `<b class="az-burger-label">Menyu</b>` əlavə olunur, alt zolaq silinir. `.az-mnav` →
   `.az-sitenav`: axtarış (`GET /announcements?q=`), `<details name="az-sitenav">` qrupları (bölmədə olanda `open`), hesab bloku,
   `University.cs`-dən əlaqə və sosial şəbəkələr. Sayları `SiteHeaderData` onsuz da verir.
6. **`Home.razor`** — `.az-today`-ə `id="bu-gun"` və sonda `.az-more` (`/schedule/…#gun-N`); `.az-quicklinks` (daxil olmuş) və
   `.az-finder` (qonaq; qruplar fakültə üzrə `<optgroup>`-da, `GET /schedule?group=ID`); günlər lenti silinir.
7. **`Schedule.razor`** — `.az-crumbs`, `.az-jump` (`Days`-dən, bu gün `is-today`), hər `.az-day`-ə `id="gun-N"`. Günlər lenti,
   `_day`, `?day=` və ‹ › düymələri silinir (köhnə `?day=N` linklərini `#gun-N`-ə yönləndirmək olar).
8. **`Announcements.razor`** — `.az-crumbs`; üzən düymə (`.az-fab`) silinir; qonaqda `.az-list-hero-note`.
9. **Digər səhifələr** — daxili səhifələrə (`Profile`, `Cloud`, `Faq`, `Contact`, elan detalı…) `.az-crumbs`; `SiteFooter.razor`-a `.az-totop`.
10. **Testlər** — `HeaderMenuTests`-in telefon hissəsi: alt zolaq və lövhə yerinə sayt menyusu (açılır, fokus ilk linkdədir, Esc,
    «Elanlar» qrupu, keçiddə bağlanır), qonaqda başlıqda «Daxil ol»; cədvəldə bütün günlər görünür və «Günə keç» linki günə aparır.

### Tətbiq olundu — 22 sentyabr 2026

Prototip tətbiqə köçürüldü; bu qovluq istinad üçün qalır. Açıq qərarlara cavab verilmədi — prototipdəki seçimlər
saxlanıldı (tez keçidlər, qonağın forması və çörək qırıntısı yalnız telefonda; karusel telefonda dayanır; üst zolaq var;
«indi» zolağı ən başda; çiplər üfüqi lentdir). Hara nə getdi:

1. **`site.css`** — köhnə `.az-mnav` menyusu və «TELEFON — design/mobil» bölməsi silindi. Yerinə `.az-sitenav` (telefon +
   planşet) və sonda «TELEFON — design/mobil-sayt»: `--az-head-h`, `.az-skip`, `.az-topbar`, başlığın telefon variantı,
   `.az-burger-label`, `.az-crumbs`, `.az-linklist`, footer və `.az-totop`. `--az-topbar-bg` → `theme.css`.
2. **`pages.css`** — köhnə telefon bölməsi (kart kimi «indi», günlər lenti, bir gün, `.az-fab`) yenisi ilə əvəz olundu.
   Hamısı `@media screen and (max-width: 720px)` içindədir: A4 vərəqin eni də 720 px-dən dardır, çapa qarışmasın.
   Çap siyahısına `.az-topbar`, `.az-sitenav`, `.az-skip`, `.az-crumbs`, `.az-jump` əlavə olundu.
3. **`app.js`** — silindi: gizlənən başlıq, lövhəni dartmaq, günü sürüşdürmək. Əlavə: `placeMobileNav()` (menyu başlığın
   altından), fokus `.az-sitenav-link`-ə; «məzmuna keç», «yuxarı qayıt» və «günə keç» klikləri capture fazasında tutulur;
   `syncJumpNav()` oxunan günü işarələyir; karusel ≤ 720 px-də 1-ci slaydda qalır və avtomatik keçmir.
4. **`SiteHeader.razor`** — `.az-skip`, `.az-topbar` (həftə + tema), «Daxil ol» telefonda da görünür, burgerdə «Menyu»
   yazısı, alt zolaq silindi, `.az-mnav` → `.az-sitenav`. **`SiteFooter.razor`** — `.az-totop` (düymədir).
5. **`Shared/Breadcrumbs.razor`** (yeni) — cədvəl, elanlar, elan detalı/yaratma, bulud, bildirişlər, profil, təhlükəsizlik,
   FAQ, əlaqə, məxfilik, qaydalar və admin səhifələrində.
6. **`Home.razor`** — günlər lenti silindi; «Bu gün» bölməsinə `id="bu-gun"` və «Bütün həftənin cədvəli» (`#gun-N`);
   `.az-quicklinks` (PDF və təqvim cədvəl səhifəsindəki ixracın eynisi) və qonağa `.az-finder` (fakültələr üzrə `<optgroup>`).
7. **`Schedule.razor`** — `.az-jump`, günlərə `id="gun-N"`; günlər lenti, `_day`, `PickDay`, `MoveDay` və ‹ › düymələri
   silindi. Köhnə `?day=N` linki ilk render-də həmin günə sürüşür.
8. **`Announcements.razor`** — üzən düymə silindi (başlıqdakı «Elan yarat» telefonda görünür).
9. **Testlər** — `HeaderMenuTests`-in telefon hissəsi yenidən yazıldı: sayt menyusu (başlığın altında, fokus, Esc, «Kömək»
   qrupu, keçiddə bağlanır, çörək qırıntısı), hesab bloku və saylar, qonağın «cədvəlini tap» forması, bütün həftə və «Günə
   keç» (ünvan cədvəldə qalır). Unit 206, E2E 33 — hamısı keçir.

**Yol boyu tapılanlar:**

- `<base href="/">` səbəbindən təkcə `#gun-5` olan link **və** `history.replaceState(..., '#gun-5')` ünvanı `/#gun-5`-ə,
  yəni ana səhifəyə çevirirdi. Linklər tam yolla yazılır, `replaceState` də `location.pathname + search + hash` ilə.
- Uzun fakültə adı («İnformasiya texnologiyaları və idarəetmə fakültəsi») elan nişanında böyük hərflə 403 px olurdu və
  telefonda səhifəni 30 px üfüqi sürüşdürürdü — nişan indi sətrə keçir (`white-space: normal`). Prototipdə belə ad yox idi.
- Cədvəldə həftə seçimi yarım endə sıxılırdı (`nth-of-type` səhvi) — `> div.az-field` ilə düzəldi.

`data-when`, `data-screen`, `data-nav`, `proto-bar` və `sayt.js`-in "yalnız prototip" bölməsi tətbiqə köçürülmür.

## kecidler — səhifə keçidləri və açılış animasiyaları

<http://localhost:5390/design/kecidler/> — telefonda da, masaüstündə də baxmaq olar. Sağ aşağıdakı **Keçidlər** panelində
versiya, **serverin cavab vaxtı** (120 ms / 450 ms / 1,5 s) və «hərəkəti azalt» dəyişir; «İlk açılış» səhifəni yenidən
yükləyir. Ünvanla da açmaq olar: `?v=C&net=1500&page=schedule`.

Məqsəd: klikdən sonra «gözləmə» hissi olmasın. Prototip Blazor-un enhanced navigation-ını təqlid edir: klik → server cavabı
(paneldəki gecikmə) → `<main>` yenilənir. Başlıq, menyu, kartlar və cədvəl tətbiqin öz markup-ı və CSS-idir.

**Hamısında ortaq** — klikə dərhal (<100 ms) cavab:
- ekranın ən yuxarısında nazik narıncı **irəliləmə xətti**: tez 30 %-ə çatır, sonra yavaşlayaraq 85 %-ə qədər dolur,
  səhifə gələndə sona çatıb sönür;
- basılan düymə, tab, çip, kart və menyu sətri yüngülcə **sıxılır** (`scale(.96–.985)`).

| Versiya | Keçid zamanı | Yeni səhifə | Əlavə |
|---|---|---|---|
| **A — Sakit** | köhnə səhifə olduğu kimi qalır | animasiyasız dəyişir | — |
| **B — Yumşaq** | 150 ms-dən sonra köhnə səhifə solğunlaşır | bölmələr 40 ms fərqlə, 8 px aşağıdan çıxır (0,28 s) | menyu sətirləri ardıcıl gəlir, `<details>` hündürlüyü ilə açılır, seçilən tabın xətti açılır, tema rəngləri 0,3 s-də keçir |
| **C — Axıcı** | köhnə səhifə qalır | View Transitions: başlıq yerində, məzmun irəli keçiddə sağdan, geri keçiddə soldan sürüşür; elan kartının başlığı elan səhifəsinin başlığına «uçur» | tema düymənin yerindən **dairə** ilə açılır; Firefox-da (dəstək yoxdur) B kimi |
| **D — Dərhal** | 100 ms-dən sonra **yeni səhifənin skeleti** (başlıq, bloklar, kartlar) | B kimi; skelet yumşaq sönür | B-nin kiçik hərəkətləri |

**Tövsiyə: D.** Yavaş mobil şəbəkədə fərq ən çox bilinir — klikdən 0,1 s sonra səhifə artıq «açılıb», məlumat sonra
dolur. Sürətli şəbəkədə skelet heç görünmür (cavab 100 ms-dən tez gəlir) və D elə B-dir. C ən təsirli görünür, amma
yavaş cavabda köhnə səhifə hərəkətsiz qalır (skelet yoxdur) və Blazor-da tətbiqi daha çətindir (aşağıda).

«Hərəkəti azalt» sistem ayarında (`prefers-reduced-motion`) `theme.css` bütün animasiyaları onsuz da söndürür — irəliləmə
xətti və skelet qalır (onlar hərəkət yox, məlumatdır), C-nin sürüşməsi və dairəsi işləmir.

### Qərar verilməli olanlar

1. **Versiya:** A, B, C, yoxsa D (tövsiyə D). Qarışıq da olar — məs. D + C-nin tema dairəsi.
2. **İrəliləmə xəttinin yeri:** ekranın ən yuxarısı (indiki kimi) və ya başlığın alt kənarı.
3. **Skeletin gecikməsi:** 100 ms. Azaltsaq skelet sürətli cavabda da bir anlıq görünər, artırsaq yavaş şəbəkədə gec gələr.
4. **Girişin gücü:** 8 px və 0,28 s. Daha sakit istəsəniz — yalnız solma (sürüşmə yox).

### Nəyə baxmaq lazımdır

- [ ] Hər versiyada 1,5 s ilə: ana səhifə → «Cədvələ bax», elan kartı → elan, brauzerin «geri» düyməsi
- [ ] 120 ms ilə D: skelet görünməməlidir (bir anlıq parıltı olmamalıdır)
- [ ] Telefonda menyu: sətirlərin ardıcıl gəlməsi, «Elanlar +» qrupunun açılması (Chrome 131+)
- [ ] Tema düyməsi: B/D-də rənglər yumşaq keçir, C-də dairə ilə açılır
- [ ] «Hərəkəti azalt» işarələnəndə heç nə sürüşmür, xətt və skelet qalır
- [ ] Açıq və tünd tema, 390 px və 1280 px

### Tətbiq ediləndə hara nə gedir

1. **`App.razor`** — `<body>`-nin başında `<div class="az-progress">` və (D) `<div class="az-skel-layer">`. Hər ikisi
   `<Routes />`-dan kənardadır — Blazor-un idarə etdiyi DOM-a toxunmur; enhanced navigation onları serverdən eyni gəldiyi
   üçün saxlayır.
2. **`site.css`** — `kecidler.css`-in ortaq hissələri (irəliləmə xətti, basılma, `azEnter`, skelet qatı, `<details>`,
   tab, tema keçidi); versiya seçildikdən sonra `html[data-variant=…]` seçiciləri götürülür. Skeletin ölçüləri → `pages.css`.
3. **`app.js`**:
   - **Başlanğıc:** `document`-də capture fazasında daxili linkə klik (eyni origin, `download` / `target=_blank` / yalnız
     `#…` / Ctrl-klik deyil; `.az-jump`, `data-skip`, `data-totop` deyil), forma göndərmə (`submit`) və `popstate` →
     `progressStart()`; D-də 100 ms-lik skelet taymeri. Skelet ünvana görə seçilir: `/` → ana səhifə, `/schedule…` → cədvəl,
     `/announcements/{id}` → elan, `/announcements` → siyahı, qalanı ümumi.
   - **Son:** mövcud `onPageChange()` (`enhancedload`) → `progressDone()`, `hideSkeleton()`, `enter()`. İlk yüklənmədə də
     `enter()`. 10 saniyədən sonra xətt özü bitir (şəbəkə xətası).
   - **Tema:** `applyTheme()` B/D-də `.az-theme-fade`, C-də `startViewTransition` + dairə.
4. **C seçilsə** — Blazor enhanced navigation-ın «DOM dəyişməzdən əvvəl» hadisəsi yoxdur. İki yol:
   (a) **brauzerin öz keçidi:** `@view-transition { navigation: auto; }` və `<body data-enhance-nav="false">` — hər keçid
   adi səhifə yüklənməsi olur, brauzer köhnə səhifəni yeni gələnə qədər saxlayır və animasiya edir (Chrome/Edge 126+,
   Safari 18.2+; JS lazım deyil, amma enhanced navigation-ın sürəti itir);
   (b) linki tutub `document.startViewTransition(() => Blazor.navigateTo(url) + enhancedload gözləmək)` — yavaş cavabda
   ekran donur, ona görə D-nin skeleti ilə birlikdə olmalıdır.
5. **Testlər** — E2E: klikdən sonra `.az-progress.is-on` görünür və `enhancedload`-dan sonra sönür; D-də yavaş cavabda
   (`page.RouteAsync` ilə gecikmə) skelet görünür; `prefers-reduced-motion` emulyasiyasında keçid işləyir.

### Tətbiq olundu — 23 sentyabr 2026 (C «Axıcı»)

İstifadəçi **C**-ni seçdi. Blazor-un enhanced navigation-ında «DOM dəyişməzdən əvvəl» hadisəsi yoxdur (`enhancednavigationstart`
fetch-dən əvvəl, `enhancedload` dəyişiklikdən sonra gəlir), ona görə yuxarıdakı (a) yolu seçildi — brauzerin səhifələr arası
keçidi. Prototipdəki davranışın eynisidir: köhnə səhifə yenisi gələnə qədər canlı qalır, xətt işləyir, sonra animasiya.

1. **`App.razor`** — `<body data-enhance-nav="false">`, `.az-progress`; `<head>`-də: `rel="expect"` (footer-ə qədər
   render gözləyir), `pagereveal` skripti (istiqamət `data-vt-dir`, elandan qayıdanda kartın başlığına ad, keçid yoxdursa
   `azEnterPage()` — Web Animations, Blazor səhifəni yenidən çəkəndə təkrarlanmır), `pageswap`/`pagehide` («haradan gəlindi»),
   **speculation rules** ön yükləməsi (prototipdə yox idi — adi keçidlərin sürətini qaytarır).
2. **`site.css`** — sonunda «KEÇİDLƏR» bölməsi: `@view-transition`, adlar (`az-topbar`, `az-header`, `az-ann-title`), kök
   üçün istiqamətli sürüşmə, `::view-transition` fonu, tema dairəsi, irəliləmə xətti, basılma, menyu sətirləri, `<details>`,
   tab xətti, Firefox üçün solğunlaşma (`html.az-leaving`). **Prototipdən fərq:** `<main>` adlanmır — səhifə sürüşdürülmüş
   olanda onun qrupu köhnə yerindən «uçardı»; bütün kök (başlıqdan başqa) sürüşür.
3. **`app.js`** — `switchTheme()` (dairə / rəng keçidi), irəliləmə xətti (klik, forma, `Nav.NavigateTo` hadisələri),
   kart başlığına klikdə ad, bfcache-dən qayıdanda sıfırlama. Firefox-da ilk yüklənmədə `azEnterPage()`.
4. **`AnnouncementDetail.razor`** — başlığa `az-vt-title`; **`SiteFooter.razor`** — `id="az-footer"`.
5. **Testlər** — `TransitionTests` (xətt klik anında, irəli/geri, paylaşılan ad, «hərəkəti azalt»). Unit 206, E2E 35.

**Yol boyu tapılanlar:**

- Keçid yeni səhifə göstərilməzdən ƏVVƏL kəsiləndə (səhifə yüklənərkən ikinci klik) brauzer daxili keçid sözünü rədd edir
  və obyekt hələ səhifəyə verilmədiyi üçün heç bir kod onu tuta bilmir — `unhandledrejection`-da yalnız bu `AbortError`
  səssizləşdirilir. `pageswap` dinləyicisi `<head>`-dədir: səhifə yüklənərkən (app.js-dən əvvəl) edilən klikdə də işləsin.
- Hər keçid tam səhifə yükləməsi olduğu üçün interaktiv səhifədən tez çıxanda SignalR qoşulması kəsilir və Blazor bunu xəta
  kimi yazırdı — `pagehide`-dan sonra konsola xəta/xəbərdarlıq yazılmır.
- Headless Chromium yüklü maşında keçidi arabir atlayır (keçid olur, animasiyasız) — E2E animasiyanı «3 cəhddən birində»
  gözləyir, xətt və paylaşılan ad isə deterministik yoxlanılır.
- `HeaderMenuTests.Phone_Schedule…` interaktiv səhifə serverə qoşulanda cədvəli bir anlıq skeletlə yenidən çəkdiyi üçün
  günləri həmin an sayırdı — indi qoşulmanı gözləyir.

`proto-panel`, `proto-reduce`, `<template>`-lər və `kecidler.js`-in "yalnız prototip" bölməsi tətbiqə köçürülmür.

## duymeler — düymələrin hərəkəti

<http://localhost:5390/design/duymeler/> (`?v=C` — birbaşa versiya). Sağ aşağıdakı **Düymələr** panelində versiya və
«hərəkəti azalt» dəyişir. Səhifədə tətbiqin real düymələri öz yerlərindəki kimidir: başlıq (tema, zəng, «Elan yarat»,
«Menyu»), hero-nun iki iri düyməsi, ixrac sətri, təsdiq/sil, səhifələmə, ikon düymələri, tablar, çiplər, siyahı sətirləri,
elan kartları, göy fonda narıncı düymə və forma («Yadda saxla», «Linki kopyala»).

Səhifə keçidləri (C «Axıcı») artıq tətbiqdədir; bu prototip düymənin **özünün** necə cavab verdiyini seçmək üçündür:
siçan üstündə, basılanda, klaviatura fokusunda (Tab), yüklənəndə və uğurda.

| Versiya | Siçan üstündə | Basılanda | Fokus (Tab) | Yüklənəndə → uğur |
|---|---|---|---|---|
| **A — Sakit** (indiki) | fon tündləşir, kölgə | yüngülcə sıxılır | brauzerin halqası | mətn «Gözləyin...» olur (düymənin eni dəyişir) |
| **B — Qalxan** | 2 px qalxır, rənginə uyğun kölgə (göy / narıncı / qırmızı), oxlar irəli itələnir, kart qalxır | yerinə oturur | səhifə fonu ilə ayrılmış iki qatlı halqa | mətn qalır, altda nazik zolaq axır → yaşıl «✓ Yadda saxlandı» |
| **C — Parıltı** | dolu düymənin üstündən işıq keçir, boş düymə soldan dolur, zəng yellənir, tema ikonu fırlanır, kartın zolağı narıncı olur | yüngülcə sıxılır | halqa kənardan «yığılır» | parıltı təkrarlanır → yaşıl «✓» |
| **D — Toxunuş** | yüngül çalar | basılan yerdən dairəvi dalğa (telefon üçün — orada hover yoxdur) | qalın yumşaq halqa | düymənin eni dəyişmir: mətnin yerində fırlanan dairə → yaşıl «✓» |

Hamısında «Linki kopyala» → «Kopyalandı» (B, C, D-də ikon ✓ olur və «atılır»). Yüklənən düymə B, C, D-də solğunlaşmır
(proses gedir, düymə sönük deyil). «Hərəkəti azalt»da `theme.css` hər animasiyanı söndürür.

**Tövsiyə:** telefon istifadəçiləri çoxluqdadır və orada hover yoxdur — **D** (dalğa + eni dəyişməyən yüklənmə) və ya
**B + D-nin yüklənməsi** (masaüstündə qalxma, telefonda dalğa). C ən «oyunbaz»ıdır, portal üçün bir az çoxdur.

### Qərar verilməli olanlar

1. **Versiya** (A, B, C, D) və ya qarışıq — məs. hover B-dən, basılma və yüklənmə D-dən.
2. **Uğur halı** («✓ Yadda saxlandı» düymənin özündə, 1,5 s) — yoxsa A-dakı kimi düymənin altında mətn.
3. **Oxların itələnməsi** (B, C) — yalnız «→ / › / ‹» olan düymələrdə; çox görünsə, söndürmək olar.

### Nəyə baxmaq lazımdır

- [ ] Hər versiyada: hero düymələri, başlıqdakı düymələr (zəng, «Elan yarat»), ixrac sətri, kartlar
- [ ] Klaviatura: Tab ilə gəzin — halqa aydın görünür (açıq və tünd tema)
- [ ] «Yadda saxla»: yüklənmə → uğur → əvvəlki hal; düymənin eni tullanmır (B, C, D)
- [ ] Telefonda (F12 → cihaz rejimi): basanda nə olur — D-nin dalğası
- [ ] «Hərəkəti azalt» işarələnəndə heç nə hərəkət etmir

### Tətbiq ediləndə hara nə gedir

1. **`site.css`** — seçilən versiyanın qaydaları (`html[data-btn=…]` seçiciləri götürülür), uğur və «kopyalandı» halları.
   Mövcud «KEÇİDLƏR» bölməsindəki basılma (`scale`) qaydası versiyaya görə dəyişir (D-də sıxılma yoxdur).
2. **`app.js`** — `setBusy()` yeni hala keçir (`is-busy`, eni sabit, `aria-busy`), uğurda `is-done`; `data-copy`
   düyməsinə ikon ✓; D seçilsə dalğa (`pointerdown` + Enter/Space).
3. **Formalar** — giriş, qeydiyyat, şifrə bərpası `setBusy`-ni onsuz da işlədir; Blazor formaları (elan yarat, profil,
   admin) üçün eyni sinifləri qoyan kiçik komponent/parametr (`BusyButton`) lazım olacaq.

### Tətbiq olundu — 23 sentyabr 2026 (D + C-nin parıltısı)

İstifadəçi **D «Toxunuş»**-u **C-nin parıltısı** ilə birlikdə seçdi: D-nin hamısı (dalğa, yüngül çalar, fokus halqası,
eni dəyişməyən yüklənmə, yaşıl «✓», «Kopyalandı» ikonu) və C-dən yalnız dolu düymələrin üstündən keçən işıq.

1. **`site.css`** — «KEÇİDLƏR» bölməsindəki sıxılma (`scale`) qaydaları silindi, yerinə «DÜYMƏLƏR» bölməsi: dalğa qatı,
   parıltı (`::after`, yalnız dolu düymələr, `hover: hover`), çalar, fokus halqası (göy başlıqda və CTA-da ağ), `is-busy`
   (fırlanan dairə `::before`, rəngi düymənin növünə görə `--az-spin`), `is-done` (Font Awesome ✓), `is-copied`.
2. **`app.js`** — dalğa (`pointerdown`, Enter/Space), `setBusy()` mətni dəyişmir (əvvəl «Gözləyin...» idi), adi formaların
   düyməsində dairə, Blazor düymələri üçün `MutationObserver` (son basılan düymə deaktiv olanda dairə, aktiv olanda götürülür;
   formada yeni `.az-alert.ok` varsa «✓»), `data-copy` düyməsinin ikonu ✓, bfcache-dən qayıdanda dairə götürülür.

**Prototipdən fərqlər:**

- «✓»-nin yanında mətn yoxdur («Yadda saxlandı» əvəzinə yalnız ✓) — Blazor düymənin içini özü idarə edir, mətnə toxunmaq
  olmaz; ✓ CSS ilə üstə çəkilir, uğur mətnini formadakı yaşıl bildiriş deyir.
- Yüklənmə hər düymədə ayrıca işarələnmir: Blazor komponentləri bir `_busy` ilə bütün düymələri birdən deaktiv edir —
  dairə yalnız basılan düymədə, qalanları adi solğundur.
- Giriş formasında əvvəl yüklənmə halı yox idi (yalnız qeydiyyat və şifrə bərpasında) — indi hər adi formada var.

`demo-` və `proto-` sinifləri, panel və `duymeler.js`-in "yalnız prototip" bölməsi tətbiqə köçürülmür.
