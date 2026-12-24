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
       from LocationChanged leaves that alone. */
    var RETURN_MS = 5000;    // how long a page that is still rendering is brought back to its place
    var left = new Map();    // the key of a history entry -> where its page stood
    var back = null;         // { page, win, observer, timer } after Back or Forward, until the reader acts

    function pageColumn() { return document.querySelector('.page, .full-layout--panes'); }

    // A page still being rendered is too short to stand where it stood, so this runs again with
    // each change to it.
    function restore() {
        var page = pageColumn();
        if (page && page.scrollTop < back.page) page.scrollTop = back.page;
        if (window.scrollY < back.win) window.scrollTo({ top: back.win, behavior: 'instant' });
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

    navigation.addEventListener('currententrychange', function (e) {
        // An entry rewritten in place has the same key, and is not somewhere else.
        if (!e.navigationType || e.navigationType === 'replace') return;
        settled();
        var page = pageColumn(), now = navigation.currentEntry;
        left.set(e.from.key, { page: page ? page.scrollTop : 0, win: window.scrollY });
        var was = e.navigationType === 'traverse' && now ? left.get(now.key) : null;
        if (!was) return;
        back = { page: was.page, win: was.win, observer: new MutationObserver(restore), timer: setTimeout(settled, RETURN_MS) };
        back.observer.observe(document.documentElement, { childList: true, subtree: true });
    });
    // The reader who scrolls or presses goes on from where they are.
    ['wheel', 'pointerdown', 'keydown'].forEach(function (type) {
        document.addEventListener(type, settled, { capture: true, passive: true });
    });

    ui.scrollPageTop = function () {
        // The place left may be higher up than where the page being left stands now.
        if (back) { if (!back.placed) { back.placed = true; toTop(); } restore(); }
        else toTop();
    };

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

       A disposed reference throws on invoke. That is the normal end of a circuit,
       not an error, so the watcher removes itself — otherwise every navigation
       away leaves a dead listener behind for the life of the page. */
    var watchers = Object.create(null);
    var nextWatcher = 1;

    ui.watchSettings = function (ref) {
        var id = nextWatcher++;

        watchers[id] = ui.settings.onChange(function (settings) {
            try {
                var call = ref.invokeMethodAsync('SettingsChanged', settings);
                if (call && call.catch) call.catch(function () { ui.unwatchSettings(id); });
            } catch (e) {
                ui.unwatchSettings(id);
            }
        });

        return id;
    };

    ui.unwatchSettings = function (id) {
        var off = watchers[id];
        if (!off) return false;

        off();
        delete watchers[id];
        return true;
    };

})(window.sednaUi);
