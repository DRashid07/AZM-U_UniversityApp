(function () {
    /* Menyunun özü üçün yeni JavaScript yoxdur: masaüstü menyuları app.js-in data-dropdown mexanizmi,
     * mobil kart isə data-mnav-open / setMobileNav() ilə açılır, qruplar <details name> ilə işləyir.
     * Aşağıda app.js-də dəyişəcək bir sətrin prototip əvəzi və prototipə aid hissə var. */

    const root = document.documentElement;


    /* ============ → app.js (setMobileNav): fokusun hədəfi ============
     * Menyu açılanda fokus birinci SƏTRƏ keçməlidir. İndiki `nav.querySelector('a, button')` bağlı <details>-in
     * içindəki linki tapır (daxil olmuş istifadəçidə «Profil») — gizli elementə fokus alınmır və fokus X düyməsində
     * qalır. Tətbiqdə: `const first = nav.querySelector('.az-mnav-row');` (summary də fokuslanır).
     * Prototipdə data-when ilə gizlənən sətirlər də var, ona görə görünən birincisi seçilir. */
    document.addEventListener('click', function (e) {
        if (!e.target.closest('[data-mnav-open]') || !root.classList.contains('az-mnav-open')) return;
        const first = Array.from(document.querySelectorAll('#azMobileNav .az-mnav-row'))
            .find(function (row) { return row.offsetParent !== null; });
        if (first) first.focus();
    });


    /* ============ yalnız prototip — tətbiqə köçürülmür ============ */

    const authButtons = document.querySelectorAll('[data-proto-auth]');

    function setAuth(state) {
        root.dataset.auth = state;
        authButtons.forEach(function (b) { b.setAttribute('aria-pressed', b.dataset.protoAuth === state ? 'true' : 'false'); });
        try { sessionStorage.setItem('az_proto_auth', state); } catch (e) { }
    }

    authButtons.forEach(function (b) {
        b.addEventListener('click', function () { setAuth(b.dataset.protoAuth); });
    });

    let saved = null;
    try { saved = sessionStorage.getItem('az_proto_auth'); } catch (e) { }
    const fromUrl = new URLSearchParams(location.search).get('auth');
    setAuth(fromUrl === 'in' || fromUrl === 'out' ? fromUrl : saved === 'in' ? 'in' : 'out');

    // Prototipdə "#" linkləri səhifəni yuxarı atmasın.
    document.addEventListener('click', function (e) {
        const link = e.target.closest('a[href="#"]');
        if (link) e.preventDefault();
    });
})();
