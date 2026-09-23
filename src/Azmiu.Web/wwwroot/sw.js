'use strict';

// AZMİU portalının service worker-i. Məqsədi iki şeydir: telefonda «ana ekrana əlavə et» ilə tətbiq kimi
// quraşdırılmaq və internet yoxdursa brauzerin xəta səhifəsi əvəzinə portalın oflayn səhifəsini göstərmək.
// Səhifələr keşlənmir: cədvəl, elanlar və hesab məlumatı həmişə serverdən gəlir (köhnə cədvəl göstərilməsin).

var VERSION = 'v2';
var CACHE = 'azmiu-offline-' + VERSION;
var OFFLINE_URL = '/offline.html';
var PRECACHE = [OFFLINE_URL, '/icons/icon-192.png', '/favicon.svg'];

self.addEventListener('install', function (event) {
    event.waitUntil(
        caches.open(CACHE)
            .then(function (cache) { return cache.addAll(PRECACHE); })
            .then(function () { return self.skipWaiting(); })
    );
});

self.addEventListener('activate', function (event) {
    event.waitUntil(
        caches.keys().then(function (names) {
            return Promise.all(names
                .filter(function (name) { return name.indexOf('azmiu-') === 0 && name !== CACHE; })
                .map(function (name) { return caches.delete(name); }));
        }).then(function () {
            // Navigation preload: brauzer səhifə sorğusunu service worker-in oyanmasını gözləmədən göndərir. Zəif telefonda
            // worker-in işə düşməsi hər keçidə 50–300 ms əlavə edirdi — indi ikisi paralel gedir.
            if (self.registration.navigationPreload) return self.registration.navigationPreload.enable();
        }).then(function () { return self.clients.claim(); })
    );
});

function offline() {
    return caches.match(OFFLINE_URL, { cacheName: CACHE }).then(function (page) {
        return page || new Response('İnternet bağlantısı yoxdur.', {
            status: 503,
            headers: { 'Content-Type': 'text/plain; charset=utf-8' }
        });
    });
}

self.addEventListener('fetch', function (event) {
    var request = event.request;
    // Yalnız səhifə keçidləri: API, Blazor əlaqəsi, fayllar və formalar brauzerin öz işidir.
    if (request.method !== 'GET' || request.mode !== 'navigate') return;

    event.respondWith(
        Promise.resolve(event.preloadResponse)
            .then(function (preloaded) { return preloaded || fetch(request); })
            .catch(offline)
    );
});
