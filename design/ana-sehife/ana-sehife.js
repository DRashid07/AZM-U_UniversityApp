(function () {
    /* ============ → app.js (hero karuseli) ============
     * Blazor-un enhanced navigation-ı DOM-u əvəz etdiyi üçün tətbiqdə initCarousels()
     * həm ilk yüklənmədə, həm də 'enhancedload' hadisəsində çağırılmalıdır (app.js-dəki onPageChange). */

    const AUTOPLAY_MS = 7000;
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

    function initCarousel(root) {
        if (root.dataset.carouselReady) return;
        root.dataset.carouselReady = '1';

        const slides = Array.from(root.querySelectorAll('.az-slide'));
        const dots = Array.from(root.querySelectorAll('.az-dot-btn'));
        if (slides.length < 2) return;

        let index = Math.max(0, slides.findIndex(s => s.classList.contains('is-active')));
        let timer = null;
        // Pauza düyməsi yoxdur (tətbiqdəki kimi): əl ilə keçiddən sonra avtomatik keçid dayanır.
        let stopped = reducedMotion.matches;
        let hoverPaused = false;

        function show(next, moveFocus) {
            index = (next + slides.length) % slides.length;
            slides.forEach(function (slide, i) {
                const active = i === index;
                slide.classList.toggle('is-active', active);
                // Gizli slaydların linkləri Tab ilə seçilməsin və ekran oxuyucusu onları oxumasın.
                slide.inert = !active;
                slide.setAttribute('aria-hidden', active ? 'false' : 'true');
            });
            dots.forEach(function (dot, i) {
                if (i === index) dot.setAttribute('aria-current', 'true');
                else dot.removeAttribute('aria-current');
            });
            if (moveFocus) dots[index].focus();
        }

        function stop() {
            clearInterval(timer);
            timer = null;
        }

        function sync() {
            stop();
            if (!stopped && !hoverPaused && !document.hidden)
                timer = setInterval(function () { show(index + 1); }, AUTOPLAY_MS);
        }

        function manual(next, moveFocus) {
            show(next, moveFocus);
            stopped = true;
            sync();
        }

        root.querySelector('[data-prev]')?.addEventListener('click', function () { manual(index - 1); });
        root.querySelector('[data-next]')?.addEventListener('click', function () { manual(index + 1); });
        dots.forEach(function (dot, i) {
            dot.addEventListener('click', function () { manual(i); });
        });

        root.addEventListener('keydown', function (e) {
            if (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight') return;
            if (e.target.closest('input, textarea, select')) return;
            e.preventDefault();
            manual(index + (e.key === 'ArrowRight' ? 1 : -1), e.target.classList.contains('az-dot-btn'));
        });

        // Siçan üstündə olanda və ya içində fokus varsa oxumağa mane olmasın.
        root.addEventListener('pointerenter', function (e) { if (e.pointerType === 'mouse') { hoverPaused = true; sync(); } });
        root.addEventListener('pointerleave', function (e) { if (e.pointerType === 'mouse') { hoverPaused = false; sync(); } });
        root.addEventListener('focusin', function () { hoverPaused = true; sync(); });
        root.addEventListener('focusout', function (e) {
            if (!root.contains(e.relatedTarget)) { hoverPaused = false; sync(); }
        });
        document.addEventListener('visibilitychange', sync);

        // Toxunma ilə sürüşdürmə
        const track = root.querySelector('[data-slides]');
        let startX = null;
        let startY = null;
        track.addEventListener('pointerdown', function (e) {
            if (e.pointerType === 'mouse') return;
            startX = e.clientX;
            startY = e.clientY;
        });
        track.addEventListener('pointerup', function (e) {
            if (startX === null) return;
            const dx = e.clientX - startX;
            const dy = e.clientY - startY;
            startX = null;
            if (Math.abs(dx) > 40 && Math.abs(dx) > Math.abs(dy) * 1.5) {
                manual(index + (dx < 0 ? 1 : -1));
            }
        });
        track.addEventListener('pointercancel', function () { startX = null; });

        show(index);
        sync();
    }

    function initCarousels() {
        document.querySelectorAll('[data-carousel]').forEach(initCarousel);
    }

    initCarousels();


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
