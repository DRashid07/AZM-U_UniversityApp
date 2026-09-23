(function () {
    /* Mobil sayt prototipinin davranışı.
     * Yuxarıdakı iki bölmə tətbiqə köçürüləndə app.js-ə gedir (başlıqlarında yazılıb), aşağıdakı "yalnız prototip"
     * bölməsi köçürülmür — orada Blazor-un yerini saxta məlumat tutur.
     * Menyunun açılıb-bağlanması, Esc və tema düyməsi app.js-in öz mexanizmidir (data-mnav-open / setMobileNav). */

    const root = document.documentElement;
    const PHONE = 720;
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');


    /* ============ → app.js: sayt menyusu — başlığın altından açılır ============
     * Üst zolaq səhifə ilə yuxarı getdiyi üçün başlığın yeri dəyişir: menyu açılan an onun alt kənarı
     * --az-menu-top-a yazılır. Fokus ilk bölmə linkinə keçir (axtarış sahəsinə yox — telefonda klaviatura açılmasın).
     * Tətbiqdə: setMobileNav(true) içində placeMenu() + fokus seçicisinə '.az-sitenav-link' əlavə olunur,
     * bağlayan seçici '.az-mnav a' → '.az-mnav a, .az-sitenav a' olur. */

    function placeMenu() {
        const header = document.querySelector('.az-header');
        if (!header) return;
        const bottom = Math.max(0, Math.round(header.getBoundingClientRect().bottom));
        root.style.setProperty('--az-menu-top', bottom + 'px');
    }

    function closeMenu() {
        const burger = document.querySelector('.az-burger[data-mnav-open]');
        if (burger && root.classList.contains('az-mnav-open')) burger.click();
    }

    // app.js-in dinləyicisindən SONRA işləyir (skript sonra yüklənir): menyu artıq açılıb/bağlanıb
    document.addEventListener('click', function (e) {
        if (e.target.closest('[data-mnav-open]')) {
            if (!root.classList.contains('az-mnav-open')) return;
            placeMenu();
            const nav = document.getElementById('azMobileNav');
            const first = nav && nav.querySelector('.az-sitenav-link');
            if (first) first.focus();
            return;
        }

        if (e.target.closest('.az-sitenav a')) closeMenu();
    });

    window.addEventListener('resize', function () {
        if (root.classList.contains('az-mnav-open')) placeMenu();
    });


    /* ============ → app.js: «günə keç» — oxunan günü işarələmək ============
     * Günlər alt-alta durur; yapışqan zolaqdakı link hansı günün başlığı yuxarıdadırsa onu göstərir
     * (aria-current="location"). Linkə klik həmin günə hamar sürüşdürür (hərəkəti azaldılıbsa birdən),
     * fokusu günün bölməsinə verir. Tətbiqdə initJumpNav() həm ilk yüklənmədə, həm onPageChange-də çağırılır. */

    let jumpTicking = false;

    function syncJump() {
        jumpTicking = false;
        const nav = document.querySelector('.az-jump');
        if (!nav || !nav.offsetParent) return;

        const line = nav.getBoundingClientRect().bottom + 12;
        let current = null;
        nav.querySelectorAll('a[href^="#"]').forEach(function (link) {
            const day = document.getElementById(link.getAttribute('href').slice(1));
            if (day && day.getBoundingClientRect().top <= line) current = link;
        });

        nav.querySelectorAll('a[href^="#"]').forEach(function (link) {
            if (link === current) link.setAttribute('aria-current', 'location');
            else link.removeAttribute('aria-current');
        });
    }

    function scheduleJump() {
        if (jumpTicking) return;
        jumpTicking = true;
        requestAnimationFrame(syncJump);
    }

    window.addEventListener('scroll', scheduleJump, { passive: true });
    window.addEventListener('resize', scheduleJump);

    function goToDay(id) {
        const day = document.getElementById(id);
        if (!day) return false;
        day.scrollIntoView({ behavior: reducedMotion.matches ? 'auto' : 'smooth', block: 'start' });
        if (!day.hasAttribute('tabindex')) day.setAttribute('tabindex', '-1');
        day.focus({ preventScroll: true });
        try { history.replaceState(history.state, '', '#' + id); } catch (err) { }
        return true;
    }

    document.addEventListener('click', function (e) {
        const link = e.target.closest('.az-jump a[href^="#"]');
        if (!link) return;
        if (goToDay(link.getAttribute('href').slice(1))) e.preventDefault();
    });


    /* ============ yalnız prototip — tətbiqə köçürülmür ============
     * Aşağıdakı məlumat və render Blazor-un işidir (Schedule.razor / Home.razor artıq belə məlumat çəkir). */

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

    // LessonItem.razor-un markup-ı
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

    function render() {
        const today = DAYS.find(function (d) { return d.today; });
        const todayList = document.querySelector('[data-today-list]');
        if (todayList && today) todayList.innerHTML = today.lessons.map(lessonHtml).join('');

        // Schedule.razor-un .az-day kartları — id="gun-N" yeni (lövbər)
        const days = document.querySelector('[data-week-days]');
        if (days) {
            days.innerHTML = DAYS.map(function (day, i) {
                const id = 'gun-' + (i + 1);
                const badge = day.today
                    ? '<span class="az-pill ok">Bu gün</span>'
                    : '<em>' + (day.lessons.length ? day.lessons.length + ' para' : 'dərs yoxdur') + '</em>';
                const body = day.lessons.length
                    ? day.lessons.map(lessonHtml).join('')
                    : '<p class="az-day-empty"><i class="fa-solid fa-mug-hot" aria-hidden="true"></i> Dərs yoxdur</p>';
                return '<section class="az-day' + (day.today ? ' is-today' : '') + (day.lessons.length ? '' : ' is-empty') + '" id="' + id + '" aria-label="' + day.name + '">' +
                    '<header class="az-day-h"><div><b>' + day.name + '</b><span>' + day.date + '</span></div>' + badge + '</header>' +
                    '<div class="az-day-b">' + body + '</div></section>';
            }).join('');
        }

        const jump = document.querySelector('[data-jump]');
        if (jump) {
            jump.innerHTML = DAYS.map(function (day, i) {
                const cls = [day.today ? 'is-today' : '', day.lessons.length ? '' : 'is-off'].filter(Boolean).join(' ');
                const label = day.name + ', ' + day.date + (day.lessons.length ? ', ' + day.lessons.length + ' para' : ', dərs yoxdur');
                return '<li><a href="#gun-' + (i + 1) + '"' + (cls ? ' class="' + cls + '"' : '') + ' aria-label="' + label + '">' +
                    '<span>' + (day.today ? 'Bu gün' : day.short) + '</span><b>' + day.day + '</b></a></li>';
            }).join('');
        }
    }

    /* Ekranlar: real saytda bunlar ayrı səhifələrdir (/, /schedule/844a5, /announcements) */
    const screenButtons = document.querySelectorAll('[data-proto-screen]');

    function setScreen(screen, hash) {
        root.dataset.screen = screen;

        screenButtons.forEach(function (b) { b.setAttribute('aria-pressed', b.dataset.protoScreen === screen ? 'true' : 'false'); });

        document.querySelectorAll('[data-nav]').forEach(function (link) {
            if (link.dataset.nav === screen) link.setAttribute('aria-current', 'page');
            else link.removeAttribute('aria-current');
        });

        // Elanlar bölməsində menyunun «Elanlar» qrupu açıq gəlir (Blazor Section-a görə edir)
        document.querySelectorAll('[data-nav-group]').forEach(function (summary) {
            summary.parentElement.open = summary.dataset.navGroup === screen;
        });

        try { sessionStorage.setItem('az_proto_screen', screen); } catch (e) { }

        if (hash && goToDay(hash.slice(1))) return;
        window.scrollTo(0, 0);
        scheduleJump();
    }

    document.addEventListener('click', function (e) {
        const go = e.target.closest('[data-screen-go]');
        if (go) {
            e.preventDefault();
            const href = go.getAttribute('href') || '';
            // Keçid menyu bağlandıqdan sonra olsun (yuxarıdakı dinləyici bağlayır)
            setTimeout(function () { setScreen(go.dataset.screenGo, href.indexOf('#gun-') === 0 ? href : null); }, 0);
            return;
        }

        const proto = e.target.closest('[data-proto-screen]');
        if (proto) {
            setScreen(proto.dataset.protoScreen, null);
            return;
        }

        const link = e.target.closest('a[href="#"]');
        if (link) e.preventDefault();
    });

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

    const params = new URLSearchParams(location.search);
    let savedAuth = null;
    let savedScreen = null;
    try {
        savedAuth = sessionStorage.getItem('az_proto_auth');
        savedScreen = sessionStorage.getItem('az_proto_screen');
    } catch (e) { }

    const authParam = params.get('auth');
    const screenParam = params.get('screen');
    const screens = ['home', 'schedule', 'announcements'];

    render();
    setAuth(authParam === 'in' || authParam === 'out' ? authParam : savedAuth === 'out' ? 'out' : 'in');
    setScreen(screens.indexOf(screenParam) >= 0 ? screenParam : screens.indexOf(savedScreen) >= 0 ? savedScreen : 'home',
        /^#gun-\d$/.test(location.hash) ? location.hash : null);
})();
