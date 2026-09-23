// Font Awesome-un saytda işlənən ikonlarından kiçik şriftlər (wwwroot/lib/fontawesome/webfonts/*.subset.woff2) və onların
// @font-face-ləri (css/subset.css) yaradır. Tam şriftlər (~280 KB) hər ilk açılışda yüklənirdi, halbuki saytda yüz ikon da işlənmir.
//
// İşlətmək (Node 18+):   cd scripts/fonts && npm install && node subset-icons.mjs
//
// Tam şriftlər all.min.css-də qalır: subset.css ondan SONRA qoşulur və yalnız öz ikonlarını (unicode-range) götürür. Admin
// «Sayt məzmunu»nda başqa ikon seçsə, brauzer həmin ikon üçün tam şrifti yükləyir — heç nə itmir, sadəcə həmin səhifə ağırlaşır.
// Koda yeni ikon əlavə edəndə skripti yenidən işlədin; WebTests.IconSubset_CoversEveryIconInSource bunu yoxlayır.

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import subsetFont from 'subset-font';
import * as fontkit from 'fontkit';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const fa = path.join(root, 'src/Azmiu.Web/wwwroot/lib/fontawesome');

// İkon adı → kod nöqtəsi (all.min.css: ".fa-home:before,.fa-house:before{content:"\f015"}")
const icons = new Map();
const css = fs.readFileSync(path.join(fa, 'css/all.min.css'), 'utf8');
for (const rule of css.matchAll(/((?:\.fa-[a-z0-9-]+:before,?)+)\{content:"\\([0-9a-f]+)"\}/g)) {
    const codepoint = parseInt(rule[2], 16);
    for (const name of rule[1].matchAll(/\.fa-([a-z0-9-]+):before/g)) icons.set(name[1], codepoint);
}

// Mənbədə işlənən ikonlar: "fa-bell" sinifləri və CSS-dəki xam kod nöqtələri (content: "\f00c").
// used: kod nöqtəsi → ad; names: bütün adlar (eyni ikonun ləqəbləri də) — subset.css-in başında siyahı kimi yazılır.
const used = new Map();
const names = new Set();
const skip = new Set(['bin', 'obj', 'node_modules', 'uploads', 'fontawesome']);
const walk = dir => {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
        const full = path.join(dir, entry.name);
        if (entry.isDirectory()) {
            if (!skip.has(entry.name)) walk(full);
            continue;
        }
        if (!/\.(razor|cs|cshtml|js|html|css)$/.test(entry.name)) continue;
        const text = fs.readFileSync(full, 'utf8');
        for (const m of text.matchAll(/\bfa-([a-z0-9]+(?:-[a-z0-9]+)*)/g)) {
            if (!icons.has(m[1])) continue;
            used.set(icons.get(m[1]), m[1]);
            names.add(m[1]);
        }
        if (entry.name.endsWith('.css'))
            for (const m of text.matchAll(/content:\s*"\\([ef][0-9a-f]{3})"/g)) {
                used.set(parseInt(m[1], 16), '\\' + m[1]);
                names.add('\\' + m[1]);
            }
    }
};
for (const project of ['Azmiu.Web', 'Azmiu.Shared', 'Azmiu.Api']) walk(path.join(root, 'src', project));

const range = codepoints => {
    const parts = [];
    for (let i = 0; i < codepoints.length; i++) {
        let j = i;
        while (j + 1 < codepoints.length && codepoints[j + 1] === codepoints[j] + 1) j++;
        const hex = n => n.toString(16);
        parts.push(j > i ? `U+${hex(codepoints[i])}-${hex(codepoints[j])}` : `U+${hex(codepoints[i])}`);
        i = j;
    }
    return parts.join(',');
};

const faces = [
    { file: 'fa-solid-900', family: 'Font Awesome 6 Free', weight: 900 },
    { file: 'fa-regular-400', family: 'Font Awesome 6 Free', weight: 400 },
    { file: 'fa-brands-400', family: 'Font Awesome 6 Brands', weight: 400 }
];

const list = [...names].sort();
let out = '/* scripts/fonts/subset-icons.mjs yaradıb — əl ilə dəyişməyin. Saytda işlənən ikonlar üçün kiçik şriftlər;\n'
    + '   all.min.css-dəki tam şriftlər yalnız burada olmayan ikon (məs. admin seçimi) göstəriləndə yüklənir.\n'
    + `   ikonlar: ${list.join(' ')} */\n`;

for (const face of faces) {
    const source = fs.readFileSync(path.join(fa, 'webfonts', face.file + '.woff2'));
    const font = fontkit.create(source);
    const codepoints = [...used.keys()].filter(cp => font.hasGlyphForCodePoint(cp)).sort((a, b) => a - b);
    const target = path.join(fa, 'webfonts', face.file + '.subset.woff2');
    if (codepoints.length === 0) {
        fs.rmSync(target, { force: true });
        continue;
    }

    const subset = await subsetFont(source, String.fromCodePoint(...codepoints), { targetFormat: 'woff2' });
    fs.writeFileSync(target, subset);
    out += `@font-face{font-family:"${face.family}";font-style:normal;font-weight:${face.weight};font-display:block;`
        + `src:url(../webfonts/${face.file}.subset.woff2) format("woff2");unicode-range:${range(codepoints)}}\n`;
    console.log(`${face.file}: ${codepoints.length} ikon, ${(source.length / 1024).toFixed(1)} KB → ${(subset.length / 1024).toFixed(1)} KB`);
}

fs.writeFileSync(path.join(fa, 'css/subset.css'), out);
console.log(`Cəmi ${used.size} ikon (${list.length} ad)`);
