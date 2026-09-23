// Mətn şriftlərindən (Onest, Archivo) Azərbaycan dəsti: wwwroot/fonts/onest-az.woff2, archivo-az.woff2.
//
// İşlətmək (Node 18+):   cd scripts/fonts && npm install && node subset-text.mjs
//
// Google Fonts şrifti iki fayla bölür: latin (a–z, ı) və latin-ext (ə, ğ, ş, İ). Azərbaycan mətni hər ikisini istəyir, ona
// görə dörd fayl (~130 KB) preload olunurdu. Burada hər şrift üçün bir fayl yaranır — latın + Azərbaycan hərfləri + durğu
// işarələri + ₼ (~35 KB). Qalan latın hərfləri (č, ł, ő...) köhnə *-latin-ext.woff2-dən gəlir: fonts.css-də onun
// unicode-range-i bu dəstlə kəsişmir, adi səhifədə yüklənmir. AZ aşağıdakı siyahı fonts.css-dəki ilə eyni olmalıdır.

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import subsetFont from 'subset-font';
import * as fontkit from 'fontkit';

const here = path.dirname(fileURLToPath(import.meta.url));
const target = path.resolve(here, '../../src/Azmiu.Web/wwwroot/fonts');
const cache = path.join(here, 'node_modules/.font-sources');

// Mənbə: github.com/google/fonts (SIL Open Font License 1.1)
const fonts = [
    {
        name: 'onest-az',
        url: 'https://github.com/google/fonts/raw/main/ofl/onest/Onest%5Bwght%5D.ttf'
    },
    {
        // Saytda başlıqlar 500–800 çəkidədir; en (wdth) oxu adi enə sabitlənir.
        name: 'archivo-az',
        url: 'https://github.com/google/fonts/raw/main/ofl/archivo/Archivo%5Bwdth,wght%5D.ttf',
        axes: { wdth: 100, wght: { min: 500, max: 800 } }
    }
];

const AZ = [
    [0x0000, 0x00ff], [0x011e, 0x011f], [0x0130, 0x0131], [0x0152, 0x0153], [0x015e, 0x015f], [0x018f, 0x018f],
    [0x0259, 0x0259], [0x02bb, 0x02bc], [0x02c6, 0x02c6], [0x02da, 0x02da], [0x02dc, 0x02dc], [0x0304, 0x0304],
    [0x0308, 0x0308], [0x0329, 0x0329], [0x2000, 0x206f], [0x20ac, 0x20ac], [0x20bc, 0x20bc], [0x2116, 0x2116],
    [0x2122, 0x2122], [0x2191, 0x2191], [0x2193, 0x2193], [0x2212, 0x2212], [0x2215, 0x2215], [0xfeff, 0xfeff],
    [0xfffd, 0xfffd]
];

fs.mkdirSync(cache, { recursive: true });

for (const font of fonts) {
    const file = path.join(cache, font.name + '.ttf');
    if (!fs.existsSync(file)) {
        const response = await fetch(font.url);
        if (!response.ok) throw new Error(`${font.url}: ${response.status}`);
        fs.writeFileSync(file, Buffer.from(await response.arrayBuffer()));
    }

    const source = fs.readFileSync(file);
    const parsed = fontkit.create(source);
    let text = '';
    for (const [from, to] of AZ)
        for (let cp = from; cp <= to; cp++)
            if (cp >= 0x20 && parsed.hasGlyphForCodePoint(cp)) text += String.fromCodePoint(cp);

    const subset = await subsetFont(source, text, { targetFormat: 'woff2', variationAxes: font.axes });
    fs.writeFileSync(path.join(target, font.name + '.woff2'), subset);
    console.log(`${font.name}.woff2: ${[...text].length} simvol, ${(subset.length / 1024).toFixed(1)} KB`);
}
