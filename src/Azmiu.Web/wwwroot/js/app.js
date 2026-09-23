(function () {
    const root = document.documentElement;

    function currentTheme() {
        return root.getAttribute('data-theme') === 'dark' ? 'dark' : 'light';
    }

    function applyTheme(theme) {
        root.setAttribute('data-theme', theme);
        try { localStorage.setItem('az_theme', theme); } catch (e) { }
    }

    // Tema düyməsi: View Transition-u dəstəkləyən brauzerdə yeni tema düymənin yerindən dairə ilə açılır,
    // qalanlarında rənglər 0,3 s-də keçir (design/kecidler, site.css). «Hərəkəti azalt» ayarında birdən dəyişir.
    function switchTheme(origin) {
        const next = currentTheme() === 'dark' ? 'light' : 'dark';
        if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
            applyTheme(next);
            return;
        }

        if (typeof document.startViewTransition === 'function') {
            const r = origin.getBoundingClientRect();
            const x = r.left + r.width / 2;
            const y = r.top + r.height / 2;
            const radius = Math.hypot(Math.max(x, window.innerWidth - x), Math.max(y, window.innerHeight - y));
            root.classList.add('az-vt-theme');
            const vt = document.startViewTransition(function () { applyTheme(next); });
            vt.ready.then(function () {
                root.animate(
                    { clipPath: ['circle(0 at ' + x + 'px ' + y + 'px)', 'circle(' + radius + 'px at ' + x + 'px ' + y + 'px)'] },
                    { duration: 480, easing: 'cubic-bezier(.2, 0, 0, 1)', pseudoElement: '::view-transition-new(root)' });
            }).catch(function () { });
            const cleanup = function () { root.classList.remove('az-vt-theme'); };
            vt.finished.then(cleanup, cleanup);
            return;
        }

        root.classList.add('az-theme-fade');
        applyTheme(next);
        setTimeout(function () { root.classList.remove('az-theme-fade'); }, 360);
    }

    // Enhanced navigation <html> atributlarını serverdəki versiya ilə əvəz edə bilər — seçimi bərpa edirik.
    function ensureThemeAttribute() {
        let stored = null;
        try { stored = localStorage.getItem('az_theme'); } catch (e) { }
        const dark = stored === 'dark' ||
            ((!stored || stored === 'system') && window.matchMedia('(prefers-color-scheme: dark)').matches);
        const want = dark ? 'dark' : 'light';
        if (root.getAttribute('data-theme') !== want) root.setAttribute('data-theme', want);
    }

    let mnavReturnFocus = null;

    // Telefonda sayt menyusu başlığın altından açılır. Üst məlumat zolağı səhifə ilə yuxarı getdiyi üçün başlığın
    // yeri dəyişir — menyu açılan an onun alt kənarı --az-menu-top-a yazılır (design/mobil-sayt).
    function placeMobileNav() {
        const header = document.querySelector('.az-header');
        if (!header) return;
        root.style.setProperty('--az-menu-top', Math.max(0, Math.round(header.getBoundingClientRect().bottom)) + 'px');
    }

    function setMobileNav(open) {
        const nav = document.getElementById('azMobileNav');
        if (!nav) return;
        if (open) placeMobileNav();
        root.classList.toggle('az-mnav-open', open);
        document.querySelectorAll('[data-mnav-open]').forEach(function (b) {
            b.setAttribute('aria-expanded', open ? 'true' : 'false');
        });
        if (open) {
            mnavReturnFocus = document.activeElement;
            // Fokus ilk bölmə linkinə keçir — axtarış sahəsinə yox (telefonda klaviatura açılmasın).
            const first = nav.querySelector('.az-sitenav-link');
            if (first) first.focus();
        } else if (mnavReturnFocus && typeof mnavReturnFocus.focus === 'function') {
            mnavReturnFocus.focus();
            mnavReturnFocus = null;
        }
    }

    function closeDropdowns(except) {
        document.querySelectorAll('.az-dropdown.open').forEach(function (menu) {
            if (menu === except) return;
            menu.classList.remove('open');
            const trigger = document.querySelector('[data-dropdown="#' + menu.id + '"]');
            if (trigger) trigger.setAttribute('aria-expanded', 'false');
        });
    }

    /* ---------- auth formaları: qeydiyyat, şifrə bərpası (V7 kursologAuth.js) ----------
     * Server bütün yoxlamaları təkrarlayır; bu hissə yalnız formu göndərmədən səhvi göstərir. */
    const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    const AZ_PHONE_RE = /^(\+994|0)(50|51|55|60|70|77|99)\d{7}$/;

    function normalizePhone(value) {
        return (value || '').replace(/[\s\-()]/g, '');
    }

    function formatPhone(value) {
        const raw = normalizePhone(value);
        let prefix = '';
        let digits = raw;
        if (raw.indexOf('+994') === 0) { prefix = '+994'; digits = raw.slice(4); }
        else if (raw.indexOf('+') === 0) { prefix = '+'; digits = raw.slice(1); }
        digits = digits.replace(/\D/g, '').slice(0, prefix === '+994' ? 9 : 10);
        const parts = [];
        if (prefix === '+994') {
            if (digits.length > 0) parts.push(digits.slice(0, 2));
            if (digits.length > 2) parts.push(digits.slice(2, 5));
            if (digits.length > 5) parts.push(digits.slice(5, 7));
            if (digits.length > 7) parts.push(digits.slice(7, 9));
            return (prefix + ' ' + parts.join(' ')).trim();
        }
        if (digits.length > 0) parts.push(digits.slice(0, 3));
        if (digits.length > 3) parts.push(digits.slice(3, 6));
        if (digits.length > 6) parts.push(digits.slice(6, 8));
        if (digits.length > 8) parts.push(digits.slice(8, 10));
        return (prefix + parts.join(' ')).trim();
    }

    function passwordScore(value) {
        let score = 0;
        if (value.length >= 8) score++;
        if (value.length >= 12) score++;
        if (/[A-Z]/.test(value)) score++;
        if (/[a-z]/.test(value)) score++;
        if (/\d/.test(value)) score++;
        if (/[^A-Za-z0-9]/.test(value)) score++;
        return score;
    }

    function updateStrength(form, value) {
        const meter = form.querySelector('[data-strength]');
        if (!meter) return;
        const score = passwordScore(value);
        const level = !value ? '' : score <= 2 ? 'weak' : score <= 4 ? 'medium' : 'strong';
        const labels = { '': 'Şifrə gücü', weak: 'Zəif', medium: 'Orta', strong: 'Güclü' };
        if (level) meter.setAttribute('data-level', level); else meter.removeAttribute('data-level');
        meter.querySelector('.az-strength-text').textContent = labels[level];
    }

    function showFormError(form, message) {
        const slot = form.parentElement.querySelector('[data-form-error]');
        if (!slot) return;
        slot.querySelector('span').textContent = message || '';
        slot.hidden = !message;
        if (message) slot.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }

    function passwordError(pass, confirm) {
        if (pass.length < 8) return 'Şifrə ən azı 8 simvol olmalıdır.';
        if (!/[A-Z]/.test(pass)) return 'Şifrədə ən azı bir böyük hərf (A-Z) olmalıdır.';
        if (!/[a-z]/.test(pass)) return 'Şifrədə ən azı bir kiçik hərf (a-z) olmalıdır.';
        if (!/[0-9]/.test(pass)) return 'Şifrədə ən azı bir rəqəm (0-9) olmalıdır.';
        if (pass !== confirm) return 'Şifrələr uyğun gəlmir.';
        return null;
    }

    const validators = {
        register: function (value, form) {
            if (value('fullName').trim().length < 3) return 'Ad ən azı 3 simvol olmalıdır.';
            if (!EMAIL_RE.test(value('email').trim())) return 'Düzgün e-poçt daxil edin.';
            if (!AZ_PHONE_RE.test(normalizePhone(value('phone')))) return 'Telefon +994 və ya 0 ilə başlayan Azərbaycan nömrəsi olmalıdır (50, 51, 55, 60, 70, 77, 99).';
            if (!value('groupId')) return 'Qrupunuzu seçin.';
            const pass = passwordError(value('password'), value('confirmPassword'));
            if (pass) return pass;
            if (!form.elements.terms || !form.elements.terms.checked) return 'İstifadə qaydalarını qəbul etməlisiniz.';
            return null;
        },
        forgot: function (value) {
            return EMAIL_RE.test(value('email').trim()) ? null : 'Düzgün e-poçt daxil edin.';
        },
        reset: function (value) {
            if (!EMAIL_RE.test(value('email').trim())) return 'Düzgün e-poçt daxil edin.';
            if (!/^\d{6}$/.test(value('code').trim())) return '6 rəqəmli kodu daxil edin.';
            return passwordError(value('password'), value('confirmPassword'));
        }
    };

    function validateAuthForm(form) {
        const validate = validators[form.getAttribute('data-auth-form')];
        if (!validate) return null;
        const value = function (name) { return (form.elements[name] && form.elements[name].value) || ''; };
        return validate(value, form);
    }

    // Göndərilən formanın düyməsi: mətn dəyişmir (eni tullanmır) — üstündə fırlanan dairə (site.css, is-busy)
    function setBusy(form, busy) {
        const btn = form.querySelector('button[type=submit]');
        if (busy) {
            form.dataset.busy = '1';
            if (btn) {
                startBusy(btn);
                btn.disabled = true;
            }
        } else {
            delete form.dataset.busy;
            if (btn) {
                btn.disabled = false;
                endBusy(btn, false);
            }
        }
    }

    // Girişdə yazılan e-poçt "Şifrəni unutdum?" linkinə ötürülür. Link kliklənəndə dəyişmək gec olur —
    // Blazor-un enhanced navigation-ı ünvanı bizim handler-dən əvvəl oxuyur.
    function syncForgotLink(form) {
        const link = form.querySelector('[data-forgot-link]');
        if (!link || !form.elements.email) return;
        const email = form.elements.email.value.trim();
        link.setAttribute('href', '/forgot-password' + (email ? '?email=' + encodeURIComponent(email) : ''));
    }

    document.addEventListener('change', function (e) {
        if (e.target.form && e.target.name === 'email') syncForgotLink(e.target.form);
    });

    document.addEventListener('input', function (e) {
        const form = e.target.form;
        if (form && e.target.name === 'email') syncForgotLink(form);
        if (!form || !form.hasAttribute('data-auth-form')) return;

        if (e.target.name === 'phone') {
            const atEnd = e.target.selectionStart === e.target.value.length;
            e.target.value = formatPhone(e.target.value);
            if (atEnd) e.target.setSelectionRange(e.target.value.length, e.target.value.length);
        } else if (e.target.name === 'code') {
            const digits = e.target.value.replace(/\D/g, '').slice(0, 6);
            if (digits !== e.target.value) e.target.value = digits;
        } else if (e.target.name === 'password') {
            updateStrength(form, e.target.value);
        }
    });

    document.addEventListener('submit', function (e) {
        const form = e.target;
        if (!form.hasAttribute || !form.hasAttribute('data-auth-form')) return;

        if (form.dataset.busy) { e.preventDefault(); return; }

        const error = validateAuthForm(form);
        if (error) {
            e.preventDefault();
            showFormError(form, error);
            return;
        }

        showFormError(form, '');
        setBusy(form, true);
    });

    // Geri düyməsi ilə səhifə keşdən qayıdanda düymə «yüklənir» vəziyyətində (fırlanan dairə) qalmasın.
    window.addEventListener('pageshow', function () {
        document.querySelectorAll('form[data-auth-form][data-busy]').forEach(function (form) { setBusy(form, false); });
    });

    document.addEventListener('click', function (e) {
        const pwToggle = e.target.closest('[data-pw-toggle]');
        if (pwToggle) {
            e.preventDefault();
            const input = pwToggle.parentElement.querySelector('input');
            if (!input) return;
            const show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            pwToggle.setAttribute('aria-pressed', show ? 'true' : 'false');
            pwToggle.setAttribute('aria-label', show ? 'Şifrəni gizlət' : 'Şifrəni göstər');
            pwToggle.querySelector('i').className = show ? 'fa-solid fa-eye-slash' : 'fa-solid fa-eye';
            return;
        }

        const themeToggle = e.target.closest('[data-theme-toggle]');
        if (themeToggle) {
            switchTheme(themeToggle);
            return;
        }

        if (e.target.closest('[data-mnav-open]')) {
            setMobileNav(!root.classList.contains('az-mnav-open'));
            return;
        }

        if (e.target.closest('[data-mnav-close]') || e.target.closest('.az-sitenav a')) {
            setMobileNav(false);
            if (e.target.closest('[data-mnav-close]')) return;
        }

        const trigger = e.target.closest('[data-dropdown]');
        if (trigger) {
            const menu = document.querySelector(trigger.getAttribute('data-dropdown'));
            if (menu) {
                closeDropdowns(menu);
                const open = menu.classList.toggle('open');
                trigger.setAttribute('aria-expanded', open ? 'true' : 'false');
            }
            return;
        }

        if (!e.target.closest('.az-dropdown')) closeDropdowns(null);

        const dismiss = e.target.closest('#blazor-error-ui .dismiss');
        if (dismiss) dismiss.parentElement.style.display = 'none';
    });

    /* ---------- cədvəlin çapı və təqvim linkinin kopyalanması ---------- */
    document.addEventListener('click', function (e) {
        if (e.target.closest('[data-print]')) {
            e.preventDefault();
            window.print();
            return;
        }

        const copy = e.target.closest('[data-copy]');
        if (!copy) return;
        e.preventDefault();
        const value = copy.getAttribute('data-copy');
        // «Kopyalandı»: mətn dəyişir, ikon ✓ olur və «atılır» (site.css, is-copied)
        const done = function () {
            const label = copy.querySelector('[data-copy-label]');
            if (!label || copy.classList.contains('is-copied')) return;
            const icon = copy.querySelector('i');
            const originalIcon = icon ? icon.className : null;
            const original = label.textContent;
            label.textContent = 'Kopyalandı';
            copy.classList.add('is-copied');
            if (icon) icon.className = 'fa-solid fa-check';
            setTimeout(function () {
                label.textContent = original;
                copy.classList.remove('is-copied');
                if (icon) icon.className = originalIcon;
            }, 2000);
        };
        if (navigator.clipboard && window.isSecureContext) {
            navigator.clipboard.writeText(value).then(done, function () { window.prompt('Linki kopyalayın:', value); });
        } else {
            window.prompt('Linki kopyalayın:', value);
        }
    });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape') return;
        closeDropdowns(null);
        if (root.classList.contains('az-mnav-open')) setMobileNav(false);
    });

    window.addEventListener('resize', function () {
        // site.css-də burger 1080 px-ə qədər görünür
        if (!root.classList.contains('az-mnav-open')) return;
        if (window.innerWidth > 1080) setMobileNav(false);
        else placeMobileNav();
    });

    /* ---------- səhifə daxilində keçidlər: «məzmuna keç», «yuxarı qayıt», «günə keç» ----------
     * App.razor-da <base href="/"> var: href="#main" başqa səhifədə "/#main" olur və Blazor ana səhifəyə aparardı.
     * Ona görə bu keçidlər capture fazasında tutulur — preventDefault-dan sonra Blazor klikə toxunmur. */
    function scrollBehavior() {
        return window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
    }

    function focusQuietly(el) {
        if (!el.hasAttribute('tabindex')) el.setAttribute('tabindex', '-1');
        el.focus({ preventScroll: true });
    }

    document.addEventListener('click', function (e) {
        if (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;

        if (e.target.closest('[data-skip]')) {
            const main = document.querySelector('main');
            if (!main) return;
            e.preventDefault();
            focusQuietly(main);
            main.scrollIntoView({ block: 'start' });
            return;
        }

        if (e.target.closest('[data-totop]')) {
            e.preventDefault();
            window.scrollTo({ top: 0, behavior: scrollBehavior() });
            const skip = document.querySelector('[data-skip]');
            if (skip) skip.focus({ preventScroll: true });
            return;
        }

        const jump = e.target.closest('.az-jump a[href*="#"]');
        if (jump) {
            const day = document.getElementById(jump.hash.slice(1));
            if (!day) return;
            e.preventDefault();
            day.scrollIntoView({ behavior: scrollBehavior(), block: 'start' });
            focusQuietly(day);
            // Tam yol: təkcə "#gun-2" də <base href="/">-a görə "/#gun-2" olardı
            try { history.replaceState(history.state, '', location.pathname + location.search + jump.hash); } catch (err) { }
        }
    }, true);

    /* ---------- cədvəl: «günə keç» zolağında oxunan günü işarələmək (design/mobil-sayt) ----------
     * Günlər telefonda alt-alta durur; yapışqan zolaqdakı link başlığı yuxarıya çatmış son günü göstərir. */
    let jumpFrame = 0;

    function syncJumpNav() {
        jumpFrame = 0;
        const nav = document.querySelector('.az-jump');
        if (!nav || !nav.offsetParent) return;

        const line = nav.getBoundingClientRect().bottom + 12;
        const links = Array.from(nav.querySelectorAll('a[href*="#"]'));
        let current = null;
        links.forEach(function (link) {
            const day = document.getElementById(link.hash.slice(1));
            if (day && day.getBoundingClientRect().top <= line) current = link;
        });

        links.forEach(function (link) {
            if (link === current) link.setAttribute('aria-current', 'location');
            else link.removeAttribute('aria-current');
        });
    }

    function scheduleJumpNav() {
        if (!jumpFrame) jumpFrame = requestAnimationFrame(syncJumpNav);
    }

    window.addEventListener('scroll', scheduleJumpNav, { passive: true });
    window.addEventListener('resize', scheduleJumpNav);

    /* ---------- səhifələr arası keçid (design/kecidler, C) ----------
     * Linklər adi səhifə keçididir (<body data-enhance-nav="false">): brauzer köhnə səhifəni yenisi gələnə qədər saxlayır
     * və @view-transition ilə keçirir (site.css). Bu hissə klikə DƏRHAL cavab verir — yuxarıda irəliləmə xətti — və yeni
     * səhifəyə «haradan gəldiyini» deyir (App.razor-dakı pagereveal istiqaməti və elan başlığını bundan seçir).
     * Dinləyicilər window-da, bubble fazasındadır: başqa dinləyici (Blazor, «günə keç», forma yoxlaması) klikə
     * preventDefault edibsə, keçid yoxdur və xətt başlamır. */
    const progress = document.querySelector('.az-progress');
    const progressBar = progress && progress.querySelector('i');
    const crossDocTransitions = 'CSSViewTransitionRule' in window;
    let trickle = null;
    let settle = null;
    let progressTimer = 0;
    let leaveTimer = 0;

    function progressStart() {
        if (!progressBar || typeof progressBar.animate !== 'function') return;
        if (trickle) trickle.cancel();
        if (settle) { settle.cancel(); settle = null; }
        progress.classList.add('is-on');
        // Əvvəl tez 30 %-ə, sonra yavaşlayaraq 85 %-ə — «işləyir», amma heç vaxt «bitdi» demir
        trickle = progressBar.animate(
            [{ transform: 'scaleX(0)' }, { transform: 'scaleX(.3)', offset: .12 }, { transform: 'scaleX(.85)' }],
            { duration: 2800, easing: 'cubic-bezier(.1, .6, .2, 1)', fill: 'forwards' });
        clearTimeout(progressTimer);
        progressTimer = setTimeout(progressDone, 10000);

        // Keçid animasiyası olmayan brauzerdə köhnə səhifə gözləyərkən solğunlaşır
        clearTimeout(leaveTimer);
        if (!crossDocTransitions) leaveTimer = setTimeout(function () { root.classList.add('az-leaving'); }, 150);
    }

    function progressDone() {
        clearTimeout(progressTimer);
        clearTimeout(leaveTimer);
        root.classList.remove('az-leaving');
        if (!trickle) return;
        const from = getComputedStyle(progressBar).transform;
        trickle.cancel();
        trickle = null;
        const finish = progressBar.animate(
            [{ transform: from === 'none' ? 'scaleX(0)' : from }, { transform: 'scaleX(1)' }],
            { duration: 180, easing: 'ease-out', fill: 'forwards' });
        settle = finish;
        finish.onfinish = function () {
            progress.classList.remove('is-on');
            setTimeout(function () { if (settle === finish) { finish.cancel(); settle = null; } }, 450);
        };
    }

    function progressReset() {
        clearTimeout(progressTimer);
        clearTimeout(leaveTimer);
        root.classList.remove('az-leaving');
        if (trickle) { trickle.cancel(); trickle = null; }
        if (settle) { settle.cancel(); settle = null; }
        if (progress) progress.classList.remove('is-on');
    }

    function rememberFrom() {
        try { sessionStorage.setItem('az_vt_from', location.pathname); } catch (err) { }
    }

    // Keçid səhifə yükləyirmi: eyni sayt, yeni pəncərə / fayl / eyni səhifədəki lövbər deyil
    function isPageLink(link) {
        if (link.target && link.target !== '_self') return false;
        if (link.hasAttribute('download')) return false;
        let url;
        try { url = new URL(link.href, location.href); } catch (err) { return false; }
        if (url.origin !== location.origin) return false;
        if (url.pathname === location.pathname && url.search === location.search) return false;
        return !/^\/(calendar|media|schedule\/pdf|admin\/export|cloud\/(materials|submissions))\//.test(url.pathname);
    }

    window.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        const link = e.target.closest && e.target.closest('a[href]');
        if (!link || !isPageLink(link)) return;

        // Elan kartından elan səhifəsinə: kartın başlığı yeni səhifənin başlığına «uçur». Köhnə səhifədə eyni ad
        // iki yerdə olmasın (elan səhifəsindəki «digər elanlar»dan keçəndə öz başlığı da adlıdır).
        document.querySelectorAll('.az-ann-title').forEach(function (t) { t.style.viewTransitionName = ''; });
        const card = link.closest('a.az-ann');
        const cardTitle = card && card.querySelector('.az-ann-title');
        if (cardTitle) {
            document.querySelectorAll('.az-vt-title').forEach(function (t) { t.style.viewTransitionName = 'none'; });
            cardTitle.style.viewTransitionName = 'az-ann-title';
        }

        rememberFrom();
        progressStart();
    });

    window.addEventListener('submit', function (e) {
        const form = e.target;
        if (e.defaultPrevented || !form.hasAttribute('action') || (form.target && form.target !== '_self')) return;
        rememberFrom();
        progressStart();
        // Adi forma (giriş, qrup seçimi, çıxış, axtarış) səhifəni yeniləyənə qədər basılan düymədə dairə
        if (e.submitter && e.submitter.matches && e.submitter.matches('.az-btn')) startBusy(e.submitter);
    });

    // Brauzerin «geri/irəli» düyməsi (klik yoxdur) və keçid obyektinin rədd sözləri App.razor-dakı skriptdədir:
    // pageswap səhifə hələ yüklənərkən də gələ bilər, app.js isə <body>-nin sonundadır.

    // Səhifə keşdən (bfcache) qayıdanda xətt, solğunluq və adlar əvvəlki kliklərdən qalmasın
    window.addEventListener('pageshow', function (e) {
        if (!e.persisted) return;
        progressReset();
        document.querySelectorAll('.az-ann-title, .az-vt-title').forEach(function (t) { t.style.viewTransitionName = ''; });
        document.querySelectorAll('.az-btn.is-busy').forEach(function (b) { endBusy(b, false); });
    });

    /* ---------- düymələr (design/duymeler, D «Toxunuş» + C-nin parıltısı) ----------
     * Basılan yerdən dalğa yayılır; yüklənən düymədə fırlanan dairə, uğurda qısa müddət «✓» (site.css «DÜYMƏLƏR»). */
    const PRESSABLE = '.az-btn, .az-chip, .az-tab, .az-icon-btn, .az-theme-toggle, .az-bell, .az-burger, .az-ann, .az-linklist a, ' +
        '.az-topbar-btn, .az-mnav-theme, .az-sitenav-link, .az-sitenav-sub a, .az-nav-menu-item, .az-dropdown-item';
    const motionReduced = window.matchMedia('(prefers-reduced-motion: reduce)');

    // Dalğa elementin içində müvəqqəti qatdadır: animasiya bitən kimi silinir — Blazor-un idarə etdiyi düymədə
    // yad element uzun qalmasın. Elementin özü kəsilmir (zəngin sayı nişanı çıxıntıdır).
    function ripple(el, x, y) {
        if (motionReduced.matches || el.disabled) return;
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
        dot.addEventListener('animationend', function () {
            dot.remove();
            if (!host.firstChild) host.remove();
        });
    }

    document.addEventListener('pointerdown', function (e) {
        if (e.button !== 0 || !e.isPrimary) return;
        const el = e.target.closest && e.target.closest(PRESSABLE);
        if (el) ripple(el, e.clientX, e.clientY);
    }, { passive: true });

    // Klaviatura: Enter (hamısı), Space (düymələr) — dalğa ortadan
    document.addEventListener('keydown', function (e) {
        if (e.repeat || (e.key !== 'Enter' && e.key !== ' ')) return;
        const el = document.activeElement;
        if (!el || !el.matches || !el.matches(PRESSABLE)) return;
        if (e.key === ' ' && el.tagName !== 'BUTTON' && el.tagName !== 'SUMMARY') return;
        const r = el.getBoundingClientRect();
        ripple(el, r.left + r.width / 2, r.top + r.height / 2);
    });

    // Yüklənmə: eni sabitlənir, aria-busy; uğurda formada YENİ yaşıl bildiriş varsa düymədə 1,4 s «✓»
    function busyScope(btn) {
        return btn.closest('form') || btn.closest('.az-card');
    }

    function startBusy(btn) {
        if (btn.classList.contains('is-busy')) return;
        const scope = busyScope(btn);
        btn.azOkBefore = scope ? scope.querySelector('.az-alert.ok') : null;
        btn.style.minWidth = btn.offsetWidth + 'px';
        btn.classList.add('is-busy');
        btn.setAttribute('aria-busy', 'true');
    }

    function endBusy(btn, success) {
        if (!btn.classList.contains('is-busy')) return;
        btn.classList.remove('is-busy');
        btn.removeAttribute('aria-busy');
        if (!success) {
            btn.style.minWidth = '';
            return;
        }
        btn.classList.add('is-done');
        setTimeout(function () {
            btn.classList.remove('is-done');
            btn.style.minWidth = '';
        }, 1400);
    }

    function succeeded(btn) {
        const scope = busyScope(btn);
        if (!scope) return false;
        const ok = scope.querySelector('.az-alert.ok');
        const error = scope.querySelector('.az-alert[role="alert"], .validation-message');
        return !!ok && ok !== btn.azOkBefore && !error;
    }

    // Blazor formalarında yüklənmə komponent üzrə _busy ilə gəlir (bütün düymələr birdən deaktiv olur).
    // Yüklənən düymə — son basılan: o, 1,5 s içində deaktiv olursa dairə onda görünür, aktiv olanda götürülür.
    // Razor-a toxunmadan bütün formalarda işləyir; digər deaktiv düymələr adi solğun görünür.
    let lastPressed = null;
    let lastPressedAt = 0;

    function rememberPressed(btn) {
        if (!btn || !btn.matches('button.az-btn')) return;
        lastPressed = btn;
        lastPressedAt = Date.now();
    }

    document.addEventListener('click', function (e) { rememberPressed(e.target.closest && e.target.closest('button.az-btn')); }, true);
    document.addEventListener('submit', function (e) { rememberPressed(e.submitter); }, true);

    new MutationObserver(function (records) {
        records.forEach(function (record) {
            const btn = record.target;
            if (!(btn instanceof HTMLButtonElement) || !btn.classList.contains('az-btn')) return;
            if (btn.disabled) {
                if (btn === lastPressed && Date.now() - lastPressedAt < 1500) startBusy(btn);
            } else if (btn.classList.contains('is-busy')) {
                endBusy(btn, succeeded(btn));
            }
        });
    }).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['disabled'] });

    // Keçid animasiyası olmayan brauzerdə (pagereveal yoxdur) bölmələr yumşaq çıxır; olanda App.razor-dakı skript edir
    if (!('onpagereveal' in window) && typeof window.azEnterPage === 'function') window.azEnterPage();

    /* ---------- ana səhifənin hero karuseli ----------
     * Enhanced navigation DOM-u serverdəki HTML ilə birləşdirir: element saxlanıla bilər, amma atributları
     * (is-active, inert) sıfırlanır. Ona görə vəziyyət DOM-da yox, bu xəritədə saxlanılır və hər
     * səhifə yüklənməsində yenidən tətbiq olunur. */
    const AUTOPLAY_MS = 7000;
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    // Telefonda karusel dayanır və yalnız 1-ci slayd görünür (pages.css) — elan slaydları aşağıdakı lentdə onsuz da var.
    const carouselPhone = window.matchMedia('(max-width: 720px)');
    const carousels = new WeakMap();

    function createCarousel(box) {
        let index = 0;
        let timer = null;
        // Pauza düyməsi yoxdur: "hərəkəti azalt" ayarında avtomatik keçid heç başlamır, istifadəçi slaydı
        // özü dəyişəndə (ox, nöqtə, klaviatura, sürüşdürmə) isə bu səhifədə bir daha davam etmir.
        let stopped = reducedMotion.matches;
        let holdPaused = false;
        let startX = null;
        let startY = null;

        const slides = function () { return Array.from(box.querySelectorAll('.az-slide')); };
        const dots = function () { return Array.from(box.querySelectorAll('.az-dot-btn')); };

        function show(next, focusDot) {
            const all = slides();
            if (all.length === 0) return;
            index = carouselPhone.matches ? 0 : (next + all.length) % all.length;
            all.forEach(function (slide, i) {
                const active = i === index;
                slide.classList.toggle('is-active', active);
                // Gizli slaydların linkləri Tab ilə seçilməsin və ekran oxuyucusu onları oxumasın.
                slide.inert = !active;
                slide.setAttribute('aria-hidden', active ? 'false' : 'true');
            });
            dots().forEach(function (dot, i) {
                if (i === index) dot.setAttribute('aria-current', 'true');
                else dot.removeAttribute('aria-current');
            });
            if (focusDot && dots()[index]) dots()[index].focus();
        }

        function sync() {
            clearInterval(timer);
            timer = null;
            if (!box.isConnected) return;

            if (!stopped && !holdPaused && !document.hidden && !carouselPhone.matches && slides().length > 1) {
                timer = setInterval(function () {
                    if (box.isConnected) show(index + 1);
                    else sync();
                }, AUTOPLAY_MS);
            }

        }

        box.addEventListener('click', function (e) {
            const dot = e.target.closest('.az-dot-btn');
            if (e.target.closest('[data-prev]')) show(index - 1);
            else if (e.target.closest('[data-next]')) show(index + 1);
            else if (dot) show(dots().indexOf(dot));
            else return;
            stopped = true;
            sync();
        });

        box.addEventListener('keydown', function (e) {
            if (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight') return;
            e.preventDefault();
            show(index + (e.key === 'ArrowRight' ? 1 : -1), !!e.target.closest('.az-dot-btn'));
            stopped = true;
            sync();
        });

        // Siçan üstündə olanda və ya içində fokus varsa oxumağa mane olmasın.
        box.addEventListener('pointerenter', function (e) { if (e.pointerType === 'mouse') { holdPaused = true; sync(); } });
        box.addEventListener('pointerleave', function (e) { if (e.pointerType === 'mouse') { holdPaused = false; sync(); } });
        box.addEventListener('focusin', function () { holdPaused = true; sync(); });
        box.addEventListener('focusout', function (e) {
            if (!box.contains(e.relatedTarget)) { holdPaused = false; sync(); }
        });

        // Toxunma ilə sürüşdürmə
        box.addEventListener('pointerdown', function (e) {
            if (e.pointerType === 'mouse' || !e.target.closest('.az-slides')) return;
            startX = e.clientX;
            startY = e.clientY;
        });
        box.addEventListener('pointerup', function (e) {
            if (startX === null) return;
            const dx = e.clientX - startX;
            const dy = e.clientY - startY;
            startX = null;
            if (Math.abs(dx) > 40 && Math.abs(dx) > Math.abs(dy) * 1.5) {
                show(index + (dx < 0 ? 1 : -1));
                stopped = true;
                sync();
            }
        });
        box.addEventListener('pointercancel', function () { startX = null; });

        return {
            refresh: function () { show(index); sync(); }
        };
    }

    function initCarousels() {
        document.querySelectorAll('[data-carousel]').forEach(function (box) {
            let carousel = carousels.get(box);
            if (!carousel) {
                carousel = createCarousel(box);
                carousels.set(box, carousel);
            }
            carousel.refresh();
        });
    }

    document.addEventListener('visibilitychange', initCarousels);
    carouselPhone.addEventListener('change', initCarousels);
    initCarousels();

    /* ---------- ana səhifə: xidmət kartlarının yığını (UniAz «Xidmətlərimiz», design/xidmetler) ----------
     * Növbəti kart əvvəlkinin üstünə nə qədər çıxıbsa (0…1), əvvəlki karta --cover yazılır: CSS onu bir az kiçildir və
     * qaraldır. Yalnız kartlar yapışqan olanda (masaüstü) və "hərəkəti azalt" söndürülüb olanda. Enhanced navigation
     * DOM-u əvəz etdiyi üçün kartlar onPageChange-də yenidən toplanır; dinləyicilər bir dəfə bağlanır. */
    const svcDesktop = window.matchMedia('(min-width: 961px)');
    const svcReducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    let svcCards = [];
    let svcFrame = 0;

    function updateServiceStacks() {
        svcFrame = 0;
        const active = svcDesktop.matches && !svcReducedMotion.matches;
        for (let i = 0; i < svcCards.length; i++) {
            const card = svcCards[i];
            const next = svcCards[i + 1];
            let cover = 0;
            if (active && next) {
                const a = card.getBoundingClientRect();
                const b = next.getBoundingClientRect();
                cover = Math.min(1, Math.max(0, (a.bottom - b.top) / a.height));
            }
            card.style.setProperty('--cover', cover.toFixed(3));
        }
    }

    function scheduleServiceStacks() {
        if (!svcFrame && svcCards.length) svcFrame = requestAnimationFrame(updateServiceStacks);
    }

    function initServiceStacks() {
        svcCards = Array.from(document.querySelectorAll('.az-svc-stack .az-svc-card'));
        updateServiceStacks();
    }

    // Klaviatura: Shift+Tab ilə örtülmüş kartın düyməsinə qayıdanda brauzer onu «görünür» sayır və sürüşdürmür —
    // düymə növbəti kartın altında qalardı. Növbəti kart onu örtürsə, səhifə o qədər yuxarı sürüşdürülür.
    document.addEventListener('focusin', function (e) {
        const card = e.target.closest && e.target.closest('.az-svc-stack .az-svc-card');
        if (!card) return;
        const next = svcCards[svcCards.indexOf(card) + 1];
        if (!next) return;
        const overlap = e.target.getBoundingClientRect().bottom + 24 - next.getBoundingClientRect().top;
        if (overlap > 0) window.scrollBy({ top: -overlap, behavior: svcReducedMotion.matches ? 'auto' : 'smooth' });
    });

    window.addEventListener('scroll', scheduleServiceStacks, { passive: true });
    window.addEventListener('resize', scheduleServiceStacks);
    svcDesktop.addEventListener('change', scheduleServiceStacks);
    svcReducedMotion.addEventListener('change', scheduleServiceStacks);
    initServiceStacks();

    /* ---------- telefon: «indi gedən dərs» kartının geri sayımı ----------
     * Serverin verdiyi dəqiqədən (data-left) geri sayılır — saat müqayisəsi YOXDUR, ona görə istifadəçinin
     * cihazı başqa saat qurşağında olsa da düzgün işləyir. Zolaq dərsin nə qədərinin keçdiyini göstərir. */
    let nowTimer = 0;

    function leftText(minutes, suffix) {
        const m = Math.max(0, Math.round(minutes));
        const text = m >= 60
            ? Math.floor(m / 60) + ' saat' + (m % 60 ? ' ' + (m % 60) + ' dəq' : '')
            : m + ' dəqiqə';
        return suffix ? text + ' ' + suffix : text;
    }

    function initNowCard() {
        if (nowTimer) { clearInterval(nowTimer); nowTimer = 0; }

        const card = document.querySelector('[data-now]');
        if (!card) return;

        const startLeft = Number(card.getAttribute('data-left'));
        const total = Number(card.getAttribute('data-total'));
        const suffix = card.getAttribute('data-suffix') || '';
        const label = card.querySelector('.az-now-left');
        const bar = card.querySelector('.az-now-bar i');
        if (!isFinite(startLeft) || !label) return;

        const from = Date.now();

        const tick = function () {
            const left = startLeft - (Date.now() - from) / 60000;
            if (left <= 0) {
                label.textContent = suffix === 'qalıb' ? 'Dərs bitdi' : 'Başladı';
                if (bar) bar.style.width = '100%';
                clearInterval(nowTimer);
                nowTimer = 0;
                return;
            }
            label.textContent = leftText(left, suffix);
            if (bar && total > 0) bar.style.width = Math.min(100, Math.max(0, (total - left) / total * 100).toFixed(1)) + '%';
        };

        nowTimer = setInterval(tick, 30000);
    }

    initNowCard();

    /* ---------- FAQ: /faq#teqvim kimi link sualı açıq göstərsin ---------- */
    function openHashTarget() {
        if (!location.hash) return;
        let target = null;
        try { target = document.getElementById(decodeURIComponent(location.hash.slice(1))); } catch (e) { return; }
        if (target && target.tagName === 'DETAILS') target.open = true;
    }

    openHashTarget();
    window.addEventListener('hashchange', openHashTarget);

    function onPageChange() {
        ensureThemeAttribute();
        root.classList.remove('az-mnav-open');
        closeDropdowns(null);
        initCarousels();
        initServiceStacks();
        initNowCard();
        openHashTarget();
        scheduleJumpNav();
    }

    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', onPageChange);
        // Linklər adi keçiddir, amma Nav.NavigateTo (elanı yadda saxlayandan sonra və s.) hələ enhanced navigation-dır:
        // orada View Transition yoxdur — xətt işləyir, yeni məzmun bölmə-bölmə çıxır.
        window.Blazor.addEventListener('enhancednavigationstart', progressStart);
        window.Blazor.addEventListener('enhancednavigationend', function () {
            progressDone();
            if (typeof window.azEnterPage === 'function') window.azEnterPage();
        });
    }

    window.azmiu = {
        // İnteraktiv səhifələr filtr dəyişəndə ünvanı yeniləyir, amma router-i yenidən işə salmır.
        replaceUrl: function (url) {
            if (location.pathname + location.search !== url) history.replaceState(history.state, '', url);
        },
        scrollToId: function (id) {
            const el = document.getElementById(id);
            if (el) el.scrollIntoView({ behavior: 'smooth', block: 'start' });
        },
        confirm: function (message) {
            return window.confirm(message);
        },
        // Qısa mətn (bloklama səbəbi, rədd qeydi). Ləğv edilərsə null qaytarır.
        prompt: function (message, value) {
            return window.prompt(message, value || '');
        }
    };

    /* ---------- PWA: ana ekrana əlavə və oflayn səhifə (wwwroot/sw.js) ---------- */
    if ('serviceWorker' in navigator && window.isSecureContext) {
        window.addEventListener('load', function () {
            navigator.serviceWorker.register('/sw.js', { scope: '/' }).catch(function () { });
        });
    }
})();
