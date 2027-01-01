/* ── Small interop helpers ───────────────────────────────────────────────────
   Generic browser calls a Blazor component cannot make on its own. Note that
   getItem / setItem take the RAW key and do not apply the storage prefix — they
   are a plain localStorage bridge for an app's own keys, not a view onto the
   library's settings, which live under the prefix and are reached through
   sednaUi.settings.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var readRaw = ui._.readRaw;

    /* Opens an address in a new tab, for a call an app makes from code that has no link to
       click: after work that ends in a file, a report or a record's own page. A web address
       (http, https, or a relative one, which is the page's own origin) and a `blob:` address, which is
       how a file the page generated is opened. Anything else — `javascript:`, `data:`, `file:`,
       the empty string — is refused, and the call says whether a tab was asked for. A relative
       address is resolved against the document's base, which a Blazor app sets. */
    ui.openTab = function (url) {
        // The one address rule first (ui._.safeHref), then what only a tab needs: a blob: address.
        var address = ui._.safeHref(url) || (/^blob:/i.test(String(url == null ? '' : url).trim()) ? String(url).trim() : null);
        if (!address) return false;
        var parsed;
        try { parsed = new URL(address, document.baseURI); } catch (e) { return false; }   // `new URL` throws on an address that cannot be parsed
        if (!/^(https?|blob):$/.test(parsed.protocol)) return false;
        window.open(parsed.href, '_blank', 'noopener,noreferrer');
        return true;
    };

    /* Copies text to the clipboard and returns whether it worked, so the caller can say so
       either way. The asynchronous Clipboard API only: it needs a secure context (https or
       localhost), and where there is none, or the page is not focused, or the reader refused,
       the answer is false. */
    ui.copyText = async function (text) {
        try {
            if (navigator.clipboard && window.isSecureContext) {
                await navigator.clipboard.writeText(text);
                return true;
            }
        } catch (e) { /* refused */ }
        return false;
    };

    ui.viewportWidth = function () {
        return window.innerWidth;
    };

    /* Scrolls the frame's page column back to the top.

       `.page` is the only scroll container in the frame, so the window's own scroll
       position is always 0 and nothing the router does moves it. Navigating therefore
       leaves the new page at the previous page's offset — halfway down, on a route the
       reader has just arrived at. Call this from a LocationChanged handler.

       The window as well, always: under .layout--flow on a phone the document is the
       scroller, and for a page that is not inside the frame — a bare-layout sign-in
       screen — it is the only one.

       Back and Forward are the exception. The browser keeps the window's position for each
       entry of the history and knows nothing of a box inside the page, so the position of the
       page column is kept here, and a reader who goes back stands where they left. The call
       from LocationChanged leaves that alone. It ends when the reader acts, or when anything
       scrolls the page up: the app to a record, a screen reader through the text. */
    var RETURN_MS = 5000;    // how long a page that is still rendering is brought back to its place
    var left = new Map();    // the key of a history entry -> where its page stood
    var back = null;         // after Back or Forward, until settled: where the page and the window
                             // stood, `at` where they were last put, the observer and its timer

    function pageColumn() { return document.querySelector('.page, .full-layout--panes'); }

    // Whether something scrolled a box up from where it was put. One whose content became shorter
    // stands at its end instead.
    function scrolledUp(box, from) { return box.scrollTop < from - 1 && box.scrollTop < box.scrollHeight - box.clientHeight - 1; }

    // A page still being rendered is too short to stand where it stood, so this runs again with
    // each change to it.
    function restore() {
        var page = pageColumn(), root = document.scrollingElement, at = back.at;
        if (at && ((page && page === at.el && scrolledUp(page, at.page)) || scrolledUp(root, at.win))) { settled(); return; }
        if (page && page.scrollTop < back.page) page.scrollTop = back.page;
        if (root.scrollTop < back.win) window.scrollTo({ top: back.win, behavior: 'instant' });
        back.at = { el: page, page: page ? page.scrollTop : 0, win: root.scrollTop };
    }
    function settled() {
        if (!back) return;
        back.observer.disconnect();
        clearTimeout(back.timer);
        back = null;
    }
    function toTop() {
        var page = pageColumn();
        if (page) page.scrollTop = 0;
        window.scrollTo(0, 0);
    }

    // Without the Navigation API a page starts at the top after Back, as after any other move.
    if (window.navigation) navigation.addEventListener('currententrychange', function (e) {
        // An entry rewritten in place has the same key, and is not somewhere else.
        if (!e.navigationType || e.navigationType === 'replace') return;
        settled();
        var page = pageColumn(), now = navigation.currentEntry;
        left.set(e.from.key, { page: page ? page.scrollTop : 0, win: window.scrollY });
        var was = e.navigationType === 'traverse' && now ? left.get(now.key) : null;
        if (!was) return;
        back = { page: was.page, win: was.win, observer: new MutationObserver(restore), timer: setTimeout(settled, RETURN_MS) };
        back.observer.observe(document.documentElement, { childList: true, subtree: true, attributes: true, characterData: true });
    });
    // The reader who scrolls or presses goes on from where they are. A press a screen reader
    // makes is a click alone.
    ['wheel', 'pointerdown', 'keydown', 'click'].forEach(function (type) {
        document.addEventListener(type, settled, { capture: true, passive: true });
    });

    ui.scrollPageTop = function () {
        // The place left may be higher up than where the page being left stands now.
        if (back) { if (!back.placed) { back.placed = true; back.at = null; toTop(); } restore(); }
        else toTop();
    };

    // The app moves the page itself from here on.
    ui._.pageMoved = settled;

    /* The browser's own IANA time zone — "Europe/Lisbon", never an offset, because an
       offset is only true until the next transition.

       Read from Intl on every call rather than stored: it is not a preference, so it
       has no key under the storage prefix and nothing to invalidate when a reader
       travels. The boot script's data-tz-cookie is the other half of the same
       question — the cookie is what a server-rendered app's FIRST render reads,
       before there is a circuit to call this from.

       null where the zone is not named, so a caller falls back to its own
       configured zone instead of to a wrong one. */
    ui.timeZone = function () {
        return Intl.DateTimeFormat().resolvedOptions().timeZone || null;
    };

    ui.getItem = function (k) { return readRaw(k); };

    // null removes the key, so getItem answers null again rather than the text "null".
    ui.setItem = function (k, value) {
        try {
            if (value === null || value === undefined) localStorage.removeItem(k);
            else localStorage.setItem(k, value);
        } catch (e) { /* ignore */ }
    };

    /* ── The settings bridge ─────────────────────────────────────────────────
       sednaUi.settings.onChange takes a function, and a .NET object reference is
       not one — so the id/handle plumbing lives here rather than making
       10-settings.js know what Blazor is.

       An id rather than the reference itself, because the reference cannot be
       compared across calls: two InvokeAsync calls carrying "the same" object
       arrive as two different objects, so an unwatch keyed on it would never
       match.

       .NET answers a call on a disposed reference with an error, and answers no other
       call with one: ISednaSettings keeps what an app's handler throws to itself. So an
       error ends the watcher, or every navigation away would leave a dead listener
       behind for the life of the page. A circuit that was paused and resumed is a new one:
       it does not know the old one's reference and says only that there was an exception, and the
       component that starts the settings again brings a watcher of its own. An error in other
       words is said once.

       A call made while the circuit's connection is down is not answered at all, so one
       with no answer is made again, with the settings as they are by then: a change the
       reader makes during a reconnect arrives after it. */
    var watchers = Object.create(null);
    var nextWatcher = 1;
    var RETELL = 5000, RETELL_MOST = 60000;   // how long an answer is waited for, doubled each time

    ui.watchSettings = function (ref) {
        var id = nextWatcher++, timer = 0;

        function gone(e) {
            clearTimeout(timer);
            if (!ui.unwatchSettings(id)) return;
            var said = String(e && e.message || e);
            if (!/tracked object|disposed|exception invoking 'SettingsChanged'/i.test(said)) console.error('sednaUi.watchSettings: .NET refused the settings and is not told again. ' + said);
        }

        function tell(settings, wait) {
            clearTimeout(timer);
            timer = setTimeout(function () {
                if (watchers[id]) tell(ui.settings.load(), Math.min(wait * 2, RETELL_MOST));
            }, wait);
            var mine = timer;
            function answered() { if (timer === mine) clearTimeout(timer); }
            try {
                Promise.resolve(ref.invokeMethodAsync('SettingsChanged', settings)).then(answered, gone);
            } catch (e) {
                gone(e);
            }
        }

        var off = ui.settings.onChange(function (settings) { tell(settings, RETELL); });
        watchers[id] = function () { clearTimeout(timer); off(); };

        return { id: id, settings: ui.settings.load() };
    };

    ui.unwatchSettings = function (id) {
        var off = watchers[id];
        if (!off) return false;

        off();
        delete watchers[id];
        return true;
    };

})(window.sednaUi);
