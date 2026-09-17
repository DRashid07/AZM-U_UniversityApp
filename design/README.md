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

## sriftler — başlıq şriftinin seçimi

<http://localhost:5390/design/sriftler/>

Eyni hero müxtəlif başlıq şriftləri ilə: yuxarıdakı düymələr (və ya ← →) ilə dəyişir, yuxarıda "Ə ə" iri
şəkildə göstərilir. Səbəb: əvvəlki **Source Serif 4**-də böyük **Ə** tərs "E" kimi oxunurdu.

**Seçilən: Archivo** (16 sentyabr 2026 tətbiq olundu) — müasir qrotesk, Ə düzgün dairəvidir, mətndəki Onest
ilə kontrast yaradır və faylı serifdən 3 dəfə yüngüldür (67 KB / 223 KB). Digər variantlar (Onest, Plus
Jakarta Sans, Schibsted Grotesk, Unbounded) səhifədə qalır — başqasına keçmək `theme.css`-dəki `--kd-display`
sətrini və `fonts.css`-dəki iki `@font-face` blokunu dəyişməkdir.
