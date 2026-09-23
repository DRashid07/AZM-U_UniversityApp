(function () {
    /* Keçidlər prototipinin davranışı.
     * «→ app.js» bölmələri tətbiqə köçürüləndə app.js-ə gedir (başlıqlarında yazılıb necə bağlanır);
     * «yalnız prototip» bölməsi Blazor-un enhanced navigation-ını təqlid edir: klik → gecikmə (server) → <main> yenilənir. */

    const root = document.documentElement;
    const main = document.getElementById('main');
    const progress = document.querySelector('.az-progress');
    const bar = progress.querySelector('i');
    const layer = document.querySelector('.az-skel-layer');
    const systemReduce = window.matchMedia('(prefers-reduced-motion: reduce)');
    const canTransition = typeof document.startViewTransition === 'function';

    const variant = function () { return root.getAttribute('data-variant') || 'D'; };
    const reduced = function () { return systemReduce.matches || root.classList.contains('proto-reduce'); };


    /* ============ → app.js: irəliləmə xətti (bütün versiyalar) ============
     * Tətbiqdə: daxili linkə klik (capture fazasında, Blazor-dan əvvəl), GET/POST forması və popstate başladır;
     * Blazor.addEventListener('enhancedload') bitirir. 10 saniyədən sonra özü bitir (xəta səhifəsi və s.). */

    let trickle = null;
    let settle = null;

    function progressStart() {
        if (trickle) trickle.cancel();
        if (settle) { settle.cancel(); settle = null; }
        progress.classList.add('is-on');
        // Əvvəl sürətlə 30 %-ə, sonra yavaşlayaraq 85 %-ə — «işləyir», amma heç vaxt «bitdi» demir
        trickle = bar.animate(
            [{ transform: 'scaleX(0)' }, { transform: 'scaleX(.3)', offset: .12 }, { transform: 'scaleX(.85)' }],
            { duration: 2800, easing: 'cubic-bezier(.1, .6, .2, 1)', fill: 'forwards' });
    }

    function progressDone() {
        if (!trickle) return;
        const from = getComputedStyle(bar).transform;
        trickle.cancel();
        trickle = null;
        settle = bar.animate(
            [{ transform: from === 'none' ? 'scaleX(0)' : from }, { transform: 'scaleX(1)' }],
            { duration: 180, easing: 'ease-out', fill: 'forwards' });
        settle.onfinish = function () {
            progress.classList.remove('is-on');
            const done = settle;
            setTimeout(function () { if (settle === done) { done.cancel(); settle = null; } }, 450);
        };
    }


    /* ============ → app.js: yeni məzmunun girişi (B, C-nin ehtiyatı, D) ============
     * Tətbiqdə enhancedload-da və ilk yüklənmədə çağırılır. Hər birbaşa uşağa sıra nömrəsi (--i) yazılır:
     * bölmələr 40 ms fərqlə gəlir. Animasiya bitəndən sonra sinif götürülür (yapışqan zolaqlara transform qalmasın). */

    let enterTimer = 0;

    function enter() {
        if (variant() === 'A') return;
        Array.from(main.children).forEach(function (el, i) { el.style.setProperty('--i', i); });
        main.classList.remove('az-enter');
        void main.offsetWidth;
        main.classList.add('az-enter');
        clearTimeout(enterTimer);
        enterTimer = setTimeout(function () { main.classList.remove('az-enter'); }, 700);
    }

    // Menyu sətirləri ardıcıl gəlsin (CSS --i ilə)
    document.querySelectorAll('.az-sitenav-list > li, .az-sitenav-account, .az-sitenav-foot').forEach(function (el, i) {
        el.style.setProperty('--i', i);
    });


    /* ============ → app.js: skelet (D) ============
     * Klikdən 100 ms sonra cavab hələ gəlməyibsə, hədəf səhifənin skeleti başlığın altında göstərilir.
     * Tətbiqdə hansı skeletin göstəriləcəyi ünvandan seçilir (/schedule…, /announcements/{id}, /announcements, qalanı ümumi).
     * Qat <main>-dən kənardadır — Blazor-un DOM-una toxunmur; enhancedload-da sönür. */

    const SK = function (cls, style) { return '<div class="az-skel ' + cls + '"' + (style ? ' style="' + style + '"' : '') + '></div>'; };

    const SKELETONS = {
        home: {
            page: 'az-page az-home',
            html: SK('sk-hero') + '<div style="height:14px"></div>' + SK('sk-line w40') + SK('sk-row') + SK('sk-row') + SK('sk-row') +
                '<div class="sk-grid">' + SK('sk-card') + SK('sk-card') + '</div>'
        },
        schedule: {
            page: 'az-page',
            html: SK('sk-crumbs') + SK('sk-h1', 'width:34%') + SK('sk-line w70') + SK('sk-block', 'height:64px') + SK('sk-block', 'height:150px') +
                '<div class="sk-grid">' + SK('sk-card', 'height:260px') + SK('sk-card', 'height:260px') + '</div>'
        },
        announcements: {
            page: 'az-page',
            html: SK('sk-crumbs', 'width:28%') + SK('sk-h1', 'width:36%') + SK('sk-line w90') + SK('sk-line w40') + SK('sk-search') + SK('sk-tabs') +
                SK('sk-row', 'height:118px') + SK('sk-row', 'height:118px') + SK('sk-row', 'height:118px')
        },
        detail: {
            page: 'az-page',
            html: SK('sk-crumbs', 'width:60%') + SK('sk-line w40', 'width:22%') + SK('sk-article')
        }
    };

    function showSkeleton(page) {
        const sk = SKELETONS[page] || SKELETONS.announcements;
        layer.innerHTML = '<div class="' + sk.page + '">' + sk.html + '</div>';
        layer.style.top = main.offsetTop + 'px';
        // Yeni səhifə yuxarıdan açılır — skelet də
        window.scrollTo(0, 0);
        layer.classList.add('is-on');
    }

    function hideSkeleton() {
        layer.classList.remove('is-on');
    }


    /* ============ → app.js: tema keçidi (B, D: rənglər yumşaq; C: dairə ilə açılır) ============
     * Tətbiqdə app.js-in applyTheme() funksiyasının içində. Capture fazasında tutulur ki, app.js-in öz dinləyicisi
     * ikinci dəfə dəyişməsin (prototipdə app.js-ə toxunmuruq). */

    document.addEventListener('click', function (e) {
        const toggle = e.target.closest('[data-theme-toggle]');
        if (!toggle || variant() === 'A' || reduced()) return;

        e.stopPropagation();
        const next = root.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
        const apply = function () {
            root.setAttribute('data-theme', next);
            try { localStorage.setItem('az_theme', next); } catch (err) { }
        };

        if (variant() === 'C' && canTransition) {
            const r = toggle.getBoundingClientRect();
            const x = r.left + r.width / 2;
            const y = r.top + r.height / 2;
            const radius = Math.hypot(Math.max(x, window.innerWidth - x), Math.max(y, window.innerHeight - y));
            root.classList.add('az-vt-theme');
            const vt = document.startViewTransition(apply);
            vt.ready.then(function () {
                root.animate(
                    { clipPath: ['circle(0 at ' + x + 'px ' + y + 'px)', 'circle(' + radius + 'px at ' + x + 'px ' + y + 'px)'] },
                    { duration: 480, easing: 'cubic-bezier(.2, 0, 0, 1)', pseudoElement: '::view-transition-new(root)' });
            }).catch(function () { });
            vt.finished.finally(function () { root.classList.remove('az-vt-theme'); });
            return;
        }

        root.classList.add('az-theme-fade');
        apply();
        setTimeout(function () { root.classList.remove('az-theme-fade'); }, 360);
    }, true);


    /* ============ yalnız prototip — tətbiqə köçürülmür ============
     * Səhifələr <template>-lərdədir, məlumat saxtadır. navigate() Blazor-un enhanced navigation-ını təqlid edir:
     * klik → serverin cavabı (panel: 120 / 450 / 1500 ms) → <main> yenilənir. */

    const PAIRS = [
        { start: '08:30', end: '09:50', n: '1-ci' },
        { start: '10:00', end: '11:20', n: '2-ci' },
        { start: '11:30', end: '12:50', n: '3-cü' },
        { start: '13:00', end: '14:20', n: '4-cü' }
    ];

    const TYPES = { lecture: 'Mühazirə', seminar: 'Seminar', laboratory: 'Laboratoriya' };

    const DAYS = [
        { name: 'Bazar ertəsi', short: 'B.e', day: 21, date: '21 sentyabr', lessons: [
            { p: 0, subject: 'Nəzəri mexanika', type: 'lecture', room: '210', teacher: 'R. Vəliyev' },
            { p: 1, subject: 'Geodeziya', type: 'laboratory', room: 'II korpus, 118', teacher: 'E. Cəfərov' },
            { p: 3, subject: 'Xarici dil (ingilis)', type: 'seminar', room: '402', teacher: 'G. Səlimova' }] },
        { name: 'Çərşənbə axşamı', short: 'Ç.a', day: 22, date: '22 sentyabr', today: true, lessons: [
            { p: 0, subject: 'Mühəndis qrafikası', type: 'lecture', room: '314', teacher: 'T. Quliyev', done: true },
            { p: 1, subject: 'Tikinti materialları', type: 'laboratory', room: 'II korpus, 214', teacher: 'N. Əliyev', now: true },
            { p: 2, subject: 'Ali riyaziyyat', type: 'seminar', room: '305', teacher: 'S. Hüseynova' }] },
        { name: 'Çərşənbə', short: 'Ç', day: 23, date: '23 sentyabr', lessons: [
            { p: 0, subject: 'Beton və dəmir-beton konstruksiyalar', type: 'lecture', room: '216', teacher: 'R. Vəliyev' },
            { p: 1, subject: 'Tikinti materialları', type: 'seminar', room: 'II korpus, 214', teacher: 'N. Əliyev' },
            { p: 2, subject: 'Memarlıq layihələndirilməsi', type: 'laboratory', room: '120', teacher: 'A. İsmayılova' }] },
        { name: 'Cümə axşamı', short: 'C.a', day: 24, date: '24 sentyabr', lessons: [
            { p: 1, subject: 'Nəzəri mexanika', type: 'seminar', room: '210', teacher: 'R. Vəliyev' },
            { p: 2, subject: 'Mühəndis qrafikası', type: 'laboratory', room: '314', teacher: 'T. Quliyev' }] },
        { name: 'Cümə', short: 'C', day: 25, date: '25 sentyabr', lessons: [
            { p: 0, subject: 'Geodeziya', type: 'lecture', room: 'II korpus, 118', teacher: 'E. Cəfərov' },
            { p: 1, subject: 'Xarici dil (ingilis)', type: 'seminar', room: '402', teacher: 'G. Səlimova' }] }
    ];

    const ANN = [
        { id: '1', src: 'university', pinned: true, icon: 'fa-building-columns', tone: 'pri', band: '',
          tags: [['pri', '<i class="fa-solid fa-thumbtack" aria-hidden="true"></i> Sancaqlanıb'], ['ok', 'Rəsmi'], ['tone-pri', 'Tədris']],
          title: 'Payız semestri üzrə imtahan cədvəli açıqlandı',
          text: 'İmtahanlar 5 yanvardan başlayır. Qrup üzrə cədvələ portalın «Cədvəl» bölməsindən baxa bilərsiniz.',
          author: 'Tədris şöbəsi', av: 'TŞ', when: '2 saat əvvəl' },
        { id: '2', src: 'university', icon: 'fa-flask', tone: 'ok', band: 'tone-ok',
          tags: [['ok', 'Rəsmi'], ['', 'İnşaat-texnologiya']],
          title: 'Laboratoriya işləri 25 sentyabrdan başlayır',
          text: 'Qruplar cədvəl üzrə II korpusun 118 saylı laboratoriyasına dəvət olunur. Xalatla gəlmək mütləqdir.',
          author: 'N. Əliyev', av: 'NƏ', when: 'dünən' },
        { id: '3', src: 'student', icon: 'fa-book', tone: 'acc', band: 'tone-acc',
          tags: [['acc', 'Kitab']],
          title: '«Nəzəri mexanika» dərsliyi satılır — 15 ₼',
          text: 'Səliqəli saxlanılıb, içində qeyd yoxdur. II korpusun qarşısında görüşmək olar.',
          author: 'Leyla H.', av: 'LH', when: '3 saat əvvəl' },
        { id: '4', src: 'student', icon: 'fa-house', tone: 'warn', band: 'tone-warn',
          tags: [['tone-warn', 'Yaşayış']],
          title: 'Yasamalda 2 otaqlı mənzilə otaq yoldaşı axtarılır',
          text: 'Universitetə 15 dəqiqəlik yoldur, kommunal daxil 180 ₼.',
          author: 'Kamran M.', av: 'KM', when: 'dünən' }
    ];

    function lessonHtml(lesson) {
        const pair = PAIRS[lesson.p];
        let tags = '<span class="az-pill az-lesson-type">' + TYPES[lesson.type] + '</span>';
        if (lesson.now) tags += ' <span class="az-pill ok"><i class="fa-solid fa-circle" aria-hidden="true"></i> İndi</span>';
        return '<div class="az-lesson type-' + lesson.type + (lesson.now ? ' is-now' : '') + (lesson.done ? ' is-dim' : '') + '">' +
            '<div class="az-lesson-time"><b>' + pair.start + '</b><span>' + pair.end + '</span><em>' + pair.n + ' para</em></div>' +
            '<div class="az-lesson-body"><div class="az-lesson-tags">' + tags + '</div>' +
            '<b class="az-lesson-subject">' + lesson.subject + '</b>' +
            '<div class="az-lesson-meta"><span><i class="fa-solid fa-user-tie" aria-hidden="true"></i> ' + lesson.teacher + '</span>' +
            '<span><i class="fa-solid fa-location-dot" aria-hidden="true"></i> ' + lesson.room + '</span></div></div></div>';
    }

    function tagsHtml(ann) {
        return ann.tags.map(function (t) { return '<span class="az-pill ' + t[0] + '">' + t[1] + '</span>'; }).join('');
    }

    // AnnouncementCard.razor-un markup-ı
    function cardHtml(ann, compact) {
        return '<a class="az-ann' + (compact ? ' is-compact' : '') + (ann.pinned ? ' is-pinned' : '') + ' is-' + (ann.src === 'student' ? 'student' : 'official') + '"' +
            ' href="/announcements/' + ann.id + '" data-go="detail" data-ann="' + ann.id + '">' +
            '<span class="az-ann-icon tone-' + ann.tone + '" aria-hidden="true"><i class="fa-solid ' + ann.icon + '"></i></span>' +
            '<span class="az-ann-main"><span class="az-ann-tags">' + tagsHtml(ann) + '</span>' +
            '<b class="az-ann-title">' + ann.title + '</b>' +
            (compact ? '' : '<span class="az-ann-text">' + ann.text + '</span>') +
            '<span class="az-ann-meta"><span class="az-av az-av-xs" aria-hidden="true">' + ann.av + '</span><span>' + ann.author + '</span>' +
            '<span class="az-dot" aria-hidden="true"></span><time>' + ann.when + '</time></span></span>' +
            '<span class="az-ann-go" aria-hidden="true"><i class="fa-solid fa-chevron-right"></i></span></a>';
    }

    const ORDER = { home: 0, schedule: 1, announcements: 2, detail: 3 };
    let current = null;
    let currentAnn = null;

    function annById(id) { return ANN.find(function (a) { return a.id === id; }) || ANN[0]; }

    function render(page, annId) {
        const tpl = document.querySelector('template[data-page="' + page + '"]');
        main.className = tpl.dataset.main;
        main.replaceChildren(tpl.content.cloneNode(true));
        document.title = tpl.dataset.title;

        main.querySelectorAll('[data-lessons]').forEach(function (el) {
            el.innerHTML = DAYS[Number(el.dataset.lessons) - 1].lessons.map(lessonHtml).join('');
        });

        const days = main.querySelector('[data-days]');
        if (days) {
            days.innerHTML = DAYS.map(function (day, i) {
                return '<section class="az-day' + (day.today ? ' is-today' : '') + '" id="gun-' + (i + 1) + '" aria-label="' + day.name + '">' +
                    '<header class="az-day-h"><div><b>' + day.name + '</b><span>' + day.date + '</span></div>' +
                    (day.today ? '<span class="az-pill ok">Bu gün</span>' : '<em>' + day.lessons.length + ' para</em>') + '</header>' +
                    '<div class="az-day-b">' + day.lessons.map(lessonHtml).join('') + '</div></section>';
            }).join('');
        }

        const jump = main.querySelector('[data-jump]');
        if (jump) {
            jump.innerHTML = DAYS.map(function (day, i) {
                return '<li><a href="#gun-' + (i + 1) + '"' + (day.today ? ' class="is-today"' : '') + '><span>' + (day.today ? 'Bu gün' : day.short) + '</span><b>' + day.day + '</b></a></li>';
            }).join('');
        }

        const ann = page === 'detail' ? annById(annId) : null;
        main.querySelectorAll('[data-feed]').forEach(function (feed) {
            const kind = feed.dataset.feed;
            const list = ANN.filter(function (a) {
                if (kind === 'all') return true;
                if (kind === 'others') return a !== ann;
                return a.src === kind;
            });
            feed.innerHTML = list.map(function (a) { return cardHtml(a, feed.hasAttribute('data-compact')); }).join('');
        });

        if (ann) {
            main.querySelector('[data-ann-title]').textContent = ann.title;
            main.querySelector('[data-ann-crumb]').textContent = ann.title.length > 48 ? ann.title.slice(0, 47) + '…' : ann.title;
            main.querySelector('[data-ann-tags]').innerHTML = tagsHtml(ann);
            main.querySelector('[data-ann-text]').textContent = ann.text;
            main.querySelector('[data-ann-av]').textContent = ann.av;
            main.querySelector('[data-ann-author]').textContent = ann.author;
            main.querySelector('[data-ann-when]').textContent = ann.when;
            main.querySelector('[data-ann-icon]').className = 'fa-solid ' + ann.icon;
            main.querySelector('[data-ann-band]').className = 'az-article-band ' + ann.band;
        }

        const section = page === 'detail' ? 'announcements' : page;
        document.querySelectorAll('[data-nav]').forEach(function (link) {
            if (link.dataset.nav === section) link.setAttribute('aria-current', 'page');
            else link.removeAttribute('aria-current');
        });

        current = page;
        currentAnn = ann ? ann.id : null;
    }

    function urlFor(page, annId) {
        const params = new URLSearchParams(location.search);
        params.set('page', page);
        if (annId) params.set('ann', annId); else params.delete('ann');
        return '?' + params.toString();
    }

    function latency() {
        const value = Number(sessionStorage.getItem('az_proto_net'));
        return value > 0 ? value : 450;
    }

    let navToken = 0;

    function navigate(page, options) {
        const opts = options || {};
        const token = ++navToken;
        const v = variant();
        const fromPage = current;
        const fromAnn = currentAnn;

        progressStart();
        const dimTimer = v === 'B' ? setTimeout(function () { main.classList.add('is-waiting'); }, 150) : 0;
        const skelTimer = v === 'D' ? setTimeout(function () { showSkeleton(page); }, 100) : 0;

        setTimeout(function () {
            if (token !== navToken) return;
            clearTimeout(dimTimer);
            clearTimeout(skelTimer);

            const direction = ORDER[page] >= ORDER[fromPage] ? 'forward' : 'back';

            const apply = function () {
                render(page, opts.annId);
                main.classList.remove('is-waiting');
                hideSkeleton();
                window.scrollTo(0, 0);
                if (opts.push !== false) history.pushState({ page: page, ann: opts.annId || null }, '', urlFor(page, opts.annId));
            };

            if (v === 'C' && canTransition && !reduced()) {
                root.setAttribute('data-vt-dir', direction);

                // Paylaşılan başlıq: kartdan elan səhifəsinə və geri. Köhnə səhifədə eyni ad iki yerdə olmasın.
                const title = opts.source && opts.source.querySelector('.az-ann-title');
                if (title && page === 'detail') {
                    const oldH1 = main.querySelector('.vt-title');
                    if (oldH1) oldH1.style.viewTransitionName = 'none';
                    title.style.viewTransitionName = 'az-ann-title';
                }

                const vt = document.startViewTransition(function () {
                    apply();
                    if (fromPage === 'detail' && page !== 'detail' && fromAnn) {
                        const back = main.querySelector('[data-ann="' + fromAnn + '"] .az-ann-title');
                        if (back) back.style.viewTransitionName = 'az-ann-title';
                    }
                });
                vt.finished.finally(function () {
                    root.removeAttribute('data-vt-dir');
                    main.querySelectorAll('.az-ann-title').forEach(function (t) { t.style.viewTransitionName = ''; });
                });
            } else {
                apply();
                enter();
            }

            progressDone();
        }, latency());
    }

    // Linklər Blazor-dan əvvəl (capture fazasında) tutulur — tətbiqdə irəliləmə xətti də belə başlayacaq
    document.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        const link = e.target.closest('a[href]');
        if (!link || link.closest('.az-jump')) return;

        if (link.hasAttribute('data-go')) {
            e.preventDefault();
            navigate(link.dataset.go, { annId: link.dataset.ann, source: link });
            return;
        }

        // Prototipdə olmayan səhifələr (bulud, profil …) — keçid yoxdur
        const href = link.getAttribute('href') || '';
        if (href.charAt(0) === '/' || href === '#') e.preventDefault();
    }, true);

    window.addEventListener('popstate', function (e) {
        const state = e.state || {};
        navigate(state.page || 'home', { annId: state.ann || null, push: false });
    });

    // Tablar və çiplər — seçilənin xətti/fonu animasiya olunsun
    document.addEventListener('click', function (e) {
        const button = e.target.closest('[data-tabs] > button');
        if (!button) return;
        button.parentElement.querySelectorAll(':scope > button').forEach(function (b) {
            const on = b === button;
            b.classList.toggle('is-on', on);
            b.setAttribute(b.getAttribute('role') === 'tab' ? 'aria-selected' : 'aria-pressed', on ? 'true' : 'false');
        });
    });

    /* Panel */
    const DESC = {
        A: '<b>Sakit.</b> Klikdən dərhal sonra yuxarıda narıncı xətt işləyir, düymə yüngülcə sıxılır. Məzmun animasiyasız dəyişir — ən az hərəkət.',
        B: '<b>Yumşaq.</b> A + gözləyərkən köhnə səhifə solğunlaşır, yenisi bölmə-bölmə 8 px aşağıdan çıxır (0,28 s). Menyu sətirləri ardıcıl gəlir, qruplar hündürlüyü ilə açılır, tema rəngləri yumşaq keçir.',
        C: '<b>Axıcı.</b> A + View Transitions: başlıq yerində qalır, məzmun irəli keçiddə sağdan, geri keçiddə soldan sürüşür; elan kartının başlığı elan səhifəsinin başlığına «uçur»; tema düymənin yerindən dairə ilə açılır.',
        D: '<b>Dərhal.</b> B-nin girişi, üstəlik klikdən 0,1 s sonra yeni səhifənin skeleti görünür — məlumat gələnə qədər səhifə artıq «açılıb». Yavaş şəbəkədə ən ani hiss.'
    };

    const NET = { 120: 'Sürətli', 450: '4G', 1500: 'Zəif şəbəkə' };
    const NAMES = { A: 'Sakit', B: 'Yumşaq', C: 'Axıcı', D: 'Dərhal' };

    function syncPanel() {
        const v = variant();
        const net = latency();
        document.querySelectorAll('[data-proto-variant]').forEach(function (b) { b.setAttribute('aria-pressed', b.dataset.protoVariant === v ? 'true' : 'false'); });
        document.querySelectorAll('[data-proto-net]').forEach(function (b) { b.setAttribute('aria-pressed', Number(b.dataset.protoNet) === net ? 'true' : 'false'); });
        let desc = DESC[v];
        if (v === 'C' && !canTransition) desc += ' <b>Bu brauzer View Transitions-ı dəstəkləmir — B kimi işləyir.</b>';
        document.querySelector('[data-proto-desc]').innerHTML = desc;
        document.querySelector('[data-proto-summary]').textContent = v + ' · ' + NAMES[v] + ' · ' + (NET[net] || net + ' ms');
        document.querySelector('[data-proto-reduce]').checked = root.classList.contains('proto-reduce');
    }

    document.addEventListener('click', function (e) {
        const vb = e.target.closest('[data-proto-variant]');
        if (vb) {
            root.setAttribute('data-variant', vb.dataset.protoVariant);
            try { sessionStorage.setItem('az_proto_variant', vb.dataset.protoVariant); } catch (err) { }
            syncPanel();
            return;
        }
        const nb = e.target.closest('[data-proto-net]');
        if (nb) {
            try { sessionStorage.setItem('az_proto_net', nb.dataset.protoNet); } catch (err) { }
            syncPanel();
            return;
        }
        if (e.target.closest('[data-proto-reload]')) location.reload();
    });

    document.querySelector('[data-proto-reduce]').addEventListener('change', function (e) {
        root.classList.toggle('proto-reduce', e.target.checked);
        try { sessionStorage.setItem('az_proto_reduce', e.target.checked ? '1' : ''); } catch (err) { }
        syncPanel();
    });

    /* İlk yüklənmə: səhifə və versiya ünvandan / sessiyadan */
    const params = new URLSearchParams(location.search);
    try {
        if (params.get('net')) sessionStorage.setItem('az_proto_net', params.get('net'));
        if (params.get('v')) sessionStorage.setItem('az_proto_variant', params.get('v'));
        if (sessionStorage.getItem('az_proto_reduce')) root.classList.add('proto-reduce');
    } catch (err) { }

    const startPage = ORDER[params.get('page')] !== undefined ? params.get('page') : 'home';
    render(startPage, params.get('ann'));
    history.replaceState({ page: startPage, ann: currentAnn }, '', urlFor(startPage, currentAnn));
    syncPanel();

    // → app.js: ilk açılışda da bölmələr yumşaq çıxır (B, C, D)
    enter();
})();
