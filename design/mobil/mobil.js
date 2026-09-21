(function () {
    /* Mobil prototipin davranışı.
     * Yuxarıdakı bölmələr tətbiqə köçürüləndə app.js-ə gedir (hər birinin başlığında yazılıb),
     * aşağıdakı "yalnız prototip" bölməsi isə köçürülmür — orada Blazor-un yerini saxta məlumat tutur.
     * Menyunun açılıb-bağlanması app.js-in öz mexanizmidir (data-mnav-open / setMobileNav). */

    const root = document.documentElement;
    const PHONE = 720;


    /* ============ → app.js: aşağı sürüşəndə başlıq gizlənir ============
     * Telefonda pill + yapışqan alət zolağı ekranın dörddə birini tutur. Aşağı sürüşəndə başlıq yığışır,
     * yuxarı sürüşən kimi qayıdır (oxumaq üçün yer, naviqasiya isə həmişə bir hərəkət uzaqda).
     * Menyu və ya lövhə açıq olanda başlıq yerində qalır. */

    let lastY = 0;
    let ticking = false;

    function syncChrome() {
        ticking = false;
        if (window.innerWidth > PHONE) { root.removeAttribute('data-chrome'); return; }
        if (root.classList.contains('az-mnav-open') || root.classList.contains('az-sheet-open')) return;

        const y = Math.max(0, window.scrollY || window.pageYOffset || 0);
        if (Math.abs(y - lastY) < 8) return;
        root.setAttribute('data-chrome', y > lastY && y > 140 ? 'hidden' : 'shown');
        lastY = y;
    }

    window.addEventListener('scroll', function () {
        if (ticking) return;
        ticking = true;
        requestAnimationFrame(syncChrome);
    }, { passive: true });

    window.addEventListener('resize', function () {
        if (window.innerWidth > PHONE) root.removeAttribute('data-chrome');
    });


    /* ============ → app.js: lövhəni barmaqla aşağı dartıb bağlamaq ============
     * Tutacağı (və ya lövhənin başını) tutub aşağı dartmaq bağlayır — telefonda «geri» hərəkəti budur.
     * 90 px-dən çox dartılıbsa və ya sürətli hərəkətdirsə bağlanır, əks halda geri qayıdır. */

    function dragToClose(sheet, close) {
        const grab = sheet.querySelector('[data-mnav-grab]');
        if (!grab) return;

        let startY = 0;
        let startedAt = 0;
        let moved = 0;
        let active = false;

        grab.addEventListener('pointerdown', function (e) {
            if (window.innerWidth > PHONE) return;
            active = true;
            moved = 0;
            startY = e.clientY;
            startedAt = Date.now();
            sheet.classList.add('is-drag');
            try { grab.setPointerCapture(e.pointerId); } catch (err) { }
        });

        grab.addEventListener('pointermove', function (e) {
            if (!active) return;
            moved = Math.max(0, e.clientY - startY);
            sheet.style.transform = moved ? 'translateY(' + moved + 'px)' : '';
        });

        function end() {
            if (!active) return;
            active = false;
            sheet.classList.remove('is-drag');
            sheet.style.transform = '';
            if (moved > 90 || (moved > 40 && Date.now() - startedAt < 260)) close();
        }

        grab.addEventListener('pointerup', end);
        grab.addEventListener('pointercancel', end);
    }


    /* ============ → app.js: ümumi alt lövhələr (data-sheet) ============
     * Cədvəldə qrup seçimi və ixrac, elanlarda filtr. Menyu ilə eyni pərdəni işlədir; Esc və pərdəyə
     * toxunuş bağlayır, bağlananda fokus düyməyə qayıdır. */

    let openSheet = null;
    let sheetReturnFocus = null;

    function closeSheet() {
        if (!openSheet) return;
        openSheet.classList.remove('is-open');
        openSheet = null;
        root.classList.remove('az-sheet-open');
        if (sheetReturnFocus && typeof sheetReturnFocus.focus === 'function') sheetReturnFocus.focus();
        sheetReturnFocus = null;
    }

    function showSheet(sheet, trigger) {
        if (!sheet) return;
        closeSheet();
        openSheet = sheet;
        sheetReturnFocus = trigger || null;
        sheet.classList.add('is-open');
        root.classList.add('az-sheet-open');
        const first = sheet.querySelector('.az-sheet-item, .az-select, button, a');
        if (first) first.focus();
    }

    document.addEventListener('click', function (e) {
        const opener = e.target.closest('[data-sheet]');
        if (opener) {
            e.preventDefault();
            showSheet(document.querySelector(opener.getAttribute('data-sheet')), opener);
            return;
        }

        // Pərdə (data-mnav-close) həm menyunu, həm lövhəni bağlayır
        if (e.target.closest('[data-sheet-close]') || e.target.closest('[data-mnav-close]')) {
            closeSheet();
            return;
        }

        if (openSheet && !e.target.closest('.az-sheet')) closeSheet();
    });

    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') closeSheet();
    });

    document.querySelectorAll('.az-sheet').forEach(function (sheet) {
        dragToClose(sheet, closeSheet);
    });

    const mnav = document.getElementById('azMobileNav');
    if (mnav) {
        dragToClose(mnav, function () {
            const burger = document.querySelector('[data-mnav-open]');
            if (burger) burger.click();
        });
    }


    /* ============ yalnız prototip — tətbiqə köçürülmür ============
     * Aşağıdakı məlumat və render Blazor-un işidir (Schedule.razor / Home.razor artıq belə məlumat çəkir).
     * Prototipdə günlər lenti, bir gün görünüşü və bugünkü dərslər bu cədvəldən qurulur. */

    const PAIRS = [
        { start: '08:30', end: '09:50', n: '1-ci' },
        { start: '10:00', end: '11:20', n: '2-ci' },
        { start: '11:30', end: '12:50', n: '3-cü' },
        { start: '13:00', end: '14:20', n: '4-cü' }
    ];

    const TYPES = { lecture: 'Mühazirə', seminar: 'Seminar', laboratory: 'Laboratoriya' };

    const DAYS = [
        {
            name: 'Bazar ertəsi', short: 'B.e', day: 21, date: '21 sentyabr', lessons: [
                { p: 0, subject: 'Nəzəri mexanika', type: 'lecture', room: '210', teacher: 'R. Vəliyev' },
                { p: 1, subject: 'Geodeziya', type: 'laboratory', room: 'II korpus, 118', teacher: 'E. Cəfərov' },
                { p: 3, subject: 'Xarici dil (ingilis)', type: 'seminar', room: '402', teacher: 'G. Səlimova' }
            ]
        },
        {
            name: 'Çərşənbə axşamı', short: 'Ç.a', day: 22, date: '22 sentyabr', today: true, lessons: [
                { p: 0, subject: 'Mühəndis qrafikası', type: 'lecture', room: '314', teacher: 'T. Quliyev', done: true },
                { p: 1, subject: 'Tikinti materialları', type: 'laboratory', room: 'II korpus, 214', teacher: 'N. Əliyev', now: true },
                { p: 2, subject: 'Ali riyaziyyat', type: 'seminar', room: '305', teacher: 'S. Hüseynova' }
            ]
        },
        {
            name: 'Çərşənbə', short: 'Ç', day: 23, date: '23 sentyabr', lessons: [
                { p: 0, subject: 'Beton və dəmir-beton konstruksiyalar', type: 'lecture', room: '216', teacher: 'R. Vəliyev' },
                { p: 1, subject: 'Tikinti materialları', type: 'seminar', room: 'II korpus, 214', teacher: 'N. Əliyev' },
                { p: 2, subject: 'Memarlıq layihələndirilməsi', type: 'laboratory', room: '120', teacher: 'A. İsmayılova' },
                { p: 3, subject: 'Ali riyaziyyat', type: 'lecture', room: '305', teacher: 'S. Hüseynova' }
            ]
        },
        {
            name: 'Cümə axşamı', short: 'C.a', day: 24, date: '24 sentyabr', lessons: [
                { p: 1, subject: 'Nəzəri mexanika', type: 'seminar', room: '210', teacher: 'R. Vəliyev' },
                { p: 2, subject: 'Mühəndis qrafikası', type: 'laboratory', room: '314', teacher: 'T. Quliyev', week: 'upper' }
            ]
        },
        {
            name: 'Cümə', short: 'C', day: 25, date: '25 sentyabr', lessons: [
                { p: 0, subject: 'Geodeziya', type: 'lecture', room: 'II korpus, 118', teacher: 'E. Cəfərov' },
                { p: 1, subject: 'Xarici dil (ingilis)', type: 'seminar', room: '402', teacher: 'G. Səlimova' },
                { p: 2, subject: 'Beton və dəmir-beton konstruksiyalar', type: 'seminar', room: '216', teacher: 'R. Vəliyev' }
            ]
        },
        { name: 'Şənbə', short: 'Ş', day: 26, date: '26 sentyabr', lessons: [] }
    ];

    const TODAY = 1;
    let selectedDay = TODAY;

    function lessonHtml(lesson) {
        const pair = PAIRS[lesson.p];
        let tags = '<span class="az-pill az-lesson-type">' + TYPES[lesson.type] + '</span>';
        if (lesson.week === 'upper') tags += ' <span class="az-pill upper"><i class="fa-solid fa-arrow-up" aria-hidden="true"></i> Üst həftə</span>';
        if (lesson.now) tags += ' <span class="az-pill ok"><i class="fa-solid fa-circle" aria-hidden="true"></i> İndi</span>';

        return '<div class="az-lesson type-' + lesson.type + (lesson.now ? ' is-now' : '') + (lesson.done ? ' is-dim' : '') + '">' +
            '<div class="az-lesson-time"><b>' + pair.start + '</b><span>' + pair.end + '</span><em>' + pair.n + ' para</em></div>' +
            '<div class="az-lesson-body">' +
            '<div class="az-lesson-tags">' + tags + '</div>' +
            '<b class="az-lesson-subject">' + lesson.subject + '</b>' +
            '<div class="az-lesson-meta">' +
            '<span><i class="fa-solid fa-user-tie" aria-hidden="true"></i> ' + lesson.teacher + '</span>' +
            '<span><i class="fa-solid fa-location-dot" aria-hidden="true"></i> ' + lesson.room + '</span>' +
            '</div></div></div>';
    }

    function dayLabel(day) {
        return day.lessons.length === 0 ? 'dərs yoxdur' : day.lessons.length + ' para';
    }

    function renderStrips() {
        document.querySelectorAll('[data-daystrip]').forEach(function (strip) {
            const selectable = strip.hasAttribute('data-daystrip-select');
            strip.innerHTML = DAYS.map(function (day, i) {
                const dots = day.lessons.slice(0, 4).map(function () { return '<i></i>'; }).join('');
                const cls = ['az-daystrip-day'];
                if (day.today) cls.push('is-today');
                if (selectable && i === selectedDay) cls.push('is-on');
                if (!selectable && day.today) cls.push('is-on');
                if (!day.lessons.length) cls.push('is-off');
                return '<button type="button" class="' + cls.join(' ') + '" data-day="' + i + '" role="tab"' +
                    ' aria-selected="' + (i === selectedDay ? 'true' : 'false') + '"' +
                    ' aria-label="' + day.name + ', ' + day.date + ', ' + dayLabel(day) + '">' +
                    day.short + '<b>' + day.day + '</b><span class="dots">' + dots + '</span></button>';
            }).join('');
        });
    }

    function renderDay() {
        const day = DAYS[selectedDay];
        const pane = document.querySelector('[data-daypane]');
        if (!pane) return;

        const name = document.querySelector('[data-daypane-name]');
        const date = document.querySelector('[data-daypane-date]');
        if (name) name.textContent = day.name;
        if (date) date.textContent = day.date + ' · ' + dayLabel(day);

        pane.innerHTML = day.lessons.length
            ? day.lessons.map(lessonHtml).join('')
            : '<div class="az-state az-state-success az-state-compact" role="status">' +
              '<span class="az-state-icon" aria-hidden="true"><i class="fa-solid fa-mug-hot"></i></span>' +
              '<h2 class="az-state-title">Bu gün dərs yoxdur</h2>' +
              '<p class="az-state-text">Həftənin qalan günlərinə lentdən baxa bilərsən.</p></div>';
        renderStrips();
    }

    function renderToday() {
        const list = document.querySelector('[data-today-list]');
        if (list) list.innerHTML = DAYS[TODAY].lessons.map(lessonHtml).join('');

        const all = document.querySelector('[data-week-all]');
        if (all) {
            all.innerHTML = DAYS.map(function (day) {
                return '<section class="az-day' + (day.today ? ' is-today' : '') + (day.lessons.length ? '' : ' is-empty') + '">' +
                    '<header class="az-day-h"><div><b>' + day.name + '</b><span>' + day.date + '</span></div>' +
                    (day.today ? '<span class="az-pill ok">Bu gün</span>' : '<em>' + dayLabel(day) + '</em>') + '</header>' +
                    '<div class="az-day-b">' + (day.lessons.length ? day.lessons.map(lessonHtml).join('') : '<p class="az-day-empty">Dərs yoxdur</p>') + '</div></section>';
            }).join('');
        }
    }

    function setScreen(screen) {
        root.dataset.screen = screen;
        document.querySelectorAll('.az-tabbar-item[data-screen-go]').forEach(function (item) {
            const on = item.dataset.screenGo === screen;
            item.classList.toggle('is-on', on);
            if (on) item.setAttribute('aria-current', 'page');
            else item.removeAttribute('aria-current');
        });
        window.scrollTo({ top: 0, behavior: 'instant' in document.body.style ? 'instant' : 'auto' });
        root.setAttribute('data-chrome', 'shown');
        lastY = 0;
    }

    document.addEventListener('click', function (e) {
        const go = e.target.closest('[data-screen-go]');
        if (go) {
            e.preventDefault();
            setScreen(go.dataset.screenGo);
            return;
        }

        const dayBtn = e.target.closest('[data-day]');
        if (dayBtn) {
            selectedDay = Number(dayBtn.dataset.day);
            const strip = dayBtn.closest('[data-daystrip]');
            if (strip && strip.dataset.screenLink) setScreen(strip.dataset.screenLink);
            renderDay();
            return;
        }

        if (e.target.closest('[data-day-prev]')) { selectedDay = (selectedDay + DAYS.length - 1) % DAYS.length; renderDay(); return; }
        if (e.target.closest('[data-day-next]')) { selectedDay = (selectedDay + 1) % DAYS.length; renderDay(); return; }

        const link = e.target.closest('a[href="#"]');
        if (link) e.preventDefault();
    });

    /* Gün panelini sağa-sola sürüşdürmək (tətbiqdə də eyni olacaq) */
    const pane = document.querySelector('[data-daypane]');
    if (pane) {
        let x0 = null;
        pane.addEventListener('pointerdown', function (e) { x0 = e.clientX; });
        pane.addEventListener('pointerup', function (e) {
            if (x0 === null) return;
            const dx = e.clientX - x0;
            x0 = null;
            if (Math.abs(dx) < 60) return;
            selectedDay = (selectedDay + (dx < 0 ? 1 : DAYS.length - 1)) % DAYS.length;
            renderDay();
        });
    }

    /* Qonaq ↔ tələbə */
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
    setAuth(fromUrl === 'in' || fromUrl === 'out' ? fromUrl : saved === 'out' ? 'out' : 'in');

    renderToday();
    renderDay();
})();
