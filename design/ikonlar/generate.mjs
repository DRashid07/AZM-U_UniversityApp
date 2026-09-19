// PWA ikonları, apple-touch-icon və link önizləməsinin (Open Graph) şəkli — AZMİU nişanından.
// İşə salmaq: node design/ikonlar/generate.mjs <playwright paketinin yolu>
// (məs. Project V7-nin tests/.../bin/Debug/net10.0/.playwright/package — Chromium artıq quraşdırılıb).
// Nəticə src/Azmiu.Web/wwwroot/icons/ qovluğuna yazılır.
import { createRequire } from 'node:module';
import { fileURLToPath, pathToFileURL } from 'node:url';
import path from 'node:path';
import fs from 'node:fs';
import os from 'node:os';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..', '..');
const out = path.join(root, 'src', 'Azmiu.Web', 'wwwroot', 'icons');
const fonts = pathToFileURL(path.join(root, 'src', 'Azmiu.Web', 'wwwroot', 'fonts')).href;

const packagePath = process.argv[2];
if (!packagePath) {
    console.error('Playwright paketinin yolunu verin.');
    process.exit(1);
}
const { chromium } = createRequire(import.meta.url)(path.resolve(packagePath));

const NAVY = '#1C4385';
const NAVY_DEEP = '#132F5E';
const ORANGE = '#F39313';
const MARK = 'M98 0 163.8 70H126.7L98 39.5 69.3 70H32.2ZM52.25 38.6 106.2 96H69.1L52.25 78.1 35.4 96H-1.7ZM143.75 38.6 197.7 96H160.6L143.75 78.1 126.9 96H89.8ZM86 66h24v75H86ZM41 99h22v54h70V99h22v70H41Z';

const mark = (width, color = '#fff') =>
    `<svg viewBox="-1.7 0 199.4 170" width="${width}" style="display:block"><path fill="${color}" d="${MARK}"/></svg>`;

const fontFaces = `
@font-face { font-family: Archivo; src: url(${fonts}/archivo-latin-ext.woff2) format('woff2'); font-weight: 100 900; unicode-range: U+0100-02BA; }
@font-face { font-family: Archivo; src: url(${fonts}/archivo-latin.woff2) format('woff2'); font-weight: 100 900; }
@font-face { font-family: Onest; src: url(${fonts}/onest-latin-ext.woff2) format('woff2'); font-weight: 100 900; unicode-range: U+0100-02BA; }
@font-face { font-family: Onest; src: url(${fonts}/onest-latin.woff2) format('woff2'); font-weight: 100 900; }`;

/** İkon: "any" — dairəvi künclü kvadrat; "maskable" və Apple — tam kvadrat (künclərini sistem kəsir). */
function icon(size, { rounded, markRatio }) {
    const radius = rounded ? Math.round(size * 0.22) : 0;
    return `<!doctype html><html><head><style>
        html, body { margin: 0; background: transparent; }
        .tile { width: ${size}px; height: ${size}px; border-radius: ${radius}px; display: grid; place-items: center;
                background: linear-gradient(160deg, ${NAVY} 0%, ${NAVY_DEEP} 100%); }
    </style></head><body><div class="tile">${mark(Math.round(size * markRatio))}</div></body></html>`;
}

const og = `<!doctype html><html lang="az"><head><style>
    ${fontFaces}
    html, body { margin: 0; }
    body { width: 1200px; height: 630px; overflow: hidden; background: linear-gradient(135deg, ${NAVY} 0%, ${NAVY_DEEP} 100%);
           color: #fff; font-family: Onest, sans-serif; position: relative; }
    .band { position: absolute; left: 0; right: 0; bottom: 0; height: 14px; background: ${ORANGE}; }
    .ghost { position: absolute; right: -60px; top: 40px; opacity: .07; }
    .wrap { position: absolute; left: 88px; top: 92px; right: 88px; }
    .brand { display: flex; align-items: center; gap: 26px; }
    .brand b { font-family: Archivo, sans-serif; font-weight: 800; font-size: 56px; letter-spacing: .5px; line-height: 1; }
    .brand small { display: block; font-size: 26px; color: #C9D6EE; margin-top: 8px; font-weight: 500; }
    h1 { font-family: Archivo, sans-serif; font-weight: 800; font-size: 68px; line-height: 1.08; margin: 64px 0 0; max-width: 900px; }
    h1 em { font-style: normal; color: ${ORANGE}; }
    p { font-size: 28px; color: #D7E1F3; margin: 26px 0 0; max-width: 1000px; line-height: 1.4; }
</style></head><body>
    <div class="ghost">${mark(560)}</div>
    <div class="wrap">
        <div class="brand">${mark(118)}<div><b>AZMİU</b><small>Tələbə portalı</small></div></div>
        <h1>Dərs cədvəli, <em>üst/alt həftə</em> və elanlar bir yerdə</h1>
        <p>Azərbaycan Memarlıq və İnşaat Universitetinin tələbə və müəllimləri üçün</p>
    </div>
    <div class="band"></div>
</body></html>`;

const shots = [
    { file: 'icon-192.png', size: 192, html: icon(192, { rounded: true, markRatio: 0.62 }) },
    { file: 'icon-512.png', size: 512, html: icon(512, { rounded: true, markRatio: 0.62 }) },
    // Maskable: təhlükəsiz zona mərkəzdəki 80% dairədir — nişan kiçik tutulur.
    { file: 'icon-maskable-192.png', size: 192, html: icon(192, { rounded: false, markRatio: 0.5 }) },
    { file: 'icon-maskable-512.png', size: 512, html: icon(512, { rounded: false, markRatio: 0.5 }) },
    { file: 'apple-touch-icon.png', size: 180, html: icon(180, { rounded: false, markRatio: 0.6 }) },
    { file: 'favicon-48.png', size: 48, html: icon(48, { rounded: true, markRatio: 0.66 }) },
    // WhatsApp önizləməni ~300 KB-dan böyük şəkil üçün göstərmir — JPEG.
    { file: 'og-image.jpg', width: 1200, height: 630, html: og, jpeg: true }
];

fs.mkdirSync(out, { recursive: true });
const browser = await chromium.launch();
try {
    for (const shot of shots) {
        const width = shot.width ?? shot.size;
        const height = shot.height ?? shot.size;
        const page = await browser.newPage({ viewport: { width, height }, deviceScaleFactor: 1 });
        // Şriftlər file:// ünvanından gəlir — səhifə də fayldan açılmalıdır (setContent-də onlar bloklanır).
        const temp = path.join(os.tmpdir(), `azmiu-${shot.file}.html`);
        fs.writeFileSync(temp, shot.html);
        await page.goto(pathToFileURL(temp).href, { waitUntil: 'load' });
        await page.evaluate(() => document.fonts.ready);
        await page.screenshot({
            path: path.join(out, shot.file),
            clip: { x: 0, y: 0, width, height },
            ...(shot.jpeg ? { type: 'jpeg', quality: 88 } : { omitBackground: true })
        });
        await page.close();
        fs.rmSync(temp, { force: true });
        console.log('yazıldı:', shot.file);
    }
} finally {
    await browser.close();
}
