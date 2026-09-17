// Dizayn prototiplərini brauzerdə açmaq üçün asılılıqsız statik server.
// Yalnız design/ və src/Azmiu.Web/wwwroot/ qovluqlarını, yalnız 127.0.0.1-də verir —
// prototip tətbiqin real CSS, şrift və JS fayllarını /wwwroot/ ünvanından götürür.
//
//   node design/serve.mjs        →  http://localhost:5390/design/ana-sehife/

import { createServer } from 'node:http';
import { readFile, stat } from 'node:fs/promises';
import { extname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(fileURLToPath(new URL('..', import.meta.url)));
const port = Number(process.env.PORT || 5390);

const mounts = {
    '/design/': join(root, 'design'),
    '/wwwroot/': join(root, 'src', 'Azmiu.Web', 'wwwroot')
};

const types = {
    '.html': 'text/html; charset=utf-8',
    '.css': 'text/css; charset=utf-8',
    '.js': 'text/javascript; charset=utf-8',
    '.mjs': 'text/javascript; charset=utf-8',
    '.json': 'application/json; charset=utf-8',
    '.svg': 'image/svg+xml',
    '.png': 'image/png',
    '.jpg': 'image/jpeg',
    '.webp': 'image/webp',
    '.woff2': 'font/woff2',
    '.md': 'text/markdown; charset=utf-8'
};

function send(res, status, body, headers = {}) {
    res.writeHead(status, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store', ...headers });
    res.end(body);
}

createServer(async (req, res) => {
    if (req.method !== 'GET' && req.method !== 'HEAD')
        return send(res, 405, 'Yalnız GET');

    let path;
    try {
        path = decodeURIComponent(new URL(req.url, 'http://localhost').pathname);
    } catch {
        return send(res, 400, 'Yanlış ünvan');
    }

    if (path === '/' || path === '/design')
        return send(res, 302, '', { Location: '/design/ana-sehife/' });

    const mount = Object.keys(mounts).find(m => path.startsWith(m));
    if (!mount)
        return send(res, 404, 'Tapılmadı');

    const base = mounts[mount];
    let file = resolve(base, '.' + sep + path.slice(mount.length));
    if (file !== base && !file.startsWith(base + sep))
        return send(res, 404, 'Tapılmadı');

    try {
        if ((await stat(file)).isDirectory()) {
            // Nisbi ünvanlar işləsin deyə qovluq ünvanı "/" ilə bitməlidir.
            if (!path.endsWith('/'))
                return send(res, 301, '', { Location: path + '/' });
            file = join(file, 'index.html');
        }

        const body = await readFile(file);
        res.writeHead(200, {
            'Content-Type': types[extname(file).toLowerCase()] ?? 'application/octet-stream',
            'Cache-Control': 'no-store'
        });
        res.end(req.method === 'HEAD' ? undefined : body);
    } catch {
        send(res, 404, 'Tapılmadı');
    }
}).listen(port, '127.0.0.1', () => {
    console.log(`Dizayn prototipi: http://localhost:${port}/design/ana-sehife/`);
});
