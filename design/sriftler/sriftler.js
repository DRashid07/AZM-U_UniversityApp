(function () {
    const names = {
        onest: 'Onest — mətn şrifti ilə eyni ailə',
        archivo: 'Archivo — qrotesk, redaksiya üslubu (tətbiq olunub)',
        jakarta: 'Plus Jakarta Sans — həndəsi, yumşaq',
        schibsted: 'Schibsted Grotesk — neytral qrotesk',
        unbounded: 'Unbounded — geniş, iddialı başlıq',
        serif: 'Source Serif 4 — köhnə variant (Ə tərs E kimi görünürdü)'
    };

    const root = document.documentElement;
    const label = document.querySelector('[data-font-name]');
    const buttons = document.querySelectorAll('.proto-bar button[data-display]');

    function apply(key) {
        root.dataset.display = key;
        label.textContent = names[key] || key;
        buttons.forEach(function (b) { b.setAttribute('aria-pressed', b.dataset.display === key ? 'true' : 'false'); });
        try { sessionStorage.setItem('az_proto_display', key); } catch (e) { }
    }

    buttons.forEach(function (b) {
        b.addEventListener('click', function () { apply(b.dataset.display); });
    });

    // ← → düymələri ilə də seçimlər arasında gəzmək olur
    document.addEventListener('keydown', function (e) {
        if (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight') return;
        const keys = Array.from(buttons).map(function (b) { return b.dataset.display; });
        const next = keys.indexOf(root.dataset.display) + (e.key === 'ArrowRight' ? 1 : -1);
        apply(keys[(next + keys.length) % keys.length]);
    });

    let saved = null;
    try { saved = sessionStorage.getItem('az_proto_display'); } catch (e) { }
    apply(names[saved] ? saved : 'archivo');

    document.addEventListener('click', function (e) {
        const link = e.target.closest('a[href="#"]');
        if (link) e.preventDefault();
    });
})();
