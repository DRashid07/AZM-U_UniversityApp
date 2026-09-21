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
