(function () {
    /* Kart yığınının skripti (--cover və fokusda sürüşdürmə) 19 sentyabrda app.js-ə köçürülüb — initServiceStacks().
     * Prototip app.js-i yüklədiyi üçün burada yalnız prototipə aid hissə qalıb. */


    /* ============ yalnız prototip — tətbiqə köçürülmür ============ */

    const root = document.documentElement;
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
