(function () {
    /* Düymələr prototipinin davranışı.
     * «→ app.js» bölmələri seçilən versiya tətbiq ediləndə app.js-ə gedir; «yalnız prototip» bölməsi köçürülmür. */

    const root = document.documentElement;
    const variant = function () { return root.getAttribute('data-btn') || 'B'; };
    const reduced = function () {
        return window.matchMedia('(prefers-reduced-motion: reduce)').matches || root.classList.contains('proto-reduce');
    };

    const PRESSABLE = '.az-btn, .az-chip, .az-tab, .az-icon-btn, .az-theme-toggle, .az-bell, .az-burger, .az-ann, .az-linklist a, .az-topbar-btn, .az-mnav-theme';


    /* ============ → app.js (D): basılan yerdən dalğa ============
     * Dalğa elementin içində ayrıca qatdadır (.az-ripple-host) — elementin özü kəsilmir (zəngin sayı nişanı çıxıntıdır).
     * Klaviatura ilə (Enter/Space) dalğa ortadan başlayır. «Hərəkəti azalt»da yoxdur. */

    function ripple(el, x, y) {
        if (variant() !== 'D' || reduced() || el.disabled) return;
        let host = el.querySelector(':scope > .az-ripple-host');
        if (!host) {
            host = document.createElement('span');
            host.className = 'az-ripple-host';
            host.setAttribute('aria-hidden', 'true');
            el.appendChild(host);
        }
        const r = el.getBoundingClientRect();
        const size = Math.max(r.width, r.height) * 2.2;
        const dot = document.createElement('span');
        dot.className = 'az-ripple';
        dot.style.width = dot.style.height = size + 'px';
        dot.style.left = (x - r.left - size / 2) + 'px';
        dot.style.top = (y - r.top - size / 2) + 'px';
        host.appendChild(dot);
        dot.addEventListener('animationend', function () { dot.remove(); });
    }

    document.addEventListener('pointerdown', function (e) {
        if (e.button !== 0) return;
        const el = e.target.closest(PRESSABLE);
        if (el) ripple(el, e.clientX, e.clientY);
    });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter' && e.key !== ' ') return;
        const el = document.activeElement && document.activeElement.closest && document.activeElement.closest(PRESSABLE);
        if (!el) return;
        const r = el.getBoundingClientRect();
        ripple(el, r.left + r.width / 2, r.top + r.height / 2);
    });


    /* ============ → app.js: forma göndəriləndə düymənin halı (setBusy-nin yerinə) ============
     * A: indiki kimi — «Gözləyin...» (düymənin eni dəyişir). B/C/D: düymənin mətni qalır (eni dəyişmir), üstündə
     * zolaq / parıltı / fırlanan dairə; nəticə gələndə qısa müddət yaşıl «✓ Yadda saxlandı». */

    function setBusy(btn, busy) {
        if (busy) {
            btn.dataset.html = btn.innerHTML;
            btn.style.minWidth = btn.offsetWidth + 'px';
            btn.disabled = true;
            btn.setAttribute('aria-busy', 'true');
            if (variant() === 'A') btn.innerHTML = '<i class="fa-solid fa-spinner fa-spin" aria-hidden="true"></i> Gözləyin...';
            else btn.classList.add('is-busy');
            return;
        }
        btn.classList.remove('is-busy');
        btn.removeAttribute('aria-busy');
        btn.disabled = false;
        if (btn.dataset.html) btn.innerHTML = btn.dataset.html;
    }

    function setDone(btn, text) {
        if (variant() === 'A') return;
        btn.classList.add('is-done');
        btn.innerHTML = '<i class="fa-solid fa-check" aria-hidden="true"></i> ' + text;
    }

    function reset(btn) {
        btn.classList.remove('is-done');
        if (btn.dataset.html) btn.innerHTML = btn.dataset.html;
        btn.style.minWidth = '';
    }


    /* ============ yalnız prototip — tətbiqə köçürülmür ============ */

    // Forma: 1,2 s «server» → uğur → 1,5 s sonra əvvəlki hal
    document.addEventListener('submit', function (e) {
        const form = e.target.closest('[data-demo-form]');
        if (!form) return;
        e.preventDefault();
        const btn = form.querySelector('button[type="submit"]');
        const status = form.querySelector('[data-demo-status]');
        if (!btn || btn.disabled) return;
        status.textContent = '';
        setBusy(btn, true);
        setTimeout(function () {
            setBusy(btn, false);
            if (variant() === 'A') {
                status.textContent = 'Dəyişikliklər yadda saxlanıldı.';
                btn.style.minWidth = '';
                return;
            }
            setDone(btn, 'Yadda saxlandı');
            setTimeout(function () { reset(btn); }, 1500);
        }, 1200);
    });

    // «Linki kopyala»: A-da mətn dəyişir (tətbiqdəki kimi), B/C/D-də ikon ✓ olur və «atılır»
    document.addEventListener('click', function (e) {
        const btn = e.target.closest('[data-demo-copy]');
        if (!btn || btn.classList.contains('is-copied')) return;
        const label = btn.querySelector('span');
        const icon = btn.querySelector('i');
        const original = label.textContent;
        btn.style.minWidth = btn.offsetWidth + 'px';
        label.textContent = 'Kopyalandı';
        btn.classList.add('is-copied');
        if (variant() !== 'A') icon.className = 'fa-solid fa-check';
        setTimeout(function () {
            label.textContent = original;
            icon.className = 'fa-regular fa-copy';
            btn.classList.remove('is-copied');
            btn.style.minWidth = '';
        }, 1600);
    });

    // Tablar və çiplər — seçilən dəyişsin
    document.addEventListener('click', function (e) {
        const b = e.target.closest('[data-demo-tabs] > button');
        if (!b) return;
        b.parentElement.querySelectorAll(':scope > button').forEach(function (x) {
            x.classList.toggle('is-on', x === b);
            x.setAttribute('aria-pressed', x === b ? 'true' : 'false');
        });
    });

    // Linklər heç yerə aparmır
    document.addEventListener('click', function (e) {
        const a = e.target.closest('a[href="#"]');
        if (a) e.preventDefault();
    });

    /* Panel */
    const DESC = {
        A: '<b>Sakit</b> — tətbiqdə indi olan. Siçan üstündə fon tündləşir, basanda düymə yüngülcə sıxılır. Yüklənəndə mətn «Gözləyin...» olur (düymənin eni dəyişir).',
        B: '<b>Qalxan</b> — siçan üstündə düymə 2 px qalxır və rənginə uyğun kölgə alır, oxlar irəli itələnir, kart qalxır. Basanda yerinə oturur. Fokus: iki qatlı halqa. Yüklənəndə altda nazik zolaq axır, sonra yaşıl «✓».',
        C: '<b>Parıltı</b> — dolu düymənin üstündən işıq keçir, boş düymə soldan dolur, zəng yellənir, tema ikonu fırlanır, kartın zolağı narıncı olur. Fokus halqası kənardan «yığılır». Yüklənəndə parıltı təkrarlanır.',
        D: '<b>Toxunuş</b> — basılan yerdən dalğa yayılır (telefon üçün: orada hover yoxdur), siçanla yüngül çalar. Yüklənəndə düymənin eni dəyişmir — mətnin yerində fırlanan dairə, sonra yaşıl «✓».'
    };

    const NAMES = { A: 'Sakit', B: 'Qalxan', C: 'Parıltı', D: 'Toxunuş' };

    function syncPanel() {
        const v = variant();
        document.querySelectorAll('[data-proto-btn]').forEach(function (b) { b.setAttribute('aria-pressed', b.dataset.protoBtn === v ? 'true' : 'false'); });
        document.querySelector('[data-proto-desc]').innerHTML = DESC[v];
        document.querySelector('[data-proto-summary]').textContent = v + ' · ' + NAMES[v];
        document.querySelector('[data-proto-reduce]').checked = root.classList.contains('proto-reduce');
    }

    document.addEventListener('click', function (e) {
        const b = e.target.closest('[data-proto-btn]');
        if (!b) return;
        root.setAttribute('data-btn', b.dataset.protoBtn);
        try { sessionStorage.setItem('az_proto_btn', b.dataset.protoBtn); } catch (err) { }
        syncPanel();
    });

    document.querySelector('[data-proto-reduce]').addEventListener('change', function (e) {
        root.classList.toggle('proto-reduce', e.target.checked);
        try { sessionStorage.setItem('az_proto_reduce', e.target.checked ? '1' : ''); } catch (err) { }
        syncPanel();
    });

    try { if (sessionStorage.getItem('az_proto_reduce')) root.classList.add('proto-reduce'); } catch (err) { }
    syncPanel();
})();
