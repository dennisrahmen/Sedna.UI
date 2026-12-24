/* Sedna.UI — shared browser behaviour.
   ───────────────────────────────────────────────────────────────────────────
   Load at the END of <body>:

     <script src="_content/Sedna.UI/js/Sedna.UI.js"></script>

   configure() is optional:

     <script>sednaUi.configure({ notifyIcon: '/images/logo.png' });</script>

   Everything here is generic UI behaviour. App-specific interop stays in the
   app's own script — do not grow this file with business logic.

   The global is `sednaUi` (the JS-identifier form of the package name; a
   single global cannot contain the dot).
   ─────────────────────────────────────────────────────────────────────────── */
window.sednaUi = window.sednaUi || {};

(function (ui) {

    var config = {
        // localStorage key prefix. localStorage is origin-scoped, so apps on
        // separate domains cannot collide and this needs no changing. Override it
        // only when two apps share one origin under different paths — and then set
        // the same value in data-prefix on the boot script.
        storagePrefix: 'sedna.',
        // Icon used for desktop notifications. null = browser default.
        notifyIcon: null,
        // Also mirror the language into a "<prefix>lang" cookie, so a server-
        // rendered app can prerender in the chosen language.
        langCookie: false,
        // Which theme name applies with nothing stored. It is the theme emitted at
        // bare :root — SednaUiOptions.Default in C# — and every other registered
        // theme sits behind its own [data-theme="<name>"] block. An app whose
        // default is not the built-in one sets this and the matching
        // data-theme-default on the boot script, or a first visit is stamped with a
        // name that selects somebody else's palette.
        themeDefault: 'sedna',
        // The accessible name of a toast's close button: the one word the library
        // writes itself, so an app not written in English sets it once.
        toastDismissLabel: 'Dismiss',
        // The toast stack as a pile: the newest in front, the ones before it peeking
        // out behind, the whole stack opening out while the pointer or the focus is on
        // it. Off, every toast stands in its own place.
        toastPile: false,
        // How many toasts show at once; the oldest beyond it wait, their timers held,
        // until one in front of them goes. 0 shows every one.
        toastLimit: 0
    };

    function key(k) { return config.storagePrefix + k; }

    function readRaw(k) {
        try { return localStorage.getItem(k); } catch (e) { return null; }
    }

    /* A language tag in the shape BCP 47 gives it — subtags of letters and digits joined by
       hyphens, a language of two or three letters first — or the empty string. What is stored,
       written into the language cookie and put on <html lang> is a tag; any other value is
       ignored. The boot script
       holds the same pattern; a test keeps the two equal. */
    var LANGUAGE = /^[A-Za-z]{2,3}(?:-[A-Za-z0-9]{1,8}){0,6}$/;
    function language(v) {
        return typeof v === 'string' && v.length <= 35 && LANGUAGE.test(v) ? v : '';
    }

    /* The attributes of a cookie the script writes: the whole site, a year, sent on a
       navigation from another site only as a link, and over HTTPS only where the page is
       served over it. */
    function cookieTail() {
        return ';path=/;max-age=31536000;SameSite=Lax' + (location.protocol === 'https:' ? ';Secure' : '');
    }

    /* How well `needle` matches `haystack`. Returns a score — higher is better —
       or -1 for no match. `penalty` demotes a hit in a secondary field, so a
       command found by its keywords never outranks one found by its name.

       A hand-rolled subsequence matcher, about thirty lines. No fuse.js: this
       package loads nothing at runtime, and a fuzzy matcher good enough for a
       short label is smaller than the argument for taking a dependency.

       Ranking, in the order it matters:
         1. a prefix match            — you typed the start of the name
         2. a word-start match        — "ai" finds "Approve Item"
         3. a contiguous run inside the string
         4. any subsequence, penalised by how spread out it is

       Lives here because the palette and the header search must rank the same
       way. Two matchers would drift, and the second one would be discovered by
       someone finding the same query ordered differently in two places. */
    function score(needle, haystack, penalty) {
        if (!needle) return 1;
        if (!haystack) return -1;

        var n = needle.toLowerCase();
        var h = haystack.toLowerCase();

        var idx = h.indexOf(n);
        if (idx === 0) return 1000 - penalty;                       // prefix
        if (idx > 0) {
            // A run that starts a word beats one buried inside it.
            var wordStart = /[\s\-_/.]/.test(h[idx - 1]);
            return (wordStart ? 800 : 600) - idx - penalty;
        }

        // Subsequence. Track the span it occupies: a match spread across the whole
        // string is a worse match than a tight one, which is what stops "ae"
        // ranking "Approve … escalate" above "Archive entry".
        var first = -1, last = -1, hi = 0;
        for (var ni = 0; ni < n.length; ni++) {
            var found = h.indexOf(n[ni], hi);
            if (found < 0) return -1;
            if (first < 0) first = found;
            last = found;
            hi = found + 1;
        }
        var span = last - first + 1;
        return 400 - (span - n.length) - first - penalty;
    }

    // Shared internals for the other parts. The underscore means exactly one
    // thing: NOT part of the public contract. Nothing outside js-parts/ may read
    // it, and it may change in a patch release. Everything an app is allowed to
    // touch is a named member on `ui` itself.
    /* Clones the first element of an app's <template> and fills its `data-*` slots.

       `slots` maps a slot name to text: { label: 'Open queue' } writes textContent
       into the clone's [data-label]. A slot whose value is empty, null or undefined is
       REMOVED, so a row without a note carries no empty note element for the CSS to
       space. The text goes in as textContent, never as markup: registered labels are
       data, and often data from a server.

       This is how the script renders rows while every element and word on screen stays
       the app's — the rule in the root CLAUDE.md. Returns null when there is no template,
       which the caller treats as "this row shape is not wanted". */
    function fill(template, slots) {
        if (!template) return null;
        // .content for a parsed template. A template Blazor rendered holds its children
        // in the element itself: the renderer builds with appendChild, which does not
        // reach .content. Neither is rendered, so both are read.
        var node = (template.content && template.content.firstElementChild) || template.firstElementChild;
        if (!node) return null;
        node = node.cloneNode(true);

        Object.keys(slots || {}).forEach(function (name) {
            var value = slots[name];
            var targets = node.matches('[data-' + name + ']') ? [node] : [];
            var inner = node.querySelectorAll('[data-' + name + ']');
            for (var i = 0; i < inner.length; i++) targets.push(inner[i]);
            targets.forEach(function (t) {
                if (value === undefined || value === null || value === '') {
                    if (t !== node) t.remove();
                } else {
                    t.textContent = String(value);
                }
            });
        });
        return node;
    }

    /* How long a finger stays down before a press becomes a hold, in ms. Shared by the
       two things a hold starts — a hover hint and a drag — so a press means the same
       thing everywhere on the page. Longer than any tap, and shorter than the
       platform's own long press, 500ms, which selects the text under the finger and
       shows the loupe: 300ms sits between. */
    var HOLD = 300;

    /* An address the script may put in an href or navigate to: http, https, mailto, tel,
       or relative — no scheme before its first / ? or #. Anything else, `javascript:`
       above all, becomes null. The one rule for every href the script writes: the
       Markdown renderer's links, the palette's and the search's results, a graph
       record's data-href. Data an app hands over is rarely hostile, and an address in
       it is where that one time would do harm. */
    function safeHref(url) {
        if (url == null) return null;
        var s = String(url).trim();
        if (!s) return null;
        return /^(https?:|mailto:|tel:|[^:\/?#]*(?:[\/?#]|$))/i.test(s) ? s : null;
    }

    /* Typeahead: where a printable key moves the keyboard in a list of items — a tree's
       visible items, a menu's items. `state` is any object the caller keeps per list;
       the letters typed so far and when are held on it. `labelOf(item)` is the text an
       item is found by.

       The rule every platform list follows: a letter goes to the next item after
       `current` that starts with it; letters typed within half a second of each other
       are one search, matched from `current` itself; the same letter pressed again
       cycles through the items starting with it. Returns the item, or null when
       nothing starts with what was typed — the caller then leaves the keyboard where
       it is. */
    var TYPEAHEAD_PAUSE = 500;

    function typeahead(state, key, items, current, labelOf) {
        if (!key || key.length !== 1 || !items.length) return null;
        var now = Date.now();
        if (!state.text || now - state.at > TYPEAHEAD_PAUSE) state.text = '';
        state.at = now;
        state.text += key.toLowerCase();

        var text = state.text;
        var repeated = text.split('').every(function (c) { return c === text[0]; });
        var search = repeated ? text[0] : text;
        var at = items.indexOf(current);
        // A fresh letter, or one pressed again, starts after the current item; a
        // longer word keeps the current item in play, so "ch" stays on "Chai".
        var from = repeated ? at + 1 : Math.max(at, 0);
        for (var i = 0; i < items.length; i++) {
            var item = items[(from + i) % items.length];
            var label = String(labelOf(item) || '').trim().toLowerCase();
            if (label.indexOf(search) === 0) return item;
        }
        return null;
    }

    /* A control that keeps the arrow keys for itself: one typed into, a list, a radio
       group, a slider. A checkbox or a button does not, so a part that moves on the
       arrow keys moves from one as from any other element. */
    function keepsKeys(el) {
        if (el.isContentEditable) return true;
        var tag = el.tagName;
        if (tag === 'TEXTAREA' || tag === 'SELECT') return true;
        if (tag !== 'INPUT') return false;
        return !/^(button|checkbox|submit|reset|image|color|file)$/i.test(el.type);
    }

    /* Whether a key a field keeps would do nothing in it: an arrow, Home or End towards
       an end its caret is already at, or in a field with nothing typed. The browser hands
       such a key on to scroll the nearest scroller, and WebKit does, so a part that leaves
       a field its keys cancels this one — in a carousel the scroll snapped to the next
       slide. A field whose caret cannot be read (a number, a slider, a list) is its own. */
    function keyIdle(el, k) {
        if (!/^(ArrowLeft|ArrowRight|Home|End)$/.test(k)) return false;
        // On Apple platforms Home and End are not caret keys in a field (Cmd+Arrow is): they scroll the
        // nearest scroller. In a single-line field, including one whose caret cannot be read (email, number,
        // a date or time; not a slider, whose Home and End set its ends), they do nothing there, at any caret.
        // In a textarea or an editable block they scroll its own content, so they are idle only where that
        // content is already at the end they go to.
        if ((k === 'Home' || k === 'End') && /^(Mac|iPhone|iPad|iPod)/.test(navigator.platform)) {
            if (el.tagName === 'TEXTAREA' || el.isContentEditable) {
                return k === 'Home' ? el.scrollTop <= 0 : el.scrollTop + el.clientHeight >= el.scrollHeight - 1;
            }
            if (el.tagName === 'INPUT' && (typeof el.selectionStart === 'number'
                || /^(email|number|date|time|datetime-local|month|week)$/i.test(el.type))) return true;
        }
        var start = el.selectionStart, end = el.selectionEnd;
        if (start === null || start === undefined || start !== end) return false;
        var length = String(el.value || '').length;
        if (length === 0) return true;
        // Home and End in a textarea go to the line's ends, which the offsets do not say.
        if (el.tagName === 'TEXTAREA' && (k === 'Home' || k === 'End')) return false;
        var back = getComputedStyle(el).direction === 'rtl';
        var towardsStart = k === 'Home' || k === (back ? 'ArrowRight' : 'ArrowLeft');
        return towardsStart ? start === 0 : end === length;
    }

    /* Whether a key press belongs to an input method that is still composing — a Japanese,
       Chinese or Korean candidate, an accent waiting for its letter. The press confirms or
       cancels the composition and is not the reader's command, so a part that acts on Enter,
       Escape, Tab or an arrow from a field asks first. `isComposing` is the standard answer;
       `keyCode` 229 is what a WebKit keydown that confirms a composition (the Enter after the
       last candidate) reports with `isComposing` already false. */
    function composing(e) {
        return !!e && (e.isComposing === true || e.keyCode === 229);
    }

    /* The click that follows a press which already acted — a long press that showed a hint,
       a swipe that sprang back — is not a second action. A guard holds that one click:

         arm()     the press has acted. Held while the finger is down, and for half a second
                   after it lifts, the longest a click takes to follow.
         arm(ms)   the same, for a press that has already lifted: held for `ms`.
         take()    true once, when the click arrives inside the window; the caller cancels it.

       A press that is cancelled by the platform (a scroll took the finger) sends no click,
       so it disarms; so does the next press and the next key, since an Enter on a button
       is a click of its own. A flag cleared only by the click it expects eats the first
       real click or Enter after a gesture that never produced one. */
    var CLICK_WINDOW = 500;
    var guards = [];

    function clickGuard() {
        var until = 0;
        var guard = {
            arm: function (ms) { until = ms === undefined ? Infinity : performance.now() + ms; },
            lift: function () { if (until === Infinity) until = performance.now() + CLICK_WINDOW; },
            cancel: function () { until = 0; },
            take: function () {
                var live = until > performance.now();
                until = 0;
                return live;
            }
        };
        guards.push(guard);
        return guard;
    }
    document.addEventListener('pointerdown', function () { guards.forEach(function (g) { g.cancel(); }); }, true);
    document.addEventListener('keydown', function () { guards.forEach(function (g) { g.cancel(); }); }, true);
    document.addEventListener('pointerup', function () { guards.forEach(function (g) { g.lift(); }); }, true);
    document.addEventListener('pointercancel', function () { guards.forEach(function (g) { g.cancel(); }); }, true);

    /* A function that runs `fn` once, in the next microtask, however often it is called before. */
    function coalesce(fn) {
        var queued = false;
        return function () {
            if (queued) return;
            queued = true;
            queueMicrotask(function () { queued = false; fn(); });
        };
    }

    /* Whether the reader asked for reduced motion, read when it is needed. */
    function reducedMotion() { return window.matchMedia('(prefers-reduced-motion: reduce)').matches; }

    /* The CSS zoom in force on an element: between the element's own pixels and the viewport's.
       `currentCSSZoom` where the engine has it. Playwright's Linux WebKit, the engine CI runs,
       has none, and still draws the zoom, so there it is the product of every `zoom` set on the
       way up. Not the drawn width over the laid-out one: `offsetWidth` is rounded, so a box of
       12.4px would read as zoomed. */
    function zoomOf(el) {
        var z = el.currentCSSZoom;
        if (typeof z === 'number' && z > 0) return z;
        z = 1;
        for (var at = el; at; at = at.parentElement) z *= parseFloat(getComputedStyle(at).zoom) || 1;
        return z;
    }

    /* A CSS time as an engine or an app writes it, `0.4s` or `400ms`, in milliseconds. A bare
       number is milliseconds; anything else is `fallback`. */
    function msOf(value, fallback) {
        var s = String(value).trim(), n = parseFloat(s);
        if (!isFinite(n)) return fallback;
        return /[^m]s$/.test(s) ? n * 1000 : n;
    }

    /* One of the app's sentences, held in an attribute of its live region, said with its values
       filled in. The same sentence twice is not a change, so a screen reader would stay silent on
       the second: a trailing no-break space makes it one. A sentence the app did not write is not
       said: null. */
    function say(live, name, values) {
        var sentence = live && live.getAttribute(name);
        if (!sentence) return null;
        var said = sentence.replace(/\{(\w+)\}/g, function (all, key) {
            return values && values[key] !== undefined ? values[key] : '';
        });
        live.textContent = live.textContent === said ? said + '\u00a0' : said;
        return said;
    }

    ui._ = { say: say, zoomOf: zoomOf, msOf: msOf, coalesce: coalesce, reducedMotion: reducedMotion, config: config, composing: composing, language: language, cookieTail: cookieTail, key: key, readRaw: readRaw, score: score, fill: fill, hold: HOLD, safeHref: safeHref, typeahead: typeahead, keepsKeys: keepsKeys, keyIdle: keyIdle, clickGuard: clickGuard };

    ui.configure = function (opts) {
        if (!opts) return;
        Object.keys(opts).forEach(function (k) {
            if (k in config) config[k] = opts[k];
        });
        // Guarded so core-plus-nothing still works for anyone using the parts
        // à la carte; in the shipped bundle settings is always present.
        if (ui.settings) ui.settings.apply();
    };

})(window.sednaUi);
