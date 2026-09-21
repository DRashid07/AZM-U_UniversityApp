(function () {
    const root = document.documentElement;

    function currentTheme() {
        return root.getAttribute('data-theme') === 'dark' ? 'dark' : 'light';
    }

    function applyTheme(theme) {
        root.setAttribute('data-theme', theme);
        try { localStorage.setItem('az_theme', theme); } catch (e) { }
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

    function setMobileNav(open) {
        const nav = document.getElementById('azMobileNav');
        if (!nav) return;
        root.classList.toggle('az-mnav-open', open);
        document.querySelectorAll('[data-mnav-open]').forEach(function (b) {
            b.setAttribute('aria-expanded', open ? 'true' : 'false');
        });
        if (open) {
            mnavReturnFocus = document.activeElement;
            // Fokus ilk MƏNALI yerə keçir: daxil olmuş istifadəçidə hesab sətri, qonaqda «Daxil ol» lövhəsi.
            // Qonağın hesab sətri <span>-dır (fokuslanmır), ona görə sıra ilə yoxlanılır.
            const first = nav.querySelector('.az-mnav-account[href]')
                || nav.querySelector('.az-mnav-quick a, .az-mnav-row[href]')
                || nav.querySelector('.az-mnav-close');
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

    function setBusy(form, busy) {
        const btn = form.querySelector('button[type=submit]');
        if (busy) {
            form.dataset.busy = '1';
            if (btn) {
                btn.dataset.html = btn.innerHTML;
                btn.disabled = true;
                btn.innerHTML = '<i class="fa-solid fa-spinner fa-spin" aria-hidden="true"></i> Gözləyin...';
            }
        } else {
            delete form.dataset.busy;
            if (btn && btn.dataset.html) {
                btn.disabled = false;
                btn.innerHTML = btn.dataset.html;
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

    // Geri düyməsi ilə səhifə keşdən qayıdanda düymə "Gözləyin..." vəziyyətində qalmasın.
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

        if (e.target.closest('[data-theme-toggle]')) {
            applyTheme(currentTheme() === 'dark' ? 'light' : 'dark');
            return;
        }

        if (e.target.closest('[data-mnav-open]')) {
            setMobileNav(!root.classList.contains('az-mnav-open'));
            return;
        }

        if (e.target.closest('[data-mnav-close]') || e.target.closest('.az-mnav a')) {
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
        const done = function () {
            const label = copy.querySelector('[data-copy-label]');
            if (!label) return;
            const original = label.textContent;
            label.textContent = 'Kopyalandı';
            setTimeout(function () { label.textContent = original; }, 2000);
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
        if (window.innerWidth > 1080 && root.classList.contains('az-mnav-open')) setMobileNav(false);
    });

    /* ---------- ana səhifənin hero karuseli ----------
     * Enhanced navigation DOM-u serverdəki HTML ilə birləşdirir: element saxlanıla bilər, amma atributları
     * (is-active, inert) sıfırlanır. Ona görə vəziyyət DOM-da yox, bu xəritədə saxlanılır və hər
     * səhifə yüklənməsində yenidən tətbiq olunur. */
    const AUTOPLAY_MS = 7000;
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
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
            index = (next + all.length) % all.length;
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

            if (!stopped && !holdPaused && !document.hidden && slides().length > 1) {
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

    /* ---------- telefon: sürüşəndə başlıq gizlənir (design/mobil) ----------
     * Telefonda pill + yapışqan alət zolağı ekranın dörddə birini tutur. Aşağı sürüşəndə başlıq yığışır,
     * yuxarı sürüşən kimi qayıdır; alt naviqasiya zolağı isə həmişə yerindədir. Menyu açıq olanda toxunulmur.
     * CSS bunu html[data-chrome="hidden"] ilə oxuyur (--az-sub-top da orada dəyişir). */
    const PHONE_MAX = 720;
    let lastScrollY = 0;
    let chromeTicking = false;

    function syncChrome() {
        chromeTicking = false;
        if (window.innerWidth > PHONE_MAX) {
            root.removeAttribute('data-chrome');
            return;
        }
        if (root.classList.contains('az-mnav-open')) return;

        const y = Math.max(0, window.scrollY || window.pageYOffset || 0);
        if (Math.abs(y - lastScrollY) < 8) return;
        root.setAttribute('data-chrome', y > lastScrollY && y > 140 ? 'hidden' : 'shown');
        lastScrollY = y;
    }

    window.addEventListener('scroll', function () {
        if (chromeTicking) return;
        chromeTicking = true;
        requestAnimationFrame(syncChrome);
    }, { passive: true });

    window.addEventListener('resize', function () {
        if (window.innerWidth > PHONE_MAX) root.removeAttribute('data-chrome');
    });

    /* ---------- telefon: menyu lövhəsini barmaqla aşağı dartıb bağlamaq ----------
     * Dinləyicilər document-dədir: enhanced navigation başlığı əvəz edəndə də işləyir.
     * 90 px-dən çox dartılıbsa və ya qısa, sürətli hərəkətdirsə bağlanır, əks halda geri qayıdır. */
    let dragSheet = null;
    let dragStartY = 0;
    let dragStartedAt = 0;
    let dragMoved = 0;

    document.addEventListener('pointerdown', function (e) {
        const grab = e.target.closest('[data-mnav-grab]');
        if (!grab || window.innerWidth > PHONE_MAX) return;
        dragSheet = grab.closest('.az-mnav');
        if (!dragSheet) return;
        dragStartY = e.clientY;
        dragStartedAt = Date.now();
        dragMoved = 0;
        dragSheet.classList.add('is-drag');
        try { grab.setPointerCapture(e.pointerId); } catch (err) { }
    });

    document.addEventListener('pointermove', function (e) {
        if (!dragSheet) return;
        dragMoved = Math.max(0, e.clientY - dragStartY);
        dragSheet.style.transform = dragMoved ? 'translateY(' + dragMoved + 'px)' : '';
    });

    function endSheetDrag() {
        if (!dragSheet) return;
        const sheet = dragSheet;
        dragSheet = null;
        sheet.classList.remove('is-drag');
        sheet.style.transform = '';
        if (dragMoved > 90 || (dragMoved > 40 && Date.now() - dragStartedAt < 260)) setMobileNav(false);
    }

    document.addEventListener('pointerup', endSheetDrag);
    document.addEventListener('pointercancel', endSheetDrag);

    /* ---------- telefon: cədvəldə günü sağa-sola sürüşdürmək ----------
     * Seçilmiş günün kartını sürüşdürmək həmin kartdakı ‹ › düyməsinə klikləyir — günü Blazor saxlayır. */
    let dayStartX = null;
    let dayStartY = 0;

    document.addEventListener('pointerdown', function (e) {
        if (window.innerWidth > PHONE_MAX) return;
        const day = e.target.closest('.az-days > .az-day.is-on');
        if (!day || e.target.closest('a, button, input, select')) return;
        dayStartX = e.clientX;
        dayStartY = e.clientY;
    });

    document.addEventListener('pointerup', function (e) {
        if (dayStartX === null) return;
        const dx = e.clientX - dayStartX;
        const dy = e.clientY - dayStartY;
        dayStartX = null;
        if (Math.abs(dx) < 60 || Math.abs(dx) < Math.abs(dy) * 1.5) return;
        const button = document.querySelector('.az-days > .az-day.is-on [data-day-' + (dx < 0 ? 'next' : 'prev') + ']');
        if (button) button.click();
    });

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
        lastScrollY = 0;
        root.setAttribute('data-chrome', 'shown');
    }

    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', onPageChange);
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
