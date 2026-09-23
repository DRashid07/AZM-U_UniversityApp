# Font Awesome Free 6.4.0

Saytın öz serverindən verilir (əvvəl cdnjs-dən gəlirdi — CDN açılmayanda bütün ikonlar itirdi).

- `css/all.min.css` — cdnjs-dəki `6.4.0/css/all.min.css`; yalnız `.ttf` ehtiyat ünvanları silinib (bütün müasir brauzerlər woff2 oxuyur).
- `webfonts/*.woff2` — eyni versiyanın şriftləri.
- `css/subset.css` və `webfonts/*.subset.woff2` — saytda işlənən ikonlardan kiçik şriftlər (276 KB → 16 KB), `all.min.css`-dən
  SONRA qoşulur. Tam şriftlər yalnız burada olmayan ikon göstəriləndə yüklənir. `scripts/fonts/subset-icons.mjs` yaradır —
  koda yeni ikon əlavə edəndə yenidən işlədin (`cd scripts/fonts && npm install && node subset-icons.mjs`).
- Lisenziya: ikonlar CC BY 4.0, şriftlər SIL OFL 1.1, kod MIT — `LICENSE.txt`.

Versiyanı yeniləyəndə hər üç hissəni birlikdə dəyişin və subseti yenidən yaradın.
