/* ═══════════════════════════════════════════════════════════════════════════
   GENERATED FILE — DO NOT EDIT.

   Built by build/bundle-js.sh from src/Sedna.UI/js-parts/. Edit the part
   that owns the behaviour and re-run that script; a guard test fails the build
   if this file and the parts disagree. Adding a part needs no change here —
   the directory is the source of truth.

   Contents, in load order:
     00-core.js
     00-layer.js
     00-pointer.js
     10-settings.js
     20-select.js
     20-tips.js
     21-checks.js
     21-copy.js
     21-dependent.js
     21-range.js
     21-readonly.js
     21-reveal.js
     21-transfer.js
     21-variant-toggle.js
     22-anchored.js
     22-grid.js
     22-group.js
     22-listbox.js
     22-menu.js
     22-name-edit.js
     22-popover.js
     22-row-select.js
     22-scroll-edge.js
     22-scroll-timeline.js
     22-selection.js
     22-toolbar.js
     22-tree.js
     23-colour.js
     23-combo.js
     23-composer.js
     23-days.js
     23-ghost.js
     23-mention.js
     23-nav.js
     23-rows.js
     23-tabs.js
     24-palette.js
     25-search.js
     26-drag.js
     26-dropzone.js
     26-move.js
     26-panels.js
     26-resize.js
     27-output.js
     27-workflow.js
     28-clamp.js
     28-code-block.js
     29-carousel.js
     29-fragment.js
     29-fullscreen.js
     29-sheet.js
     29-spy.js
     29-sticky.js
     29-time.js
     29-viewport.js
     30-markdown.js
     31-markdown-render.js
     32-markdown-edit.js
     40-interop.js
     40-scroll-to.js
     41-panel.js
     41-spotlight.js
     42-modal-exit.js
     42-modal.js
     42-surfaces.js
     43-chart.js
     43-graph.js
     44-editor.js
     45-orb.js
     46-mochi.js
     47-signature.js
     48-qr.js
     49-barcode.js
     49-crop.js
     49-gantt.js
     49-json-view.js
     50-notify.js
     51-toast.js
   ═══════════════════════════════════════════════════════════════════════════ */

/* ── 00-core.js ──────────────────────────────────────────────── */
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
       served over it. `ended` takes the cookie away. */
    function cookieTail(ended) {
        return ';path=/;max-age=' + (ended ? 0 : 31536000) + ';SameSite=Lax' + (location.protocol === 'https:' ? ';Secure' : '');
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

       Here because the palette and the header search must rank the same way: both go
       through rank() below. */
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

    /* How well a label holds every word of a query, in any order, or -1. For a field that takes a
       value: letters scattered over a label find a command, but here they would pick a wrong value. */
    function holds(query, label) {
        var q = String(query).trim().replace(/\s+/g, ' ').toLowerCase(), h = String(label || '').trim().toLowerCase();
        if (h === q) return 1001;
        if (h.indexOf(q) >= 0) return score(q, h, 0);
        var words = q.split(' '), sum = 0;
        for (var i = 0; i < words.length; i++) {
            if (h.indexOf(words[i]) < 0) return -1;
            sum += score(words[i], h, 0);
        }
        return Math.max(0, sum / words.length - 50);
    }

    /* The records that answer a query of one word or several, best first. `fieldsOf(record)` is
       a list of [text, penalty, names], the record's name first; the penalties are coarse and far
       apart, so a hit in the name beats the same hit in any other field.

       Every word must be found in one of the fields, in any order: "ord ship" finds "Ship
       orders". The words together, as one phrase, rank above the same words apart; words apart
       are the mean of theirs, so a long query and a short one are comparable.

       THE SUBSEQUENCE MATCHER ONLY RUNS ON THE NAME. A secondary field is long, and a
       subsequence over a kilobyte of keywords matches nearly everything, at scores that mean
       nothing, so there the word itself has to be in it. A `names` field is a comma-separated
       list of other names, each scored on its own: the fifth counts as much as the first, and one
       that is the whole query beats one that only begins with it. */
    function rank(records, query, fieldsOf) {
        var q = String(query || '').trim().replace(/\s+/g, ' ').toLowerCase();
        var words = q.split(' ');

        function best(fields, term) {
            var top = score(term, fields[0][0], fields[0][1] || 0);
            for (var i = 1; i < fields.length; i++) {
                var text = fields[i][0], penalty = fields[i][1] || 0;
                if (!text || text.toLowerCase().indexOf(term) < 0) continue;
                top = Math.max(top, score(term, text, penalty));
                if (!fields[i][2] || text.indexOf(',') < 0) continue;
                text.split(',').forEach(function (name) {
                    name = name.trim();
                    if (name.toLowerCase().indexOf(term) < 0) return;
                    top = Math.max(top, score(term, name, penalty) + (name.length === term.length ? 10 : 0));
                });
            }
            return top;
        }

        var out = [];
        records.forEach(function (record, i) {
            var fields = fieldsOf(record), s = best(fields, q);
            if (words.length > 1) {
                var sum = 0;
                for (var w = 0; w < words.length && sum >= 0; w++) {
                    var each = best(fields, words[w]);
                    sum = each < 0 ? -1 : sum + each;
                }
                // 50 below the phrase, so scattered words never tie with the phrase itself.
                if (sum >= 0) s = Math.max(s, sum / words.length - 50);
            }
            if (s >= 0) out.push({ record: record, s: s, i: i });
        });
        // Stable: equal scores keep registration order, so the list does not reshuffle
        // between keystrokes that do not change the ranking.
        out.sort(function (a, b) { return b.s - a.s || a.i - b.i; });
        return out.map(function (r) { return r.record; });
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

    /* Calls `fn` when a checkbox, a radio or a switch changes state with no event, as a render
       writing `checked` does. The stylesheet moves the registered property `--sedna-checked` on
       the `.form-check` or `.switch` round the input (46-form-layout.css), and a transition of a
       custom property announces itself like any other. */
    function onChecked(fn) {
        document.addEventListener('transitionrun', function (e) {
            if (e.propertyName === '--sedna-checked') fn();
        });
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
       filled in, from an object by name. The same sentence twice is not a change, so a screen
       reader would stay silent on the second: a trailing no-break space makes it one. A sentence
       the app did not write is not said: null. `from` is the element that holds the sentence
       when it is not the region itself. */
    function say(live, name, values, from) {
        var sentence = live && (from || live).getAttribute(name);
        if (!sentence) return null;
        var said = sentence.replace(/\{(\w+)\}/g, function (all, key) {
            var value = values ? values[key] : null;
            return value === undefined || value === null ? '' : value;
        });
        sayText(live, said);
        return said;
    }
    function sayText(live, text) {
        live.textContent = live.textContent === text ? text + '\u00a0' : text;
    }

    /* The element a public member was called with: the element itself, or the one with an id.
       Null for anything else, which every member answers with its own "nothing happened". */
    function el(target) {
        if (typeof target === 'string') return document.getElementById(target);
        return target instanceof Element ? target : null;
    }

    /* The id of an element something else is going to point at, given one when the app wrote
       none. An `aria-activedescendant` without an id names nothing, and the screen reader then
       says nothing while the keys move. */
    var named = 0;
    function idOf(node, prefix) {
        if (!node.id) node.id = prefix + ++named;
        return node.id;
    }

    /* The first button that opens a popover by its id. */
    function targeting(panel) {
        return panel.id ? document.querySelector('[popovertarget="' + CSS.escape(panel.id) + '"]') : null;
    }

    /* Whether a menu's or a field's panel is a sheet on the bottom edge: the width the
       stylesheet turns them at (49-form-combo.css, 58-menu.css). */
    function sheetWidth() { return window.matchMedia('(max-width: 767px)').matches; }

    /* Whether a box is a scroller along an axis, 'x' or 'y', whatever it holds now. `hidden`
       counts when `script` is set: such a box scrolls for the script and not for the reader. */
    function scroller(node, axis, script) {
        var style = getComputedStyle(node), o = axis === 'x' ? style.overflowX : style.overflowY;
        return o === 'auto' || o === 'scroll' || (script === true && o === 'hidden');
    }

    /* Whether a box has something to scroll along an axis. */
    function scrolls(node, axis) {
        return (axis === 'x' ? node.scrollWidth > node.clientWidth : node.scrollHeight > node.clientHeight)
            && scroller(node, axis);
    }

    /* The element that scrolls `node`: its nearest ancestor that is a scroller on the block
       axis, or null for the document. */
    function scrollerOf(node) {
        for (var p = node.parentElement; p && p !== document.body && p !== document.documentElement; p = p.parentElement) {
            if (scroller(p, 'y')) return p;
        }
        return null;
    }

    /* How fast a finger was going when it lifted, in pixels a millisecond: what it covered in
       the last tenth of a second, not over the whole press, so a slow pull that ends in a flick
       is a flick, and a quick one that stops before it lifts is not. `add(at, time)` for the
       press and each move, `at(time)` when it lifts. */
    var FLICK_WINDOW = 100;
    function speed() {
        var points = [];
        return {
            add: function (at, time) {
                points.push({ at: at, time: time });
                while (points.length > 2 && time - points[1].time >= FLICK_WINDOW) points.shift();
            },
            at: function (time) {
                var i = points.length - 1, last = points[i], first = points[i - 1];
                if (!first || time - last.time >= FLICK_WINDOW) return 0;
                // Every point inside the window, and none from before it: a finger that rested there
                // would make the flick after it look slow.
                for (i -= 2; i >= 0 && time - points[i].time < FLICK_WINDOW; i--) first = points[i];
                return (last.at - first.at) / Math.max(1, time - first.time);
            }
        };
    }

    /* The pane or the diagram a `data-follow-resume` button is about: the one `aria-controls`
       names, else the pane of the panel it is in, else the nearest diagram that follows. */
    function followed(button) {
        var id = button.getAttribute('aria-controls');
        if (id) return document.getElementById(id);
        var panel = button.closest('.output-panel, .chat-pane, .chat-flyover');
        if (panel) return panel.querySelector(panel.matches('.output-panel') ? '.output' : '.chat');
        for (var at = button.parentElement; at; at = at.parentElement) {
            var found = at.querySelector('.workflow[data-follow]');
            if (found) return found;
        }
        return null;
    }

    /* Whether an event is on a dialog's backdrop. The backdrop belongs to the dialog: a press on
       it is dispatched to the <dialog> itself, so one whose target is the dialog and whose point
       lies outside its box is on the backdrop; one on its own padding is not. */
    function onBackdrop(dialog, e) {
        if (e.target !== dialog) return false;
        var r = dialog.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    }

    /* Calls `act(dialog)` for a press and a release that both land on a dialog's backdrop.
       `beside(e)` names the dialog whose backdrop the event is on, or null. A press and a release
       on two elements click their common ancestor (the dialog, for a text selection dragged out
       of it), so each is checked where it lands. */
    function backdropPress(beside, act) {
        var down = null;
        document.addEventListener('pointerdown', function (e) {
            down = e.button === 0 ? beside(e) : null;
        }, true);
        document.addEventListener('pointerup', function (e) {
            if (down && beside(e) !== down) down = null;
        }, true);
        document.addEventListener('click', function (e) {
            var was = down;
            down = null;
            if (was && e.button === 0 && !e.defaultPrevented && beside(e) === was) act(was);
        });
    }

    /* A CSS colour as [r, g, b, a], the channels 0 to 255 and the alpha 0 to 1, or null where the
       browser cannot read it. Mixed with itself in sRGB, a colour in any notation computes to
       `color(srgb r g b / a)`, so its numbers are read and no canvas is, which a browser may answer
       with nothing or with noise to protect the reader's privacy.
       `probe` is an element of the caller's, where the colour's tokens are declared, that takes it. */
    function channelsOf(css, probe) {
        probe.style.color = '';
        probe.style.color = 'color-mix(in srgb, ' + css + ', ' + css + ')';
        var taken = probe.style.color !== '';
        var found = taken && /^color\(srgb ([^)]+)\)$/.exec(getComputedStyle(probe).color);
        if (!found) return null;
        var n = found[1].split(/[\s/]+/).map(function (v) { return parseFloat(v) || 0; });
        var byte = function (v) { return Math.round(Math.max(0, Math.min(1, v)) * 255); };
        return [byte(n[0]), byte(n[1]), byte(n[2]), n.length > 3 ? n[3] : 1];
    }

    ui._ = { say: say, sayText: sayText, el: el, idOf: idOf, targeting: targeting, sheetWidth: sheetWidth, scroller: scroller, scrolls: scrolls, scrollerOf: scrollerOf, followed: followed, speed: speed, onBackdrop: onBackdrop, backdropPress: backdropPress, rank: rank, zoomOf: zoomOf, msOf: msOf, coalesce: coalesce, onChecked: onChecked, reducedMotion: reducedMotion, config: config, composing: composing, language: language, cookieTail: cookieTail, key: key, readRaw: readRaw, score: score, holds: holds, fill: fill, hold: HOLD, safeHref: safeHref, channelsOf: channelsOf, typeahead: typeahead, keepsKeys: keepsKeys, keyIdle: keyIdle, clickGuard: clickGuard };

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

/* ── 00-layer.js ──────────────────────────────────────────────── */
/* ── The top layer, for what the library draws itself ────────────────────────
   showModal() puts a <dialog> in the top layer, above every z-index, and makes
   everything outside it inert — and inertness follows the DOM, not the paint order.
   So a node the library draws (the toast stack, the hover-hint bubble) has to be
   INSIDE the modal on top to be seen, reached and announced, and promoted above it.

     ui._.layer.raise(node, except)   moves `node` into the topmost open modal, or to
                                      <body>, and shows it as a manual popover again so
                                      it is above whatever opened since. `except` is a
                                      dialog that is closing and still matches :modal.
     ui._.layer.onChange(fn)          calls fn(closingDialog | null) whenever a modal
                                      dialog opens or closes.
     ui._.layer.whenGone(el, fn)      calls fn once, when `el` leaves the document, or
                                      at once if it already has — a
                                      trigger a render removed while its hint or its
                                      panel was showing. Returns a function that stops
                                      watching.
     ui._.layer.onEscape(fn)          calls fn(event) for an Escape nothing inside a container
                                      took. One that closes its container prevents the default,
                                      and the ones registered after it are not asked.

   Only nodes the library created go through raise(): moving a node a framework
   rendered would fight its renderer. 41-spotlight.js keeps its own, richer handling
   because its hole and bubble follow a target the app wrote.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var opened = [];     // modal dialogs, in the order they opened — the top layer's order
    var listeners = [];

    function isModal(el) {
        return !!el && el.isConnected && el.matches('dialog:modal');
    }

    /* The modal on top, or null. The last one opened is on top; one opened before this
       script ran is not in `opened`, so document order — where a nested dialog follows
       its parent — stands in for it. */
    function topModal(except) {
        for (var i = opened.length - 1; i >= 0; i--) {
            if (opened[i] !== except && isModal(opened[i])) return opened[i];
        }
        var all = document.querySelectorAll('dialog:modal');
        for (var j = all.length - 1; j >= 0; j--) if (all[j] !== except) return all[j];
        return null;
    }

    function raise(node, except) {
        if (!node) return;
        var parent = topModal(except) || document.body;
        if (!parent) return;
        if (node.parentNode !== parent) {
            // Moving a node blurs whatever inside it had focus — a toast's close button.
            var focused = node.contains(document.activeElement) ? document.activeElement : null;
            parent.appendChild(node);
            if (focused && focused !== document.activeElement) {
                focused.focus({ preventScroll: true });
            }
        }
        if (!node.hasAttribute('popover')) node.setAttribute('popover', 'manual');
        try {
            if (node.matches(':popover-open')) node.hidePopover();
            node.showPopover();
        } catch (e) { /* showPopover throws on a node that is not connected */ }
    }

    /* Capture, because none of these bubble, and from the document because a dialog is
       a node a framework replaces like any other. `beforetoggle` fires while a closing
       dialog is still displayed, so what sits in it can leave before it hides. */
    function track(e) {
        var dialog = e.target;
        if (!(dialog instanceof HTMLDialogElement)) return;
        var closing = e.type === 'close' || e.newState === 'closed';
        var at = opened.indexOf(dialog);
        if (at >= 0) opened.splice(at, 1);
        if (!closing && isModal(dialog)) opened.push(dialog);
        for (var i = 0; i < listeners.length; i++) {
            try { listeners[i](closing ? dialog : null); } catch (err) { /* one listener must not stop the rest */ }
        }
    }
    document.addEventListener('beforetoggle', track, true);
    document.addEventListener('toggle', track, true);
    document.addEventListener('close', track, true);

    /* A container — a menu, a panel, a dialog — closes on the Escape nothing inside it took. The
       parts inside listen on the document, so this listens on the window, which hears the key
       after all of them. The containers are asked in the order they were registered, which is
       the order the parts load in: what opens inside another comes first. */
    var closers = [];
    window.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || ui._.composing(e)) return;
        for (var i = 0; i < closers.length && !e.defaultPrevented; i++) closers[i](e);
    });

    // One observer for every watched element, alive only while something is watched.
    var watched = [];
    var observer = null;
    /* One watcher's callback must not stop the rest. */
    function settle(fn) { try { fn(); } catch (e) { /* the next one still runs */ } }
    function check() {
        var gone = watched.filter(function (w) { return !w.el.isConnected; });
        if (!gone.length) return;
        watched = watched.filter(function (w) { return w.el.isConnected; });
        if (!watched.length && observer) { observer.disconnect(); observer = null; }
        gone.forEach(function (w) { settle(w.fn); });
    }
    function whenGone(el, fn) {
        if (!el) return function () { };
        // Already out of the document: there is no later mutation to wait for.
        if (!el.isConnected) { settle(fn); return function () { }; }
        var entry = { el: el, fn: fn };
        watched.push(entry);
        if (!observer) {
            observer = new MutationObserver(check);
            observer.observe(document.documentElement, { childList: true, subtree: true });
        }
        return function () {
            watched = watched.filter(function (w) { return w !== entry; });
            if (!watched.length && observer) { observer.disconnect(); observer = null; }
        };
    }

    ui._.layer = {
        topModal: topModal,
        raise: raise,
        onChange: function (fn) { listeners.push(fn); },
        whenGone: whenGone,
        onEscape: function (fn) { closers.push(fn); }
    };
})(window.sednaUi);

/* ── 00-pointer.js ──────────────────────────────────────────────── */
/* ── What the reader is using: a pointer or the keyboard ─────────────────────
   The focus ring says where the keyboard is. A browser decides by itself whether a focus
   is the keyboard's, and gets it wrong when a script or a closing dialog moves the focus
   after a tap: Safari gives a tapped button no focus, so whatever is focused next — the
   dialog, the button the focus goes back to — counts as the keyboard's and is ringed.

   So the root carries what was used last: `<html data-input="pointer">` from a press until
   a key is pressed. 06-base-elements.css and 69-pointer-focus.css draw no ring under it.
   A field that is typed into keeps its ring, because it says where the text goes.

     ui._.keyboardFocus(el)   whether `el` has the focus and the keyboard is what is used.
                              Ask this, never `:focus-visible` alone.

   A device whose only pointer is a finger starts as one: a page may move the focus while
   it loads, before anything was pressed. A key held with others (Shift, Control) is not
   the keyboard being used. Tab is heard on its release too: coming from the browser's own
   bars it is pressed outside the page.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var root = document.documentElement;

    function pointer(yes) {
        if (yes === (root.getAttribute('data-input') === 'pointer')) return;
        if (yes) root.setAttribute('data-input', 'pointer');
        else root.removeAttribute('data-input');
    }

    if (window.matchMedia('(hover: none) and (pointer: coarse)').matches) pointer(true);

    // Capture: a part that stops the event has still been pressed.
    document.addEventListener('pointerdown', function () { pointer(true); }, true);
    document.addEventListener('keydown', function (e) {
        if (!ui._.composing(e) && ['Shift', 'Control', 'Alt', 'Meta'].indexOf(e.key) < 0) pointer(false);
    }, true);
    document.addEventListener('keyup', function (e) { if (e.key === 'Tab') pointer(false); }, true);

    ui._.keyboardFocus = function (el) {
        return el.matches(':focus-visible') && root.getAttribute('data-input') !== 'pointer';
    };
})(window.sednaUi);

/* ── 10-settings.js ──────────────────────────────────────────────── */
/* ── Theme / accessibility settings ──────────────────────────────────────────
   localStorage is the source of truth; the data-theme / data-variant / data-cvd / data-contrast /
   data-density attributes and the dir attribute on <html> drive the CSS. The boot
   script applies them before first paint; save() keeps them applied.

   data-theme and data-variant are ALWAYS written, never absent — consuming apps
   brand the light palette with `:root[data-variant="light"], :root [data-variant="light"]`
   (the page, and a subtree that names the variant), so that selector has to match
   whenever the light palette is in use. data-theme accepts any theme
   name; with nothing stored it falls back to config.themeDefault, which is
   'sedna' until configure() says otherwise and must match the boot script's own
   data-theme-default.

   "system" is a real, storable variant preference — not collapsed to dark/light on
   load — so a settings UI can show "follow system" as selected rather than
   whichever side the OS happens to be on right now. The OS preference is read with matchMedia.

   With nothing stored, the variant is the boot script's: its data-variant-default
   ("dark", "light" or "system") is read off the same tag boot.js reads it from, so
   load() reports what boot resolved and apply() — called whenever any OTHER setting
   changes — re-resolves it rather than writing "dark" over a page boot made light.
   data-theme-default seeds config.themeDefault the same way, until configure() says
   otherwise. Neither default is ever written to storage: only a reader's choice is.

   The app's own preferences ride along. The boot script's data-app-attrs names
   them, and for each one apply() writes the value stored under that name to
   <html data-app-<name>>, so a save('mochi', 'off') moves the attribute the boot
   script stamped before first paint. The list is read off the boot script's own tag,
   so it is written once.

   What the host page says for itself — dir, data-contrast, data-density, data-cvd, an
   app's own data-app-* — stands while nothing is stored, and comes back when a stored
   choice is taken back, here or in another tab.

   A setting changed in another tab of the origin is applied here too, as it arrives.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var core = ui._;
    var config = core.config, key = core.key, readRaw = core.readRaw;

    function systemPrefersLight() {
        return window.matchMedia('(prefers-color-scheme: light)').matches;
    }

    // The boot script's own tag, by the attributes it reads or by its file name.
    function bootTag() {
        return document.querySelector('script[data-variant-default], script[data-theme-default], '
            + 'script[data-app-attrs], script[src*="Sedna.UI.boot"]');
    }

    // The variant mode for somebody who has stored none: the boot tag's
    // data-variant-default, or dark — boot.js's own fallback.
    function variantDefault() {
        var tag = bootTag();
        var v = tag && tag.getAttribute('data-variant-default');
        return (v === 'light' || v === 'dark' || v === 'system') ? v : 'dark';
    }

    // A stored mode always wins; the default only governs someone who has chosen nothing.
    function variantMode() {
        var v = readRaw(key('variant'));
        return (v === 'light' || v === 'dark' || v === 'system') ? v : variantDefault();
    }

    // The theme name the boot script stamps with nothing stored. It seeds
    // config.themeDefault once, at load, so configure() still has the last word.
    (function () {
        var tag = bootTag();
        var name = tag && tag.getAttribute('data-theme-default');
        if (name && config.themeDefault === 'sedna') config.themeDefault = name;
    })();

    // The names data-app-attrs lists, cut down to the same safe token the boot
    // script accepts. A name is used in a storage key and an attribute name, so
    // anything else is ignored rather than escaped.
    function appNames() {
        var tag = document.querySelector('script[data-app-attrs]');
        var list = ((tag && tag.getAttribute('data-app-attrs')) || '').split(/\s+/);
        return list.filter(function (name) { return /^[a-z][a-z0-9-]*$/.test(name); });
    }

    // "more", "off" or "system": the stored choice, else the document's own attribute.
    function storedContrast(stored) {
        if (stored === 'more' || stored === 'off' || stored === 'system') return stored;
        var attr = document.documentElement.getAttribute('data-contrast');
        return (attr === 'more' || attr === 'off') ? attr : 'system';
    }

    // The stored density, else the document's own.
    function storedDensity(stored) {
        var density = stored === null ? document.documentElement.getAttribute('data-density') : stored;
        return density === 'compact' || density === 'touch' ? density : 'comfortable';
    }

    // Who wants to know when the applied settings change. Plain functions, so this
    // part stays framework-agnostic; the Blazor bridge is in 40-interop.js.
    var listeners = [];

    function notify() {
        var current = ui.settings.load();
        // A copy of the list: a listener that unsubscribes inside its own callback
        // would otherwise shorten the array being walked and skip the next one.
        listeners.slice().forEach(function (fn) {
            try { fn(current); } catch (e) { /* a bad listener is not the theme's problem */ }
        });
    }

    // What the host page said in each attribute a stored choice stands over now, by attribute.
    // The boot script leaves the ones it overwrote; an attribute that is not here is the page's.
    var own = document.documentElement.sednaOwn || {};

    // Writes a stored choice, null for one that is no attribute. Undefined is nothing stored: the
    // page's own comes back if a choice stood over it, and is left alone otherwise.
    function put(attr, value) {
        var root = document.documentElement;
        if (value === undefined) {
            if (!(attr in own)) return;
            value = own[attr];
            delete own[attr];
        } else if (!(attr in own)) {
            own[attr] = root.getAttribute(attr);
        }
        if (value === null) root.removeAttribute(attr);
        else root.setAttribute(attr, value);
    }

    // Nothing stored any more, so apply() brings the default back. The language stays what the page
    // is marked as: the words on it are the ones the app rendered, and the next load brings the
    // app's own.
    function forget(k) {
        try { localStorage.removeItem(key(k)); } catch (e) { /* ignore */ }
        if (k === 'lang' && config.langCookie) {
            document.cookie = key('lang') + '=' + core.cookieTail(true);
        }
    }

    ui.settings = {
        load: function () {
            var g = function (k) { return readRaw(key(k)); };
            return {
                // The document's own language before the browser's: boot.js leaves
                // <html lang> alone unless a choice was stored, so reporting
                // navigator.language here would tell an app's language picker
                // something different from what the page is actually marked as.
                lang:    core.language(g('lang')) || document.documentElement.lang
                             || (navigator.language || 'en').slice(0, 2).toLowerCase(),
                theme:   g('theme') || config.themeDefault,
                variant: variantMode(),
                cvd:     (g('cvd') === null ? document.documentElement.getAttribute('data-cvd') : g('cvd')) === '1',
                // A stored choice, else what the document already says: the attribute is the
                // app's own until the reader chooses, and "system" is no attribute at all.
                contrast: storedContrast(g('contrast')),
                density: storedDensity(g('density')),
                // The document's own direction when nothing is stored, for the same
                // reason as lang above: the host page is the authority until the
                // reader chooses otherwise.
                dir:     g('dir') === 'rtl' ? 'rtl' : (g('dir') === 'ltr' ? 'ltr'
                             : (document.documentElement.dir || 'ltr'))
            };
        },
        // null takes the choice back: nothing is stored and the default applies.
        save: function (k, value) {
            if (value === null || value === undefined) { forget(k); this.apply(); return; }
            // The language is a tag or it is not saved: it goes into a cookie and onto <html lang>.
            if (k === 'lang' && !core.language(value)) return;
            try { localStorage.setItem(key(k), value); } catch (e) { /* ignore */ }
            if (k === 'lang') {
                if (config.langCookie) {
                    try {
                        document.cookie = key('lang') + '=' + value + core.cookieTail();
                    } catch (e) { /* ignore */ }
                }
                document.documentElement.lang = value;
            }
            this.apply();
        },
        apply: function () {
            var g = function (k) { return readRaw(key(k)); };
            var root = document.documentElement;
            root.setAttribute('data-theme', g('theme') || config.themeDefault);

            var mode = variantMode();
            root.setAttribute('data-variant',
                mode === 'system' ? (systemPrefersLight() ? 'light' : 'dark') : mode);

            var cvd = g('cvd');
            put('data-cvd', cvd === null ? undefined : cvd === '1' ? '1' : null);
            // "system" is stored as itself and is no attribute.
            var contrast = g('contrast');
            put('data-contrast', contrast === 'more' || contrast === 'off' ? contrast : contrast === 'system' ? null : undefined);
            var density = g('density');
            put('data-density', density === 'compact' || density === 'touch' ? density : density === 'comfortable' ? null : undefined);
            // Only a stored choice writes dir, and "ltr" is stored explicitly rather
            // than treated as absent — otherwise switching back would delete a dir
            // the host page set for itself. An app whose document is RTL by default
            // says so in its own markup and this leaves it alone.
            var dir = g('dir');
            put('dir', dir === 'rtl' || dir === 'ltr' ? dir : undefined);

            appNames().forEach(function (name) {
                var value = g(name);
                put('data-app-' + name, value === null ? undefined : value);
            });

            // Last, so a listener that reads the document sees the attributes this
            // call has already written rather than the ones it is replacing.
            notify();
        },
        // Returns its own unsubscribe function, so a caller never has to keep an id
        // or hand the same function back.
        onChange: function (fn) {
            if (typeof fn !== 'function') return function () { };
            listeners.push(fn);
            return function () {
                var at = listeners.indexOf(fn);
                if (at >= 0) listeners.splice(at, 1);
            };
        }
    };

    // A setting saved in another tab of the same origin arrives as a `storage` event in this
    // one: the attributes follow without a reload, and listeners are told. The event never
    // fires in the tab that wrote it, so a save does not apply twice. A cleared store has no
    // key. The language is the page's own words and is not carried across.
    window.addEventListener('storage', function (e) {
        try {
            if (e.storageArea !== localStorage) return;
            if (e.key !== null && e.key.indexOf(key('')) !== 0) return;
        } catch (x) { return; }
        ui.settings.apply();
    });

    // Live tracking: while the mode is "system" — stored, or the boot default with
    // nothing stored — the variant follows the OS without a reload. A stored "dark"
    // or "light" is an explicit choice and must not be disturbed by this listener.
    window.matchMedia('(prefers-color-scheme: light)').addEventListener('change', function () {
        if (variantMode() === 'system') ui.settings.apply();
    });

})(window.sednaUi);

/* ── 20-select.js ──────────────────────────────────────────────── */
/* ── Customizable select — the <selectedcontent> repair ──────────────────────
   One job, and it is a repair rather than a feature: filling in the clone the
   browser was supposed to make.

   A `.form-select` whose first child is `<button><selectedcontent></selectedcontent>`
   shows a copy of the chosen `<option>` in its closed box — icon, label and all.
   The browser makes that copy when the select's selectedness is set. **Blazor's
   render does not trigger it**, so under interactive rendering the copy never
   happens and the closed box comes out BLANK: no error, no warning, and a field
   that looks like it has no value. Parse the same markup with `innerHTML` and it
   is fine, which is why nothing about the markup looks wrong.

   Assigning `selectedIndex` to the value it already has is what makes the browser
   redo the copy. It dispatches no events, so no binding sees a change, and the
   repaired content survives until that subtree is rendered again — which is what
   the observer below is for.

   ── Why this is in the library and not in each app ──
   Every consuming app is Blazor, so every one of them hits it, and the failure is
   silent. The alternative was telling apps not to use `<selectedcontent>` at all,
   which costs the icon in the closed box and — worse — spills an `.option-hint`
   into it as unseparated text, because the browser's own fallback button flattens
   every text node in the option.

   Nothing in the STYLESHEET depends on this. With scripting blocked, a select
   still has its theme, its drop-down and its caret; only the copy in the closed
   box is missing, and only for markup that opted into a button.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var EMPTY_CLONE = 'select:has(> button > selectedcontent:empty)';

    function repair(root) {
        var found = (root || document).querySelectorAll(EMPTY_CLONE);

        var n = 0;
        for (var i = 0; i < found.length; i++) {
            var sel = found[i];
            // A list box has no closed box and no clone, and assigning
            // selectedIndex to one would collapse a multiple selection to a single
            // row. -1 is "nothing chosen", where an empty clone is correct.
            if (sel.multiple || sel.selectedIndex < 0) continue;
            sel.selectedIndex = sel.selectedIndex;
            n++;
        }
        return n;
    }

    ui.select = {
        // Runs the repair over `root` (the document by default) and returns how
        // many selects it fixed. Called for you on load and after every render
        // that adds nodes; an app needs this only if it moves a select into place
        // without touching the DOM tree the observer is watching.
        refresh: function (root) { return repair(root); }
    };

    // Coalesced to one pass per task: a Blazor render produces dozens of mutation
    // records and the repair only has to run once for them.
    //
    // A TIMER, not requestAnimationFrame. rAF does not fire at all in a hidden tab,
    // so a page rendered in a background tab was never repaired — and worse, the
    // flag stayed raised, so nothing scheduled again after the reader switched to
    // it. A throttled timer is late; a paused one never runs.
    var queued = false;
    function schedule() {
        if (queued) return;
        queued = true;
        setTimeout(function () { queued = false; repair(); }, 0);
    }

    // Added nodes only. A render that just changes an attribute or a text node
    // cannot have discarded a clone, and scanning the whole document on every one
    // of those is the difference between a cheap observer and a hot one.
    function onMutations(records) {
        for (var i = 0; i < records.length; i++) {
            if (records[i].addedNodes.length) { schedule(); return; }
        }
    }

    schedule();
    // The script loads at the end of <body>, so the document is usually parsed
    // already — but not when an app moves the tag, and the pass above is cheap.
    document.addEventListener('DOMContentLoaded', schedule);
    // Background tabs throttle timers hard — a minute between them, eventually. So
    // sweep again the moment the tab is looked at, rather than letting the reader
    // arrive at a field that is still blank.
    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) schedule();
    });

    new MutationObserver(onMutations)
        .observe(document.documentElement, { childList: true, subtree: true });

})(window.sednaUi);

/* ── 20-tips.js ──────────────────────────────────────────────── */
/* ── Hover hints (data-tip) ──────────────────────────────────────────────────
   One floating bubble, driven by [data-tip] through delegation on document — so
   it covers content rendered after load (Blazor re-renders) with no re-wiring.
   The bubble is appended to <body> and fixed-positioned, so a card's or table's
   overflow never clips it (a pure-CSS ::after tooltip is clipped).

   The collapsed rail's labels are these hints: a rail link's `data-tip` names it, and
   is placed beside the icon, on the side the text runs to, unless it says otherwise.
   `data-tip-pos` takes `top`, `bottom`, `left` and `right`, which are physical, and
   `inline-start` and `inline-end`, which follow the trigger's direction.

   The bubble is hoverable, so a hint can be read and selected without it going away
   (WCAG 1.4.13): leaving the trigger gives a moment to reach it. While it shows, the
   trigger is `aria-describedby` the bubble, and the link is taken away with it. What the
   hint says is the app's text, and where it is the only carrier of content on an element
   a keyboard cannot reach, the app writes that content as text of its own.

   On touch there is no hover, so press and hold shows the hint instead — see the
   pointer handlers at the end.

   Over an open modal <dialog> the bubble would be painted under it, so it is a manual
   popover moved into the modal on top whenever it shows (ui._.layer, 00-layer.js). It
   goes when its trigger leaves the document — a render that replaced the element while
   it was hovered — and Escape dismisses it without closing the dialog it sits in.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui.tips = (function () {
        var tipEl = null, showTimer = null, current = null, leaveTimer = null, clearTimer = null, described = null;
        var owner = null;       // the element a hint placed with `at` belongs to
        var SHOW_DELAY = 130;   // ms — long enough not to flash on a passing cursor; `--tip-delay` on the trigger says otherwise
        var LEAVE_GRACE = 200;  // ms — to cross the gap between a trigger and its bubble
        var FADE = 250;         // ms — past the bubble's own fade, after which it is taken down

        var unwatch = null;
        function ensureEl() {
            if (!tipEl) {
                tipEl = document.createElement('div');
                tipEl.className = 'sedna-tip';
                tipEl.setAttribute('role', 'tooltip');
                tipEl.setAttribute('popover', 'manual');
                tipEl.id = 'sedna-tip';
                tipEl.addEventListener('mouseover', function () { clearTimeout(leaveTimer); });
                tipEl.addEventListener('mouseout', function (e) {
                    if (e.relatedTarget && (tipEl.contains(e.relatedTarget) || (current && current.contains(e.relatedTarget)))) return;
                    leaveSoon();
                });
            }
            clearTimeout(clearTimer);
            tipEl.inert = false;
            // Into the modal on top, if one is open, and above it.
            ui._.layer.raise(tipEl);
            return tipEl;
        }

        function trigger(t) {
            if (!t || !t.closest) return null;
            var el = t.closest('[data-tip]');
            if (!el) return null;
            // Optional app gate — e.g. a guided tour suppressing hints outside
            // the live step. Set sednaUi.tips.gate = function (el) { … }.
            if (typeof api.gate === 'function' && !api.gate(el)) return null;
            // Off altogether — the reader switched hints off in the app's settings.
            // The C# form of the gate, since a predicate does not cross into C#.
            if (api.enabled === false) return null;
            return el;
        }

        // True when the trigger, or anything inside it, is narrower than its own text
        // and clips the rest — a truncated label.
        function clipped(el) {
            var nodes = [el].concat(Array.prototype.slice.call(el.querySelectorAll('*')));
            for (var i = 0; i < nodes.length; i++) {
                var n = nodes[i];
                if (n.scrollWidth > n.clientWidth + 1 && getComputedStyle(n).overflowX !== 'visible') return true;
            }
            return false;
        }

        function place(el) {
            var tip = el.getAttribute('data-tip');
            if (!tip) return hide();
            // Redundant when the trigger's own visible text already spells out
            // the whole hint (innerText respects CSS visibility, so a hidden
            // label correctly counts as absent). Not when that text is cut off,
            // though: an ellipsis hides exactly the part the hint would give back.
            var vis = (el.innerText || '').trim();
            if (vis && vis.indexOf(tip) !== -1 && !clipped(el)) return hide();

            owner = null;
            put(tip, el.getBoundingClientRect(), side(el));
            link(el, tip);
            if (unwatch) unwatch();
            unwatch = ui._.layer.whenGone(el, function () { unwatch = null; if (current === el || held === el) { held = null; hide(); } });
        }

        // `data-tip-pos`, with the two logical sides turned into the physical one the trigger reads.
        function side(el) {
            var pos = el.getAttribute('data-tip-pos') || (el.closest('.sidebar') ? 'inline-end' : null);
            if (pos !== 'inline-start' && pos !== 'inline-end') return pos;
            var rtl = getComputedStyle(el).direction === 'rtl';
            return (pos === 'inline-end') !== rtl ? 'right' : 'left';
        }

        // The trigger is described by the bubble while it shows, unless its own name already says the
        // same: a rail link is named by its label and the hint is that label.
        function link(el, tip) {
            unlink();
            var name = (el.getAttribute('aria-label') || el.textContent || '').trim().replace(/\s+/g, ' ');
            if (name === tip.trim().replace(/\s+/g, ' ')) return;
            var ids = (el.getAttribute('aria-describedby') || '').split(/\s+/).filter(Boolean);
            if (ids.indexOf(tipEl.id) >= 0) return;
            ids.push(tipEl.id);
            el.setAttribute('aria-describedby', ids.join(' '));
            described = el;
        }

        function unlink() {
            if (!described) return;
            var ids = (described.getAttribute('aria-describedby') || '').split(/\s+/).filter(function (id) { return id && id !== 'sedna-tip'; });
            if (ids.length) described.setAttribute('aria-describedby', ids.join(' '));
            else described.removeAttribute('aria-describedby');
            described = null;
        }

        // The bubble, holding `text`, beside the viewport rectangle `r`.
        function put(text, r, preferred) {
            var box = ensureEl();
            box.textContent = text;
            // Measure at the origin with a settled width, then position.
            box.style.left = '0px';
            box.style.top = '0px';
            box.classList.add('sedna-tip--visible');

            var b = box.getBoundingClientRect();
            var pos = preferred || 'top';
            var gap = 8, m = 6, vw = window.innerWidth, vh = window.innerHeight;

            // The preferred side, else the one across from it, else below, else above: the first
            // with room, so the bubble never covers what it is about. With room on none of them
            // it is below or above, whichever has more.
            var room = { top: r.top, bottom: vh - r.bottom, left: r.left, right: vw - r.right };
            var across = { top: 'bottom', bottom: 'top', left: 'right', right: 'left' };
            if (!across[pos]) pos = 'top';
            var fits = function (side) {
                return room[side] >= (side === 'left' || side === 'right' ? b.width : b.height) + gap + m;
            };
            pos = [pos, across[pos], 'bottom', 'top'].filter(fits)[0] || (room.bottom >= room.top ? 'bottom' : 'top');

            var x, y;
            if (pos === 'left')        { x = r.left - b.width - gap; y = r.top + r.height / 2 - b.height / 2; }
            else if (pos === 'right')  { x = r.right + gap;          y = r.top + r.height / 2 - b.height / 2; }
            else if (pos === 'bottom') { x = r.left + r.width / 2 - b.width / 2; y = r.bottom + gap; }
            else                       { x = r.left + r.width / 2 - b.width / 2; y = r.top - b.height - gap; }

            // Keep the whole bubble inside the viewport.
            x = Math.max(m, Math.min(x, vw - b.width - m));
            y = Math.max(m, Math.min(y, vh - b.height - m));
            // The bubble's own pixels, which are not the viewport's inside a zoomed dialog.
            var z = ui._.zoomOf(box);
            box.style.left = Math.round(x / z) + 'px';
            box.style.top = Math.round(y / z) + 'px';
        }

        function show(el) {
            if (current === el) return;   // already showing / queued for this one
            current = el;
            clearTimeout(showTimer);
            showTimer = setTimeout(function () { if (current === el) place(el); },
                ui._.msOf(getComputedStyle(el).getPropertyValue('--tip-delay'), SHOW_DELAY));
        }

        function hide() {
            current = null;
            owner = null;
            clearTimeout(showTimer);
            clearTimeout(leaveTimer);
            if (unwatch) { unwatch(); unwatch = null; }
            unlink();
            if (!tipEl || !tipEl.classList.contains('sedna-tip--visible')) return;
            tipEl.classList.remove('sedna-tip--visible');
            // Out of the accessibility tree and the pointer's reach at once; its text and its
            // popover go when the fade has run, so a hidden bubble holds nothing to be read.
            tipEl.inert = true;
            clearTimeout(clearTimer);
            clearTimer = setTimeout(function () {
                if (tipEl.classList.contains('sedna-tip--visible')) return;
                tipEl.textContent = '';
                if (tipEl.matches(':popover-open')) tipEl.hidePopover();
            }, FADE);
        }

        // Leaving the trigger: a moment to reach the bubble before it goes.
        function leaveSoon() {
            clearTimeout(leaveTimer);
            leaveTimer = setTimeout(hide, LEAVE_GRACE);
        }
        // Dismissible without moving the pointer or the focus (WCAG 1.4.13). Inside an open
        // dialog or popover the press is taken, so the container the hint sits in stays
        // open and the next Escape closes it. Anywhere else the press goes on as well: a
        // graph, a combo or a menu that clears something on Escape still hears it.
        document.addEventListener('keydown', function (e) {
            if (e.key !== 'Escape' || !tipEl || !tipEl.classList.contains('sedna-tip--visible')) return;
            hide();
            var t = e.target instanceof Element ? e.target : null;
            if (t && t.closest('dialog[open], :popover-open')) {
                e.preventDefault();
                e.stopPropagation();
            }
        }, true);

        document.addEventListener('mouseover', function (e) {
            var el = trigger(e.target);
            if (el) { clearTimeout(leaveTimer); show(el); }
        });
        document.addEventListener('mouseout', function (e) {
            var el = trigger(e.target);
            if (!el || el !== current) return;
            // Ignore moves that stay inside the same trigger (e.g. onto its icon).
            if (e.relatedTarget && (el.contains(e.relatedTarget) || (tipEl && tipEl.contains(e.relatedTarget)))) return;
            leaveSoon();
        });
        document.addEventListener('focusin', function (e) {
            var el = trigger(e.target);
            // Only the keyboard's focus: a click focuses its button too, and would show
            // the hint the press is about to dismiss.
            if (el && ui._.keyboardFocus(el)) { current = el; place(el); }   // no delay for keyboard focus
        });
        // A hint placed with `at` stays while the focus or the press is its owner's: a tap on a
        // chart shows the hint first, and the browser sends its mousedown and moves the focus after.
        function owned(node) { return !!owner && node instanceof Node && owner.contains(node); }
        document.addEventListener('focusout', function (e) {
            if (!owned(e.relatedTarget)) hide();
        });
        document.addEventListener('mousedown', function (e) {
            if (tipEl && e.target instanceof Node && tipEl.contains(e.target)) return;   // selecting the hint's text
            if (owned(e.target)) return;
            if (!held) hide();   // a click dismisses its own hint; a long press is showing it
        });

        /* Touch has no hover, so a hint would never appear at all. Press and hold
           shows it, as the platform shows a link's address: the trigger's own action
           does not fire — the click that follows a long press is swallowed — and the
           hint stays a moment after the finger lifts, so it can be read with the
           finger out of the way. A tap is unchanged, because the hold is `ui._.hold`,
           longer than any tap — the same hold that lifts a drag item in 26-drag.js. */
        var HOLD = ui._.hold, LINGER = 1500;
        var holdTimer = null, held = null, lingerTimer = null, pressGuard = ui._.clickGuard();

        function release() {
            clearTimeout(holdTimer);
            holdTimer = null;
            if (!held) return;
            var el = held;
            held = null;
            clearTimeout(lingerTimer);
            lingerTimer = setTimeout(function () { if (current === el) hide(); }, LINGER);
        }

        document.addEventListener('pointerdown', function (e) {
            if (e.pointerType !== 'touch') return;
            var el = trigger(e.target);
            if (!el) return;
            clearTimeout(holdTimer);
            holdTimer = setTimeout(function () {
                held = el;
                pressGuard.arm();
                current = el;
                place(el);
            }, HOLD);
        }, true);
        document.addEventListener('pointerup', release, true);
        document.addEventListener('pointercancel', release, true);
        document.addEventListener('pointermove', function (e) {
            // A finger that moves is scrolling, not holding.
            if (e.pointerType === 'touch' && holdTimer && !held) { clearTimeout(holdTimer); holdTimer = null; }
        }, true);
        // The press that showed the hint is not also the press that acts.
        document.addEventListener('click', function (e) {
            if (!pressGuard.take()) return;
            e.preventDefault();
            e.stopPropagation();
        }, true);
        document.addEventListener('contextmenu', function (e) {
            if (held || holdTimer) e.preventDefault();
        });
        window.addEventListener('scroll', hide, true);   // capture: any scroll container
        window.addEventListener('resize', hide);

        var api = {
            gate: null,
            enabled: true,
            hide: hide,
            /* The same bubble for something that is not an element — a record drawn on
               the graph's canvas. `rect` is in viewport pixels ({ left, top, right,
               bottom, width, height }, as getBoundingClientRect returns); `pos` is
               top, bottom, left or right, and flips like data-tip-pos. Shows at once:
               the caller has already decided the pointer is resting. `hide()` takes it
               down, and so does the next hint anywhere on the page. `of` is the element the
               hint belongs to: a press or the focus inside it leaves the hint standing. */
            at: function (rect, text, pos, of) {
                if (!text || !rect || api.enabled === false) return hide();
                current = null;
                owner = of || null;
                unlink();
                clearTimeout(showTimer);
                clearTimeout(leaveTimer);
                put(String(text), rect, pos);
            },
            // A boolean, where the gate is a function: what an app holds in C#.
            setEnabled: function (on) {
                api.enabled = on !== false;
                if (!api.enabled) hide();
            }
        };
        return api;
    })();

})(window.sednaUi);

/* ── 21-checks.js ──────────────────────────────────────────────── */
/* ── A field of checkboxes: select all, the count, an exclusive option ───────
   Three behaviours of a `.form-check-list`, each keyed by the `name` its items post,
   among the checkboxes of the same `<fieldset>` — or `<form>`, or page:

     <input type="checkbox" data-check-all="agents">
         A "select all". It ticks every item named `agents` when it is ticked and
         clears them when it is cleared, and follows them: ticked when every item that
         can be changed is, half ticked (`indeterminate`) when some are, clear when
         none is.

     <span class="form-check-list-count" data-check-count="agents"
           data-check-format="{n} of {m} selected">2 of 12 selected</span>
         The count, in the app's words: `{n}` is how many are ticked and `{m}` how many
         there are. Render the first value yourself; it is kept from then on.

     <input type="checkbox" name="agents" value="none" data-check-exclusive>
         An option that excludes the rest — "None of these" after a `.form-check-or`.
         Ticking it clears every item named `agents`; ticking any of them clears it.

   A box this changes gets a bubbling `change`, so a form's own handler and a Blazor
   binding see it as they would a click. A disabled box, and one with
   `aria-readonly="true"`, is never changed. A value set without an event — a Blazor
   render writing `checked` — is followed as well: the stylesheet moves `--sedna-checked` on
   the `.form-check` or `.switch` with its input's state, and the transition that starts is
   heard here (ui._.onChecked). For a checkbox outside both, or on a page without the
   stylesheet, call `sednaUi.checks.refresh()`.

   An app that renders the "select all" state itself writes `aria-checked` on it
   instead — "mixed", "true" or "false" — and leaves `data-check-all` off: the two are
   one state with two owners otherwise. The stylesheet draws "mixed" with no script;
   this part also sets the box's `indeterminate` to match, whenever the attribute is
   rendered or changes, because a native checkbox is announced from its own state and
   an `aria-checked` that disagrees with it is an error to a screen reader's checker.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var changing = false;

    function scopeOf(el) { return el.closest('fieldset, form') || document; }

    function quote(name) { return '"' + String(name).replace(/["\\]/g, '\\$&') + '"'; }

    function named(scope, name) {
        return Array.from(scope.querySelectorAll('input[type="checkbox"][name=' + quote(name) + ']:not([data-check-all])'));
    }

    function items(scope, name) {
        return named(scope, name).filter(function (b) { return !b.hasAttribute('data-check-exclusive'); });
    }

    function exclusives(scope, name) {
        return named(scope, name).filter(function (b) { return b.hasAttribute('data-check-exclusive'); });
    }

    function changeable(box) { return !box.disabled && box.getAttribute('aria-readonly') !== 'true'; }

    /* Sets a box and says so, as a click would. */
    function set(box, on) {
        if (box.checked === on || !changeable(box)) return;
        box.checked = on;
        changing = true;
        try { box.dispatchEvent(new Event('change', { bubbles: true })); }
        finally { changing = false; }
    }

    /* Writes the count into the text node already there, so a framework that rendered
       it keeps the node it knows. */
    function write(el, text) {
        if (el.textContent === text) return;
        var node = el.firstChild;
        if (node && node.nodeType === 3 && !node.nextSibling) node.nodeValue = text;
        else el.textContent = text;
    }

    function sync(scope, name) {
        var list = items(scope, name);
        var open = list.filter(changeable);
        var ticked = list.filter(function (b) { return b.checked; }).length;
        var openTicked = open.filter(function (b) { return b.checked; }).length;
        var every = open.length > 0 && openTicked === open.length;

        Array.from(scope.querySelectorAll('input[type="checkbox"][data-check-all=' + quote(name) + ']')).forEach(function (all) {
            all.checked = every;
            all.indeterminate = !every && ticked > 0;
        });
        Array.from(scope.querySelectorAll('[data-check-count=' + quote(name) + ']')).forEach(function (count) {
            var format = count.getAttribute('data-check-format');
            if (format === null) return;
            write(count, format.replace(/\{n\}/g, String(ticked)).replace(/\{m\}/g, String(list.length)));
        });
    }

    /* A native box's own state, from the `aria-checked` the app rendered on it. */
    function mirror(box) {
        var mixed = box.getAttribute('aria-checked') === 'mixed';
        if (box.indeterminate !== mixed) box.indeterminate = mixed;
    }

    function refresh(root) {
        Array.from((root || document).querySelectorAll('input[type="checkbox"][aria-checked]')).forEach(mirror);
        var seen = [];
        Array.from((root || document).querySelectorAll('[data-check-all], [data-check-count]')).forEach(function (el) {
            var name = el.getAttribute('data-check-all') || el.getAttribute('data-check-count');
            if (!name) return;
            var scope = scopeOf(el);
            for (var i = 0; i < seen.length; i++) if (seen[i].scope === scope && seen[i].name === name) return;
            seen.push({ scope: scope, name: name });
            sync(scope, name);
        });
    }

    ui.checks = {
        /* Brings every "select all" and count in line with its items, for a page that
           changed them some way this part did not see. */
        refresh: function () { refresh(document); }
    };

    document.addEventListener('change', function (e) {
        if (changing) return;
        var box = e.target;
        if (!(box instanceof HTMLInputElement) || box.type !== 'checkbox') return;
        var scope = scopeOf(box);

        var all = box.getAttribute('data-check-all');
        if (all) {
            items(scope, all).forEach(function (b) { set(b, box.checked); });
            if (box.checked) exclusives(scope, all).forEach(function (b) { set(b, false); });
            sync(scope, all);
            return;
        }
        if (!box.name) return;
        if (box.checked) {
            var others = box.hasAttribute('data-check-exclusive') ? items(scope, box.name) : exclusives(scope, box.name);
            others.forEach(function (b) { if (b !== box) set(b, false); });
        }
        sync(scope, box.name);
    });

    var soon = ui._.coalesce(function () { refresh(document); });

    function init() {
        refresh(document);
        ui._.onChecked(soon);
        document.addEventListener('reset', function () { setTimeout(soon, 0); }, true);
        new MutationObserver(function (records) {
            var added = false;
            for (var i = 0; i < records.length; i++) {
                var r = records[i];
                if (r.type === 'attributes') {
                    if (r.target instanceof HTMLInputElement && r.target.type === 'checkbox') mirror(r.target);
                } else if (r.addedNodes.length || r.removedNodes.length) added = true;
            }
            if (added) soon();
        }).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['aria-checked'] });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();

})(window.sednaUi);

/* ── 21-copy.js ──────────────────────────────────────────────── */
/* ── Declarative copy-to-clipboard ───────────────────────────────────────────
   Put data-copy on a button and the click is handled for you:

     data-copy="literal text"      copies that text
     data-copy-target="id"         copies the text of the element with that id
     data-copy-target              (empty) copies the nearest .code-block's <pre>

   Delegated from document, so a button rendered by a later Blazor render works with
   no wiring — and nothing has to be re-bound on every render, which is how per-
   element handlers leak.

   The outcome is an attribute, never a rewrite of the button: `data-copied="ok"` or
   `data-copied="failed"` for 1.4s. The words and the icons are the app's, marked with
   what the stylesheet shows when:

     <button class="btn btn--sm" type="button" data-copy="…">
       <i class="ri-file-copy-line" data-copied-hide></i>
       <i class="ri-check-line" data-copied-show="ok"></i>
       <span data-copied-hide>Copy</span>
       <span data-copied-show="ok">Copied</span>
       <span data-copied-show="failed">Copy failed</span>
     </button>

   Rewriting the button's content was drawing markup in the app's own element — in
   English, and in a subtree a framework owns and can revert mid-flash.

   A screen reader hears the outcome from a live region the app writes, named by
   `data-copy-live="id"` on the button:

     <span id="copy-say" role="status" data-copy-say-ok="Copied" data-copy-say-failed="Copy failed"></span>

   The script puts the region's own word for the outcome into it, and empties it with the
   flash. A second copy that says the same thing is told apart with a no-break space, so a
   repeated "Copied" is announced again.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var RESTORE_MS = 1400;
    var timers = new WeakMap();   // a button -> the end of its flash

    function textFor(btn) {
        if (btn.hasAttribute('data-copy')) return btn.getAttribute('data-copy') || '';

        var id = btn.getAttribute('data-copy-target');
        var node = id
            ? document.getElementById(id)
            // The <pre> of the code block this button belongs to.
            : (btn.closest('.code-block') || document).querySelector('pre');

        return node ? (node.innerText || node.textContent || '') : '';
    }

    function flash(btn, ok) {
        // One timer per button: a second click mid-flash restarts the window rather
        // than letting the first timer end the second flash early.
        clearTimeout(timers.get(btn));
        btn.setAttribute('data-copied', ok ? 'ok' : 'failed');

        var live = ui._.el(btn.getAttribute('data-copy-live'));
        ui._.say(live, ok ? 'data-copy-say-ok' : 'data-copy-say-failed');

        timers.set(btn, setTimeout(function () {
            btn.removeAttribute('data-copied');
            timers.delete(btn);
            if (live) live.textContent = '';
        }, RESTORE_MS));
    }

    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-copy], [data-copy-target]');
        if (!btn) return;

        var text = textFor(btn);
        if (!text) return;

        e.preventDefault();
        // copyText resolves false rather than throwing, so the button always
        // reports what actually happened.
        ui.copyText(text).then(function (ok) { flash(btn, ok); });
    });

})(window.sednaUi);

/* ── 21-dependent.js ──────────────────────────────────────────────── */
/* ── A dimmed dependent block is inert ───────────────────────────────────────
   `.choice-dependent--dim` after a `.form-check` or `.switch` fades while its option
   is off, and the stylesheet makes it inert with `interactivity: inert`. Safari has no
   such property, so a block that looks unavailable would still take focus and typing
   there. This sets the `inert` attribute to match, in every engine, so the block
   behaves the same everywhere:

     <label class="switch"><input type="checkbox" checked> Send a digest</label>
     <div class="choice-dependent choice-dependent--dim">…</div>

   `.choice-dependent--off` turns it round, and is inert while its option is ON. A
   `.form-error` or `.form-warning` between the option and the block keeps the pair.
   A section's body pairs with a `.form-check` or `.switch` in the section's legend:
   a checkable `.form-section--box`.

   It follows the option on every `change` and `reset`, after a render adds or swaps
   markup, and when a script or a Blazor binding writes `checked` without an event, which
   the transition of `--sedna-checked` says (ui._.onChecked). An `inert` the app set itself is never touched: only what this part added is
   marked `data-sedna-inert` and taken away again.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '.choice-dependent--dim';
    var MARK = 'data-sedna-inert';

    function inputOf(host) {
        for (var i = 0; i < host.children.length; i++) {
            var c = host.children[i];
            if (c.tagName === 'INPUT' && (c.type === 'checkbox' || c.type === 'radio')) return c;
        }
        return null;
    }

    // A checkable section: the body follows the control in its section's legend.
    function legendControlOf(block) {
        var section = block.parentElement;
        if (!section || !section.matches('.form-section')) return null;
        for (var el = block.previousElementSibling; el; el = el.previousElementSibling) {
            if (el.tagName !== 'LEGEND') continue;
            for (var i = 0; i < el.children.length; i++) {
                if (el.children[i].matches('.form-check, .switch')) return inputOf(el.children[i]);
            }
            return null;
        }
        return null;
    }

    function controlOf(block) {
        var host = block.previousElementSibling;
        if (host && host.matches('.form-error, .form-warning')) host = host.previousElementSibling;
        if (!host || !host.matches('.form-check, .switch')) return legendControlOf(block);
        return inputOf(host);
    }

    function sync(block) {
        var input = controlOf(block);
        if (!input) return;
        var off = block.classList.contains('choice-dependent--off') ? input.checked : !input.checked;
        if (off && !block.hasAttribute('inert')) {
            block.setAttribute('inert', '');
            block.setAttribute(MARK, '');
        } else if (!off && block.hasAttribute(MARK)) {
            block.removeAttribute('inert');
            block.removeAttribute(MARK);
        }
    }

    function syncAll(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var blocks = scope.querySelectorAll(SELECTOR);
        for (var i = 0; i < blocks.length; i++) sync(blocks[i]);
    }

    // A radio's siblings change with it, so every block is looked at once the
    // event or the render has finished, rather than the one next to the target.
    var soon = ui._.coalesce(function () { syncAll(document); });

    function init() {
        syncAll(document);
        document.addEventListener('change', soon, true);
        ui._.onChecked(soon);
        document.addEventListener('reset', function () { setTimeout(soon, 0); }, true);
        new MutationObserver(soon).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();

})(window.sednaUi);

/* ── 21-range.js ──────────────────────────────────────────────── */
/* ── Range box: the low end stays below the high end, the fill and the bubble follow ──
   `.form-range-box` (48-form-numeric.css) draws the track and the fill of the one or
   two native ranges inside it. This keeps what CSS cannot read in custom properties on
   the app's own elements, as ratios of the track from 0 to 1:

     --range-start, --range-end   on the box: where the fill begins and ends
     --range-at                   on each `output.form-range-bubble`: where its input's thumb is

   Two inputs are the low and the high end of one span, in document order. When either
   is moved past the other it is put back level with it, before any other listener
   hears the `input` event, so a binding never reads a span whose low end is above its
   high end. Nothing new is dispatched: the inputs' own `input` and `change` stay the
   events.

   A bubble with `data-range-value`, or the element inside it that carries the
   attribute, is given its input's value as text. Leave the attribute off where the
   app writes the text itself — a binding and this would fight over the same node.

   A lone range has no box, and its readout is an `output` beside it — `.form-range-value`,
   its `for` naming the range, `data-range-value` on it or on the element inside it that holds the number.
   It is written the same way, so a unit around the number stays the app's:

     <input class="form-range" id="conf" type="range" min="0" max="100" value="85">
     <output class="form-range-value" for="conf"><span data-range-value>85</span>%</output>

   The readout is what the slider is worth in words — "85%", not "85" — so its text, unit
   included, is copied into the range's `aria-valuetext`, which is what a screen reader reads.
   An `output` is an implicit live region that is rewritten on every `input`, so it would be
   read beside the slider's own value: put `aria-live="off"` on it.

   It follows every `input` and `reset`, and a render that adds or swaps markup. A
   value set from code without either — a binding writing `value` — has no event and no
   state of its own to follow: call `sednaUi.range.refresh()` after setting one.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var BOX = '.form-range-box';

    function rangesOf(box) {
        var out = [];
        for (var i = 0; i < box.children.length; i++) {
            var c = box.children[i];
            if (c.tagName === 'INPUT' && c.type === 'range') out.push(c);
        }
        return out;
    }

    function ratio(input) {
        var min = parseFloat(input.min), max = parseFloat(input.max), v = parseFloat(input.value);
        if (isNaN(min)) min = 0;
        if (isNaN(max)) max = 100;
        if (!(max > min) || isNaN(v)) return 0;
        return Math.min(1, Math.max(0, (v - min) / (max - min)));
    }

    // What the slider is worth in words: the readout's text, unit included.
    function say(input, out) {
        var text = (out.textContent || '').replace(/\s+/g, ' ').trim();
        if (text && input.getAttribute('aria-valuetext') !== text) input.setAttribute('aria-valuetext', text);
    }

    function inputFor(output, ranges) {
        var ids = (output.getAttribute('for') || '').split(/\s+/);
        for (var i = 0; i < ranges.length; i++) {
            if (ranges[i].id && ids.indexOf(ranges[i].id) >= 0) return ranges[i];
        }
        return ranges.length === 1 ? ranges[0] : null;
    }

    function sync(box, moved) {
        var ranges = rangesOf(box);
        if (!ranges.length) return;
        var lo = ranges.length > 1 ? ranges[0] : null;
        var hi = ranges[ranges.length - 1];

        if (lo && parseFloat(lo.value) > parseFloat(hi.value)) {
            if (moved === hi) hi.value = lo.value;
            else lo.value = hi.value;
        }

        box.style.setProperty('--range-start', String(lo ? ratio(lo) : 0));
        box.style.setProperty('--range-end', String(ratio(hi)));

        for (var i = 0; i < box.children.length; i++) {
            var out = box.children[i];
            if (out.tagName !== 'OUTPUT') continue;
            var input = inputFor(out, ranges);
            if (!input) continue;
            out.style.setProperty('--range-at', String(ratio(input)));
            var slot = out.hasAttribute('data-range-value') ? out : out.querySelector('[data-range-value]');
            if (slot && slot.textContent !== input.value) slot.textContent = input.value;
            if (slot) say(input, out);
        }
    }

    // The readout of a range that has no box: any `output` outside one whose `for` names a range.
    function syncReadouts() {
        var outs = document.querySelectorAll('output[for]');
        for (var i = 0; i < outs.length; i++) {
            var out = outs[i];
            if (out.parentElement && out.parentElement.matches(BOX)) continue;
            var slot = out.hasAttribute('data-range-value') ? out : out.querySelector('[data-range-value]');
            if (!slot) continue;
            var input = document.getElementById((out.getAttribute('for') || '').split(/\s+/)[0]);
            if (!input || input.tagName !== 'INPUT' || input.type !== 'range') continue;
            if (slot.textContent !== input.value) slot.textContent = input.value;
            say(input, out);
        }
    }

    function syncAll() {
        var boxes = document.querySelectorAll(BOX);
        for (var i = 0; i < boxes.length; i++) sync(boxes[i]);
        syncReadouts();
    }

    var soon = ui._.coalesce(function () { syncAll(); });

    function onInput(e) {
        var t = e.target;
        if (!(t instanceof HTMLInputElement) || t.type !== 'range') return;
        var box = t.parentElement;
        if (box && box.matches(BOX)) sync(box, t);
        // A range in a box may have a readout outside it as well.
        syncReadouts();
    }

    ui.range = {
        /* Brings every box, bubble and readout in line with its range, for a page that set a
           value this part did not see. */
        refresh: function () { syncAll(); }
    };

    function init() {
        syncAll();
        // Capturing on the document runs before a listener on the input or a delegated
        // one on the document's bubble phase, which is where a framework binds.
        document.addEventListener('input', onInput, true);
        document.addEventListener('reset', function () { setTimeout(soon, 0); }, true);
        new MutationObserver(soon).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();

})(window.sednaUi);

/* ── 21-readonly.js ──────────────────────────────────────────────── */
/* ── Read-only choice controls ───────────────────────────────────────────────
   A text field has `readonly`; a select, a check, a radio, a switch, a segmented group,
   a range and a colour do not, and `aria-readonly="true"` only says so. 69-busy.css
   paints them and takes the pointer away; this stops the keyboard changing them, so the
   value stays what the app put there while it can still be focused, read and copied.

   On a check, a radio or a switch the change arrives as a click, Space included, and
   cancelling it puts the box back. Everywhere else it is a key: Tab, Escape and the
   copy shortcuts still go through, and a key that would pick, step or open does not. */
(function () {

    function readonly(el) {
        return el instanceof Element && !!el.closest('[aria-readonly="true"]')
            && !!el.closest('input, select, .segmented, .choice-tiles, .form-combo');
    }

    document.addEventListener('click', function (e) {
        var t = e.target;
        if (t instanceof HTMLInputElement && (t.type === 'checkbox' || t.type === 'radio') && readonly(t)) e.preventDefault();
    }, true);

    document.addEventListener('keydown', function (e) {
        var t = e.target;
        if (!readonly(t)) return;
        // Alt with an arrow opens a select's list, and steps some of the others.
        var opens = e.altKey && /^Arrow/.test(e.key);
        if (e.key === 'Tab' || e.key === 'Escape' || e.ctrlKey || e.metaKey || (e.altKey && !opens)) return;
        if (t instanceof HTMLInputElement && t.type === 'text') return;   // a combo's input carries `readonly` itself
        e.preventDefault();
    }, true);

    document.addEventListener('mousedown', function (e) {
        if (e.target instanceof HTMLSelectElement && readonly(e.target)) e.preventDefault();
    }, true);

})();

/* ── 21-reveal.js ──────────────────────────────────────────────── */
/* ── Password reveal ─────────────────────────────────────────────────────────
   A button with `data-reveal` shows the password in the field its `aria-controls`
   names — else the password field beside it in its `.input-group` — as text, and hides
   it again. The field's `type` follows, and so does the button's `aria-pressed`; the
   button's label is the app's and is never rewritten, because the pressed state is what
   a screen reader announces as the change:

     <div class="input-group">
       <input class="form-input" id="pw" type="password" autocomplete="current-password">
       <button class="input-reveal" type="button" data-reveal aria-controls="pw" aria-pressed="false" aria-label="Show password">
         <i class="ri-eye-line"></i><i class="ri-eye-off-line"></i>
       </button>
     </div>

   A button whose `aria-controls` names an element that is not a field — a
   `.secret-value` — reveals that element instead: it marks it `data-sedna-revealed`,
   which the stylesheet unmasks, and the button's `aria-pressed` follows the same way.

   A revealed field is a `type="text"` field, which a browser may keep as form history and a
   password manager may not offer to save, so every revealed field is made a password field
   again when its form is submitted and when the page is restored from the back-forward cache.
   Give the field `autocapitalize="none" spellcheck="false" autocorrect="off"`: while it is text,
   a phone would otherwise capitalise and correct what is typed into it.

   The button's own `click` still reaches the app. This part adds no member to `sednaUi`.
   ─────────────────────────────────────────────────────────────────────────── */
(function () {

    function fieldOf(button) {
        var id = button.getAttribute('aria-controls');
        if (id) {
            var named = document.getElementById(id.split(/\s+/)[0]);
            if (named instanceof HTMLInputElement) return named;
        }
        var group = button.parentElement;
        if (!group) return null;
        return group.querySelector('input[type="password"], input[data-sedna-revealed]');
    }

    function show(field, button, on) {
        if (on) {
            field.type = 'text';
            field.setAttribute('data-sedna-revealed', '');
        } else {
            field.type = 'password';
            field.removeAttribute('data-sedna-revealed');
        }
        if (button) button.setAttribute('aria-pressed', on ? 'true' : 'false');
    }

    // The button of a field, found as the button finds its field: by id, else beside it.
    function buttonOf(field) {
        var named = field.id ? document.querySelector('[data-reveal][aria-controls~="' + CSS.escape(field.id) + '"]') : null;
        if (named || !field.parentElement) return named;
        var beside = field.parentElement.querySelectorAll('[data-reveal]');
        for (var i = 0; i < beside.length; i++) if (fieldOf(beside[i]) === field) return beside[i];
        return null;
    }

    // Every revealed field back to a password field, and its button to not pressed.
    function mask(scope) {
        var fields = scope.querySelectorAll('input[data-sedna-revealed]');
        for (var i = 0; i < fields.length; i++) show(fields[i], buttonOf(fields[i]), false);
    }

    // Capturing, so the field is a password field again before anything the app does on submit.
    document.addEventListener('submit', function (e) {
        if (e.target instanceof HTMLFormElement) mask(e.target);
    }, true);
    window.addEventListener('pageshow', function (e) { if (e.persisted) mask(document); });

    document.addEventListener('click', function (e) {
        var t = e.target;
        var button = t instanceof Element ? t.closest('[data-reveal]') : null;
        if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return;

        // A value that is not a field: masked and unmasked by the stylesheet.
        var id = button.getAttribute('aria-controls');
        var target = id ? document.getElementById(id.split(/\s+/)[0]) : null;
        if (target && !(target instanceof HTMLInputElement)) {
            var on = !target.hasAttribute('data-sedna-revealed');
            if (on) target.setAttribute('data-sedna-revealed', '');
            else target.removeAttribute('data-sedna-revealed');
            button.setAttribute('aria-pressed', on ? 'true' : 'false');
            return;
        }

        var field = fieldOf(button);
        if (!field) return;
        show(field, button, field.type === 'password');
    });

})();

/* ── 21-transfer.js ──────────────────────────────────────────────── */
/* ── Transfer list, delegated ────────────────────────────────────────────────
   Two lists and the buttons between them: the reader chooses rows in one list and presses
   Add or Remove, or double-clicks a row. Add `data-transfer` to the container and mark the
   two lists and the buttons:

     <div class="transfer" data-transfer>
       <div class="form-field">
         <label class="form-label" for="t-from">Available</label>
         <select class="form-select" id="t-from" multiple size="6" data-transfer-from>…</select>
       </div>
       <div class="transfer-actions">
         <button class="btn btn--icon" type="button" data-transfer-add    aria-label="Add">…</button>
         <button class="btn btn--icon" type="button" data-transfer-remove aria-label="Remove">…</button>
       </div>
       <div class="form-field">
         <label class="form-label" for="t-to">Notified</label>
         <select class="form-select" id="t-to" name="notified" multiple size="6" data-transfer-to>…</select>
       </div>
       <p class="visually-hidden" aria-live="polite" data-transfer-live
          data-transfer-added="{count} added to {to}: {items}."
          data-transfer-removed="{count} removed from {from}: {items}."
          data-transfer-none="Nothing is chosen to move."></p>
     </div>

   THE APP MOVES THE ROWS. A press names the chosen rows and dispatches, on the container, a
   bubbling, cancelable `sedna-transfer` with `{ direction, values }` — `direction` is "add" or
   "remove", `values` the rows' values (an option's `value`, a listbox row's `data-value` or
   else its text). The script moves nothing, so the rows stay the framework's own: the app
   moves them in its state and renders. The rows it named are no longer chosen when the event
   arrives, which is what a move means.

   `data-transfer-managed` on the container is for a page with no app behind it — static
   markup posting a form. Then the script moves the rows itself, after the event, unless a
   handler cancelled it — the contract is the same in both modes: keeping the destination
   alphabetical where it already was, scrolls the first row moved into view, and sends `change`
   (and, for a listbox, `sedna-listbox-select`) on both lists after each move. It must not be
   used where a framework renders the rows: the script would be moving elements the framework
   owns. The destination is posted whole: a delegated `formdata` listener sets, under the
   destination's name, the value of every row in it — a select's own `name`, a listbox's
   `data-transfer-name` — and changes no DOM, so a form carries the answer however the rows
   were chosen. A handler that cancels `sedna-transfer` stops the move and its announcement.

   THE MOVE IS ANNOUNCED. The nearest `[data-transfer-live]` carries one sentence per outcome,
   in the app's own words, with {count}, {items} (the rows' text), {from} and {to} (the lists'
   names) filled in; a move with no sentence says nothing. Leave the element empty in the
   markup: this writes its text. A sentence repeated is made a change, so it is read again.

   A double-click on a row moves it on its own, which is what people try first. Selection is
   the platform's: a plain click chooses ONE row and drops the previous one, Ctrl or Shift
   extends — a staging choice, so nothing accumulates between moves. The lists may be
   `<select multiple>` or `.listbox`es (22-listbox.js).

   With scripting blocked the two lists are still two list boxes, still labelled; the buttons
   do nothing, which is why they are not the only way to choose.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    function isBox(list) { return list.classList.contains('listbox'); }

    /* A select's options, or a listbox's rows — a real array either way, taken before anything
       moves, because a live HTMLCollection would shorten underneath the loop that appends. */
    function rowsOf(list) {
        return isBox(list)
            ? Array.prototype.filter.call(list.querySelectorAll('[role="option"]'), function (o) { return o.closest('.listbox') === list; })
            : Array.prototype.slice.call(list.options);
    }
    function textOf(row) { return (row.text !== undefined ? row.text : row.textContent || '').trim(); }

    function selectedIn(list) {
        return rowsOf(list).filter(function (o) {
            return isBox(list)
                ? o.getAttribute('aria-selected') === 'true' && o.getAttribute('aria-disabled') !== 'true'
                : o.selected && !o.disabled;
        });
    }

    function unselect(list, row) {
        if (isBox(list)) { row.setAttribute('aria-selected', 'false'); row.removeAttribute('data-active'); }
        else row.selected = false;
    }

    /* Alphabetical, and only where the list was already in order. Re-sorting a list
       whose order is meaningful — a priority, a pipeline — would silently destroy
       it, so the check is whether the destination is sorted before the move, not a
       setting somebody has to know about. */
    function sorted(list) {
        var rows = rowsOf(list);
        for (var i = 1; i < rows.length; i++) {
            if (textOf(rows[i - 1]).localeCompare(textOf(rows[i])) > 0) return false;
        }
        return true;
    }

    function place(list, row) {
        var rows = rowsOf(list), at = null;
        for (var i = 0; i < rows.length; i++) {
            if (textOf(rows[i]).localeCompare(textOf(row)) > 0) { at = rows[i]; break; }
        }
        (at ? at.parentNode : list).insertBefore(row, at);
    }

    function valueOf(row) {
        if (row instanceof HTMLOptionElement) return row.value;
        var v = row.getAttribute && row.getAttribute('data-value');
        return v !== null && v !== undefined ? v : textOf(row);
    }

    /* The words a list goes by: its aria-label, the text of what aria-labelledby points at, or its label. */
    function nameOf(list) {
        if (!list) return '';
        var label = list.getAttribute('aria-label');
        if (label) return label.trim();
        var ids = (list.getAttribute('aria-labelledby') || '').split(/\s+/).filter(Boolean);
        var text = ids.map(function (id) { var el = document.getElementById(id); return el ? el.textContent.trim() : ''; }).join(' ').trim();
        if (text) return text;
        var own = list.labels && list.labels[0];
        return own ? own.textContent.trim() : '';
    }

    function liveFor(host) {
        for (var n = host; n && n.nodeType === 1; n = n.parentElement) {
            var live = n.matches('[data-transfer-live]') ? n : n.querySelector('[data-transfer-live]');
            if (live) return live;
        }
        return null;
    }

    /* One sentence in the app's words. */
    function say(host, kind, from, to, rows) {
        ui._.say(liveFor(host), 'data-transfer-' + kind, {
            count: rows.length, items: rows.map(textOf).join(', '), from: nameOf(from), to: nameOf(to)
        });
    }

    /* Only for a page with no framework behind it: the script moves the rows itself. */
    function carry(from, to, rows) {
        var inOrder = sorted(to);
        for (var i = 0; i < rows.length; i++) {
            unselect(from, rows[i]);
            if (inOrder) place(to, rows[i]); else to.appendChild(rows[i]);
        }

        // Nothing arrives chosen, and the destination's own choice is cleared: choosing is a staging act.
        if (isBox(to)) {
            rowsOf(to).forEach(function (o) { unselect(to, o); });
            to.removeAttribute('aria-activedescendant');
        } else to.selectedIndex = -1;
        if (rows[0].scrollIntoView) rows[0].scrollIntoView({ block: 'nearest' });

        notify(from);
        notify(to);
    }

    function notify(list) {
        list.dispatchEvent(new Event('change', { bubbles: true, composed: true }));
        if (isBox(list)) {
            list.dispatchEvent(new CustomEvent('sedna-listbox-select', {
                bubbles: true, composed: true,
                detail: { values: ui.listbox ? ui.listbox.values(list) : [] }
            }));
        }
    }

    function lists(host) {
        return {
            from: host.querySelector('[data-transfer-from]'),
            to: host.querySelector('[data-transfer-to]')
        };
    }

    /* A press: the chosen rows of one list go to the other. Returns how many were named. */
    function request(host, direction, rows) {
        var pair = lists(host);
        var from = direction === 'add' ? pair.from : pair.to;
        var to = direction === 'add' ? pair.to : pair.from;
        if (!from || !to) return 0;
        if (!rows.length) { say(host, 'none', from, to, rows); return 0; }

        var values = rows.map(valueOf);
        var kind = direction === 'add' ? 'added' : 'removed';
        // The rows named are no longer chosen when the event arrives, wherever the app puts them.
        rows.forEach(function (row) { unselect(from, row); });

        var allowed = host.dispatchEvent(new CustomEvent('sedna-transfer', {
            bubbles: true, composed: true, cancelable: true,
            detail: { direction: direction, values: values }
        }));
        // One contract for both modes: a cancel stops the move, and its announcement.
        if (!allowed) return 0;

        if (host.hasAttribute('data-transfer-managed')) carry(from, to, rows);
        say(host, kind, from, to, rows);
        return rows.length;
    }

    function press(target, direction) {
        var el = ui._.el(target), host = el && el.closest('[data-transfer]');
        if (!host) return 0;
        var list = lists(host)[direction === 'add' ? 'from' : 'to'];
        return request(host, direction, list ? selectedIn(list) : []);
    }

    ui.transfer = {
        /* Names the rows chosen in the first list for the second. `host` is the element with
           data-transfer or any element inside it, or its id. Returns how many rows were named, so a
           caller can tell "nothing was chosen" from "it did not run". */
        add: function (host) { return press(host, 'add'); },
        remove: function (host) { return press(host, 'remove'); }
    };

    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-transfer] [data-transfer-add], [data-transfer] [data-transfer-remove]');
        if (!btn || btn.disabled) return;

        e.preventDefault();
        if (btn.hasAttribute('data-transfer-add')) ui.transfer.add(btn);
        else ui.transfer.remove(btn);
    });

    /* The row under the pointer, not the whole selection: a double-click is aimed at
       one row, and taking the selection with it would move rows the reader had
       chosen minutes ago and forgotten about. */
    document.addEventListener('dblclick', function (e) {
        var option = e.target.closest('[data-transfer] option, [data-transfer] [role="option"]');
        if (!option || option.disabled || option.getAttribute('aria-disabled') === 'true') return;

        var list = option.closest('select, .listbox');
        var host = option.closest('[data-transfer]');
        if (!list || !host) return;

        var pair = lists(host);
        if (list !== pair.from && list !== pair.to) return;

        e.preventDefault();
        request(host, list === pair.from ? 'add' : 'remove', [option]);
    });

    /* The destination of a managed transfer is posted whole, whatever was chosen in it: a
       select posts only its chosen options and a listbox posts nothing. Sets the form's data
       and touches no element. */
    document.addEventListener('formdata', function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        var hosts = Array.prototype.slice.call(form.querySelectorAll('[data-transfer][data-transfer-managed]'));
        if (form.matches('[data-transfer][data-transfer-managed]')) hosts.unshift(form);
        for (var i = 0; i < hosts.length; i++) {
            var to = hosts[i].querySelector('[data-transfer-to]');
            var name = to ? (isBox(to) ? to.getAttribute('data-transfer-name') : to.name) : '';
            // A disabled select posts nothing, here as anywhere.
            if (!name || to.matches(':disabled')) continue;
            e.formData.delete(name);
            rowsOf(to).forEach(function (row) {
                var off = isBox(to) ? row.getAttribute('aria-disabled') === 'true' : row.disabled;
                if (!off) e.formData.append(name, valueOf(row));
            });
        }
    });

})(window.sednaUi);

/* ── 21-variant-toggle.js ──────────────────────────────────────────────── */
/* ── The light and dark switch ────────────────────────────────────────────────
   A button that switches between light and dark on a page with no code of its own, such as a
   statically rendered one:

     <button class="topbar-btn" type="button" data-variant-toggle aria-pressed="false" aria-label="Dark theme">
       <i class="ri-moon-line"></i>
     </button>

   Pressed is dark. A press saves the other of the two, as `settings.save('variant', …)` does, so
   it holds on the next page; `aria-pressed` follows the page's variant whatever changed it, and is
   right on a button a render adds. The name is the app's and stays the same in both states.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var root = document.documentElement;
    function dark() { return root.getAttribute('data-variant') !== 'light'; }

    function sync(scope) {
        var pressed = String(dark());
        var all = scope.querySelectorAll('[data-variant-toggle]');
        for (var i = 0; i < all.length; i++) {
            if (all[i].getAttribute('aria-pressed') !== pressed) all[i].setAttribute('aria-pressed', pressed);
        }
    }

    document.addEventListener('click', function (e) {
        var button = e.target instanceof Element ? e.target.closest('[data-variant-toggle]') : null;
        if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return;
        ui.settings.save('variant', dark() ? 'light' : 'dark');
    });

    function watch() {
        sync(document);
        ui.settings.onChange(function () { sync(document); });
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                for (var j = 0; j < records[i].addedNodes.length; j++) {
                    var node = records[i].addedNodes[j];
                    if (node.nodeType === 1 && (node.matches('[data-variant-toggle]') || node.querySelector('[data-variant-toggle]'))) { sync(document); return; }
                }
            }
        }).observe(root, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 22-anchored.js ──────────────────────────────────────────────── */
/* ── Anchored panels close when the page moves under them ────────────────────
   CSS anchor positioning places `.menu` and `.popover` against the control that
   opened them, with no measuring in JavaScript. That is the right trade and it
   stays — but Chromium computes an anchored `position: fixed` panel's offset when
   the panel becomes VISIBLE and does not recompute it while the anchor scrolls.
   The panel is pinned to the viewport, the trigger travels out from under it, and
   the gap grows by exactly the scroll distance and stays there. Measured on the
   catalogue's own pages: a `.menu` 4px under its trigger sat 154px under it after
   a 150px scroll, and scrolling back overshot to −146px. Hiding and re-showing the
   panel puts it right, which is what identifies the cause.

   So the panel closes instead. A dropdown whose trigger has scrolled away is
   stale rather than merely misplaced, and closing it is what a platform menu
   does — which is why this is the fix rather than repositioning in JavaScript.
   Nothing here measures anything or writes a coordinate: the CSS is still the
   whole positioning model, and it is right every time a panel opens.

   The collapsed rail's flyout (12-frame-collapsed-rail.css) has the same mechanism
   and no fix: it is a CSS hover state with no open/closed to toggle. It is also
   the mildest case — the pointer has to stay on the rail item for the flyout to
   exist at all, and leaving closes it.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    /* The scrolled node as an element. A document-level scroll reports the
       document, which is not one. */
    function scrolledElement(target) {
        if (target === document || target === window) return document.documentElement;
        return target && target.nodeType === 1 ? target : null;
    }

    /* One rule for both panels: close it when the scroll actually moved its
       trigger, and never when the scroll came from inside the panel — a long menu
       is itself a scroller, and so is a `.sedna-scroll` within one. */
    function stale(scroller, panel, trigger) {
        if (!scroller || !trigger) return false;
        if (panel === scroller || panel.contains(scroller)) return false;
        return scroller !== trigger && scroller.contains(trigger);
    }

    function closeMenus(scroller) {
        var toggle = document.querySelector('[data-menu-toggle][aria-expanded="true"]');
        if (!toggle) return;

        // A user widget's panel is absolute in the widget: it moves with its trigger.
        var anchor = toggle.closest('.menu-anchor');
        var panel = anchor ? anchor.querySelector('.menu') : null;
        if (panel && stale(scroller, panel, toggle)) ui.menu.closeAll();
    }

    function closePopovers(scroller) {
        // :popover-open is the platform's own state and the only honest way to ask.
        var open = document.querySelectorAll('.popover:popover-open');

        for (var i = 0; i < open.length; i++) {
            var panel = open[i];
            /* `popovertarget` IS the anchor — 65-popover.css requires opening a
               popover from one, which is also what makes the invoker the implicit
               anchor position-area places against. So the same test applies, with
               no need for an API that exposes the invoker. */
            var trigger = ui.popover ? ui.popover.triggerOf(panel)
                : ui._.targeting(panel);

            if (stale(scroller, panel, trigger)) {
                panel.hidePopover();
            }
        }
    }

    /* A menu opened at the pointer (22-menu.js) hangs off a point fixed to the viewport, so
       the page moving under it is what makes it stale: a scroll that moves the element it
       is about, or any scroll outside it when it is about no element. A `.menu[popover]`
       opened by a popovertarget button follows the button, as a popover does. */
    function closePointMenus(scroller) {
        var open = document.querySelectorAll('.menu[popover]:not([data-menu-raised]):popover-open');

        for (var i = 0; i < open.length; i++) {
            var panel = open[i];
            var origin = ui._.menuOrigin ? ui._.menuOrigin(panel) : undefined;
            var close = origin === null
                ? !(panel === scroller || panel.contains(scroller))
                : stale(scroller, panel, origin === undefined ? ui._.targeting(panel) : origin);
            if (close) {
                panel.hidePopover();
            }
        }
    }

    /* A combo field's panel hangs off its box the same way. An inline one is in
       the flow and has nothing to go stale. */
    function closeCombos(scroller) {
        var open = document.querySelectorAll('[data-combo] .form-combo-input[aria-expanded="true"]');
        for (var i = 0; i < open.length; i++) {
            var host = open[i].closest('[data-combo]');
            if (host.classList.contains('form-combo--inline')) continue;
            // A sheet on the bottom edge hangs off nothing: the page may move behind it.
            if (ui._.sheetWidth() && !host.hasAttribute('data-combo-anchored')) continue;
            var panel = host.querySelector('.form-combo-panel');
            var box = host.querySelector('.form-combo-box');
            if (panel && stale(scroller, panel, box) && !ui._.comboStands(host)) ui.combo.close(host);
        }
    }

    /* Capture, because `scroll` does not bubble: without it a scroll on anything
       but the document goes unheard, and the frame's own `.page` is a container.
       Delegated from document, so a panel rendered by a later Blazor render is
       covered with nothing re-bound.

       Every branch opens with one querySelector that finds nothing, which is the
       case on every scroll event but a handful. */
    document.addEventListener('scroll', function (e) {
        var scroller = scrolledElement(e.target);
        if (!scroller) return;
        closeMenus(scroller);
        closePointMenus(scroller);
        closePopovers(scroller);
        closeCombos(scroller);
    }, true);

    /* The same rule for a trigger that leaves the document: a render that replaces the
       button an open popover hangs off leaves the panel pointing at nothing. It closes,
       as it would on a scroll that moved the trigger away (ui._.layer.whenGone). A menu
       does the same from 22-menu.js, where it opens. */
    /* What the panel hangs off is read when it opens — `beforetoggle` runs inside the call that opens
       it — and not when `toggle` arrives, a task later, by which time a render may have removed the
       invoker and left nothing to find. */
    var openedFrom = new WeakMap();
    var watching = new WeakMap();   // an open panel -> stops watching for its trigger leaving
    function invokerOf(panel, source) {
        return source || (ui.popover ? ui.popover.triggerOf(panel) : ui._.targeting(panel));
    }
    document.addEventListener('beforetoggle', function (e) {
        var panel = e.target;
        if (!panel || e.newState !== 'open' || !panel.matches || !panel.matches('.popover')) return;
        var trigger = invokerOf(panel, e.source);
        if (trigger) openedFrom.set(panel, trigger); else openedFrom.delete(panel);
    }, true);
    document.addEventListener('toggle', function (e) {
        var panel = e.target;
        if (!panel || !panel.matches || !panel.matches('.popover')) return;
        if (watching.has(panel)) { watching.get(panel)(); watching.delete(panel); }
        if (e.newState !== 'open') return;
        var trigger = openedFrom.get(panel) || invokerOf(panel, null);
        openedFrom.delete(panel);
        if (!trigger) return;
        watching.set(panel, ui._.layer.whenGone(trigger, function () {
            // A panel shared by many triggers may have moved on to another since.
            var now = ui.popover ? ui.popover.triggerOf(panel) : null;
            if (now && now !== trigger) return;
            if (panel.matches(':popover-open')) panel.hidePopover();
        }));
    }, true);

})(window.sednaUi);

/* ── 22-grid.js ──────────────────────────────────────────────── */
/* ── Keyboard grid and cell editing ──────────────────────────────────────────
   A `<table role="grid">` is one tab stop. The cell that holds it carries `tabindex="0"`,
   every other cell `tabindex="-1"`, and the arrow keys move between cells — mirrored
   on a right-to-left page — with Home and
   End for the row's ends, Ctrl+Home and Ctrl+End (⌘ on a Mac) for the grid's, and
   Page Up and Page Down by a screenful of rows. A control inside a cell — a button,
   a link, a checkbox — is taken out of the tab order (`tabindex="-1"`), so Tab leaves
   the grid instead of walking every row; Enter or F2 on the cell moves into it, Escape
   back out, and the arrows still move on from a control that has no use for them.

     <table class="table" role="grid" aria-label="Order lines" aria-multiselectable="true">
       <thead><tr><th>Line</th><th class="col-num">Quantity</th></tr></thead>
       <tbody>
         <tr>
           <td>Desk lamp</td>
           <td class="col-num">12<input class="cell-editor" type="number" value="12" aria-label="Quantity, desk lamp"></td>
         </tr>
       </tbody>
     </table>

   With `aria-multiselectable="true"` on the table, Shift with an arrow, Home, End or
   a page key — or Shift with a click — selects the rectangle from where it started to
   the cell it reaches, as `aria-selected="true"` on each cell in it and `"false"` on
   each cell that left it. A move without Shift, or Escape, clears it. `range(grid)`
   reads it back as row and column numbers.

   A cell holding a `.cell-editor` is edited in place. Enter (all of it selected), F2
   (the caret at the end) or a double-click writes `data-editing` on the cell, which
   shows the editor over it, and focuses the editor. Enter commits and Escape cancels,
   both back on the cell; Tab commits and moves to the next cell, editing it if it can.
   Committing is the platform's own: the editor loses focus and fires `change` if its
   value changed, which `@bind` picks up. Cancelling puts back the value the editor had
   when editing began and fires `input`, so a binding on `oninput` is put back as well.
   The value and its validation are the app's; nothing here reads or judges it.

   A row the app puts in edit mode carries `data-editing` from the app's own render.
   Its controls stay in the tab order, focus moves to its first editor when the mode
   begins, Enter in a single-line editor clicks the row's `[data-row-save]` and Escape
   its `[data-row-cancel]` — the app's own buttons, which do the work.

   Blazor re-renders rows; a node that held focus can be replaced or removed. After any
   render the cell at the same row and column number takes the tab stop, and the focus
   when the grid had it and it fell to the page. What is written is attributes an app
   does not render on a cell — `tabindex`, `aria-selected`, `data-editing` — so a render
   neither reverts them nor fights over them.

   A `<table role="treegrid">` is the same grid over rows in a hierarchy: `aria-level`
   on each body row, `aria-expanded` on a branch, and a `.tree-toggle` in the cell that
   is the tree column. On that cell → (← in RTL) opens a closed branch, ← (→ in RTL)
   closes an open one or goes up to its parent's, and Enter opens or closes a branch
   whose cell has nothing to edit or press; a click on the toggle does the same. Every
   other key is the grid's. The script owns `hidden` on the body rows — a row is shown
   while every branch above it is open — and dispatches the tree's own events on the
   row, naming it by `data-value`, else its tree cell's text:

     sedna-tree-expand     { item, lazy }               a branch opened
     sedna-tree-collapse   { item, lazy: false }        a branch closed

   A branch whose rows are not in the page yet carries `data-tree-lazy`: opening it
   sets `aria-busy="true"` and sends `lazy: true`, and the busy state lifts when the
   app renders the rows under it or drops the attribute. `expanded(grid)` reads the open
   branches back.

   A cell the keyboard reaches is kept clear of a sticky `<thead>` and a sticky
   `<tfoot>` alike.

   A header cell that is a drag item (26-drag.js) is picked up with Space, which the
   grid has no use for; Enter still moves into the cell's controls, and while the cell
   is carried every key is the drag's. A column's resize grip keeps the arrows along its
   axis — 26-resize.js says so through `keys`.

   A grid with `data-row-select` picks whole rows instead of cells, and 22-row-select.js
   has its keys.

   `ui._.grid` is the core a later part extends: the selector a grid is found by, the
   row and cell walks, and `keys`, a list of `function (event, grid, cell)` consulted
   before the default keys — one that returns true has handled the key.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var state = new WeakMap();      // grid → { cell, row, col, want, anchor, picked, rowEdit }
    var tamed = new WeakMap();      // control → the tabindex attribute it had, or null
    var editing = new WeakMap();    // cell → { value, ending }
    var holder = null;              // the grid the reader is in, kept while a render takes its focus away

    var CONTROLS = 'a[href], button, input, select, textarea, summary, [tabindex], [contenteditable=""], [contenteditable="true"]';

    var core = {
        selector: 'table[role="grid"]:not([data-row-select]), table[role="treegrid"]',
        keys: [],
        gridOf: gridOf,
        rows: rowsOf,
        cells: cellsOf,
        colOf: colOf,
        cellAt: cellAt,
        activate: activate,
        refresh: refresh,
        revealRow: revealRow,
        open: function (row) { var g = gridOf(row.cells[0]); return !!g && isTree(g) && setOpen(g, row, true); }
    };
    ui._.grid = core;

    function gridOf(el) {
        var cell = el && el.closest ? el.closest('td, th') : null;
        return cell ? cell.closest('table') : (el && el.closest ? el.closest(core.selector) : null);
    }

    /* The cell of `el` in its own grid: the nearest cell whose table is a grid, so a
       plain table inside a cell belongs to the cell around it, and a grid inside a cell
       to itself. */
    function cellOf(el) {
        var cell = el && el.closest ? el.closest('td, th') : null;
        for (; cell; cell = cell.parentElement ? cell.parentElement.closest('td, th') : null) {
            var table = cell.closest('table');
            if (table && table.matches(core.selector)) return cell;
        }
        return null;
    }

    function stateOf(grid) {
        var s = state.get(grid);
        if (!s) {
            s = { cell: null, row: 0, col: 0, want: 0, anchor: null, picked: [], rowEdit: null };
            state.set(grid, s);
        }
        return s;
    }

    /* The rows a reader can reach: shown, and the grid's own. */
    function rowsOf(grid) {
        return Array.prototype.filter.call(grid.rows, function (r) {
            return r.cells.length > 0 && r.getClientRects().length > 0;
        });
    }

    function cellsOf(row) { return Array.prototype.slice.call(row.cells); }

    /* A cell's first column, counting the columns each cell before it spans. */
    function colOf(cell) {
        var col = 0;
        for (var c = cell.previousElementSibling; c; c = c.previousElementSibling) col += c.colSpan || 1;
        return col;
    }

    /* The cell that covers column `col` of `row`, else the row's last. */
    function cellAt(row, col) {
        var cells = row.cells, at = 0;
        for (var i = 0; i < cells.length; i++) {
            at += cells[i].colSpan || 1;
            if (col < at) return cells[i];
        }
        return cells[cells.length - 1] || null;
    }

    function rtl(grid) { return getComputedStyle(grid).direction === 'rtl'; }

    function editorOf(cell) { return cell.querySelector('.cell-editor'); }

    function rowEditing(cell) {
        var row = cell.parentElement;
        return !!(row && row.hasAttribute('data-editing'));
    }

    var keepsKeys = ui._.keepsKeys;

    /* Focus fell to the page — its node was removed or hidden — and not away from it. */
    function lostFocus() {
        var a = document.activeElement;
        return (a === null || a === document.body) && document.hasFocus();
    }

    /* ── The tab stop ───────────────────────────────────────────────────────── */

    function controlsIn(cell) {
        return Array.prototype.filter.call(cell.querySelectorAll(CONTROLS), function (el) {
            return !el.classList.contains('cell-editor') && cellOf(el) === cell;
        });
    }

    /* Takes a cell's controls out of the tab order, or puts back those of a row in
       edit mode, whose controls are walked with Tab like any form's. */
    function tame(grid) {
        var all = grid.querySelectorAll(CONTROLS);
        for (var i = 0; i < all.length; i++) {
            var el = all[i];
            if (el.classList.contains('cell-editor')) continue;
            var cell = cellOf(el);
            if (!cell || gridOf(cell) !== grid || el === cell) continue;
            if (rowEditing(cell)) {
                if (tamed.has(el)) {
                    var was = tamed.get(el);
                    tamed.delete(el);
                    if (was === null) el.removeAttribute('tabindex');
                    else el.setAttribute('tabindex', was);
                }
            } else if (!tamed.has(el) && el.getAttribute('tabindex') !== '-1') {
                tamed.set(el, el.getAttribute('tabindex'));
                el.setAttribute('tabindex', '-1');
            }
        }
    }

    /* Makes `cell` the grid's one tab stop, remembering where it is. */
    function activate(grid, cell, keepWant) {
        var s = stateOf(grid);
        if (s.cell && s.cell !== cell && s.cell.isConnected && gridOf(s.cell) === grid) s.cell.setAttribute('tabindex', '-1');
        if (cell.getAttribute('tabindex') !== '0') cell.setAttribute('tabindex', '0');
        var rows = rowsOf(grid);
        s.cell = cell;
        s.row = Math.max(0, rows.indexOf(cell.parentElement));
        s.col = colOf(cell);
        if (!keepWant) s.want = s.col;
    }

    /* Moves focus to a cell and keeps it clear of a pinned column or a sticky header. */
    function go(grid, cell, keepWant) {
        activate(grid, cell, keepWant);
        cell.focus();
        reveal(cell);
    }

    function scroller(el, axis) {
        for (var p = el.parentElement; p && p !== document.body; p = p.parentElement) {
            if (ui._.scrolls(p, axis)) return p;
        }
        return null;
    }

    /* Focus scrolls a cell into its scroller, which counts a pinned column and a sticky
       header as room to show it in. The band left between them is where it has to be:
       pins are found by their computed position, so one the app wrote itself counts
       too, and the scroll is physical, as scrollLeft is in every direction. */
    function reveal(cell) {
        var x = scroller(cell, 'x');
        if (x && getComputedStyle(cell).position !== 'sticky') {
            var box = x.getBoundingClientRect();
            // Measured on screen and scrolled in the scroller's own pixels, which a CSS zoom draws larger.
            var zx = ui._.zoomOf(x);
            var left = box.left + x.clientLeft * zx, right = left + x.clientWidth * zx, middle = (left + right) / 2;
            var cells = cell.parentElement.cells;
            for (var i = 0; i < cells.length; i++) {
                if (cells[i] === cell || getComputedStyle(cells[i]).position !== 'sticky') continue;
                var pin = cells[i].getBoundingClientRect();
                if (pin.left + pin.width / 2 < middle) left = Math.max(left, pin.right);
                else right = Math.min(right, pin.left);
            }
            var r = cell.getBoundingClientRect();
            if (r.left < left) x.scrollLeft -= (left - r.left) / zx;
            else if (r.right > right) x.scrollLeft += Math.min(r.right - right, r.left - left) / zx;
        }
        revealRow(cell);
    }

    /* The same along the block axis alone, for a cell, a row or a tile. */
    function revealRow(cell) {
        var y = scroller(cell, 'y');
        if (y) {
            var yb = y.getBoundingClientRect(), zy = ui._.zoomOf(y);
            var top = yb.top + y.clientTop * zy, bottom = top + y.clientHeight * zy;
            var table = cell.closest('table'), head = table && table.tHead, foot = table && table.tFoot;
            if (head && !head.contains(cell) && getComputedStyle(head).position === 'sticky') top = Math.max(top, head.getBoundingClientRect().bottom);
            if (foot && !foot.contains(cell) && getComputedStyle(foot).position === 'sticky') bottom = Math.min(bottom, foot.getBoundingClientRect().top);
            var c = cell.getBoundingClientRect();
            if (c.top < top) y.scrollTop -= (top - c.top) / zy;
            else if (c.bottom > bottom) y.scrollTop += Math.min(c.bottom - bottom, c.top - top) / zy;
        }
    }

    /* After a render: the tab stop is on a cell of the grid, the controls are out of
       the tab order, a row that entered edit mode has the focus in its first editor,
       and focus that fell to the page when its node went is back on the cell where it
       was. */
    function refresh(grid) {
        if (!grid) {
            var all = document.querySelectorAll(core.selector);
            for (var g = 0; g < all.length; g++) refresh(all[g]);
            return;
        }
        var s = stateOf(grid);
        if (isTree(grid)) { showBranches(grid); settleLoading(); }
        var rows = rowsOf(grid);
        if (!rows.length) {
            if (!grid.getClientRects().length) unseen.observe(grid);
            return;
        }
        tame(grid);

        var lost = holder === grid && lostFocus();
        var cell = s.cell;
        if (!cell || !cell.isConnected || gridOf(cell) !== grid || rows.indexOf(cell.parentElement) < 0) {
            if (s.cell) {
                // Where the reader was: the same row number, the column they were keeping.
                cell = cellAt(rows[Math.min(s.row, rows.length - 1)], s.want);
                activate(grid, cell, true);
            } else {
                cell = firstStop(grid, rows);
                activate(grid, cell);
            }
            if (lost) cell.focus({ preventScroll: true });
        } else if (cell.getAttribute('tabindex') !== '0') {
            cell.setAttribute('tabindex', '0');
        }
        // Every other cell can take the focus — from a click, a screen reader's cursor or
        // the app — and none is a tab stop.
        for (var r = 0; r < rows.length; r++) {
            var cells = rows[r].cells;
            for (var i = 0; i < cells.length; i++) {
                if (cells[i] !== cell && cells[i].getAttribute('tabindex') !== '-1') cells[i].setAttribute('tabindex', '-1');
            }
        }

        var editRow = rowEditing(cell) ? cell.parentElement : null;
        if (editRow && editRow !== s.rowEdit) {
            s.rowEdit = editRow;
            if (holder === grid && (lostFocus() || editRow.contains(document.activeElement))) {
                var first = editRow.querySelector('.cell-editor:not(:disabled)');
                if (first && first !== document.activeElement) first.focus();
            }
        } else if (!editRow) {
            // The editor that had the focus is hidden or gone with the mode.
            var a = document.activeElement;
            if (s.rowEdit && holder === grid && (lostFocus() || (s.rowEdit.contains(a) && a.classList.contains('cell-editor'))))
                cell.focus({ preventScroll: true });
            s.rowEdit = null;
        }
    }

    /* A grid in a closed panel, dialog, tab or section gets its tab stop when it is first shown. */
    var unseen = new ResizeObserver(function (entries) {
        entries.forEach(function (e) {
            if (!e.target.getClientRects().length) return;
            unseen.unobserve(e.target);
            refresh(e.target);
        });
    });

    /* The first tab stop: a cell the app marked `tabindex="0"`, else the first cell of
       the first body row, else of the first row. */
    function firstStop(grid, rows) {
        var marked = grid.querySelectorAll('td[tabindex="0"], th[tabindex="0"]');
        for (var i = 0; i < marked.length; i++) if (gridOf(marked[i]) === grid) return marked[i];
        for (var r = 0; r < rows.length; r++) if (rows[r].parentElement === grid.tBodies[0]) return rows[r].cells[0];
        return rows[0].cells[0];
    }

    /* ── Range selection ───────────────────────────────────────────────────── */

    function multi(grid) { return grid.getAttribute('aria-multiselectable') === 'true'; }

    function pick(grid, from, to) {
        var s = stateOf(grid);
        var rows = rowsOf(grid);
        var picked = [];
        if (from && to) {
            var r0 = rows.indexOf(from.parentElement), r1 = rows.indexOf(to.parentElement);
            var c0 = colOf(from), c1 = colOf(to);
            var top = Math.min(r0, r1), bottom = Math.max(r0, r1);
            var left = Math.min(c0, c1), right = Math.max(c0 + (from.colSpan || 1), c1 + (to.colSpan || 1)) - 1;
            for (var r = top; r <= bottom; r++) {
                var cells = rows[r].cells;
                for (var i = 0; i < cells.length; i++) {
                    var start = colOf(cells[i]), end = start + (cells[i].colSpan || 1) - 1;
                    if (end >= left && start <= right) picked.push(cells[i]);
                }
            }
        }
        for (var k = 0; k < s.picked.length; k++) {
            if (picked.indexOf(s.picked[k]) < 0 && s.picked[k].isConnected) s.picked[k].setAttribute('aria-selected', 'false');
        }
        for (var j = 0; j < picked.length; j++) {
            if (picked[j].getAttribute('aria-selected') !== 'true') picked[j].setAttribute('aria-selected', 'true');
        }
        s.picked = picked;
    }

    /* Where a range starts: the cell it was started from, while its row is still shown — one a
       filter has hidden, or a render removed, is no corner of anything — else `cell`. */
    function anchorFrom(grid, cell) {
        var s = stateOf(grid);
        if (!s.anchor || rowsOf(grid).indexOf(s.anchor.parentElement) < 0) s.anchor = cell;
        return s.anchor;
    }

    function clearPick(grid) {
        var s = stateOf(grid);
        s.anchor = null;
        if (s.picked.length) pick(grid, null, null);
    }

    /* ── Moving ─────────────────────────────────────────────────────────────── */

    function pageRows(grid, cell) {
        var y = scroller(cell, 'y');
        var height = y ? y.clientHeight * ui._.zoomOf(y) : window.innerHeight;
        var row = cell.parentElement.getBoundingClientRect().height || 1;
        var head = grid.tHead && y && getComputedStyle(grid.tHead).position === 'sticky' ? grid.tHead.getBoundingClientRect().height : 0;
        var foot = grid.tFoot && y && getComputedStyle(grid.tFoot).position === 'sticky' ? grid.tFoot.getBoundingClientRect().height : 0;
        return Math.max(1, Math.floor((height - head - foot) / row) - 1);
    }

    /* The cell a navigation key leads to from `cell`, or null for a key that is no move. */
    function target(e, grid, cell) {
        var s = stateOf(grid);
        var rows = rowsOf(grid);
        var row = cell.parentElement;
        var r = rows.indexOf(row);
        if (r < 0) return null;
        var cells = row.cells;
        var i = cell.cellIndex;
        var back = rtl(grid);
        var right = back ? -1 : 1;
        var primary = e.ctrlKey || e.metaKey;
        // Alt, Ctrl and Meta with an arrow or a page key are the browser's — Back and Forward
        // on a Mac, a tab switch — and move nothing here. Ctrl or Meta with Home or End is the
        // grid's own first and last cell; Alt with either is the browser's.
        if ((e.altKey || primary) && /^(Arrow|Page)/.test(e.key)) return null;
        if (e.altKey && (e.key === 'Home' || e.key === 'End')) return null;
        switch (e.key) {
            case 'ArrowRight': return { cell: cells[Math.max(0, Math.min(cells.length - 1, i + right))] };
            case 'ArrowLeft': return { cell: cells[Math.max(0, Math.min(cells.length - 1, i - right))] };
            case 'ArrowDown': return { cell: cellAt(rows[Math.min(rows.length - 1, r + 1)], s.want), keepWant: true };
            case 'ArrowUp': return { cell: cellAt(rows[Math.max(0, r - 1)], s.want), keepWant: true };
            case 'Home': return primary ? { cell: rows[0].cells[0] } : { cell: cells[0] };
            case 'End':
                if (primary) { var last = rows[rows.length - 1]; return { cell: last.cells[last.cells.length - 1] }; }
                return { cell: cells[cells.length - 1] };
            case 'PageDown': return { cell: cellAt(rows[Math.min(rows.length - 1, r + pageRows(grid, cell))], s.want), keepWant: true };
            case 'PageUp': return { cell: cellAt(rows[Math.max(0, r - pageRows(grid, cell))], s.want), keepWant: true };
        }
        return null;
    }

    function move(e, grid, cell) {
        var to = target(e, grid, cell);
        if (!to || !to.cell) return false;
        // An arrow or page key at the edge of the grid goes nowhere, and is left to the page,
        // which may scroll with it.
        if (to.cell === cell && /^(Arrow|Page)/.test(e.key)) return false;
        e.preventDefault();
        if (e.shiftKey && multi(grid)) {
            var anchor = anchorFrom(grid, cell);
            go(grid, to.cell, to.keepWant);
            pick(grid, anchor, to.cell);
        } else {
            clearPick(grid);
            go(grid, to.cell, to.keepWant);
        }
        return true;
    }

    /* ── Editing ────────────────────────────────────────────────────────────── */

    function begin(grid, cell, caretAtEnd) {
        var editor = editorOf(cell);
        // A disabled editor takes no focus, so there would be nothing to end the edit with.
        if (!editor || editor.matches(':disabled')) return false;
        activate(grid, cell);
        editing.set(cell, { value: 'value' in editor ? editor.value : null, ending: false });
        cell.setAttribute('data-editing', '');
        editor.focus();
        try {
            if (caretAtEnd && editor.setSelectionRange) editor.setSelectionRange(editor.value.length, editor.value.length);
            else if (editor.select) editor.select();
        } catch (err) { /* a number or a date field has no text selection */ }
        return true;
    }

    /* Back on the cell. The editor's blur is what commits; a cancel puts its value back
       first, so the blur has nothing to send. */
    function end(grid, cell, commit) {
        var edit = editing.get(cell);
        var editor = editorOf(cell);
        if (edit) edit.ending = true;
        if (!commit && edit && editor && edit.value !== null && editor.value !== edit.value) {
            editor.value = edit.value;
            editor.dispatchEvent(new Event('input', { bubbles: true }));
        }
        if (grid && cell.isConnected) {
            activate(grid, cell, true);
            cell.focus();
        }
        cell.removeAttribute('data-editing');
        editing.delete(cell);
    }

    /* The next or previous cell in reading order, across rows. */
    function step(grid, cell, back) {
        var rows = rowsOf(grid);
        var row = cell.parentElement;
        var r = rows.indexOf(row);
        var i = cell.cellIndex + (back ? -1 : 1);
        if (i >= 0 && i < row.cells.length) return row.cells[i];
        var next = rows[r + (back ? -1 : 1)];
        if (!next) return null;
        return back ? next.cells[next.cells.length - 1] : next.cells[0];
    }

    function inEditor(e, grid, cell) {
        if (e.key === 'Escape') {
            e.preventDefault();
            end(grid, cell, false);
            return;
        }
        if (e.key === 'Enter' && (e.target.tagName !== 'TEXTAREA' || e.ctrlKey || e.metaKey)) {
            e.preventDefault();
            end(grid, cell, true);
            return;
        }
        if (e.key === 'Tab' && !e.altKey && !e.ctrlKey && !e.metaKey) {
            var next = step(grid, cell, e.shiftKey);
            if (!next) return;
            e.preventDefault();
            end(grid, cell, true);
            if (!begin(grid, next, false)) go(grid, next);
        }
    }

    function inEditingRow(e, cell) {
        var row = cell.parentElement;
        var button = null;
        if (e.key === 'Escape') button = row.querySelector('[data-row-cancel]');
        else if (e.key === 'Enter' && e.target.classList.contains('cell-editor') && e.target.tagName !== 'TEXTAREA') button = row.querySelector('[data-row-save]');
        if (!button || button.disabled) return;
        e.preventDefault();
        button.click();
    }

    /* ── Tree grid ──────────────────────────────────────────────────────────── */

    var loading = [];           // rows opened with data-tree-lazy, waiting for their children

    function isTree(grid) { return grid.getAttribute('role') === 'treegrid'; }

    function levelOf(row) {
        var n = parseInt(row.getAttribute('aria-level'), 10);
        return n > 0 ? n : 1;
    }

    /* Every body row, shown or not, in order. */
    function bodyRows(grid) {
        var out = [];
        for (var b = 0; grid.tBodies && b < grid.tBodies.length; b++) {
            var rows = grid.tBodies[b].rows;
            for (var i = 0; i < rows.length; i++) if (rows[i].cells.length) out.push(rows[i]);
        }
        return out;
    }

    /* The cell that holds the row's `.tree-toggle`, else its first. */
    function treeCell(row) {
        var toggle = row.querySelector('.tree-toggle');
        var cell = toggle ? toggle.closest('td, th') : null;
        return cell && cell.parentElement === row ? cell : row.cells[0] || null;
    }

    function expandable(row) { return row.hasAttribute('aria-expanded'); }
    function expanded(row) { return row.getAttribute('aria-expanded') === 'true'; }

    function valueOf(row) {
        if (row.hasAttribute('data-value')) return row.getAttribute('data-value');
        var cell = treeCell(row);
        return cell ? cell.textContent.trim() : '';
    }

    /* The rows under `row`: those after it deeper than it, up to the next that is not. */
    function under(grid, row) {
        var rows = bodyRows(grid), at = rows.indexOf(row), level = levelOf(row), out = [];
        for (var i = at + 1; at >= 0 && i < rows.length && levelOf(rows[i]) > level; i++) out.push(rows[i]);
        return out;
    }

    function parentRow(grid, row) {
        var rows = bodyRows(grid), level = levelOf(row);
        for (var i = rows.indexOf(row) - 1; i >= 0; i--) if (levelOf(rows[i]) < level) return rows[i];
        return null;
    }

    /* A row is shown while every branch above it is open. The script owns `hidden` on a
       tree grid's body rows: it writes it on the rows under a closed branch and takes it
       off the rest, so markup that renders them hidden for the first paint and markup
       that does not end the same. */
    function showBranches(grid) {
        var open = [];      // the branches above the row: { level, open }
        var rows = bodyRows(grid);
        for (var i = 0; i < rows.length; i++) {
            var row = rows[i], level = levelOf(row);
            while (open.length && open[open.length - 1].level >= level) open.pop();
            var shown = open.every(function (o) { return o.open; });
            if (row.hidden === shown) row.hidden = !shown;
            open.push({ level: level, open: expanded(row) });
        }
    }

    /* A branch's children have landed, or the app says there are none. */
    function settleLoading() {
        loading = loading.filter(function (item) {
            var row = item.row;
            if (!row.isConnected) return false;
            if (row.hasAttribute('data-tree-lazy') && !under(item.grid, row).length) return true;
            row.removeAttribute('aria-busy');
            return false;
        });
    }

    function setOpen(grid, row, open) {
        if (!expandable(row) || expanded(row) === open) return false;
        // Closing the branch the focus is in hands the focus to the branch.
        if (!open && under(grid, row).some(function (r) { return r.contains(document.activeElement); })) go(grid, treeCell(row));
        row.setAttribute('aria-expanded', String(open));
        var lazy = open && row.hasAttribute('data-tree-lazy');
        if (lazy && row.getAttribute('aria-busy') !== 'true') {
            row.setAttribute('aria-busy', 'true');
            loading.push({ grid: grid, row: row });
        }
        showBranches(grid);
        row.dispatchEvent(new CustomEvent(open ? 'sedna-tree-expand' : 'sedna-tree-collapse', {
            bubbles: true, composed: true, detail: { item: valueOf(row), lazy: lazy }
        }));
        return true;
    }

    /* → and ← on a row's tree cell, mirrored in RTL: forward opens a closed branch, back
       closes an open one or goes to the row's parent. Every other move is the grid's. */
    core.keys.push(function (e, grid, cell) {
        if (!isTree(grid) || e.target !== cell || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return false;
        var row = cell.parentElement;
        if (!row.parentElement || row.parentElement.tagName !== 'TBODY' || treeCell(row) !== cell) return false;
        var forward = rtl(grid) ? 'ArrowLeft' : 'ArrowRight';
        var back = rtl(grid) ? 'ArrowRight' : 'ArrowLeft';
        if (e.key === forward) {
            if (!expandable(row) || expanded(row)) return false;
            e.preventDefault();
            setOpen(grid, row, true);
            return true;
        }
        if (e.key === back) {
            if (expanded(row)) { e.preventDefault(); setOpen(grid, row, false); return true; }
            var parent = parentRow(grid, row);
            if (!parent) return false;
            e.preventDefault();
            clearPick(grid);
            go(grid, treeCell(parent));
            return true;
        }
        // Enter on a branch whose cell has nothing to edit or press opens or closes it.
        if (e.key === 'Enter' && expandable(row) && !editorOf(cell) && !controlsIn(cell).length) {
            e.preventDefault();
            setOpen(grid, row, !expanded(row));
            return true;
        }
        return false;
    });

    document.addEventListener('click', function (e) {
        var toggle = e.target instanceof Element ? e.target.closest('.tree-toggle') : null;
        var row = toggle && toggle.closest('tr');
        var grid = row && gridOf(row.cells[0] || row);
        if (!grid || !isTree(grid) || !expandable(row) || treeCell(row) !== toggle.closest('td, th')) return;
        setOpen(grid, row, !expanded(row));
    });

    /* ── Events ─────────────────────────────────────────────────────────────── */

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || !(e.target instanceof Element) || ui._.composing(e)) return;
        // While a header cell is carried from the keyboard, the arrows move it.
        if (ui.drag && ui.drag.active && ui.drag.active() !== null) return;
        var cell = cellOf(e.target);
        if (!cell) return;
        var grid = gridOf(cell);
        // An open menu, popover or list inside the cell has the keys.
        var layer = e.target.closest('[popover], [role="menu"], [role="listbox"], dialog');
        if (layer && cell.contains(layer)) return;
        // And so has the open list of a combo field or a search, whose focus stays in the field.
        if (e.key !== 'Tab' && e.target.matches('input[aria-expanded="true"]')) return;

        for (var k = 0; k < core.keys.length; k++) {
            if (core.keys[k](e, grid, cell)) return;
        }

        if (e.target !== cell) {
            var editor = editorOf(cell);
            // A key a field keeps but cannot use would scroll the grid's frame instead.
            if (keepsKeys(e.target) && ui._.keyIdle(e.target, e.key)) e.preventDefault();
            if (cell.hasAttribute('data-editing') && editor && editor.contains(e.target)) { inEditor(e, grid, cell); return; }
            if (rowEditing(cell)) { inEditingRow(e, cell); return; }
            if (e.key === 'Escape') { e.preventDefault(); go(grid, cell); return; }
            if (keepsKeys(e.target)) return;
            if (e.key === 'Enter' || e.key === ' ' || e.key === 'F2') return;
            move(e, grid, cell);
            return;
        }

        if (e.altKey) return;
        if (e.key === 'Enter' || e.key === 'F2') {
            if (begin(grid, cell, e.key === 'F2')) { e.preventDefault(); return; }
            var controls = controlsIn(cell);
            if (controls.length) { e.preventDefault(); controls[0].focus(); }
            return;
        }
        if (e.key === 'Escape') {
            if (stateOf(grid).picked.length) { e.preventDefault(); clearPick(grid); }
            return;
        }
        move(e, grid, cell);
    });

    document.addEventListener('focusin', function (e) {
        var cell = cellOf(e.target);
        if (!cell) { holder = null; return; }
        var grid = gridOf(cell);
        holder = grid;
        if (stateOf(grid).cell !== cell) activate(grid, cell);
    });

    /* An edit ends when focus leaves the cell — decided once it has landed, so a press
       on another cell, a click outside and a Tab all commit the same way. A window that
       lost focus to another keeps its edit. */
    document.addEventListener('focusout', function (e) {
        var cell = cellOf(e.target);
        if (!cell || !editing.has(cell)) return;
        Promise.resolve().then(function () {
            var edit = editing.get(cell);
            if (edit && !edit.ending && !cell.contains(document.activeElement) && document.hasFocus()) end(null, cell, true);
        });
    });

    document.addEventListener('mousedown', function (e) {
        if (!(e.target instanceof Element)) return;
        var cell = cellOf(e.target);
        if (!cell) { holder = null; return; }
        var grid = gridOf(cell);
        holder = grid;
        if (e.button !== 0) return;
        var s = stateOf(grid);
        if (e.shiftKey && multi(grid) && s.cell && s.cell !== cell) {
            e.preventDefault();
            var anchor = anchorFrom(grid, s.cell);
            // The cell the keyboard was on can be hidden as well; the pressed one is not.
            if (rowsOf(grid).indexOf(anchor.parentElement) < 0) anchor = s.anchor = cell;
            go(grid, cell);
            pick(grid, anchor, cell);
            return;
        }
        var control = e.target.closest(CONTROLS);
        if (control && control !== cell && cell.contains(control)) return;
        clearPick(grid);
        // Focusable before the press lands, so the press focuses it.
        activate(grid, cell);
    });

    document.addEventListener('dblclick', function (e) {
        var cell = e.target instanceof Element ? cellOf(e.target) : null;
        if (!cell || cell.hasAttribute('data-editing') || rowEditing(cell)) return;
        var grid = gridOf(cell);
        begin(grid, cell, true);
    });

    ui.grid = {
        /* The selected rectangle of a grid, as row numbers in `table.rows` and column
           numbers counting each cell's span — or null when nothing is selected. */
        range: function (grid) {
            grid = ui._.el(grid);
            var s = grid && state.get(grid);
            if (!s || !s.picked.length) return null;
            var top = Infinity, left = Infinity, bottom = -1, right = -1;
            for (var i = 0; i < s.picked.length; i++) {
                var c = s.picked[i];
                if (!c.isConnected) continue;
                var r = c.parentElement.rowIndex, col = colOf(c);
                top = Math.min(top, r); bottom = Math.max(bottom, r);
                left = Math.min(left, col); right = Math.max(right, col + (c.colSpan || 1) - 1);
            }
            return bottom < 0 ? null : { top: top, left: left, bottom: bottom, right: right };
        },
        /* The rows of a tree grid that are open, by `data-value` — else the text of their
           tree cell — in document order. */
        expanded: function (grid) {
            grid = ui._.el(grid);
            if (!grid) return [];
            return bodyRows(grid).filter(function (r) { return expandable(r) && expanded(r); }).map(valueOf);
        },
        /* Puts the tab stop, and the focus when the grid has it, back on a cell after a
           change this part did not see. Runs by itself after every render. */
        refresh: function (grid) {
            refresh(ui._.el(grid));
        }
    };

    /* Rows a render adds, removes or replaces, a row's `data-editing`, and a tree grid
       row's `aria-expanded` or `data-tree-lazy`, all arrive as mutations; the work waits
       for the frame, so a render of many rows is one pass. Only a page with a grid does
       any. */
    var scheduled = false;
    function later() {
        if (scheduled) return;
        scheduled = true;
        requestAnimationFrame(function () { scheduled = false; refresh(null); });
    }
    function watch() {
        refresh(null);
        new MutationObserver(function (records) {
            if (!document.querySelector(core.selector)) return;
            for (var i = 0; i < records.length; i++) {
                var r = records[i];
                if (r.type === 'childList' || r.target.tagName === 'TR') { later(); return; }
            }
        }).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-editing', 'data-tree-lazy', 'aria-expanded'] });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 22-group.js ──────────────────────────────────────────────── */
/* ── Groups that fold ────────────────────────────────────────────────────────
   A grouped list is flat: a `.sticky-group-head` and then its rows, then the next head,
   all siblings. Folding a group means hiding the rows up to the next head, which no
   selector can find — so this part does it.

     <li class="sticky-group-head" style="--group-head-index: 3">
       <button class="sticky-group-toggle" type="button" data-group-toggle aria-expanded="true">Later</button>
       <span class="sticky-group-count">12</span>
     </li>

   A click on the toggle flips its `aria-expanded`. Whatever the value — set by the click,
   or rendered by the app from the state it keeps — the rows of that group carry
   `data-group-hidden` while it is false, and 60-lists.css takes them out of the layout and
   the accessibility tree. `data-group-toggle="managed"` leaves the click to the app, which
   renders `aria-expanded` itself, as a managed tablist does; the rows still follow it.

   The rows are re-marked after any render that adds nodes, so a row the app renders into a
   folded group is folded too. Nothing but `data-group-hidden` is written, never `hidden`,
   which may be the app's own. */
(function (ui) {

    function rowsOf(head) {
        var rows = [];
        for (var el = head.nextElementSibling; el && !el.classList.contains('sticky-group-head'); el = el.nextElementSibling)
            rows.push(el);
        return rows;
    }

    // Marks the rows under a toggle's head, and returns the ones it hid.
    function apply(toggle) {
        var head = toggle.closest('.sticky-group-head');
        if (!head) return [];
        var folded = toggle.getAttribute('aria-expanded') === 'false';
        var rows = rowsOf(head);
        for (var i = 0; i < rows.length; i++) {
            if (folded) rows[i].setAttribute('data-group-hidden', '');
            else rows[i].removeAttribute('data-group-hidden');
        }
        return folded ? rows : [];
    }

    // Every group, and every row marked under a head that has gone since or folds no longer:
    // with nothing left to unfold it, it would stay hidden.
    function applyAll() {
        var toggles = document.querySelectorAll('[data-group-toggle]'), folded = new Set();
        for (var i = 0; i < toggles.length; i++) apply(toggles[i]).forEach(function (row) { folded.add(row); });
        var marked = document.querySelectorAll('[data-group-hidden]');
        for (var j = 0; j < marked.length; j++) if (!folded.has(marked[j])) marked[j].removeAttribute('data-group-hidden');
    }

    ui.groups = {
        /* Folds or unfolds the group a toggle heads, as a click would. */
        toggle: function (target) {
            var toggle = ui._.el(target);
            if (!toggle) return;
            toggle.setAttribute('aria-expanded', toggle.getAttribute('aria-expanded') === 'false' ? 'true' : 'false');
            apply(toggle);
        },
        /* Marks every group's rows from its toggle's aria-expanded, for a page that
           changed them some way this part did not see. */
        refresh: function () { applyAll(); }
    };

    document.addEventListener('click', function (e) {
        var toggle = e.target instanceof Element ? e.target.closest('[data-group-toggle]') : null;
        if (!toggle) return;
        if (toggle.getAttribute('data-group-toggle') === 'managed') return;
        ui.groups.toggle(toggle);
    });

    /* A managed toggle's aria-expanded changes by a render, and a new row can arrive in a
       folded group; both are a mutation. Only a page with a toggle or a hidden row on it does
       any work. */
    var scheduled = false;
    function later() {
        if (scheduled) return;
        scheduled = true;
        requestAnimationFrame(function () { scheduled = false; applyAll(); });
    }
    function watch() {
        new MutationObserver(function (records) {
            if (!document.querySelector('[data-group-toggle], [data-group-hidden]')) return;
            for (var i = 0; i < records.length; i++) {
                var r = records[i];
                if (r.type === 'childList' || (r.attributeName === 'aria-expanded' && r.target.hasAttribute('data-group-toggle'))) {
                    later();
                    return;
                }
            }
        }).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['aria-expanded'] });
        applyAll();
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 22-listbox.js ──────────────────────────────────────────────── */
/* ── Listbox, delegated ──────────────────────────────────────────────────────
   The keyboard and the selection behind a `.listbox`: an ARIA listbox the app writes as
   a box of `role="option"` rows, flat or in `role="group"`s.

     <div class="listbox" role="listbox" aria-multiselectable="true" aria-label="Notify groups" tabindex="0">
       <div role="option" aria-selected="true" data-value="fulfilment">Fulfilment</div>
       <div role="option" aria-selected="false" data-value="network">Network</div>
       <div role="option" aria-selected="false" aria-disabled="true">Finance</div>
     </div>

   `aria-selected` is chosen, `aria-disabled="true"` is passed over, `aria-multiselectable`
   allows several. `data-value` is what an event names a row by, else its text;
   `data-label` overrides the text typeahead reads.

   ONE TAB STOP, as a combo field has: the listbox takes the focus and the row the keyboard
   is on is named by `aria-activedescendant`. The script gives a row without an id one, marks
   the active row `data-active` for the paint, and starts on the first chosen row.

     ↓ ↑              next and previous row; in a listbox that takes one answer, it chooses it
     Home End         first and last row
     a letter         typeahead: the next row whose label starts with it
     Space            toggles the row in a multiselectable listbox
     Shift+↓ ↑        extends the choice from where it began
     Ctrl+A (⌘A)      chooses every row in a multiselectable listbox

   A click chooses the row and drops the others; Ctrl or ⌘ toggles it, Shift chooses from the
   row the last click or key began on. That is what a native list box does and what a staging
   choice wants.

   THE SCRIPT HOLDS THE STATE, AND SAYS SO. It writes `aria-selected`, `aria-activedescendant`
   and `data-active` on the app's elements — attributes a render leaves alone while the app's
   own value for them does not change — and after each change dispatches on the listbox, both
   bubbling:

     change                      a plain Event, so an app's `@onchange` sees it
     sedna-listbox-select        { values }           every value chosen, in document order (the target is the listbox)

   A listbox is not a form control: it posts nothing. An app that submits a choice reads
   `values` or the rows' `aria-selected`, or uses a `<select multiple>`, which a form posts.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var typed = new WeakMap();
    var anchors = new WeakMap();

    /* Only a `.listbox`: a combo field's list is also `role="listbox"`, and the combo's script owns it. */
    function listboxOf(el) { return el && el.closest ? el.closest('.listbox[role="listbox"]') : null; }
    function multi(box) { return box.getAttribute('aria-multiselectable') === 'true'; }
    function disabled(box) { return box.getAttribute('aria-disabled') === 'true'; }

    function optionsOf(box) {
        return Array.from(box.querySelectorAll('[role="option"]')).filter(function (o) { return listboxOf(o) === box; });
    }
    function reachable(box) {
        return optionsOf(box).filter(function (o) { return o.getAttribute('aria-disabled') !== 'true'; });
    }
    function isOn(o) { return o.getAttribute('aria-selected') === 'true'; }
    function valueOf(o) {
        var v = o.getAttribute('data-value');
        return v !== null ? v : (o.textContent || '').trim();
    }
    function labelOf(o) {
        var l = o.getAttribute('data-label');
        return (l !== null ? l : o.textContent || '').trim().toLowerCase();
    }

    function setOn(o, on) {
        var was = isOn(o);
        o.setAttribute('aria-selected', on ? 'true' : 'false');
        return was !== on;
    }

    function activeOf(box) {
        var id = box.getAttribute('aria-activedescendant');
        if (!id) return null;
        var el = document.getElementById(id);
        return el && listboxOf(el) === box ? el : null;
    }

    function activate(box, o) {
        var all = optionsOf(box);
        for (var i = 0; i < all.length; i++) if (all[i] !== o) all[i].removeAttribute('data-active');
        if (!o) { box.removeAttribute('aria-activedescendant'); return; }
        o.setAttribute('data-active', '');
        box.setAttribute('aria-activedescendant', ui._.idOf(o, 'sedna-listbox-option-'));
        if (o.scrollIntoView) o.scrollIntoView({ block: 'nearest' });
    }

    function announce(box) {
        var values = optionsOf(box).filter(isOn).map(valueOf);
        box.dispatchEvent(new Event('change', { bubbles: true, composed: true }));
        box.dispatchEvent(new CustomEvent('sedna-listbox-select', { bubbles: true, composed: true, detail: { values: values } }));
    }

    /* Chooses exactly `chosen` (an array of rows) and says so if that changed anything. */
    function choose(box, chosen) {
        var changed = false;
        optionsOf(box).forEach(function (o) {
            var on = chosen.indexOf(o) >= 0 && o.getAttribute('aria-disabled') !== 'true';
            if (setOn(o, on)) changed = true;
        });
        if (changed) announce(box);
    }

    function rangeBetween(box, a, b) {
        var all = reachable(box);
        var i = all.indexOf(a), j = all.indexOf(b);
        if (i < 0 || j < 0) return b ? [b] : [];
        return all.slice(Math.min(i, j), Math.max(i, j) + 1);
    }

    function anchorOf(box) { return anchors.get(box) || activeOf(box); }
    function setAnchor(box, o) { anchors.set(box, o); }

    /* A move of the keyboard to `target`: in a single-answer listbox it chooses it; with Shift in a
       multiselectable one it extends from the anchor; otherwise it only moves. */
    function moveTo(box, target, extend) {
        if (!target) return;
        activate(box, target);
        if (!multi(box)) { setAnchor(box, target); choose(box, [target]); }
        else if (extend) choose(box, rangeBetween(box, anchorOf(box), target));
        else setAnchor(box, target);
    }

    function step(box, from, by) {
        var all = reachable(box);
        if (!all.length) return null;
        var i = all.indexOf(from);
        if (i < 0) return by > 0 ? all[0] : all[all.length - 1];
        return all[Math.min(all.length - 1, Math.max(0, i + by))];
    }

    function startOf(box) {
        var all = reachable(box);
        for (var i = 0; i < all.length; i++) if (isOn(all[i])) return all[i];
        return all[0] || null;
    }

    document.addEventListener('focusin', function (e) {
        var box = e.target && e.target.matches && e.target.matches('.listbox[role="listbox"]') ? e.target : null;
        if (!box || disabled(box) || activeOf(box)) return;
        var o = startOf(box);
        if (o) { activate(box, o); setAnchor(box, o); }
    });

    document.addEventListener('mousedown', function (e) {
        var o = e.target.closest ? e.target.closest('[role="option"]') : null;
        var box = listboxOf(o);
        if (!o || !box || disabled(box)) return;
        // Focus is the listbox's own, and a drag across rows must not select text.
        if (box.getAttribute('tabindex') !== null && document.activeElement !== box) box.focus({ preventScroll: true });
        if (e.shiftKey) e.preventDefault();
    });

    document.addEventListener('click', function (e) {
        var o = e.target.closest ? e.target.closest('[role="option"]') : null;
        var box = listboxOf(o);
        if (!o || !box || disabled(box) || o.getAttribute('aria-disabled') === 'true') return;

        activate(box, o);
        if (multi(box) && (e.ctrlKey || e.metaKey)) {
            setOn(o, !isOn(o));
            setAnchor(box, o);
            announce(box);
        } else if (multi(box) && e.shiftKey) {
            choose(box, rangeBetween(box, anchorOf(box), o));
        } else {
            setAnchor(box, o);
            choose(box, [o]);
        }
    });

    document.addEventListener('keydown', function (e) {
        var box = e.target && e.target.matches && e.target.matches('.listbox[role="listbox"]') ? e.target : null;
        if (!box || disabled(box) || e.altKey) return;

        var from = activeOf(box) || startOf(box);
        var key = e.key;
        var handled = true;
        // Ctrl or Meta with a moving key is the browser's, and the selecting letter below is the list's.
        if ((e.ctrlKey || e.metaKey) && key !== 'a' && key !== 'A') return;

        if (key === 'ArrowDown') moveTo(box, step(box, from, 1), e.shiftKey);
        else if (key === 'ArrowUp') moveTo(box, step(box, from, -1), e.shiftKey);
        else if (key === 'Home') moveTo(box, reachable(box)[0], e.shiftKey);
        else if (key === 'End') { var all = reachable(box); moveTo(box, all[all.length - 1], e.shiftKey); }
        else if ((key === ' ' || key === 'Enter') && from) {
            if (multi(box)) { setOn(from, !isOn(from)); setAnchor(box, from); announce(box); }
            else choose(box, [from]);
        }
        else if ((e.ctrlKey || e.metaKey) && (key === 'a' || key === 'A') && multi(box)) choose(box, reachable(box));
        else if (key.length === 1 && !e.ctrlKey && !e.metaKey) {
            if (!typed.has(box)) typed.set(box, {});
            var hit = ui._.typeahead(typed.get(box), key, reachable(box), activeOf(box), labelOf);
            if (hit) moveTo(box, hit, false);
            else handled = false;
        }
        else handled = false;

        if (handled) e.preventDefault();
    });

    ui.listbox = {
        /* The values chosen in a listbox — an element or its id — in document order: what
           `sedna-listbox-select` carries, for a caller that was not listening. */
        values: function (target) {
            var box = ui._.el(target);
            return box ? optionsOf(box).filter(isOn).map(valueOf) : [];
        }
    };

})(window.sednaUi);

/* ── 22-menu.js ──────────────────────────────────────────────── */
/* ── Menus, delegated ────────────────────────────────────────────────────────
   Opt-in wiring for the .menu panel, so a plain HTML page (or a Razor page that
   would rather not hold the state) gets a working dropdown:

     <div class="menu-anchor">
       <button data-menu-toggle aria-expanded="false">Actions</button>
       <div class="menu" hidden>…</div>
     </div>

   The `hidden` attribute is the closed state, not a class: a panel that is
   `hidden` is out of the accessibility tree and out of the tab order, which a
   `display:none` class also achieves but an `opacity:0` one does not.

   Delegated from document, so a menu rendered by a later Blazor render works with
   nothing re-bound. A `.user-widget` takes the place of the `.menu-anchor` for the
   header's user menu: its `.user-trigger` carries `data-menu-toggle`. An app that holds
   the state of its menu itself, to have it open with scripting blocked, leaves the
   attribute off, and nothing here touches that menu.

   An open panel is raised into the top layer, so a panel it sits in — a popover, a drawer,
   a card that scrolls — cannot clip it or move it, whatever that panel's overflow,
   transform or containment. See `raise` below.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // What holds a toggle and its panel.
    var HOLDER = '.menu-anchor, .user-widget';

    function panelOf(toggle) {
        var anchor = toggle.closest(HOLDER);
        return anchor ? anchor.querySelector('.menu') : null;
    }

    /* ── The top layer ─────────────────────────────────────────────────────
       A dropdown and a submenu are `position: fixed` and placed against their trigger, which
       an ancestor can still defeat: a `transform`, `filter` or `contain` makes it the
       containing block of everything fixed inside it, and its `overflow` then clips the
       panel — an inbox's submenu was cut at the inbox's edge. Nothing in the top layer can
       be clipped by what it sits in, so an open panel is put there: the script gives it
       `popover="manual"` and shows it, and the panel keeps the place CSS gave it, because
       the platform's own popover styles are undone for it (58-menu.css, `data-menu-raised`).
       `manual` leaves dismissing to this part, as before: a click outside, Escape and Tab
       close it here, and the platform's light dismiss never runs.

       A panel that is drawn in the flow — the sheet on a phone — is left where it is: the
       top layer would take it out of the flow it is drawn in. So is the user widget's: it is
       placed against the widget and not against an anchor, and nothing in a header clips it. */
    function raise(panel, open) {
        if (!panel) return;
        try {
            if (!open) {
                if (panel.hasAttribute('data-menu-raised') && panel.matches(':popover-open')) panel.hidePopover();
                return;
            }
            if (panel.hasAttribute('popover') && !panel.hasAttribute('data-menu-raised')) return;   // a menu at the pointer
            if (!panel.hasAttribute('data-menu-raised')) {
                if (getComputedStyle(panel).position === 'static') return;
                panel.setAttribute('data-menu-raised', '');
                panel.setAttribute('popover', 'manual');
            }
            if (getComputedStyle(panel).position === 'static') return;
            if (!panel.matches(':popover-open')) panel.showPopover();
        } catch (err) { /* the panel stays where it is */ }
    }

    function lower(panel) {
        var subs = panel.querySelectorAll('.menu-sub[data-menu-raised]');
        for (var i = 0; i < subs.length; i++) raise(subs[i], false);
        raise(panel, false);
        resetSubs(panel);
    }

    /* A closed menu forgets what held its submenus open. An item picked in a raised submenu hides
       it under the pointer, so no pointerout reaches the anchor to say the pointer has left: it
       would keep `data-hover` and the delay, and show the submenu open when the menu is opened again. */
    function resetSubs(panel) {
        var anchors = panel.querySelectorAll('.menu-sub-anchor');
        for (var i = 0; i < anchors.length; i++) {
            settle(anchors[i]);
            anchors[i].removeAttribute('data-hover');
            anchors[i].removeAttribute('data-open');
            anchors[i].removeAttribute('data-closed');
            syncSub(anchors[i]);
        }
        panel.removeAttribute('data-sub-waiting');
    }

    var watching = new WeakMap();   // an open menu -> stops watching for its toggle leaving

    function setOpen(toggle, panel, open) {
        if (watching.has(panel)) { watching.get(panel)(); watching.delete(panel); }
        if (!open) lower(panel);
        panel.hidden = !open;
        toggle.setAttribute('aria-expanded', String(open));
        if (open && !toggle.closest('.fab-dial') && !panel.matches('.user-widget > .menu')) raise(panel, true);
        if (open) startFilter(panel);
        // A render that removes the toggle of an open menu leaves the panel pointing at
        // nothing; it closes, as a hint does when its trigger goes.
        if (open && ui._.layer) {
            var toggleStays = ui._.layer.whenGone(toggle, function () { if (panel.isConnected) { lower(panel); panel.hidden = true; } });
            // And one that removes or replaces the open panel leaves a toggle that says it is open.
            var panelStays = ui._.layer.whenGone(panel, function () { toggle.setAttribute('aria-expanded', 'false'); });
            watching.set(panel, function () { toggleStays(); panelStays(); });
        }
    }

    function closeAll(except) {
        var toggles = document.querySelectorAll('[data-menu-toggle][aria-expanded="true"]');
        for (var i = 0; i < toggles.length; i++) {
            if (toggles[i] === except) continue;
            var panel = panelOf(toggles[i]);
            if (panel) setOpen(toggles[i], panel, false);
        }
    }

    /* On a phone a dropdown is a bottom sheet (58-menu.css), and the page above it is
       the panel's own ::before: a press there is on the panel element and outside its box,
       which is a press outside the menu. */
    function outside(panel, e) {
        var r = panel.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    }

    ui.menu = {
        // Closes every open menu. An app calls this after navigating, so a menu does
        // not survive into a back-navigation from the browser cache.
        closeAll: function () { closeAll(null); }
    };

    document.addEventListener('click', function (e) {
        var toggle = e.target.closest('[data-menu-toggle]');

        if (toggle) {
            var panel = panelOf(toggle);
            if (!panel) return;
            e.preventDefault();
            var open = toggle.getAttribute('aria-expanded') === 'true';
            // Only one menu open at a time: two panels overlapping is never wanted,
            // and the second one silently covers the first.
            closeAll(toggle);
            setOpen(toggle, panel, !open);
            return;
        }

        // A click inside a panel that is not on an item leaves it open; a click on
        // an item closes it, because the item did something.
        var item = e.target.closest('.menu-item');
        if (item && item.hasAttribute('data-menu-sub')) return;
        if (item) {
            var home = item.closest(HOLDER);
            var back = home ? home.querySelector('[data-menu-toggle]') : null;
            closeAll(null);
            // The panel the focus was in is hidden; it goes back to the control that opened it,
            // as it does on Escape and as a menu at the pointer does natively.
            if (back) setTimeout(function () {
                var at = document.activeElement;
                if (!at || at === document.body || !at.isConnected || at.closest('[hidden]')) {
                    back.focus({ preventScroll: true });
                }
            }, 0);
            return;
        }
        var menu = e.target.closest('.menu');
        if (menu && !(e.target === menu && outside(menu, e))) return;

        closeAll(null);
    });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || ui._.composing(e)) return;
        var sub = e.target instanceof Element ? e.target.closest('.menu-sub') : null;
        var opener = sub && sub.parentElement ? sub.parentElement.querySelector(':scope > [data-menu-sub]') : null;
        if (!opener) return;
        // Escape in a submenu closes that submenu and nothing above it: the press is taken
        // (defaultPrevented), and the handler for the dropdown below, like any other part, leaves a
        // taken Escape alone.
        e.preventDefault();
        closeSub(opener);
        opener.focus();
    });

    ui._.layer.onEscape(function (e) {
        var open = document.querySelector('[data-menu-toggle][aria-expanded="true"]');
        if (!open) return;
        // The Escape closed the menu, and nothing else: not a dialog or a drawer it is in.
        e.preventDefault();
        closeAll(null);
        // Focus goes back to the control that opened it. Without this, focus is left
        // on a node that has just been hidden and the next Tab starts from the top
        // of the document.
        open.focus();
    });

    /* ── Tab leaves a menu ─────────────────────────────────────────────────
       Each item is a Tab stop of its own, and the Tab or Shift+Tab that takes the focus out
       of an open menu closes it, as the WAI-ARIA menu pattern does: a dropdown, a menu at the
       pointer and a `.menu[popover]` a popovertarget button opened. The focus goes on where
       the key sent it — nothing is held back and nothing moved. A menu held by the app, with
       no `data-menu-toggle`, is the app's to close. */
    function outermost(el) {
        var menu = el.closest('.menu');
        for (var up = menu && menu.parentElement ? menu.parentElement.closest('.menu') : null; up;
            up = up.parentElement ? up.parentElement.closest('.menu') : null) menu = up;
        return menu;
    }

    function closeMenu(menu) {
        if (menu.hasAttribute('popover') && !menu.hasAttribute('data-menu-raised')) {
            if (menu.matches(':popover-open')) menu.hidePopover();
            return;
        }
        var anchor = menu.closest(HOLDER);
        var toggle = anchor ? anchor.querySelector('[data-menu-toggle]') : null;
        if (toggle && panelOf(toggle) === menu && toggle.getAttribute('aria-expanded') === 'true') setOpen(toggle, menu, false);
    }

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Tab' || e.defaultPrevented) return;
        var menu = e.target instanceof Element ? outermost(e.target) : null;
        if (!menu) return;
        // The focus moves as the key's own default action, which has run by the next task.
        setTimeout(function () {
            if (!menu.contains(document.activeElement)) closeMenu(menu);
        }, 0);
    });

    /* ── Moving through a menu with the keyboard ───────────────────────────
       Up and Down move between the items of the open menu that has the focus, Home and
       End, and the page keys, go to its ends; Right on a `[data-menu-sub]` item opens its submenu and enters
       it, Left in a submenu goes back to the item that opened it. Items that are
       disabled are passed over. */
    function items(menu) {
        return Array.prototype.filter.call(menu.querySelectorAll('.menu-item'), function (el) {
            return el.closest('.menu') === menu && !el.disabled && el.getAttribute('aria-disabled') !== 'true'
                && el.getClientRects().length > 0;
        });
    }

    function subOf(item) {
        var anchor = item.closest('.menu-sub-anchor');
        return anchor ? anchor.querySelector(':scope > .menu-sub') : null;
    }

    /* A submenu is open while the pointer or the focus is in its anchor, or the keyboard
       opened it, unless it was closed with the key and the focus has not left: CSS shows it,
       and this puts what is shown in the top layer and says so in aria-expanded. */
    function syncSub(anchor, inside) {
        var sub = anchor.querySelector(':scope > .menu-sub');
        if (!sub) return;
        // `inside`: an event on something in the anchor has just said the pointer or the focus is
        // there. :hover and :focus-within are not updated until after the event, and a submenu taken
        // out of the top layer on that stale answer is gone from under the pointer before its click.
        var open = inside || anchor.hasAttribute('data-open') || anchor.hasAttribute('data-hover') || anchor.matches(':hover, :focus-within');
        // Shut with the key, or waiting behind the row whose submenu is still held for the pointer.
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        var waiting = !!menu && menu.hasAttribute('data-sub-waiting') && !anchor.hasAttribute('data-closing') && !anchor.hasAttribute('data-open');
        // A menu that is closed holds no submenu open: WebKit reports the pointer leaving an item
        // some frames after the pick hid it, while :hover still names the anchor.
        var shut = !!menu && (menu.hasAttribute('hidden') || (menu.hasAttribute('popover') && !menu.matches(':popover-open')));
        open = open && !shut && !anchor.hasAttribute('data-closed') && !waiting;
        raise(sub, open);
        var opener = anchor.querySelector(':scope > [data-menu-sub]');
        if (opener) opener.setAttribute('aria-expanded', String(open));
    }

    function setSub(item, open) {
        var anchor = item.closest('.menu-sub-anchor');
        if (!anchor) return;
        if (open) { anchor.setAttribute('data-open', ''); anchor.removeAttribute('data-closed'); }
        else anchor.removeAttribute('data-open');
        syncSub(anchor);
    }

    /* Closed with the key while the focus is still on its item, which CSS would show again. */
    function closeSub(item) {
        var anchor = item.closest('.menu-sub-anchor');
        if (!anchor) return;
        anchor.setAttribute('data-closed', '');
        setSub(item, false);
    }

    /* Down and Up on the control that opens a menu — a dropdown's toggle, or the button of a
       `.menu[popover]` — open it if it is closed and enter it at its first or last item.
       Enter and Space stay as they are: they open it with the focus where it is. */
    document.addEventListener('keydown', function (e) {
        var first = e.key === 'ArrowDown' || e.key === 'Home' || e.key === 'PageUp';
        if ((!first && ['ArrowUp', 'End', 'PageDown'].indexOf(e.key) < 0) || e.defaultPrevented || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || ui._.composing(e)) return;
        // Safari gives a button that is clicked no focus: with nothing focused, the keys are the open menu's.
        var btn = e.target === document.body ? document.querySelector('[data-menu-toggle][aria-expanded="true"]') : e.target;
        if (!(btn instanceof Element) || !btn.matches('[data-menu-toggle], [popovertarget]')) return;
        var panel = btn.hasAttribute('data-menu-toggle') ? panelOf(btn) : document.getElementById(btn.getAttribute('popovertarget'));
        if (!panel || !panel.classList.contains('menu')) return;
        var shown = btn.hasAttribute('data-menu-toggle') ? btn.getAttribute('aria-expanded') === 'true' : panel.matches(':popover-open');
        // The other keys scroll the page while the menu is closed, and would close an open one by it.
        if (!shown && e.key.indexOf('Arrow') !== 0) return;
        e.preventDefault();
        if (!shown) btn.click();
        var list = items(panel);
        var to = first ? list[0] : list[list.length - 1];
        if (!filterOf(panel) && to) to.focus();
    });

    document.addEventListener('keydown', function (e) {
        // A chord with Alt, Ctrl or Meta is the browser's; the typeahead below says so too.
        if (e.altKey || e.ctrlKey || e.metaKey) return;
        var item = e.target instanceof Element ? e.target.closest('.menu-item') : null;
        var menu = item ? item.closest('.menu') : null;
        if (!menu) return;
        var list = items(menu), at = list.indexOf(item), next = null, filter = filterOf(menu);
        if (e.key === 'ArrowDown') next = list[(at + 1) % list.length];
        else if (e.key === 'ArrowUp' && at === 0 && filter) next = filter;
        else if (e.key === 'ArrowUp') next = list[(at - 1 + list.length) % list.length];
        else if (e.key === 'Home' || e.key === 'PageUp') next = list[0];
        else if (e.key === 'End' || e.key === 'PageDown') next = list[list.length - 1];
        else if (e.key === (getComputedStyle(menu).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight') && item.hasAttribute('data-menu-sub')) {
            var sub = subOf(item);
            if (sub) { setSub(item, true); next = items(sub)[0]; }
        } else if (e.key === (getComputedStyle(menu).direction === 'rtl' ? 'ArrowRight' : 'ArrowLeft') && menu.classList.contains('menu-sub')) {
            var opener = menu.parentElement && menu.parentElement.querySelector(':scope > [data-menu-sub]');
            if (opener) { closeSub(opener); next = opener; }
        } else if (e.key.length === 1 && e.key !== ' ') {
            // A letter goes to the next item whose label starts with it, as in a platform menu.
            if (!typed.has(menu)) typed.set(menu, {});
            next = ui._.typeahead(typed.get(menu), e.key, list, item, labelOf);
        }
        if (!next) return;
        e.preventDefault();
        next.focus();
    });

    var typed = new WeakMap();   // a menu -> the letters typed into it so far

    function labelOf(item) { return item.getAttribute('data-label') || item.textContent; }

    /* ── A menu that filters ───────────────────────────────────────────────
       An `<input data-menu-filter>` the app writes inside a `.menu` narrows its items as
       the reader types, ranked by the same matcher as the palette (ui._.score): an item
       that does not match is `hidden`, and so is a `.menu-label` or a `.menu-sep` with
       nothing left under it. The panel carries `data-menu-empty` while nothing matches,
       which shows the app's own `.menu-empty` row. The menu opens with the filter empty
       and focused; Down moves to the first item and Up from it comes back, Enter chooses
       the first item, and the arrows skip what is hidden. Submenus are not searched. */
    function filterOf(menu) {
        var f = menu.querySelector('[data-menu-filter]');
        return f && f.closest('.menu') === menu ? f : null;
    }

    function own(menu, el) { return el.closest('.menu') === menu; }

    function applyFilter(input) {
        var menu = input.closest('.menu');
        if (!menu) return;
        var query = input.value.trim(), shown = 0;
        var all = menu.querySelectorAll('.menu-item');
        for (var i = 0; i < all.length; i++) {
            if (!own(menu, all[i])) continue;
            var match = !query || ui._.score(query, String(labelOf(all[i]) || '').trim(), 0) >= 0;
            all[i].hidden = !match;
            if (match) shown++;
        }
        // A child that holds items — a submenu's anchor — goes with them, and a heading or
        // a rule goes with the items after it, up to the next one.
        var kids = menu.children, group = [], live = false;
        function close() {
            for (var g = 0; g < group.length; g++) {
                // A rule divides groups the filter has already mixed; a heading stays over what is left of its own.
                group[g].hidden = !!query && (group[g].classList.contains('menu-sep') || !live);
            }
            group = []; live = false;
        }
        for (var k = 0; k < kids.length; k++) {
            var kid = kids[k];
            if (kid.classList.contains('menu-label') || kid.classList.contains('menu-sep')) { close(); group.push(kid); continue; }
            if (kid.classList.contains('menu-item')) { if (!kid.hidden) live = true; continue; }
            var inner = Array.prototype.filter.call(kid.querySelectorAll('.menu-item'), function (el) { return own(menu, el); });
            if (!inner.length) continue;
            var visible = inner.some(function (el) { return !el.hidden; });
            kid.hidden = !visible;
            if (visible) live = true;
        }
        close();
        if (query && !shown) menu.setAttribute('data-menu-empty', ''); else menu.removeAttribute('data-menu-empty');
    }

    /* Opening starts from the whole list, with the reader typing. The value is cleared
       through an input event, so a Blazor binding on the filter hears it. */
    function startFilter(menu) {
        var filter = filterOf(menu);
        if (!filter) return false;
        if (filter.value) {
            filter.value = '';
            filter.dispatchEvent(new Event('input', { bubbles: true }));
        } else {
            applyFilter(filter);
        }
        filter.focus();
        return true;
    }

    document.addEventListener('input', function (e) {
        var filter = e.target instanceof Element && e.target.hasAttribute('data-menu-filter') ? e.target : null;
        if (filter) applyFilter(filter);
    });

    document.addEventListener('keydown', function (e) {
        var filter = e.target instanceof Element && e.target.hasAttribute('data-menu-filter') ? e.target : null;
        var menu = filter ? filter.closest('.menu') : null;
        if (!menu || ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey) return;
        var first = items(menu)[0];
        if (!first) return;
        if (e.key === 'ArrowDown') { e.preventDefault(); first.focus(); }
        else if (e.key === 'Enter') { e.preventDefault(); first.click(); }
    });

    /* A submenu says it is open while the pointer or the focus is in it. The CSS opens it
       on :hover and :focus-within; this keeps aria-expanded true to what is shown, and
       raises what is shown (above). */
    document.addEventListener('focusout', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (!anchor || anchor.contains(e.relatedTarget)) return;
        anchor.removeAttribute('data-closed');
        var opener = anchor.querySelector(':scope > [data-menu-sub]');
        if (opener) setSub(opener, false);
    });
    document.addEventListener('focusin', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (anchor) syncSub(anchor, true);
    });

    /* ── The pointer leaving a submenu's row ───────────────────────────────
       A pointer heading for an open submenu crosses the rows beside its own, and closing at
       once would take the submenu away before it arrives. When the pointer leaves, the submenu
       is held (`data-closing`) while the pointer stays inside the polygon of its own position
       at that moment and the four corners of the submenu: the way to it, and the width of it.
       The hold ends as soon as the pointer leaves the polygon, or rests for
       `--menu-sub-close-delay` without coming nearer to the submenu, and the row the pointer
       is on then opens its own submenu at once. While the hold lasts, a neighbouring row's
       submenu waits, so the one the pointer is heading for stays on top. 0s closes at once. */
    var held = null;   // { anchor, menu, hull, rect, near, timer, x, y } while a submenu is held for the pointer

    // A time in ms. The token is registered as a <time> (58-menu.css), so what is read is the
    // engine's resolved value — in seconds or milliseconds, whatever was written, a calc() included.
    function delayOf(anchor) {
        return ui._.msOf(getComputedStyle(anchor).getPropertyValue('--menu-sub-close-delay'), 0);
    }

    function settle(anchor) {
        if (held && held.anchor === anchor) { clearTimeout(held.timer); held = null; }
        anchor.removeAttribute('data-closing');
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        if (menu && !menu.querySelector('.menu-sub-anchor[data-closing]')) menu.removeAttribute('data-sub-waiting');
    }

    // The convex hull of points, counter-clockwise (monotone chain).
    function hullOf(points) {
        var pts = points.slice().sort(function (a, b) { return a.x - b.x || a.y - b.y; });
        function cross(o, a, b) { return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x); }
        var lower = [], upper = [], k;
        for (k = 0; k < pts.length; k++) {
            while (lower.length >= 2 && cross(lower[lower.length - 2], lower[lower.length - 1], pts[k]) <= 0) lower.pop();
            lower.push(pts[k]);
        }
        for (k = pts.length - 1; k >= 0; k--) {
            while (upper.length >= 2 && cross(upper[upper.length - 2], upper[upper.length - 1], pts[k]) <= 0) upper.pop();
            upper.push(pts[k]);
        }
        lower.pop(); upper.pop();
        return lower.concat(upper);
    }

    function inside(hull, x, y) {
        if (hull.length < 3) return false;
        for (var i = 0; i < hull.length; i++) {
            var a = hull[i], b = hull[(i + 1) % hull.length];
            if ((b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x) < 0) return false;
        }
        return true;
    }

    // How far a point is from a rectangle: 0 inside it.
    function distance(r, x, y) {
        var dx = Math.max(r.left - x, 0, x - r.right), dy = Math.max(r.top - y, 0, y - r.bottom);
        return Math.sqrt(dx * dx + dy * dy);
    }

    /* The hold is over: the held row lets go, and the row the pointer is on opens its submenu. */
    function release(x, y) {
        var h = held;
        if (!h) return;
        settle(h.anchor);
        h.anchor.removeAttribute('data-hover');
        var under = document.elementFromPoint(x, y);
        var row = under ? under.closest('.menu-sub-anchor') : null;
        Array.prototype.forEach.call(h.menu.querySelectorAll(':scope > .menu-sub-anchor'), function (a) {
            if (a === row) a.setAttribute('data-hover', '');
            syncSub(a);
        });
    }

    function rest() {
        if (held) release(held.x, held.y);
    }

    document.addEventListener('pointermove', function (e) {
        if (!held || e.pointerType === 'touch') return;
        held.x = e.clientX;
        held.y = e.clientY;
        if (!inside(held.hull, e.clientX, e.clientY)) { release(e.clientX, e.clientY); return; }
        // Nearer to the submenu: the pointer is on its way, and the rest starts again.
        var d = distance(held.rect, e.clientX, e.clientY);
        if (d < held.near) {
            held.near = d;
            clearTimeout(held.timer);
            held.timer = setTimeout(rest, delayOf(held.anchor));
        }
    }, true);

    /* The pointer is the one thing that holds a submenu open without a key: `data-hover` on its
       anchor from the pointer arriving on the row or on the submenu until it leaves both. It is
       written from the pointer's own events and not left to :hover and :focus-within, which do not
       reach the anchor from inside a submenu in the top layer in Chromium: the press on an item
       there moved the focus, the anchor had neither, and the submenu was gone before the click. */
    document.addEventListener('pointerover', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (!anchor) return;
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        settle(anchor);   // back on a held row, or on its submenu: the hold is over
        anchor.removeAttribute('data-closed');
        // A neighbour's submenu is held for the pointer: this row opens when the hold ends.
        if (menu && menu.hasAttribute('data-sub-waiting')) { syncSub(anchor); return; }
        anchor.setAttribute('data-hover', '');
        syncSub(anchor, true);
    });
    document.addEventListener('pointerout', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (!anchor || anchor.contains(e.relatedTarget)) return;
        var wait = anchor.hasAttribute('data-open') || anchor.hasAttribute('data-closed') ? 0 : delayOf(anchor);
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        var sub = anchor.querySelector(':scope > .menu-sub');
        if (wait > 0 && menu && sub && e.pointerType !== 'touch' && anchor.hasAttribute('data-hover')) {
            if (held) release(e.clientX, e.clientY);
            var r = sub.getBoundingClientRect();
            var hull = hullOf([
                { x: e.clientX, y: e.clientY },
                { x: r.left, y: r.top }, { x: r.right, y: r.top }, { x: r.right, y: r.bottom }, { x: r.left, y: r.bottom }
            ]);
            anchor.setAttribute('data-closing', '');
            menu.setAttribute('data-sub-waiting', '');
            held = {
                anchor: anchor, menu: menu, hull: hull, rect: r, x: e.clientX, y: e.clientY,
                near: distance(r, e.clientX, e.clientY), timer: setTimeout(rest, wait)
            };
            return;
        }
        anchor.removeAttribute('data-hover');
        syncSub(anchor);
    });

    /* ── A menu at the pointer ─────────────────────────────────────────────
       `data-menu-context="<id>"` on any element opens the `.menu[popover]` of that id
       where the reader right-clicked it, or below the element for the ContextMenu key
       and Shift+F10, and moves the focus to its first item. The point is a 0×0 anchor
       nobody sees, so 58-menu.css places and flips the panel at the screen's edges with
       position-area, as it places a dropdown. The element the menu opened on carries
       `data-menu-context-target` while it is open, for the app to read.

       `openAt(panel, x, y, on)` is the same from the app's own code — for a menu the app
       decides to open, after checks of its own, which `data-menu-context` would skip. The
       panel and the element it is about are elements or ids, so C# can name them
       (ISednaUi.OpenMenuAtAsync), and it answers whether a menu opened. A scroll that
       moves the element it opened on closes it, and a menu opened at a bare point closes
       on any scroll outside it: the page has moved out from under it (22-anchored.js). */
    var point = null;
    var origins = new WeakMap();   // a menu opened at a point -> the element it is about, or null

    function pointAt(x, y) {
        if (!point) {
            point = document.createElement('span');
            point.setAttribute('aria-hidden', 'true');
            point.className = 'menu-point';
            document.body.appendChild(point);
        }
        // In the point's own pixels: its parent's zoom, as it has no box to measure one by.
        var z = ui._.zoomOf(point.parentElement);
        point.style.left = Math.round(x / z) + 'px';
        point.style.top = Math.round(y / z) + 'px';
        return point;
    }

    function openAt(panel, x, y, on) {
        panel = ui._.el(panel);
        on = ui._.el(on);
        if (!panel) return false;
        // Safari on macOS raises contextmenu on the press, and a long press on a touch screen
        // raises it with the finger still down; the release that follows would light-dismiss a
        // panel opened then. So while a pointer is down the menu opens on its release or
        // cancel — whoever asked for it, the contextmenu handler below or the app.
        if (down.size) {
            // The click that follows a finger's release would close it, or press what is under it.
            if (touching) { holdGuard.arm(); mute = true; }
            waiting.push(function () { show(panel, x, y, on); });
            return true;
        }
        // Asked for at the finger's release, before the click that follows it.
        if (released) {
            holdGuard.arm(RELEASE);
            mute = true;
            setTimeout(function () { show(panel, x, y, on); }, 0);
            return true;
        }
        show(panel, x, y, on);
        return true;
    }

    function show(panel, x, y, on) {
        pointAt(x, y);
        origins.set(panel, on);
        var was = document.querySelector('[data-menu-context-target]');
        if (was) was.removeAttribute('data-menu-context-target');
        if (on) on.setAttribute('data-menu-context-target', '');
        if (panel.matches(':popover-open')) panel.hidePopover();
        // Anchored to the point only while it is opened there: opened by its button, the
        // panel is placed against the button, the invoker.
        panel.setAttribute('data-menu-at-point', '');
        try { panel.showPopover(); } catch (err2) { panel.removeAttribute('data-menu-at-point'); return; }
        if (startFilter(panel)) return;
        var first = items(panel)[0];
        if (first) first.focus();
    }

    ui.menu.openAt = openAt;
    /* What a menu opened at a point is about: the element, null for a bare point, and
       undefined for a menu that was not opened at a point. Private, for 22-anchored.js. */
    ui._.menuOrigin = function (panel) { return origins.has(panel) ? origins.get(panel) : undefined; };

    var down = new Set();   // the pointers that are down
    var touching = false;   // the last press was a finger's
    var released = false;   // a finger has lifted and its click has not come yet
    var RELEASE = 500;      // ms that click may take
    var releaseTimer = 0;
    var mute = false;       // a menu was asked for in this press
    // A browser follows a tap with the mouse's press and click, and the press alone dismisses a menu
    // opened in between. Cancelling the touch's end is what stops them; the guard is for a click that
    // comes all the same. On the window, after every handler of the app's own.
    window.addEventListener('touchend', function (e) {
        if (mute && e.cancelable) e.preventDefault();
        mute = false;
    }, { passive: false });
    function settled() { clearTimeout(releaseTimer); released = false; }
    document.addEventListener('pointerdown', function (e) {
        down.add(e.pointerId);
        touching = e.pointerType === 'touch';
        mute = false;
        settled();
    }, true);
    var waiting = [];       // menus that open on the release
    function wake() {
        var list = waiting;
        waiting = [];
        if (list.length) setTimeout(function () { list.forEach(function (open) { open(); }); }, 0);
    }
    function lifted(e) { down.delete(e.pointerId); wake(); }
    document.addEventListener('pointerup', function (e) {
        if (e.pointerType === 'touch') { released = true; releaseTimer = setTimeout(settled, RELEASE); }
        lifted(e);
    }, true);
    document.addEventListener('pointercancel', lifted, true);
    // A button let go outside the window, or over another app, has no release here. The window
    // that loses the focus or is hidden has no pointer down in it any more.
    function away() { down.clear(); wake(); }
    window.addEventListener('blur', away);
    document.addEventListener('visibilitychange', function () { if (document.hidden) away(); });

    /* A secondary press selects the word under it before the contextmenu event, on macOS,
       so the text flashed selected and then the menu opened over it. The press is cancelled
       on an element that has a menu at the pointer, which is the only place the selection
       is the browser's own default for a gesture the app has taken over; a primary press
       there still selects, and so does a secondary press anywhere else. Ctrl+click is the
       secondary press on a Mac. */
    document.addEventListener('mousedown', function (e) {
        if (e.button !== 2 && !(e.button === 0 && e.ctrlKey)) return;
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        if (!on || !document.getElementById(on.getAttribute('data-menu-context'))) return;
        e.preventDefault();
    });

    /* A finger held on an element with a menu at the pointer opens it, after the hold the hover
       hints use (ui._.hold). Android raises `contextmenu` for a long press and iOS does not, so
       the hold is the one route for both; the `contextmenu` that follows it is only refused. The
       menu opens when the finger lifts (openAt), and the click that follows is taken. A finger
       that moves is scrolling. */
    var holding = null;   // { id, x, y, timer, fired } while a finger is down on such an element
    var holdGuard = ui._.clickGuard();

    function cancelHold() {
        if (holding && !holding.fired) clearTimeout(holding.timer);
        if (holding && !holding.fired) holding = null;
    }

    document.addEventListener('pointerdown', function (e) {
        holding = null;
        if (e.pointerType !== 'touch') return;
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        var panel = on ? document.getElementById(on.getAttribute('data-menu-context')) : null;
        if (!panel) return;
        var h = holding = { id: e.pointerId, x: e.clientX, y: e.clientY, fired: false };
        h.timer = setTimeout(function () {
            h.fired = true;
            holdGuard.arm();
            openAt(panel, h.x, h.y, on);
        }, ui._.hold);
    }, true);
    document.addEventListener('pointermove', function (e) {
        if (!holding || holding.fired || e.pointerId !== holding.id) return;
        if (Math.abs(e.clientX - holding.x) > 10 || Math.abs(e.clientY - holding.y) > 10) cancelHold();
    }, true);
    document.addEventListener('pointerup', cancelHold, true);
    document.addEventListener('pointercancel', cancelHold, true);
    document.addEventListener('click', function (e) {
        settled();
        if (!holdGuard.take()) return;
        e.preventDefault();
        e.stopPropagation();
    }, true);

    document.addEventListener('contextmenu', function (e) {
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        if (!on) return;
        if (holding && holding.fired) { e.preventDefault(); return; }
        var panel = document.getElementById(on.getAttribute('data-menu-context'));
        if (!panel) return;
        e.preventDefault();
        openAt(panel, e.clientX, e.clientY, on);
    });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'ContextMenu' && !(e.key === 'F10' && e.shiftKey)) return;
        if (ui._.composing(e)) return;
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        if (!on) return;
        var panel = document.getElementById(on.getAttribute('data-menu-context'));
        if (!panel) return;
        e.preventDefault();
        var r = on.getBoundingClientRect();
        openAt(panel, r.left, r.bottom, on);
    });

    document.addEventListener('toggle', function (e) {
        var panel = e.target;
        if (e.newState !== 'closed' || !panel || !panel.matches || !panel.matches('.menu[popover]:not([data-menu-raised])')) return;
        var on = origins.get(panel);
        origins.delete(panel);
        panel.removeAttribute('data-menu-at-point');
        resetSubs(panel);
        if (on && on.hasAttribute('data-menu-context-target')) on.removeAttribute('data-menu-context-target');
    }, true);

    /* An item chosen in a menu at the pointer closes it, as it closes a dropdown. */
    document.addEventListener('click', function (e) {
        var item = e.target instanceof Element ? e.target.closest('.menu-item') : null;
        if (!item || item.hasAttribute('data-menu-sub')) return;
        var panel = item.closest('.menu[popover]:not([data-menu-raised])');
        if (panel && panel.matches(':popover-open')) panel.hidePopover();
    });

})(window.sednaUi);

/* ── 22-name-edit.js ──────────────────────────────────────────────── */
/* ── A name edited where it stands ───────────────────────────────────────────
   Renaming a file, a folder, a branch of a tree: the app renders a field in the place of
   the name, in a table's row, a `.tree-row` or a `.file-tile`, for as long as it is edited.

     <span class="name-edit">
       <input class="form-input form-input--sm" data-name-edit="f-12" value="stock-check.xlsx" aria-label="Name">
     </span>

   The value of `data-name-edit` says what is renamed. The field takes the focus when it appears, with
   the name selected up to its ending: "stock-check" of "stock-check.xlsx", and all of a name that has none
   or of a folder, `data-name-edit-all`. On the field, bubbling:

     sedna-name-save     { item, value }   Enter, or leaving the field with a name that changed
     sedna-name-cancel   { item }          Escape, or leaving it with a name that did not

   The app saves the name and renders it in the place of the field, or keeps the field and says why under it:

     <span class="name-edit">
       <input … aria-invalid="true" aria-describedby="name-12">
       <span class="form-error" id="name-12">There is a file with this name.</span>
     </span>

   What was typed is the reader's. It is kept by item until the edit ends, so a render that
   draws the field again, or a virtualized list that takes the row out of the page and
   brings it back, has the text, the caret and the focus where they were. The field is
   filled with an `input` event, so a binding hears it.
   A link around the name is a `<span>` while it is edited: a field cannot stand in a link.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var FIELD = 'input[data-name-edit]';
    var edits = new Map();        // item → { value, from, start, end, sent, field, focused, over, home }
    var known = new WeakSet();

    function itemOf(field) { return field.getAttribute('data-name-edit'); }

    function send(field, name, detail) {
        field.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true, detail: detail }));
    }

    function stem(field) {
        var dot = field.hasAttribute('data-name-edit-all') ? -1 : field.value.lastIndexOf('.');
        return dot > 0 ? dot : field.value.length;
    }

    function keep(field) {
        var edit = edits.get(itemOf(field));
        if (!edit || edit.field !== field) return;
        edit.value = field.value;
        edit.start = field.selectionStart;
        edit.end = field.selectionEnd;
    }

    function begin(field) {
        known.add(field);
        var item = itemOf(field), edit = edits.get(item);
        if (!edit || edit.over) {
            edit = { value: field.value, from: field.value, start: 0, end: stem(field), sent: null, focused: true };
            edits.set(item, edit);
        } else if (field.value !== edit.value) {
            field.value = edit.value;
            field.dispatchEvent(new Event('input', { bubbles: true }));
        }
        edit.field = field;
        edit.home = field.closest('tr, [role="row"], [role="treeitem"]');
        if (!edit.focused) return;
        field.focus({ preventScroll: true });
        try { field.setSelectionRange(edit.start, edit.end); } catch (e) { /* a type with no selection */ }
    }

    function save(field) {
        var edit = edits.get(itemOf(field));
        if (!edit) return;
        keep(field);
        edit.sent = field.value;
        edit.over = true;
        send(field, 'sedna-name-save', { item: itemOf(field), value: field.value });
    }

    function cancel(field) {
        var edit = edits.get(itemOf(field));
        if (edit) edit.over = true;
        send(field, 'sedna-name-cancel', { item: itemOf(field) });
    }

    // Before the list's own keys: Enter opens a row, and Escape leaves a control for it.
    document.addEventListener('keydown', function (e) {
        var field = e.target;
        if (!(field instanceof Element) || !field.matches(FIELD) || ui._.composing(e)) return;
        if (e.key === 'Enter') {
            e.preventDefault();
            if (!e.repeat) save(field);
        } else if (e.key === 'Escape') {
            e.preventDefault();
            cancel(field);
        }
    }, true);

    document.addEventListener('input', function (e) {
        if (!(e.target instanceof Element) || !e.target.matches(FIELD)) return;
        var edit = edits.get(itemOf(e.target));
        // Typed on after a refusal: the edit goes on.
        if (edit) edit.over = false;
        keep(e.target);
    }, true);

    document.addEventListener('selectionchange', function () {
        var field = document.activeElement;
        if (field && field.matches(FIELD)) keep(field);
    });

    document.addEventListener('focusin', function (e) {
        if (!(e.target instanceof Element) || !e.target.matches(FIELD)) return;
        var edit = edits.get(itemOf(e.target));
        if (edit) edit.focused = true;
    });

    /* Leaving the field ends the edit. A field that is being taken out of the page was not left,
       and nor was one whose window lost the focus. */
    document.addEventListener('focusout', function (e) {
        var field = e.target;
        if (!(field instanceof Element) || !field.matches(FIELD)) return;
        var edit = edits.get(itemOf(field));
        setTimeout(function () {
            if (!edit || edit.over || !field.isConnected || !document.hasFocus() || document.activeElement === field) return;
            edit.focused = false;
            // A name the app has refused is not sent again.
            if (field.value === edit.sent) return;
            if (field.value === edit.from) cancel(field);
            else save(field);
        }, 0);
    });

    function refresh() {
        Array.from(document.querySelectorAll(FIELD)).forEach(function (field) { if (!known.has(field)) begin(field); });
        edits.forEach(function (edit, item) {
            if (!edit.over || edit.field.isConnected) return;
            edits.delete(item);
            // The name stands where the field was; the focus goes back to its row.
            var a = document.activeElement;
            if (edit.focused && (a === null || a === document.body) && edit.home && edit.home.isConnected && edit.home.hasAttribute('tabindex'))
                edit.home.focus({ preventScroll: true });
        });
    }

    var scheduled = false;
    function watch() {
        refresh();
        new MutationObserver(function () {
            if (scheduled || (!edits.size && !document.querySelector(FIELD))) return;
            scheduled = true;
            Promise.resolve().then(function () { scheduled = false; refresh(); });
        }).observe(document.documentElement, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 22-popover.js ──────────────────────────────────────────────── */
/* ── A popover opened from something that is not a button ───────────────────
   `popovertarget` makes its button the popover's implicit anchor, and only a
   <button> or an <input> can carry it. A count inside a link, an avatar, a chip or a
   table cell cannot be one, and `showPopover()` on its own gives the panel nothing to
   be placed against: it opens in the corner of the viewport.

     <a class="nav-link" href="/outbox">Outbox
       <span class="nav-count" data-popover="outbox-detail" tabindex="0">5</span></a>
     <div class="popover" id="outbox-detail" popover>…</div>

   `data-popover="<id>"` on any element opens and closes that popover from it, by click,
   Enter or Space, and anchors it there: the trigger is the panel's invoker
   (`showPopover({ source })`), and 65-popover.css places it exactly as it places one
   opened by a button. `sednaUi.popover.show(panel, trigger)` does the same from the
   app's own code. Nothing is measured and no coordinate is written. The click on a
   trigger inside a link is taken, so the link does not follow it.

   A trigger that is a button, a link or `role="button"` gets aria-expanded and aria-controls;
   it needs a role and a tabindex of the app's own when it is not focusable already, as any
   control does, and it writes `aria-expanded="false"` itself so it says so before it is first
   opened. A row, a cell or a hover-only trigger gets neither: `aria-expanded` is not allowed
   on a plain row, and a hover-only card is a glance.

   ONE PANEL, MANY TRIGGERS. Any number of triggers may name the same popover. Open at one
   and asked to open at another, it closes and opens again there — an anchored panel is
   placed as it is shown, so moving its anchor while it is open would leave it where it was.
   A trigger inside another open popover opens the panel as that popover's child, so the
   one it sits in stays open.

   FILLED PER TRIGGER — data-popover-for. A panel that carries `data-popover-for` holds the
   content of one trigger at a time, and its value names which: the trigger's id. Before
   such a panel opens at a trigger, a bubbling `sedna-popover-fill` is dispatched on the
   trigger, with `detail.trigger` (its id) and `detail.popover` (the panel's id). The app
   fills the panel and writes the trigger's id into `data-popover-for`, and the panel opens
   when it reads that id — at once when it already does. In Blazor that is the handler and
   one attribute, written in the same render as the content:

     <div class="popover" id="order-card" popover data-popover-for="@_cardFor">…</div>
     <tr id="@($"o-{o.Id}")" data-popover="order-card" data-popover-hover
         @onsedna-popover-fill="() => Fill(o)">…</tr>

   Nothing waits on .NET and nothing is called back: the render the app makes anyway is the
   answer. A request the reader has already left behind — the pointer gone, another
   trigger asked for — opens nothing when its answer comes. A trigger with no id cannot be
   named, and its panel opens as it is, with a warning in the console.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var triggers = new WeakMap();
    var pinned = new WeakSet();   // hover cards a click has pinned open

    function isOpen(panel) {
        return panel.matches(':popover-open');
    }

    /* Whether the trigger is a control that opens a panel and can say so: a button, a link or
       a role of button. A row or a cell that only carries `data-popover` is not allowed
       `aria-expanded`, and a hover-only trigger's own action is something else: the card is
       a glance there, not what the control opens. */
    function expandable(trigger) {
        if (trigger.getAttribute('data-popover-hover') === 'only') return false;
        return trigger.tagName === 'BUTTON' || (trigger.tagName === 'A' && trigger.hasAttribute('href'))
            || trigger.getAttribute('role') === 'button';
    }

    function show(panel, trigger) {
        if (!panel) return;
        var was = triggers.get(panel);
        if (trigger) {
            triggers.set(panel, trigger);
            if (panel.id && expandable(trigger)) trigger.setAttribute('aria-controls', panel.id);
        }
        // Open at another trigger: closed and opened again, which places it at this one.
        if (trigger && was && was !== trigger && isOpen(panel)) {
            if (was.hasAttribute('data-popover') && expandable(was)) was.setAttribute('aria-expanded', 'false');
            hide(panel);
        }
        // The trigger is the panel's invoker: the platform anchors the panel to it, and a
        // trigger inside another open popover makes that one its ancestor, which stays open.
        try {
            if (trigger) panel.showPopover({ source: trigger });
            else panel.showPopover();
        } catch (err) { /* already open, or not a popover */ }
    }

    function hide(panel) {
        if (panel && panel.matches(':popover-open')) panel.hidePopover();
    }

    // The panel and its trigger are elements or ids.
    ui.popover = {
        show: function (panel, trigger) { show(ui._.el(panel), ui._.el(trigger)); },
        hide: function (panel) { hide(ui._.el(panel)); },
        toggle: function (target, trigger) {
            var panel = ui._.el(target);
            if (!panel) return;
            if (isOpen(panel)) hide(panel); else show(panel, ui._.el(trigger));
        },
        /* The element a popover was opened from: the one show() was given, or its
           popovertarget button. 22-anchored.js closes a panel whose trigger scrolled. */
        triggerOf: function (target) {
            var panel = ui._.el(target);
            return panel ? triggers.get(panel) || ui._.targeting(panel) : null;
        }
    };

    function target(trigger) {
        var id = trigger.getAttribute('data-popover');
        return id ? document.getElementById(id) : null;
    }

    /* Opens a panel at a trigger the reader reached — by click, key, hover, focus or a long
       press — asking the app to fill it first when it carries `data-popover-for`. `pin` pins a
       hover card once it opens. One request is outstanding at a time: a newer one, or the
       reader leaving, drops the last. */
    var pending = null;   // { panel, trigger, observer } while the app fills a panel

    function cancelFill() {
        if (pending) pending.observer.disconnect();
        pending = null;
    }

    function request(panel, trigger, pin) {
        cancelFill();
        // A trigger inside the trigger the card is open at, such as a details button in a
        // hovered row, is already engaged: the card stays where it is, and a click only pins it.
        var at = triggers.get(panel);
        if (at && at !== trigger && at.contains(trigger) && isOpen(panel)) {
            if (pin) pinned.add(panel);
            return;
        }
        var go = function () {
            if (pin) pinned.add(panel);
            show(panel, trigger);
        };
        if (!panel.hasAttribute('data-popover-for')) { go(); return; }
        var name = trigger.id;
        if (!name) {
            console.warn('sednaUi.popover: a trigger of #' + panel.id + ' has no id, so data-popover-for cannot name it; the panel opens as it is.');
            go();
            return;
        }
        trigger.dispatchEvent(new CustomEvent('sedna-popover-fill', {
            bubbles: true,
            detail: { trigger: name, popover: panel.id || null }
        }));
        if (panel.getAttribute('data-popover-for') === name) { go(); return; }
        var p = pending = { panel: panel, trigger: trigger };
        p.observer = new MutationObserver(function () {
            if (pending !== p || panel.getAttribute('data-popover-for') !== name) return;
            cancelFill();
            if (trigger.isConnected) go();
        });
        p.observer.observe(panel, { attributes: true, attributeFilter: ['data-popover-for'] });
    }

    /* Whether a hover card would close something the reader opened. Showing an auto popover
       closes every other open one that is not its ancestor, so a card on hover or focus waits
       while another is open: a menu, a picker, a list in a popover, a card a click pinned.
       Not one it sits inside — it opens as that one's child — and not another hover card,
       which is only a glance and gives way. */
    function blocked(panel, trigger) {
        var open = document.querySelectorAll(':popover-open');
        for (var i = 0; i < open.length; i++) {
            var p = open[i];
            if (p === panel || p.contains(panel)) continue;
            if (p.contains(trigger)) continue;
            var kind = (p.getAttribute('popover') || '').toLowerCase();
            if (kind !== '' && kind !== 'auto') continue;
            var t = triggers.get(p);
            if (t && t.hasAttribute('data-popover-hover') && !pinned.has(p)) continue;
            return true;
        }
        return false;
    }

    /* A press on the trigger of an open panel light-dismisses it before the click
       arrives, and the click would open it again. The platform knows a popovertarget
       button and skips that; this remembers which panel was open when the press began. */
    var wasOpen = null, wasAt = null;
    document.addEventListener('pointerdown', function (e) {
        var trigger = e.target instanceof Element ? e.target.closest('[data-popover]') : null;
        var panel = trigger ? target(trigger) : null;
        wasOpen = wasAt = null;
        if (panel && isOpen(panel)) { wasOpen = panel; wasAt = triggers.get(panel) || null; }
    }, true);

    // Whether the panel is open at this trigger, or was when the press began: a press light-
    // dismisses it before the click arrives. Open at another trigger is not open here.
    function openAt(panel, trigger) {
        var at = wasOpen === panel ? wasAt : (isOpen(panel) ? triggers.get(panel) : null);
        wasOpen = wasAt = null;
        return at === trigger;
    }

    /* A press on a trigger, by pointer or by key; `here` says the panel is open at it already. A
       hover card pressed is pinned: shown, and no longer closed by the pointer or the focus
       leaving, nor opened again by the hover that was under way. Pressed again once pinned, it
       closes, as a popovertarget button toggles its panel. */
    function act(trigger, panel, here) {
        var card = trigger.hasAttribute('data-popover-hover');
        if (card) { clearTimeout(hoverTimer); clearTimeout(leaveTimer); hovered = null; }
        if (here && (!card || pinned.has(panel))) {
            cancelFill();
            pinned.delete(panel);
            hide(panel);
            return;
        }
        request(panel, trigger, card);
    }

    document.addEventListener('click', function (e) {
        var trigger = e.target instanceof Element ? e.target.closest('[data-popover]') : null;
        if (!trigger) return;
        var panel = target(trigger);
        if (!panel) return;
        // A hover-only card leaves the click to the trigger's own action — a button that opens
        // a dialog — and gets out of its way, so it does not sit above what the click opened.
        if (hoverOnly(trigger)) {
            clearTimeout(hoverTimer); clearTimeout(leaveTimer); hovered = null;
            cancelFill();
            hide(panel);
            return;
        }
        e.preventDefault();
        e.stopPropagation();
        act(trigger, panel, openAt(panel, trigger));
    });

    document.addEventListener('keydown', function (e) {
        if ((e.key !== 'Enter' && e.key !== ' ') || ui._.composing(e)) return;
        var trigger = e.target instanceof Element ? e.target : null;
        if (!trigger || !trigger.hasAttribute('data-popover')) return;
        if (trigger.tagName === 'BUTTON') return;   // a button clicks on its own
        if (hoverOnly(trigger)) return;             // and so does a hover-only trigger's own action
        var panel = target(trigger);
        if (!panel) return;
        e.preventDefault();
        act(trigger, panel, isOpen(panel) && triggers.get(panel) === trigger);
    });

    /* ── A hover card ──────────────────────────────────────────────────────
       `data-popover-hover` beside `data-popover` also opens the panel when the pointer
       rests on the trigger or the focus reaches it, after `--hover-delay`, and closes it a
       moment after the pointer has left both the trigger and the panel — so the reader
       can move onto the card to select or follow something in it. A click pins it open
       until it is dismissed or the trigger is clicked again. The panel is the app's, as for
       any popover.

       `data-popover-hover="only"` is for a trigger with a click action of its own — a
       button that opens a dialog, beside a summary of what the dialog holds. Hover and
       focus open the card; a click neither opens nor pins it, is left to the trigger, and
       closes the card.

       Any number of triggers can share one card, which follows the pointer or the focus to
       each after the same rest, filled per trigger with `data-popover-for` (above). A card a
       click pinned stays where it was pinned. A hover card does not open over another open
       popover — a menu, a picker, a list, a pinned card — that opening it would close. */
    var hoverTimer = 0, leaveTimer = 0, hovered = null;

    function hoverOnly(trigger) { return trigger.getAttribute('data-popover-hover') === 'only'; }

    function delayOf(trigger) {
        return ui._.msOf(getComputedStyle(trigger).getPropertyValue('--hover-delay'), 400);
    }

    function enter(trigger) {
        var panel = target(trigger);
        if (!panel) return;
        clearTimeout(leaveTimer);
        clearTimeout(hoverTimer);
        if (pinned.has(panel) && isOpen(panel)) return;   // pinned where the reader left it
        hovered = panel;
        hoverTimer = setTimeout(function () {
            if (!blocked(panel, trigger)) request(panel, trigger, false);
        }, delayOf(trigger));
    }

    function engaged(el) { return !!el && (el.matches(':hover') || el === document.activeElement); }

    function leave() {
        clearTimeout(hoverTimer);
        var panel = hovered;
        if (!panel) return;
        clearTimeout(leaveTimer);
        leaveTimer = setTimeout(function () {
            var trigger = triggers.get(panel);
            var waiting = pending && pending.panel === panel ? pending.trigger : null;
            var stay = panel.matches(':hover') || panel.contains(document.activeElement)
                || engaged(trigger) || engaged(waiting);
            if (!stay) { cancelFill(); hide(panel); hovered = null; }
        }, 200);
    }

    // A finger has no hover: a touch that lands on a trigger is a tap or a long press,
    // never a pointer resting on it.
    document.addEventListener('pointerover', function (e) {
        var el = e.target instanceof Element ? e.target : null;
        if (!el || e.pointerType === 'touch') return;
        var trigger = el.closest('[data-popover][data-popover-hover]');
        if (trigger && !trigger.contains(e.relatedTarget)) { enter(trigger); return; }
        if (hovered && hovered.contains(el)) clearTimeout(leaveTimer);
    });
    document.addEventListener('pointerout', function (e) {
        var el = e.target instanceof Element ? e.target : null;
        if (!el || !hovered || e.pointerType === 'touch') return;
        var from = el.closest('[data-popover][data-popover-hover]') || (hovered.contains(el) ? hovered : null);
        if (from && !from.contains(e.relatedTarget)) leave();
    });
    document.addEventListener('focusin', function (e) {
        var trigger = e.target instanceof Element ? e.target.closest('[data-popover][data-popover-hover]') : null;
        // The focus a finger's press brings is not the keyboard arriving: a press is a tap
        // or a long press, below.
        if (trigger && !press) enter(trigger);
    });
    document.addEventListener('focusout', function (e) {
        var el = e.target instanceof Element ? e.target : null;
        if (el && (el.closest('[data-popover][data-popover-hover]') || (hovered && hovered.contains(el)))) leave();
    });

    /* ── A long press ──────────────────────────────────────────────────────
       Touch has no hover, so a finger held on a hover card's trigger for `LONG_PRESS`
       opens the card and pins it, as a click pins it for a mouse. The press does not
       also act: the click that follows it is taken, so a link is not followed and an
       "only" trigger's own action does not run, and the platform's own long-press menu
       is refused. A finger that moves is scrolling, and a tap is unchanged.

       The release is outside the card, which is a light dismiss to the platform — the
       card opened while the finger was down — and so is the mouse press an engine makes
       up from it. So a card a long press opened opens again when the platform closes it,
       until the next press or key: that is where the reader dismisses it. */
    var LONG_PRESS = 500, SLOP = 10;
    var press = null;     // { trigger, panel, id, x, y, timer, fired } while a finger is down
    var pressed = ui._.clickGuard();   // armed by a long press that opened its card, until its click
    var pressedOn = null;              // that trigger
    var held = null;      // { trigger, panel } of that card, until the next press or key

    function cancelPress() {
        if (press) clearTimeout(press.timer);
        press = null;
    }

    document.addEventListener('pointerdown', function (e) {
        cancelPress();
        pressedOn = null;
        held = null;
        if (e.pointerType !== 'touch') return;
        var trigger = e.target instanceof Element ? e.target.closest('[data-popover][data-popover-hover]') : null;
        var panel = trigger ? target(trigger) : null;
        if (!panel) return;
        var p = press = { trigger: trigger, panel: panel, id: e.pointerId, x: e.clientX, y: e.clientY, fired: false };
        p.timer = setTimeout(function () {
            p.fired = true;
            pressed.arm();
            pressedOn = trigger;
            held = { trigger: trigger, panel: panel };
            clearTimeout(hoverTimer); clearTimeout(leaveTimer); hovered = null;
            request(panel, trigger, true);
        }, LONG_PRESS);
    }, true);

    document.addEventListener('pointermove', function (e) {
        if (!press || press.fired || e.pointerId !== press.id) return;
        if (Math.abs(e.clientX - press.x) > SLOP || Math.abs(e.clientY - press.y) > SLOP) cancelPress();
    }, true);

    function lift(e) {
        if (!press || e.pointerId !== press.id) return;
        var fired = press.fired;
        cancelPress();
        // A press the platform took over — a scroll — opened nothing it should keep.
        if (fired && e.type === 'pointercancel') held = null;
    }
    document.addEventListener('pointerup', lift, true);
    document.addEventListener('pointercancel', lift, true);

    // Before the trigger's own click handlers, and before the pin above: the press has acted.
    document.addEventListener('click', function (e) {
        if (!pressedOn || !(e.target instanceof Node) || !pressedOn.contains(e.target) || !pressed.take()) return;
        pressedOn = null;
        e.preventDefault();
        e.stopImmediatePropagation();
    }, true);

    document.addEventListener('contextmenu', function (e) {
        if ((press && press.trigger.contains(e.target)) || (pressedOn && pressedOn.contains(e.target))) e.preventDefault();
    }, true);
    // Escape also calls off a card that is only on its way: resting, or waiting to be filled.
    document.addEventListener('keydown', function (e) {
        held = null;
        if (e.key === 'Escape' && !ui._.composing(e)) { clearTimeout(hoverTimer); cancelFill(); }
    }, true);

    /* The trigger says whether its panel is open, however the panel was closed:
       light dismiss, Escape, or the app. */
    document.addEventListener('toggle', function (e) {
        var panel = e.target;
        if (!panel || !panel.matches || !panel.matches('[popover]')) return;
        // Read from the panel as it is now: a card moved to another trigger closed and opened
        // again in one go, and an engine may report that as one event or as two.
        var open = isOpen(panel);
        if (!open) pinned.delete(panel);
        if (!open && held && held.panel === panel && held.trigger.isConnected) {
            pinned.add(panel);
            show(panel, held.trigger);
            return;
        }
        var trigger = triggers.get(panel);
        if (!trigger || !trigger.hasAttribute('data-popover') || !expandable(trigger)) return;
        trigger.setAttribute('aria-expanded', open ? 'true' : 'false');
    }, true);

})(window.sednaUi);

/* ── 22-row-select.js ──────────────────────────────────────────────── */
/* ── Whole rows, picked as a file manager picks them ─────────────────────────
   A `role="grid"` with `data-row-select` is one tab stop over its rows, and a row is
   picked whole: a table of files, or a `.file-grid` of tiles.

     <table class="table" role="grid" aria-label="Files" aria-multiselectable="true" data-row-select>
       <tbody>
         <tr data-value="f-12" aria-selected="false">
           <td><a class="file-cell" href="/files/12" data-row-open>…</a></td>
         </tr>
       </tbody>
     </table>

     <div class="file-grid" role="grid" aria-label="Files" aria-multiselectable="true" data-row-select>
       <div class="file-tile" role="row" data-value="f-12" aria-selected="false">
         <div role="gridcell">…</div>
       </div>
     </div>

   A row is a `<tr>` or a `role="row"` with a `data-value`, which is what an event names it
   by; `data-label` overrides the text type-to-find reads. `aria-multiselectable="true"` picks
   several. `aria-disabled="true"` on a row is reached and not picked.

     click              picks the row and drops the others
     Ctrl or ⌘ click    adds the row, or takes it out
     Shift click        picks from where the last pick began; with Ctrl or ⌘, adds that range
     ↓ ↑                next and previous row, or the tile below and above, and picks it
     ← →                previous and next tile, mirrored in RTL
     Home End           first and last row
     Page Up, Page Down a screenful
     Shift with a move  extends the choice
     Ctrl with a move   moves and picks nothing
     Space              adds the row, or takes it out
     Ctrl+A (⌘A)        every row
     Escape             none; or from a control back to its row
     a letter           type to find
     Enter              opens the row, and so does a double-click
     F2                 into the row's own controls, where ← → move between them

   OPENING. `data-row-open` on the row's link, or on the row itself, says that the row
   opens. A click on such a link picks the row, as one anywhere on the row does; a
   double-click and Enter send `sedna-row-open`, and then follow the link unless a handler
   cancelled it. A finger has no double-click: a tap opens, and while something is picked it
   adds and takes out. Every other link and button in a row does its own job.

   A CHECKBOX of the row, `<input type="checkbox" data-row-check>`, is kept in step with the
   row and adds or takes it out.

   ROWS THAT ARE NOT IN THE PAGE. A virtualized list renders a window of its rows, so each row
   carries `aria-rowindex`, counted from 1 with a table's header row first, and the grid
   `aria-rowcount`. A key that leads to a row outside the window scrolls there and takes the
   focus once the row has been rendered. What is picked is said in row numbers, so a range may
   run over rows nobody has rendered. On the grid, bubbling:

     sedna-row-select   { item, reset, from, to, selected, items }
                        The whole change, and the app keeps the choice: clear it if `reset`, then set
                        rows `from` to `to`, both counted from 0 and both included, to
                        `selected`. `to` is less than `from` when there is nothing to set.
                        `item` is the row it came from, or null; `items` the picked rows that
                        are in the page, which is every one in a list that is not virtualized.
     sedna-row-open     { item, index }   cancelable
     sedna-row-find     { text, index }   letters that match no row in the page, in a list
                        with more rows than are in it: the app looks in its data and calls
                        `sednaUi.rowSelect.go(grid, index)`

   The script writes `aria-selected` on the rows in the page at once, and the app renders the
   same from its own copy. Key each row by its value (`@key`), so a row keeps its element.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '[role="grid"][data-row-select]';
    var CONTROLS = 'a[href], button, input, select, textarea, label, summary, [contenteditable=""], [contenteditable="true"]';
    var TRIES = 20;             // renders a jump waits for before it gives up on its row

    var states = new WeakMap(); // grid → { at, value, anchor, typed, pending, own, any }
    var tamed = new WeakSet();  // controls taken out of the tab order
    var holder = null;          // the grid the reader is in, kept while a render takes its focus away
    var opening = false;        // the click being dispatched is ours, and opens
    var finger = false;         // the last press was a finger's

    function gridOf(el) { return el && el.closest ? el.closest(SELECTOR) : null; }

    function stateOf(grid) {
        var s = states.get(grid);
        if (!s) states.set(grid, s = { at: null, value: null, anchor: null, typed: {}, pending: null, own: false, any: false });
        return s;
    }

    function rowsOf(grid) {
        return Array.from(grid.querySelectorAll('tr[data-value], [role="row"][data-value]')).filter(function (r) {
            return gridOf(r) === grid && r.getClientRects().length > 0;
        });
    }

    function rowOf(el) {
        var row = el && el.closest ? el.closest('tr[data-value], [role="row"][data-value]') : null;
        return row && gridOf(row) ? row : null;
    }

    function heads(grid) { return grid.tHead ? grid.tHead.rows.length : 0; }

    /* A row's number in the whole list, from 0. */
    function indexOf(grid, row, rows) {
        var n = parseInt(row.getAttribute('aria-rowindex'), 10);
        return n > 0 ? n - 1 - heads(grid) : (rows || rowsOf(grid)).indexOf(row);
    }

    function countOf(grid, rows) {
        var n = parseInt(grid.getAttribute('aria-rowcount'), 10);
        if (n > 0) return n - heads(grid);
        return rows.length ? indexOf(grid, rows[rows.length - 1], rows) + 1 : 0;
    }

    function rowAt(grid, index, rows) {
        rows = rows || rowsOf(grid);
        for (var i = 0; i < rows.length; i++) if (indexOf(grid, rows[i], rows) === index) return rows[i];
        return null;
    }

    function multi(grid) { return grid.getAttribute('aria-multiselectable') === 'true'; }
    function disabled(row) { return row.getAttribute('aria-disabled') === 'true'; }
    function selected(row) { return row.getAttribute('aria-selected') === 'true'; }
    function valueOf(row) { return row.getAttribute('data-value'); }

    function labelOf(row) {
        if (row.hasAttribute('data-label')) return row.getAttribute('data-label');
        var name = row.querySelector('.file-name');
        if (name) return name.textContent;
        var cells = row.cells || [];
        for (var i = 0; i < cells.length; i++) if (cells[i].textContent.trim()) return cells[i].textContent;
        return row.textContent;
    }

    function controlsIn(row) {
        return Array.from(row.querySelectorAll(CONTROLS)).filter(function (el) {
            return el.tagName !== 'LABEL' && rowOf(el) === row && !el.disabled && el.getClientRects().length > 0;
        });
    }

    function opens(row) { return row.hasAttribute('data-row-open') || !!row.querySelector('[data-row-open]'); }

    function send(el, name, detail, cancelable) {
        return el.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true, cancelable: !!cancelable, detail: detail }));
    }

    /* ── Picking ────────────────────────────────────────────────────────────── */

    function write(row, on) {
        var want = on ? 'true' : 'false';
        if (row.getAttribute('aria-selected') !== want) row.setAttribute('aria-selected', want);
        mirror(row);
    }

    function mirror(row) {
        var box = row.querySelector('input[data-row-check]');
        if (box && box.checked !== selected(row)) box.checked = selected(row);
    }

    function set(grid, item, reset, from, to, on) {
        var rows = rowsOf(grid), s = stateOf(grid);
        rows.forEach(function (row) {
            var i = indexOf(grid, row, rows);
            if (i >= from && i <= to) { if (!disabled(row)) write(row, on); else if (reset) write(row, false); }
            else if (reset) write(row, false);
        });
        var items = rows.filter(selected).map(valueOf);
        mark(grid, rows);
        s.any = items.length > 0 || (on && to >= from) || (!reset && s.any && countOf(grid, rows) > rows.length);
        send(grid, 'sedna-row-select', { item: item, reset: reset, from: from, to: to, selected: on, items: items });
    }

    /* A grid of tiles shows every checkbox while one tile is picked: a state of the grid, which costs
       nothing where nobody asks, as a `:has()` over `aria-selected` would on every page. */
    function mark(grid, rows) { grid.toggleAttribute('data-row-picked', rows.some(selected)); }

    function only(grid, row, index) {
        stateOf(grid).anchor = index;
        if (row && disabled(row)) return;
        set(grid, row ? valueOf(row) : null, true, index, index, true);
    }

    function toggle(grid, row, index, on) {
        stateOf(grid).anchor = index;
        if (disabled(row)) return;
        if (!multi(grid)) { only(grid, row, index); return; }
        set(grid, valueOf(row), false, index, index, on === undefined ? !selected(row) : on);
    }

    function extend(grid, row, index, add) {
        var s = stateOf(grid);
        if (s.anchor === null) s.anchor = index;
        set(grid, row ? valueOf(row) : null, !add, Math.min(s.anchor, index), Math.max(s.anchor, index), true);
    }

    /* ── Where the reader is ────────────────────────────────────────────────── */

    /* One tab stop: the row the reader is on, or the grid itself while that row is not in
       the page. */
    function settle(grid, rows, active) {
        var s = stateOf(grid);
        rows.forEach(function (r) {
            var want = r === active ? '0' : '-1';
            if (r.getAttribute('tabindex') !== want) r.setAttribute('tabindex', want);
        });
        if (!active && rows.length) {
            if (grid.getAttribute('tabindex') !== '0') grid.setAttribute('tabindex', '0');
            s.own = true;
        } else if (s.own) {
            s.own = false;
            grid.removeAttribute('tabindex');
        }
    }

    function scrollTowards(grid, index, rows) {
        if (!rows.length) return;
        var first = rows[0], last = rows[rows.length - 1];
        var from = indexOf(grid, first, rows), to = indexOf(grid, last, rows);
        var a = first.getBoundingClientRect(), b = last.getBoundingClientRect();
        var box = ui._.scrollerOf(first) || document.scrollingElement;
        var page = box === document.scrollingElement;
        var z = page ? 1 : ui._.zoomOf(box);
        var each = (b.bottom - a.top) / z / (to - from + 1);
        var top = page ? 0 : box.getBoundingClientRect().top;
        var place = box.scrollTop + (a.top - top) / z + (index - from) * each;
        box.scrollTo({ top: Math.max(0, place - box.clientHeight / 2), behavior: 'instant' });
    }

    /* Puts the focus on a row, scrolling to it first when it is not in the page. */
    function reach(grid, index) {
        var s = stateOf(grid), rows = rowsOf(grid), row = rowAt(grid, index, rows);
        s.at = index;
        if (row) {
            s.pending = null;
            s.value = valueOf(row);
            settle(grid, rows, row);
            row.focus({ preventScroll: true });
            row.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            // And out from under a sticky header.
            ui._.grid.revealRow(row);
            return row;
        }
        s.value = null;
        s.pending = s.pending && s.pending.index === index ? s.pending : { index: index, tries: 0 };
        settle(grid, rows, null);
        // The row that has the focus is about to be taken out of the page.
        holder = grid;
        if (document.activeElement !== grid) grid.focus({ preventScroll: true });
        scrollTowards(grid, index, rows);
        return null;
    }

    function lostFocus() {
        var a = document.activeElement;
        return (a === null || a === document.body) && document.hasFocus();
    }

    /* After a render: the controls of the new rows are out of the tab order, the stop is on
       the reader's row, and focus that fell to the page is back in the grid. */
    function refresh(grid) {
        var s = stateOf(grid), rows = rowsOf(grid);
        rows.forEach(function (row) {
            mirror(row);
            Array.from(row.querySelectorAll(CONTROLS)).forEach(function (el) {
                if (el.tagName === 'LABEL' || tamed.has(el) || rowOf(el) !== row) return;
                tamed.add(el);
                el.setAttribute('tabindex', '-1');
            });
        });
        mark(grid, rows);
        if (!rows.length) return;

        var row = null;
        if (s.at === null) {
            row = rows.filter(selected)[0] || rows[0];
        } else {
            // The same record first: a sort or a filter has given it another number.
            if (s.value !== null) row = rows.filter(function (r) { return valueOf(r) === s.value; })[0] || null;
            s.at = Math.min(s.at, Math.max(0, countOf(grid, rows) - 1));
            row = row || rowAt(grid, s.at, rows);
        }
        if (row && s.at !== null) { s.at = indexOf(grid, row, rows); s.value = valueOf(row); }

        if (s.pending) {
            if (document.activeElement !== grid && !lostFocus()) s.pending = null;
            else if (rowAt(grid, s.pending.index, rows)) { reach(grid, s.pending.index); return; }
            else if (s.pending.tries++ < TRIES) { scrollTowards(grid, s.pending.index, rows); return; }
            else s.pending = null;
        }
        settle(grid, rows, row);
        if (holder === grid && lostFocus()) (row || grid).focus({ preventScroll: true });
    }

    /* How many tiles stand side by side: the most rows that share a line. */
    function columnsOf(grid, rows) {
        if (grid.tagName === 'TABLE') return 1;
        var most = 1, run = 0, top = null;
        rows.forEach(function (r) {
            var t = r.getBoundingClientRect().top;
            run = top !== null && Math.abs(t - top) < 2 ? run + 1 : 1;
            top = t;
            most = Math.max(most, run);
        });
        return most;
    }

    function linesShown(grid, rows) {
        var box = ui._.scrollerOf(rows[0]);
        var height = box ? box.clientHeight * ui._.zoomOf(box) : window.innerHeight;
        var next = rows[columnsOf(grid, rows)];
        var line = next ? next.getBoundingClientRect().top - rows[0].getBoundingClientRect().top : rows[0].getBoundingClientRect().height;
        var head = grid.tHead && getComputedStyle(grid.tHead).position === 'sticky' ? grid.tHead.getBoundingClientRect().height : 0;
        return Math.max(1, Math.floor((height - head) / Math.max(1, line)) - 1);
    }

    /* The row a key leads to, or null for a key that is no move. */
    function target(e, grid, rows, at) {
        var count = countOf(grid, rows), cols = columnsOf(grid, rows), last = count - 1;
        var tiles = grid.tagName !== 'TABLE';
        // ⌘ with an arrow and Ctrl with a page key are the browser's.
        if (e.metaKey || (e.ctrlKey && /^Page/.test(e.key))) return null;
        function down(lines) {
            var line = Math.min(Math.floor(at / cols) + lines, Math.floor(last / cols));
            return Math.max(at, Math.min(last, line * cols + at % cols));
        }
        function up(lines) { return Math.max(0, Math.floor(at / cols) - lines) * cols + at % cols; }
        var forward = getComputedStyle(grid).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight';
        switch (e.key) {
            case 'ArrowDown': return down(1);
            case 'ArrowUp': return up(1);
            case 'PageDown': return down(linesShown(grid, rows));
            case 'PageUp': return up(linesShown(grid, rows));
            case 'Home': return 0;
            case 'End': return last;
            case 'ArrowLeft':
            case 'ArrowRight':
                return tiles ? Math.max(0, Math.min(last, at + (e.key === forward ? 1 : -1))) : null;
        }
        return null;
    }

    function open(grid, row) {
        if (disabled(row)) return;
        if (!send(grid, 'sedna-row-open', { item: valueOf(row), index: indexOf(grid, row) }, true)) return;
        var link = row.querySelector('a[href][data-row-open]');
        if (!link) return;
        opening = true;
        try { link.click(); } finally { opening = false; }
    }

    /* ── Events ─────────────────────────────────────────────────────────────── */

    function inControl(e, row) {
        var layer = e.target.closest('[popover], [role="menu"], [role="listbox"], dialog');
        if (layer && row.contains(layer)) return;
        if (e.key === 'Escape') {
            if (e.target.getAttribute('aria-expanded') === 'true') return;
            e.preventDefault();
            row.focus();
            return;
        }
        if (ui._.keepsKeys(e.target) || e.altKey || e.ctrlKey || e.metaKey || !/^Arrow(Left|Right)$/.test(e.key)) return;
        var all = controlsIn(row), at = all.indexOf(e.target);
        var forward = getComputedStyle(row).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight';
        var next = all[at + (e.key === forward ? 1 : -1)];
        e.preventDefault();
        if (next) next.focus();
    }

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || !(e.target instanceof Element) || ui._.composing(e)) return;
        if (ui.drag && ui.drag.active && ui.drag.active() !== null) return;
        var grid = gridOf(e.target);
        if (!grid) return;
        var row = rowOf(e.target);
        if (e.target !== grid && e.target !== row) { if (row) inControl(e, row); return; }

        var rows = rowsOf(grid), s = stateOf(grid);
        if (!rows.length || e.altKey) return;
        if (row) { s.at = indexOf(grid, row, rows); s.value = valueOf(row); }
        var at = s.at === null ? 0 : s.at;
        var primary = e.ctrlKey || e.metaKey;

        if (primary && (e.key === 'a' || e.key === 'A')) {
            if (!multi(grid)) return;
            e.preventDefault();
            set(grid, null, true, 0, countOf(grid, rows) - 1, true);
            return;
        }
        var to = target(e, grid, rows, at);
        if (to !== null) {
            e.preventDefault();
            var before = s.anchor === null ? at : s.anchor;
            var landed = reach(grid, to);
            if (e.shiftKey && multi(grid)) { s.anchor = before; extend(grid, landed, to, e.ctrlKey); }
            else if (!e.ctrlKey) only(grid, landed, to);
            else s.anchor = to;
            return;
        }
        if (e.key === 'Escape') {
            if (!s.any && !rows.some(selected)) return;
            e.preventDefault();
            set(grid, null, true, 0, -1, false);
            return;
        }
        if (!row) return;
        if (e.key === ' ') {
            e.preventDefault();
            if (e.shiftKey && multi(grid)) extend(grid, row, at, primary);
            else toggle(grid, row, at);
        } else if (e.key === 'Enter' && !primary && !e.shiftKey) {
            e.preventDefault();
            if (!e.repeat) open(grid, row);
        } else if (e.key === 'F2') {
            var first = controlsIn(row)[0];
            if (first) { e.preventDefault(); first.focus(); }
        } else if (e.key.length === 1 && !primary) {
            e.preventDefault();
            var hit = ui._.typeahead(s.typed, e.key, rows, row, labelOf);
            if (hit) { var i = indexOf(grid, hit, rows); reach(grid, i); only(grid, hit, i); }
            else if (countOf(grid, rows) > rows.length) send(grid, 'sedna-row-find', { text: s.typed.text, index: at });
        }
    });

    document.addEventListener('focusin', function (e) {
        var grid = gridOf(e.target);
        holder = grid;
        if (!grid) return;
        var s = stateOf(grid), row = rowOf(e.target);
        if (row) {
            var rows = rowsOf(grid);
            s.at = indexOf(grid, row, rows);
            s.value = valueOf(row);
            settle(grid, rows, row);
        } else if (e.target === grid && !s.pending && s.at !== null) reach(grid, s.at);
    });

    document.addEventListener('pointerdown', function (e) {
        finger = e.pointerType === 'touch';
        if (!gridOf(e.target)) holder = null;
    }, true);

    // A Shift click picks rows and must not select the text between them.
    document.addEventListener('mousedown', function (e) {
        if (e.shiftKey && e.button === 0 && rowOf(e.target) && !e.target.closest('input, textarea, select')) e.preventDefault();
    });

    /* The row's link picks, and opens only when `open` clicks it. Captured, so it is
       cancelled before the app's router hears it. */
    document.addEventListener('click', function (e) {
        if (opening || !(e.target instanceof Element)) return;
        var link = e.target.closest('a[data-row-open]');
        if (link && rowOf(link)) e.preventDefault();
    }, true);

    /* What was pressed when it is a control with a job of its own, and not the row. */
    function ownControl(target, row) {
        var control = target.closest(CONTROLS);
        return control && row.contains(control) && !control.matches('a[data-row-open]') ? control : null;
    }

    document.addEventListener('click', function (e) {
        if (opening || !(e.target instanceof Element)) return;
        var row = rowOf(e.target), grid = row && gridOf(row);
        if (!grid) return;
        var index = indexOf(grid, row), primary = e.ctrlKey || e.metaKey;
        var control = ownControl(e.target, row);
        if (control) {
            if (!control.matches('input[data-row-check]')) return;
            if (e.shiftKey && multi(grid)) extend(grid, row, index, true);
            else toggle(grid, row, index, control.checked);
            mirror(row);
            return;
        }
        reach(grid, index);
        if (finger && opens(row) && !stateOf(grid).any && !rowsOf(grid).some(selected)) open(grid, row);
        else if (e.shiftKey && multi(grid)) extend(grid, row, index, primary);
        else if (primary || (finger && multi(grid))) toggle(grid, row, index);
        else only(grid, row, index);
    });

    document.addEventListener('dblclick', function (e) {
        if (finger || e.shiftKey || e.ctrlKey || e.metaKey || !(e.target instanceof Element)) return;
        var row = rowOf(e.target);
        if (row && !ownControl(e.target, row)) open(gridOf(row), row);
    });

    ui.rowSelect = {
        /* Goes to a row by its number in the whole list, from 0, and picks it alone, as an
           arrow key does: the answer to `sedna-row-find`. */
        go: function (grid, index) {
            grid = ui._.el(grid);
            if (!grid || !grid.matches(SELECTOR)) return;
            var rows = rowsOf(grid), last = countOf(grid, rows) - 1;
            if (last < 0) return;
            index = Math.max(0, Math.min(last, Math.round(Number(index)) || 0));
            only(grid, reach(grid, index), index);
        },
        /* The `data-value`s of the picked rows that are in the page, in document order. */
        values: function (grid) {
            grid = ui._.el(grid);
            return grid ? rowsOf(grid).filter(selected).map(valueOf) : [];
        }
    };

    /* ── How many tiles fit ─────────────────────────────────────────────────────
       A virtualized `.file-grid` renders lines of tiles, `.file-grid-row`, so the app has to
       know how many stand in one. `data-tile-columns` on the grid holds the number the app
       rendered with; when the grid has room for another, `sedna-tile-columns` says it, and
       the app renders its lines again. */
    var sized = new WeakSet();

    function measure(grid) {
        if (!grid.isConnected || !grid.getClientRects().length) return;
        var tracks = getComputedStyle(grid).gridTemplateColumns.split(' ').filter(function (t) { return /px$/.test(t); }).length;
        if (tracks && String(tracks) !== grid.getAttribute('data-tile-columns')) send(grid, 'sedna-tile-columns', { columns: tracks });
    }

    var sizes = new ResizeObserver(function (entries) { entries.forEach(function (e) { measure(e.target); }); });

    function refreshAll() {
        Array.from(document.querySelectorAll(SELECTOR)).forEach(refresh);
        Array.from(document.querySelectorAll('[data-tile-columns]')).forEach(function (grid) {
            if (sized.has(grid)) return;
            sized.add(grid);
            sizes.observe(grid);
        });
    }

    var scheduled = false;
    function watch() {
        refreshAll();
        new MutationObserver(function () {
            if (scheduled || !document.querySelector(SELECTOR + ', [data-tile-columns]')) return;
            scheduled = true;
            requestAnimationFrame(function () { scheduled = false; refreshAll(); });
        }).observe(document.documentElement, {
            childList: true, subtree: true, attributes: true,
            attributeFilter: ['data-value', 'aria-rowindex', 'aria-rowcount', 'aria-selected']
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 22-scroll-edge.js ──────────────────────────────────────────────── */
/* ── Scroll edges, for engines without scroll-state() ─────────────────────────
   A pinned table column paints an edge shadow only while there is a column
   scrolled under it. The stylesheet decides that with a scroll-state container
   query on `.sedna-scroll-x`, which WebKit does not have — so on an iPad a table
   that fits still drew the shadow, as though there were something to scroll to.

   This writes the same two facts as attributes on every `.sedna-scroll-x` and
   `.sedna-scroll-fit`:

     data-scroll-start   the scroller is at its inline start (or does not scroll)
     data-scroll-end     the scroller is at its inline end (or does not scroll)

   and 59-table-extensions.css reads them beside the container query. Where the
   query works the two agree; where it does not, the attributes are the only signal.
   They are attributes an app never renders, so a Blazor re-render neither reverts
   them nor fights over them — the observer below puts them back on a node that was
   replaced. A scroller is also marked when it or its content changes size — a container
   that narrows, rows that arrive into one that is already there — so the marks never
   describe a size the scroller no longer has. Nothing here is a public member: the
   attributes are the whole contract.

   A `.sedna-scroll-fit` is a scroller only while its content is wider than it: this also
   writes `data-scroll-fit` on it then, and takes it off when the content fits again
   (80-utilities.css). The width is measured while the frame does not scroll, where the
   content overflows its box instead.

   THE PAGE FIRST — data-scroll-page-first. A `.sedna-scroll-fit` that scrolls takes the wheel
   wherever it stands, so a reader over it scrolls a box halfway down the page while the toolbar
   and the head above it are still on their way to the top. With this attribute the wheel goes
   to what scrolls the page until the frame is docked — its top at the scroller's edge, under
   the parts that stick there — and to the frame from then on. Scrolled past, the way back is
   the same: the page until the frame is docked, then the frame. Where the page has no room left
   to scroll the frame takes the wheel, so nothing is ever out of reach. Only a vertical wheel is
   touched, never a pinch, a sideways one, or one over a scroller inside the frame; touch and the
   keyboard are the browser's. The listener that can hold the browser's own scroll is put on a frame that
   asks for it and on nothing else.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '.sedna-scroll-x, .sedna-scroll-fit';

    // Watches the scroller and what it holds: the container narrowing and the content
    // growing both change whether it scrolls.
    var sizes = new ResizeObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
            var t = entries[i].target;
            var el = t.matches(SELECTOR) ? t : t.closest(SELECTOR);
            if (el) mark(el);
        }
    });

    // The foot of the lowest part that sticks above the frame, in the viewport: every ancestor's
    // sticky child before it, where its `top` holds it. With none, the scroller's own padding is
    // the gap the frame keeps, as `--scroll-fit-max` leaves room for.
    function dockOf(frame, scroller) {
        var edge = 0, pad = 0;
        if (scroller) {
            var z = ui._.zoomOf(scroller);
            edge = scroller.getBoundingClientRect().top + scroller.clientTop * z;
            pad = (parseFloat(getComputedStyle(scroller).paddingTop) || 0) * z;
        }
        var dock = edge + pad;
        for (var at = frame; at && at !== scroller && at !== document.documentElement; at = at.parentElement) {
            for (var s = at.previousElementSibling; s; s = s.previousElementSibling) {
                var style = getComputedStyle(s);
                if (style.position !== 'sticky' || style.top === 'auto') continue;
                var band = s.classList.contains('toolbar--sticky') ? parseFloat(style.getPropertyValue('--toolbar-sticky-pad')) || 0 : 0;
                dock = Math.max(dock, edge + pad + (parseFloat(style.top) + band) * ui._.zoomOf(s) + s.getBoundingClientRect().height);
            }
        }
        return dock;
    }

    function scrollsInside(target, frame) {
        for (var p = target; p && p !== frame; p = p.parentElement) {
            if (ui._.scrolls(p, 'y')) return true;
        }
        return false;
    }

    function pageFirst(e) {
        var frame = e.currentTarget;
        // One the browser no longer lets go of — a fling under way — scrolls whatever this does.
        if (!e.cancelable || e.defaultPrevented || e.ctrlKey || e.shiftKey || !e.deltaY || Math.abs(e.deltaX) > Math.abs(e.deltaY)) return;
        if (!frame.hasAttribute('data-scroll-page-first') || !frame.hasAttribute('data-scroll-fit')) return;
        if (scrollsInside(e.target, frame)) return;

        var scroller = ui._.scrollerOf(frame), page = scroller || document.scrollingElement;
        var off = frame.getBoundingClientRect().top - dockOf(frame, scroller);
        // Docked, or past it and still going: the frame's, as it is without this.
        if (Math.abs(off) <= 1 || (off < 0 && e.deltaY > 0)) return;

        var room = e.deltaY > 0 ? page.scrollHeight - page.clientHeight - page.scrollTop : page.scrollTop;
        if (room <= 1) return;

        // Lines and pages are what a wheel may count in instead of pixels.
        var z = ui._.zoomOf(page);
        var by = e.deltaY * (e.deltaMode === 1 ? 16 : e.deltaMode === 2 ? page.clientHeight * z : 1);
        // Towards the dock it stops there; away from it, it is the page's to the end.
        if ((off > 0) === (by > 0) && Math.abs(by) > Math.abs(off)) by = off;
        e.preventDefault();
        page.scrollBy({ top: by / z, behavior: 'instant' });
    }

    var wheeled = new WeakSet();

    function mark(el) {
        if (el.hasAttribute('data-scroll-page-first') && !wheeled.has(el)) {
            wheeled.add(el);
            el.addEventListener('wheel', pageFirst, { passive: false });
        }
        var max = el.scrollWidth - el.clientWidth;
        if (el.classList.contains('sedna-scroll-fit')) el.toggleAttribute('data-scroll-fit', max > 1);
        // RTL scrolls into negative values in every current engine; the distance
        // from the start is the magnitude either way.
        var pos = Math.abs(el.scrollLeft);
        el.toggleAttribute('data-scroll-start', max <= 1 || pos <= 1);
        el.toggleAttribute('data-scroll-end', max <= 1 || pos >= max - 1);
    }

    function track(el) {
        sizes.observe(el);
        if (el.firstElementChild) sizes.observe(el.firstElementChild);
    }

    function markAll(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var all = scope.querySelectorAll(SELECTOR);
        for (var i = 0; i < all.length; i++) { mark(all[i]); track(all[i]); }
        if (scope !== document && scope.classList && scope.matches(SELECTOR)) { mark(scope); track(scope); }
        // Rows added into a scroller that is already there change what it holds.
        var holder = scope !== document && scope.closest ? scope.closest(SELECTOR) : null;
        if (holder) { mark(holder); track(holder); }
    }

    /* Capture, because `scroll` does not bubble. */
    document.addEventListener('scroll', function (e) {
        var el = e.target;
        if (el && el.classList && el.matches(SELECTOR)) mark(el);
    }, true);

    window.addEventListener('resize', function () { markAll(); });

    /* Content rendered after load — a table a Blazor page adds, or a re-render that
       replaced the scroller — is marked when it lands. Childlist only: the marks
       themselves are attribute changes, and watching those would loop. */
    function watch() {
        markAll();
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var added = records[i].addedNodes;
                for (var j = 0; j < added.length; j++) {
                    if (added[j].nodeType === 1) markAll(added[j]);
                }
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 22-scroll-timeline.js ──────────────────────────────────────────────── */
/* ── Scroll-driven states, released in WebKit ────────────────────────────────
   The folded page head and the back-to-top button are drawn by animations whose timeline is
   the position of a scroller. When the scroller stops overflowing — a filter leaves three
   rows — its timeline has no range, and the stylesheet's hold animation (55-page-structure.css,
   57-navigation-aids.css) releases the state in Chromium. WebKit keeps such an animation at
   the progress it last had, so a head folded by a long list stays folded and the button stays
   on a page with nothing to scroll.

   Browsers clamp a scroller's position when its content shrinks, which fires `scroll` on it;
   there, for a scroller that no longer overflows, each animation driven by it is restarted by
   taking its `animation` off for one style recalculation, and starts again from the
   timeline's state now. Where the timeline already released, nothing changes. Nothing is
   written that stays: no attribute, no property, no member.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    function fits(el) {
        return el.scrollHeight <= el.clientHeight + 1 && el.scrollWidth <= el.clientWidth + 1;
    }

    function restart(scroller) {
        var driven = document.getAnimations().filter(function (a) {
            return a.timeline && a.timeline.source === scroller && a.effect && a.effect.target;
        });
        // One on a pseudo-element is out of reach of a style attribute: a mark the stylesheet reads.
        var targets = [], holders = [];
        driven.forEach(function (a) {
            var t = a.effect.target, list = a.effect.pseudoElement ? holders : targets;
            if (list.indexOf(t) < 0) list.push(t);
        });
        targets.forEach(function (t) { t.style.animation = 'none'; });
        holders.forEach(function (t) { t.setAttribute('data-sedna-retime', ''); });
        // One style recalculation with the animations off.
        void document.documentElement.offsetWidth;
        targets.forEach(function (t) {
            t.style.removeProperty('animation');
            if (!t.getAttribute('style')) t.removeAttribute('style');
        });
        holders.forEach(function (t) { t.removeAttribute('data-sedna-retime'); });
    }

    /* Capture, because `scroll` does not bubble. */
    document.addEventListener('scroll', function (e) {
        var el = e.target === document ? document.scrollingElement : e.target;
        if (el && el.nodeType === 1 && fits(el)) restart(el);
    }, true);

})(window.sednaUi);

/* ── 22-selection.js ──────────────────────────────────────────────── */
/* ── Selection toolbar ───────────────────────────────────────────────────────
   Text the reader selects inside an element carrying
   `data-selection-toolbar="<id>"` shows the app's toolbar of that id over the
   selection — quote it, copy it, ask about it:

     <div class="chat" role="log" data-selection-toolbar="sel-bar">…messages…</div>
     <div class="selection-toolbar" id="sel-bar" popover="manual" role="toolbar" aria-label="Selected text">
       <button class="btn btn--sm btn--ghost" type="button" data-selection-action="quote">…Quote…</button>
       <button class="btn btn--sm btn--ghost" type="button" data-selection-action="explain">…Explain…</button>
     </div>

   A press on a `[data-selection-action]` control dispatches a bubbling
   `sedna-selection` on the toolbar with `action` (the attribute's value), `text`
   (what was selected), `item` (the `data-selection-item` of the element both ends
   of the selection sit in — a message's id — or null) and `source` (the id of the
   `data-selection-toolbar` element, or null), then closes the toolbar. What the
   action does is the app's.

   The toolbar opens once the selection is made — the pointer released, or a
   keyboard selection changed — and closes when the selection collapses or leaves
   the element, on Escape, on a scroll, and when focus leaves it; a resize places it
   again.
   Alt+F10 moves focus into an open toolbar, ← → Home End move inside it as in every
   toolbar (22-toolbar.js), and Escape gives focus back.

   ── Measured in JavaScript, by decision ──
   Everywhere else in the library a floating panel is placed by CSS anchor
   positioning and nothing is measured. That cannot place this one: a selection is
   a range of text, not an element, so there is nothing to carry an `anchor-name`
   and nothing for `position-area` to place against. So this part measures the
   selection's rectangle and writes `left` and `top` on the toolbar — above the
   selection, below it when there is no room above, clamped into the viewport —
   and `data-side` says which. It is an exception the owner accepted for this one
   case. As with an anchored menu (22-anchored.js), it is placed when it opens and
   closes on a scroll rather than following.

   The toolbar is a manual popover, so it is in the top layer above every z-index;
   a toolbar without a `popover` attribute is given one. A selection inside an open
   modal `<dialog>` needs its toolbar inside that dialog too, or it is inert.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var GAP = 8;            // between the selection and the toolbar
    var MARGIN = 8;         // between the toolbar and the viewport's edge

    var open = null;        // { bar, host, text, item, from, stop } while one is open
    var pressing = false;   // a pointer is down: a selection being dragged is not made yet

    function elementOf(node) {
        return node ? (node.nodeType === 1 ? node : node.parentElement) : null;
    }

    function hostOf(node) {
        var el = elementOf(node);
        return el && el.closest ? el.closest('[data-selection-toolbar]') : null;
    }

    function barOf(host) {
        var id = host.getAttribute('data-selection-toolbar');
        return id ? document.getElementById(id) : null;
    }

    function isOpen(bar) {
        return bar.matches(':popover-open');
    }

    // The selection as this part understands it, or null for none worth a toolbar.
    function read() {
        var sel = window.getSelection();
        if (!sel.rangeCount || sel.isCollapsed) return null;
        var host = hostOf(sel.anchorNode);
        if (!host || hostOf(sel.focusNode) !== host) return null;
        // A field's own selection is the field's, and its menu is the platform's.
        var active = document.activeElement;
        if (active && host.contains(active) && active.matches('input, textarea')) return null;

        var text = sel.toString();
        if (!text || !text.trim()) return null;
        var bar = barOf(host);
        if (!bar) return null;

        var range = sel.getRangeAt(0);
        var rect = range.getBoundingClientRect();
        if (!rect.width && !rect.height) {
            var rects = range.getClientRects();
            if (!rects.length) return null;
            rect = rects[0];
        }
        var common = elementOf(range.commonAncestorContainer);
        var item = common ? common.closest('[data-selection-item]') : null;
        return {
            host: host, bar: bar, text: text, rect: rect,
            item: item && host.contains(item) ? item.getAttribute('data-selection-item') : null
        };
    }

    function place(bar, rect) {
        // Parked at the origin first, so it is measured at its full width rather than
        // shrunk against whatever is left of the viewport where it last stood.
        bar.style.left = '0px';
        bar.style.top = '0px';
        // Placed in the viewport's pixels, and written in the bar's own, which a CSS zoom draws larger.
        var z = ui._.zoomOf(bar), w = bar.offsetWidth * z, h = bar.offsetHeight * z;
        var vw = document.documentElement.clientWidth, vh = document.documentElement.clientHeight;

        var side = 'top';
        var top = rect.top - GAP - h;
        if (top < MARGIN) { side = 'bottom'; top = rect.bottom + GAP; }
        // A selection taller than the screen leaves room on neither side: inside it, then.
        top = Math.max(MARGIN, Math.min(top, vh - MARGIN - h));
        var left = rect.left + rect.width / 2 - w / 2;
        left = Math.max(MARGIN, Math.min(left, vw - MARGIN - w));

        bar.style.left = Math.round(left / z) + 'px';
        bar.style.top = Math.round(top / z) + 'px';
        bar.setAttribute('data-side', side);
    }

    function show(found) {
        var bar = found.bar;
        if (open && open.bar !== bar) close(false);
        if (!bar.hasAttribute('popover')) bar.setAttribute('popover', 'manual');
        try { if (!isOpen(bar)) bar.showPopover(); } catch (e) { return; }
        place(bar, found.rect);

        var from = open && open.bar === bar ? open.from : null;
        if (open && open.stop) open.stop();
        open = {
            bar: bar, host: found.host, text: found.text, item: found.item, from: from,
            stop: ui._.layer.whenGone(found.host, function () { close(false); })
        };
    }

    // `restore` gives focus back to where it was before Alt+F10, when it is in the bar.
    function close(restore) {
        if (!open) return;
        var was = open;
        open = null;
        if (was.stop) was.stop();
        var inside = was.bar.contains(document.activeElement);
        if (isOpen(was.bar)) was.bar.hidePopover();
        if (restore && inside) {
            var back = was.from && was.from.isConnected && was.from !== document.body ? was.from : null;
            if (back) back.focus({ preventScroll: true });
            else document.activeElement.blur();
        }
    }

    function update() {
        var found = read();
        if (found) { show(found); return; }
        // Focus moved into the bar may take the selection with it; the text is kept.
        if (open && !open.bar.contains(document.activeElement)) close(false);
    }

    function controls(bar) { return ui._.toolbar.items(bar); }

    document.addEventListener('pointerdown', function (e) {
        if (open && open.bar.contains(e.target)) return;
        pressing = true;
    }, true);

    // A press in the toolbar would take the selection away before the click lands.
    document.addEventListener('mousedown', function (e) {
        if (open && open.bar.contains(e.target)) e.preventDefault();
    }, true);

    function released() {
        if (!pressing) return;
        pressing = false;
        // A zero delay: the selection a double or triple click makes is set after the
        // pointer is released.
        setTimeout(update, 0);
    }
    document.addEventListener('pointerup', released, true);
    document.addEventListener('pointercancel', released, true);

    document.addEventListener('selectionchange', function () {
        if (pressing) {
            if (open) {
                var sel = window.getSelection();
                if (!sel || sel.isCollapsed) close(false);
            }
            return;
        }
        update();
    });

    document.addEventListener('keydown', function (e) {
        if (!open || e.defaultPrevented || ui._.composing(e)) return;
        var bar = open.bar;

        if (e.key === 'Escape') {
            e.preventDefault();
            e.stopPropagation();
            close(true);
            return;
        }
        if (e.key === 'F10' && e.altKey) {
            var first = controls(bar)[0];
            if (!first) return;
            e.preventDefault();
            if (!bar.contains(document.activeElement)) open.from = document.activeElement;
            first.focus({ preventScroll: true });
            return;
        }
        // The arrows, Home and End inside it are the toolbar part's (22-toolbar.js).
    }, true);

    document.addEventListener('focusout', function (e) {
        if (!open || !open.bar.contains(e.target)) return;
        var to = e.relatedTarget;
        if (to && !open.bar.contains(to)) close(false);
    });

    document.addEventListener('click', function (e) {
        var control = e.target && e.target.closest ? e.target.closest('[data-selection-action]') : null;
        if (!control || !open || !open.bar.contains(control)) return;
        var was = open;
        var detail = {
            action: control.getAttribute('data-selection-action'),
            text: was.text,
            item: was.item,
            source: was.host.id || null
        };
        close(true);
        was.bar.dispatchEvent(new CustomEvent('sedna-selection', { bubbles: true, detail: detail }));
    });

    // Placed once, like an anchored menu: when the page moves under it, it closes.
    document.addEventListener('scroll', function (e) {
        if (!open) return;
        var t = e.target;
        if (t && t.nodeType === 1 && open.bar.contains(t)) return;
        close(false);
    }, true);
    // A resize moves the text under it, and the selection with it: placed again.
    window.addEventListener('resize', function () { if (open) update(); });

    ui.selection = {
        /* The open toolbar's selection — { text, item, source } — or null. */
        current: function () {
            return open ? { text: open.text, item: open.item, source: open.host.id || null } : null;
        },
        /* Closes the open toolbar, leaving the selection as it is. */
        close: function () { close(true); }
    };

})(window.sednaUi);

/* ── 22-toolbar.js ──────────────────────────────────────────────── */
/* ── Toolbars, delegated ─────────────────────────────────────────────────────
   Every element with role="toolbar" is one tab stop, and the arrow keys move between
   its controls: the keyboard half of the toolbar pattern, which the role promises and
   markup cannot give. Nothing is added to the markup.

     <div class="chat-actions" role="toolbar" aria-label="Message actions">
       <button class="btn btn--icon" type="button" aria-label="Copy">…</button>
       <button class="btn btn--icon" type="button" aria-label="Retry">…</button>
     </div>

   · Tab enters the toolbar on the control last used — the first, to begin with — and
     leaves it on the next Tab: the other controls carry tabindex="-1", which this
     writes and keeps, so a render the app makes does not need to know of it.
   · Left and Right move to the next and the previous control, wrapping at the ends and
     mirrored right to left; with aria-orientation="vertical" it is Up and Down instead.
     Home and End go to the first and the last.
   · Alt, Ctrl and Meta with a key are the browser's and are left alone.
   · A control that keeps the arrow keys for itself — a text field, a slider, a list —
     keeps them, and a key it cannot use at the end of its text leaves the toolbar.
   · A disabled control, one that is not shown — `hidden`, `aria-hidden`, `display: none`,
     `visibility: hidden`, however the app hides it — and a control inside a menu, a popover or
     a dialog the toolbar holds are not stops. An `aria-disabled` one is: it can be
     reached and says why it does nothing.
   · There is always one stop. When the control holding it is disabled, hidden or removed — an
     undo button does all three — the stop moves to the first control that can take it, as the
     toolbar changes: its children, and the `disabled`, `hidden`, `aria-hidden`, `class` and
     `style` of what is inside it are watched — the last two only on a control or on what holds one.

   A rich-text editor's toolbar is the editor's own and is left to 44-editor.js. The
   selection toolbar (22-selection.js) uses `ui._.toolbar.items` for the control it
   opens on and takes its arrows from here.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var BAR = '[role="toolbar"]';
    var CONTROL = 'button, [href], input:not([type="hidden"]), select, textarea, summary, [role="button"], [tabindex]';
    // What a toolbar holds that is not part of its row: the list a button opens.
    var OWN = '.menu, [role="menu"], [popover], dialog, ' + BAR;

    var kept = new WeakMap();      // the stop last used in each toolbar
    var watched = new WeakSet();   // the toolbars being watched for a change in their controls
    var pending = new Set();       // toolbars to settle once the change in hand is done

    /* A rich-text editor draws its own toolbar and keeps its own keys. */
    function owned(bar) { return !!bar.closest('[data-editor]'); }

    function inRow(bar, el) {
        for (var p = el.parentElement; p && p !== bar; p = p.parentElement) {
            if (p.matches(OWN)) return false;
        }
        return true;
    }

    /* The controls of `bar` that are stops: in order, not disabled, not nested in a list
       of their own. `shown` leaves out one that is not rendered, as a key can only land on
       what is there. */
    function items(bar, shown) {
        var out = [], all = bar.querySelectorAll(CONTROL);
        for (var i = 0; i < all.length; i++) {
            var c = all[i];
            if (c.disabled || !inRow(bar, c)) continue;
            if (shown !== false && (!c.getClientRects().length || c.closest('[aria-hidden="true"]') || getComputedStyle(c).visibility === 'hidden')) continue;
            out.push(c);
        }
        return out;
    }

    function setStop(bar, stop) {
        var all = items(bar, false);
        for (var i = 0; i < all.length; i++) {
            var on = all[i] === stop;
            if (on) { if (all[i].getAttribute('tabindex') !== '0') all[i].setAttribute('tabindex', '0'); }
            else if (all[i].getAttribute('tabindex') !== '-1') all[i].setAttribute('tabindex', '-1');
        }
        kept.set(bar, stop);
    }

    /* One stop in `bar`: the one last used while it is still there, else the first. */
    function rove(bar) {
        if (owned(bar)) return;
        watch(bar);
        var list = items(bar), last = kept.get(bar);
        var stop = last && list.indexOf(last) !== -1 ? last : list[0];
        // A toolbar whose controls are all hidden for now — message actions that show on hover —
        // still has one stop, so they are not all tabbable the moment they appear.
        if (!stop) {
            var all = items(bar, false);
            stop = last && all.indexOf(last) !== -1 ? last : all[0];
        }
        if (stop) setStop(bar, stop);
    }

    /* A toolbar's controls change under it — disabled, hidden, taken away — and the stop has
       to follow, or every control is left at -1 and Tab cannot enter. Changes arrive together,
       so each toolbar settles once. The tab stops are written outside the filter, so this
       does not hear itself. */
    function changes(r) {
        if (r.type !== 'attributes') return true;
        if (r.attributeName !== 'class' && r.attributeName !== 'style') return true;
        var t = r.target;
        return t.nodeType === 1 && (t.matches(CONTROL) || !!t.querySelector(CONTROL));
    }

    function watch(bar) {
        if (watched.has(bar)) return;
        watched.add(bar);
        new MutationObserver(function (records) {
            // A class or a style only changes a stop when it is on a control or on something that holds
            // one (a group a render hides); on an icon or a word inside a control it changes nothing.
            if (!records.some(changes)) return;
            pending.add(bar);
            Promise.resolve().then(function () {
                pending.forEach(function (b) { if (b.isConnected) rove(b); });
                pending.clear();
            });
        }).observe(bar, {
            childList: true, subtree: true, attributes: true,
            attributeFilter: ['disabled', 'hidden', 'aria-hidden', 'class', 'style']
        });
    }

    function roveAll(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var bars = scope.querySelectorAll(BAR);
        for (var i = 0; i < bars.length; i++) rove(bars[i]);
        if (scope !== document && scope.matches && scope.matches(BAR)) rove(scope);
        var holder = scope !== document && scope.closest ? scope.closest(BAR) : null;
        if (holder) rove(holder);
    }

    ui._.toolbar = { items: items };

    document.addEventListener('focusin', function (e) {
        var bar = e.target instanceof Element ? e.target.closest(BAR) : null;
        if (!bar || owned(bar)) return;
        var list = items(bar);
        if (list.indexOf(e.target) !== -1) setStop(bar, e.target);
    });

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey) return;
        if (!(e.target instanceof Element)) return;
        var bar = e.target.closest(BAR);
        if (!bar || owned(bar)) return;
        var list = items(bar), at = list.indexOf(e.target);
        if (at < 0) return;

        var vertical = bar.getAttribute('aria-orientation') === 'vertical';
        var rtl = getComputedStyle(bar).direction === 'rtl';
        var next = vertical ? 'ArrowDown' : rtl ? 'ArrowLeft' : 'ArrowRight';
        var prev = vertical ? 'ArrowUp' : rtl ? 'ArrowRight' : 'ArrowLeft';
        var to = -1;
        if (e.key === next) to = at + 1;
        else if (e.key === prev) to = at - 1;
        else if (e.key === 'Home') to = 0;
        else if (e.key === 'End') to = list.length - 1;
        else return;

        // A field keeps its own keys; one it cannot use is not a move, nor a scroll of the page.
        if (ui._.keepsKeys(e.target)) {
            if (ui._.keyIdle(e.target, e.key)) e.preventDefault();
            return;
        }
        e.preventDefault();
        list[(to + list.length) % list.length].focus();
    });

    function start() {
        roveAll();
        // A toolbar that arrives later, or controls that arrive in one: childlist only.
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var added = records[i].addedNodes;
                for (var j = 0; j < added.length; j++) {
                    if (added[j].nodeType === 1) roveAll(added[j]);
                }
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();

})(window.sednaUi);

/* ── 22-tree.js ──────────────────────────────────────────────── */
/* ── Tree, delegated ─────────────────────────────────────────────────────────
   The keyboard and the state behind a `.tree`: an ARIA tree the app writes as nested
   lists.

     <ul class="tree" role="tree" aria-label="Teams" aria-multiselectable="true">
       <li role="treeitem" aria-expanded="false" aria-selected="false" data-value="ops" tabindex="0">
         <span class="tree-row">…<span class="tree-label">Operations</span></span>
         <ul role="group">…</ul>
       </li>
       <li role="treeitem" aria-expanded="false" data-tree-lazy data-value="archive" tabindex="-1">…</li>
     </ul>

   What an item can do is what it carries: `aria-expanded` opens, `aria-selected` is
   picked, `aria-checked` is ticked — `mixed` for a branch partly ticked — and
   `aria-disabled="true"` is reached but not changed. `aria-multiselectable` on the tree
   picks several. `data-value` is what an event names an item by, else its label;
   `data-label` overrides the label typeahead and a tree select read, else
   `.tree-label`, else the row's text.

   ONE TAB STOP. The tree is entered at one item, `tabindex="0"`, and every other item
   is `tabindex="-1"`; the script moves the 0 as the keyboard moves, and writes the
   -1s itself for items an app rendered without one.

     ↓ ↑                next and previous visible item
     → (← in RTL)       opens a closed branch, else goes to its first child
     ← (→ in RTL)       closes an open branch, else goes to its parent
     Home End           first and last visible item
     *                  opens every branch beside the item
     a letter           typeahead: the next item whose label starts with it
     Space              ticks or picks the item; in a multiselectable tree, toggles it
     Enter              follows the row's link, else does what Space does, else opens or
                        closes the branch
     Shift+↓ ↑          in a multiselectable tree, moves and toggles the item reached
     Ctrl+A (⌘A)        in a multiselectable tree, picks every visible item

   A click on `.tree-toggle` opens or closes; a click elsewhere on the row does what
   Space does, or opens a branch that has nothing to pick.

   THE SCRIPT HOLDS THE STATE, AND SAYS SO. It writes aria-expanded, aria-selected,
   aria-checked, aria-busy and tabindex on the app's items — attributes a render leaves
   alone while the app's own value for them does not change — and dispatches a bubbling
   event on the item after each change, so a Blazor app keeps its own copy:

     sedna-tree-expand     { item, lazy }               a branch opened
     sedna-tree-collapse   { item, lazy: false }        a branch closed
     sedna-tree-select     { item, selected, items }    picked or unpicked; `items` is
                                                        every value picked in the tree
     sedna-tree-check      { item, selected, items }    ticked or unticked; the ticks
                                                        have already gone down to its
                                                        children and up to its parents,
                                                        and `items` is every value ticked

   CHILDREN ON DEMAND. A branch whose children are not in the page yet carries
   `data-tree-lazy` and `aria-expanded="false"`. Opening it sets `aria-busy="true"` —
   the caret becomes a spinner — and sends sedna-tree-expand with `lazy: true`; the app
   renders the `role="group"` with the children and drops `data-tree-lazy`, and the busy
   state lifts as either lands.

   MOVING ITEMS is 26-drag.js, through its own attributes: `data-drag-zone` on a
   `role="group"` (or the tree), `data-drag-item` on its items. An item that drags from
   itself takes Space and Enter for the drag, as every drag item does; give it a
   `[data-drag-handle]` to keep them for picking. While a drag is under way the arrow
   keys are the drag's.

   In a combo field's panel — a tree select — the keyboard stays in the field's input
   and 23-combo.js drives the tree through `ui._.tree`.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var typed = new WeakMap();
    var loading = [];


    function isItem(el) { return !!el && el.nodeType === 1 && el.getAttribute('role') === 'treeitem'; }
    function treeOf(el) { return el && el.closest ? el.closest('[role="tree"]') : null; }
    function inCombo(tree) { return !!tree.closest('.form-combo-panel'); }

    function groupOf(item) {
        for (var c = item.firstElementChild; c; c = c.nextElementSibling) {
            if (c.getAttribute('role') === 'group') return c;
        }
        return null;
    }

    function childrenOf(item) {
        var group = groupOf(item);
        return group ? Array.from(group.children).filter(isItem) : [];
    }

    function parentOf(item) {
        var group = item.parentElement;
        if (!group || group.getAttribute('role') !== 'group') return null;
        var parent = group.parentElement && group.parentElement.closest('[role="treeitem"]');
        return parent && treeOf(parent) === treeOf(item) ? parent : null;
    }

    function topItems(tree) { return Array.from(tree.children).filter(isItem); }

    function itemsOf(tree) {
        return Array.from(tree.querySelectorAll('[role="treeitem"]')).filter(function (i) { return treeOf(i) === tree; });
    }

    function rowOf(item) {
        for (var c = item.firstElementChild; c; c = c.nextElementSibling) {
            if (c.classList.contains('tree-row')) return c;
        }
        return null;
    }

    function labelEl(item) {
        var row = rowOf(item);
        return (row && row.querySelector('.tree-label')) || row || item;
    }

    function labelOf(item) {
        return item.hasAttribute('data-label') ? item.getAttribute('data-label') : labelEl(item).textContent.trim();
    }

    function valueOf(item) { return item.hasAttribute('data-value') ? item.getAttribute('data-value') : labelOf(item); }

    function expandable(item) { return item.hasAttribute('aria-expanded'); }
    function expanded(item) { return item.getAttribute('aria-expanded') === 'true'; }
    function disabled(item) { return item.getAttribute('aria-disabled') === 'true'; }
    function selectable(item) { return item.hasAttribute('aria-selected'); }
    function selected(item) { return item.getAttribute('aria-selected') === 'true'; }
    function checkable(item) { return item.hasAttribute('aria-checked'); }
    function multi(tree) { return tree.getAttribute('aria-multiselectable') === 'true'; }

    function rtl(tree) {
        return getComputedStyle(tree).direction === 'rtl';
    }

    /* Every item the reader can see, in order: not filtered out, and inside no closed
       branch. */
    function visible(tree) {
        var out = [];
        (function walk(list) {
            list.forEach(function (item) {
                if (item.hidden) return;
                out.push(item);
                if (expanded(item)) walk(childrenOf(item));
            });
        })(topItems(tree));
        return out;
    }

    function send(el, name, detail) {
        el.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true, detail: detail }));
    }

    // ── The tab stop ───────────────────────────────────────────────────────

    /* Exactly one visible item is `tabindex="0"`: the one already marked, else the
       first picked, else the first. A tree select's items are never focused. */
    function settleStop(tree) {
        if (inCombo(tree)) return;
        var all = itemsOf(tree);
        if (!all.length) return;
        var rows = visible(tree);
        var stop = rows.filter(function (i) { return i.getAttribute('tabindex') === '0'; })[0]
            || rows.filter(selected)[0] || rows[0];
        all.forEach(function (i) {
            var want = i === stop ? '0' : '-1';
            if (i.getAttribute('tabindex') !== want) i.setAttribute('tabindex', want);
        });
    }

    function focusItem(tree, item, options) {
        itemsOf(tree).forEach(function (i) {
            var want = i === item ? '0' : '-1';
            if (i.getAttribute('tabindex') !== want) i.setAttribute('tabindex', want);
        });
        item.focus(options);
    }

    // ── Opening ────────────────────────────────────────────────────────────

    function setExpanded(item, open) {
        if (!expandable(item) || expanded(item) === open) return false;
        var tree = treeOf(item);
        item.setAttribute('aria-expanded', String(open));

        var lazy = open && item.hasAttribute('data-tree-lazy');
        if (lazy && item.getAttribute('aria-busy') !== 'true') {
            item.setAttribute('aria-busy', 'true');
            loading.push(item);
        }

        // Closing the branch the keyboard is in hands the keyboard to the branch.
        if (!open && tree && !inCombo(tree)) {
            var group = groupOf(item);
            if (group && group.contains(document.activeElement)) focusItem(tree, item);
            settleStop(tree);
        }
        if (open) send(item, 'sedna-tree-expand', { item: valueOf(item), lazy: lazy });
        else send(item, 'sedna-tree-collapse', { item: valueOf(item), lazy: false });
        return true;
    }

    /* A branch's children have landed, or the app says there are none. */
    function settleLoading() {
        loading = loading.filter(function (item) {
            if (!item.isConnected) return false;
            if (item.hasAttribute('data-tree-lazy') && !childrenOf(item).length) return true;
            item.removeAttribute('aria-busy');
            return false;
        });
    }

    /* → and ← on `item`, mirrored in RTL: opens or closes it, or returns the item the
       keyboard goes to next. */
    function step(item, key) {
        var tree = treeOf(item);
        var forward = rtl(tree) ? 'ArrowLeft' : 'ArrowRight';
        if (key === forward) {
            if (expandable(item) && !expanded(item)) { setExpanded(item, true); return null; }
            if (expanded(item)) return childrenOf(item).filter(function (c) { return !c.hidden; })[0] || null;
            return null;
        }
        if (expanded(item)) { setExpanded(item, false); return null; }
        return parentOf(item);
    }

    // ── Picking ────────────────────────────────────────────────────────────

    function selectedValues(tree) {
        return itemsOf(tree).filter(selected).map(valueOf);
    }

    function checkedValues(tree) {
        return itemsOf(tree).filter(function (i) { return i.getAttribute('aria-checked') === 'true'; }).map(valueOf);
    }

    function setSelected(item, on) {
        var tree = treeOf(item);
        if (!tree || !selectable(item)) return false;
        if (on && !multi(tree)) {
            itemsOf(tree).forEach(function (i) {
                if (i !== item && selected(i)) i.setAttribute('aria-selected', 'false');
            });
        }
        if (selected(item) === on) return false;
        item.setAttribute('aria-selected', String(on));
        send(item, 'sedna-tree-select', { item: valueOf(item), selected: on, items: selectedValues(tree) });
        return true;
    }

    /* What a parent's tick is, from its children's: all ticked, none ticked, or mixed. */
    function mixOf(parent) {
        var kids = childrenOf(parent).filter(checkable);
        if (!kids.length) return parent.getAttribute('aria-checked');
        var on = 0, off = 0;
        kids.forEach(function (k) {
            var state = k.getAttribute('aria-checked');
            if (state === 'true') on++;
            else if (state === 'false') off++;
        });
        return on === kids.length ? 'true' : off === kids.length ? 'false' : 'mixed';
    }

    /* Ticks or unticks `item` and every enabled item under it, then works each parent's
       tick out again on the way up. */
    function setChecked(item, on) {
        var tree = treeOf(item);
        if (!tree || !checkable(item)) return false;
        var state = on ? 'true' : 'false';
        if (item.getAttribute('aria-checked') === state && childrenOf(item).every(function (c) {
            return !checkable(c) || disabled(c) || c.getAttribute('aria-checked') === state;
        })) return false;

        item.setAttribute('aria-checked', state);
        Array.from(item.querySelectorAll('[role="treeitem"][aria-checked]')).forEach(function (d) {
            if (!disabled(d) && d.getAttribute('aria-checked') !== state) d.setAttribute('aria-checked', state);
        });
        for (var p = parentOf(item); p && checkable(p); p = parentOf(p)) {
            var mix = mixOf(p);
            if (p.getAttribute('aria-checked') !== mix) p.setAttribute('aria-checked', mix);
        }
        send(item, 'sedna-tree-check', { item: valueOf(item), selected: on, items: checkedValues(tree) });
        return true;
    }

    /* What Space does: ticks a checkable item, picks a selectable one — toggling it in a
       multiselectable tree. Returns whether the item had anything to pick. */
    function pick(item) {
        if (disabled(item)) return checkable(item) || selectable(item);
        if (checkable(item)) { setChecked(item, item.getAttribute('aria-checked') !== 'true'); return true; }
        if (selectable(item)) {
            var tree = treeOf(item);
            setSelected(item, multi(tree) ? !selected(item) : true);
            return true;
        }
        return false;
    }

    /* What a tree select shows as its picks: the items picked, or for a tree that ticks,
       each ticked item whose parent is not ticked too — a whole branch is one pick. */
    function picked(tree) {
        var items = itemsOf(tree);
        if (items.some(checkable)) {
            return items.filter(function (i) {
                if (i.getAttribute('aria-checked') !== 'true') return false;
                var p = parentOf(i);
                return !(p && p.getAttribute('aria-checked') === 'true');
            });
        }
        return items.filter(selected);
    }

    /* Where a tree select hides what does not match its query: an item stays while it
       or anything under it matches, and a branch holding a match opens. */
    function filter(tree, query) {
        var items = itemsOf(tree);
        if (!query) {
            items.forEach(function (i) { if (i.hidden) i.hidden = false; });
            return;
        }
        // Deepest first, so each item's children are settled before it is.
        for (var n = items.length - 1; n >= 0; n--) {
            var item = items[n];
            var under = childrenOf(item).some(function (c) { return !c.hidden; });
            var keep = under || ui._.holds(query, labelOf(item)) >= 0;
            if (item.hidden === keep) item.hidden = !keep;
            if (under) setExpanded(item, true);
        }
    }

    function sameOwner(item, tree) { return !!item && treeOf(item) === tree; }

    ui._.tree = {
        items: itemsOf,
        visible: visible,
        labelEl: labelEl,
        labelOf: labelOf,
        valueOf: valueOf,
        rowOf: rowOf,
        step: step,
        pick: pick,
        picked: picked,
        setExpanded: setExpanded,
        setSelected: setSelected,
        setChecked: setChecked,
        filter: filter,
        disabled: disabled
    };

    // ── Delegated handlers ─────────────────────────────────────────────────

    document.addEventListener('focusin', function (e) {
        var item = e.target;
        if (!isItem(item)) return;
        var tree = treeOf(item);
        if (!tree || inCombo(tree) || item.getAttribute('tabindex') === '0') return;
        itemsOf(tree).forEach(function (i) {
            var want = i === item ? '0' : '-1';
            if (i.getAttribute('tabindex') !== want) i.setAttribute('tabindex', want);
        });
    });

    // The toggle of a row that is a link opens the branch and goes nowhere. Captured, so the link is
    // cancelled before the app's router hears it.
    document.addEventListener('click', function (e) {
        var toggle = e.target instanceof Element ? e.target.closest('.tree-row .tree-toggle') : null;
        if (toggle && toggle.closest('a[href]') && treeOf(toggle.closest('[role="treeitem"]'))) e.preventDefault();
    }, true);

    document.addEventListener('click', function (e) {
        var target = e.target;
        if (!(target instanceof Element)) return;
        var row = target.closest('.tree-row');
        var item = row && row.parentElement;
        if (!isItem(item)) return;
        var tree = treeOf(item);
        // A field in the row, where its name is edited, keeps the focus.
        if (!tree || target.closest('[data-name-edit]')) return;

        if (!inCombo(tree) && document.activeElement !== item) focusItem(tree, item, { preventScroll: true });
        if (target.closest('.tree-toggle')) { setExpanded(item, !expanded(item)); return; }
        if (pick(item)) return;
        if (expandable(item) && !target.closest('a[href]')) setExpanded(item, !expanded(item));
    });

    /* An item that drags from itself — no handle, or one for the pointer alone: Space and
       Enter are the drag's. */
    function dragsItself(item) {
        if (!item.hasAttribute('data-drag-item')) return false;
        var handles = item.querySelectorAll('[data-drag-handle]');
        for (var i = 0; i < handles.length; i++) {
            if (handles[i].closest('[data-drag-item]') === item && handles[i].getAttribute('data-drag-handle') !== 'pointer') return false;
        }
        return true;
    }

    document.addEventListener('keydown', function (e) {
        var item = e.target;
        if (!isItem(item) || ui._.composing(e) || e.altKey) return;
        var tree = treeOf(item);
        if (!tree || inCombo(tree)) return;
        if (ui.drag && ui.drag.active && ui.drag.active() !== null) return;

        var rows = visible(tree), at = rows.indexOf(item), to = null;
        var key = e.key;

        if (e.ctrlKey || e.metaKey) {
            if ((key === 'a' || key === 'A') && multi(tree)) {
                e.preventDefault();
                rows.forEach(function (i) { if (!disabled(i)) setSelected(i, true); });
            }
            return;
        }

        switch (key) {
            case 'ArrowDown': to = rows[at + 1]; break;
            case 'ArrowUp': to = rows[at - 1]; break;
            case 'Home': to = rows[0]; break;
            case 'End': to = rows[rows.length - 1]; break;
            case 'ArrowRight':
            case 'ArrowLeft':
                e.preventDefault();
                to = step(item, key);
                if (!to) { settleStop(tree); return; }
                break;
            case '*':
                e.preventDefault();
                (parentOf(item) ? childrenOf(parentOf(item)) : topItems(tree)).forEach(function (i) { setExpanded(i, true); });
                return;
            case ' ':
                if (dragsItself(item)) return;
                e.preventDefault();
                pick(item);
                return;
            case 'Enter':
                if (dragsItself(item)) return;
                var row = rowOf(item);
                var link = row && (row.matches('a[href]') ? row : row.querySelector('a[href]'));
                e.preventDefault();
                // The link's own click reaches the handler above, which picks the item.
                if (link) { link.click(); return; }
                if (!pick(item) && expandable(item)) setExpanded(item, !expanded(item));
                return;
            default:
                if (key.length !== 1) return;
                var state = typed.get(tree);
                if (!state) { state = {}; typed.set(tree, state); }
                to = ui._.typeahead(state, key, rows, item, labelOf);
                if (!to) return;
        }

        if (!sameOwner(to, tree)) return;
        e.preventDefault();
        focusItem(tree, to);
        if (e.shiftKey && multi(tree) && (key === 'ArrowDown' || key === 'ArrowUp') && !disabled(to)) {
            setSelected(to, !selected(to));
        }
    });

    /* After a render: new trees get their tab stop, a stop that went with its item is
       given back, and a branch whose children have arrived stops spinning. Attributes
       are not observed but `data-tree-lazy`, so the tabindex this writes does not wake
       it again. */
    function sweep() {
        Array.from(document.querySelectorAll('[role="tree"]')).forEach(settleStop);
        settleLoading();
    }

    var queued = false;
    new MutationObserver(function () {
        if (queued) return;
        queued = true;
        Promise.resolve().then(function () { queued = false; sweep(); });
    }).observe(document.documentElement, {
        childList: true, subtree: true, attributes: true, attributeFilter: ['data-tree-lazy']
    });
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', sweep);
    else sweep();

})(window.sednaUi);

/* ── 23-colour.js ──────────────────────────────────────────────── */
/* ── Colour picker: the area, the hue and the alpha slider write the app's field ──
   `.form-color-picker` (45-colour-picker.css) is markup the app writes; this part
   keeps its pieces and the app's value field on one colour:

     [data-color-picker]       the picker
     [data-color-area]         the saturation and brightness area, a `role="slider"`
     [data-color-hue]          a native range, 0 to 360
     [data-color-alpha]        a native range, 0 to 100 — leave it out for an opaque colour
     [data-color-value]        the app's field: a text input, or an `input type="color"`,
                               which holds no opacity. More than one may be given.
     [data-color-channel]      optional number inputs, "r", "g" or "b" (0 to 255), "a" (0 to 100)

   The colour starts as the first `[data-color-value]` that parses. A text field takes
   `#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa` and `rgb()` / `rgba()`, and is written as
   lower-case hex — eight digits below full opacity — or, with `data-color-format="rgb"`,
   as `rgb(r g b)` / `rgb(r g b / a)`.

   ── The events are the field's ──
   As the reader drags over the area or presses a key on it, the field's value is written
   and an `input` is dispatched on it; a drag's end and each key press dispatch `change`.
   A slider's own `input` and `change` are passed on to the field the same way, so
   `@bind` and `@bind:event="oninput"` on the field both work and nothing else needs one.
   Typing in a field moves the area and the sliders as soon as what is typed parses, and
   on `change` the field is rewritten in its format — or back to the last colour, if it
   does not parse — before a binding reads it.

   ── The keyboard ──
   On the area the arrows move the thumb by one per cent, ten with Shift: left and right
   are saturation, up and down brightness, physical in either direction as the picture is.
   Home and End go to no and full saturation, Page Up and Page Down to full and no
   brightness. The sliders are native ranges and keep their own keys.

   The area's `aria-valuenow` is the saturation; its `aria-valuetext` is the app's
   `data-color-valuetext`, with `{h}`, `{s}`, `{v}`, `{a}` and `{hex}` filled in, or the
   hex value when the app gives none — no word here is the script's.

   It follows every `input`, `reset` and a render that adds a picker. A value a binding
   writes from code without an event is read before the reader's next move on the picker, so a
   drag or a key starts from the colour the field holds, and is drawn after the next render
   that adds or removes markup; dispatch an `input` event on the field to draw it at once.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var PICKER = '[data-color-picker]';
    var states = new WeakMap();
    var seen = new WeakMap();   // a value field -> the text its picker last read from it or wrote in it
    var writing = false;
    var drag = null;

    function clamp(n, lo, hi) { return n < lo ? lo : n > hi ? hi : n; }

    function hsvToRgb(h, s, v) {
        var f = function (n) {
            var k = (n + h / 60) % 6;
            return Math.round((v - v * s * Math.max(0, Math.min(k, 4 - k, 1))) * 255);
        };
        return [f(5), f(3), f(1)];
    }

    function rgbToHsv(r, g, b) {
        r /= 255; g /= 255; b /= 255;
        var max = Math.max(r, g, b), min = Math.min(r, g, b), d = max - min, h = 0;
        if (d) {
            if (max === r) h = ((g - b) / d) % 6;
            else if (max === g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h *= 60;
            if (h < 0) h += 360;
        }
        return { h: h, s: max ? d / max : 0, v: max };
    }

    function hex2(n) { var s = Math.round(n).toString(16); return s.length < 2 ? '0' + s : s; }

    function channel(text, max) {
        var t = String(text).trim(), pct = /%$/.test(t);
        var n = parseFloat(t);
        if (isNaN(n)) return NaN;
        return clamp(pct ? n / 100 * max : n, 0, max);
    }

    // { r, g, b, a } from what a reader may type, or null.
    function parse(text) {
        var t = String(text || '').trim().toLowerCase(), m;
        if ((m = /^#?([0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$/.exec(t))) {
            var x = m[1];
            if (x.length < 5) x = x.replace(/./g, '$&$&');
            return {
                r: parseInt(x.slice(0, 2), 16), g: parseInt(x.slice(2, 4), 16), b: parseInt(x.slice(4, 6), 16),
                a: x.length === 8 ? parseInt(x.slice(6, 8), 16) / 255 : 1
            };
        }
        if ((m = /^rgba?\(\s*([^)]*)\)$/.exec(t))) {
            var parts = m[1].split(/\s*[,/]\s*|\s+/);
            if (parts.length < 3 || parts.length > 4) return null;
            var r = channel(parts[0], 255), g = channel(parts[1], 255), b = channel(parts[2], 255);
            var a = parts.length > 3 ? channel(parts[3], 1) : 1;
            if (isNaN(r) || isNaN(g) || isNaN(b) || isNaN(a)) return null;
            return { r: Math.round(r), g: Math.round(g), b: Math.round(b), a: a };
        }
        return null;
    }

    function rgbOf(st) { return hsvToRgb(st.h, st.s, st.v); }

    function alphaText(a) { return String(Math.round(a * 100) / 100); }

    function hexOf(rgb, a, opaque) {
        var s = '#' + hex2(rgb[0]) + hex2(rgb[1]) + hex2(rgb[2]);
        return opaque || a >= 1 ? s : s + hex2(a * 255);
    }

    function format(input, st) {
        var rgb = rgbOf(st);
        if (input.type === 'color') return hexOf(rgb, 1, true);
        if (input.getAttribute('data-color-format') === 'rgb') {
            var body = rgb[0] + ' ' + rgb[1] + ' ' + rgb[2];
            return st.a >= 1 ? 'rgb(' + body + ')' : 'rgb(' + body + ' / ' + alphaText(st.a) + ')';
        }
        return hexOf(rgb, st.a);
    }

    function own(picker, sel) {
        var out = [], all = picker.querySelectorAll(sel);
        for (var i = 0; i < all.length; i++) if (all[i].closest(PICKER) === picker) out.push(all[i]);
        return out;
    }

    function stateOf(picker) {
        var st = states.get(picker);
        if (!st) {
            st = { h: 0, s: 1, v: 1, a: 1 };
            states.set(picker, st);
        }
        // The first field whose text is news and parses has the colour, at the start and after
        // code wrote one.
        var fields = own(picker, '[data-color-value]').filter(news), taken = false;
        for (var i = 0; i < fields.length; i++) {
            seen.set(fields[i], fields[i].value);
            var c = taken ? null : parse(fields[i].value);
            if (!c) continue;
            if (fields[i].type === 'color') c.a = st.a;
            set(st, c);
            taken = true;
        }
        return st;
    }

    function news(field) { return seen.get(field) !== field.value; }

    // Takes a parsed colour into the state, keeping the hue where the colour has none —
    // a grey or black — so dragging back out of a corner does not jump to red.
    function set(st, c) {
        var hsv = rgbToHsv(c.r, c.g, c.b);
        if (hsv.s > 0 && hsv.v > 0) st.h = hsv.h;
        st.s = hsv.s;
        st.v = hsv.v;
        st.a = clamp(c.a, 0, 1);
    }

    function fill(template, st, hex) {
        return template
            .replace(/\{h\}/g, String(Math.round(st.h)))
            .replace(/\{s\}/g, String(Math.round(st.s * 100)))
            .replace(/\{v\}/g, String(Math.round(st.v * 100)))
            .replace(/\{a\}/g, String(Math.round(st.a * 100)))
            .replace(/\{hex\}/g, function () { return hex; });
    }

    // Writes the state everywhere but `skip` (the field the reader is typing in), and
    // returns the value fields and channels whose value changed.
    function render(picker, skip) {
        var st = stateOf(picker), rgb = rgbOf(st), changed = [], i;
        var opaque = 'rgb(' + rgb[0] + ' ' + rgb[1] + ' ' + rgb[2] + ')';
        var style = picker.style;
        style.setProperty('--picker-hue', String(Math.round(st.h * 10) / 10));
        style.setProperty('--picker-x', (Math.round(st.s * 1000) / 10) + '%');
        style.setProperty('--picker-y', (Math.round((1 - st.v) * 1000) / 10) + '%');
        style.setProperty('--picker-opaque', opaque);
        style.setProperty('--picker-color', 'rgb(' + rgb[0] + ' ' + rgb[1] + ' ' + rgb[2] + ' / ' + alphaText(st.a) + ')');

        var hex = hexOf(rgb, st.a);
        var areas = own(picker, '[data-color-area]');
        for (i = 0; i < areas.length; i++) {
            var area = areas[i], tpl = area.getAttribute('data-color-valuetext');
            if (!area.hasAttribute('aria-valuemin')) area.setAttribute('aria-valuemin', '0');
            if (!area.hasAttribute('aria-valuemax')) area.setAttribute('aria-valuemax', '100');
            area.setAttribute('aria-valuenow', String(Math.round(st.s * 100)));
            area.setAttribute('aria-valuetext', tpl ? fill(tpl, st, hex) : hex);
        }

        var hues = own(picker, '[data-color-hue]');
        for (i = 0; i < hues.length; i++) if (hues[i] !== skip) hues[i].value = String(Math.round(st.h));
        var alphas = own(picker, '[data-color-alpha]');
        for (i = 0; i < alphas.length; i++) if (alphas[i] !== skip) alphas[i].value = String(Math.round(st.a * 100));

        var channels = own(picker, '[data-color-channel]');
        for (i = 0; i < channels.length; i++) {
            var ch = channels[i], which = ch.getAttribute('data-color-channel');
            if (ch === skip) continue;
            var v = which === 'a' ? Math.round(st.a * 100) : rgb['rgb'.indexOf(which)];
            if (v === undefined) continue;
            if (ch.value !== String(v)) { ch.value = String(v); changed.push(ch); }
        }

        var fields = own(picker, '[data-color-value]');
        for (i = 0; i < fields.length; i++) {
            if (fields[i] === skip) continue;
            var text = format(fields[i], st);
            if (fields[i].value !== text) { fields[i].value = text; changed.push(fields[i]); }
            seen.set(fields[i], fields[i].value);
        }
        return changed;
    }

    function dispatch(list, type) {
        writing = true;
        try {
            for (var i = 0; i < list.length; i++) list[i].dispatchEvent(new Event(type, { bubbles: true }));
        } finally { writing = false; }
    }

    function valueFields(picker) {
        return own(picker, '[data-color-value]').concat(own(picker, '[data-color-channel]'));
    }

    function disabled(el) {
        return el.getAttribute('aria-disabled') === 'true' || el.getAttribute('aria-readonly') === 'true';
    }

    // ── The area ──

    function moveTo(area, x, y) {
        var picker = area.closest(PICKER);
        if (!picker) return [];
        var r = area.getBoundingClientRect();
        if (!r.width || !r.height) return [];
        var st = stateOf(picker);
        st.s = clamp((x - r.left) / r.width, 0, 1);
        st.v = clamp(1 - (y - r.top) / r.height, 0, 1);
        return render(picker);
    }

    function onPointerDown(e) {
        if (e.button !== 0) return;
        var area = e.target.closest && e.target.closest('[data-color-area]');
        if (!area || disabled(area)) return;
        var picker = area.closest(PICKER);
        if (!picker) return;
        e.preventDefault();
        area.focus({ preventScroll: true });
        try { area.setPointerCapture(e.pointerId); } catch (err) { /* capture is a nicety */ }
        drag = { area: area, picker: picker, id: e.pointerId, moved: false };
        var changed = moveTo(area, e.clientX, e.clientY);
        if (changed.length) { drag.moved = true; dispatch(changed, 'input'); }
    }

    function onPointerMove(e) {
        if (!drag || e.pointerId !== drag.id) return;
        var changed = moveTo(drag.area, e.clientX, e.clientY);
        if (changed.length) { drag.moved = true; dispatch(changed, 'input'); }
    }

    function onPointerUp(e) {
        if (!drag || e.pointerId !== drag.id) return;
        var d = drag;
        drag = null;
        if (d.moved) dispatch(valueFields(d.picker), 'change');
    }

    function onKeyDown(e) {
        var area = e.target.closest && e.target.closest('[data-color-area]');
        if (!area || disabled(area) || e.altKey || e.ctrlKey || e.metaKey) return;
        var picker = area.closest(PICKER);
        if (!picker) return;
        var st = stateOf(picker), step = e.shiftKey ? 0.1 : 0.01, s = st.s, v = st.v;
        switch (e.key) {
            case 'ArrowLeft': s -= step; break;
            case 'ArrowRight': s += step; break;
            case 'ArrowUp': v += step; break;
            case 'ArrowDown': v -= step; break;
            case 'Home': s = 0; break;
            case 'End': s = 1; break;
            case 'PageUp': v = 1; break;
            case 'PageDown': v = 0; break;
            default: return;
        }
        e.preventDefault();
        // Rounded to the step, so ten presses of one per cent land on a whole ten.
        st.s = clamp(Math.round(s * 100) / 100, 0, 1);
        st.v = clamp(Math.round(v * 100) / 100, 0, 1);
        var changed = render(picker);
        if (changed.length) { dispatch(changed, 'input'); dispatch(changed, 'change'); }
    }

    // ── The sliders and the fields ──

    function onInput(e) {
        if (writing) return;
        var t = e.target;
        if (!(t instanceof HTMLInputElement)) return;
        var picker = t.closest(PICKER);
        if (!picker) return;
        var st = stateOf(picker), changed;

        if (t.hasAttribute('data-color-hue')) {
            st.h = clamp(parseFloat(t.value) || 0, 0, 360);
        } else if (t.hasAttribute('data-color-alpha')) {
            st.a = clamp((parseFloat(t.value) || 0) / 100, 0, 1);
        } else if (t.hasAttribute('data-color-channel')) {
            var rgb = rgbOf(st), which = t.getAttribute('data-color-channel'), n = parseFloat(t.value);
            if (isNaN(n)) return;
            if (which === 'a') set(st, { r: rgb[0], g: rgb[1], b: rgb[2], a: clamp(n, 0, 100) / 100 });
            else {
                var at = 'rgb'.indexOf(which);
                if (at < 0) return;
                rgb[at] = Math.round(clamp(n, 0, 255));
                set(st, { r: rgb[0], g: rgb[1], b: rgb[2], a: st.a });
            }
        } else if (t.hasAttribute('data-color-value')) {
            var c = parse(t.value);
            if (!c) return;
            if (t.type === 'color') c.a = st.a;
            set(st, c);
        } else return;

        changed = render(picker, t);
        if (changed.length) dispatch(changed, 'input');
    }

    function onChange(e) {
        if (writing) return;
        var t = e.target;
        if (!(t instanceof HTMLInputElement)) return;
        var picker = t.closest(PICKER);
        if (!picker) return;
        if (t.hasAttribute('data-color-value')) {
            // Before a binding hears this change: the field in its own format, or the last
            // colour back if what was typed does not parse.
            var text = format(t, stateOf(picker));
            if (t.value !== text) t.value = text;
            seen.set(t, t.value);
        } else if (!t.hasAttribute('data-color-hue') && !t.hasAttribute('data-color-alpha') && !t.hasAttribute('data-color-channel')) {
            return;
        }
        var others = [], all = valueFields(picker);
        for (var i = 0; i < all.length; i++) if (all[i] !== t) others.push(all[i]);
        dispatch(others, 'change');
    }

    function syncAll() {
        var pickers = document.querySelectorAll(PICKER);
        for (var i = 0; i < pickers.length; i++) {
            var known = states.has(pickers[i]) && pickers[i].style.getPropertyValue('--picker-hue');
            if (!known || own(pickers[i], '[data-color-value]').some(news)) render(pickers[i]);
        }
    }

    function resync(form) {
        var pickers = form.querySelectorAll(PICKER);
        for (var i = 0; i < pickers.length; i++) {
            states.delete(pickers[i]);
            own(pickers[i], '[data-color-value]').forEach(function (f) { seen.delete(f); });
            render(pickers[i]);
        }
    }

    var soon = ui._.coalesce(function () { syncAll(); });

    function init() {
        syncAll();
        // Capturing on the document runs before a listener where a framework binds, so a
        // binding reads a field already rewritten.
        document.addEventListener('input', onInput, true);
        document.addEventListener('change', onChange, true);
        document.addEventListener('pointerdown', onPointerDown);
        document.addEventListener('pointermove', onPointerMove);
        document.addEventListener('pointerup', onPointerUp);
        document.addEventListener('pointercancel', onPointerUp);
        document.addEventListener('keydown', onKeyDown);
        // A slider or a channel steps from the value it holds itself, so one that is about to be
        // moved is brought to a colour written from code first.
        ['focusin', 'pointerdown', 'keydown'].forEach(function (type) {
            document.addEventListener(type, function (e) {
                var picker = e.target.closest && e.target.closest(PICKER);
                if (picker && own(picker, '[data-color-value]').some(news)) render(picker, e.target.hasAttribute('data-color-value') ? e.target : null);
            }, true);
        });
        // A reset restores the fields after the event, so the colour is read again then.
        document.addEventListener('reset', function (e) {
            var form = e.target;
            setTimeout(function () { if (form && form.querySelectorAll) resync(form); }, 0);
        }, true);
        new MutationObserver(soon).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();

})(window.sednaUi);

/* ── 23-combo.js ──────────────────────────────────────────────── */
/* ── Combo field, delegated ──────────────────────────────────────────────────
   The keyboard, the open state and the filtering behind `.form-combo`. Add
   data-combo to the field, naming what it picks:

     data-combo="single"    one value; picking closes the list
     data-combo="multi"     chips; the list stays open while you pick
     data-combo="free"      what is typed becomes a chip; suggestions are optional

     data-combo-source="server"   the app filters, so the script does not hide rows
     data-combo-managed           the script keeps the selection itself (see below)

   THE SELECTION IS THE PAGE'S. In a Blazor app the chips and the options render
   from the app's state, and this file turns key presses into the events that app
   already handles:

     Enter on an option        clicks it
     Enter on a group action   clicks it
     a data-combo-toggle-group action clicked
                               clicks each row of its group that has to change
     Backspace, twice          clicks the last chip's .chip-dismiss
     free entry committed      one `change` on the input per entry, then clears it
     the list scrolled down    clicks the .form-combo-more after it

   So `@onclick` on an option and a chip's dismiss button, `@onchange` on a free
   entry's input and `@bind:event="oninput"` for the query are the whole
   integration. The script adds, removes and selects nothing in that markup —
   Blazor holds references to it, and a node this file inserted or removed would
   break its next render.

   What it DOES write is attributes the app never renders: aria-expanded and
   aria-activedescendant on the input, `hidden` on a filtered option, data-active
   on the keyboard's option or group action, data-armed on a chip, and
   data-all-selected on a group heading whose every row is selected. None of
   those is in Blazor's render tree, so a diff never reverts them. The match highlight is painted
   through the CSS Custom Highlight API and touches no text node at all.

   data-combo-managed is for a page with no app behind it — a static form, this
   catalogue. The script then selects options, fills `.form-combo-value` and the
   `input[data-combo-field]` of a single select, and builds each chip from the
   `<template data-combo-chip>` in the field, putting the value into any hidden
   input the template holds so the form posts it. `{label}` in the template's
   attributes is replaced with the chip's label. Leave data-combo-managed off
   wherever C# renders the chips: both would add one.

   THE FIELD'S CHANGES ARE SAID. The nearest `[data-combo-live]` is the app's polite live region,
   and its attributes are the app's sentences — {label}, {labels} and {query} filled in:

     data-combo-added="{label} added."          a chip was added (a managed field)
     data-combo-removed="{label} removed."      a chip was removed (a managed field)
     data-combo-cleared="Every address removed."
     data-combo-invalid="{labels} is not an e-mail address."   an entry was refused
     data-combo-empty="Nothing matches {query}."   the filter left no option

   A sentence the app did not write is not said. `data-combo-invalid` is also written into the
   `[data-combo-error]` element, shown while an entry is refused and hidden again once none is,
   so the message the input's `aria-describedby` names says why it is `aria-invalid`. Where C#
   renders the chips the app says what it changed in its own region; the script has no part in it.

   A TREE SELECT is the same field with a `.tree` (role="tree") in the panel in place of
   the listbox. Its items are the options: ↓ ↑ move between the visible ones, → ← open
   and close a branch while nothing is typed (mirrored in RTL), Enter clicks the item's
   row, and typing hides the branches with no match and opens those holding one. The
   tree's own script (22-tree.js) picks or ticks the item on that click and dispatches
   its events; a managed field then shows the picks — the picked item's label, or a chip
   per picked item, a whole ticked branch being one chip.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var holds = ui._.holds;
    var MATCH = 'sedna-combo-match';

    /* An address has one @ and a dot in its domain. The browser's own `type=email`
       check accepts `ops@example`, which is exactly the typo a recipient field has
       to catch. */
    var EMAIL = /^[^\s@]+@[^\s@.]+(\.[^\s@.]+)+$/;

    var quiet = false;        // true while this file dispatches its own input event
    var lastMore = null;      // the .form-combo-more clicked last, and when
    var lastMoreAt = 0;
    var openedByPress = null; // a toggle whose own press opened its field through focus


    function hostOf(node) {
        var el = node && node.nodeType === 1 ? node : node && node.parentElement;
        return el && el.closest ? el.closest('[data-combo]') : null;
    }

    function inputOf(host) { return host.querySelector('.form-combo-input'); }
    function boxOf(host) { return host.querySelector('.form-combo-box'); }
    function listOf(host) { return host.querySelector('.form-combo-list, .form-combo-panel > [role="tree"]'); }
    function treeOf(host) { return host.querySelector('.form-combo-panel > [role="tree"]'); }
    function isTreeItem(el) { return !!el && el.getAttribute('role') === 'treeitem'; }
    function inline(host) { return host.classList.contains('form-combo--inline'); }
    function managed(host) { return host.hasAttribute('data-combo-managed'); }
    function fromServer(host) { return host.getAttribute('data-combo-source') === 'server'; }

    function modeOf(host) {
        var mode = host.getAttribute('data-combo');
        return mode === 'multi' || mode === 'free' ? mode : 'single';
    }

    function isOpen(host) {
        var input = inputOf(host);
        return !!input && input.getAttribute('aria-expanded') === 'true';
    }

    function isComboInput(el) {
        return !!(el && el.classList && el.classList.contains('form-combo-input') && hostOf(el));
    }

    function options(host) {
        var list = listOf(host);
        return list ? Array.from(list.querySelectorAll('.form-combo-option')) : [];
    }

    function enabled(option) { return option.getAttribute('aria-disabled') !== 'true'; }
    function selected(option) { return option.getAttribute('aria-selected') === 'true'; }

    function reachable(host) {
        var tree = treeOf(host);
        if (tree) return ui._.tree.visible(tree).filter(enabled);
        return options(host).filter(function (o) { return !o.hidden && enabled(o); });
    }

    /* Where the arrow keys stop, in document order: every reachable option, and the
       action in each group heading that is on screen. An action is never where the
       keyboard starts — settle() picks from the options — so Enter straight after
       opening never ticks a whole group. */
    function stops(host) {
        if (treeOf(host)) return reachable(host);
        var list = listOf(host);
        if (!list) return [];
        return Array.from(list.querySelectorAll('.form-combo-option, .form-combo-group-action')).filter(function (el) {
            if (el.classList.contains('form-combo-option')) return !el.hidden && enabled(el);
            var heading = el.closest('.form-combo-group');
            return !el.disabled && !(heading && heading.hidden);
        });
    }

    // ── Groups ─────────────────────────────────────────────────────────────────

    /* A group is its heading and the options after it, up to the next heading. */
    function rowsOf(heading) {
        var rows = [];
        for (var next = heading.nextElementSibling; next && !next.classList.contains('form-combo-group'); next = next.nextElementSibling) {
            if (next.classList.contains('form-combo-option')) rows.push(next);
        }
        return rows;
    }

    function multiselectable(host) {
        var list = listOf(host);
        return !!list && list.getAttribute('aria-multiselectable') === 'true';
    }

    /* data-all-selected on each heading whose every enabled row is selected, which
       is what picks the label a group action shows. Rows hidden by the query count:
       the action is about the group, not about what the query left. */
    function mark(host) {
        if (!multiselectable(host)) return;
        Array.from(listOf(host).querySelectorAll('.form-combo-group')).forEach(function (heading) {
            var rows = rowsOf(heading).filter(enabled);
            var all = rows.length > 0 && rows.every(selected);
            if (heading.hasAttribute('data-all-selected') !== all) {
                if (all) heading.setAttribute('data-all-selected', '');
                else heading.removeAttribute('data-all-selected');
            }
        });
    }

    /* Selects every enabled row of the group, or, when every one already is,
       deselects them all — by clicking each row that has to change, so the app's
       own click handler on an option is all it takes, and a managed field selects
       them through the same path a pointer does. */
    function toggleGroup(host, action) {
        var heading = action.closest('.form-combo-group');
        if (!heading || !multiselectable(host)) return;
        var rows = rowsOf(heading).filter(enabled);
        var all = rows.length > 0 && rows.every(selected);
        rows.forEach(function (o) { if (selected(o) === all) o.click(); });
        mark(host);
    }

    function chips(host) {
        var box = boxOf(host);
        return box ? Array.from(box.querySelectorAll(':scope > .chip')) : [];
    }

    /* The text an option is matched on. `.form-combo-option-text` when the row has
       one, so a trailing code or count is not searched as if it were the name. */
    function textOf(option) {
        if (isTreeItem(option)) return ui._.tree.labelEl(option);
        return option.querySelector('.form-combo-option-text') || option;
    }

    function labelOf(option) {
        return option.hasAttribute('data-label')
            ? option.getAttribute('data-label')
            : textOf(option).textContent.trim();
    }

    function valueOf(option) {
        return option.hasAttribute('data-value') ? option.getAttribute('data-value') : labelOf(option);
    }

    function query(host) {
        var input = inputOf(host);
        return input ? input.value.trim() : '';
    }

    /* Sets the query and says so, so a binding on the input — Blazor's included —
       sees the same value the reader does. */
    function setQuery(input, text) {
        if (input.value === text) return;
        input.value = text;
        quiet = true;
        try { input.dispatchEvent(new Event('input', { bubbles: true })); }
        finally { quiet = false; }
    }

    // ── Filtering and the highlight ────────────────────────────────────────

    function filter(host) {
        var tree = treeOf(host);
        if (tree) {
            if (!fromServer(host)) ui._.tree.filter(tree, query(host));
            paint(host);
            return;
        }
        if (!fromServer(host)) {
            var q = query(host);
            options(host).forEach(function (o) {
                var hide = !!q && holds(q, labelOf(o)) < 0;
                if (o.hidden !== hide) o.hidden = hide;
            });

            // A group heading goes when every row under it has.
            var list = listOf(host), heading = null, any = false;
            if (list) {
                Array.from(list.children).forEach(function (child) {
                    if (child.classList.contains('form-combo-group')) {
                        if (heading && heading.hidden === any) heading.hidden = !any;
                        heading = child;
                        any = false;
                    } else if (child.classList.contains('form-combo-option') && !child.hidden) {
                        any = true;
                    }
                });
                if (heading && heading.hidden === any) heading.hidden = !any;
            }
        }
        mark(host);
        paint(host);
        nothing(host);
    }

    /* The filter left no option: said once, and again after something matched in between. */
    function nothing(host) {
        var q = query(host);
        var none = !!q && !fromServer(host) && options(host).every(function (o) { return o.hidden; });
        if (empty.get(host) === none) return;
        empty.set(host, none);
        if (none) say(host, 'empty', { query: q });
    }

    /* Where the query sits in a label, as [start, end) runs: the whole of it, or else each
       of its words. */
    function runs(q, text) {
        var n = q.toLowerCase().replace(/\s+/g, ' '), h = text.toLowerCase();
        var at = h.indexOf(n);
        if (at >= 0) return [[at, at + n.length]];
        return n.split(' ').map(function (word) { return [h.indexOf(word), h.indexOf(word) + word.length]; })
            .filter(function (run) { return run[0] >= 0; });
    }

    function rangesIn(root, spans) {
        var walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
        var nodes = [], node;
        while ((node = walker.nextNode())) nodes.push(node);

        var out = [];
        spans.forEach(function (span) {
            var range = document.createRange(), offset = 0, started = false;
            for (var i = 0; i < nodes.length; i++) {
                var len = nodes[i].data.length;
                if (!started && span[0] < offset + len) {
                    range.setStart(nodes[i], span[0] - offset);
                    started = true;
                }
                if (started && span[1] <= offset + len) {
                    range.setEnd(nodes[i], span[1] - offset);
                    out.push(range);
                    return;
                }
                offset += len;
            }
        });
        return out;
    }

    function paint(host) {
        var q = query(host);
        if (!q || !isOpen(host)) { CSS.highlights.delete(MATCH); return; }

        var highlight = new Highlight();
        var tree = treeOf(host);
        (tree ? ui._.tree.items(tree) : options(host)).forEach(function (o) {
            if (o.hidden) return;
            var target = textOf(o);
            rangesIn(target, runs(q, target.textContent)).forEach(function (r) { highlight.add(r); });
        });
        CSS.highlights.set(MATCH, highlight);
    }

    // ── The keyboard's option ──────────────────────────────────────────────

    function activeOf(host) {
        var list = listOf(host);
        return list ? list.querySelector('.form-combo-option[data-active], .form-combo-group-action[data-active], [role="treeitem"][data-active]') : null;
    }

    /* `option` is an option or a group action: both are where the keyboard can be. */
    function setActive(host, option, scroll) {
        var input = inputOf(host), list = listOf(host);
        if (list) Array.from(list.querySelectorAll('[data-active]')).forEach(function (o) {
            if (o !== option) o.removeAttribute('data-active');
        });

        if (!option) {
            if (input) input.removeAttribute('aria-activedescendant');
            return;
        }
        if (!option.hasAttribute('data-active')) option.setAttribute('data-active', '');
        input.setAttribute('aria-activedescendant', ui._.idOf(option, 'sedna-combo-option-'));
        if (scroll && option.scrollIntoView) option.scrollIntoView({ block: 'nearest' });
    }

    /* Keeps the keyboard's option valid after a filter or a render. A free entry
       has none until an arrow key picks one, so Enter adds what was typed. */
    function settle(host, fresh) {
        var active = activeOf(host), rows = reachable(host);
        if (!fresh && active && stops(host).indexOf(active) >= 0) { setActive(host, active); return; }
        if (modeOf(host) === 'free') { setActive(host, null); return; }

        var chosen = rows.filter(function (o) { return o.getAttribute('aria-selected') === 'true'; })[0];
        // The keyboard starts on the best match, not on the first row that has the letters somewhere:
        // Enter picks it. A parent in a filtered tree may be there only for what is under it. Where
        // the app filters, its own order says which is best.
        var q = query(host), label = treeOf(host) ? ui._.tree.labelOf : labelOf, first = null, top = -1;
        if (q && !fromServer(host)) rows.forEach(function (o) {
            var s = holds(q, label(o));
            if (s > top) { top = s; first = o; }
        });
        setActive(host, (!q && chosen) || first || rows[0] || null, true);
    }

    function move(host, step) {
        var rows = stops(host);
        if (!rows.length) return;
        var at = rows.indexOf(activeOf(host));
        go(host, rows, at < 0 ? (step > 0 ? 0 : rows.length - 1) : at + step);
    }

    function go(host, rows, to) {
        if (!rows.length) return;
        setActive(host, rows[Math.max(0, Math.min(rows.length - 1, to))], true);
        requestMore(host);
    }

    /* How many rows the list shows at once, which is how far Page Up and Page Down go. */
    function page(host) {
        var list = listOf(host), row = activeOf(host) || reachable(host)[0];
        return Math.max(1, Math.floor((list ? list.clientHeight : 0) / ((row && row.offsetHeight) || 1)) - 1);
    }

    // ── Open and closed ────────────────────────────────────────────────────

    function open(host) {
        var input = inputOf(host);
        if (!input || input.disabled || input.readOnly) return;
        if (!host.querySelector('.form-combo-panel')) return;

        if (!isOpen(host)) input.setAttribute('aria-expanded', 'true');
        filter(host);
        settle(host);
        stand(host);
        requestMore(host);
    }

    /* On a phone the panel is a sheet on the bottom edge, and a field low on the page would be
       under it, with what is typed in it out of sight. The field goes to the top of what scrolls
       round it, clear of what is stuck there; where nothing can scroll it that far, the panel
       hangs off the field instead, as on a wider screen (`data-combo-anchored`). */
    var stood = new WeakMap();
    /* Whether a field is still where opening its list put it: the scroll that did so is not the reader's. */
    ui._.comboStands = function (host) {
        return stood.has(host) && Math.abs(boxOf(host).getBoundingClientRect().top - stood.get(host)) < 1;
    };

    function stand(host) {
        var panel = host.querySelector('.form-combo-panel'), box = boxOf(host);
        host.removeAttribute('data-combo-anchored');
        stood.delete(host);
        if (!box || inline(host) || !ui._.sheetWidth()) return;
        if (!covered()) return;
        box.scrollIntoView({ block: 'start', behavior: 'instant' });
        if (covered()) host.setAttribute('data-combo-anchored', '');
        stood.set(host, box.getBoundingClientRect().top);

        function covered() { return box.getBoundingClientRect().bottom > panel.getBoundingClientRect().top; }
    }

    function close(host) {
        var input = inputOf(host);
        if (!input) return;
        if (!inline(host) && isOpen(host)) input.setAttribute('aria-expanded', 'false');
        setActive(host, null);
        paint(host);
    }

    // ── Chips ──────────────────────────────────────────────────────────────

    function disarm(host) {
        chips(host).forEach(function (c) { if (c.hasAttribute('data-armed')) c.removeAttribute('data-armed'); });
    }

    function backspace(host, e) {
        var all = chips(host), last = all[all.length - 1];
        if (!last) return;
        e.preventDefault();

        if (!last.hasAttribute('data-armed')) { last.setAttribute('data-armed', ''); return; }
        last.removeAttribute('data-armed');
        var dismiss = last.querySelector('.chip-dismiss');
        if (dismiss) dismiss.click();
    }

    function findChip(host, value) {
        var key = String(value).toLowerCase();
        return chips(host).filter(function (c) {
            return (c.getAttribute('data-value') || '').toLowerCase() === key;
        })[0] || null;
    }

    /* One sentence in the app's words into the field's live region. */
    function say(host, kind, values) {
        return ui._.say(host.querySelector('[data-combo-live]'), 'data-combo-' + kind, values);
    }

    var refused = new WeakMap();
    var empty = new WeakMap();

    function addChip(host, value, label) {
        var chip = ui._.fill(host.querySelector('template[data-combo-chip]'));
        var input = inputOf(host);
        if (!chip || !input || findChip(host, value)) return;

        chip.setAttribute('data-value', value);
        [chip].concat(Array.from(chip.querySelectorAll('*'))).forEach(function (el) {
            Array.from(el.attributes).forEach(function (a) {
                if (a.value.indexOf('{label}') >= 0) el.setAttribute(a.name, a.value.split('{label}').join(label));
            });
        });
        var text = chip.querySelector('.chip-label');
        if (text) text.textContent = label;
        Array.from(chip.querySelectorAll('input[type="hidden"]')).forEach(function (h) { h.value = value; });

        input.parentNode.insertBefore(chip, input);
        say(host, 'added', { label: label });
    }

    function unselect(host, value) {
        options(host).forEach(function (o) {
            if (valueOf(o) === value) o.setAttribute('aria-selected', 'false');
        });
    }

    function validate(host) {
        if (host.getAttribute('data-combo-validate') !== 'email') return;
        var input = inputOf(host), bad = false;
        chips(host).forEach(function (c) {
            var invalid = !EMAIL.test(c.getAttribute('data-value') || '');
            c.classList.toggle('chip--invalid', invalid);
            bad = bad || invalid;
        });
        if (bad) input.setAttribute('aria-invalid', 'true');
        else input.removeAttribute('aria-invalid');

        // The message the input's aria-describedby names, and one announcement when the set refused changes.
        var labels = chips(host).filter(function (c) { return c.classList.contains('chip--invalid'); })
            .map(function (c) { return c.getAttribute('data-value') || ''; }).join(', ');
        var error = host.querySelector('[data-combo-error]');
        var sentence = host.querySelector('[data-combo-live]');
        var text = sentence ? (sentence.getAttribute('data-combo-invalid') || '').replace(/\{(labels|label)\}/g, function () { return labels; }) : '';
        if (error) {
            if (bad && text) error.textContent = text;
            error.hidden = !(bad && text);
        }
        if (refused.get(host) !== labels) {
            refused.set(host, labels);
            if (bad) say(host, 'invalid', { label: labels, labels: labels });
        }
    }

    /* A managed field's own selection. Only ever reached with data-combo-managed —
       an app's markup is the app's. */
    function selectManaged(host, option) {
        var mode = modeOf(host), value = valueOf(option), label = labelOf(option);

        if (mode === 'single') {
            options(host).forEach(function (o) { o.setAttribute('aria-selected', String(o === option)); });
            var shown = host.querySelector('.form-combo-value');
            if (shown) shown.textContent = label;
            var field = host.querySelector('input[data-combo-field]');
            if (field) field.value = value;
            return;
        }

        var on = mode === 'free' || option.getAttribute('aria-selected') !== 'true';
        option.setAttribute('aria-selected', String(on));
        if (on) addChip(host, value, label);
        else {
            var chip = findChip(host, value);
            if (chip) chip.remove();
        }
        validate(host);
    }

    /* A managed tree select's picks, read back from the tree after its script has
       changed them: the label of the one picked, or a chip per pick. */
    function syncTree(host) {
        var tree = treeOf(host);
        var picks = ui._.tree.picked(tree);
        if (modeOf(host) === 'single') {
            var one = picks[0];
            var shown = host.querySelector('.form-combo-value');
            if (shown) shown.textContent = one ? ui._.tree.labelOf(one) : '';
            var field = host.querySelector('input[data-combo-field]');
            if (field) field.value = one ? ui._.tree.valueOf(one) : '';
            return;
        }
        var values = picks.map(ui._.tree.valueOf);
        chips(host).forEach(function (c) {
            if (values.indexOf(c.getAttribute('data-value')) < 0) c.remove();
        });
        picks.forEach(function (item) { addChip(host, ui._.tree.valueOf(item), ui._.tree.labelOf(item)); });
        validate(host);
    }

    /* Unpicks or unticks the tree item a dismissed chip stood for. */
    function untree(host, value) {
        var tree = treeOf(host);
        ui._.tree.items(tree).forEach(function (item) {
            if (ui._.tree.valueOf(item) !== value) return;
            if (item.hasAttribute('aria-checked')) ui._.tree.setChecked(item, false);
            else ui._.tree.setSelected(item, false);
        });
        syncTree(host);
    }

    /* A tree item's row was clicked. The tree's script, which hears the click first, has
       already picked, ticked, opened or closed it. */
    function pickedTree(host, item, onToggle) {
        var input = inputOf(host);
        var pickable = (item.hasAttribute('aria-selected') || item.hasAttribute('aria-checked')) && enabled(item);
        if (managed(host) && pickable && !onToggle) syncTree(host);
        var clear = function () { if (input.value) setQuery(input, ''); };
        if (onToggle || !pickable || modeOf(host) === 'multi') {
            if (isOpen(host)) setActive(host, item);
            input.focus();
            if (pickable && !onToggle) setTimeout(clear, 0);
            return;
        }
        close(host);
        input.focus();
        setTimeout(clear, 0);
    }

    function picked(host, option) {
        if (option.getAttribute('aria-disabled') === 'true') return;
        var input = inputOf(host);
        if (managed(host)) { selectManaged(host, option); mark(host); }

        // The query is emptied after the click has finished reaching the app, not
        // during it: emptying fires `input`, and an app that drops its server results on
        // an empty query removed the clicked row — and its @onclick — before Blazor
        // delivered the click.
        var clear = function () { if (input.value) setQuery(input, ''); };
        if (modeOf(host) === 'multi') {
            setActive(host, option);
            setTimeout(clear, 0);
            input.focus();
            return;
        }
        close(host);
        input.focus();
        setTimeout(clear, 0);
    }

    // ── Free entry ─────────────────────────────────────────────────────────

    /* An address never holds a space, so a pasted list of them may be split on one.
       Any other entry — a tag, a place — may, so it is split on commas, semicolons
       and line breaks only. */
    function splitter(host) {
        var input = inputOf(host);
        var email = host.getAttribute('data-combo-validate') === 'email' ||
            (input && (input.type === 'email' || input.getAttribute('inputmode') === 'email'));
        return email ? /[,;\s]+/ : /[,;\r\n\t]+/;
    }

    function commit(host, raw) {
        var input = inputOf(host);
        /* An array, not an object used as a set: the keys are whatever the reader
           typed, and `constructor` or `__proto__` as a property name reads a value
           that is already there — the entry was skipped as a duplicate — or writes
           to the prototype. */
        var seen = chips(host).map(function (c) { return (c.getAttribute('data-value') || '').toLowerCase(); });
        var entries = [];

        String(raw).split(splitter(host)).forEach(function (part) {
            var entry = part.trim(), key = entry.toLowerCase();
            if (!entry || seen.indexOf(key) >= 0) return;
            seen.push(key);
            entries.push(entry);
        });

        if (managed(host)) {
            entries.forEach(function (entry) { addChip(host, entry, entry); });
            validate(host);
        } else {
            /* One `change` per entry, carrying that entry as the input's value. The
               value cannot carry a list: a text input strips line breaks from
               whatever is assigned to it. */
            entries.forEach(function (entry) {
                input.value = entry;
                input.dispatchEvent(new Event('change', { bubbles: true }));
            });
        }

        setQuery(input, '');
        close(host);
    }

    // ── Server lists: the next page ────────────────────────────────────────

    /* Clicks the panel's .form-combo-more once the list is scrolled to within a row
       of its end — or at once, when the page is too short to scroll. The button
       sits after the list, not in it: a listbox may hold only options.

       Nothing is clicked while the list is busy, and the same button is not
       clicked twice inside a second — an app that re-renders one button for every
       page would otherwise be asked for the next page before the last arrived. */
    function requestMore(host) {
        var list = listOf(host);
        if (!list || !isOpen(host) || list.getAttribute('aria-busy') === 'true') return;

        var more = host.querySelector('.form-combo-more');
        if (!more || more.disabled || more.hidden) return;

        var row = more.offsetHeight || list.clientHeight / 8;
        if (list.scrollHeight - list.scrollTop - list.clientHeight > row) return;
        if (more === lastMore && Date.now() - lastMoreAt < 1000) return;

        lastMore = more;
        lastMoreAt = Date.now();
        more.click();
    }

    // ── Public ─────────────────────────────────────────────────────────────

    ui.combo = {
        /* Opens or closes the field that `target`, an element or its id, is or is inside. */
        open: function (target) { var host = hostOf(ui._.el(target)); if (host) open(host); },
        close: function (target) { var host = hostOf(ui._.el(target)); if (host) close(host); }
    };

    // ── Delegated handlers ─────────────────────────────────────────────────

    /* Focus stays in the input for the whole interaction, which is what the
       combobox pattern asks for — so a press anywhere else in the field is
       cancelled before it can move focus and close the list under the pointer. The
       click that follows still lands. */
    document.addEventListener('mousedown', function (e) {
        var host = hostOf(e.target);
        if (!host) return;
        var input = inputOf(host);
        if (!input || input.disabled || e.target === input) return;

        var inPanel = e.target.closest('.form-combo-panel');
        var inBox = e.target.closest('.form-combo-box');
        if (!inPanel && !inBox) return;
        if (inPanel && e.target.closest('input, textarea, select')) return;

        e.preventDefault();
        // Read before focusing: a collapsed field opens on focus, and toggling after
        // that would shut the list the same press just opened.
        var wasOpen = isOpen(host);
        if (document.activeElement !== input) input.focus();
        var toggle = e.target.closest('.form-combo-toggle');
        openedByPress = toggle && !wasOpen && isOpen(host) ? toggle : null;

        if (inBox && !e.target.closest('button, .chip') && modeOf(host) !== 'free') {
            if (wasOpen) close(host); else open(host);
        }
    });

    /* A collapsed field shows every chip once it has focus, and the list with them —
       the reader came to change the picks, and the whole set is only readable next
       to the options. Focus only: Escape closes it and it stays closed. */
    document.addEventListener('focusin', function (e) {
        var input = e.target;
        if (!isComboInput(input)) return;
        var host = hostOf(input);
        if (!host.classList.contains('form-combo--collapse') || modeOf(host) === 'free') return;
        if (e.relatedTarget && host.contains(e.relatedTarget)) return;
        open(host);
    });

    document.addEventListener('click', function (e) {
        var host = hostOf(e.target);
        if (!host) return;
        var input = inputOf(host);
        if (!input) return;

        if (e.target === input) {
            if (!isOpen(host) && modeOf(host) !== 'free') open(host);
            return;
        }

        var option = e.target.closest('.form-combo-option');
        if (option && host.contains(option)) { picked(host, option); return; }

        var item = treeOf(host) && e.target.closest('[role="treeitem"]');
        if (item && host.contains(item)) { pickedTree(host, item, !!e.target.closest('.tree-toggle')); return; }

        /* A group heading's action. Without data-combo-toggle-group it is the app's
           button, and this only keeps the keyboard on it. */
        var action = e.target.closest('.form-combo-group-action');
        if (action && host.contains(action)) {
            if (action.hasAttribute('data-combo-toggle-group')) toggleGroup(host, action);
            if (isOpen(host)) setActive(host, action);
            input.focus();
            return;
        }

        var dismiss = e.target.closest('.chip-dismiss');
        if (dismiss && dismiss.closest('.form-combo-box')) {
            if (managed(host)) {
                var chip = dismiss.closest('.chip');
                var value = chip.getAttribute('data-value');
                var gone = (chip.querySelector('.chip-label') || chip).textContent.trim();
                chip.remove();
                say(host, 'removed', { label: gone });
                if (value !== null) {
                    if (treeOf(host)) untree(host, value);
                    else unselect(host, value);
                }
                validate(host);
            }
            input.focus();
            return;
        }

        /* A managed free entry's invalid chip goes back into the input to be fixed. */
        var label = e.target.closest('.chip--invalid .chip-label');
        if (label && managed(host) && modeOf(host) === 'free') {
            var bad = label.closest('.chip');
            var text = bad.getAttribute('data-value') || label.textContent;
            bad.remove();
            validate(host);
            input.value = text;
            input.focus();
            return;
        }

        if (e.target.closest('.form-combo-clear')) {
            if (managed(host)) {
                chips(host).forEach(function (c) { c.remove(); });
                say(host, 'cleared');
                options(host).forEach(function (o) { o.setAttribute('aria-selected', 'false'); });
                var tree = treeOf(host);
                if (tree) ui._.tree.items(tree).forEach(function (i) {
                    if (i.hasAttribute('aria-checked')) ui._.tree.setChecked(i, false);
                    else ui._.tree.setSelected(i, false);
                });
                var shown = host.querySelector('.form-combo-value');
                if (shown) shown.textContent = '';
                var field = host.querySelector('input[data-combo-field]');
                if (field) field.value = '';
                validate(host);
            }
            setQuery(input, '');
            input.focus();
            return;
        }

        var toggle = e.target.closest('.form-combo-toggle');
        if (toggle) {
            if (openedByPress === toggle) openedByPress = null;
            else if (isOpen(host)) close(host);
            else open(host);
            input.focus();
        }
    });

    document.addEventListener('keydown', function (e) {
        var input = e.target;
        if (!isComboInput(input) || ui._.composing(e)) return;
        var host = hostOf(input), mode = modeOf(host), openNow = isOpen(host);

        if (e.key !== 'Backspace') disarm(host);

        switch (e.key) {
            case 'ArrowDown':
            case 'ArrowUp':
                if (!host.querySelector('.form-combo-panel') || e.ctrlKey || e.metaKey) return;
                e.preventDefault();
                if (e.altKey && e.key === 'ArrowUp') { close(host); return; }
                if (!openNow) { open(host); return; }
                move(host, e.key === 'ArrowDown' ? 1 : -1);
                return;

            case 'Home':
            case 'End':
                // The caret's keys while there is text; with none, the list's. Either way not the
                // page's: a scroll moves the field from under its panel, which closes it.
                if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
                if (input.value) { if (ui._.keyIdle(input, e.key)) e.preventDefault(); return; }
                if (!host.querySelector('.form-combo-panel')) return;
                e.preventDefault();
                if (openNow) go(host, stops(host), e.key === 'Home' ? 0 : Infinity);
                return;

            case 'PageUp':
            case 'PageDown':
                if (!openNow || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
                e.preventDefault();
                move(host, e.key === 'PageUp' ? -page(host) : page(host));
                return;

            case 'Enter':
                var active = openNow ? activeOf(host) : null;
                if (active) {
                    e.preventDefault();
                    // A tree item is picked through its row, which is what the tree's own
                    // click handler listens on.
                    (isTreeItem(active) ? ui._.tree.rowOf(active) || active : active).click();
                    return;
                }
                if (mode === 'free') {
                    if (input.value.trim()) { e.preventDefault(); commit(host, input.value); }
                    return;
                }
                // A combo never submits its form on Enter, as a <select> does not.
                e.preventDefault();
                if (!openNow) open(host);
                return;

            case 'ArrowRight':
            case 'ArrowLeft':
                // In a tree select with nothing typed, the branch keys; with a query they
                // move the caret in it, as in any text field.
                var at = openNow && !input.value && treeOf(host) ? activeOf(host) : null;
                if (!at || !isTreeItem(at)) return;
                e.preventDefault();
                var to = ui._.tree.step(at, e.key);
                setActive(host, to && enabled(to) ? to : at, true);
                return;

            case 'Escape':
                if (openNow && !inline(host)) {
                    e.preventDefault();
                    close(host);
                    setQuery(input, '');
                } else if (input.value) {
                    e.preventDefault();
                    setQuery(input, '');
                }
                return;

            case 'Tab':
                // A free entry commits through the `change` the blur fires.
                if (mode !== 'free') close(host);
                return;

            case ',':
            case ';':
                if (mode === 'free') {
                    e.preventDefault();
                    if (input.value.trim()) commit(host, input.value);
                }
                return;

            case 'Backspace':
                if (mode === 'single' || input.value || input.selectionStart) { disarm(host); return; }
                backspace(host, e);
                return;
        }
    });

    document.addEventListener('input', function (e) {
        var input = e.target;
        if (!isComboInput(input)) return;
        var host = hostOf(input);

        if (quiet) {
            if (isOpen(host)) { filter(host); settle(host); }
            return;
        }

        disarm(host);
        if (modeOf(host) === 'free' && /[,;\r\n]/.test(input.value)) { commit(host, input.value); return; }

        if (!isOpen(host)) { if (input.value) open(host); return; }
        var list = listOf(host);
        if (list) list.scrollTop = 0;
        filter(host);
        settle(host, true);
    });

    document.addEventListener('paste', function (e) {
        var input = e.target;
        if (!isComboInput(input)) return;
        var host = hostOf(input);
        if (modeOf(host) !== 'free' || !e.clipboardData) return;

        var text = e.clipboardData.getData('text');
        if (!splitter(host).test(text.trim())) return;

        e.preventDefault();
        var v = input.value;
        commit(host, v.slice(0, input.selectionStart) + text + v.slice(input.selectionEnd));
    });

    /* A free entry's input fires its own `change` when it loses focus with text in
       it — which would reach the app as one unsplit entry, before the commit below
       sends the same text again split. So the platform's is stopped at the window,
       ahead of every other listener, and replaced by the commit. Only a trusted
       event is: the ones commit() dispatches pass through. */
    window.addEventListener('change', function (e) {
        var input = e.target;
        if (!e.isTrusted || !isComboInput(input)) return;
        var host = hostOf(input);
        if (modeOf(host) !== 'free') return;

        e.stopImmediatePropagation();
        if (input.value.trim()) commit(host, input.value);
    }, true);

    document.addEventListener('focusout', function (e) {
        var host = hostOf(e.target);
        if (!host) return;
        if (e.relatedTarget && host.contains(e.relatedTarget)) return;

        disarm(host);
        if (!isComboInput(e.target)) return;
        if (modeOf(host) !== 'free' && e.target.value) setQuery(e.target, '');
        close(host);
    });

    // `scroll` does not bubble, hence capture.
    document.addEventListener('scroll', function (e) {
        var list = e.target;
        if (!list || !list.classList || !list.classList.contains('form-combo-list')) return;
        var host = hostOf(list);
        if (host) requestMore(host);
    }, true);

    /* After a render. An app's new rows arrive without `hidden`, the keyboard's
       option may have been replaced, and a first page shorter than the list needs
       the next one asked for with no scroll to trigger it. Only fields that are
       open are looked at, so a page with none open pays one query per mutation
       batch. `hidden` and data-active are attributes, which this does not observe,
       so nothing here re-triggers it. */
    /* A heading's data-all-selected follows its rows' aria-selected, which an app's
       render changes without adding or removing a node — so that one attribute is
       observed too, and a batch that changed nothing else only re-marks the field. */
    new MutationObserver(function (records) {
        var focused = document.activeElement;
        if (isComboInput(focused)) {
            var own = hostOf(focused);
            if (modeOf(own) === 'free' && !isOpen(own) && focused.value.trim() && listOf(own)) open(own);
        }

        var openInputs = document.querySelectorAll('[data-combo] .form-combo-input[aria-expanded="true"]');
        for (var i = 0; i < openInputs.length; i++) {
            var host = hostOf(openInputs[i]);
            var mine = records.filter(function (r) { return host.contains(r.target); });
            if (!mine.length) continue;
            if (mine.every(function (r) { return r.type === 'attributes'; })) { mark(host); continue; }
            filter(host);
            settle(host);
            requestMore(host);
        }
    }).observe(document.documentElement, {
        childList: true, subtree: true, characterData: true,
        attributes: true, attributeFilter: ['aria-selected']
    });

    /* A list that is open from the start — `.form-combo--inline` — shows its group
       actions' labels before anything has been opened or rendered. */
    function markAll() {
        Array.from(document.querySelectorAll('[data-combo]')).forEach(function (host) {
            if (host.querySelector('.form-combo-group-action')) mark(host);
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', markAll);
    else markAll();

})(window.sednaUi);

/* ── 23-composer.js ──────────────────────────────────────────────── */
/* ── Sending with Enter ──────────────────────────────────────────────────────
   Opt-in, on the composer, because the library does not know which an app wants — in a
   form whose field holds paragraphs, Enter starts a line:

     <form class="chat-composer" data-enter-submit>
       <div class="chat-composer-row">
         <textarea class="form-input" rows="1" enterkeyhint="send" aria-label="Message"></textarea>
         <button class="btn btn--brand btn--solid btn--icon" type="submit" aria-label="Send">…</button>
       </div>
     </form>

   In its textarea Enter presses the composer's submit button and Shift+Enter starts a line,
   which is the browser's own. It is a press and not a form submission, so the app hears what
   it hears from the pointer, in a `<form>` or without one. The field dispatches `change`
   first, as a browser does for Enter in a one-line field, so a binding that listens for
   `change` has the text before the click arrives.

   Enter does nothing more than not start a line while there is nothing to press: the button
   is disabled or busy (`aria-disabled`, `aria-busy`, on the button or the composer), or the
   composer offers Stop there: a `type="button"` in its place, or the one button of
   `.chat-composer-send` whose `data-state` is `submitted` or `streaming`. A held key sends once.

   Left alone: an Enter that ends an input method's word (ui._.composing), one with another
   modifier, one something has already cancelled, and one of a list open under the field — a
   `.mention-field`'s takes its keys before they come here (23-mention.js), and an app's own
   says so on the field with `aria-expanded` or `aria-activedescendant`. No member: the
   attribute is the whole API. */
(function (ui) {

    function busy(el) { return el.getAttribute('aria-busy') === 'true'; }

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter' || e.defaultPrevented || e.shiftKey || e.altKey || e.ctrlKey || e.metaKey) return;
        var field = e.target;
        if (!field || field.tagName !== 'TEXTAREA' || ui._.composing(e)) return;
        var composer = field.closest('.chat-composer[data-enter-submit]');
        if (!composer) return;
        if (field.getAttribute('aria-expanded') === 'true' || field.getAttribute('aria-activedescendant')) return;

        e.preventDefault();
        var send = composer.querySelector('button[type="submit"]');
        if (e.repeat || !send || send.matches(':disabled, [aria-disabled="true"]') || busy(send) || busy(composer)
            || send.closest('.chat-composer-send:is([data-state="submitted"], [data-state="streaming"])')) return;
        field.dispatchEvent(new Event('change', { bubbles: true }));
        send.click();
    });

})(window.sednaUi);

/* ── 23-days.js ──────────────────────────────────────────────── */
/* ── Days, months and years: one tab stop and the arrow keys ─────────────────
   A date picker's grid of days (`.cal-month`), its grid of months (`.cal-months`) and its
   grid of years (`.cal-years`) are rows of `<button>`s the app writes:

     <div class="cal-month cal-month--mini">
       <div class="cal-row">
         <span class="cal-day cal-day--outside"></span>
         <button class="cal-day" type="button" aria-label="Tuesday 1 September 2026" aria-pressed="false">1</button>
         …

   A grid with a button for each day would be 31 tab stops. This keeps ONE of them: the day
   in the grid that is chosen (`aria-pressed="true"`), else today (`aria-current`), else the
   first enabled one, and moves it as the reader moves. The arrow keys move between buttons —
   Left and Right by one (mirrored in a right-to-left page), Up and Down to the button in the
   row above or below nearest across, Home and End to the first and last of the row — and skip a
   disabled button (`disabled` or `aria-disabled="true"`). An arrow with nowhere to go — the edge
   of the grid — is left to the page. A press of Enter or Space is the button's own. The part writes
   `tabindex` on the app's buttons, an attribute a render leaves alone while the app writes none.

   A month grid whose days are not buttons — a calendar of events — is left as it is.
   This part adds no member to `sednaUi`.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var GROUP = '.cal-month, .cal-months, .cal-years';
    var ITEM = 'button.cal-day, button.cal-pick';


    function groupOf(el) { return el && el.closest ? el.closest(GROUP) : null; }

    function itemsOf(group) {
        return Array.from(group.querySelectorAll(ITEM)).filter(function (b) { return groupOf(b) === group; });
    }

    // A day the reader cannot choose: disabled, or marked so for assistive technology.
    function off(b) { return b.disabled || b.getAttribute('aria-disabled') === 'true'; }
    function enabled(list) { return list.filter(function (b) { return !off(b); }); }

    // The one that holds the tab stop: the chosen one, else the current one, else the first.
    function stopOf(list) {
        var on = enabled(list);
        for (var i = 0; i < on.length; i++) if (on[i].getAttribute('aria-pressed') === 'true') return on[i];
        for (var j = 0; j < on.length; j++) if (on[j].hasAttribute('aria-current')) return on[j];
        return on[0] || null;
    }

    function rove(group, stop) {
        var list = itemsOf(group);
        stop = stop || stopOf(list);
        list.forEach(function (b) {
            var want = b === stop ? '0' : '-1';
            if (b.getAttribute('tabindex') !== want) b.setAttribute('tabindex', want);
        });
    }

    function init() {
        Array.from(document.querySelectorAll(GROUP)).forEach(function (g) {
            // Where the reader is, the stop stays; elsewhere it follows what is chosen.
            if (g.querySelector(ITEM)) rove(g, g.contains(document.activeElement) ? groupHolds(g) : null);
        });
    }

    // The enabled button that holds the tab stop now, if there is one.
    function groupHolds(group) {
        var list = enabled(itemsOf(group));
        for (var i = 0; i < list.length; i++) if (list[i].getAttribute('tabindex') === '0') return list[i];
        return null;
    }

    // The enabled button in the next row up or down, nearest across.
    function across(list, from, down) {
        var here = from.getBoundingClientRect();
        var best = null, bestTop = null, bestGap = null;
        enabled(list).forEach(function (b) {
            var r = b.getBoundingClientRect();
            var dy = down ? r.top - here.top : here.top - r.top;
            if (dy < 1) return;
            var gap = Math.abs((r.left + r.width / 2) - (here.left + here.width / 2));
            if (bestTop === null || dy < bestTop - 1 || (Math.abs(dy - bestTop) <= 1 && gap < bestGap)) {
                best = b; bestTop = dy; bestGap = gap;
            }
        });
        return best;
    }

    function rowOf(list, from) {
        var top = from.getBoundingClientRect().top;
        return enabled(list).filter(function (b) { return Math.abs(b.getBoundingClientRect().top - top) < 1; });
    }

    function target(group, from, key) {
        var all = itemsOf(group), on = enabled(all);
        var at = on.indexOf(from);
        var rtl = getComputedStyle(group).direction === 'rtl';
        if (key === 'ArrowRight') return on[at + (rtl ? -1 : 1)] || null;
        if (key === 'ArrowLeft') return on[at + (rtl ? 1 : -1)] || null;
        if (key === 'ArrowDown') return across(all, from, true);
        if (key === 'ArrowUp') return across(all, from, false);
        var row = rowOf(all, from);
        if (key === 'Home') return row[rtl ? row.length - 1 : 0] || null;
        if (key === 'End') return row[rtl ? 0 : row.length - 1] || null;
        return null;
    }

    document.addEventListener('keydown', function (e) {
        if (ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
        if (!/^(Arrow(Left|Right|Up|Down)|Home|End)$/.test(e.key)) return;
        var from = e.target instanceof Element ? e.target.closest(ITEM) : null;
        var group = from ? groupOf(from) : null;
        if (!group) return;
        // At the edge of the grid there is nowhere to go, and the key goes on to the page.
        var next = target(group, from, e.key);
        if (!next) return;
        e.preventDefault();
        rove(group, next);
        next.focus();
    });

    document.addEventListener('focusin', function (e) {
        var from = e.target instanceof Element ? e.target.closest(ITEM) : null;
        var group = from ? groupOf(from) : null;
        if (group && !off(from)) rove(group, from);
    });

    var soon = ui._.coalesce(function () { init(); });

    function start() {
        init();
        // A render that swaps the days or marks a different one chosen moves the stop.
        new MutationObserver(soon).observe(document.documentElement,
            { childList: true, subtree: true, attributes: true, attributeFilter: ['aria-pressed', 'disabled'] });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();

})(window.sednaUi);

/* ── 23-ghost.js ──────────────────────────────────────────────── */
/* ── Ghost text ──────────────────────────────────────────────────────────────
   An inline suggestion the reader accepts with Tab. The app writes the suggestion
   on the textarea and an empty mirror beside it; this part shows the part of the
   suggestion not yet typed, after the caret, in the mirror:

     <div class="ghost-field">
       <textarea class="form-input" data-suggestion="Restart the sync worker on src-db-14"></textarea>
       <div class="ghost-text" aria-hidden="true"></div>
       <p class="visually-hidden" aria-live="polite" data-ghost-live
          data-ghost-said="Suggestion: {suggestion}. Press Tab to accept it."></p>
     </div>

   The suggestion shows while the textarea has the focus, the caret is at the end
   with nothing selected, and what is typed is the start of the suggestion, ignoring
   case. Tab writes the rest into the value, puts the caret after it and dispatches
   a bubbling `input`, so `@bind:event="oninput"` picks it up. Escape dismisses it,
   and so does typing something it does not start with; a dismissed suggestion stays
   away until the app writes a different one. The app updates `data-suggestion` as
   the reader types — removing it, or writing an empty one, shows nothing.

   THE SUGGESTION IS HEARD BEFORE TAB CAN INSERT IT. The mirror is hidden from assistive
   technology, so a reader who cannot see it would press Tab to leave the field and get
   unheard text inserted. The `[data-ghost-live]` element in the `.ghost-field` is the
   app's live region: when a suggestion appears — including in an empty field, where it
   shows on focus — the script writes the app's sentence into it, `data-ghost-said` with
   {suggestion} filled in, or the suggestion alone where there is none. It is written once
   per suggestion, not on every character typed towards it, and emptied when the suggestion
   goes. An app that offers suggestions writes the element; leave it empty in the markup.

   No word here is the script's: the mirror shows the reader's text and the app's
   suggestion, written as its `data-ghost-typed` and `data-ghost-rest` attributes,
   which the stylesheet draws with `content: attr()` — the typed part invisible, to
   push the rest to where the caret is.

   ── What is measured ──
   The mirror has to wrap where the textarea wraps. The part copies the textarea's
   computed font, spacing, padding and border widths onto it and lays it over the
   textarea's box, adding the width of a scrollbar on the side it is on, and keeps
   its scroll position with the textarea's. That is all it measures.

   ── Limits ──
   A textarea only. Left to right and right to left both work; text mixing the two
   directions at the join is drawn by the mirror's own bidi run, which can differ
   from the textarea's. Accepting replaces the value, so the browser's undo does not
   take it back.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var COPIED = [
        'boxSizing', 'fontFamily', 'fontSize', 'fontWeight', 'fontStyle', 'fontVariant', 'fontStretch',
        'fontFeatureSettings', 'lineHeight', 'letterSpacing', 'wordSpacing', 'textIndent', 'textTransform',
        'tabSize', 'direction', 'textAlign', 'paddingTop', 'paddingRight', 'paddingBottom', 'paddingLeft',
        'borderTopWidth', 'borderRightWidth', 'borderBottomWidth', 'borderLeftWidth'
    ];

    var dismissed = new WeakMap();

    function field(target) {
        var el = ui._.el(target);
        return el && el.matches('textarea[data-suggestion]') ? el : null;
    }

    function mirrorOf(area) {
        var host = area.closest('.ghost-field');
        return host ? host.querySelector('.ghost-text') : null;
    }

    function liveOf(area) {
        var host = area.closest('.ghost-field');
        return host ? host.querySelector('[data-ghost-live]') : null;
    }

    function areaOf(mirror) {
        var host = mirror.closest('.ghost-field');
        return host ? host.querySelector('textarea[data-suggestion]') : null;
    }

    // The suggestion each field last said aloud, so it is said once and not on every character.
    var said = new WeakMap();

    function announce(area) {
        var live = liveOf(area);
        var suggestion = area.getAttribute('data-suggestion') || '';
        if (!live || said.get(area) === suggestion) return;
        said.set(area, suggestion);
        var sentence = live.getAttribute('data-ghost-said');
        live.textContent = sentence ? sentence.replace(/\{suggestion\}/g, function () { return suggestion; }) : suggestion;
    }

    function clear(mirror) {
        if (!mirror) return;
        mirror.removeAttribute('data-ghost-typed');
        mirror.removeAttribute('data-ghost-rest');
        var area = areaOf(mirror);
        var live = area ? liveOf(area) : null;
        if (live) live.textContent = '';
        if (area) said.delete(area);
    }

    // The rest of the suggestion to show after what is typed, or '' for none.
    function rest(area) {
        var suggestion = area.getAttribute('data-suggestion') || '';
        var value = area.value;
        if (!suggestion || suggestion.length <= value.length) return '';
        if (dismissed.get(area) === suggestion) return '';
        if (suggestion.slice(0, value.length).toLowerCase() !== value.toLowerCase()) return '';
        return suggestion.slice(value.length);
    }

    function lay(area, mirror) {
        var cs = getComputedStyle(area);
        for (var i = 0; i < COPIED.length; i++) mirror.style[COPIED[i]] = cs[COPIED[i]];
        mirror.style.borderStyle = 'solid';
        // A scrollbar narrows the text; the mirror has none, so it gets the room back
        // as padding on the scrollbar's side.
        var bar = area.offsetWidth - area.clientWidth
            - (parseFloat(cs.borderLeftWidth) || 0) - (parseFloat(cs.borderRightWidth) || 0);
        if (bar > 0) {
            var side = cs.direction === 'rtl' ? 'paddingLeft' : 'paddingRight';
            mirror.style[side] = ((parseFloat(cs[side]) || 0) + bar) + 'px';
        }
        mirror.style.left = area.offsetLeft + 'px';
        mirror.style.top = area.offsetTop + 'px';
        mirror.style.width = area.offsetWidth + 'px';
        mirror.style.height = area.offsetHeight + 'px';
        mirror.scrollTop = area.scrollTop;
    }

    function refresh(area) {
        var mirror = mirrorOf(area);
        if (!mirror) return;
        var shown = '';
        if (document.activeElement === area && area.selectionStart === area.value.length
            && area.selectionEnd === area.value.length) {
            shown = rest(area);
        }
        if (!shown) { clear(mirror); return; }
        mirror.setAttribute('data-ghost-typed', area.value);
        mirror.setAttribute('data-ghost-rest', shown);
        lay(area, mirror);
        announce(area);
    }

    function accept(area) {
        var mirror = mirrorOf(area);
        if (!mirror || !mirror.hasAttribute('data-ghost-rest')) return false;
        var value = area.value + mirror.getAttribute('data-ghost-rest');
        clear(mirror);
        area.value = value;
        area.setSelectionRange(value.length, value.length);
        area.dispatchEvent(new Event('input', { bubbles: true }));
        return true;
    }

    function dismiss(area) {
        dismissed.set(area, area.getAttribute('data-suggestion') || '');
        clear(mirrorOf(area));
    }

    document.addEventListener('input', function (e) {
        var area = field(e.target);
        if (!area) return;
        if (e.isComposing) { clear(mirrorOf(area)); return; }
        // Typing that leaves the suggestion behind dismisses it.
        var suggestion = area.getAttribute('data-suggestion') || '';
        var value = area.value;
        if (suggestion && value && suggestion.slice(0, value.length).toLowerCase() !== value.toLowerCase()) {
            dismiss(area);
            return;
        }
        refresh(area);
    });

    document.addEventListener('keydown', function (e) {
        var area = field(e.target);
        if (!area || e.defaultPrevented || ui._.composing(e)) return;
        var mirror = mirrorOf(area);
        if (!mirror || !mirror.hasAttribute('data-ghost-rest')) return;

        if (e.key === 'Tab' && !e.shiftKey && !e.altKey && !e.ctrlKey && !e.metaKey) {
            e.preventDefault();
            accept(area);
        } else if (e.key === 'Escape') {
            e.preventDefault();
            e.stopPropagation();
            dismiss(area);
        }
    }, true);

    // The caret leaving the end, or the field losing the focus, takes the suggestion
    // away; coming back brings it back.
    function follow() {
        var area = field(document.activeElement);
        if (area) refresh(area);
    }
    document.addEventListener('selectionchange', follow);
    document.addEventListener('keyup', follow);
    document.addEventListener('pointerup', follow);
    document.addEventListener('focusin', function (e) { var area = field(e.target); if (area) refresh(area); });
    document.addEventListener('focusout', function (e) { var area = field(e.target); if (area) clear(mirrorOf(area)); });

    // `scroll` does not bubble.
    document.addEventListener('scroll', function (e) {
        var area = field(e.target);
        var mirror = area ? mirrorOf(area) : null;
        if (mirror) mirror.scrollTop = area.scrollTop;
    }, true);
    window.addEventListener('resize', follow);

    // The app writes a new suggestion as the reader types, usually after the input
    // event that asked for it.
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
            var area = field(records[i].target);
            if (area && area === document.activeElement) refresh(area);
            else if (area) clear(mirrorOf(area));
        }
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['data-suggestion'], subtree: true });

    ui.ghost = {
        /* Shows, moves or takes down the suggestion of a textarea, after the app changed
           something this part does not hear — its size, its font. */
        refresh: function (area) { area = field(area); if (area) refresh(area); },
        /* Writes the shown suggestion into the value, as Tab does. Returns whether there was one. */
        accept: function (area) { area = field(area); return area ? accept(area) : false; },
        /* Dismisses the current suggestion, as Escape does. */
        dismiss: function (area) { area = field(area); if (area) dismiss(area); }
    };

})(window.sednaUi);

/* ── 23-mention.js ──────────────────────────────────────────────── */
/* ── Mentions ────────────────────────────────────────────────────────────────
   "@" in a textarea opens the app's own list of who can be named, and the one chosen
   is written into the text. The list is a `.menu` the app writes beside the field —
   every person, every word — and names from the field with `data-mention`:

     <div class="mention-field">
       <textarea class="form-input" data-mention="people" aria-label="Comment"></textarea>
       <div class="menu" id="people" hidden aria-label="People">
         <button class="menu-item" type="button" tabindex="-1" data-mention-value="alex.fischer">
           <span class="avatar avatar--xs">AF</span><span>Alex Fischer</span>
         </button>
         …
       </div>
     </div>

   "@" at the start of the text or after a space opens it; what follows filters the
   items as the reader types, ranked by the palette's matcher (ui._.score) against an
   item's `data-label` or its text and against its `data-mention-value`. An item that
   does not match is `hidden`; nothing matching, a space, or the caret leaving the word
   closes the list. A list that changes while it is open — an app filling it from a
   search of its own — is filtered again at the next key.

   The focus stays in the field. Up and Down move the item marked `data-active` and
   `aria-selected`, which the field points at with `aria-activedescendant`; Enter or
   Tab writes "@" and the item's `data-mention-value` and a space in place of what was
   typed, puts the caret after it and dispatches a bubbling `input`, so a binding on
   the field hears it; Escape closes the list until another "@" is typed. While the
   list is open those keys reach no other handler — a composer's own Enter-to-send
   waits until it closes. A press on an item writes it the same way; the focus
   leaving the field, or a scroll that moves it, closes the list.

   The list is placed by the stylesheet, anchored to `.mention-field` (58-menu.css):
   nothing here measures the caret. The script writes the listbox and option roles,
   ids for items that have none, and the state above — no element and no word.
   Writing replaces the selection with setRangeText, so the browser's undo does not
   take it back.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var TRIGGER = /(^|\s)@([^\s@]{0,40})$/;

    var open = null;    // { field, list, start, end } while a list is open
    var dismissed = new WeakMap();

    function fieldOf(el) {
        return el && el.nodeType === 1 && el.matches('textarea[data-mention], input[data-mention]') ? el : null;
    }

    function listOf(field) {
        var id = field.getAttribute('data-mention');
        return id ? document.getElementById(id) : null;
    }

    function itemsOf(list) {
        return Array.prototype.filter.call(list.querySelectorAll('.menu-item[data-mention-value]'), function (item) {
            return !item.disabled && item.getAttribute('aria-disabled') !== 'true';
        });
    }

    function shown(list) {
        return itemsOf(list).filter(function (item) { return !item.hidden; });
    }

    function labelOf(item) {
        return String(item.getAttribute('data-label') || item.textContent || '').trim();
    }

    function setActive(list, field, item) {
        var all = itemsOf(list);
        for (var i = 0; i < all.length; i++) {
            var on = all[i] === item;
            all[i].toggleAttribute('data-active', on);
            all[i].setAttribute('aria-selected', on ? 'true' : 'false');
        }
        if (item) {
            field.setAttribute('aria-activedescendant', ui._.idOf(item, 'sedna-mention-'));
            item.scrollIntoView({ block: 'nearest' });
        } else {
            field.removeAttribute('aria-activedescendant');
        }
    }

    function close() {
        if (!open) return;
        var was = open;
        open = null;
        was.list.hidden = true;
        setActive(was.list, was.field, null);
    }

    // The "@" the caret is after, in this field: { start, end, query } or null.
    function triggerIn(field) {
        if (field.selectionStart !== field.selectionEnd) return null;
        var end = field.selectionStart;
        var m = TRIGGER.exec(field.value.slice(0, end));
        if (!m) return null;
        return { start: end - m[2].length - 1, end: end, query: m[2] };
    }

    function update(field, typed) {
        var at = triggerIn(field);
        var list = listOf(field);
        if (!at || !list) {
            dismissed.delete(field);
            if (open && open.field === field) close();
            return;
        }
        if (dismissed.get(field) === at.start) return;
        if (!typed && !(open && open.field === field)) return;

        var all = itemsOf(list), any = false;
        for (var i = 0; i < all.length; i++) {
            var item = all[i];
            var match = !at.query
                || ui._.score(at.query, labelOf(item), 0) >= 0
                || ui._.score(at.query, item.getAttribute('data-mention-value') || '', 0) >= 0;
            item.hidden = !match;
            if (match) any = true;
        }
        if (!any) {
            if (open && open.field === field) close();
            return;
        }

        if (open && open.list !== list) close();
        list.setAttribute('role', 'listbox');
        var listId = ui._.idOf(list, 'sedna-mention-list-');
        for (var k = 0; k < all.length; k++) all[k].setAttribute('role', 'option');
        if (!field.hasAttribute('aria-controls')) field.setAttribute('aria-controls', listId);
        list.hidden = false;
        open = { field: field, list: list, start: at.start, end: at.end };

        var visible = shown(list);
        var current = visible.filter(function (it) { return it.hasAttribute('data-active'); })[0];
        setActive(list, field, current || visible[0]);
    }

    function choose(item) {
        if (!open || !item) return;
        var field = open.field, start = open.start;
        var end = field.selectionStart;
        var text = '@' + item.getAttribute('data-mention-value') + ' ';
        close();
        field.setRangeText(text, start, end, 'end');
        field.dispatchEvent(new Event('input', { bubbles: true }));
    }

    function move(step) {
        var visible = shown(open.list);
        if (!visible.length) return;
        var at = -1;
        for (var i = 0; i < visible.length; i++) if (visible[i].hasAttribute('data-active')) at = i;
        setActive(open.list, open.field, visible[(at + step + visible.length) % visible.length]);
    }

    ui.mention = {
        // Closes an open list. An app calls this when it takes the field away mid-word.
        close: close
    };

    document.addEventListener('input', function (e) {
        var field = fieldOf(e.target);
        if (field) update(field, true);
    });

    // A caret moved by a key or a press re-reads the word it is in; it never opens a list.
    document.addEventListener('keyup', function (e) {
        if (!open || e.target !== open.field) return;
        if (/^(ArrowLeft|ArrowRight|Home|End)$/.test(e.key)) update(open.field, false);
    });
    document.addEventListener('click', function (e) {
        if (open && e.target === open.field) update(open.field, false);
    });

    // On the window, while capturing, so a handler of the app's on the field — Enter to
    // send — does not hear a key the list took.
    window.addEventListener('keydown', function (e) {
        // A render that took the list away took the choice with it; the key is the field's again.
        if (open && !open.list.isConnected) close();
        if (!open || e.target !== open.field || ui._.composing(e)) return;
        var plain = !e.altKey && !e.ctrlKey && !e.metaKey && !e.shiftKey;
        if (e.key === 'ArrowDown' && plain) move(1);
        else if (e.key === 'ArrowUp' && plain) move(-1);
        else if ((e.key === 'PageUp' || e.key === 'PageDown') && plain) {
            var ends = shown(open.list);
            if (ends.length) setActive(open.list, open.field, ends[e.key === 'PageUp' ? 0 : ends.length - 1]);
        } else if (plain && ui._.keyIdle(open.field, e.key)) {
            // Nothing for the caret to do, and the page would scroll by it and close the list.
        }
        else if ((e.key === 'Enter' || e.key === 'Tab') && plain) {
            choose(shown(open.list).filter(function (it) { return it.hasAttribute('data-active'); })[0]);
        } else if (e.key === 'Escape') {
            dismissed.set(open.field, open.start);
            close();
        } else return;
        e.preventDefault();
        e.stopPropagation();
    }, true);

    // A press on an item keeps the focus in the field, so the caret is still there.
    document.addEventListener('mousedown', function (e) {
        if (open && e.target instanceof Element && open.list.contains(e.target) && e.target.closest('.menu-item')) e.preventDefault();
    });
    document.addEventListener('click', function (e) {
        if (!open || !(e.target instanceof Element)) return;
        var item = e.target.closest('.menu-item[data-mention-value]');
        if (item && open.list.contains(item) && !item.hidden) choose(item);
    });
    document.addEventListener('pointermove', function (e) {
        if (!open || !(e.target instanceof Element)) return;
        var item = e.target.closest('.menu-item[data-mention-value]');
        if (item && open.list.contains(item) && !item.hidden && !item.hasAttribute('data-active')) setActive(open.list, open.field, item);
    });

    document.addEventListener('focusout', function (e) {
        if (open && e.target === open.field) close();
    });

    // The list is anchored to the field by the stylesheet, which does not follow a
    // scroll (22-anchored.js): a scroll that moves the field closes it.
    document.addEventListener('scroll', function (e) {
        if (!open) return;
        var scroller = e.target === document ? document.documentElement : e.target;
        if (!scroller || scroller.nodeType !== 1 || scroller === open.field) return;
        if (open.list === scroller || open.list.contains(scroller)) return;
        if (scroller.contains(open.field)) close();
    }, true);

})(window.sednaUi);

/* ── 23-nav.js ──────────────────────────────────────────────── */
/* ── Nav filter, area rail and bottom bar, delegated ──────────────────────────
   Three nav behaviours, each opt-in by attribute and each read by CSS in the frame
   parts: 14-frame-nav-filter.css, 22-frame-nav-areas.css and 24-frame-bottombar.css.

   THE FILTER. An input carrying data-nav-filter narrows the .nav it sits in:

     <div class="nav-filter">
       <i class="ri-filter-3-line" aria-hidden="true"></i>
       <input class="nav-filter-input" type="search" aria-label="Filter pages" data-nav-filter>
     </div>

   While it holds text, .nav gets data-filtering and every .nav-scroll link that does
   not match gets data-nav-miss; the CSS hides those, the sections and groups left
   empty, and opens the closed groups that still hold a match. A link matches when
   every word typed appears in its text or its data-keywords. Enter follows the first
   match, Escape clears, and following any link clears too, so the nav the reader
   lands on is whole again.

   It tests containment and does not call ui._.score. That matcher ranks, and a
   ranked list can afford a subsequence hit because a weak match sinks to the
   bottom. A filter has no bottom: every hit shows at the same weight, and "tab"
   would keep "Status bar" beside "Tables".

   THE AREA RAIL. A .nav-area button carrying data-nav-area shows the panel named by
   its aria-controls and hides its siblings' panels, keeping aria-expanded in step:

     <button class="nav-area" type="button" aria-controls="area-stock"
             aria-expanded="false" data-nav-area>…</button>

   An app that decides the current area in C# should NOT add data-nav-area — it would
   then have two things setting `hidden`. Render the panel from the current address
   and make each rail item a link to its area, as the tabs note says of data-tabs.

   THE BOTTOM BAR. A .bottombar carrying data-hide-on-scroll steps its items out of the
   way while the reader scrolls down and brings them back on the way up, by writing
   data-away. It follows the scroller it shares a container with — .page, beside it in
   .content — or the document. Focus moving into the bar brings it back, so a keyboard
   user never tabs onto an item they cannot see.

   MOVING BETWEEN REGIONS. F6 moves focus to the next region of the frame and Shift+F6
   to the previous, wrapping at both ends. A region is a landmark — header, nav, main,
   aside, footer or an element with a landmark role (a header or footer inside an
   article, aside, main, nav or section is not one) — a .topbar, .sidebar or .bottombar,
   or an open dialog that is not modal: a modeless drawer or sheet. Only the outermost
   counts, so the nav inside a sidebar is not a stop of its own; a region inside an open
   dialog is part of the dialog. Regions are visited in document order, skipping one
   that is not rendered, is invisible, is inert or aria-hidden, or lies wholly beside the
   viewport, as an off-canvas drawer does.

   Focus goes to the region's first element Tab would reach. A region with none takes
   the focus itself: the script gives it tabindex="-1" for as long as it holds the
   focus, unless it already had a tabindex, and takes the attribute away on blur.

   While a modal dialog is open, F6 is left to the browser: the dialog is the only
   region there is, and the rest of the page is inert.

   None of these behaviours inserts or removes an element, and each writes only attributes
   an app does not render itself, so a Blazor re-render has nothing to revert.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    function words(text) {
        return text.toLowerCase().split(/\s+/).filter(function (w) { return w.length > 0; });
    }

    function links(nav) {
        return nav.querySelectorAll('.nav-scroll .nav-link');
    }

    function apply(input) {
        var nav = input.closest('.nav');
        if (!nav) return 0;

        var terms = words(input.value);
        var all = links(nav);
        var hits = 0;

        if (terms.length === 0) nav.removeAttribute('data-filtering');
        else nav.setAttribute('data-filtering', '');

        for (var i = 0; i < all.length; i++) {
            var hay = (all[i].textContent + ' ' + (all[i].getAttribute('data-keywords') || '')).toLowerCase();
            var hit = terms.every(function (t) { return hay.indexOf(t) >= 0; });
            if (hit) { hits++; all[i].removeAttribute('data-nav-miss'); }
            else all[i].setAttribute('data-nav-miss', '');
        }
        return hits;
    }

    // Said with an `input`, as a reader's own clearing is, so a binding on the field sees it; the
    // delegated handler below brings the links back.
    function clear(input) {
        if (!input.value) return;
        input.value = '';
        input.dispatchEvent(new Event('input', { bubbles: true }));
    }

    function showArea(item) {
        var sidebar = item.closest('.sidebar') || document;
        var items = sidebar.querySelectorAll('[data-nav-area]');
        for (var i = 0; i < items.length; i++) {
            var isIt = items[i] === item;
            items[i].setAttribute('aria-expanded', String(isIt));
            var panel = document.getElementById(items[i].getAttribute('aria-controls') || '');
            if (panel) panel.hidden = !isIt;
        }
    }

    ui.nav = {
        // Filters the nav an input belongs to, optionally setting what it holds
        // first. Returns how many links match; a blank query restores the nav.
        filter: function (target, query) {
            var input = ui._.el(target);
            if (!input) return 0;
            if (typeof query === 'string') input.value = query;
            return apply(input);
        },
        // Shows an area's panel, by rail item or by the panel's id.
        showArea: function (itemOrPanelId) {
            var named = typeof itemOrPanelId === 'string'
                && document.querySelector('[data-nav-area][aria-controls="' + CSS.escape(itemOrPanelId) + '"]');
            var item = named || ui._.el(itemOrPanelId);
            if (item && item.matches('[data-nav-area]')) showArea(item);
        },
        // Moves the focus to the next region (1) or the previous (-1), as F6 and
        // Shift+F6 do. Answers the region, or null.
        moveRegion: function (step) { return moveRegion(step < 0 ? -1 : 1); }
    };

    // Direction, not offset: the bar leaves on the way down and returns on the way up,
    // wherever on the page that happens. A few pixels either way is a trackpad settling,
    // not a decision.
    //
    // The bar is in the flow, so its leaving makes the scroller taller — and at the
    // end of a page the browser answers by clamping scrollTop upwards, which reads as
    // the reader scrolling back up. That clamp is recognised by what it is, a move up that
    // lands on the very end, and is the only movement the bar causes that is not acted on:
    // a reader's reversal of direction past the threshold brings the bar back at once, in
    // the same gesture.
    var lastY = new WeakMap();

    document.addEventListener('scroll', function (e) {
        var bars = document.querySelectorAll('.bottombar[data-hide-on-scroll]');
        if (bars.length === 0) return;

        var root = document.scrollingElement;
        var scroller = e.target === document ? root : e.target;
        if (!scroller || scroller.nodeType !== 1) return;

        var y = scroller.scrollTop;
        // Over a flowing page the bar slides and the page keeps its height, so nothing is
        // clamped: its end is a place the reader reached, and the bar is back there.
        var over = scroller === root && y >= root.scrollHeight - root.clientHeight - 1
            && document.querySelector('.layout--flow > .content > .bottombar[data-hide-on-scroll]');
        if (over) { over.removeAttribute('data-away'); lastY.set(scroller, y); return; }
        var last = lastY.has(scroller) ? lastY.get(scroller) : 0;
        // Up, and still at the very end: that is the browser clamping a scroller that grew,
        // never the reader, who leaves the end on the way up.
        if (y < last && y >= scroller.scrollHeight - scroller.clientHeight - 1) { lastY.set(scroller, y); return; }
        if (Math.abs(y - last) < 8) return;
        lastY.set(scroller, y);

        var away = y > last && y > 40;
        for (var i = 0; i < bars.length; i++) {
            var shared = scroller === root || (bars[i].parentElement && bars[i].parentElement.contains(scroller));
            if (!shared || bars[i].contains(scroller)) continue;
            var was = bars[i].hasAttribute('data-away');
            if (away && !was && !bars[i].contains(document.activeElement)) bars[i].setAttribute('data-away', '');
            else if (!away && was) bars[i].removeAttribute('data-away');
            else continue;
        }
    }, true);

    document.addEventListener('focusin', function (e) {
        var bar = e.target.closest && e.target.closest('.bottombar[data-away]');
        if (bar) bar.removeAttribute('data-away');
    });

    document.addEventListener('input', function (e) {
        if (e.target.matches && e.target.matches('[data-nav-filter]')) apply(e.target);
    });

    // Links a render adds under a filter that is on are held to it as well.
    new MutationObserver(function (records) {
        if (!records.some(function (r) { return r.addedNodes.length; })) return;
        document.querySelectorAll('.nav[data-filtering] [data-nav-filter]').forEach(apply);
    }).observe(document.documentElement, { childList: true, subtree: true });

    document.addEventListener('keydown', function (e) {
        var input = e.target.closest && e.target.closest('[data-nav-filter]');
        if (!input || ui._.composing(e)) return;

        if (e.key === 'Escape' && input.value) {
            e.preventDefault();
            clear(input);
        } else if (e.key === 'Enter') {
            var nav = input.closest('.nav');
            var first = nav && nav.querySelector('.nav-scroll .nav-link:not([data-nav-miss])');
            if (first && nav.hasAttribute('data-filtering')) {
                e.preventDefault();
                first.click();
            }
        }
    });

    document.addEventListener('click', function (e) {
        var area = e.target.closest('[data-nav-area]');
        if (area) {
            e.preventDefault();
            showArea(area);
            return;
        }

        // Following a link out of a filtered nav clears the filter. Deferred, so the
        // click's own navigation is not raced by the re-render it would cause.
        var link = e.target.closest('.nav[data-filtering] .nav-scroll .nav-link');
        if (link) {
            var input = link.closest('.nav').querySelector('[data-nav-filter]');
            if (input) setTimeout(function () { clear(input); }, 0);
        }
    });

    /* ── Moving between regions ───────────────────────────────────────────────── */

    var REGION = 'header, nav, main, aside, footer, [role="banner"], [role="navigation"], [role="main"], ' +
        '[role="complementary"], [role="contentinfo"], [role="search"], [role="region"], ' +
        '.topbar, .sidebar, .bottombar, dialog[open]';
    var TABBABLE = 'a[href], area[href], button, input:not([type="hidden"]), select, textarea, summary, ' +
        'iframe, audio[controls], video[controls], [contenteditable=""], [contenteditable="true"], [tabindex]';

    function shown(el) {
        if (el.closest('[inert], [aria-hidden="true"]')) return false;
        if (el.checkVisibility && !el.checkVisibility({ visibilityProperty: true })) return false;
        if (!el.getClientRects().length) return false;
        var r = el.getBoundingClientRect();
        // Wholly beside the viewport: an off-canvas drawer, moved out by a transform.
        return r.right > 0 && r.left < window.innerWidth;
    }

    function landmark(el) {
        if (el.tagName === 'DIALOG') return !el.matches(':modal');
        // A header or footer scoped to a section of content is not a landmark.
        if (!el.hasAttribute('role') && (el.tagName === 'HEADER' || el.tagName === 'FOOTER') &&
            !el.matches('.topbar, .bottombar') &&
            el.parentElement && el.parentElement.closest('article, aside, main, nav, section')) return false;
        return true;
    }

    // The frame's regions, outermost only, in document order.
    function regions() {
        var all = Array.prototype.filter.call(document.querySelectorAll(REGION), landmark);
        return all.filter(function (el) {
            for (var i = 0; i < all.length; i++) {
                // A dialog is a region of its own wherever it sits; anything else inside
                // another region is part of it.
                if (all[i] !== el && all[i].contains(el) && el.tagName !== 'DIALOG') return false;
            }
            return shown(el);
        });
    }

    function firstTabbable(region) {
        var all = region.querySelectorAll(TABBABLE);
        for (var i = 0; i < all.length; i++) {
            var el = all[i];
            if (el.tabIndex < 0 || el.disabled) continue;
            if (!shown(el)) continue;
            // Inside a closed <details>, only its summary is reachable.
            var closed = el.closest('details:not([open])');
            if (closed && el.tagName !== 'SUMMARY' && !el.closest('summary')) continue;
            return el;
        }
        return null;
    }

    function enterRegion(region) {
        var target = firstTabbable(region);
        if (target) { target.focus(); return; }
        if (!region.hasAttribute('tabindex')) {
            region.setAttribute('tabindex', '-1');
            region.addEventListener('blur', function lose() {
                region.removeEventListener('blur', lose);
                region.removeAttribute('tabindex');
            });
        }
        region.focus();
    }

    /* Moves the focus one region on (1) or back (-1) and answers the region, or null
       with none to go to or while a modal dialog is open. */
    function moveRegion(step) {
        if (document.querySelector('dialog:modal')) return null;
        var list = regions();
        if (!list.length) return null;

        // The innermost region holding the focus: descendants follow their ancestors in
        // document order, so the last one that contains it.
        var active = document.activeElement;
        var at = -1;
        for (var i = 0; i < list.length; i++) if (active && list[i].contains(active)) at = i;

        var next = at < 0
            ? (step > 0 ? 0 : list.length - 1)
            : (at + (step > 0 ? 1 : -1) + list.length) % list.length;
        enterRegion(list[next]);
        return list[next];
    }

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'F6' || e.defaultPrevented || ui._.composing(e) || e.ctrlKey || e.altKey || e.metaKey) return;
        if (moveRegion(e.shiftKey ? -1 : 1)) e.preventDefault();
    });

})(window.sednaUi);

/* ── 23-rows.js ──────────────────────────────────────────────── */
/* ── Rows the app renders under an input ─────────────────────────────────────
   The keyboard over a result list whose rows the app writes on each keystroke, for the
   command palette (24-palette.js) and the header search (25-search.js). As in the combo
   field with data-combo-source="server", the app owns the rows and this file turns the
   keys into the click the app already handles. Focus stays in the input.

   What is written onto the app's elements is attributes the app does not render: the
   combobox and listbox roles, aria-activedescendant on the input, aria-selected on each
   row, `tabindex="-1"` on a row that is a link or a button, and an id on a row that has none.

   A RENDER KEEPS THE READER'S PLACE. Until an arrow key moves it the active row is the
   first one, whatever arrives. Once moved it is that row: the same element while its id
   stands, else the row that carries the id now — a framework reuses an element for another
   record, and writes a record into another element. So a row's id names its record.

   WHILE THE LIST IS BUSY — aria-busy="true" on it or on an element around it in the surface —
   its rows still answer the query before. Enter then picks only a row the reader moved to.

   THE RESULT IS SAID. The surface's live region is the app's, and so are its sentences,
   {count} and {query} filled in: `data-say-results`, `data-say-empty` and `data-say-loading`.
   The palette and the search say theirs through the same region where the script fills the list.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    /* A kind is one of the surfaces: { find(input), changed(surface), picked(surface) }.
       `find` answers { input, list, root, pane, live, dismissed } for an input it serves, else
       null. `dismissed` says the reader closed the surface: nothing more is said for it. */
    var kinds = [];
    var states = new WeakMap();   // input → { row, id, moved, fresh, typed }
    var told = new WeakMap();     // live region → what it last said


    function find(input) {
        if (!(input instanceof Element)) return null;
        for (var i = 0; i < kinds.length; i++) {
            var surface = kinds[i].find(input);
            if (surface) { surface.kind = kinds[i]; return surface; }
        }
        return null;
    }

    function stateOf(input) {
        if (!states.has(input)) states.set(input, { row: null, id: '', moved: false, fresh: true, typed: false });
        return states.get(input);
    }

    function rowsOf(s) {
        return Array.from(s.list.querySelectorAll('[role="option"]')).filter(function (row) {
            // In a panel that is closed, no row is.
            return !row.closest('[hidden]') && row.getAttribute('aria-disabled') !== 'true';
        });
    }

    function busy(s) {
        var by = s.list.closest('[aria-busy="true"]');
        return !!by && s.root.contains(by);
    }

    function write(el, name, value) {
        if (el.getAttribute(name) !== value) el.setAttribute(name, value);
    }

    function activate(s, row) {
        var state = stateOf(s.input);
        s.list.querySelectorAll('[role="option"]').forEach(function (other) {
            write(other, 'aria-selected', String(other === row));
        });
        state.row = row;
        if (!row) {
            state.id = '';
            s.input.removeAttribute('aria-activedescendant');
            return;
        }
        write(s.input, 'aria-activedescendant', ui._.idOf(row, 'sedna-row-'));
        state.id = row.id;
    }

    function settle(s) {
        var state = stateOf(s.input), rows = rowsOf(s), row = null;

        rows.forEach(function (r) { if (r.matches('a[href], button')) write(r, 'tabindex', '-1'); });

        if (state.moved) {
            row = rows.filter(function (r) { return r === state.row && r.id === state.id; })[0] ||
                rows.filter(function (r) { return r.id === state.id; })[0] || null;
            if (!row) state.moved = false;
        }
        if (row) { activate(s, row); return; }

        row = rows[0] || null;
        // A new answer is read from its top, with the heading over its first row in view.
        if (row && (state.fresh || row.id !== state.id)) s.pane.scrollTop = 0;
        state.fresh = false;
        activate(s, row);
    }

    function move(s, row) {
        stateOf(s.input).moved = true;
        activate(s, row);
        row.scrollIntoView({ block: 'nearest' });
    }

    /* One sentence in the app's words. Said once per state and query: a second render of the
       same answer is not news. */
    function tell(live, kind, count, query) {
        if (!live) return;
        var key = kind === 'loading' ? kind : [kind, count, query].join('\n');
        if (told.get(live) === key) return;
        told.set(live, key);
        ui._.say(live, 'data-say-' + kind, { count: count, query: query });
    }

    function hush(live) {
        if (!live || !told.has(live)) return;
        told.delete(live);
        live.textContent = '';
    }

    function announce(s) {
        var state = stateOf(s.input), query = s.input.value.trim();
        if (!query) { hush(s.live); return; }
        if (!state.typed || s.dismissed) return;
        var count = rowsOf(s).length;
        tell(s.live, busy(s) ? 'loading' : count ? 'results' : 'empty', count, query);
    }

    /* Only while a served input has the focus: a list nobody types over has no active row. */
    var watch = new MutationObserver(function (records) {
        var s = find(document.activeElement);
        if (!s) return;
        s.kind.changed(s);
        settle(s);
        var answered = records.some(function (r) {
            // The script hides and shows a list that is its own panel.
            if (r.attributeName === 'hidden' && r.target === s.root) return false;
            return s.list.contains(r.target) || (r.attributeName === 'aria-busy' && s.root.contains(r.target));
        });
        if (answered) announce(s);
    });

    document.addEventListener('focusin', function (e) {
        watch.disconnect();
        var s = find(e.target);
        if (!s) return;
        watch.observe(document.documentElement, {
            childList: true, subtree: true,
            attributes: true, attributeFilter: ['id', 'hidden', 'aria-disabled', 'aria-busy']
        });
        s.kind.changed(s);
        settle(s);
    });

    document.addEventListener('input', function (e) {
        var s = find(e.target);
        if (!s) return;
        var state = stateOf(s.input);
        state.moved = false;
        state.fresh = true;
        state.typed = true;
        s.kind.changed(s);
        settle(s);
        if (!s.input.value.trim()) hush(s.live);
    });

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
        if (['ArrowDown', 'ArrowUp', 'Home', 'End', 'Enter'].indexOf(e.key) < 0) return;
        var s = find(e.target);
        if (!s) return;

        // The rows are read when the key is pressed, so a render since the last one counts.
        settle(s);
        var state = stateOf(s.input), rows = rowsOf(s), at = rows.indexOf(state.row);
        if (e.key === 'Enter') {
            if (!state.row) return;
            e.preventDefault();
            if (!e.repeat && (state.moved || !busy(s))) state.row.click();
            return;
        }
        if (!rows.length) {
            // Nothing to move over, and nothing for the page to scroll by either.
            if (ui._.keyIdle(e.target, e.key)) e.preventDefault();
            return;
        }
        e.preventDefault();
        if (e.key === 'ArrowDown') move(s, rows[(at + 1) % rows.length]);
        else if (e.key === 'ArrowUp') move(s, rows[(at - 1 + rows.length) % rows.length]);
        else move(s, e.key === 'Home' ? rows[0] : rows[rows.length - 1]);
    });

    /* The surface a pointer is over, from the list rather than the input. */
    function over(target) {
        if (!(target instanceof Element) || !target.closest('[role="listbox"]')) return null;
        var s = find(document.activeElement);
        return s && s.list.contains(target) ? s : null;
    }

    // A press on a row must not take the focus: typing goes on where it was.
    document.addEventListener('mousedown', function (e) {
        if (over(e.target)) e.preventDefault();
    });

    document.addEventListener('click', function (e) {
        if (!(e.target instanceof Element)) return;
        var row = e.target.closest('[role="option"]');
        if (!row || row.getAttribute('aria-disabled') === 'true') return;
        // A link opened elsewhere leaves the reader here.
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        for (var i = 0; i < kinds.length; i++) {
            var input = kinds[i].inputOf(row);
            if (input) { done(input); return; }
        }
    });

    /* After the click has reached everyone: this handler may run before a framework's, and
       clearing the query first would have the app render the row away under its own click. */
    function done(input) {
        setTimeout(function () {
            var s = find(input);
            if (s) s.kind.picked(s);
        });
    }

    /* The next time this input is used starts from the first row. */
    function reset(input) {
        states.delete(input);
        if (!input.value) return;
        input.value = '';
        // The event is what a framework's binding hears; assigning the value alone is not.
        input.dispatchEvent(new Event('input', { bubbles: true }));
        states.delete(input);
    }

    ui._.rows = {
        serve: function (kind) { kinds.push(kind); },
        move: move,
        find: find,
        tell: tell,
        hush: hush,
        reset: reset
    };

})(window.sednaUi);

/* ── 23-tabs.js ──────────────────────────────────────────────── */
/* ── Tabs, delegated ─────────────────────────────────────────────────────────
   Opt-in wiring for .tabs, and the reason it exists is the keyboard: the CSS can
   colour a selected tab, but arrow-key movement between tabs and the single-stop
   tab order are behaviour, and a tablist without them is a tablist in name only.

   Add data-tabs to the .tabs container. Each tab needs role="tab",
   aria-controls="<panel id>" and aria-selected; each panel needs role="tabpanel"
   and a matching id.

     <div class="tabs" role="tablist" data-tabs>
       <button class="tab" type="button" role="tab" aria-selected="true"  aria-controls="p1">Open</button>
       <button class="tab" type="button" role="tab" aria-selected="false" aria-controls="p2" tabindex="-1">All</button>
     </div>
     <div class="tab-panel" role="tabpanel" id="p1" tabindex="0">…</div>
     <div class="tab-panel" role="tabpanel" id="p2" tabindex="0" hidden="until-found">…</div>

   The panels a tab hides are `hidden="until-found"`, so the browser's find-in-page
   still searches them and, on a match, shows that panel: `beforematch` selects its tab
   — a click, in a managed list. A text-only panel takes tabindex="0", so the keyboard can reach its text; the script holds that stop to the shown
   panel (a hidden one takes -1), and a panel the tabs hide has no padding, border or margin.

   The arrows follow the tablist's `aria-orientation`: Left and Right in a horizontal
   one (swapped in a right-to-left page), Up and Down in a vertical one. Home and End
   go to the ends. Alt, Ctrl and Meta with a key are the browser's and are left alone.
   A tab that is disabled or `aria-disabled="true"` is passed over and cannot be
   selected, by a click or by `sednaUi.tabs.select`. The selected tab is scrolled into
   view in a strip that scrolls.

   A tablist whose selection the app keeps — a Blazor component rendering
   aria-selected from its own state — takes data-tabs="managed" instead. The script
   then owns only the keyboard: an arrow, Home or End moves focus to the next tab and
   CLICKS it, and the app's own click handler changes the selection and renders
   aria-selected, tabindex and the panels' hidden. Nothing here writes those, so there
   are never two things setting them. SednaTabs.Tab and SednaTabs.Panel in C# render
   the attributes. The combo field works the same way: the page owns the selection,
   and the script clicks.

   A tab that can be closed stands in a `.tab-item` with its `.tab-close`, a button for the
   pointer. Delete, or Backspace, on the tab presses that button, and the app's click handler
   removes the tab and its panel, or does not: nothing here removes a node. A button inside the
   panel marked `data-tab-close` closes the same way, for a reader with neither a pointer nor a
   Delete key.

     <span class="tab-item" role="presentation">
       <button class="tab" type="button" role="tab" aria-keyshortcuts="Delete" …>ORD-4209</button>
       <button class="tab-close" type="button" tabindex="-1" aria-hidden="true"><i class="ri-close-line"></i></button>
     </span>

   Once the tab has gone, the focus that went with it moves to the selected tab, or with no tab
   left to the first button of the `.tabs-bar`. In a list the script selects in, the tab after the
   closed one is selected, or the one before it at the end; a managed list's app selects, with
   SednaTabs.AfterClosing.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    function isOff(tab) { return !!tab.disabled || tab.getAttribute('aria-disabled') === 'true'; }

    function tabsIn(list) {
        return Array.prototype.filter.call(list.querySelectorAll('[role="tab"]'), function (t) { return !isOff(t); });
    }

    /* Brings `tab` wholly into view along its strip, and moves nothing else: the page is not
       scrolled to a strip that is off screen. Right to left needs nothing of its own, as the
       distances are measured on screen. */
    function bringIn(strip, tab) {
        if (!strip || strip.scrollWidth <= strip.clientWidth) return;
        // Measured on screen and scrolled in the strip's own pixels, which a CSS zoom draws larger.
        var s = strip.getBoundingClientRect(), t = tab.getBoundingClientRect(), z = ui._.zoomOf(strip);
        if (t.left < s.left) strip.scrollLeft -= (s.left - t.left) / z;
        else if (t.right > s.right) strip.scrollLeft += (t.right - s.right) / z;
    }

    function reveal(tab) { bringIn(tab.closest('[data-tabs]') || tab.parentElement, tab); }

    function select(list, tab) {
        var all = list.querySelectorAll('[role="tab"]');
        for (var i = 0; i < all.length; i++) {
            var isIt = all[i] === tab;
            all[i].setAttribute('aria-selected', String(isIt));
            // Roving tabindex: only the selected tab is a tab stop, so Tab moves past
            // the whole tablist rather than through every tab in it.
            all[i].tabIndex = isIt ? 0 : -1;

            var panel = document.getElementById(all[i].getAttribute('aria-controls') || '');
            // Found by the browser's own search, which then asks for it by `beforematch`.
            if (panel) {
                if (isIt) panel.hidden = false;
                else panel.setAttribute('hidden', 'until-found');
                stop(panel);
            }
        }
    }

    /* A panel written with a tab stop (a text-only one, so the keyboard can reach its text) has it
       only while it is shown: a hidden panel is laid out, and would otherwise be reachable. */
    function stop(panel) {
        if (panel.hasAttribute('tabindex')) panel.tabIndex = panel.hidden ? -1 : 0;
    }

    function syncPanels(scope) {
        var lists = (scope && scope.querySelectorAll ? scope : document).querySelectorAll('[data-tabs]:not([data-tabs="managed"])');
        for (var i = 0; i < lists.length; i++) {
            var tabs = lists[i].querySelectorAll('[role="tab"]');
            for (var j = 0; j < tabs.length; j++) {
                var panel = document.getElementById(tabs[j].getAttribute('aria-controls') || '');
                if (panel) stop(panel);
            }
        }
    }

    /* The close under way: its strip, how many tabs it had and where the closing one stood. Kept until a
       tab goes, however long the app asks about unsaved changes first. */
    var closing = null;

    // On the way down: the app's own handler may have removed the tab by the time the click is up here.
    document.addEventListener('click', function (e) {
        var button = e.target instanceof Element ? e.target.closest('.tab-close, [data-tab-close]') : null;
        if (!button || isOff(button)) return;
        var item = button.closest('.tab-item'), panel = button.closest('[role="tabpanel"]');
        var tab = item ? item.querySelector('[role="tab"]')
            : panel && panel.id ? document.querySelector('[data-tabs] [role="tab"][aria-controls="' + CSS.escape(panel.id) + '"]') : null;
        var list = tab && tab.closest('[data-tabs]');
        if (!list) return;
        var all = list.querySelectorAll('[role="tab"]');
        closing = { list: list, count: all.length, at: Array.prototype.indexOf.call(all, tab) };
    }, true);

    function closed() {
        if (!closing) return;
        var list = closing.list, at = closing.at;
        if (!list.isConnected) { closing = null; return; }
        var all = Array.prototype.slice.call(list.querySelectorAll('[role="tab"]'));
        if (all.length >= closing.count) return;
        closing = null;

        var now = list.querySelector('[role="tab"][aria-selected="true"]');
        if (!now) {
            now = all.slice(at).concat(all.slice(0, at).reverse()).filter(function (t) { return !isOff(t); })[0];
            if (now && !managed(list)) select(list, now);
        }
        // The reader may have moved on while the app was closing it.
        var active = document.activeElement;
        if (active && active !== document.body && !list.contains(active)) return;
        var bar = list.closest('.tabs-bar');
        var to = now || (bar && bar.querySelector('button:not(:disabled)'));
        if (!to) return;
        to.focus({ preventScroll: true });
        if (now) reveal(now);
    }

    function managed(list) { return list.getAttribute('data-tabs') === 'managed'; }

    ui.tabs = {
        // Selects a tab programmatically: by element, by the tab's own id or by the id of
        // the panel it controls. In a managed tablist that is a click on it, which the
        // app's handler answers.
        select: function (tabOrPanelId) {
            var tab = tabOrPanelId;
            if (typeof tabOrPanelId === 'string') {
                var own = document.getElementById(tabOrPanelId);
                tab = own && own.getAttribute('role') === 'tab'
                    ? own
                    : document.querySelector('[role="tab"][aria-controls="' + CSS.escape(tabOrPanelId) + '"]');
            }
            var list = tab && tab.closest('[data-tabs]');
            if (!list || isOff(tab)) return;
            if (managed(list)) tab.click();
            else select(list, tab);
            reveal(tab);
        }
    };

    document.addEventListener('click', function (e) {
        var tab = e.target.closest('[data-tabs] [role="tab"]');
        if (!tab || isOff(tab)) return;
        var list = tab.closest('[data-tabs]');
        reveal(tab);
        // The app's own handler selects a managed tab.
        if (managed(list)) return;
        e.preventDefault();
        select(list, tab);
    });

    // A link in a strip: the page it leads to may keep the strip, and with it the scroll position.
    document.addEventListener('click', function (e) {
        var link = e.target instanceof Element ? e.target.closest('.tabs > a.tab, .topbar-nav > a.topbar-nav-link') : null;
        if (link) bringIn(link.parentElement, link);
    });

    // A match inside a panel the browser's find found: its tab is selected.
    document.addEventListener('beforematch', function (e) {
        var panel = e.target instanceof Element ? e.target.closest('[role="tabpanel"]') : null;
        if (!panel || !panel.id) return;
        var tab = document.querySelector('[data-tabs] [role="tab"][aria-controls="' + CSS.escape(panel.id) + '"]');
        var list = tab && tab.closest('[data-tabs]');
        if (!list || isOff(tab)) return;
        if (managed(list)) tab.click();
        else select(list, tab);
        reveal(tab);
    });

    /* A strip that opens with its current tab past the edge shows it: the selected tab of a
       tablist, the current page of a strip of links, the current area of the topbar. */
    var CURRENT = '[role="tab"][aria-selected="true"], :is(.tab, .topbar-nav-link)[aria-current]:not([aria-current="false"])';
    function showCurrent(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var strips = scope.querySelectorAll('.tabs, .topbar-nav');
        for (var i = 0; i < strips.length; i++) {
            var now = strips[i].querySelector(CURRENT);
            if (now) bringIn(strips[i], now);
        }
    }

    /* A tab that a strip gains already selected, as a newly opened document is. */
    function showAdded(node) {
        var strip = node.closest('.tabs[data-tabs]');
        if (!strip || strip === node) return;
        var tab = node.matches('[role="tab"]') ? node : node.querySelector('[role="tab"]');
        if (tab && tab.getAttribute('aria-selected') === 'true') bringIn(strip, tab);
    }

    function watch() {
        showCurrent();
        syncPanels();
        // What is written back is a scroll position, neither a node nor an attribute. A strip that stays
        // while the app moves the current mark, for a link elsewhere on the page, follows it.
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                if (records[i].type === 'attributes') {
                    var tab = records[i].target, strip = tab.matches(CURRENT) && tab.closest('.tabs, .topbar-nav');
                    if (strip) bringIn(strip, tab);
                    continue;
                }
                for (var j = 0; j < records[i].addedNodes.length; j++) {
                    var node = records[i].addedNodes[j];
                    if (node.nodeType !== 1) continue;
                    showCurrent(node);
                    syncPanels(node);
                    showAdded(node);
                }
            }
            closed();
        }).observe(document.documentElement, { childList: true, subtree: true, attributeFilter: ['aria-current', 'aria-selected'] });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

    document.addEventListener('keydown', function (e) {
        if (e.altKey || e.ctrlKey || e.metaKey) return;
        var tab = e.target.closest('[data-tabs] [role="tab"]');
        if (!tab) return;

        var list = tab.closest('[data-tabs]');
        if (e.key === 'Delete' || e.key === 'Backspace') {
            var item = tab.closest('.tab-item');
            var close = item && item.querySelector('.tab-close');
            if (!close || isOff(close)) return;
            e.preventDefault();
            // A held key closes one tab, not the row of them.
            if (!e.repeat) close.click();
            return;
        }

        var tabs = tabsIn(list);
        var at = tabs.indexOf(tab);
        if (at < 0) return;

        // Home/End as well as the arrows: with a dozen tabs, holding an arrow key to
        // reach the last one is the kind of thing that makes people use a mouse.
        // In a right-to-left page the next tab is to the LEFT, so the horizontal arrows
        // swap — as they do for drag and drop and the editor's toolbar.
        var rtl = getComputedStyle(list).direction === 'rtl';
        var vertical = list.getAttribute('aria-orientation') === 'vertical';
        var next = vertical ? 'ArrowDown' : rtl ? 'ArrowLeft' : 'ArrowRight';
        var prev = vertical ? 'ArrowUp' : rtl ? 'ArrowRight' : 'ArrowLeft';
        var to = -1;
        if (e.key === next) to = (at + 1) % tabs.length;
        else if (e.key === prev) to = (at - 1 + tabs.length) % tabs.length;
        else if (e.key === 'Home') to = 0;
        else if (e.key === 'End') to = tabs.length - 1;
        else return;

        e.preventDefault();
        tabs[to].focus();
        if (managed(list)) tabs[to].click();
        else select(list, tabs[to]);
        reveal(tabs[to]);
    });

})(window.sednaUi);

/* ── 24-palette.js ──────────────────────────────────────────────── */
/* ── Command palette ─────────────────────────────────────────────────────────
   sednaUi.palette.register([{ label, icon, group, note, run, href, keywords, page, opens, pinned }])
   sednaUi.palette.open()      — or Ctrl/Cmd-K, which is wired for you

   THE MARKUP IS THE APP'S. The script draws nothing: the app writes one
   <dialog class="palette" data-palette> with its input, its list and its footer,
   in its own words, and a <template> for each row shape —

     <dialog class="palette" data-palette aria-label="Commands">
       <input class="palette-input" type="text" placeholder="Search commands…" aria-label="Search commands">
       <ul class="palette-list" aria-label="Commands"></ul>
       <div class="palette-footer">…</div>
       <template data-palette-item>
         <li role="presentation">
           <div class="palette-item" role="option">
             <i data-icon aria-hidden="true"></i><span data-label></span>
             <span class="palette-item-note" data-note></span>
           </div>
         </li>
       </template>
       <template data-palette-group>
         <li role="presentation"><div class="palette-group" data-group></div></li>
       </template>
       <template data-palette-empty>
         <li role="presentation"><div class="palette-empty">Nothing matches “<span data-query></span>”.</div></li>
       </template>
     </dialog>

   — and the script clones those templates into the list and fills their slots
   (ui._.fill in 00-core.js). A slot with nothing to say is removed; `data-icon`
   takes the command's icon class. Leave the list empty in the markup: the script
   owns its children, and a framework rendering some of its own would fight it.
   The group and empty templates are optional.

   The script adds what is behaviour, not appearance: the combobox and listbox roles,
   aria-expanded, aria-controls, aria-activedescendant, aria-selected and each
   option's id, because those are a promise about the keyboard contract only this
   file keeps.

   The ranking is ui._.rank in 00-core.js, shared with the header search so the
   two cannot rank the same query differently. Matches in `keywords` score below
   the same match in the label, so a command is never outranked by one that
   merely mentions the word.

   PAGES. A command with `opens: 'theme'` opens a page of its own commands — those
   registered with `page: 'theme'` — instead of running; its `run`, if it has one,
   is called as the page opens, so an app can start loading what the page lists.
   A command with no `page` is on the root. Backspace in an empty input, and
   Escape, go back one page; Escape on the root closes. The way back is the app's
   too, and all of it optional:

     <div class="palette-path" data-palette-path hidden>
       <button class="btn btn--sm btn--icon" type="button" data-palette-back aria-label="Back">…</button>
       <span class="palette-trail" data-palette-trail></span>
     </div>
     <template data-palette-crumb><span class="palette-crumb" data-label></span></template>

   The script shows the path (removes `hidden`) on a page and hides it on the
   root, and fills the trail with one crumb per page opened, labelled with the
   command that opened it. Going back restores that page's query and highlight.

   LOADING. While the app sets aria-busy="true" on the <dialog data-palette>,
   the list ends with a clone of <template data-palette-loading>, and the empty
   row is held back — "nothing matches" is not yet true. The list is redrawn when
   the attribute changes and when register() is called while the palette is open.

   GROUPS, SEPARATORS AND PINNED COMMANDS. With nothing typed the list is in
   registration order, a heading from <template data-palette-group> over each run
   of one group, and a clone of <template data-palette-separator> between two
   runs. A query reorders the list, so both are dropped while one is typed. A
   command with `pinned: true` is never ranked: it follows the matches whatever is
   typed — "search the documentation for this" — and does not count as a match.

   The arrow keys wrap: Down on the last row goes to the first, Up on the first
   to the last.

   ROWS THE APP RENDERS. For results that come from a server, the palette takes
   data-palette-source="server" and the app writes the list itself on each `input`:
   rows with role="option" and the id of their record, under its own headings. The
   script then registers, ranks and draws nothing in it. It keeps the keyboard, the
   active row and the focus (23-rows.js), clicks the row on Enter, and closes the
   dialog after a row is picked, unless the row has data-palette-keep. Closing empties
   the input with an `input` event, so the app's query empties too. aria-busy="true" on
   the list says an answer is on its way.

     <dialog class="palette" data-palette data-palette-source="server" aria-label="Find">
       <input class="palette-input" type="text" aria-label="Find a record">
       <div class="palette-list" role="listbox" aria-label="Results" aria-busy="false">
         <div role="group" aria-labelledby="find-orders">
           <div class="palette-group" id="find-orders">Orders</div>
           <a class="palette-item" role="option" id="order-4182" href="/orders/4182">…</a>
         </div>
       </div>
       <p class="visually-hidden" role="status" data-palette-live
          data-say-results="Results for {query}: {count}"
          data-say-empty="Nothing matches {query}." data-say-loading="Searching…"></p>
     </dialog>

   data-palette is what Ctrl/Cmd-K opens. The other attribute works without it too, on a
   dialog the app opens itself and on a .palette that stands in the page.

   THE RESULT IS SAID in the app's sentences through [data-palette-live] in the
   palette, whichever of the two fills the list.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var commands = [];
    var dialog = null;
    var lists = 0;       // ids given to lists after the first
    var input = null;
    var list = null;
    var shown = [];      // the currently visible commands, in ranked order
    var at = 0;          // index into shown
    var wired = new WeakSet();   // dialogs whose listeners are attached
    var warned = false;
    var SERVED = '.palette[data-palette-source="server"]';

    function inputOf(palette) { return palette.querySelector('.palette-input, input'); }
    function listOf(palette) { return palette.querySelector('.palette-list, ul'); }
    // The pages opened since the root, innermost last: { id, label, query, at } —
    // the page's id, the label of the command that opened it, and the query and
    // highlight of the page it was opened FROM, which going back restores.
    var stack = [];

    function here() { return stack.length ? stack[stack.length - 1].id : null; }

    // A command with no page is on the root; `page` names any other.
    function on(c, page) { return (c.page || null) === (page || null); }

    function rank(query, page) {
        var here = commands.filter(function (c) { return on(c, page); });
        // 200 keeps a keyword hit strictly below the same hit in a label.
        return ui._.rank(here, query, function (c) { return [[c.label, 0], [c.keywords, 200, true]]; });
    }

    var fill = ui._.fill;

    function template(name) {
        return dialog.querySelector('template[data-palette-' + name + ']');
    }

    function busy() { return dialog.getAttribute('aria-busy') === 'true'; }

    function render(query, keep) {
        // The rows are the app's: 23-rows.js looks after them.
        if (dialog.matches(SERVED)) return;
        var page = here();
        var ranked = rank(query, page);
        if (query) {
            // Pinned commands are not ranked: they follow the matches, in
            // registration order, whatever is typed.
            ranked = ranked.filter(function (c) { return !c.pinned; });
            shown = ranked.concat(commands.filter(function (c) { return c.pinned && on(c, page); }));
        } else {
            shown = ranked;
        }
        at = 0;
        list.textContent = '';
        trail();

        if (!ranked.length && query && !busy()) {
            // Says what was searched, not just "no results" — the reader needs to
            // know the query was what they thought it was. The words are the app's.
            var empty = fill(template('empty'), { query: query });
            if (empty) list.appendChild(empty);
        }

        var lastGroup = null;
        shown.forEach(function (c, i) {
            // Groups are only meaningful in registration order, so they are dropped
            // once a query has reordered the list — a heading over unrelated results
            // is worse than no heading. A separator goes between two runs, never
            // above the first.
            if (!query && c.group && c.group !== lastGroup) {
                if (lastGroup !== null) {
                    var rule = fill(template('separator'), {});
                    if (rule) list.appendChild(rule);
                }
                var head = fill(template('group'), { group: c.group });
                if (head) list.appendChild(head);
                lastGroup = c.group;
            }

            var row = fill(template('item'), { label: c.label, note: c.note });
            if (!row) return;

            var icon = row.querySelector('[data-icon]');
            if (icon && c.icon) c.icon.split(/\s+/).forEach(function (k) { if (k) icon.classList.add(k); });
            else if (icon) icon.remove();

            // role="option" is the app's template's, and the row it sits on is what the
            // keyboard moves over. The template's outer element is often an
            // <li role="presentation"> around it, which a listbox needs.
            var option = row.matches('[role="option"]') ? row : row.querySelector('[role="option"]') || row;
            option.setAttribute('role', 'option');
            option.id = list.id + '-' + i;
            option.setAttribute('aria-selected', String(i === 0));
            option.addEventListener('click', function () { run(i); });

            list.appendChild(row);
        });

        if (busy()) {
            var loading = fill(template('loading'), {});
            if (loading) list.appendChild(loading);
        }

        if (shown.length && keep > 0) highlight(Math.min(keep, items().length - 1));
        else if (items().length) input.setAttribute('aria-activedescendant', ui._.idOf(items()[0], list.id + '-'));
        else input.removeAttribute('aria-activedescendant');

        var live = dialog.querySelector('[data-palette-live]');
        if (query.trim()) ui._.rows.tell(live, busy() ? 'loading' : ranked.length ? 'results' : 'empty', ranked.length, query);
        else ui._.rows.hush(live);
    }

    /* Shows the app's path on a page and hides it on the root, with one crumb per
       page opened. Nothing happens without the markup: the pages still work, the
       reader just has no trail. */
    function trail() {
        var path = dialog.querySelector('[data-palette-path]');
        if (path) path.hidden = !stack.length;
        var holder = dialog.querySelector('[data-palette-trail]');
        if (!holder) return;
        holder.textContent = '';
        stack.forEach(function (p) {
            var crumb = fill(template('crumb'), { label: p.label });
            if (crumb) holder.appendChild(crumb);
        });
    }

    function enter(c) {
        stack.push({ id: c.opens, label: c.label, query: input.value, at: at });
        input.value = '';
        // Before the page is drawn, so a `run` that sets aria-busy or registers the
        // page's commands is in the first render rather than a second.
        if (typeof c.run === 'function') c.run();
        render('');
        input.focus();
    }

    /* One page back, to the query and the row the reader left. False on the root,
       where there is nowhere to go. */
    function back() {
        if (!stack.length) return false;
        var was = stack.pop();
        input.value = was.query;
        render(was.query, was.at);
        input.focus();
        return true;
    }

    function items() { return list.querySelectorAll('[role="option"]'); }

    function highlight(next) {
        var all = items();
        if (!all.length) return;

        at = (next + all.length) % all.length;
        for (var i = 0; i < all.length; i++) {
            all[i].setAttribute('aria-selected', String(i === at));
        }
        input.setAttribute('aria-activedescendant', ui._.idOf(all[at], list.id + '-'));
        // Keeps the highlight in view without moving focus, which stays in the input
        // so typing continues to work — that is the whole reason for
        // aria-activedescendant rather than moving focus down the list.
        all[at].scrollIntoView({ block: 'nearest' });
    }

    function run(i) {
        var c = shown[i];
        if (c && c.opens) { enter(c); return; }
        close();
        // After close(), so a command that opens a modal is not fighting a dialog
        // that is still shutting.
        if (!c) return;
        // `run` first: a command that has both is doing something more than
        // navigating, and `href` is then only there for a middle-click.
        if (typeof c.run === 'function') c.run();
        // `href` is what a command registered from C# uses. A function does not
        // cross into C#, so navigation is the one action a serialisable command can
        // carry.
        else if (ui._.safeHref(c.href)) go(ui._.safeHref(c.href));
    }

    /* Navigates by CLICKING a real anchor, never by assigning window.location.

       An assignment is always a full page load. In a Blazor Server app that tears
       down the SignalR circuit and builds a new one, so every scoped service is
       re-created — a demo mode, a guided tour, a queue selection, an unsaved form
       all end silently, because a palette command is the last thing anyone suspects.
       Blazor's router, and every other SPA router, intercepts a click on a
       same-origin <a> and routes it client-side instead.

       On a plain server-rendered page the two are indistinguishable: no router
       listens, and the click navigates exactly as the assignment did. So this is
       never worse and is sometimes the difference between a working app and a
       mystery.

       The anchor has to be IN the document for the click to navigate — a detached
       one is inert — and it is removed immediately afterwards. It carries no text
       and is never focused, so nothing sees it. */
    function go(href) {
        var a = document.createElement('a');
        a.href = href;
        document.body.appendChild(a);
        a.click();
        a.remove();
    }

    function claim(input, list) {
        if (!list.id) list.id = 'sedna-palette-list' + (document.getElementById('sedna-palette-list') ? '-' + (++lists) : '');
        list.setAttribute('role', 'listbox');
        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-expanded', 'true');
        input.setAttribute('aria-controls', list.id);
        input.setAttribute('autocomplete', 'off');
    }

    /* Finds the app's palette and claims the roles on it. Re-run on every open, because
       a framework may have replaced the dialog since the last one; the listeners are
       attached once per element. */
    function adopt() {
        var found = document.querySelector('dialog[data-palette]');
        if (!found) {
            if (!warned) console.warn('sednaUi.palette: no <dialog data-palette> in the document. The palette is app markup — see the Command palette page.');
            warned = true;
            return false;
        }

        dialog = found;
        input = inputOf(dialog);
        list = listOf(dialog);
        if (!input || !list) {
            console.warn('sednaUi.palette: the palette needs an input and a list.');
            return false;
        }

        claim(input, list);
        if (dialog.matches(SERVED) || wired.has(dialog)) return true;
        wired.add(dialog);

        // Closured on the element, not the module's `dialog`, which a later adopt()
        // may have pointed at a replacement.
        var own = dialog;

        input.addEventListener('input', function () { render(input.value); });

        input.addEventListener('keydown', function (e) {
            if (ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey) return;
            if (e.key === 'ArrowDown') { e.preventDefault(); highlight(at + 1); }
            else if (e.key === 'ArrowUp') { e.preventDefault(); highlight(at - 1); }
            else if (e.key === 'Home') { e.preventDefault(); highlight(0); }
            else if (e.key === 'End') { e.preventDefault(); highlight(items().length - 1); }
            else if (e.key === 'Enter') { e.preventDefault(); if (items().length) run(at); }
            // Only in an EMPTY input: with text in it, Backspace is editing.
            else if (e.key === 'Backspace' && !input.value && stack.length) { e.preventDefault(); back(); }
        });

        // On the dialog rather than the input, so it holds while the back button has
        // the focus. Cancelling the keydown is what keeps the dialog open: its close
        // request is that key's default action.
        own.addEventListener('keydown', function (e) {
            if (e.key === 'Escape' && stack.length && !ui._.composing(e)) { e.preventDefault(); back(); }
        });

        own.addEventListener('click', function (e) {
            if (e.target.closest && e.target.closest('[data-palette-back]')) back();
        });

        // The app's loading signal. Redrawn in place, keeping what is typed.
        new MutationObserver(function () {
            if (own === dialog && own.open) render(input.value);
        }).observe(own, { attributes: true, attributeFilter: ['aria-busy'] });
        return true;
    }

    function close() {
        if (dialog && dialog.open) dialog.close();
    }

    ui.palette = {
        /* Replaces the whole command list. An app calls this whenever what is
           available changes — after a permission check, or on navigation. */
        register: function (list_) {
            commands = Array.isArray(list_) ? list_.slice() : [];
            // An app loading a page's commands registers them while the page is open;
            // the reader sees them arrive under what they typed.
            if (dialog && dialog.open) render(input.value);
        },

        open: function () {
            if (!adopt()) return false;
            if (dialog.open) return true;

            stack = [];
            if (dialog.matches(SERVED)) ui._.rows.reset(input);
            input.value = '';
            render('');
            dialog.showModal();
            input.focus();
            return true;
        },

        close: close,

        /* One page back; false on the root. For a control of the app's own that is
           not a `data-palette-back` button. */
        back: function () { return !!(dialog && dialog.open) && back(); },

        /* Exposed for tests and for an app that wants the same ranking in its own
           UI. Returns the matching commands on one page — the root unless `page`
           names another — best first. */
        rank: rank
    };

    // ── A palette whose rows the app renders ───────────────────────────────

    ui._.rows.serve({
        find: function (field) {
            var root = field.closest(SERVED);
            if (!root || inputOf(root) !== field) return null;
            var rows = listOf(root);
            if (!rows) return null;
            claim(field, rows);
            return { input: field, list: rows, root: root, pane: rows, live: root.querySelector('[data-palette-live]') };
        },
        inputOf: function (row) {
            var root = row.closest(SERVED);
            return root && !row.closest('[data-palette-keep]') ? inputOf(root) : null;
        },
        changed: function () { },
        picked: function (s) { if (s.root.open) s.root.close(); }
    });

    // `close` does not bubble, and Escape, a pick and the app's own close() all end in it.
    document.addEventListener('close', function (e) {
        if (!(e.target instanceof Element) || !e.target.matches('dialog' + SERVED)) return;
        var field = inputOf(e.target);
        if (field) ui._.rows.reset(field);
    }, true);

    // A press on the backdrop closes a palette, whoever fills it; one on its own padding does not.
    ui._.backdropPress(function (e) {
        var d = e.target instanceof Element ? e.target.closest('dialog.palette[open], dialog[data-palette][open]') : null;
        return d && ui._.onBackdrop(d, e) ? d : null;
    }, function (d) { d.close(); });

    document.addEventListener('keydown', function (e) {
        // metaKey for macOS, ctrlKey everywhere else. Checking both rather than
        // sniffing the platform: a Mac user on an external PC keyboard uses Ctrl.
        if ((e.key !== 'k' && e.key !== 'K') || ui._.composing(e)) return;
        if (!e.ctrlKey && !e.metaKey) return;
        // Something with the focus took the key first — the rich-text editor's link form, a
        // field of the app's own — and the palette leaves it that key.
        if (e.defaultPrevented) return;
        // No palette to open: swallowing the key for a warning helps nobody.
        var found = document.querySelector('dialog[data-palette]');
        if (!found) return;
        // Nothing registered: leave the browser's own binding alone. A palette the app fills
        // has its rows elsewhere.
        if (!commands.length && !found.matches(SERVED)) return;

        e.preventDefault();
        ui.palette.open();
    });

})(window.sednaUi);

/* ── 25-search.js ──────────────────────────────────────────────── */
/* ── Header search, delegated ────────────────────────────────────────────────
   The topbar's free-text box. Register what is searchable once, write the box and
   its results panel in markup, and the ranking, the keyboard and the clear button
   come from here:

     sednaUi.search.register([
       { title, meta, code, tag, tone, href, keywords }, …
     ]);

     <search class="search">
       <i class="ri-search-line search-icon"></i>
       <input class="search-input" type="search" data-search placeholder="Search…">
       <button class="search-clear" type="button" aria-label="Clear"><i class="ri-close-line"></i></button>
     </search>

     <div class="search-panel sedna-scroll" data-search-panel hidden>
       <div data-search-list aria-label="Results"></div>
       <template data-search-item>
         <a class="search-item">
           <span class="search-item-title" data-title></span>
           <span class="search-item-meta">
             <span class="text-mono" data-code></span><span data-meta></span>
             <span class="search-tag" data-tag></span>
           </span>
         </a>
       </template>
       <template data-search-empty><div class="search-status">Nothing matches “<span data-query></span>”.</div></template>
       <template data-search-more><div class="search-status"><span data-count></span> more — keep typing to narrow it down.</div></template>
     </div>

   THE PANEL IS THE APP'S, words included. The script clones its templates into the
   list and fills their slots (ui._.fill in 00-core.js); a slot with nothing to say is
   removed, and a result without `href` loses the attribute. Leave the list empty in
   the markup, and put no `style` attribute on the panel: the script positions it.

   Put the panel OUTSIDE .topbar — at the end of the layout is right. .topbar is
   z-index 60 and creates a stacking context, so a panel inside it could never rise
   above a modal backdrop. The script then fixes it under the box it measured. A
   panel nested in `.search` with `.search-panel--anchored` is positioned by CSS
   instead, and nothing is measured. With several boxes, `data-search="<panel id>"`
   names each one's panel; with one, the first `[data-search-panel]` is used.

   `keywords` is one string. Separate it with commas to give an item several names —
   each is then ranked as if it stood first.

   Only `title` is required. `href` is where choosing the result goes; an item
   without one is inert unless it carries a `run` callback, which only a source
   registered from JavaScript can have — a function does not cross into C#.

   THE INDEX IS CLIENT-SIDE. A per-keystroke round trip is an app's decision to make, not
   a shared library's: it needs a debounce whose length depends on the backend, a
   cancellation story for superseded keystrokes, and a busy state. An app searching a
   database adds data-search-source="server" to the input and renders the rows itself on
   each `input`, into the same panel and list without the templates: each an `.search-item`
   with role="option" and the id of its record. The script then opens the panel once there is
   something in it, places it, keeps the keyboard and the active row (23-rows.js), clicks the
   row on Enter and closes after a pick. aria-busy="true" on the list says an answer is on
   its way. The panel's `hidden` is the script's either way: write it once and leave it.

   THE RESULT IS SAID in the app's sentences through a [data-search-live] region, in the box
   or anywhere in the page but not in the panel, which is hidden while the first answer is
   awaited: data-say-results, data-say-empty and data-say-loading, {count} and {query}
   filled in. Both ways of filling the panel use it.

   The clear button is app markup shown by CSS on :placeholder-shown, so it works
   with this script blocked.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // Eight rows is what fits the panel's 360px before it scrolls. A ninth result
    // nobody scrolls to is not a result; the count of what was cut is shown
    // instead, because a silently truncated list reads as "that is everything".
    var MAX = 8;

    var items = [];
    var panel = null;      // the app's [data-search-panel] for the active box
    var list = null;
    var warned = false;
    var fill = ui._.fill;
    var box = null;        // the .search the panel is currently anchored to
    var input = null;
    var shown = [];
    var at = 0;
    var total = 0;         // matches before the cut, for the "+N more" line
    var wanted = false;    // the app's rows may open the panel: typed since it was last closed

    function served(target) { return target.getAttribute('data-search-source') === 'server'; }

    function live() {
        return (box && box.querySelector('[data-search-live]')) || document.querySelector('[data-search-live]');
    }

    /* Every match, best first, by the ranking the palette uses (ui._.rank). */
    function rank(query) {
        if (!String(query || '').trim()) return [];
        return ui._.rank(items, query, function (i) {
            return [[i.title, 0], [i.code, 150], [i.keywords, 250, true], [i.meta, 350]];
        });
    }

    /* The panel belonging to a box: the one its data-search names, else the first in
       the document. Claims the listbox role on its list, because that is a promise
       about the keyboard contract below. */
    function panelFor(target) {
        var named = target.getAttribute('data-search');
        var found = (named && document.getElementById(named)) ||
            (target.closest('.search') || document).querySelector('[data-search-panel]') ||
            document.querySelector('[data-search-panel]');
        if (!found) {
            if (!warned) console.warn('sednaUi.search: no [data-search-panel] in the document. The results panel is app markup — see the Topbar page.');
            warned = true;
            return null;
        }

        var inner = found.querySelector('[data-search-list]') || found;
        if (!inner.id) inner.id = 'sedna-search-list';
        inner.setAttribute('role', 'listbox');

        // Mousedown, not click: the default would blur the input before the click
        // lands, and the focusout handler would close the panel out from under the
        // pointer. Preventing it keeps focus where the combobox pattern wants it.
        if (!found.hasAttribute('data-search-wired')) {
            found.setAttribute('data-search-wired', '');
            found.addEventListener('mousedown', function (e) { e.preventDefault(); });
        }

        panel = found;
        list = inner;
        return found;
    }

    function template(name) {
        return panel.querySelector('template[data-search-' + name + ']');
    }

    function place() {
        if (!box || !panel || panel.hidden) return;
        // Anchored by CSS inside the box: nothing to measure.
        if (panel.classList.contains('search-panel--anchored')) return;
        // Measured as drawn, and written in the panel's own pixels: they differ under a CSS zoom.
        var r = box.getBoundingClientRect(), z = ui._.zoomOf(panel);
        panel.style.top = (r.bottom / z + 6) + 'px';
        panel.style.left = r.left / z + 'px';
        panel.style.width = r.width / z + 'px';
    }

    function row(item, i) {
        var node = fill(template('item'), {
            title: item.title, code: item.code, meta: item.meta, tag: item.tag
        });
        if (!node) return null;

        // An <a> when the result navigates, so the browser's own affordances come
        // with it — middle-click, "open in new tab", and a framework router that
        // intercepts internal links to navigate without a reload.
        var href = ui._.safeHref(item.href);
        if (href) node.setAttribute('href', href);
        else node.removeAttribute('href');

        var tag = node.querySelector('.search-tag');
        if (tag) tag.classList.toggle('search-tag--warn', item.tone === 'warn');

        var meta = node.querySelector('.search-item-meta');
        if (meta && !meta.children.length && !meta.textContent.trim()) meta.remove();

        node.setAttribute('role', 'option');
        node.setAttribute('aria-selected', String(i === 0));
        node.setAttribute('tabindex', '-1');
        node.id = list.id + '-item-' + i;

        node.addEventListener('click', function (e) { pick(i, e); });
        node.addEventListener('mouseenter', function () { highlight(i); });
        return node;
    }

    function render(query) {
        if (!panel) return;

        var all = rank(query);
        total = all.length;
        shown = all.slice(0, MAX);
        at = 0;
        list.textContent = '';

        if (!shown.length) {
            // Says what was searched rather than just "no results": the reader
            // needs to see the query was what they thought it was.
            var empty = fill(template('empty'), { query: query });
            if (empty) list.appendChild(empty);
            input.removeAttribute('aria-activedescendant');
        } else {
            for (var i = 0; i < shown.length; i++) {
                var node = row(shown[i], i);
                if (node) list.appendChild(node);
            }
            var cut = total - shown.length;
            if (cut > 0) {
                var more = fill(template('more'), { count: cut });
                if (more) list.appendChild(more);
            }
            if (rows().length) input.setAttribute('aria-activedescendant', ui._.idOf(rows()[0], list.id + '-item-'));
        }

        ui._.rows.tell(live(), total ? 'results' : 'empty', total, query);
        open();
    }

    function open() {
        if (!panel || !panel.hidden) { place(); return; }
        panel.hidden = false;
        input.setAttribute('aria-expanded', 'true');
        place();
    }

    function close() {
        wanted = false;
        if (!panel || panel.hidden) return;
        panel.hidden = true;
        if (input) {
            input.setAttribute('aria-expanded', 'false');
            input.removeAttribute('aria-activedescendant');
        }
    }

    function rows() { return list ? list.querySelectorAll('[role="option"]') : []; }

    function highlight(next) {
        var all = rows();
        if (!all.length) return;

        at = (next + all.length) % all.length;
        for (var i = 0; i < all.length; i++) {
            all[i].setAttribute('aria-selected', String(i === at));
        }
        input.setAttribute('aria-activedescendant', ui._.idOf(all[at], list.id + '-item-'));
        // Keeps the highlight in view without moving focus, which stays in the
        // input so typing continues to work — the reason for aria-activedescendant
        // rather than walking focus down the list.
        all[at].scrollIntoView({ block: 'nearest' });
    }

    function pick(i, e) {
        var item = shown[i];
        // Resolved before close(), which is what a keyboard Enter needs: it has no
        // event of its own to let through, so it clicks the row instead.
        var node = (!e && item && item.href) ? document.getElementById(list.id + '-item-' + i) : null;
        close();
        // The query is spent. Left in place it would survive a router navigation
        // and not a full page load, so the box would sometimes hold the last
        // search and sometimes not — and re-focusing it would reopen results for
        // the page the reader has just left. Focus is NOT taken back: it belongs
        // to wherever the result went.
        reset(input);
        if (!item) return;

        // `run` first: an item that has both is doing something more than
        // navigating, and `href` is then only there for a middle-click.
        if (typeof item.run === 'function') {
            if (e) e.preventDefault();
            item.run();
            return;
        }
        // A real click on the <a> already navigates, and letting it through is what
        // gives a router the chance to intercept it and skip the page load.
        if (node && node.click) node.click();
    }

    /* Empties the box the way a user would, so a framework binding sees it.
       Assigning .value alone is invisible to Blazor's @bind and to any other
       listener — the event is the part that matters. */
    function reset(target) {
        if (!target || !target.value) return;
        target.value = '';
        target.dispatchEvent(new Event('input', { bubbles: true }));
    }

    /* The clear button and Escape: the box empties and the reader carries on
       typing in it, so focus goes back. */
    function clear(target) {
        reset(target);
        target.focus();
        close();
    }

    function inside(node) {
        if (!(node instanceof Element)) return false;
        return !!(node.closest('.search') || node.closest('.search-panel, [data-search-panel]'));
    }

    ui.search = {
        /* Replaces the whole searchable list. An app calls this once, or whenever
           what is searchable changes. */
        register: function (list_) {
            items = Array.isArray(list_) ? list_.slice() : [];
            // A list that shrank while a panel was open would leave results on
            // screen that no longer exist. Rows the app renders are not from this list.
            if (!input || !served(input)) close();
        },

        /* Exposed for tests, and for an app that wants this ranking in its own UI.
           Returns every match, best first — the panel's own cut is not applied. */
        rank: rank,

        close: close
    };

    /* Adopts a box as the active one and claims the combobox role on it. The role
       is set here rather than asked of the markup because it is a promise about
       behaviour — arrows, Enter, aria-activedescendant — and only this file can
       keep it. An app whose box is never reached by this code keeps a plain
       input, which is the honest markup for one. */
    function adopt(target) {
        // Whether the new box may open its panel was settled as it was reached.
        var reached = wanted;
        if (panel && input !== target) close();
        wanted = reached;
        if (!panelFor(target)) return false;
        input = target;
        box = target.closest('.search') || target;
        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-controls', list.id);
        input.setAttribute('aria-autocomplete', 'list');
        return true;
    }

    document.addEventListener('input', function (e) {
        var target = e.target;
        if (!(target instanceof Element) || !target.matches('[data-search]')) return;
        if (served(target)) return;
        // Nothing registered: the box is somebody else's, rendering its own results
        // with these classes. Saying "nothing matches" over them would be a lie.
        if (!items.length) return;

        if (!adopt(target)) return;
        if (!target.value.trim()) { close(); ui._.rows.hush(live()); return; }
        render(target.value);
    });

    document.addEventListener('keydown', function (e) {
        var target = e.target;
        if (!(target instanceof Element) || !target.matches('[data-search]') || ui._.composing(e)) return;

        if (e.key === 'Escape') {
            // Escape on an open panel closes it; on a closed one it clears the box,
            // so the same key always undoes the last thing that happened.
            //
            // preventDefault in BOTH branches, because a type="search" input has a
            // native Escape that empties it. Without this the first Escape would
            // close the panel and throw the query away in the same keystroke — the
            // browser's default runs after this handler, not instead of it. With nothing
            // to undo the key is what the field sits in's: a panel or a dialog closes.
            if (panel && !panel.hidden) { e.preventDefault(); close(); }
            else if (target.value) { e.preventDefault(); clear(target); }
            return;
        }

        if (served(target) || !panel || panel.hidden || !rows().length || e.altKey || e.ctrlKey || e.metaKey) return;

        if (e.key === 'ArrowDown') { e.preventDefault(); highlight(at + 1); }
        else if (e.key === 'ArrowUp') { e.preventDefault(); highlight(at - 1); }
        else if (e.key === 'Home') { e.preventDefault(); highlight(0); }
        else if (e.key === 'End') { e.preventDefault(); highlight(rows().length - 1); }
        else if (e.key === 'Enter') { e.preventDefault(); pick(at, null); }
    });

    document.addEventListener('click', function (e) {
        var target = e.target;
        if (!(target instanceof Element)) return;

        var button = target.closest('.search-clear');
        if (!button) return;
        var field = button.closest('.search');
        var control = field && field.querySelector('.search-input, [data-search]');
        if (control) { e.preventDefault(); clear(control); }
    });

    // Re-opening a box that still holds a query shows what it found last time,
    // rather than an empty panel the reader has to retype into.
    document.addEventListener('focusin', function (e) {
        var target = e.target;
        if (target instanceof Element && target.matches('[data-search]')) {
            if (served(target) || !items.length || !target.value.trim()) return;
            if (adopt(target)) render(target.value);
            return;
        }
        if (!inside(target)) close();
    });

    document.addEventListener('pointerdown', function (e) {
        if (!inside(e.target)) close();
    });

    // ── Rows the app renders ───────────────────────────────────────────────

    /* Shown once the app has written something for the query: a panel that opens on
       nothing reads as broken. */
    function show() {
        if (!input.value.trim()) close();
        else if (panel.textContent.trim()) { if (wanted) open(); }
        // Only once: writing `hidden` again would be another change to answer.
        else if (!panel.hidden) {
            panel.hidden = true;
            input.setAttribute('aria-expanded', 'false');
        }
    }

    ui._.rows.serve({
        find: function (field) {
            if (!field.matches('[data-search]') || !served(field) || !adopt(field)) return null;
            return { input: field, list: list, root: panel, pane: panel, live: live(), dismissed: !wanted };
        },
        inputOf: function (row) { return input && served(input) && panel && panel.contains(row) ? input : null; },
        changed: show,
        // The query is spent, as in pick(), and an emptied box closes its panel.
        picked: function (s) { ui._.rows.reset(s.input); }
    });

    // Before the rows are looked at: a key typed, or a box come back to, opens the panel again.
    function want(e) {
        if (e.target instanceof Element && e.target.matches('[data-search]') && served(e.target)) wanted = true;
    }
    document.addEventListener('input', want, true);
    document.addEventListener('focusin', want, true);

    // The pointer moving over a result moves the selection. A row that only arrived under a
    // pointer at rest does not.
    document.addEventListener('mousemove', function (e) {
        var row = e.target instanceof Element && e.target.closest('.search-item[role="option"]:not([aria-disabled="true"])');
        if (!row || !panel || !panel.contains(row) || row.getAttribute('aria-selected') === 'true') return;
        var s = ui._.rows.find(document.activeElement);
        if (s && s.list.contains(row)) ui._.rows.move(s, row);
    });

    // The panel is fixed to a box that can move under it: a window resize, or a
    // .search placed somewhere that scrolls. Capture, because the scroll happens
    // on an ancestor and does not bubble.
    window.addEventListener('resize', place);
    document.addEventListener('scroll', place, true);

})(window.sednaUi);

/* ── 26-drag.js ──────────────────────────────────────────────── */
/* ── Drag and drop, delegated ────────────────────────────────────────────────
   Moving the app's own items: reordering a list, carrying a card to another lane,
   rearranging tiles. Not files — a file dropped from the desktop is 26-dropzone.js.

     <ul class="drag-list" data-drag-zone="queue" aria-label="Queue">
       <li class="drag-item" data-drag-item="ORD-4204">…</li>
       <li class="drag-item" data-drag-item="ORD-4209">
         <button class="drag-handle" type="button" data-drag-handle aria-label="Move ORD-4209">…</button>
         …
       </li>
     </ul>

   A zone is the element carrying data-drag-zone; its items are its DIRECT children — or
   the children of a `.panel-grid-contents` wrapper in between, which is passed through
   carrying data-drag-item, as a `.file-grid-row` of a virtualized grid is. Anything else inside the zone — a heading, a .drag-empty —
   is not counted. An item with a [data-drag-handle] of its own drags from the handle
   and nowhere else, so the rest of it stays selectable and clickable.
   `data-drag-handle="pointer"` is a handle for the pointer alone: a control that also
   does a job of its own — a header cell's sort button — drags the item under a mouse
   or a finger and stays that control for the keyboard, which picks up the item itself.
   `data-drag-handle="keyboard"` is the other way round: the keyboard picks the item up
   from the handle, and a pointer takes hold of the item anywhere, for a row whose Space
   picks it (22-row-select.js).

     data-drag-group="board"    zones sharing a group trade items; a zone with none
                                only reorders its own
     data-drag-accept="task"    the item types a zone takes, space-separated; an
                                empty value takes nothing, which is a source-only zone
     data-drag-type="task"      an item's type, for data-drag-accept
     data-drag-axis="grid"      how items are laid out: y (default), x or grid. A table's
                                header row is a zone along x, its header cells the items.
                                `slot` is a place with no order of its own: see below.
                                `into` is a folder's: see INTO below.
                                `cells` is a .panel-grid, whose panels are placed on
                                cells: 26-panels.js says what changes there
     data-drag-label="…"        what an announcement calls an item or a zone; an item
                                falls back to its text, a zone to its aria-label
     data-drag-effect="copy"    on a zone or an item: what is dropped is a copy, and the
                                original stays where it is. See COPIES below
     aria-disabled="true"       on an item, it does not lift; on a zone, nothing lifts
                                from it or lands in it

   THE LIST IS THE APP'S. Nothing here moves a node. Blazor holds references to every
   item it rendered, and a node this file inserted elsewhere would be put back — or
   worse, diffed against the wrong sibling — on the next render. So a drag changes
   attributes only, and the move itself is an event the app handles:

     sedna-dragstart   on the item, cancelable       { item, items, total, type, zone, index, keyboard, effect }
     sedna-drop        on the zone it landed in      { item, items, total, type, from, to, index, fromIndex, keyboard, fromSlot, effect }
     sedna-dragend     on the item, always, last     { item, items, total, type, zone, index, keyboard, dropped, effect }

   `index` in sedna-drop is where the item goes in `to` once it has left `from`, so
   the app's whole handler is a remove and an insert. A drop back where it started
   sends no sedna-drop.

   SLOTS. A zone with data-drag-axis="slot" is a place an item is put rather than a list
   it joins — a day of a month, a half hour of a week. It holds no items; the items come
   from a zone of their own, usually one that takes nothing back (data-drag-accept="").
   A slot under an item that refuses the drop is still found, so a pill dropped on top of
   another day's pill lands on that day. sedna-drop then names the slot as `to`, and
   `fromSlot` names the slot the drag started over — under the pointer where it lifted,
   or under the item's own start for the keyboard — so the app can move the item by the
   distance between the two. Dropped back on `fromSlot` it sends no sedna-drop. From the
   keyboard the item starts on that slot, and the arrows move it to the nearest slot
   that way on screen. Every other drop has `fromSlot: null`.

   INTO. data-drag-axis="into" on the zone items are dragged from — a folder's list — says
   that they are put into something and not in an order. The same on what takes them — a
   folder's row, a `.tree` item, a step of a breadcrumb, each a zone named by its folder —
   makes it a place as a slot is, and a folder's row is an item and a zone at once:

     <tbody data-drag-zone="inbox" data-drag-axis="into" data-drag-accept=""
            data-drag-group="files" data-drag-card="carried">
       <tr data-drag-item="f-3" data-drag-zone="f-3" data-drag-axis="into" data-drag-group="files">…</tr>
       <tr data-drag-item="f-12">…</tr>
     </tbody>

   Nothing leaves its place: the item and what is picked with it are dimmed, and only the
   place under the pointer that takes them is marked. A place named like the zone the
   items come from, or like one of the items, takes nothing. What follows the pointer is the
   app's own element, a `.drag-card` with `popover="manual"` that data-drag-card names by id: its
   [data-drag-card-name] is given the item's name, its [data-drag-card-count] the number carried,
   hidden for one, and its [data-drag-card-icon] the icon class in the item's data-drag-icon.
   A link or a button in the item can be dragged by as well, and a click on it is still a click;
   the browser's own drag of a link is stopped. A closed branch the pointer rests on opens, with
   the tree's own event. The item may leave the page while it is carried, as a virtualized
   list scrolls. From the keyboard an arrow goes to the nearest place that way on screen, → on a
   closed branch opens it, and Page Up, Page Down, Home and End go through every place in the
   order of the page.

   COPIES. data-drag-effect="copy" on the zone an item is dragged from — a palette, a
   list of templates — or on the item itself makes every drag from it a copy: `effect` is
   "copy" in all three events, and the app adds the item to `to` and leaves `from` as it
   is. The original stays where it is, outlined, under the pointer and from the keyboard
   alike; what travels under a pointer is its name, read the way an announcement reads
   it, in a box the item's size drawn by the stylesheet from --drag-name. Nothing leaves
   the zone, so the zone it came from does not take it back, and sedna-dragend names the
   original's own place. data-drag-effect="move" on an item inside a copying zone moves
   that one. Every other drag has `effect: "move"`.

   SEVERAL AT ONCE. An item lifted while it is selected carries every other selected
   item of its zone with it. Selected is what the app already writes: aria-selected="true"
   on the item — a table row, an option — or a checked input[data-drag-select] inside
   it, which is a tile's own checkbox. `items` lists the ids carried, in document order,
   and is just [item] for an item lifted alone; `index` then counts `to` without any of
   them, so the handler removes all of `items` and inserts them there, in that order.
   A virtualized list holds only some of what is picked: `data-drag-total` on the zone is how
   many the app has picked in all, and `total` in every event is that number for a selection,
   else how many `items` there are. Where `total` is more, the app moves its own selection.
   A zone takes them only if it takes every one. The others stay where they are, marked
   data-drag-carried, and the lifted item carries data-drag-count for the stylesheet to
   show how many are travelling. Every attribute below is cleared BEFORE the events go out, so
   the render they cause starts from the app's own markup.

   What a drag writes, all of it on elements the app wrote:

     data-dragging="pointer|keyboard"   the item being dragged. Under a pointer it is also
                                        raised as a manual popover, with --drag-left / -top
                                        / -width / -height pinning its box and --drag-x /
                                        --drag-y carrying it; see `lift` below
     data-drop-state="valid|invalid"    every zone the item could reach
     data-drop-over                     the zone under the pointer
     data-drop-edge="before|after"      the item the insertion line is drawn against
     data-drag-slot="start|end|column"  the neighbour holding a raised item's slot open
     data-drag-carried                  the other selected items travelling with it
     data-drag-count="3"                on the dragged item, when it carries others
     data-drag-copy                     on the dragged item and those it carries, for a copy
     data-drag-into                     on the dragged item, when it is put into something

   The lifted item, the line and the zone states are all CSS on those attributes
   (63-drag.css). Nothing is drawn: there is no ghost element and no placeholder — a
   copy's travelling name is the stylesheet's ::before on the original, from the
   --drag-name this writes on its style.

   Input, three ways:

     · mouse and pen lift after a few pixels of movement, so a click is still a click;
     · a finger lifts after the same press-and-hold as a hover hint (`ui._.hold`), and
       a finger that moves first is scrolling. On a handle it lifts at once, because a
       handle has `touch-action: none` and cannot be scrolled from anyway;
     · Space or Enter on a focused item — or its handle — picks it up, the arrows move
       it, Space or Enter drops and Escape puts it back. The words a screen reader hears
       are the app's: see `announce` below.

   Near the edge of anything that scrolls, a pointer drag scrolls it, the viewport
   included, at a speed that follows the time a frame took. Only the pointer that lifted an
   item carries it. The handle a keyboard drag was picked up from carries aria-pressed while
   it is held, and a drop or a cancel is announced under a pointer too.

   NOT ONLY BY DRAGGING. A person who cannot drag needs the same change another way, and the
   app writes it: a button that calls `sednaUi.drag.move(item, zone, index)` moves an item the
   way a drop would, with the same three events and `keyboard: false`, and the script still
   moves no node. It works for a list, a slot (a calendar's day or hour) and a panel grid.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SLOP = 4;          // px a mouse or a handle press moves before it is a drag
    var TOUCH_SLOP = 10;   // px a finger may drift during the hold before it is a scroll
    var EDGE = 48;         // px from a scroller's edge where auto-scroll starts
    var SPEED = 16;        // px per 60 Hz frame at the edge itself; scaled by the time a frame took
    var FRAME = 1000 / 60; // ms one such frame lasts
    var REST = 700;        // ms the pointer rests on a closed branch before it opens
    var LONGEST = 3;       // frames of time one tick may count, so a stalled tab does not leap

    // A resize grip is a control too: a press on a column's grip resizes the column.
    var CONTROL = 'a[href], button, input, select, textarea, label, summary, [contenteditable], [data-resize]';

    var drag = null;           // the drag in progress
    var press = null;          // a press that may become one
    var swallowUntil = 0;      // the click that follows a pointer drag is not a click
    var swallowKeyup = false;  // nor is the keyup of the Space that picked an item up
    var scripted = false;      // the drag in progress was asked for by ui.drag.move
    var cancelledPointer = null; // a pointer drag Escape ended, whose release is still to come


    function isZone(el) { return !!el && el.nodeType === 1 && el.hasAttribute('data-drag-zone'); }

    /* A `.panel-grid-contents` between a zone and its items is passed through: a wrapper
       the app needs for another layout, `display: contents` in a panel grid. */
    function passes(el) {
        return !!el && el.nodeType === 1 && (el.classList.contains('panel-grid-contents') || el.classList.contains('file-grid-row'));
    }

    /* A zone's children, with every pass-through wrapper replaced by its own. */
    function childrenOf(zone) {
        var out = [];
        Array.from(zone.children).forEach(function (el) {
            if (passes(el)) out.push.apply(out, childrenOf(el));
            else out.push(el);
        });
        return out;
    }
    ui._.zoneChildren = childrenOf;

    function zoneOf(item) {
        var p = item.parentElement;
        while (passes(p)) p = p.parentElement;
        return isZone(p) ? p : null;
    }

    function itemsOf(zone) {
        return childrenOf(zone).filter(function (el) {
            return el.hasAttribute('data-drag-item');
        });
    }

    function disabled(el) { return el.getAttribute('aria-disabled') === 'true'; }

    /* Selected the way the app already says so: aria-selected on a row or an option, or
       the item's own checkbox — a tile's .file-tile-check — marked data-drag-select. */
    function selected(item) {
        if (item.getAttribute('aria-selected') === 'true') return true;
        var boxes = item.querySelectorAll('input[data-drag-select]');
        for (var i = 0; i < boxes.length; i++) {
            if (boxes[i].checked && boxes[i].closest('[data-drag-item]') === item) return true;
        }
        return false;
    }

    /* What lifting `item` carries: the item alone, or — when it is itself selected —
       every selected item of its zone that can be lifted, in document order. */
    function carriedWith(item, from) {
        if (!selected(item) || isCells(from)) return [item];
        return itemsOf(from).filter(function (el) {
            return el === item || (selected(el) && !disabled(el));
        });
    }

    /* A zone's items the drop is placed among: everything but what is being carried. */
    function others(zone) {
        return childrenOf(zone).filter(function (el) {
            return el.hasAttribute('data-drag-item') && drag.carried.indexOf(el) === -1;
        });
    }

    function handleOf(item) {
        var handles = item.querySelectorAll('[data-drag-handle]');
        for (var i = 0; i < handles.length; i++) {
            if (handles[i].closest('[data-drag-item]') === item) return handles[i];
        }
        return null;
    }

    /* A handle for the pointer alone; the keyboard picks up the item itself. */
    function pointerOnly(handle) { return handle.getAttribute('data-drag-handle') === 'pointer'; }

    function keyboardOnly(handle) { return handle.getAttribute('data-drag-handle') === 'keyboard'; }

    /* What a keyboard picks the item up from: its handle, else the item. */
    function keyOwner(item) {
        var handle = handleOf(item);
        return handle && !pointerOnly(handle) ? handle : item;
    }

    /* "copy" when what is dropped is a copy and the original stays: the item's own
       data-drag-effect, else its zone's. Anything else is a move. */
    function effectOf(item, from) {
        var own = item.getAttribute('data-drag-effect');
        if (isCells(from)) return 'move';
        return (own || from.getAttribute('data-drag-effect')) === 'copy' ? 'copy' : 'move';
    }

    function axisOf(zone) { return zone.getAttribute('data-drag-axis') || 'y'; }

    /* A panel grid, `data-drag-axis="cells"`: its panels are placed on cells rather than in
       an order, and 26-panels.js works out where they go. Each takes only its own panels,
       one at a time, and lifts nothing outside its arrange mode. A cell travels through
       the code below as one `index`, row by row: y × columns + x. */
    function isCells(zone) { return !!zone && axisOf(zone) === 'cells' && !!ui._.panels; }

    function resting(zone) { return isCells(zone) && ui._.panels.resting(zone); }

    function cellOf(index) { var c = drag.cells.cols; return { x: index % c, y: Math.floor(index / c) }; }

    function indexOfCell(cell) { return cell.y * drag.cells.cols + cell.x; }

    /* Where the panel being dragged is in the arrangement shown — its reading-order
       position and its cell — or where it started. */
    function panelNow(back) {
        var s = drag.cells, list = (!back && s.result) || s.start;
        var p = ui._.panels.find(list, drag.detail.item);
        return { position: list.indexOf(p), x: p.x, y: p.y };
    }

    function isInto(zone) { return !!zone && axisOf(zone) === 'into'; }

    /* A place an item is put, with no order of its own. */
    function isSlot(zone) { return !!zone && (axisOf(zone) === 'slot' || isInto(zone)); }

    /* Whether a zone takes what is carried: "valid", "invalid", or null for one that has
       nothing to do with it. Every zone is marked when a drag begins, except by one that
       goes into something: its places come and go as a list scrolls and a branch opens, so
       each is asked when it is reached. */
    function stateOf(zone) {
        if (!drag || !drag.into) return zone.getAttribute('data-drop-state');
        var group = zone.getAttribute('data-drag-group');
        if (zone === drag.from) return 'invalid';
        if (!group || group !== drag.from.getAttribute('data-drag-group')) return null;
        var name = zone.getAttribute('data-drag-zone');
        if (!isSlot(zone) || name === drag.detail.zone || drag.detail.items.indexOf(name) !== -1) return 'invalid';
        return drag.carried.every(function (el) { return accepts(zone, el, drag.from, drag.detail.effect); }) ? 'valid' : 'invalid';
    }

    function validSlot(zone) { return isSlot(zone) && stateOf(zone) === 'valid'; }

    /* The slot that takes the item under (x, y): the first in the stack below anything the
       item itself covers, walking out from each element hit. */
    function slotAt(x, y, from) {
        var stack = document.elementsFromPoint(x, y);
        for (var i = from || 0; i < stack.length; i++) {
            if (drag.item.contains(stack[i])) continue;
            for (var z = stack[i].closest('[data-drag-zone]'); z;
                 z = z.parentElement && z.parentElement.closest('[data-drag-zone]')) {
                if (validSlot(z)) return z;
            }
        }
        return null;
    }

    function rtl(zone) {
        return getComputedStyle(zone).direction === 'rtl';
    }

    /* The item a press on `target` would lift, or null. A control inside the item stays a
       control, unless it is the item's own handle. */
    function liftable(target) {
        if (!(target instanceof Element)) return null;
        var item = target.closest('[data-drag-item]');
        if (!item || !zoneOf(item) || disabled(item) || disabled(zoneOf(item)) || resting(zoneOf(item))) return null;

        var handle = handleOf(item);
        if (handle && !keyboardOnly(handle)) return handle.contains(target) ? item : null;

        var control = target.closest(CONTROL);
        if (control && item.contains(control) && control !== item) {
            return isInto(zoneOf(item)) && control.matches('a[href], button') ? item : null;
        }
        return item;
    }

    function text(el) { return (el.textContent || '').replace(/\s+/g, ' ').trim(); }

    function itemName(item) { return item.getAttribute('data-drag-label') || text(item); }

    function zoneName(zone) {
        return zone.getAttribute('data-drag-label') || zone.getAttribute('aria-label')
            || zone.getAttribute('data-drag-zone');
    }

    /* Could `item`, lifted from `from`, land in `zone`? A copy never lands where it came
       from: the original is still there. */
    function accepts(zone, item, from, effect) {
        if (disabled(zone) || item.contains(zone)) return false;
        if (isCells(zone) || isCells(from)) return zone === from;
        if (effect === 'copy' && zone === from) return false;
        if (zone !== from) {
            var group = zone.getAttribute('data-drag-group');
            if (!group || group !== from.getAttribute('data-drag-group')) return false;
        }
        var accept = zone.getAttribute('data-drag-accept');
        if (accept === null) return true;
        var type = item.getAttribute('data-drag-type') || '';
        return !!type && accept.split(/\s+/).indexOf(type) !== -1;
    }

    /* ── Events ────────────────────────────────────────────────────────────── */

    function send(el, name, detail, cancelable) {
        // Bubbling, so Blazor's own event delegation — which listens at the root — and a
        // handler on any ancestor both see it.
        return el.dispatchEvent(new CustomEvent(name, {
            bubbles: true, composed: true, cancelable: !!cancelable, detail: detail
        }));
    }

    /* ── Announcements ─────────────────────────────────────────────────────────
       A keyboard drag is read out through the app's own live region, in the app's own
       words. The nearest [data-drag-live] around the item carries one sentence per step,
       with {item}, {zone}, {position} and {count} filled in:

         <p class="visually-hidden" aria-live="assertive" data-drag-live
            data-drag-pickup="Picked up {item}. Arrow keys move it, Space drops it, Escape cancels."
            data-drag-move="{item}, position {position} of {count} in {zone}."
            data-drag-drop="Dropped {item} at position {position} of {count} in {zone}."
            data-drag-cancel="{item} is back where it was."></p>

       {items} is how many are being carried, for a sentence about a selection.
       A step with no sentence says nothing. Leave the element empty in the markup: this
       writes its text.

       A zone may carry its own sentence for a step, in the same attribute, and then it is
       the one read for that zone: the zone the item moves into or is dropped in, and the
       zone it is picked up from or put back in. A place that takes one thing — a slot, a
       button an item is dropped on — words it without a position:

         <div class="drag-list" data-drag-zone="slot-3" data-drag-accept="sequence"
              aria-label="Button 3" data-drag-move="{item} onto {zone}."
              data-drag-drop="{item} put on {zone}."></div> */
    function liveFor(el) {
        for (var n = el; n && n.nodeType === 1; n = n.parentElement) {
            var live = n.matches('[data-drag-live]') ? n : n.querySelector('[data-drag-live]');
            if (live) return live;
        }
        return null;
    }

    function announce(kind) {
        // The words for picking up and moving name keys; under a pointer only the outcome is said. A
        // scripted move is said only when it lands: one that is refused or moves nothing is silent.
        if (!drag || (drag.mode !== 'keyboard' && kind !== 'drop' && kind !== 'cancel')) return;
        if (scripted && kind !== 'drop') return;
        var live = liveFor(drag.item);
        if (!live) return;
        var back = kind === 'cancel' || !drag.zone;
        var zone = back ? (drag.home || drag.from) : drag.zone;
        var from = zone.hasAttribute('data-drag-' + kind) ? zone : live;

        var count = others(zone).length + 1;
        var index = back ? drag.start : drag.index;
        // On a panel grid: the place in reading order, and the cell, counted from 1.
        var cell = drag.cells ? panelNow(back) : null;
        if (cell) index = cell.position;
        ui._.say(live, 'data-drag-' + kind, {
            item: drag.name, items: drag.carried.length, zone: zoneName(zone), position: index + 1, count: count,
            column: cell && cell.x + 1, row: cell && cell.y + 1
        }, from);
    }

    /* ── Marking ─────────────────────────────────────────────────────────────── */

    function clearEdge() {
        if (drag.edge) drag.edge.removeAttribute('data-drop-edge');
        drag.edge = null;
    }

    function setOver(zone) {
        if (drag.over === zone) return;
        if (drag.over) drag.over.removeAttribute('data-drop-over');
        if (drag.over && drag.into) drag.over.removeAttribute('data-drop-state');
        // Only a place that takes it is marked when it goes into something.
        if (zone && drag.into) {
            if (stateOf(zone) !== 'valid') zone = null;
            else zone.setAttribute('data-drop-state', 'valid');
        }
        drag.over = zone;
        if (zone) zone.setAttribute('data-drop-over', '');
    }

    /* The insertion line: `before` the item the drop would land in front of, or `after`
       the last one. In a grid, a slot at the start of a row the pointer is not on is
       drawn after the tile that ends the row above, where the pointer is. */
    function markEdge(zone, index, y) {
        clearEdge();
        var items = others(zone);
        if (!items.length) return;

        var el = items[Math.min(index, items.length - 1)];
        var edge = index < items.length ? 'before' : 'after';

        if (edge === 'before' && index > 0 && axisOf(zone) === 'grid' && y !== undefined) {
            var prev = items[index - 1].getBoundingClientRect();
            if (y <= prev.bottom && el.getBoundingClientRect().top > prev.top) {
                el = items[index - 1];
                edge = 'after';
            }
        }
        el.setAttribute('data-drop-edge', edge);
        drag.edge = el;
    }

    function target(zone, index, y) {
        drag.zone = zone;
        drag.index = index;
        setOver(zone);
        var valid = !!zone && stateOf(zone) === 'valid';
        // A panel grid draws no line: the panels move aside for the one carried, and the
        // grid marks the cell it would land on. Off the grid, they go back.
        if (drag.cells) {
            if (valid) ui._.panels.moveTo(drag.cells, drag.detail.item, cellOf(index));
            else ui._.panels.moveTo(drag.cells, drag.detail.item, cellOf(drag.start));
            return;
        }
        if (valid && !isInto(zone)) markEdge(zone, index, y);
        else clearEdge();
    }

    /* ── Start and finish ────────────────────────────────────────────────────── */

    function begin(item, mode, x, y, id) {
        var from = zoneOf(item);
        var all = itemsOf(from);
        var fromIndex = all.indexOf(item);
        var carried = carriedWith(item, from);
        // Where the carried items sit among the rest, and whether they sit together: a
        // run already together, dropped where it is, changes nothing and sends no drop.
        var first = all.indexOf(carried[0]);
        var start = first - all.slice(0, first).filter(function (el) { return carried.indexOf(el) !== -1; }).length;
        var together = all.indexOf(carried[carried.length - 1]) - first === carried.length - 1;
        var effect = effectOf(item, from);
        var picked = selected(item) ? parseInt(from.getAttribute('data-drag-total'), 10) : NaN;
        var detail = {
            item: item.getAttribute('data-drag-item'),
            items: carried.map(function (el) { return el.getAttribute('data-drag-item'); }),
            total: Math.max(carried.length, picked || 0),
            type: item.getAttribute('data-drag-type'),
            zone: from.getAttribute('data-drag-zone'),
            index: fromIndex,
            keyboard: mode === 'keyboard' && !scripted,
            effect: effect
        };
        if (!send(item, 'sedna-dragstart', detail, true)) return false;

        var rect = item.getBoundingClientRect();
        drag = {
            item: item, mode: mode, from: from, fromIndex: fromIndex, detail: detail,
            carried: carried, start: start, together: together, copy: effect === 'copy',
            name: itemName(item), id: id,
            hadStyle: item.hasAttribute('style'),
            grabX: x - rect.left, grabY: y - rect.top, x: x, y: y, x0: x, y0: y, tx: 0, ty: 0,
            left0: rect.left, top0: rect.top, width: rect.width, ref: null, unwatch: null,
            // Between the item's own pixels, which its style is written in, and the viewport's.
            zoom: ui._.zoomOf(item),
            into: isInto(from), card: null, spring: null, springTimer: 0,
            zone: null, index: fromIndex, over: null, edge: null, zones: [], frame: 0, cells: null
        };
        if (isCells(from)) {
            // The arrangement as it is, and the panel's own cell as where it starts.
            drag.cells = ui._.panels.begin(from);
            start = drag.start = drag.index = indexOfCell(ui._.panels.find(drag.cells.start, detail.item));
        }

        // Every zone this item could reach, marked either way, so the reader sees where
        // it can go before moving at all. Zones in another group are left alone.
        if (!drag.into) Array.from(document.querySelectorAll('[data-drag-zone]')).forEach(function (zone) {
            var group = zone.getAttribute('data-drag-group');
            if (zone !== from && (!group || group !== from.getAttribute('data-drag-group'))) return;
            var takes = carried.every(function (el) { return accepts(zone, el, from, effect); });
            zone.setAttribute('data-drop-state', takes ? 'valid' : 'invalid');
            drag.zones.push(zone);
        });

        // The slot the drag starts over, when it is going to slots at all: under the
        // pointer, or under the item's own start for the keyboard.
        drag.home = null;
        if (drag.zones.some(validSlot)) {
            var flipped = rtl(from);
            drag.home = mode === 'keyboard'
                ? slotAt(flipped ? rect.right - 4 : rect.left + 4, rect.top + Math.min(4, rect.height / 2))
                : slotAt(x, y);
        }

        item.setAttribute('data-dragging', mode);
        if (drag.into) item.setAttribute('data-drag-into', '');
        // The control that was pressed to pick the item up shows it is held.
        if (mode === 'keyboard' && !scripted && keyOwner(item) !== item) keyOwner(item).setAttribute('aria-pressed', 'true');
        if (carried.length > 1) {
            if (!drag.into) {
                item.setAttribute('data-drag-count', String(carried.length));
                item.style.setProperty('--drag-count', '"' + carried.length + '"');
            }
            carried.forEach(function (el) { if (el !== item) el.setAttribute('data-drag-carried', ''); });
        }
        if (drag.copy) {
            carried.forEach(function (el) { el.setAttribute('data-drag-copy', ''); });
            // The words the travelling copy shows: the app's, as a CSS string for `content`.
            item.style.setProperty('--drag-name', '"' + drag.name.replace(/["\\]/g, '\\$&') + '"');
        }
        if (mode === 'pointer' && drag.into) showCard();
        else if (mode === 'pointer') lift(item, rect);
        if (ui.tips && ui.tips.hide) ui.tips.hide();
        window.getSelection().removeAllRanges();

        // An item a render removes ends its drag. A pointer's is found by its next frame; a
        // keyboard's has none, and not every engine sends `focusout` for a removed element.
        if (mode === 'keyboard' && ui._.layer) {
            drag.unwatch = ui._.layer.whenGone(item, function () { if (drag && drag.item === item) finish(false); });
        }

        if (mode === 'keyboard') {
            if (drag.home) target(drag.home, 0);
            else target(from, start);
            if (!scripted) announce('pickup');
        } else {
            target(from, start, y);
            tick();
        }
        return true;
    }

    var BOX = ['--drag-x', '--drag-y', '--drag-left', '--drag-top', '--drag-width', '--drag-height', '--drag-name', '--drag-count'];

    /* Raises the carried item into the top layer, as a manual popover, where it is the
       box the reader holds: nothing clips it — not a .card's overflow, not a scrolling
       lane, not the page — and no z-index outranks it. Pinned at the box it had, and
       carried from there by --drag-x / --drag-y.

       A popover leaves the flow, and a list that closed up behind it would move every
       row out from under a pointer that was aimed before the lift. So the slot is held
       open on a neighbour, measured rather than predicted — the neighbour's displacement
       is exactly what the item took up, whatever gap or margin produced it — and the
       layout the reader aimed at stays put for the whole drag. In a grid the next tile
       is pinned to its own column instead, which keeps every tile in its cell.

       All of it in one task, so neither the popover's hidden state nor the closed-up list
       is ever painted.

       A table cell is not raised: out of its row it is no longer a cell, and every cell
       after it would shift a column. A header cell is carried along its row in place. Nor is
       a row: out of its table its cells have no columns to be as wide as, and the rows under
       it would close up. */
    function lift(item, rect) {
        drag.lifted = false;
        drag.slot = null;
        if (item.hasAttribute('popover')) return;
        if (/^table-(cell|row)$/.test(getComputedStyle(item).display)) return;

        var zone = drag.from;
        var axis = axisOf(zone);
        var items = itemsOf(zone);
        var at = items.indexOf(item);
        var next = items[at + 1] || null;
        var prev = items[at - 1] || null;
        var nextBefore = next && next.getBoundingClientRect();
        var zoneBefore = zone.getBoundingClientRect();

        if (axis === 'grid' && next) {
            // The column the next tile is in now. Pinned there, it stays in its cell and
            // the item's cell stays empty; every tile after it follows on as before.
            var column = 1;
            for (var i = at; i >= 0 && Math.abs(items[i].getBoundingClientRect().top - nextBefore.top) < 2; i--) column++;
            slot(next, 'column', '--drag-slot-column', String(column));
        }

        var z = drag.zoom;
        item.style.setProperty('--drag-left', rect.left / z + 'px');
        item.style.setProperty('--drag-top', rect.top / z + 'px');
        item.style.setProperty('--drag-width', rect.width / z + 'px');
        item.style.setProperty('--drag-height', rect.height / z + 'px');
        item.setAttribute('popover', 'manual');
        try {
            item.showPopover();
            drag.lifted = true;
        } catch (e) {
            item.removeAttribute('popover');   // not connected, or inside something inert
            clearSlot();
            return;
        }

        // A panel is placed on its cells, not in a flow: nothing closes up behind it.
        if (axis === 'grid' || axis === 'cells') { follow(next || prev); return; }
        var inline = axis === 'x';
        if (next) {
            var after = next.getBoundingClientRect();
            var moved = inline ? Math.abs(nextBefore.left - after.left) : nextBefore.top - after.top;
            var own = parseFloat(getComputedStyle(next)[inline ? 'marginInlineStart' : 'marginBlockStart']) || 0;
            if (moved > 0) slot(next, 'start', '--drag-slot-size', (moved / z + own) + 'px');
        } else if (prev) {
            var zoneAfter = zone.getBoundingClientRect();
            var shrunk = inline ? zoneBefore.width - zoneAfter.width : zoneBefore.height - zoneAfter.height;
            var end = parseFloat(getComputedStyle(prev)[inline ? 'marginInlineEnd' : 'marginBlockEnd']) || 0;
            if (shrunk > 0) slot(prev, 'end', '--drag-slot-size', (shrunk / z + end) + 'px');
        }
        follow(next || prev);
    }

    /* ── Into something ──────────────────────────────────────────────────────── */

    /* The app's card, filled and raised into the top layer. */
    function showCard() {
        var id = drag.from.getAttribute('data-drag-card');
        var card = id && document.getElementById(id);
        if (!card) return;
        var name = card.querySelector('[data-drag-card-name]');
        var count = card.querySelector('[data-drag-card-count]');
        var icon = card.querySelector('[data-drag-card-icon]');
        var glyph = drag.item.getAttribute('data-drag-icon');
        if (name) name.textContent = drag.name;
        if (count) { count.textContent = String(drag.detail.total); count.hidden = drag.detail.total < 2; }
        drag.card = { el: card, icon: glyph && icon ? icon : null, was: icon ? icon.getAttribute('class') : null };
        if (drag.card.icon) icon.setAttribute('class', ((drag.card.was || '') + ' ' + glyph).trim());
        if (!card.hasAttribute('popover')) card.setAttribute('popover', 'manual');
        try { card.showPopover(); } catch (e) { /* inside something inert */ }
        placeCard();
    }

    /* Beside the pointer, towards the page's end, and never past the window's edge. */
    function placeCard() {
        if (!drag.card) return;
        var el = drag.card.el, z = ui._.zoomOf(el), r = el.getBoundingClientRect();
        var x = rtl(el) ? drag.x - 12 - r.width : drag.x + 12;
        x = Math.max(8, Math.min(x, window.innerWidth - r.width - 8));
        var y = Math.max(8, Math.min(drag.y + 12, window.innerHeight - r.height - 8));
        el.style.setProperty('--drag-x', x / z + 'px');
        el.style.setProperty('--drag-y', y / z + 'px');
    }

    function hideCard(card) {
        if (!card) return;
        if (card.el.matches(':popover-open')) card.el.hidePopover();
        if (card.icon) {
            if (card.was === null) card.icon.removeAttribute('class');
            else card.icon.setAttribute('class', card.was);
        }
        card.el.style.removeProperty('--drag-x');
        card.el.style.removeProperty('--drag-y');
    }

    /* The closed branch `el` is on: a tree's item, or a tree grid's row. */
    function closedBranch(el) {
        var branch = el && el.closest('[role="treeitem"], [role="treegrid"] tr');
        return branch && branch.getAttribute('aria-expanded') === 'false' && !disabled(branch) ? branch : null;
    }

    function openBranch(branch) {
        if (branch.tagName === 'TR') ui._.grid.open(branch);
        else ui._.tree.setExpanded(branch, true);
    }

    function rest(el) {
        var branch = closedBranch(el);
        if (branch === drag.spring) return;
        clearTimeout(drag.springTimer);
        drag.spring = branch;
        if (!branch) return;
        drag.springTimer = setTimeout(function () {
            if (drag && drag.spring === branch && branch.isConnected) openBranch(branch);
        }, REST);
    }

    /* A virtualized list took the item out of the page, or put it back. */
    function found() {
        if (drag.item.isConnected || !drag.from.isConnected) return;
        var back = itemsOf(drag.from).filter(function (el) { return el.getAttribute('data-drag-item') === drag.detail.item; })[0];
        if (!back) return;
        drag.item = back;
        back.setAttribute('data-dragging', drag.mode);
        back.setAttribute('data-drag-into', '');
    }

    /* The places that take it, in the order of the page, for the keyboard. */
    function places() {
        return Array.from(document.querySelectorAll('[data-drag-zone][data-drag-group]')).filter(function (z) {
            return z.getClientRects().length > 0 && stateOf(z) === 'valid';
        });
    }

    /* A copy's original is pinned in the top layer over the place it never left, so it
       follows that place when anything scrolls: by how far a neighbour still in the flow
       has moved — or the zone, less its own scrolling, when it has none. A move needs
       none of this; its item is carried by the pointer. */
    function follow(ref) {
        drag.ref = null;
        if (!drag.copy) return;
        var el = ref || drag.from;
        var r = el.getBoundingClientRect();
        drag.ref = { el: el, own: !ref, left: r.left, top: r.top, sl: el.scrollLeft, st: el.scrollTop };
    }

    function shift() {
        var ref = drag.ref;
        if (!ref) return { x: 0, y: 0 };
        var r = ref.el.getBoundingClientRect();
        var x = r.left - ref.left, y = r.top - ref.top;
        if (ref.own) {
            var z = ui._.zoomOf(ref.el);
            x -= (ref.el.scrollLeft - ref.sl) * z;
            y -= (ref.el.scrollTop - ref.st) * z;
        }
        return { x: x, y: y };
    }

    function slot(el, kind, prop, value) {
        drag.slot = { el: el, prop: prop, hadStyle: el.hasAttribute('style') };
        el.style.setProperty(prop, value);
        el.setAttribute('data-drag-slot', kind);
    }

    function clearSlot() {
        var held = drag.slot;
        drag.slot = null;
        if (!held) return;
        held.el.removeAttribute('data-drag-slot');
        held.el.style.removeProperty(held.prop);
        if (!held.hadStyle && !held.el.getAttribute('style')) held.el.removeAttribute('style');
    }

    /* Clears everything a drag wrote, then says what happened. In that order: the drop
       handler may re-render, and it must render over the app's markup, not over ours. */
    function finish(commit) {
        if (!drag) return false;
        var d = drag;
        cancelAnimationFrame(d.frame);
        if (d.unwatch) d.unwatch();
        clearTimeout(d.springTimer);

        var zone = d.zone;
        var landed = commit && zone && stateOf(zone) === 'valid' && (d.into || d.item.isConnected);
        var moved = landed && (zone !== d.from || !d.together || d.index !== d.start) && zone !== d.home;
        // On a panel grid, a drop that leaves every panel where it was is no move.
        if (d.cells) moved = landed && ui._.panels.changed(d.cells);
        var landing = d.cells ? panelNow(!moved) : null;
        var effect = d.detail.effect;

        announce(moved ? 'drop' : 'cancel');

        clearEdge();
        setOver(null);
        d.zones.forEach(function (z) { z.removeAttribute('data-drop-state'); });
        clearSlot();
        hideCard(d.card);
        if (d.lifted) {
            if (d.item.matches(':popover-open')) d.item.hidePopover();
            d.item.removeAttribute('popover');
        }
        d.item.removeAttribute('data-dragging');
        d.item.removeAttribute('data-drag-into');
        if (d.mode === 'keyboard' && keyOwner(d.item) !== d.item) keyOwner(d.item).removeAttribute('aria-pressed');
        d.item.removeAttribute('data-drag-count');
        d.carried.forEach(function (el) {
            el.removeAttribute('data-drag-carried');
            el.removeAttribute('data-drag-copy');
        });
        BOX.forEach(function (name) { d.item.style.removeProperty(name); });
        if (!d.hadStyle && !d.item.getAttribute('style')) d.item.removeAttribute('style');
        drag = null;
        // The panels stay where the preview put them until the app renders the arrangement.
        var arranged = d.cells ? ui._.panels.end(d.cells, moved) : null;
        // A panel's place is its position in the arrangement's reading order.
        var index = landing ? landing.position : d.index;

        var id = d.detail.item;
        if (moved) {
            var dropped = {
                item: id,
                items: d.detail.items,
                total: d.detail.total,
                type: d.detail.type,
                from: d.detail.zone,
                to: zone.getAttribute('data-drag-zone'),
                index: index,
                fromIndex: d.fromIndex,
                keyboard: d.detail.keyboard,
                fromSlot: d.home ? d.home.getAttribute('data-drag-zone') : null,
                effect: effect
            };
            if (arranged) {
                dropped.x = landing.x;
                dropped.y = landing.y;
                dropped.panels = arranged;
            }
            send(zone, 'sedna-drop', dropped);
        }

        // A copy's original never left: dragend names where it still is.
        var went = moved && !d.copy;
        var end = {
            item: id, items: d.detail.items, total: d.detail.total, type: d.detail.type,
            zone: went ? zone.getAttribute('data-drag-zone') : d.detail.zone,
            index: went ? index : d.fromIndex,
            keyboard: d.detail.keyboard,
            dropped: !!moved,
            effect: effect
        };
        send(d.item.isConnected ? d.item : document, 'sedna-dragend', end);

        // A copy's original kept the focus; nothing the app renders moves it.
        if (went && d.detail.keyboard) refocus(id, keyOwner(d.item) !== d.item);
        // A drag that moved nothing leaves the focus where it was picked up, possibly
        // far from where the arrows scrolled to.
        else if (d.detail.keyboard && d.item.isConnected) {
            keyOwner(d.item).scrollIntoView({ block: 'nearest', inline: 'nearest' });
        }
        return !!moved;
    }

    /* The app's render moves the item it was told about, and moving a focused node drops
       focus to <body> — a cross-zone move even replaces the node. So once the item with
       the same id is back, focus goes to it, or to its handle. Focus is not DOM state; a
       render cannot revert it. */
    function refocus(id, viaHandle) {
        var observer = null;
        var stop = setTimeout(done, 3000);

        function done() {
            clearTimeout(stop);
            if (observer) observer.disconnect();
        }

        function attempt() {
            var active = document.activeElement;
            if (active && active !== document.body && active !== document.documentElement) return false;
            var items = document.querySelectorAll('[data-drag-item]');
            for (var i = 0; i < items.length; i++) {
                if (items[i].getAttribute('data-drag-item') !== id) continue;
                var el = viaHandle ? keyOwner(items[i]) : items[i];
                el.focus({ preventScroll: false });
                return document.activeElement === el;
            }
            return false;
        }

        observer = new MutationObserver(function () { if (attempt()) done(); });
        observer.observe(document.body, { childList: true, subtree: true });
        // A handler that re-rendered synchronously has already moved it.
        setTimeout(function () { if (attempt()) done(); }, 0);
    }

    /* ── Pointer ─────────────────────────────────────────────────────────────── */

    /* The zone under the pointer. The innermost zone that takes the item wins, so a card
       carried over a nested list inside another item still lands in the outer list when
       the inner one refuses it. When none takes it, the innermost is marked as refusing. */
    function zoneAt(x, y) {
        var hit = null;
        var stack = document.elementsFromPoint(x, y);
        for (var i = 0; i < stack.length; i++) {
            if (!drag.item.contains(stack[i])) { hit = stack[i]; break; }
        }
        drag.hit = hit;

        var innermost = null;
        for (var zone = hit && hit.closest('[data-drag-zone]'); zone;
             zone = zone.parentElement && zone.parentElement.closest('[data-drag-zone]')) {
            var state = stateOf(zone);
            if (!state) continue;
            if (state === 'valid') return zone;
            innermost = innermost || zone;
        }
        // Over something that refuses the item — another event lying over a day — a slot
        // underneath it still takes the drop.
        if (innermost && drag.zones.some(validSlot)) return slotAt(x, y, i + 1) || innermost;
        return innermost;
    }

    function indexAt(zone, x, y) {
        var items = others(zone);
        var axis = axisOf(zone);
        var flip = rtl(zone);
        for (var i = 0; i < items.length; i++) {
            var r = items[i].getBoundingClientRect();
            var midX = r.left + r.width / 2;
            var ahead = flip ? x > midX : x < midX;
            var before = axis === 'x' ? ahead
                : axis === 'grid' ? y < r.top || (y <= r.bottom && ahead)
                : y < r.top + r.height / 2;
            if (before) return i;
        }
        return items.length;
    }

    /* How far to scroll along one axis: nothing until the pointer is within EDGE of an
       edge, then faster towards it — and a little past it, where a drag carried just
       beyond a list is still meant for that list. */
    function speed(p, lo, hi, frames) {
        if (hi - lo < EDGE * 3) return 0;
        if (p < lo - EDGE || p > hi + EDGE) return 0;
        if (p < lo + EDGE) return -Math.ceil(SPEED * frames * Math.min(1, (lo + EDGE - p) / EDGE));
        if (p > hi - EDGE) return Math.ceil(SPEED * frames * Math.min(1, (p - (hi - EDGE)) / EDGE));
        return 0;
    }


    function tryScroll(el, x, y, frames) {
        var r = el.getBoundingClientRect();
        var dy = x >= r.left && x <= r.right && ui._.scrolls(el, 'y') ? speed(y, r.top, r.bottom, frames) : 0;
        var dx = y >= r.top && y <= r.bottom && ui._.scrolls(el, 'x') ? speed(x, r.left, r.right, frames) : 0;
        if (!dx && !dy) return false;

        // Measured rather than predicted: a container already at that end does not move,
        // and the next one out gets its turn. Also right in RTL, where scrollLeft runs
        // negative.
        var top = el.scrollTop, left = el.scrollLeft;
        // `instant`: the app's `scroll-behavior: smooth` would restart an animation every
        // frame and never get anywhere.
        el.scrollBy({ left: dx, top: dy, behavior: 'instant' });
        return el.scrollTop !== top || el.scrollLeft !== left;
    }

    function autoScroll(x, y, frames) {
        // Not until the pointer has travelled: an item picked up near the edge of a list
        // must not set the list scrolling under it before the reader has moved at all.
        if (!drag.travelled) {
            if (Math.max(Math.abs(x - drag.x0), Math.abs(y - drag.y0)) < EDGE / 3) return;
            drag.travelled = true;
        }
        var seen = [];
        var chains = [drag.hit, drag.over];
        for (var c = 0; c < chains.length; c++) {
            for (var n = chains[c]; n && n !== document.body && n !== document.documentElement; n = n.parentElement) {
                if (seen.indexOf(n) !== -1) continue;
                seen.push(n);
                if (tryScroll(n, x, y, frames)) return;
            }
        }
        var dy = speed(y, 0, window.innerHeight, frames);
        var dx = speed(x, 0, window.innerWidth, frames);
        if (dy || dx) window.scrollBy({ left: dx, top: dy, behavior: 'instant' });
    }

    /* One frame of a pointer drag: follow the pointer, find the slot, scroll an edge.
       A frame loop rather than work in pointermove, because a scrolling container moves
       the slot under a pointer that is standing still. */
    function update() {
        var d = drag, z = d.zoom;
        if (d.into) {
            found();
            placeCard();
            var place = zoneAt(d.x, d.y);
            rest(d.hit);
            if (place !== d.zone) target(place, 0);
            return;
        }
        if (d.lifted && d.copy) {
            // The original stays over its place, and the copy travels from there.
            var by = shift();
            d.item.style.setProperty('--drag-left', (d.left0 + by.x) / z + 'px');
            d.item.style.setProperty('--drag-top', (d.top0 + by.y) / z + 'px');
            d.tx = Math.round((d.x - d.x0 - by.x) / z);
            d.ty = Math.round((d.y - d.y0 - by.y) / z);
        } else if (d.lifted) {
            // Pinned to the viewport, so the distance the pointer has travelled is the offset.
            d.tx = Math.round((d.x - d.x0) / z);
            d.ty = Math.round((d.y - d.y0) / z);
        } else if (d.copy) {
            // Not raised, and not moved: the copy travels from the item's own box.
            var box = d.item.getBoundingClientRect();
            d.tx = Math.round((d.x - d.grabX - box.left) / z);
            d.ty = Math.round((d.y - d.grabY - box.top) / z);
        } else {
            // Still in the flow: from the untransformed box, which moves when anything
            // around it scrolls.
            var r = d.item.getBoundingClientRect();
            d.tx = Math.round((d.x - d.grabX - (r.left - d.tx * z)) / z);
            d.ty = Math.round((d.y - d.grabY - (r.top - d.ty * z)) / z);
        }
        d.item.style.setProperty('--drag-x', d.tx + 'px');
        d.item.style.setProperty('--drag-y', d.ty + 'px');

        var zone = zoneAt(d.x, d.y);
        var valid = zone && stateOf(zone) === 'valid';
        if (d.cells) {
            // The cell under the corner of the box the reader holds, not under the pointer.
            var left = d.x - d.grabX, top = d.y - d.grabY;
            var cell = valid ? indexOfCell(ui._.panels.cellAt(d.cells, d.detail.item,
                { left: left, top: top, right: left + d.width })) : d.index;
            if (zone !== d.zone || cell !== d.index) target(zone, cell);
            return;
        }
        var index = valid ? indexAt(zone, d.x, d.y) : 0;
        if (zone !== d.zone || index !== d.index || !d.edge) target(zone, index, d.y);
    }

    function tick(now) {
        if (!drag || drag.mode !== 'pointer') return;
        if (!drag.item.isConnected && !(drag.into && drag.from.isConnected)) { finish(false); return; }
        now = typeof now === 'number' ? now : performance.now();
        // Scrolling is a speed, not a step: it follows the time a frame took.
        var frames = drag.last ? Math.min(LONGEST, Math.max(0, (now - drag.last) / FRAME)) : 1;
        drag.last = now;
        update();
        autoScroll(drag.x, drag.y, frames);
        drag.frame = requestAnimationFrame(tick);
    }

    function clearPress() {
        if (!press) return;
        clearTimeout(press.timer);
        press = null;
    }

    document.addEventListener('pointerdown', function (e) {
        // A press is a new gesture: a click armed by the last drag is not for it.
        swallowUntil = 0;
        if (drag || press || !e.isPrimary) return;
        if (e.pointerType === 'mouse' && e.button !== 0) return;

        var item = liftable(e.target);
        if (!item) return;

        var onHandle = !!handleOf(item);
        press = { item: item, id: e.pointerId, x: e.clientX, y: e.clientY, touch: e.pointerType === 'touch', handle: onHandle, timer: 0 };

        if (press.touch && !onHandle) {
            // A finger has to hold still first; anything sooner is the page scrolling.
            press.timer = setTimeout(function () {
                if (!press) return;
                var p = press;
                press = null;
                begin(p.item, 'pointer', p.x, p.y, p.id);
            }, ui._.hold);
            return;
        }

        // Stops the press starting a text selection, and a touch on a handle starting
        // a scroll. A link or a button the item may be dragged by keeps its press.
        var control = e.target.closest(CONTROL);
        if (onHandle || !control || control === item || !item.contains(control)) e.preventDefault();
    });

    document.addEventListener('pointermove', function (e) {
        if (drag && drag.mode === 'pointer') {
            // Only the pointer that lifted the item carries it.
            if (e.pointerId !== drag.id) return;
            drag.x = e.clientX;
            drag.y = e.clientY;
            return;
        }
        if (!press || e.pointerId !== press.id) return;

        var moved = Math.max(Math.abs(e.clientX - press.x), Math.abs(e.clientY - press.y));
        if (press.touch && !press.handle) {
            if (moved > TOUCH_SLOP) clearPress();
            return;
        }
        if (moved <= SLOP) return;

        var p = press;
        press = null;
        if (begin(p.item, 'pointer', p.x, p.y, p.id)) {
            drag.x = e.clientX;
            drag.y = e.clientY;
        }
    });

    function release(e, commit) {
        if (press && e.pointerId === press.id) clearPress();
        if (cancelledPointer === e.pointerId) {
            cancelledPointer = null;
            swallowUntil = e.pointerType === 'touch' ? 0 : e.timeStamp + 500;
        }
        if (!drag || drag.mode !== 'pointer' || e.pointerId !== drag.id) return;
        // Where the pointer let go, not where the last frame saw it.
        if (commit) {
            drag.x = e.clientX;
            drag.y = e.clientY;
            update();
        }
        // A touch drag ends with no click to swallow, so nothing is armed for one.
        swallowUntil = e.pointerType === 'touch' ? 0 : e.timeStamp + 500;
        finish(commit);
    }

    document.addEventListener('pointerup', function (e) { release(e, true); });
    document.addEventListener('pointercancel', function (e) { release(e, false); });

    // A drag that has begun owns the finger: without this the first move after the hold
    // starts a scroll, and the browser cancels the pointer to do it. The listener cannot be
    // passive, or the browser ignores preventDefault, and it sits on each zone rather than
    // on the document so a page with no drag zone has no blocking touch listener. A lifted
    // item is still inside its zone, so its touches reach it there. Zones are found before
    // any gesture starts: a listener added during one is not honoured by every engine.
    var guarded = new WeakSet();

    function blockScroll(e) {
        if (drag && drag.mode === 'pointer') e.preventDefault();
    }

    function guard(root) {
        var found = root.matches && root.matches('[data-drag-zone]') ? [root] : [];
        if (root.querySelectorAll) found = found.concat(Array.from(root.querySelectorAll('[data-drag-zone]')));
        found.forEach(function (zone) {
            if (guarded.has(zone)) return;
            guarded.add(zone);
            zone.addEventListener('touchmove', blockScroll, { passive: false });
        });
    }

    guard(document);
    new MutationObserver(function (records) {
        records.forEach(function (r) {
            Array.from(r.addedNodes).forEach(function (n) { if (n.nodeType === 1) guard(n); });
        });
    }).observe(document, { childList: true, subtree: true });

    document.addEventListener('contextmenu', function (e) {
        if (press || (drag && drag.mode === 'pointer')) e.preventDefault();
    });

    // The browser's own drag of a link or a picture would cancel the pointer and take over.
    document.addEventListener('dragstart', function (e) {
        if (press || (drag && drag.mode === 'pointer')) e.preventDefault();
    });

    document.addEventListener('click', function (e) {
        if (!swallowUntil || e.timeStamp > swallowUntil) return;
        swallowUntil = 0;
        e.preventDefault();
        e.stopPropagation();
    }, true);

    document.addEventListener('selectstart', function (e) {
        if (drag || press) e.preventDefault();
    });

    /* ── Keyboard ────────────────────────────────────────────────────────────── */

    /* The zones a keyboard drag may move between, in document order. */
    function reachable() {
        if (drag.into) return places();
        return drag.zones.filter(function (z) { return stateOf(z) === 'valid'; });
    }

    function columns(zone) {
        var items = itemsOf(zone);
        if (!items.length) return 1;
        var top = items[0].getBoundingClientRect().top;
        var n = 0;
        while (n < items.length && Math.abs(items[n].getBoundingClientRect().top - top) < 2) n++;
        return Math.max(1, n);
    }

    /* The nearest slot that takes the item in the arrow's direction on screen: along the
       same row for left and right, the same column for up and down. On screen rather than
       in the document, because a week's slots run down each day in turn. */
    function slotToward(zone, key) {
        // From where the item lies, when nothing is marked yet.
        var r = boxOf(drag.into && zone === drag.from ? drag.item : zone);
        var cx = r.left + r.width / 2, cy = r.top + r.height / 2;
        var across = key === 'ArrowLeft' || key === 'ArrowRight';
        var sign = key === 'ArrowLeft' || key === 'ArrowUp' ? -1 : 1;
        var best = null, bestDistance = Infinity;
        var aside = null, asideDistance = Infinity;
        reachable().forEach(function (z) {
            if (z === zone || !isSlot(z)) return;
            var c = boxOf(z);
            var inLine = across ? c.top < r.bottom - 1 && c.bottom > r.top + 1 : c.left < r.right - 1 && c.right > r.left + 1;
            var dx = c.left + c.width / 2 - cx, dy = c.top + c.height / 2 - cy;
            var distance = (across ? dx : dy) * sign;
            // A folder beside the list is reached from a row that is not on its line as well.
            if (!inLine && drag.into && distance > 1 && Math.hypot(dx, dy) < asideDistance) { aside = z; asideDistance = Math.hypot(dx, dy); }
            if (!inLine) return;
            if (distance > 1 && distance < bestDistance) { best = z; bestDistance = distance; }
        });
        return best || aside;
    }

    /* A tree item's own row, without the branch under it. */
    function boxOf(el) {
        var row = el.getAttribute('role') === 'treeitem' ? ui._.tree.rowOf(el) : null;
        return (row || el).getBoundingClientRect();
    }

    function move(key) {
        var zone = drag.zone && stateOf(drag.zone) === 'valid' ? drag.zone : drag.from;
        if (drag.cells) {
            // A cell across, or the next row where the panel lands somewhere else.
            var cell = ui._.panels.stepFrom(drag.cells, drag.detail.item, key);
            if (!cell) return;
            target(drag.from, indexOfCell(cell));
            drag.item.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            announce('move');
            return;
        }
        if (isSlot(zone)) {
            var next = /^Arrow/.test(key) ? slotToward(zone, key) : null;
            if (drag.into) {
                var branch = zone !== drag.from && closedBranch(zone);
                if (branch && key === (rtl(branch) ? 'ArrowLeft' : 'ArrowRight')) { openBranch(branch); return; }
                if (!/^Arrow/.test(key)) {
                    var all = reachable(), now = all.indexOf(zone);
                    if (now === -1) now = all.filter(function (z) {
                        return !!(z.compareDocumentPosition(drag.item) & Node.DOCUMENT_POSITION_FOLLOWING);
                    }).length - (key === 'PageUp' ? 0 : 1);
                    next = all[key === 'Home' ? 0 : key === 'End' ? all.length - 1 : now + (key === 'PageUp' ? -1 : 1)];
                }
            }
            if (!next) return;
            target(next, 0);
            next.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            announce('move');
            return;
        }
        var max = others(zone).length;
        var axis = axisOf(zone);
        var flip = rtl(zone);
        var back = flip ? 'ArrowRight' : 'ArrowLeft';
        var fwd = flip ? 'ArrowLeft' : 'ArrowRight';
        var index = drag.index;
        var step = 0;      // along the list
        var hop = 0;       // to another zone

        if (key === 'Home') index = 0;
        else if (key === 'End') index = max;
        else if (key === 'PageUp') hop = -1;
        else if (key === 'PageDown') hop = 1;
        else if (axis === 'y') {
            if (key === 'ArrowUp') step = -1;
            else if (key === 'ArrowDown') step = 1;
            else if (key === back) hop = -1;
            else if (key === fwd) hop = 1;
        } else if (axis === 'x') {
            if (key === back) step = -1;
            else if (key === fwd) step = 1;
            else if (key === 'ArrowUp') hop = -1;
            else if (key === 'ArrowDown') hop = 1;
        } else {
            if (key === back) step = -1;
            else if (key === fwd) step = 1;
            else if (key === 'ArrowUp') step = -columns(zone);
            else if (key === 'ArrowDown') step = columns(zone);
        }

        if (hop) {
            var zones = reachable();
            var at = zones.indexOf(zone);
            // From a zone the item cannot land in — the one it was picked up from, when that
            // takes nothing back — the nearest zone before or after it in the document.
            if (at === -1) {
                var before = zones.filter(function (z) {
                    return !!(z.compareDocumentPosition(zone) & Node.DOCUMENT_POSITION_FOLLOWING);
                }).length;
                at = hop < 0 ? before : before - 1;
            }
            var next = zones[at + hop];
            if (!next) return;
            zone = next;
            index = Math.min(index, others(zone).length);
        } else {
            index = Math.max(0, Math.min(max, index + step));
        }

        target(zone, index);
        var shown = drag.edge || zone;
        shown.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        announce('move');
    }

    function keyTarget(el) {
        if (!(el instanceof Element)) return null;
        var item = el.closest('[data-drag-item]');
        if (!item || !zoneOf(item) || disabled(item) || disabled(zoneOf(item)) || resting(zoneOf(item))) return null;
        return el === keyOwner(item) ? item : null;
    }

    /* A key pressed on an item that stays where it is says so, in the live region's
       `data-drag-locked`: `{item}` is the item. Without the sentence nothing happens, as
       for the pointer. */
    function sayLocked(e) {
        var item = e.target instanceof Element ? e.target.closest('[data-drag-item]') : null;
        if (!item || e.target !== keyOwner(item) || !disabled(item)) return;
        if (ui._.say(liveFor(item), 'data-drag-locked', { item: itemName(item) })) e.preventDefault();
    }

    var MOVES = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageUp', 'PageDown'];

    document.addEventListener('keydown', function (e) {
        // Alt, Ctrl and Meta with an arrow are the browser's and the system's, not a move.
        if (drag && drag.mode === 'keyboard') {
            if (e.altKey || e.ctrlKey || e.metaKey) return;
            if (e.key === 'Escape') { e.preventDefault(); finish(false); }
            else if (e.key === ' ' || e.key === 'Enter') {
                e.preventDefault();
                swallowKeyup = e.key === ' ';
                finish(true);
            }
            else if (MOVES.indexOf(e.key) !== -1) { e.preventDefault(); move(e.key); }
            return;
        }
        if (drag) {
            if (e.key === 'Escape') {
                e.preventDefault();
                cancelledPointer = drag.id;
                finish(false);
            }
            return;
        }

        // A key another part has already used — a keyboard grid's Enter, moving into the
        // cell's sort button — is not a pick-up.
        if ((e.key !== ' ' && e.key !== 'Enter') || e.repeat || e.altKey || e.ctrlKey || e.metaKey || e.defaultPrevented) return;
        var item = keyTarget(e.target);
        if (!item) { sayLocked(e); return; }
        // A handle is a button, and Space or Enter would click it as well.
        e.preventDefault();
        swallowKeyup = e.key === ' ';
        begin(item, 'keyboard', 0, 0);
    });

    document.addEventListener('keyup', function (e) {
        if (!swallowKeyup || e.key !== ' ') return;
        swallowKeyup = false;
        e.preventDefault();
    }, true);

    // Leaving the item — Tab, a click elsewhere — puts it back.
    document.addEventListener('focusout', function (e) {
        if (!drag || drag.mode !== 'keyboard') return;
        var owner = keyOwner(drag.item);
        if (e.target === owner && !owner.contains(e.relatedTarget)) finish(false);
    });

    ui.drag = {
        // Puts back the item being dragged, if any, and sends sedna-dragend. An app calls
        // this before tearing a zone down mid-drag.
        cancel: function () { finish(false); },
        // The id of the item being dragged, or null.
        active: function () { return drag ? drag.detail.item : null; },
        // Moves an item the way a drop would, for a control the app writes where dragging
        // is not the only way to reorder: `item` is the element or its data-drag-item,
        // `to` the zone element or its data-drag-zone (the item's own when omitted), and
        // `index` where it goes in `to` once it has left its zone, as in sedna-drop; omitted,
        // the end. The same sedna-dragstart, sedna-drop and sedna-dragend are sent, with
        // keyboard false, and the app moves the item as it does for a drag. False when
        // nothing moved: the item or zone refuses, a handler cancelled it, or it is
        // already there; a refused move says nothing aloud, and a landed one is announced
        // as a drop is.
        //
        // An item given by its data-drag-item is the first with that id INSIDE `to` when a
        // zone is given and holds one, else the first in the document: ids that repeat in
        // different zones are told apart by the zone, or by passing the element itself.
        //
        // A slot zone (a calendar's day or hour) takes the item whole: `index` is ignored. A
        // panel grid takes `index` as the cell the panel goes to, counted in reading order
        // along the grid's columns (row * columns + column); omitted, where the panel is.
        move: function (item, to, index) {
            if (drag) return false;
            var zone = null;
            if (typeof to === 'string') {
                var zones = document.querySelectorAll('[data-drag-zone]');
                for (var j = 0; j < zones.length && !zone; j++) if (zones[j].getAttribute('data-drag-zone') === to) zone = zones[j];
            } else if (to) zone = to;
            var el = item;
            if (typeof item === 'string') {
                var all = document.querySelectorAll('[data-drag-item]');
                var inside = null, first = null;
                for (var i = 0; i < all.length; i++) {
                    if (all[i].getAttribute('data-drag-item') !== item) continue;
                    if (!first) first = all[i];
                    if (!inside && zone instanceof Element && zone.contains(all[i])) inside = all[i];
                }
                el = inside || first;
            }
            var from = el instanceof Element ? zoneOf(el) : null;
            if (!from || disabled(el) || disabled(from) || resting(from)) return false;
            if (!zone) zone = from;
            if (!isZone(zone)) return false;
            if (isCells(from) && zone !== from) return false;

            scripted = true;
            try {
                if (!begin(el, 'keyboard', 0, 0)) return false;
                if (stateOf(zone) !== 'valid') { finish(false); return false; }
                var at;
                if (isSlot(zone)) at = 0;
                else if (drag.cells) at = index === undefined || index === null ? drag.start : Math.max(0, Math.round(Number(index)) || 0);
                else {
                    var n = others(zone).length;
                    at = index === undefined || index === null ? n : Math.max(0, Math.min(n, Math.round(Number(index)) || 0));
                }
                target(zone, at);
                return finish(true);
            } finally { scripted = false; }
        }
    };

})(window.sednaUi);

/* ── 26-dropzone.js ──────────────────────────────────────────────── */
/* ── Dropzone, delegated ─────────────────────────────────────────────────────
   Opt-in wiring for .dropzone, because there is no CSS pseudo-class for "something
   is being dragged over me" and it is the same fifteen lines in every app:

     <label class="dropzone" data-dropzone>
       <i class="ri-upload-cloud-2-line"></i>
       <span>Drop files here, or click to choose</span>
       <input type="file" multiple hidden />
     </label>

   Two things here are easy to get wrong, so they are done once.

   First, `dragleave` fires when the pointer moves onto a CHILD of the zone, so an
   "add on enter, remove on leave" pair flickers and then sticks in the wrong state as
   soon as the zone has an icon and a label inside it. The fix is a depth counter, held
   on the element so two zones on a page cannot confuse each other.

   Second, `dragover` MUST have its default prevented or the browser refuses the
   drop and then navigates to the dropped file — losing the page, which is a
   spectacular failure for a form.

   On drop the files are put into the zone's own <input type="file"> and a bubbling
   `change` event is dispatched, so the app's existing handler — including Blazor's
   InputFile — sees a dropped file exactly as it sees a chosen one, and there is
   nothing extra to bind. Nothing here calls into .NET.

   A disabled input takes nothing, as when a file is dropped on it directly, and its zone does
   not light up; nor does a zone for a drag with no files in it. `accept` is not checked, which
   is the browser's own rule for a drop: the app gets the file and says why it refuses it.

   Delegated from document, so a zone rendered by a later render works unwired.

   ── Folders, and where a file landed ──
   The browser hands a folder over as one file of no bytes that cannot be read, so it is never delivered
   as one. With `data-dropzone-folders` on the zone the files in it, at any depth, are delivered in
   its place; without, it is left out. Before the `change`, on the zone, bubbling:

     sedna-dropzone   { target, paths, folders, taken }

   `paths` has the path of every file delivered, in the order of `input.files`, "week-38/labels.pdf" for
   one that came in a folder; `folders` the names of the folders dropped, and `taken` is false when they
   were left out, which is the app's to say. Then no `change` follows when nothing else was dropped.

   `target` is where in the page it landed: an element with `data-dropzone-target="week-38"`, a folder's
   row or a branch of a tree, names a place inside the page's own target. The one under the pointer
   carries `data-dropzone-over`, the event is sent on it, and `target` is its value, or null. Write the
   overlay as `.dropzone--frame` then, which leaves the page in sight.

   ── The whole page as the target ──
   `data-dropzone="page"` marks the app's own overlay, written once in the page:

     <div class="dropzone dropzone--page" data-dropzone="page" data-dropzone-input="attach" aria-hidden="true">
       <i class="ri-upload-cloud-2-line"></i>
       <span>Drop to attach to the order</span>
     </div>

   While files are dragged over the window the overlay carries `.dropzone--over`, which
   is what shows it; leaving the window, a drop, the end of the drag or Escape takes it
   away. Only a drag carrying files counts, so a row dragged inside the page never shows
   it. A drop anywhere is delivered as a zone delivers one — to the input whose id
   `data-dropzone-input` names, else the overlay's own `input[type=file]` — except a
   drop on an ordinary zone, which keeps its own. The overlay takes no pointer, so the
   zones under it keep their highlight. The first one in the document is the target.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var DEPTH = '_drDropDepth';
    var OVER = 'dropzone--over';

    function zoneOf(target) {
        return target instanceof Element ? target.closest('.dropzone[data-dropzone]:not([data-dropzone="page"])') : null;
    }

    // The page's own target, and whether a drag carries files at all.
    function pageZone() { return document.querySelector('[data-dropzone="page"]'); }

    function carriesFiles(e) {
        var types = e.dataTransfer && e.dataTransfer.types;
        if (!types) return false;
        for (var i = 0; i < types.length; i++) if (types[i] === 'Files') return true;
        return false;
    }

    // Whether a drag could end in this input. A zone with none is the app's to handle.
    function takes(input) { return !input || !input.matches(':disabled'); }

    var pageDepth = 0;

    function setPage(on) {
        var page = pageZone();
        if (!on) { pageDepth = 0; setPlace(null); }
        if (page) page.classList.toggle(OVER, on);
    }

    // Files into an input, and the `change` the app already listens for.
    function deliver(input, list) {
        if (!input || !takes(input) || !list || !list.length) return;
        // Assigning a FileList is only possible through DataTransfer, so the list is rebuilt.
        var transfer = new DataTransfer();
        var many = input.multiple ? list.length : Math.min(1, list.length);
        for (var i = 0; i < many; i++) transfer.items.add(list[i]);
        input.files = transfer.files;

        // Bubbling, so a delegated handler and Blazor's InputFile both see it. The
        // app's change handler is the one place that knows what a file means here.
        input.dispatchEvent(new Event('change', { bubbles: true }));
    }

    function pageInput(page) {
        var id = page.getAttribute('data-dropzone-input');
        var named = id ? document.getElementById(id) : null;
        return named && named.matches('input[type="file"]') ? named : page.querySelector('input[type="file"]');
    }

    /* What was dropped: its files with their paths, and the folders among it. The entries are
       only there while the event is, so they are asked for at once; a folder is read after. */
    function dropped(transfer, folders) {
        var files = Array.from(transfer.files), paths = files.map(function (f) { return f.name; }), names = [];
        var entries = Array.from(transfer.items || []).filter(function (i) { return i.kind === 'file'; })
            .map(function (i) { return i.webkitGetAsEntry ? i.webkitGetAsEntry() : null; });
        if (!entries.some(function (e) { return e && e.isDirectory; }))
            return { now: true, files: files, paths: paths, folders: names };

        // One entry per file, in the same order.
        var parts = entries.map(function (entry, i) {
            if (!entry || !entry.isDirectory) return Promise.resolve(files[i] ? [{ file: files[i], path: files[i].name }] : []);
            names.push(entry.name);
            return folders ? read(entry, '') : Promise.resolve([]);
        });
        return {
            folders: names,
            then: function (done) {
                Promise.all(parts).then(function (lists) {
                    var all = [].concat.apply([], lists);
                    done(all.map(function (x) { return x.file; }), all.map(function (x) { return x.path; }));
                });
            }
        };
    }

    /* Every file under an entry. What the browser refuses to read is left out. */
    function read(entry, under) {
        var path = under + entry.name;
        if (entry.isFile) return new Promise(function (resolve) {
            entry.file(function (f) { resolve([{ file: f, path: path }]); }, function () { resolve([]); });
        });
        var reader = entry.createReader(), found = [];
        return new Promise(function (resolve) {
            // A hundred at a time, until it hands over none.
            (function more() {
                reader.readEntries(function (batch) {
                    if (batch.length) { found = found.concat(Array.from(batch)); more(); }
                    else resolve(found);
                }, function () { resolve(found); });
            })();
        }).then(function (list) {
            return Promise.all(list.map(function (e) { return read(e, path + '/'); }));
        }).then(function (lists) { return [].concat.apply([], lists); });
    }

    /* Says what was dropped, on the zone or the place in the page, and hands the files over. */
    function take(zone, place, input, transfer) {
        if (!transfer || (input && !takes(input))) return;
        var folders = zone.hasAttribute('data-dropzone-folders');
        var what = dropped(transfer, folders);
        function done(files, paths) {
            if (input && !input.multiple) { files = files.slice(0, 1); paths = paths.slice(0, 1); }
            (place && place.isConnected ? place : zone).dispatchEvent(new CustomEvent('sedna-dropzone', {
                bubbles: true, composed: true,
                detail: {
                    target: place ? place.getAttribute('data-dropzone-target') : null,
                    paths: paths, folders: what.folders, taken: folders || !what.folders.length
                }
            }));
            deliver(input, files);
        }
        if (what.now) done(what.files, what.paths);
        else what.then(done);
    }

    /* The place in the page under the pointer. */
    var place = null;
    function setPlace(el) {
        if (el === place) return;
        if (place) place.removeAttribute('data-dropzone-over');
        place = el;
        if (el) el.setAttribute('data-dropzone-over', '');
    }
    function placeOf(target) { return target instanceof Element ? target.closest('[data-dropzone-target]') : null; }

    function zoneInput(zone) { return zone.querySelector('input[type="file"]'); }

    // Cancelled whether the files are wanted or not: otherwise the browser opens the file,
    // replacing the page. `none` is the refusal the reader sees, and no drop follows it.
    function over(e, input) {
        e.preventDefault();
        if (e.dataTransfer) e.dataTransfer.dropEffect = takes(input) ? 'copy' : 'none';
    }

    function setOver(zone, on) {
        zone.classList.toggle(OVER, on);
        if (!on) zone[DEPTH] = 0;
    }

    ui.dropzone = {
        // Clears the highlight on every zone. An app calls this if it tears a zone
        // down mid-drag, when no dragleave or drop will ever arrive.
        reset: function () {
            var zones = document.querySelectorAll('.dropzone.' + OVER);
            for (var i = 0; i < zones.length; i++) setOver(zones[i], false);
            pageDepth = 0;
            setPlace(null);
        }
    };

    document.addEventListener('dragenter', function (e) {
        var zone = zoneOf(e.target);
        if (!zone || !carriesFiles(e)) return;
        e.preventDefault();
        if (!takes(zoneInput(zone))) return;
        zone[DEPTH] = (zone[DEPTH] || 0) + 1;
        zone.classList.add(OVER);
    });

    document.addEventListener('dragover', function (e) {
        var zone = zoneOf(e.target);
        if (zone && carriesFiles(e)) over(e, zoneInput(zone));
    });

    document.addEventListener('dragleave', function (e) {
        var zone = zoneOf(e.target);
        if (!zone || !carriesFiles(e)) return;
        zone[DEPTH] = (zone[DEPTH] || 1) - 1;
        if (zone[DEPTH] <= 0) setOver(zone, false);
    });

    document.addEventListener('drop', function (e) {
        var zone = zoneOf(e.target);
        if (!zone || !carriesFiles(e)) return;
        e.preventDefault();
        setOver(zone, false);
        take(zone, null, zoneInput(zone), e.dataTransfer);
    });

    /* ── The page ─────────────────────────────────────────────────────────────
       The same depth count, held for the document: entering a child fires before
       leaving its parent, so the count stays above zero while the pointer is anywhere
       in the window and reaches zero when it leaves or the drag is called off. */
    document.addEventListener('dragenter', function (e) {
        var page = pageZone();
        if (!page || !carriesFiles(e)) return;
        e.preventDefault();
        if (!takes(pageInput(page))) return;
        pageDepth++;
        setPage(true);
    });

    document.addEventListener('dragover', function (e) {
        var page = pageZone();
        if (!page || !carriesFiles(e)) return;
        if (zoneOf(e.target)) { setPlace(null); return; }
        var input = pageInput(page);
        over(e, input);
        if (takes(input)) { setPage(true); setPlace(placeOf(e.target)); }
    });

    document.addEventListener('dragleave', function (e) {
        if (!pageZone() || !carriesFiles(e)) return;
        pageDepth--;
        if (pageDepth <= 0) setPage(false);
    });

    document.addEventListener('drop', function (e) {
        var page = pageZone();
        if (!page || !carriesFiles(e)) return;
        var at = placeOf(e.target);
        setPage(false);
        if (zoneOf(e.target)) return;    // an ordinary zone took it
        e.preventDefault();
        take(page, at, pageInput(page), e.dataTransfer);
    });

    document.addEventListener('dragend', function () { if (pageDepth) setPage(false); });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || ui._.composing(e)) return;
        var page = pageZone();
        if (page && page.classList.contains(OVER)) setPage(false);
    });

})(window.sednaUi);

/* ── 26-move.js ──────────────────────────────────────────────── */
/* ── Moving a dialog by its header ───────────────────────────────────────────
   A window the reader puts out of the way: `data-movable` on a `dialog.modal`, floating or not.

     <dialog class="modal modal--sm modal--floating" data-modeless data-movable id="late">
       <div class="modal-header">
         <button type="button" data-move-handle aria-label="Move this window" class="…">…</button>
         …
       </div>

   A press on `.modal-header`, except on a control in it, drags the dialog. `data-move-handle` is a
   button the app writes in the header for the reader who has no pointer: the arrow keys move the
   dialog a step, Shift four steps, and Home puts it back; dragging it works too. Escape during a
   drag puts the dialog back where the drag began and closes nothing.

   Two properties on the dialog say where it is, `--move-x` and `--move-y`, in the dialog's own pixels
   from where the stylesheet puts it, and nothing else is written. It keeps them when it closes, so it opens where
   the reader left it. The header never leaves the window: its full height stays inside, and enough
   of its width to take hold of, checked again when the dialog opens and when the window resizes.

   NOT ONLY BY DRAGGING. `sednaUi.move.by(dialog, x, y)` moves one by pixels within the same bounds
   and `sednaUi.move.reset(dialog)` puts it back, for a button the app writes. `dialog` is the
   element or its id; both say whether it moved.

   SEVERAL AT ONCE. Each open `.modal--floating` carries `--float-index`, the lowest number no other
   open one has, and the stylesheet offsets it by that many steps.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var STEP = 16, KEEP = 48;
    var CONTROL = 'a[href], button, input, select, textarea, summary, label, [contenteditable]:not([contenteditable="false"]), [tabindex]';

    function dialogOf(ref) {
        var d = ui._.el(ref);
        return d && d.matches('dialog.modal[data-movable]') ? d : null;
    }

    function at(d) {
        return {
            x: parseFloat(d.style.getPropertyValue('--move-x')) || 0,
            y: parseFloat(d.style.getPropertyValue('--move-y')) || 0
        };
    }

    // Moves `d` to `x`, `y`, or as near as keeps its header in the window. False when it stays put.
    function place(d, x, y) {
        var was = at(d), head = (d.querySelector('.modal-header') || d).getBoundingClientRect();
        if (d.open && head.width) {
            // The header is measured as it is drawn, which under a CSS zoom is not the dialog's own pixels.
            var root = document.documentElement, keep = Math.min(KEEP, head.width), z = ui._.zoomOf(d);
            var dx = Math.max(keep - head.right, Math.min(root.clientWidth - keep - head.left, (x - was.x) * z));
            var dy = Math.max(-head.top, Math.min(root.clientHeight - head.bottom, (y - was.y) * z));
            x = was.x + dx / z;
            y = was.y + dy / z;
        }
        x = Math.round(x);
        y = Math.round(y);
        if (x === was.x && y === was.y) return false;
        d.style.setProperty('--move-x', x + 'px');
        d.style.setProperty('--move-y', y + 'px');
        return true;
    }

    function reset(d) {
        var was = at(d);
        d.style.removeProperty('--move-x');
        d.style.removeProperty('--move-y');
        return was.x !== 0 || was.y !== 0;
    }

    ui.move = {
        by: function (ref, x, y) {
            var d = dialogOf(ref);
            if (!d) return false;
            var was = at(d);
            return place(d, was.x + (Number(x) || 0), was.y + (Number(y) || 0));
        },
        reset: function (ref) {
            var d = dialogOf(ref);
            return d ? reset(d) : false;
        }
    };

    /* ── The pointer ──────────────────────────────────────────────────────── */

    var drag = null;

    document.addEventListener('pointerdown', function (e) {
        // Control and a click is a Mac's secondary click.
        if (drag || e.button !== 0 || e.ctrlKey || e.defaultPrevented || !(e.target instanceof Element)) return;
        var head = e.target.closest('.modal-header');
        var d = head ? dialogOf(head.closest('dialog')) : null;
        if (!d || !d.open) return;
        if (!e.target.closest('[data-move-handle]')) {
            var control = e.target.closest(CONTROL);
            if (control && head.contains(control)) return;
        }
        var from = at(d);
        drag = { d: d, id: e.pointerId, x: e.clientX, y: e.clientY, from: from, zoom: ui._.zoomOf(d) };
        try { head.setPointerCapture(e.pointerId); } catch (err) { /* the pointer has gone already */ }
    });

    document.addEventListener('pointermove', function (e) {
        if (!drag || e.pointerId !== drag.id) return;
        if (!drag.d.isConnected) { drag = null; return; }
        place(drag.d, drag.from.x + (e.clientX - drag.x) / drag.zoom, drag.from.y + (e.clientY - drag.y) / drag.zoom);
    });

    function end(e) { if (drag && e.pointerId === drag.id) drag = null; }
    document.addEventListener('pointerup', end);
    document.addEventListener('pointercancel', end);

    /* ── The keyboard ─────────────────────────────────────────────────────── */

    // Capture, so a drag's Escape is taken before the dialog's own.
    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || !drag || ui._.composing(e)) return;
        e.preventDefault();
        e.stopPropagation();
        var was = drag;
        drag = null;
        place(was.d, was.from.x, was.from.y);
    }, true);

    var KEYS = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey || !(e.target instanceof Element) || ui._.composing(e)) return;
        if (!e.target.closest('[data-move-handle]')) return;
        var d = dialogOf(e.target.closest('dialog'));
        if (!d) return;
        if (e.key === 'Home') {
            e.preventDefault();
            reset(d);
            return;
        }
        var way = KEYS[e.key];
        if (!way) return;
        e.preventDefault();
        var step = e.shiftKey ? 4 * STEP : STEP, was = at(d);
        place(d, was.x + way[0] * step, was.y + way[1] * step);
    });

    /* ── Opening, and the window changing size ────────────────────────────── */

    function index(d) {
        var taken = Object.create(null), others = document.querySelectorAll('dialog.modal--floating[open]');
        for (var i = 0; i < others.length; i++) {
            if (others[i] !== d) taken[others[i].style.getPropertyValue('--float-index') || '0'] = true;
        }
        var n = 0;
        while (taken[n]) n++;
        if (n) d.style.setProperty('--float-index', String(n));
        else d.style.removeProperty('--float-index');
    }

    function settle(d) {
        if (!dialogOf(d)) return;
        var now = at(d);
        place(d, now.x, now.y);
    }

    function opened(d) {
        if (d.tagName !== 'DIALOG') return;
        if (!d.open) {
            // Closed under the pointer, by a timer or a render: opened again, it is not still held.
            if (drag && drag.d === d) drag = null;
            return;
        }
        if (d.matches('.modal--floating')) index(d);
        settle(d);
    }

    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) opened(records[i].target);
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['open'], subtree: true });

    // One the server rendered open never had its attribute change.
    function openedAlready() {
        document.querySelectorAll('dialog.modal[data-movable][open], dialog.modal--floating[open]').forEach(opened);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', openedAlready);
    else openedAlready();

    window.addEventListener('resize', function () {
        document.querySelectorAll('dialog.modal[data-movable][open]').forEach(settle);
    });

})(window.sednaUi);

/* ── 26-panels.js ──────────────────────────────────────────────── */
/* ── A panel grid the reader arranges ───────────────────────────────────────
   Panels placed on cells, each by its own x, y, width and height, that the reader drags
   to another place and resizes from an edge — a dashboard laid out by the person who
   reads it. The markup and the arrangement are the app's:

     <div class="panel-grid" data-drag-zone="dashboard" data-drag-axis="cells" data-arrange
          aria-label="Dashboard">
       <section class="card card--resizable" data-drag-item="orders" data-drag-label="Open orders"
                style="--panel-x: 0; --panel-y: 0; --panel-w: 8; --panel-h: 4">
         … a [data-drag-handle] in its head …
         <div class="card-resize card-resize--inline" data-resize="--panel-w" role="separator"
              aria-orientation="vertical" aria-valuemin="3" aria-valuenow="8" tabindex="0" …></div>
         <div class="card-resize" data-resize="--panel-h" role="separator"
              aria-orientation="horizontal" aria-valuemin="2" aria-valuenow="4" tabindex="0" …></div>
         <div class="card-resize card-resize--corner" data-resize="--panel-w --panel-h" aria-hidden="true"></div>
       </section>
     </div>

   The grid is a drag zone with `data-drag-axis="cells"`, so 26-drag.js picks a panel up,
   by the pointer and by the keyboard, and 26-resize.js takes its handles. This part is
   what both hand the cells to: where a panel would land, what that does to the rest, and
   the preview of it. `data-arrange` on the grid is the arrange mode; without it — and while
   the grid is too narrow and stacks its panels — nothing lifts and no handle resizes.

   ONE ARRANGEMENT. `sednaUi.panels.arrange(panels, columns, moved)` is the only layout
   there is: the preview while a panel is dragged or resized, the `panels` the events
   carry, and a stored arrangement an app checks are all its result. A panel in the way of
   the moved one goes down below it, and then every panel floats up until it rests on the
   top or on a panel above it, so nothing overlaps and nothing hangs over a gap. The moved
   panel wins its place against a panel at the same row, unless it moved down. The result
   is in reading order — by row, then by column — which is the order the app renders it
   in, so the tab order follows the screen. `SednaPanels.Arrange` is the same function in C#.

   NOTHING IS MOVED. The app writes `--panel-x`, `--panel-y`, `--panel-w` and `--panel-h`,
   and this never writes them. A preview is `--panel-preview-*` beside them on each panel,
   which the stylesheet reads first, and `--panel-drop-*` on the grid for the cell a carried
   panel would land on. After a drop or a resize the preview is held — so nothing jumps
   back while the app stores the arrangement — until the app renders a panel's style, adds
   or removes a panel, or three seconds pass; then it is cleared and the app's own values
   are all that is left. An app that keeps the arrangement shows it from then on; one that
   ignores the event shows what it had.

     sedna-drop     on the grid    as for any zone, plus { x, y, panels }: the cell the
                                   panel landed on and every panel's { id, x, y, w, h }
     sedna-resize   on the panel   { property, value, key, panels }: the property a handle
                                   names, its new value in cells, the panel's id
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    /* ── The arrangement ──────────────────────────────────────────────────────
       Pure: data in, new data out, nothing read from the page. */

    function whole(value, fallback) {
        var n = Math.round(Number(value));
        return isFinite(n) ? n : fallback;
    }

    /* A panel inside the grid: at least a cell, no wider than the grid, not past its end. */
    function fit(p, columns) {
        var w = Math.min(columns, Math.max(1, whole(p.w, 1)));
        return {
            id: String(p.id),
            x: Math.min(columns - w, Math.max(0, whole(p.x, 0))),
            y: Math.max(0, whole(p.y, 0)),
            w: w,
            h: Math.max(1, whole(p.h, 1))
        };
    }

    /* The first placed panel that `p` would overlap with its top at `y`. */
    function blocker(p, y, placed) {
        for (var i = 0; i < placed.length; i++) {
            var q = placed[i];
            if (p.x < q.x + q.w && q.x < p.x + p.w && y < q.y + q.h && q.y < y + p.h) return q;
        }
        return null;
    }

    function arrange(panels, columns, moved) {
        var cols = Math.max(1, whole(columns, 1));
        var list = [], seen = Object.create(null);
        (panels || []).forEach(function (p) {
            if (!p || seen[p.id]) return;
            seen[p.id] = true;
            list.push(fit(p, cols));
        });

        var mover = null, down = false;
        if (moved) {
            var at = -1;
            for (var i = 0; i < list.length; i++) if (list[i].id === String(moved.id)) at = i;
            var was = at === -1 ? null : list[at];
            mover = fit({
                id: moved.id,
                x: moved.x === undefined ? (was ? was.x : 0) : moved.x,
                y: moved.y === undefined ? (was ? was.y : 0) : moved.y,
                w: moved.w === undefined ? (was ? was.w : 1) : moved.w,
                h: moved.h === undefined ? (was ? was.h : 1) : moved.h
            }, cols);
            down = !!was && mover.y > was.y;
            if (at === -1) list.push(mover); else list[at] = mover;
        }

        // The order panels settle in: by row, then column. The moved one goes before a
        // panel on its row — it takes that place — unless it was moving down, when it
        // goes after, or a panel could never be put below its neighbour.
        var order = list.slice().sort(function (a, b) {
            if (a.y !== b.y) return a.y - b.y;
            if (a === mover || b === mover) return (a === mover) === down ? 1 : -1;
            return a.x - b.x;
        });

        var placed = [];
        order.forEach(function (p) {
            var y = p.y, hit;
            // Down below anything already in the way…
            while ((hit = blocker(p, y, placed))) y = hit.y + hit.h;
            // …then up until it rests on the top or on a panel.
            while (y > 0 && !blocker(p, y - 1, placed)) y--;
            p.y = y;
            placed.push(p);
        });

        return placed.slice().sort(function (a, b) { return a.y - b.y || a.x - b.x; });
    }

    function find(panels, id) {
        for (var i = 0; i < panels.length; i++) if (panels[i].id === id) return panels[i];
        return null;
    }

    function same(a, b) {
        if (a.length !== b.length) return false;
        for (var i = 0; i < a.length; i++) {
            var q = find(b, a[i].id);
            if (!q || q.x !== a[i].x || q.y !== a[i].y || q.w !== a[i].w || q.h !== a[i].h) return false;
        }
        return true;
    }

    /* ── The grid on the page ─────────────────────────────────────────────── */

    var AXES = ['x', 'y', 'w', 'h'];
    var HOLD = 3000;          // ms a preview waits for the app to render the arrangement
    var held = [];            // grids whose preview waits for the app

    function isGrid(el) {
        return !!el && el.nodeType === 1 && el.hasAttribute('data-drag-zone')
            && el.getAttribute('data-drag-axis') === 'cells';
    }

    /* The grid's panels: its children carrying data-drag-item, looking through any
       `.panel-grid-contents` wrapper in between (26-drag.js). */
    function panelsOf(grid) {
        return ui._.zoneChildren(grid).filter(function (el) {
            return el.hasAttribute('data-drag-item');
        });
    }

    /* The grid an element sits in as a panel or a wrapper, or null. */
    function gridAbove(el) {
        var p = el && el.parentElement;
        while (p && p.classList.contains('panel-grid-contents')) p = p.parentElement;
        return isGrid(p) ? p : null;
    }

    /* Too narrow, the stylesheet stacks the panels in reading order, and says so. */
    function stacked(grid) {
        var first = panelsOf(grid)[0];
        return !!first && getComputedStyle(first).getPropertyValue('--panel-stacked').trim() === '1';
    }

    /* Panels are ordinary content: not in arrange mode, or stacked. */
    function resting(grid) { return !grid.hasAttribute('data-arrange') || stacked(grid); }

    /* The app's arrangement, from the properties it wrote. */
    function read(grid) {
        return panelsOf(grid).map(function (el) {
            var cs = getComputedStyle(el), p = { id: el.getAttribute('data-drag-item') };
            AXES.forEach(function (a) { p[a] = whole(parseFloat(cs.getPropertyValue('--panel-' + a)), a === 'w' || a === 'h' ? 1 : 0); });
            return p;
        });
    }

    function px(value) { var n = parseFloat(value); return isFinite(n) ? n : 0; }

    /* The grid's `.panel-grid-band`, when it is drawn — the stylesheet gives it the first
       row then (43-content-grids.css) — or null. */
    function bandOf(grid) {
        if (getComputedStyle(grid).getPropertyValue('--panel-row-offset').trim() !== '1') return null;
        for (var i = 0; i < grid.children.length; i++) {
            var el = grid.children[i];
            if (el.classList.contains('panel-grid-band') && el.getClientRects().length) return el;
        }
        return null;
    }

    /* The cells as they are drawn: the column count, a column's and a row's pitch, and
       where the first cell starts — from the inline-end edge in a right-to-left grid. */
    function geometry(grid) {
        var cs = getComputedStyle(grid), r = grid.getBoundingClientRect();
        // In the viewport's pixels, as the pointer and the boxes are: a computed length is the
        // grid's own, which a CSS zoom draws larger.
        var z = ui._.zoomOf(grid);
        var drawn = function (value) { return px(value) * z; };
        var cols = Math.max(1, whole(parseFloat(cs.getPropertyValue('--panel-cols')), 24));
        var gapY = drawn(cs.rowGap);
        var left = r.left + drawn(cs.borderLeftWidth) + drawn(cs.paddingLeft);
        var right = r.right - drawn(cs.borderRightWidth) - drawn(cs.paddingRight);
        var top = r.top + drawn(cs.borderTopWidth) + drawn(cs.paddingTop);
        /* A band above the panels takes the first row, and the cells start below it. */
        var band = bandOf(grid);
        if (band) top = band.getBoundingClientRect().bottom + gapY;
        /* The column gap is capped at a share of the width, so its computed value can be a
           percentage the browser leaves unresolved. The drawn tracks are always in pixels:
           the gap is what is left of the width between them. */
        var tracks = cs.gridTemplateColumns.split(' ').map(parseFloat).filter(isFinite).map(function (n) { return n * z; });
        var col, gapX;
        if (cols > 1 && tracks.length === cols) {
            col = tracks[0];
            gapX = Math.max(0, (right - left - tracks.reduce(function (a, b) { return a + b; }, 0)) / (cols - 1));
        } else {
            gapX = drawn(cs.columnGap);
            col = (right - left - gapX * (cols - 1)) / cols;
        }
        var row = drawn(cs.gridAutoRows) || 48 * z;
        return {
            cols: cols, col: col, row: row, gapX: gapX, gapY: gapY,
            pitchX: col + gapX, pitchY: row + gapY,
            left: left, right: right, top: top, rtl: cs.direction === 'rtl'
        };
    }

    /* Writes a result as the preview: every panel's place, and the cell `mark` names on
       the grid for the panel being carried. */
    function show(grid, result, mark) {
        panelsOf(grid).forEach(function (el) {
            var p = find(result, el.getAttribute('data-drag-item'));
            if (!p) return;
            AXES.forEach(function (a) { el.style.setProperty('--panel-preview-' + a, String(p[a])); });
        });
        if (mark) AXES.forEach(function (a) { grid.style.setProperty('--panel-drop-' + a, String(mark[a])); });
    }

    /* Clears a session's preview, leaving the markup as the app wrote it. */
    function clear(s) {
        var i = held.indexOf(s);
        if (i !== -1) {
            held.splice(i, 1);
            clearTimeout(s.timer);
            if (s.observer) s.observer.disconnect();
        }
        panelsOf(s.grid).forEach(function (el) {
            AXES.forEach(function (a) { el.style.removeProperty('--panel-preview-' + a); });
        });
        AXES.forEach(function (a) { s.grid.style.removeProperty('--panel-drop-' + a); });
        if (!s.hadStyle && !s.grid.getAttribute('style')) s.grid.removeAttribute('style');
    }

    /* Keeps the preview until the app renders: a panel's style written, or a panel added or
       removed. Started before the events go out, so a handler that renders at once is seen. */
    function hold(s) {
        var grid = s.grid;
        s.observer = new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var r = records[i];
                if (r.type === 'childList'
                        ? r.target === grid || gridAbove(r.target) === grid && r.target.classList.contains('panel-grid-contents')
                        : gridAbove(r.target) === grid) {
                    clear(s);
                    return;
                }
            }
        });
        s.observer.observe(grid, { childList: true, subtree: true, attributes: true, attributeFilter: ['style'] });
        s.timer = setTimeout(function () { clear(s); }, HOLD);
        held.push(s);
    }

    /* Starts a drag or a resize on `grid`, from the arrangement it shows: the one still held
       for the app when there is one — a second key pressed before the app has rendered the
       first builds on it — else the app's own. */
    function begin(grid) {
        var before = null;
        held.slice().forEach(function (h) {
            if (h.grid !== grid) return;
            before = h.result;
            clear(h);
        });
        var g = geometry(grid);
        var s = {
            grid: grid, geo: g, cols: g.cols, hadStyle: grid.hasAttribute('style'),
            start: arrange(before || read(grid), g.cols), result: null, observer: null, timer: 0
        };
        if (before) show(grid, s.start, null);
        return s;
    }

    /* Whether the arrangement previewed differs from the one the session started from. */
    function changed(s) { return !!s.result && !same(s.result, s.start); }

    /* Ends a session: the preview is held for the app when it is kept, and cleared when it
       is not. Returns the arrangement to report, or null. */
    function end(s, keep) {
        keep = keep && changed(s);
        if (keep) hold(s); else clear(s);
        return keep ? copy(s.result) : null;
    }

    function copy(panels) {
        return panels.map(function (p) { return { id: p.id, x: p.x, y: p.y, w: p.w, h: p.h }; });
    }

    /* ── Dragging: what 26-drag.js asks ──────────────────────────────────── */

    /* Moves `id` to `cell` — { x, y } — and previews what that does. */
    function moveTo(s, id, cell) {
        var was = find(s.start, id);
        s.result = arrange(s.start, s.cols, { id: id, x: cell.x, y: cell.y, w: was.w, h: was.h });
        s.cell = cell;
        var now = find(s.result, id);
        show(s.grid, s.result, now);
        return now;
    }

    /* The cell panel `id` would land on with its box at viewport `left`, `top` and `right`:
       the cell nearest its starting corner — the top right one in a right-to-left grid —
       kept on the grid. Measured afresh, so a grid that scrolled under the box still fits. */
    function cellAt(s, id, box) {
        var g = s.geo = geometry(s.grid);
        var dx = g.rtl ? g.right - box.right : box.left - g.left;
        var w = find(s.start, id).w;
        return {
            x: Math.max(0, Math.min(s.cols - w, Math.round(dx / g.pitchX))),
            y: Math.max(0, Math.round((box.top - g.top) / g.pitchY))
        };
    }

    /* An arrow from the keyboard: across by one column — mirrored right to left — or up and
       down to the next row where the panel would land somewhere else, so a press always
       does something when anything can. Null when nothing can. */
    function stepFrom(s, id, key) {
        var now = find(s.result || s.start, id);
        var across = { ArrowLeft: -1, ArrowRight: 1 }[key];
        if (across) {
            if (s.geo.rtl) across = -across;
            var x = Math.max(0, Math.min(s.cols - now.w, now.x + across));
            return x === now.x ? null : { x: x, y: now.y };
        }
        var by = { ArrowUp: -1, ArrowDown: 1 }[key];
        if (!by) return null;
        var bottom = 0;
        s.start.forEach(function (p) { bottom = Math.max(bottom, p.y + p.h); });
        var was = find(s.start, id);
        for (var y = now.y + by; y >= 0 && y <= bottom; y += by) {
            var p = find(arrange(s.start, s.cols, { id: id, x: now.x, y: y, w: was.w, h: was.h }), id);
            if (p.y !== now.y) return { x: now.x, y: y };
        }
        return null;
    }

    /* ── Resizing: what 26-resize.js asks ────────────────────────────────── */

    /* The grid a resized element is a panel of, when it is arranged. */
    function gridOfPanel(el) {
        var grid = gridAbove(el);
        return grid && el.hasAttribute('data-drag-item') ? grid : null;
    }

    /* "16:9", "16/9" or "1.78" as width over height, or null. */
    function ratioOf(el) {
        var raw = el.getAttribute('data-panel-ratio');
        if (!raw) return null;
        var parts = raw.split(/[:/]/);
        var r = parts.length === 2 ? parseFloat(parts[0]) / parseFloat(parts[1]) : parseFloat(raw);
        return isFinite(r) && r > 0 ? r : null;
    }

    /* A panel's size in cells for the size wanted: bounded by `limits` — { w: [min, max],
       h: [min, max] } — and, for a panel with `data-panel-ratio`, the height its width
       gives, to the nearest row. `lead` says which way the ratio is read: from the width
       ('w') or from the height ('h'). */
    function sized(s, panel, w, h, limits, lead) {
        var g = s.geo, ratio = ratioOf(panel);
        function clampW(v) { return Math.max(limits.w[0], Math.min(limits.w[1], v)); }
        function clampH(v) { return Math.max(limits.h[0], Math.min(limits.h[1], v)); }
        w = clampW(w);
        h = clampH(h);
        if (!ratio) return { w: w, h: h };
        function hFor(cw) { return Math.max(1, Math.round((cw * g.col + (cw - 1) * g.gapX) / ratio / g.pitchY + g.gapY / g.pitchY)); }
        function wFor(ch) { return Math.max(1, Math.round((ch * g.row + (ch - 1) * g.gapY) * ratio / g.pitchX + g.gapX / g.pitchX)); }
        // From the lead axis to the other; and back, only where a bound stopped the other.
        if (lead === 'h') {
            var wide = wFor(h);
            w = clampW(wide);
            if (w !== wide) h = clampH(hFor(w));
        } else {
            var tall = hFor(w);
            h = clampH(tall);
            if (h !== tall) w = clampW(wFor(h));
        }
        return { w: w, h: h };
    }

    /* Resizes `panel` to `size` and previews it. */
    function resizeTo(s, panel, size) {
        var id = panel.getAttribute('data-drag-item');
        var was = find(s.start, id);
        s.result = arrange(s.start, s.cols, { id: id, x: was.x, y: was.y, w: size.w, h: size.h });
        show(s.grid, s.result, null);
        return find(s.result, id);
    }

    ui.panels = {
        // The arrangement `panels` — [{ id, x, y, w, h }] in cells — settles into on a grid
        // `columns` wide, with `moved` ({ id, and any of x, y, w, h }) put where it asks
        // first. New objects, in reading order.
        arrange: function (panels, columns, moved) { return copy(arrange(panels, columns, moved)); }
    };

    ui._.panels = {
        isGrid: isGrid, resting: resting, gridOfPanel: gridOfPanel,
        begin: begin, changed: changed, end: end, find: find,
        moveTo: moveTo, cellAt: cellAt, stepFrom: stepFrom,
        sized: sized, resizeTo: resizeTo
    };

})(window.sednaUi);

/* ── 26-resize.js ──────────────────────────────────────────────── */
/* ── Resizing by a handle ────────────────────────────────────────────────────
   A card the reader makes taller, an aside the reader makes wider: the app writes the
   handle, and the script moves one custom property the CSS already reads.

     <div class="card card--resizable" id="w1">
       …
       <div class="card-resize" data-resize="--card-height" role="separator"
            aria-orientation="horizontal" aria-label="Resize Open orders" tabindex="0"></div>
     </div>

   `data-resize` names the property, written on the handle's parent — or on the element
   `data-resize-on` names by id. The size measured is that element's own, or that of the
   child `data-resize-measure` selects within it (a split's aside). `aria-orientation`
   says which way it moves: horizontal resizes the block size, vertical the inline size.
   A drag snaps to `data-resize-step` pixels (8 unless set); `aria-valuemin` and
   `aria-valuemax` bound it. The arrow keys move the handle a step, Shift four steps,
   and Home or a double-click puts the size back to what the CSS gives it.

   The app writes the handle's starting `aria-valuenow` — a separator that takes the focus
   needs one — and the script keeps it current. Nothing else is written: `aria-valuenow`
   on the handle, and the property on the element. A bubbling `sedna-resize` on that element, with `property` and `value` in
   pixels (null once reset), says where it ended, so an app can keep it.

   A TABLE COLUMN. A `.col-resize` grip in a header cell of a `.table--fixed` is a handle
   on `--col-width`, written on that cell. `data-resize-key` names the column, and
   `sedna-resize` carries it as `key`, so an app keeps a width per column. Without
   `aria-valuemin` and `aria-valuemax`, the bounds are the handle's `--resize-min` and
   `--resize-max` — lengths, which a grip takes from its column's `--col-min` and
   `--col-max`. In a keyboard grid the grip is one of the cell's controls and keeps the
   arrows along its axis and Home; the rest of the keys are the grid's. On a cell that
   holds a grip, Alt+Shift with an arrow moves it a step, and Alt+Shift+Home resets it,
   without leaving the cell.

   FOLDING. `data-resize-fold="<px>"` lets the reader put a thing away by dragging it
   small: a drag that ends with the pointer below that size, or an arrow key towards
   smaller when the size is already at its minimum, folds instead of resizing. The size
   goes back to what it was before, so unfolding returns to the reader's height, and
   `sedna-resize` says `folded: true` with that size as `value`; the app folds — a card
   takes `.card--folded` — the way a drop moves nothing and the app moves the item. While
   a drag is below the threshold the handle carries `data-resize-folding`, for the app to
   show what letting go will do.

   A CORNER. `data-resize` naming two properties — the inline size, then the block size,
   `data-resize="--card-width --card-height"` — is a handle for both at once: the corner
   between a card's side and bottom handles. It is for the pointer; the keyboard has the
   two edges, so a corner is `aria-hidden="true"` and takes no focus. Each axis takes its
   bounds and step from the handle on the same element that writes that property alone,
   and keeps that handle's `aria-valuenow` current; with none, the corner's own. It sends
   one `sedna-resize` for each property it changed, and folds nothing.

   Escape while a pointer drags puts the size back to what it was at the press and sends
   nothing. After Home or a double-click, which take the app's size away, the handle's
   `aria-valuenow` is the size the target is drawn at.

   NOT ONLY BY DRAGGING. `sednaUi.resize.step(handle, n)` grows the handle's target by `n`
   steps of `data-resize-step` — shrinks it for a negative `n` — within the bounds, and sends
   the `sedna-resize` a drag that ended there does, for a button the app writes where
   dragging is not the only way to resize. Only the pointer that pressed moves a resize.

   A PANEL. A handle on a panel of a panel grid — `--panel-w`, `--panel-h`, or the two —
   counts in cells, and 26-panels.js arranges the grid around the new size: the property
   is the app's and is not written, the preview is, and `sedna-resize` carries `value` in
   cells, `key` as the panel's id and `panels`, the whole arrangement. `aria-valuemin` and
   `aria-valuemax` are in cells too, and `aria-valuenow` is the app's to render with the
   arrangement, as the panel's own properties are. `data-panel-ratio="16:9"` on the panel keeps its
   shape, to the nearest row. Outside the grid's arrange mode the handles do nothing, and
   Home resets nothing: a panel has no size of its own to go back to.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    /* The properties a handle names: one for an edge, two for a corner. */
    function properties(handle) {
        return (handle.getAttribute('data-resize') || '').trim().split(/\s+/).filter(Boolean);
    }

    function parts(handle) {
        var on = handle.getAttribute('data-resize-on');
        var target = on ? document.getElementById(on) : handle.parentElement;
        if (!target) return null;
        var sel = handle.getAttribute('data-resize-measure');
        var measured = sel ? target.querySelector(sel) : target;
        if (!measured) return null;
        var block = handle.getAttribute('aria-orientation') !== 'vertical';
        return {
            target: target, measured: measured, block: block,
            property: properties(handle)[0], key: handle.getAttribute('data-resize-key'),
            step: stepOf(handle)
        };
    }

    /* The handle on the same element as `handle` that writes `property` alone: the edge
       beside a corner, whose bounds, step and value the corner shares. */
    function edgeOf(handle, target, property) {
        var found = Array.from(target.querySelectorAll('[data-resize]'));
        if (target.id) {
            found = found.concat(Array.from(document.querySelectorAll('[data-resize-on]')).filter(function (h) {
                return h.getAttribute('data-resize-on') === target.id;
            }));
        }
        for (var i = 0; i < found.length; i++) {
            var h = found[i], props = properties(h);
            if (h === handle || props.length !== 1 || props[0] !== property) continue;
            var q = parts(h);
            if (q && q.target === target) return h;
        }
        return null;
    }

    /* What a press on `handle` resizes, one axis each: `handle` is where the axis takes its
       bounds and step from, `aria` whether it keeps that handle's value. An edge is one
       axis; a corner is two, the inline size first. */
    function axes(handle) {
        var p = parts(handle);
        if (!p) return null;
        var props = properties(handle);
        if (props.length < 2) return [{ handle: handle, p: p, aria: true }];
        return props.slice(0, 2).map(function (property, i) {
            var edge = edgeOf(handle, p.target, property);
            var q = edge ? parts(edge) : null;
            return {
                handle: edge || handle, aria: !!edge,
                p: { target: p.target, measured: q ? q.measured : p.measured, block: i === 1, property: property, key: p.key }
            };
        });
    }

    /* In the target's own pixels, as the property is written: under a CSS zoom the box is
       drawn larger than that. */
    function size(p) {
        var r = p.measured.getBoundingClientRect();
        return (p.block ? r.height : r.width) / ui._.zoomOf(p.target);
    }

    /* +1 when the handle moving down or right on screen grows the measured box: the box
       sits above or to the left of it. Measured on screen, so a right-to-left page needs
       nothing of its own here. */
    function sign(handle, p) {
        var m = p.measured.getBoundingClientRect(), h = handle.getBoundingClientRect();
        if (p.block) return (m.top + m.height / 2) <= (h.top + h.height / 2) ? 1 : -1;
        var before = (m.left + m.width / 2) <= (h.left + h.width / 2);
        return before ? 1 : -1;
    }

    /* `aria-valuemin` and `aria-valuemax`, else the handle's `--resize-min` and
       `--resize-max`: registered lengths, so the browser has already resolved a rem or a
       percentage to pixels, and `none` where nothing set one. */
    /* A length an app wrote in a data attribute of the handle: pixels, or `rem` — the root's own font
       size, so a size that holds text, an hour of a calendar, is the same number of lines at any text
       size. An `aria-value*` is a number and never has a unit. */
    function lengthOf(text) {
        var s = String(text === null || text === undefined ? '' : text).trim();
        var n = parseFloat(s);
        return /rem$/.test(s) ? n * (parseFloat(getComputedStyle(document.documentElement).fontSize) || 16) : n;
    }

    function bounds(handle) {
        // ARIA values are numbers, in pixels here: a bound in rem goes in `--resize-min` or `--resize-max`.
        var min = parseFloat(handle.getAttribute('aria-valuemin'));
        var max = parseFloat(handle.getAttribute('aria-valuemax'));
        if (isNaN(min) || isNaN(max)) {
            var cs = getComputedStyle(handle);
            if (isNaN(min)) min = parseFloat(cs.getPropertyValue('--resize-min'));
            if (isNaN(max)) max = parseFloat(cs.getPropertyValue('--resize-max'));
        }
        return { min: isNaN(min) ? 48 : min, max: isNaN(max) ? Infinity : max };
    }

    function stepOf(handle) {
        var s = lengthOf(handle.getAttribute('data-resize-step'));
        return isNaN(s) || s <= 0 ? 8 : s;
    }

    function apply(a, value) {
        var b = bounds(a.handle), step = stepOf(a.handle);
        value = Math.min(b.max, Math.max(b.min, Math.round(value / step) * step));
        a.p.target.style.setProperty(a.p.property, value + 'px');
        if (a.aria) a.handle.setAttribute('aria-valuenow', String(value));
        return value;
    }

    function done(p, value, folded, panels) {
        var event = new CustomEvent('sedna-resize', {
            bubbles: true,
            detail: { property: p.property, value: value, folded: !!folded, key: p.key, step: p.step === undefined ? null : p.step }
        });
        // A panel grid's resize carries the arrangement as well.
        if (panels) event.detail.panels = panels;
        p.target.dispatchEvent(event);
    }

    function foldAt(handle) {
        var f = lengthOf(handle.getAttribute('data-resize-fold'));
        return isNaN(f) ? null : f;
    }

    /* A focusable separator says its value always, so one with no size of its own says the
       size it is drawn at. */
    function sayDrawn(handle) {
        var p = parts(handle);
        if (p) handle.setAttribute('aria-valuenow', String(Math.round(size(p))));
    }

    /* Puts the property and the handle's value back to what they were before. */
    function restore(handle, p, before, now) {
        if (before) p.target.style.setProperty(p.property, before);
        else p.target.style.removeProperty(p.property);
        if (now === null) sayDrawn(handle);
        else handle.setAttribute('aria-valuenow', now);
    }

    /* The same, said: `value` is what the property held, in pixels, or null when it held nothing. */
    function fold(handle, p, before, now) {
        restore(handle, p, before, now);
        var value = parseFloat(before);
        done(p, isNaN(value) ? null : value, true);
    }

    /* The panel grid `target` is an arranged panel of, or null. */
    function panelGrid(target) { return ui._.panels ? ui._.panels.gridOfPanel(target) : null; }

    function reset(handle) {
        var p = parts(handle);
        if (!p || panelGrid(p.target)) return;
        properties(handle).forEach(function (property, i) {
            p.target.style.removeProperty(property);
            var edge = i === 0 && properties(handle).length === 1 ? handle : edgeOf(handle, p.target, property);
            if (edge) sayDrawn(edge);
            done({ target: p.target, property: property, key: p.key }, null);
        });
    }

    ui.resize = {
        reset: function (target) { var handle = ui._.el(target); if (handle) reset(handle); },
        // Grows the handle's target by `n` steps of its data-resize-step — cells on a panel
        // grid — or shrinks it for a negative `n`, within its bounds, and sends the same
        // sedna-resize a drag that ended there does. A button an app writes calls this
        // where dragging is not the only way to resize. False when nothing could move.
        step: function (target, n) { return grow(ui._.el(target), Number(n)); }
    };

    /* ── A size in pixels ─────────────────────────────────────────────────── */

    function sizeSession(handle, list, x0, y0) {
        var single = list.length === 1, a0 = list[0];
        var threshold = single ? foldAt(handle) : null, folding = false;
        var before = a0.p.target.style.getPropertyValue(a0.p.property), now = handle.getAttribute('aria-valuenow');
        list.forEach(function (a) {
            a.start = a.value = size(a.p);
            a.dir = sign(handle, a.p);
            a.zoom = ui._.zoomOf(a.p.target);
            a.before = a.p.target.style.getPropertyValue(a.p.property);
            a.now = a.handle.getAttribute('aria-valuenow');
        });
        return {
            // Back to the size at the press, as if the handle had not been moved.
            cancel: function () {
                handle.removeAttribute('data-resize-folding');
                list.forEach(function (a) {
                    if (a.aria) { restore(a.handle, a.p, a.before, a.now); return; }
                    if (a.before) a.p.target.style.setProperty(a.p.property, a.before);
                    else a.p.target.style.removeProperty(a.p.property);
                });
            },
            move: function (ev) {
                list.forEach(function (a) {
                    var wanted = a.start + ((a.p.block ? ev.clientY - y0 : ev.clientX - x0) / a.zoom * a.dir);
                    if (single) {
                        folding = threshold !== null && wanted < threshold;
                        if (folding) handle.setAttribute('data-resize-folding', '');
                        else handle.removeAttribute('data-resize-folding');
                    }
                    a.value = apply(a, wanted);
                });
            },
            end: function (released) {
                handle.removeAttribute('data-resize-folding');
                // A cancelled drag below the threshold folds nothing: the size goes back, unsaid.
                if (folding && released) fold(handle, a0.p, before, now);
                else if (folding) restore(handle, a0.p, before, now);
                else list.forEach(function (a) { if (a.value !== a.start) done(a.p, a.value); });
            }
        };
    }

    /* ── A size in cells, on a panel grid ─────────────────────────────────── */

    function dimOf(property) { return property === '--panel-h' ? 'h' : 'w'; }

    /* Each axis's bounds, in cells, from the edge handle that writes it — `aria-valuemin`
       and `aria-valuemax` — and no wider than the grid from where the panel stands. */
    function panelLimits(handle, target, cols, was) {
        var limits = {};
        ['w', 'h'].forEach(function (dim) {
            var property = '--panel-' + dim, props = properties(handle);
            var edge = props.length === 1 && props[0] === property ? handle : edgeOf(handle, target, property);
            var min = edge ? parseFloat(edge.getAttribute('aria-valuemin')) : NaN;
            var max = edge ? parseFloat(edge.getAttribute('aria-valuemax')) : NaN;
            var widest = dim === 'w' ? cols - was.x : Infinity;
            limits[dim] = [isNaN(min) ? 1 : Math.max(1, Math.round(min)), Math.min(widest, isNaN(max) ? Infinity : Math.round(max))];
        });
        return limits;
    }

    /* Previews `target` at `want` cells — { w, h }. The edges' `aria-valuenow` is the app's
       to render with the arrangement, like the panel's own properties. */
    function panelPreview(s, target, want, limits, lead) {
        var P = ui._.panels;
        return P.resizeTo(s, target, P.sized(s, target, want.w, want.h, limits, lead));
    }

    /* Ends a panel's resize: one sedna-resize for each size that changed, carrying the
       arrangement the app stores. False when none did. */
    function panelDone(s, target, was, keep) {
        var arranged = ui._.panels.end(s, keep), sent = false;
        if (!arranged) return false;
        var id = target.getAttribute('data-drag-item');
        var now = ui._.panels.find(arranged, id);
        ['w', 'h'].forEach(function (dim) {
            if (now[dim] === was[dim]) return;
            sent = true;
            done({ target: target, property: '--panel-' + dim, key: id }, now[dim], false, arranged);
        });
        return sent;
    }

    function panelSession(handle, list, grid, x0, y0) {
        var P = ui._.panels, target = list[0].p.target, s = P.begin(grid);
        var was = P.find(s.start, target.getAttribute('data-drag-item'));
        var limits = panelLimits(handle, target, s.cols, was);
        list.forEach(function (a) {
            a.dim = dimOf(a.p.property);
            a.dir = sign(handle, { block: a.dim === 'h', measured: target });
        });
        return {
            move: function (ev) {
                var want = { w: was.w, h: was.h }, lead = list[0].dim, most = -1;
                list.forEach(function (a) {
                    var moved = (a.dim === 'h' ? ev.clientY - y0 : ev.clientX - x0) * a.dir;
                    var cells = moved / (a.dim === 'h' ? s.geo.pitchY : s.geo.pitchX);
                    want[a.dim] = was[a.dim] + Math.round(cells);
                    if (Math.abs(cells) > most) { most = Math.abs(cells); lead = a.dim; }
                });
                panelPreview(s, target, want, limits, lead);
            },
            cancel: function () { panelDone(s, target, was, false); },
            end: function (released) { panelDone(s, target, was, released); }
        };
    }

    /* A panel's edge grown by `cells` — negative to shrink — and the arrangement at once. */
    function panelGrow(handle, p, grid, cells) {
        var props = properties(handle);
        if (props.length !== 1) return false;
        var P = ui._.panels, s = P.begin(grid);
        var was = P.find(s.start, p.target.getAttribute('data-drag-item'));
        var dim = dimOf(props[0]);
        var want = { w: was.w, h: was.h };
        want[dim] += cells;
        panelPreview(s, p.target, want, panelLimits(handle, p.target, s.cols, was), dim);
        return panelDone(s, p.target, was, true);
    }

    /* ── Input ────────────────────────────────────────────────────────────── */

    document.addEventListener('pointerdown', function (e) {
        if (e.button !== 0 || !e.isPrimary) return;
        var handle = e.target instanceof Element ? e.target.closest('[data-resize]') : null;
        if (!handle) return;
        var list = axes(handle);
        if (!list) return;
        var grid = panelGrid(list[0].p.target);
        // Outside the arrange mode a panel is ordinary content.
        if (grid && ui._.panels.resting(grid)) return;
        e.preventDefault();
        try { handle.setPointerCapture(e.pointerId); } catch (err) { /* already released */ }
        handle.setAttribute('data-resizing', '');
        var session = grid
            ? panelSession(handle, list, grid, e.clientX, e.clientY)
            : sizeSession(handle, list, e.clientX, e.clientY);

        // Only the pointer that pressed moves or ends the resize. Heard on the document: a
        // handle a render replaces takes the capture and its own listeners with it, and the
        // resize ends there, saying the size it reached.
        function move(ev) {
            if (ev.pointerId !== e.pointerId) return;
            if (handle.isConnected) session.move(ev); else up(ev);
        }
        function off() {
            document.removeEventListener('pointermove', move, true);
            document.removeEventListener('pointerup', up, true);
            document.removeEventListener('pointercancel', up, true);
            document.removeEventListener('keydown', escape, true);
            handle.removeAttribute('data-resizing');
        }
        function up(ev) {
            if (ev.pointerId !== e.pointerId) return;
            off();
            session.end(ev.type === 'pointerup');
        }
        // Taken: the dialog or the panel the handle is in stays open.
        function escape(ev) {
            if (ev.key !== 'Escape' || ui._.composing(ev)) return;
            ev.preventDefault();
            ev.stopPropagation();
            off();
            try { handle.releasePointerCapture(e.pointerId); } catch (err) { /* already gone */ }
            session.cancel();
        }
        document.addEventListener('keydown', escape, true);
        document.addEventListener('pointermove', move, true);
        document.addEventListener('pointerup', up, true);
        document.addEventListener('pointercancel', up, true);
    });

    document.addEventListener('dblclick', function (e) {
        var handle = e.target instanceof Element ? e.target.closest('[data-resize]') : null;
        if (handle) reset(handle);
    });

    /* +1 or -1 for an arrow along the handle's axis — the way it moves the handle on
       screen, as a drag would — or 0 for any other key. */
    function arrow(handle, key) {
        var block = handle.getAttribute('aria-orientation') !== 'vertical';
        var forward = block ? { ArrowDown: 1, ArrowUp: -1 } : { ArrowRight: 1, ArrowLeft: -1 };
        return forward[key] || 0;
    }

    /* The handle grown by `n` steps — negative to shrink — and the same events as a drag
       that ended there. A panel grows by `n` cells. False when nothing moved: the handle
       cannot, or the size is at its bound already, which sends no event. */
    function grow(handle, n) {
        if (!(handle instanceof Element) || !handle.hasAttribute('data-resize')) return false;
        var p = parts(handle);
        if (!p || !isFinite(n) || !n) return false;
        var grid = panelGrid(p.target);
        if (grid) return !ui._.panels.resting(grid) && panelGrow(handle, p, grid, Math.round(n));
        var a = { handle: handle, p: p, aria: true };
        var current = size(p), wanted = current + stepOf(handle) * n;
        var before = p.target.style.getPropertyValue(p.property), now = handle.getAttribute('aria-valuenow');
        // Already as small as it goes, and asked for less: put it away.
        if (foldAt(handle) !== null && wanted < current && current <= bounds(handle).min + 0.5) {
            fold(handle, p, before, now);
            return true;
        }
        var value = apply(a, wanted);
        if (Math.abs(value - current) < 0.5) { restore(handle, p, before, now); return false; }
        done(p, value);
        return true;
    }

    /* One key on a handle: Home resets it, an arrow along its axis moves it `steps` steps.
       False for any other key, and for a handle at rest; a key at the bound is still the handle's. */
    function press(handle, key, steps) {
        var p = parts(handle);
        if (!p) return false;
        if (!panelGrid(p.target) && key === 'Home') { reset(handle); return true; }
        var by = arrow(handle, key);
        if (!by) return false;
        var grid = panelGrid(p.target);
        if (grid && (ui._.panels.resting(grid) || properties(handle).length !== 1)) return false;
        grow(handle, by * sign(handle, p) * steps);
        return true;
    }

    /* The grip that belongs to `el` itself — a header cell's own — not one further in. */
    function ownGrip(el) {
        for (var c = el.firstElementChild; c; c = c.nextElementSibling) {
            if (c.hasAttribute('data-resize')) return c;
        }
        return null;
    }

    document.addEventListener('keydown', function (e) {
        var el = e.target instanceof Element ? e.target : null;
        if (!el || e.ctrlKey || e.metaKey) return;
        if (el.hasAttribute('data-resize')) {
            if (e.altKey) return;
            if (press(el, e.key, e.shiftKey ? 4 : 1)) e.preventDefault();
            return;
        }
        // Alt+Shift on the cell a grip sits in: the column resizes and the focus stays.
        if (!e.altKey || !e.shiftKey) return;
        var grip = ownGrip(el);
        if (grip && press(grip, e.key, 1)) e.preventDefault();
    });

    /* In a keyboard grid the grip is one of its cell's controls, and the grid moves on from
       a control with the arrows. Its own axis and Home are the grip's; the grid keeps the
       rest — the other axis, Escape back to the cell. */
    if (ui._.grid) {
        ui._.grid.keys.push(function (e, grid, cell) {
            var el = e.target;
            if (el === cell || !el.hasAttribute('data-resize') || e.altKey || e.ctrlKey || e.metaKey) return false;
            return e.key === 'Home' || arrow(el, e.key) !== 0;
        });
    }

})(window.sednaUi);

/* ── 27-output.js ──────────────────────────────────────────────── */
/* ── Output pane and chat thread, follow-tail ─────────────────────────────────
   Opt-in wiring for .output, so a pane that is being appended to stays on the newest
   line — and for a chat's thread, the other scroller whose newest thing is at its end:

     <ul class="output" data-follow>…</ul>
     <div class="chat" role="log" data-follow>…</div>

   Here both are "the pane". Text that grows inside a line or a message counts as much as
   a new one, which is how an answer streams in.

   Following is a mode, not an action. The pane sticks to the bottom while the reader
   is at the bottom, releases the moment they scroll up to read something, and
   re-attaches when they scroll back down. Without the release, reading anything in a
   live stream is impossible; without the re-attach, it never resumes and the reader
   has to reload.

   "At the bottom" is measured with a tolerance, because scrollHeight, clientHeight and
   scrollTop are fractional on a scaled display and an exact comparison is false as
   often as it is true.

   A MutationObserver rather than a call the app makes after each append: the app is
   Blazor, and the lines arrive from a render rather than from code that could call
   anything. One observer per pane, created the first time the pane is seen.

   The app owns whether a pane follows at all: `data-follow` is the switch, so a Pause
   button is the app rendering the pane without it, and rendering it again jumps to the
   newest line. The script owns only where the reader has scrolled, and says so twice:

     data-follow-paused   on the pane while the reader has scrolled away from the
                          newest line — .output-jump and .chat-jump read it, so a "jump
                          to latest" button appears with no app code at all
     sedna-follow         an event on the pane when that changes, bubbling, with
                          `detail.following` — for an app that counts the lines the
                          reader has not seen yet

   Two more things hold the pane still, because both mean the reader is busy with a
   line: opening a row's <details> releases following when the row grew past the
   bottom, and an open menu in the pane keeps new lines from scrolling it out from
   under the pointer.

   The pane is kept at its end when its own size changes too, as a composer under it grows
   with its text, and when a picture in it arrives: neither changes what is in it.

   `data-follow-resume` on a button scrolls its pane back down and follows again. The
   pane is the one `aria-controls` names, or the `.output` in the button's
   `.output-panel`, or the `.chat` in its `.chat-pane` or `.chat-flyover`. The button goes
   as it is pressed, so focus that was on it moves to the pane, where the pane takes any.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var STATE = '_sednaFollow';
    var TOLERANCE = 4;
    var PAUSED = 'data-follow-paused';
    var PANES = '.output, .chat';
    var FOLLOWED = '.output[data-follow], .chat[data-follow]';

    function atBottom(pane) {
        return pane.scrollHeight - pane.clientHeight - pane.scrollTop <= TOLERANCE;
    }

    // The position is noted, so the scroll event this causes is not read as the reader's: by the
    // time it comes, more may have arrived and the pane is not at its end any more.
    function toBottom(pane) {
        pane.scrollTop = pane.scrollHeight;
        if (pane[STATE]) pane[STATE].top = pane.scrollTop;
    }

    function keepUp(pane) {
        if (pane.hasAttribute('data-follow') && pane[STATE].following && !menuOpen(pane)) toBottom(pane);
    }

    function menuOpen(pane) {
        return !!pane.querySelector('[data-menu-toggle][aria-expanded="true"]');
    }

    /* The one place the mode changes, so the mark and the event cannot disagree. A pane
       the app has switched off is never marked: there is nothing to jump back to. */
    function setFollowing(pane, following) {
        var state = pane[STATE];
        if (!state) return;
        var enabled = pane.hasAttribute('data-follow');
        var changed = state.following !== following;
        state.following = following;
        pane.toggleAttribute(PAUSED, enabled && !following);
        if (!changed || !enabled) return;
        pane.dispatchEvent(new CustomEvent('sedna-follow', {
            bubbles: true,
            detail: { following: following }
        }));
    }

    function bind(pane) {
        if (pane[STATE]) return;

        // Starts attached, so a pane rendered with history already in it opens on the
        // newest line rather than the oldest.
        pane[STATE] = { following: true };
        toBottom(pane);

        // Only a scroll that moved the pane is the reader's. WebKit also reports a scroll
        // when lines are added below a pane held still, with the position unchanged, and
        // reading that as "scrolled away" stopped the pane following for good.
        pane.addEventListener('scroll', function () {
            var state = pane[STATE];
            if (pane.scrollTop === state.top) return;
            state.top = pane.scrollTop;
            setFollowing(pane, atBottom(pane));
        });

        // `toggle` does not bubble, so it is caught on the way down.
        pane.addEventListener('toggle', function (e) {
            if (e.target && e.target.tagName === 'DETAILS' && e.target.open) setFollowing(pane, atBottom(pane));
        }, true);

        new MutationObserver(function () { keepUp(pane); })
            .observe(pane, { childList: true, subtree: true, characterData: true });
        new ResizeObserver(function () { keepUp(pane); }).observe(pane);
        // `load` does not bubble either.
        pane.addEventListener('load', function () { keepUp(pane); }, true);
    }

    function follow(pane) {
        if (!pane) return;
        bind(pane);
        toBottom(pane);
        setFollowing(pane, true);
    }

    ui.output = {
        /* Scrolls a pane — an element or its id — to its newest line and re-attaches
           following. For a "jump to latest" button, and for an app that appends outside the
           DOM the observer watches. */
        follow: function (pane) { follow(ui._.el(pane)); },

        /* Whether a pane keeps up with its newest line: the app has `data-follow` on it and the
           reader has not scrolled away. */
        isFollowing: function (target) {
            var pane = ui._.el(target);
            return !!pane && !!pane[STATE] && pane.hasAttribute('data-follow') && pane[STATE].following;
        }
    };

    document.addEventListener('click', function (e) {
        var button = e.target && e.target.closest ? e.target.closest('[data-follow-resume]') : null;
        if (!button) return;
        var pane = ui._.followed(button);
        if (!pane || !pane.matches(PANES)) return;
        e.preventDefault();
        var held = document.activeElement === button;
        follow(pane);
        if (held && !button.getClientRects().length && pane.tabIndex >= 0) pane.focus({ preventScroll: true });
    });

    function bindAll(root) {
        var panes = (root || document).querySelectorAll(FOLLOWED);
        for (var i = 0; i < panes.length; i++) bind(panes[i]);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () { bindAll(document); });
    } else {
        bindAll(document);
    }

    // A pane rendered later — by a Blazor render, by a modal opening — is picked up
    // here. Watching the document for added panes is the same delegation the rest of
    // this script uses, expressed the only way a scroll container allows. The same
    // observer sees the app switch `data-follow` off and on again.
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
            var record = records[i];
            if (record.type === 'attributes') {
                var pane = record.target;
                if (!pane.matches || !pane.matches(PANES)) continue;
                var on = pane.hasAttribute('data-follow');
                // A value rewritten with the switch still on is not the app resuming.
                if (on && record.oldValue !== null) continue;
                if (on) follow(pane);
                else pane.removeAttribute(PAUSED);
                continue;
            }
            var added = record.addedNodes;
            for (var j = 0; j < added.length; j++) {
                if (added[j].nodeType !== 1) continue;
                if (added[j].matches && added[j].matches(FOLLOWED)) bind(added[j]);
                bindAll(added[j]);
            }
        }
    }).observe(document.documentElement, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeOldValue: true,
        attributeFilter: ['data-follow']
    });

})(window.sednaUi);

/* ── 27-workflow.js ──────────────────────────────────────────────── */
/* ── Workflow, follow the step at work ──────────────────────────────────────────
   Opt-in wiring for a .workflow wider than its container, so the step at work stays
   in view while a run moves on:

     <ol class="workflow" data-follow>…</ol>

   The step at work is the last step marked running, else the last one waiting, else
   the first one marked next. When that changes — a render rewrites a data-state, or
   adds steps — the diagram scrolls until the step's node is in the middle, or as near
   as the diagram can scroll: sideways across, and down as well in a diagram run top to
   bottom in a box of fixed height. Only the diagram moves, never the page.

   Following is the same mode as an output pane's, and the reader's to break. Scrolling
   the diagram until the step at work is out of view releases it; scrolling it back
   into view takes it up again. While it is released the diagram carries
   data-follow-paused, and `sedna-follow` fires on each change with
   `detail.following`. A `data-follow-resume` button brings the step back and
   follows again — the diagram is the one its `aria-controls` names, or the nearest
   following diagram around the button.

   The app owns whether a diagram follows at all: `data-follow` is the switch, and
   adding it again jumps to the step at work.

   The scroll is smooth unless the reader asked for reduced motion. Only a scroll that
   is not this part's own can release following: this part marks the place it sends the
   diagram to, and a scroll that moves away from that place is the reader's, whatever
   input made it, and so is one this part's scroll comes to rest short of, with the step out of view. No input
   is listened to.

   Out of view. Each part of a diagram — a step, a fork, a loop — that is well out of
   view carries

     data-workflow-away   68-workflow.css lets the browser skip rendering it

   until it comes back. Whenever anything in a diagram moves the browser repaints the
   whole of it, so this is what keeps a run of hundreds of steps as cheap to watch as
   a short one. The margin is half the view on every side, so a part at the edge — and
   the wire it draws into the gap before it — is always drawn. It is an attribute an
   app never renders, so a Blazor re-render leaves it be. Nothing here is a public
   member.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var STATE = '_sednaWorkflow';
    var PAUSED = 'data-follow-paused';
    // How long a smooth scroll gets to start moving before it is landed at once.
    var LAND = 1000;

    function stepAtWork(canvas) {
        var running = canvas.querySelectorAll('.workflow-step[data-state="running"]');
        if (running.length) return running[running.length - 1];
        var waiting = canvas.querySelectorAll('.workflow-step[data-state="waiting"]');
        if (waiting.length) return waiting[waiting.length - 1];
        return canvas.querySelector('.workflow-step[data-state="next"]');
    }

    function nodeOf(step) {
        return step.querySelector(':scope > .workflow-node, :scope > .workflow-end') || step;
    }

    /* "In view" is the node's middle inside what the diagram shows: a reader who nudges
       the diagram a little is still watching the step. Both ways, because a diagram run
       top to bottom in a box of fixed height scrolls down rather than across. */
    function inView(canvas, step) {
        var box = canvas.getBoundingClientRect();
        var node = nodeOf(step).getBoundingClientRect();
        var x = node.left + node.width / 2, y = node.top + node.height / 2;
        return x >= box.left && x <= box.right && y >= box.top && y <= box.bottom;
    }

    function setFollowing(canvas, following) {
        var state = canvas[STATE];
        if (!state) return;
        var enabled = canvas.hasAttribute('data-follow');
        var changed = state.following !== following;
        state.following = following;
        canvas.toggleAttribute(PAUSED, enabled && !following);
        if (!changed || !enabled) return;
        canvas.dispatchEvent(new CustomEvent('sedna-follow', {
            bubbles: true,
            detail: { following: following }
        }));
    }

    /* Whose scroll it is is decided by what the diagram can know, and by nothing the reader did. This part marks
       the scroll it makes, with the place it sent the diagram to; a scroll event is its own while the diagram is
       going to that place, each one nearer than the last, and the reader's when it moves away from it. The mark
       is replaced when this part scrolls again, and when the scrolling comes to rest the step at work is looked for
       once more; a scroll away from the place before that is the reader's. No input is listened
       to: a wheel, a finger, a key or a press that moves the diagram away from the place is seen as that move, and
       one that moves it toward the place or nowhere changes nothing the part would not have done itself. */
    // The positions the diagram can be scrolled to, in the diagram's own direction.
    function rangeOf(canvas) {
        var maxX = canvas.scrollWidth - canvas.clientWidth, maxY = canvas.scrollHeight - canvas.clientHeight;
        var rtl = getComputedStyle(canvas).direction === 'rtl';
        return { x0: rtl ? -maxX : 0, x1: rtl ? 0 : maxX, y0: 0, y1: maxY };
    }

    function centre(canvas, smooth) {
        var state = canvas[STATE];
        var step = stepAtWork(canvas);
        if (!state || !step) return;
        var box = canvas.getBoundingClientRect();
        var node = nodeOf(step).getBoundingClientRect();
        // The rects are in the viewport's pixels and the scroll offset is in the diagram's
        // own, so under a CSS `zoom` on it or above it — the way a wall screen is scaled —
        // the distance is divided back by that zoom, or the step overshoots by its factor.
        var zoom = ui._.zoomOf(canvas);   // the zoom between the diagram's own pixels and the viewport's
        var dx = ((node.left + node.width / 2) - (box.left + box.width / 2)) / zoom;
        var dy = ((node.top + node.height / 2) - (box.top + box.height / 2)) / zoom;
        var smoothly = smooth && !ui._.reducedMotion();
        var left = canvas.scrollLeft, top = canvas.scrollTop;
        // Where it can go, in the direction the diagram runs: scrollLeft is 0 to the most in a left-to-right
        // diagram and the most negative to 0 in a right-to-left one. A diagram that cannot scroll one way is
        // held where it is that way.
        var range = rangeOf(canvas);
        var toX = Math.min(Math.max(left + dx, range.x0), range.x1);
        var toY = Math.min(Math.max(top + dy, range.y0), range.y1);
        // A scroll under way that is sent somewhere else still delivers the steps it had made: those are
        // behind the new place, and are judged by the way the diagram was going.
        var under = state.own;
        state.own = { x: toX, y: toY, d: Math.hypot(toX - left, toY - top), at: { x: left, y: top }, carry: under ? { x: under.x - left, y: under.y - top } : null };
        var mark = state.own;
        // To a place, not by an amount: a smooth scrollBy adds onto one still under way, so
        // a burst of changes would overshoot by the sum of them.
        canvas.scrollTo({ left: left + dx, top: top + dy, behavior: smoothly ? 'smooth' : 'auto' });
        if (!smoothly) return;
        // A smooth scroll runs on animation frames, and a tab that is not being painted
        // gets none, and no end to report: a scroll that has not made one step toward the place by then is landed at once.
        // One that is moving is left to its end, and a reader's scroll or a later change takes the mark down.
        setTimeout(function () {
            if (state.own === mark && !mark.moved) centre(canvas, false);
        }, LAND);
    }

    function bind(canvas) {
        if (canvas[STATE]) return;
        var state = canvas[STATE] = { following: true, own: null, queued: 0 };

        function judge() {
            var step = stepAtWork(canvas);
            setFollowing(canvas, !step || inView(canvas, step));
        }
        // Whether this scroll is the one this part made. It is, while the diagram is going to the place it was
        // sent to: each scroll event is nearer to it than the one before. One that moves away from it is the
        // reader's — a drag on an overlay scrollbar, a focus that scrolls, a selection that is dragged past the
        // edge, a wheel, a finger or a key — and so is one that comes with the diagram already there, by the
        // same measure. The steps a scroll that was sent somewhere else still delivers, going the way it was
        // going, are the library's until the first one that is nearer the new place.
        function mine() {
            var o = state.own;
            if (!o) return false;
            var x = canvas.scrollLeft, y = canvas.scrollTop;
            var d = Math.hypot(o.x - x, o.y - y);
            if (d > Math.max(o.d, 1) + 0.5) {
                // Away from the place. Until the first event that is nearer it, the way the diagram was going before it
                // was sent here is still delivering what it had made, and each step of it is the library's.
                var carry = o.carry;
                if (!carry || (x - o.at.x) * carry.x + (y - o.at.y) * carry.y <= 0) { state.own = null; return false; }
                o.d = d;
                return true;
            }
            // Nearer: the scroll to the place is under way, and what it was doing before is over. An event that comes with the
            // diagram where it was sent from is neither, and says nothing.
            if (d < o.d - 0.5) {
                o.carry = null;
                o.d = d;
                o.moved = true;
            }
            return true;
        }
        canvas.addEventListener('scroll', function () { if (!mine()) judge(); });
        // A scroll this part made that comes to rest is looked at where it left the diagram: a reader who nudged it
        // the same way, or a scroll that stopped short, leaves the step out of view, and that is the reader's.
        canvas.addEventListener('scrollend', function () {
            // The step at work has changed and the scroll to it is waiting, or has been sent and has not moved yet: the
            // end that arrives is an earlier scroll's, not the end of the scroll to this step.
            if (state.queued || (state.own && !state.own.moved)) return;
            judge();
        });
        // One render rewrites several states at once — the step that finished and the
        // one that started — so the scroll waits for the last of them.
        new MutationObserver(function () {
            if (!canvas.hasAttribute('data-follow') || !state.following) return;
            clearTimeout(state.queued);
            state.queued = setTimeout(function () { state.queued = 0; centre(canvas, true); }, 0);
        }).observe(canvas, { subtree: true, childList: true, attributes: true, attributeFilter: ['data-state'] });

        // Opens on the step at work. A diagram that fits has nowhere to scroll to.
        centre(canvas, false);
    }

    function follow(canvas) {
        if (!canvas) return;
        bind(canvas);
        setFollowing(canvas, true);
        centre(canvas, true);
    }

    ui.workflow = {
        /* Brings the step at work into view and follows again — for a button, and for
           an app that changes states the observer cannot see. An element or its id. */
        follow: function (canvas) { follow(ui._.el(canvas)); },

        /* Whether a diagram keeps the step at work in view: the app has `data-follow` on it and
           the reader has not scrolled away. */
        isFollowing: function (target) {
            var canvas = ui._.el(target);
            return !!canvas && !!canvas[STATE] && canvas.hasAttribute('data-follow') && canvas[STATE].following;
        }
    };

    document.addEventListener('click', function (e) {
        var button = e.target && e.target.closest ? e.target.closest('[data-follow-resume]') : null;
        if (!button) return;
        var canvas = ui._.followed(button);
        if (!canvas || !canvas.matches('.workflow')) return;
        e.preventDefault();
        follow(canvas);
    });

    function bindAll(root) {
        var found = (root || document).querySelectorAll('.workflow[data-follow]');
        for (var i = 0; i < found.length; i++) bind(found[i]);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () { bindAll(document); });
    } else {
        bindAll(document);
    }

    // A diagram rendered later is picked up here, and the app switching `data-follow`
    // off and on again is seen by the same observer.
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
            var record = records[i];
            if (record.type === 'attributes') {
                var canvas = record.target;
                if (!canvas.matches || !canvas.matches('.workflow')) continue;
                var on = canvas.hasAttribute('data-follow');
                if (on && record.oldValue !== null) continue;
                if (on) follow(canvas);
                else canvas.removeAttribute(PAUSED);
                continue;
            }
            var added = record.addedNodes;
            for (var j = 0; j < added.length; j++) {
                if (added[j].nodeType !== 1) continue;
                if (added[j].matches && added[j].matches('.workflow[data-follow]')) bind(added[j]);
                bindAll(added[j]);
            }
        }
    }).observe(document.documentElement, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeOldValue: true,
        attributeFilter: ['data-follow']
    });

    // ── Out of view ──
    // Swept when what is in view can change — a scroll anywhere, a resize, a change
    // inside a diagram — and never while a diagram only sits there moving its light: an
    // observer of every part is checked again on every frame that paints.
    //
    // A part let go keeps the size it had, written on it as its `contain-intrinsic-size`: the
    // content box the browser last gave it — that property sets the content box, and the padding
    // is added around it — which is fractional, so a diagram with parts let go is exactly the
    // size it is with none. Only a diagram that changes size without the sweep having
    // done it — a media query, a font, a panel beside it, the root font size — has its own parts
    // brought back, and let go again at the size they have then.
    var AWAY = 'data-workflow-away';
    var KEPT = 'contain-intrinsic-size';
    var queued = false;
    // A diagram's border box as it was last seen.
    var seen = new WeakMap();
    // The diagrams observed. Gone from the page, unobserved.
    var diagrams = new Map();
    // The marks and the kept sizes are this script's own writes: what they cause is not looked at.
    var own = null;
    var rootSize = parseFloat(getComputedStyle(document.documentElement).fontSize);

    function sizeOf(entry) {
        var box = entry.borderBoxSize && entry.borderBoxSize[0];
        return box ? { w: box.inlineSize, h: box.blockSize } : { w: entry.contentRect.width, h: entry.contentRect.height };
    }

    var diagramWatch = new ResizeObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
            var now = sizeOf(entries[i]), was = seen.get(entries[i].target);
            seen.set(entries[i].target, now);
            if (was && (Math.abs(was.w - now.w) > 0.01 || Math.abs(was.h - now.h) > 0.01)) release(entries[i].target);
        }
    });

    // The content box a drawn part has, asked of the browser once and then let go of: it is what
    // `contain-intrinsic-size` sets, the padding and the border being added around it, and it is in
    // the part's own pixels, whatever zoom is above it. A part is only ever asked while it is drawn.
    var pending = new Set();
    var measure = new ResizeObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
            var part = entries[i].target;
            measure.unobserve(part);
            pending.delete(part);
            var box = entries[i].contentBoxSize && entries[i].contentBoxSize[0];
            if (!part.isConnected || part.hasAttribute(AWAY) || !box) continue;
            part.style.setProperty(KEPT, box.inlineSize + 'px ' + box.blockSize + 'px');
            part.setAttribute(AWAY, '');
        }
        // What was let go may have come back into view meanwhile: the sweep says.
        soon();
    });

    function sweep(diagram) {
        var box = diagram.getBoundingClientRect();
        var vw = window.innerWidth, vh = window.innerHeight;
        // What can be seen of the diagram, with half the view again on every side.
        var left = Math.max(box.left, 0) - vw / 2, right = Math.min(box.right, vw) + vw / 2;
        var top = Math.max(box.top, 0) - vh / 2, bottom = Math.min(box.bottom, vh) + vh / 2;
        var items = diagram.children;
        for (var i = 0; i < items.length; i++) {
            var part = items[i];
            var gone = part.hasAttribute(AWAY);
            var r = part.getBoundingClientRect();
            // A part that has no size has not been drawn: the browser has none of it to keep, and
            // letting it go would fold it to nothing for good. It is left alone until it has one.
            if (r.width === 0 && r.height === 0 && !gone) continue;
            var away = r.right < left || r.left > right || r.bottom < top || r.top > bottom;
            if (gone === away) {
                // An app's render can rewrite the style attribute and take the kept size with it.
                if (gone && !part.style.getPropertyValue(KEPT)) { part.removeAttribute(AWAY); soon(); }
                continue;
            }
            if (away) {
                if (!pending.has(part)) { pending.add(part); measure.observe(part); }
                continue;
            }
            part.style.removeProperty(KEPT);
            part.removeAttribute(AWAY);
        }
        var mine = diagrams.get(diagram);
        if (mine) mine.takeRecords();
    }

    // What has left the page is let go of: a diagram's observers, and a part not yet measured.
    function forget() {
        diagrams.forEach(function (watch, diagram) {
            if (!diagram.isConnected) { diagramWatch.unobserve(diagram); watch.disconnect(); diagrams.delete(diagram); }
        });
        pending.forEach(function (part) {
            if (!part.isConnected) { measure.unobserve(part); pending.delete(part); }
        });
    }

    function sweepAll() {
        queued = false;
        var now = parseFloat(getComputedStyle(document.documentElement).fontSize);
        var rootChanged = now !== rootSize;
        rootSize = now;
        forget();
        var all = document.querySelectorAll('.workflow');
        for (var i = 0; i < all.length; i++) {
            if (!diagrams.has(all[i])) { diagrams.set(all[i], inside(all[i])); diagramWatch.observe(all[i]); }
            // Every size kept was in the old root size, whether or not the diagram's own box moved.
            if (rootChanged) release(all[i]);
            else sweep(all[i]);
        }
    }

    // A state that resizes a node, a part added or taken away, and an app's render of a part's style,
    // inside one diagram only. What the sweep writes is taken back from it.
    function inside(diagram) {
        var watch = new MutationObserver(function (records) {
            var again = false;
            for (var i = 0; i < records.length; i++) {
                var t = records[i].target;
                if (records[i].attributeName === 'style') {
                    // A part let go that has lost its kept size is brought back, and let go again at the size it then has.
                    if (t.hasAttribute && t.hasAttribute(AWAY) && !t.style.getPropertyValue(KEPT)) { t.removeAttribute(AWAY); again = true; }
                } else again = true;
            }
            watch.takeRecords();
            if (again) soon();
        });
        watch.observe(diagram, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-state', 'class', 'style'] });
        return watch;
    }

    // Two frames on, and a part with a size only: a part has to be drawn once before it is let go,
    // or the browser has no size of it to keep and it folds to nothing — at load, for a part just
    // added, and where the frames passed before the page painted it.
    function soon() {
        if (queued) return;
        queued = true;
        requestAnimationFrame(function () { requestAnimationFrame(sweepAll); });
    }

    // The parts of one diagram, brought back: they are let go again at the size they have now.
    function release(diagram) {
        var gone = diagram.querySelectorAll(':scope > [' + AWAY + ']');
        for (var i = 0; i < gone.length; i++) {
            gone[i].removeAttribute(AWAY);
            gone[i].style.removeProperty(KEPT);
        }
        var mine = diagrams.get(diagram);
        if (mine) mine.takeRecords();
        soon();
    }

    function inDiagram(node) {
        var el = node.nodeType === 1 ? node : node.parentElement;
        return !!(el && el.closest && (el.closest('.workflow') || el.querySelector('.workflow')));
    }

    function watchAll() {
        soon();
        document.addEventListener('scroll', soon, { capture: true, passive: true });
        window.addEventListener('resize', soon, { passive: true });
        // A diagram added to the page or taken away, and the root's own attributes — its font size. Nothing else on the
        // page is looked at: a diagram's own changes are watched on the diagram.
        own = new MutationObserver(function (records) {
            var added = false;
            for (var i = 0; i < records.length; i++) {
                if (records[i].removedNodes.length) forget();
                if (!added && [].some.call(records[i].addedNodes, inDiagram)) added = true;
            }
            if (added) soon();
        });
        own.observe(document.documentElement, { childList: true, subtree: true });
        new MutationObserver(soon).observe(document.documentElement, { attributes: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watchAll);
    else watchAll();

})(window.sednaUi);

/* ── 28-clamp.js ──────────────────────────────────────────────── */
/* ── Show more, for a clamped block ──────────────────────────────────────────
   A `.text-clamp-2` / `.text-clamp-3` block is cut after its lines by CSS. This is
   the button that opens it in full and closes it again:

     <p class="text-clamp-3" id="note-4209">…</p>
     <button class="btn-bare btn-bare--link" type="button" data-clamp-toggle
             aria-controls="note-4209" aria-expanded="false">
       <span class="text-clamp-more">Show more</span>
       <span class="text-clamp-less">Show less</span>
     </button>

   The block is the element `aria-controls` names, else the element just before the
   button. A press flips the button's `aria-expanded` and writes `data-clamp-open` on
   the block, which lifts the clamp in the stylesheet; which label shows follows
   `aria-expanded`, so no word is the script's.

   While the block is closed and its text fits inside the clamp, the button carries
   `data-clamp-fits` and the stylesheet hides it. That is measured when the page loads,
   when content arrives, and whenever the block changes size — a narrower column can
   make a paragraph that fitted overflow.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var OPEN = 'data-clamp-open';
    var FITS = 'data-clamp-fits';

    function blockOf(button) {
        var id = button.getAttribute('aria-controls');
        var named = id && document.getElementById(id);
        return named || button.previousElementSibling;
    }

    function isOpen(button) { return button.getAttribute('aria-expanded') === 'true'; }

    /* Open or closed, the block follows the button: a re-render that wrote the button's
       `aria-expanded` back is a state the block takes up on the next measure. */
    function measure(button) {
        var block = blockOf(button);
        if (!block) return;
        var open = isOpen(button);
        block.toggleAttribute(OPEN, open);
        if (open) { button.removeAttribute(FITS); return; }
        button.toggleAttribute(FITS, block.scrollHeight <= block.clientHeight + 1);
    }

    var sizes = new ResizeObserver(function () { schedule(); });
    var watched = new WeakSet();
    var pending = false;

    function refresh(root) {
        var scope = root === undefined || root === null ? document : ui._.el(root);
        if (!scope) return 0;
        var all = scope.querySelectorAll('[data-clamp-toggle]');
        for (var i = 0; i < all.length; i++) {
            measure(all[i]);
            var block = blockOf(all[i]);
            if (block && !watched.has(block)) {
                watched.add(block);
                sizes.observe(block);
            }
        }
        return all.length;
    }

    function schedule() {
        if (pending) return;
        pending = true;
        requestAnimationFrame(function () { pending = false; refresh(); });
    }

    ui.clamp = {
        /* Opens or closes the block a toggle controls; `open` forces one way. Returns
           whether it is open afterwards. */
        toggle: function (target, open) {
            var button = ui._.el(target);
            if (!button) return false;
            var next = open === undefined ? !isOpen(button) : !!open;
            button.setAttribute('aria-expanded', String(next));
            measure(button);

            // A collapse can leave the reader below what they were reading. Bring the
            // block's start back into view, and only when it has gone out of it.
            var block = blockOf(button);
            if (!next && block && block.getBoundingClientRect().top < 0) block.scrollIntoView({ block: 'start' });
            return next;
        },
        /* Measures every toggle in `root` again — for content an app changed in a way
           no size change follows. Returns how many there are. */
        refresh: refresh
    };

    document.addEventListener('click', function (e) {
        var button = e.target.closest('[data-clamp-toggle]');
        if (!button) return;
        e.preventDefault();
        ui.clamp.toggle(button);
    });

    function watch() {
        refresh();
        window.addEventListener('resize', schedule);
        if (document.fonts && document.fonts.ready) document.fonts.ready.then(schedule, function () {});
        // Content only: the marks are attributes, and watching those would loop.
        new MutationObserver(schedule).observe(document.documentElement, { childList: true, subtree: true, characterData: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 28-code-block.js ──────────────────────────────────────────────── */
/* ── Code block, expand a clamped one ────────────────────────────────────────
   A `.code-block--clamped` is bounded to --code-clamp and scrolls. This is the
   control that opens it in full:

     <div class="code-block code-block--clamped">
       <pre tabindex="0"><code>…</code></pre>
       <div class="code-block-lip">
         <button class="code-block-expand" data-code-expand aria-expanded="false"
                 data-code-expand-label="Show all 42 lines" data-code-collapse="Show fewer lines">
           <i class="ri-arrow-down-s-line"></i> <span>Show all 42 lines</span>
         </button>
       </div>
     </div>

   The clamp is CSS, so the block is bounded and scrollable with scripting blocked;
   this only removes the bound. `aria-expanded` moves with it, and the label — the
   <span>, so the icon stays — swaps to `data-code-collapse` once open and back to
   `data-code-expand-label` on collapse, when both are given.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var CLAMPED = 'code-block--clamped';

    function labelFor(button, expanded) {
        var other = expanded ? button.getAttribute('data-code-collapse')
                             : button.getAttribute('data-code-expand-label');
        if (!other) return;
        var text = button.querySelector('span');
        if (text) text.textContent = other;
    }

    ui.codeBlock = {
        /* Expands or collapses a block. Exposed so a "collapse all" control, or an app
           that renders its own lip, does not have to reproduce the class name. */
        toggle: function (target, expanded) {
            var block = ui._.el(target);
            if (!block) return;
            var open = expanded === undefined ? block.classList.contains(CLAMPED) : expanded;
            block.classList.toggle(CLAMPED, !open);

            var button = block.querySelector('[data-code-expand]');
            if (button) {
                button.setAttribute('aria-expanded', String(open));
                labelFor(button, open);
            }
        }
    };

    document.addEventListener('click', function (e) {
        var button = e.target.closest('[data-code-expand]');
        if (!button) return;

        var block = button.closest('.code-block');
        if (!block) return;

        e.preventDefault();
        ui.codeBlock.toggle(block);

        // A collapse leaves the reader looking at the middle of the block. Put them
        // back at its top, which is where the collapsed view starts.
        if (block.classList.contains(CLAMPED)) {
            var pre = block.querySelector('pre');
            if (pre) pre.scrollTop = 0;
        }
    });

})(window.sednaUi);

/* ── 29-carousel.js ──────────────────────────────────────────────── */
/* ── Carousel ────────────────────────────────────────────────────────────────
   The behaviour behind a `.carousel` with `data-carousel` (62-carousel.css has the
   markup). The track scrolls and snaps on its own; this adds what scrolling cannot:

     · `data-carousel-prev` / `data-carousel-next` move one slide back or on, and
       `data-carousel-to="3"` goes to the third — smoothly, unless the reader asked for
       reduced motion, when the track lands at once;
     · the slide in view and its dot carry `aria-current="true"`, and the previous or
       next button that has nowhere to go carries `aria-disabled="true"` and stays
       focusable;
     · on the focused track ← → move a slide (mirrored right to left), Home and End go
       to the first and the last;
     · once the track comes to rest on another slide, the app's `[data-carousel-live]`
       region says so: its `data-carousel-say` sentence with {position}, {count} and
       {label} filled in, else the slide's own `aria-label`. Nothing is said while the
       page loads.

   The slides are the track's element children. The current one is the slide whose
   inline start is nearest the track's, which is where a snap leaves one. Nothing here
   rotates on a timer: a carousel that moves on its own takes the page from a reader
   who is still reading it.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var said = new WeakMap();
    // The slide a press has sent the track towards and it has not yet reached, so a second
    // press before it arrives goes on from there instead of from where the track still is.
    var heading = new WeakMap();

    function rootOf(el) {
        el = ui._.el(el);
        return el ? el.closest('[data-carousel]') : null;
    }

    function trackOf(c) { return c.querySelector('.carousel-track'); }

    function slidesOf(track) {
        var out = [];
        for (var i = 0; i < track.children.length; i++) out.push(track.children[i]);
        return out;
    }

    function rtl(track) { return getComputedStyle(track).direction === 'rtl'; }

    /* How far a slide's inline start is past the track's, in the direction the slides
       run — positive for one further on. */
    function offset(track, slide, backwards) {
        var t = track.getBoundingClientRect(), s = slide.getBoundingClientRect();
        return backwards ? t.right - s.right : s.left - t.left;
    }

    function current(c) {
        var track = trackOf(c);
        if (!track) return -1;
        var slides = slidesOf(track), back = rtl(track), best = -1, bestAt = Infinity;
        for (var i = 0; i < slides.length; i++) {
            var at = Math.abs(offset(track, slides[i], back));
            if (at < bestAt - 0.5) { best = i; bestAt = at; }
        }
        // At the end the last slide is the one in view, though with two or more to a view
        // the track stops before its start reaches the track's.
        if (slides.length && edges(track).end && !edges(track).start) return slides.length - 1;
        return best;
    }

    function edges(track) {
        var max = track.scrollWidth - track.clientWidth;
        // RTL scrolls into negative values; the distance from the start is the magnitude.
        var pos = Math.abs(track.scrollLeft);
        return { start: max <= 1 || pos <= 1, end: max <= 1 || pos >= max - 1 };
    }

    function dotIndex(dot, order) {
        var n = parseInt(dot.getAttribute('data-carousel-to'), 10);
        return isNaN(n) ? order : n - 1;
    }

    function setFlag(el, name, on, value) {
        if (on) { if (el.getAttribute(name) !== value) el.setAttribute(name, value); }
        else if (el.hasAttribute(name)) el.removeAttribute(name);
    }

    function announce(c, index, slides) {
        var live = c.querySelector('[data-carousel-live]');
        if (!live || index < 0) return;
        var slide = slides[index];
        var label = slide.getAttribute('aria-label') || '';
        // Without a sentence it is the slide's own name, which another slide may share.
        if (!ui._.say(live, 'data-carousel-say', { position: index + 1, count: slides.length, label: label }) && label) {
            ui._.sayText(live, label);
        }
    }

    /* Marks the current slide, its dot and the two ends; says the position when asked
       to and it has changed since it was last said. */
    function mark(c, speak) {
        var track = trackOf(c);
        if (!track) return;
        var slides = slidesOf(track), index = current(c), end = edges(track);

        for (var i = 0; i < slides.length; i++) setFlag(slides[i], 'aria-current', i === index, 'true');

        var dots = c.querySelectorAll('[data-carousel-to]');
        for (var d = 0; d < dots.length; d++) setFlag(dots[d], 'aria-current', dotIndex(dots[d], d) === index, 'true');

        var prev = c.querySelectorAll('[data-carousel-prev]'), next = c.querySelectorAll('[data-carousel-next]');
        for (var p = 0; p < prev.length; p++) setFlag(prev[p], 'aria-disabled', end.start, 'true');
        for (var n = 0; n < next.length; n++) setFlag(next[n], 'aria-disabled', end.end, 'true');

        // The first mark is the page loading, which says nothing.
        if (!said.has(c)) { said.set(c, index); return; }
        if (!speak || said.get(c) === index) return;
        said.set(c, index);
        announce(c, index, slides);
    }

    function go(el, index) {
        var c = rootOf(el);
        if (!c) return -1;
        var track = trackOf(c);
        if (!track) return -1;
        var slides = slidesOf(track);
        if (!slides.length) return -1;
        index = Math.max(0, Math.min(slides.length - 1, index | 0));

        var back = rtl(track);
        var by = offset(track, slides[index], back);
        var max = track.scrollWidth - track.clientWidth;
        // Measured on screen and scrolled in the track's own pixels, which a CSS zoom draws larger.
        var left = track.scrollLeft + (back ? -by : by) / ui._.zoomOf(track);
        // The track stops at its ends, so a slide it cannot bring to the start is as near as it gets.
        left = back ? Math.max(-max, Math.min(0, left)) : Math.max(0, Math.min(max, left));
        var smooth = !ui._.reducedMotion();
        heading.delete(c);
        if (Math.abs(left - track.scrollLeft) < 1) { mark(c, true); return index; }
        // `instant`, not `auto`: an app's `scroll-behavior: smooth` is not asked for here.
        track.scrollTo({ left: left, behavior: smooth ? 'smooth' : 'instant' });
        // An instant scroll has landed already; a smooth one is marked as it moves and is
        // headed for `index` until it comes to rest.
        if (!smooth) mark(c, true);
        else heading.set(c, index);
        return index;
    }

    /* Where a step starts: the slide the track is heading for, else the one in view. */
    function from(c) {
        return heading.has(c) ? heading.get(c) : current(c);
    }

    ui.carousel = {
        /* Goes to the slide at `index`, counted from 0, in the carousel `el` is or is
           inside — an element or an id. Returns the index it goes to, or -1. */
        go: go,
        next: function (el) { var c = rootOf(el); return c ? go(c, from(c) + 1) : -1; },
        prev: function (el) { var c = rootOf(el); return c ? go(c, from(c) - 1) : -1; },
        /* The index of the slide in view, or -1. */
        current: function (el) { var c = rootOf(el); return c ? current(c) : -1; }
    };

    document.addEventListener('click', function (e) {
        var button = e.target.closest('[data-carousel-prev], [data-carousel-next], [data-carousel-to]');
        if (!button) return;
        var c = rootOf(button);
        if (!c) return;
        e.preventDefault();
        if (button.getAttribute('aria-disabled') === 'true') return;
        if (button.hasAttribute('data-carousel-prev')) ui.carousel.prev(c);
        else if (button.hasAttribute('data-carousel-next')) ui.carousel.next(c);
        else {
            var dots = c.querySelectorAll('[data-carousel-to]');
            go(c, dotIndex(button, Array.prototype.indexOf.call(dots, button)));
        }
    });

    document.addEventListener('keydown', function (e) {
        if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || ui._.composing(e)) return;
        var track = e.target.closest && e.target.closest('.carousel-track');
        if (!track) return;
        // A field inside a slide keeps its own arrow keys. One it cannot use — its caret
        // already at that end — is cancelled, or the browser scrolls the track with it and
        // the snap carries the track to the next slide.
        if (e.target !== track && ui._.keepsKeys(e.target)) {
            if (ui._.keyIdle(e.target, e.key)) e.preventDefault();
            return;
        }
        var c = rootOf(track);
        if (!c) return;
        var back = rtl(track), now = from(c), to;
        if (e.key === 'ArrowRight') to = back ? now - 1 : now + 1;
        else if (e.key === 'ArrowLeft') to = back ? now + 1 : now - 1;
        else if (e.key === 'Home') to = 0;
        else if (e.key === 'End') to = slidesOf(track).length - 1;
        else return;
        e.preventDefault();
        go(c, to);
    });

    /* Marked as it scrolls, a frame at a time; said once it comes to rest, at `scrollend`. */
    var frame = null;
    function settle(c) {
        heading.delete(c);
        mark(c, true);
    }

    document.addEventListener('scroll', function (e) {
        var track = e.target;
        if (!track || !track.classList || !track.classList.contains('carousel-track')) return;
        var c = rootOf(track);
        if (!c) return;
        if (!frame) frame = requestAnimationFrame(function () { frame = null; mark(c, false); });
    }, true);

    document.addEventListener('scrollend', function (e) {
        var track = e.target;
        if (!track || !track.classList || !track.classList.contains('carousel-track')) return;
        var c = rootOf(track);
        if (c) settle(c);
    }, true);

    function markAll(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var all = scope.querySelectorAll('[data-carousel]');
        for (var i = 0; i < all.length; i++) mark(all[i], false);
        if (scope !== document && scope.matches && scope.matches('[data-carousel]')) mark(scope, false);
    }

    function watch() {
        markAll();
        window.addEventListener('resize', function () { markAll(); });
        // Childlist only: the marks are attribute changes, and watching those would loop.
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var added = records[i].addedNodes;
                for (var j = 0; j < added.length; j++) {
                    if (added[j].nodeType !== 1) continue;
                    var c = rootOf(added[j]);
                    if (c) mark(c, false);
                    else markAll(added[j]);
                }
                // A slide taken away changes which is in view and where the ends are.
                var from = records[i].removedNodes.length && rootOf(records[i].target);
                if (from) mark(from, false);
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 29-fragment.js ──────────────────────────────────────────────── */
/* ── Same-page fragment links ─────────────────────────────────────────────────
   A link written as a bare fragment — `href="#main"`, `href="#email"` — whose
   target is on the page moves the reader there: the target is scrolled into view
   and focused, which is what a browser does on a page with no <base>. Two things
   every Blazor app has break that:

   - `<base href="/">`, which the host page requires. A bare fragment resolves
     against the base, so "#main" on /orders means /#main — another page — and the
     router goes there. A skip link took the reader to the start page.
   - Blazor's handling of a same-page fragment, for a link that does carry the
     path. It scrolls and never moves focus, so a skip link skipped nothing and a
     validation summary's link left focus where it was.

   Cancelling the click stops both: Blazor ignores a click something has already
   cancelled. The address does not change, so a link meant to be copied carries the
   page's path and stays the router's. The one exception is a link in a list of the page's
   sections, `[data-spy]`: the section it goes to is written into the address, in place of the
   entry the reader is on, so the address can be copied and a reload comes back to it, and Back
   still leaves the page.

   A target that cannot take focus gets tabindex="-1" until it loses it — the only
   way script has to move the point the next Tab starts from.

   `#top`, with no element of that id, is the top of the page, as it is to a
   browser: the scroller the link is in — the frame's `.page`, a `.sedna-scroll`, or
   the document — goes back to its start, and focus moves to that scroller, so the
   next Tab is the first control in it. A `.back-to-top` button is written that way.

   After every other delegated part, and a click one of them cancelled is left
   alone, so a tab or a menu item that is also a fragment link keeps its own
   behaviour. No member: the markup is the whole API. */
(function (ui) {

    // An element, `{ top: scroller }` for the top of a page, or null to leave the
    // click to the browser.
    function targetOf(link) {
        var href = link.getAttribute('href');
        if (!href || href.length < 2 || href.charAt(0) !== '#') return null;
        var id;
        try {
            id = decodeURIComponent(href.slice(1));
        } catch (e) {
            return null;
        }
        var target = document.getElementById(id);
        if (target || id.toLowerCase() !== 'top') return target;
        return { top: ui._.scrollerOf(link) };
    }

    function focusOn(target) {
        target.focus({ preventScroll: true });
        if (document.activeElement === target || target.hasAttribute('tabindex')) return;

        target.setAttribute('tabindex', '-1');
        target.addEventListener('blur', function () {
            target.removeAttribute('tabindex');
        }, { once: true });
        target.focus({ preventScroll: true });
    }

    function moveTo(target) {
        if (target.nodeType !== 1) {
            var scroller = target.top;
            if (scroller) scroller.scrollTop = 0;
            else window.scrollTo(0, 0);
            focusOn(scroller || document.querySelector('main') || document.body);
            return;
        }
        target.scrollIntoView();
        focusOn(target);
    }

    document.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.button !== 0) return;
        if (e.ctrlKey || e.shiftKey || e.altKey || e.metaKey) return;
        if (!(e.target instanceof Element)) return;

        var link = e.target.closest('a[href^="#"]');
        if (!link || link.hasAttribute('download')) return;
        var frame = link.getAttribute('target');
        if (frame && frame !== '_self') return;

        var target = targetOf(link);
        if (!target) return;

        e.preventDefault();
        moveTo(target);
        // The entry's state is the router's and stays as it is.
        if (link.closest('[data-spy]')) {
            history.replaceState(history.state, '', location.pathname + location.search + link.getAttribute('href'));
        }
    });
})(window.sednaUi);

/* ── 29-fullscreen.js ──────────────────────────────────────────────── */
/* ── Full screen ──────────────────────────────────────────────────────────────
   A button that puts part of the page into full screen and takes it out again — a run
   shown on a wall screen, a dashboard on a tablet, a diagram given the whole display:

     <button class="btn" type="button" data-fullscreen aria-controls="wall" aria-pressed="false">
       <i class="ri-fullscreen-line"></i> Full screen
     </button>

   It acts on the element its `aria-controls` names, else on the whole page.
   `aria-pressed` says whether that element is in full screen now, kept right when the
   reader leaves with Escape or the browser's own control as well as with the button.

   An element in full screen is shown alone on a black backdrop, so make it a surface —
   a `.card`, or anything with a background of its own. The browser asks for a press:
   full screen cannot be entered from a timer or on load, only from the reader's click.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    function targetOf(button) {
        var id = button.getAttribute('aria-controls');
        return id ? document.getElementById(id) : document.documentElement;
    }

    function sync() {
        var buttons = document.querySelectorAll('[data-fullscreen]');
        for (var i = 0; i < buttons.length; i++) {
            var target = targetOf(buttons[i]);
            buttons[i].setAttribute('aria-pressed', String(!!target && document.fullscreenElement === target));
        }
    }

    // The page when nothing is named; null for an id the page does not have.
    function named(target) {
        return target === undefined || target === null ? document.documentElement : ui._.el(target);
    }

    function toggle(element) {
        var target = named(element);
        if (!target) return Promise.resolve(false);
        // Kept right from the promise as well as from the event, whichever comes first.
        if (document.fullscreenElement === target) {
            return document.exitFullscreen().then(function () { sync(); return false; }, function () { sync(); return true; });
        }
        if (!target.requestFullscreen) return Promise.resolve(false);
        return target.requestFullscreen().then(function () { sync(); return true; }, function () { sync(); return false; });
    }

    ui.fullscreen = {
        /* Puts an element or its id — the page when none is given — into full screen, or takes it
           out; resolves whether it is in full screen afterwards. Needs the reader's press. */
        toggle: toggle,

        /* Whether an element — the page when none is given — is in full screen now. */
        isOn: function (element) {
            var target = named(element);
            return !!target && document.fullscreenElement === target;
        }
    };

    document.addEventListener('click', function (e) {
        var button = e.target && e.target.closest ? e.target.closest('[data-fullscreen]') : null;
        if (!button) return;
        var target = targetOf(button);
        if (!target) return;
        e.preventDefault();
        toggle(target);
    });

    document.addEventListener('fullscreenchange', sync);

})(window.sednaUi);

/* ── 29-sheet.js ──────────────────────────────────────────────── */
/* ── Sheet, drag to dismiss ──────────────────────────────────────────────────
   Opt-in wiring for a bottom sheet, because the grab handle is drawn as a promise
   the CSS cannot keep:

     <dialog class="drawer sheet" data-sheet>
       <div class="sheet-handle"></div>
       <div class="drawer-header">…</div>
       <div class="drawer-body">…</div>
     </dialog>

   Drag the handle or the header downwards and the sheet follows the pointer; let go
   past a quarter of its height, or flick it, and it closes. Anything short of that
   springs back.

   `data-sheet` rather than automatic, for the reason `data-tabs` is opt-in: an app
   with its own gesture would otherwise have two things closing one dialog.

   <dialog> only. The div form's open state is a class the app owns — in Blazor,
   something the framework rewrites on the next render — so removing it here would be
   reverted silently and only sometimes.

   Four things here are the reason this is not five lines in each app:

     · `touch-action: none` on the grips, in 63-drawer.css. Without it the browser
       claims a vertical drag for scrolling before the first pointermove arrives, and
       the sheet does not move under a finger at all.
     · dismissal is distance OR velocity. Distance alone means a fast short flick —
       which is what a phone user actually does — springs back instead of closing.
     · the closing slide is the platform's, not a second animation. Restoring the
       transition, dropping the inline transform and calling close() in ONE task gives
       the browser a single style recomputation: it sees the drag position as the
       before-change style and `.sheet`'s own translateY(100%) as the after, so it
       interpolates from where the finger let go. Anything that clears the transform
       in an earlier task snaps the panel back to rest for a frame first, and that
       bounce is the whole reason to do it this way.
     · which also means reduced motion needs no branch here: 95-reduced-motion.css
       already takes the transition off `dialog.drawer`, so close() simply hides it.

   The close button is still what makes a sheet dismissible. This is an addition on
   top of it and never the only way out: the handle is not focusable, so a drag is
   not reachable from the keyboard by design.

   SNAP POINTS — data-sheet-snap. A sheet that carries `data-sheet-snap="50%"` rests at
   the heights it lists as well as at its full height: each is the share of the sheet
   that shows. It opens at the first one listed, a drag lets go at the nearest one — a
   flick goes on to the next in its direction — and a drag down past the lowest closes
   it. The sheet is never measured into a coordinate: the rest is written as
   `--sheet-rest`, a translate in percent of the sheet's own height, and the share it
   rests at as `data-sheet-at`. A control inside it with `data-sheet-expand` — the
   handle itself, written as a <button> — is the keyboard's way: it steps to the next
   height up, from the full one back to the first, and says `aria-expanded` while the
   sheet is at its full height.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // Past a quarter of the sheet's own height it is a dismissal, whatever the speed.
    var DISTANCE = 0.25;
    // …and below that, px per millisecond that counts as a flick, with a floor so the
    // twitch inside a tap is never one.
    var FLICK = 0.5;
    var FLICK_FLOOR = 24;

    var DRAGGING = 'sheet--dragging';

    var drag = null;

    /* The sheet this pointer may drag, or null. A control inside the header is a
       control — the close button has to stay a button, and pressing it must not start
       a gesture instead. */
    function gripped(target) {
        if (!(target instanceof Element)) return null;
        var control = target.closest('button, a, input, select, textarea, [contenteditable]');
        // A handle written as a button is still the handle: a press drags, a click steps.
        if (control && !control.classList.contains('sheet-handle')) return null;

        var grip = target.closest('.sheet-handle, .drawer-header');
        if (!grip) return null;

        var sheet = grip.closest('dialog.sheet[data-sheet]');
        // Direct children only, matching the CSS that makes them draggable. A header
        // nested deeper belongs to something else the sheet happens to contain.
        return sheet && sheet.hasAttribute('open') && grip.parentElement === sheet ? sheet : null;
    }

    /* One task, three mutations, in this order — see the note above. A dismissal is
       a close request like Escape, so it raises `cancel` first: a sheet that asks
       before closing (`data-close-guard` in 42-modal.js) stays open, and with the
       transform already cleared that is the spring back. */
    function slideOut(sheet) {
        // An engine that cannot keep a closed dialog displayed slides it out from here.
        if (ui._.slideFrom) ui._.slideFrom(sheet, sheet.style.transform);
        sheet.classList.remove(DRAGGING);   // the transition comes back…
        sheet.style.transform = '';         // …and the target becomes .sheet's own
        sheet.requestClose();               //    translateY(100%), once [open] goes
    }

    function springBack(sheet) {
        sheet.classList.remove(DRAGGING);
        sheet.style.transform = '';
    }

    /* The shares a snapping sheet rests at, smallest first, its full height always
       among them; and the one it opens at. Null for a sheet that does not snap. */
    function snaps(sheet) {
        var raw = sheet.getAttribute('data-sheet-snap');
        if (raw === null) return null;
        var list = [], first = null;
        raw.split(/[\s,]+/).forEach(function (part) {
            var n = parseFloat(part);
            if (!isFinite(n) || n <= 0 || n > 100) return;
            n = Math.round(n * 100) / 10000;
            if (first === null) first = n;
            if (list.indexOf(n) < 0) list.push(n);
        });
        if (list.indexOf(1) < 0) list.push(1);
        list.sort(function (a, b) { return a - b; });
        return { list: list, first: first === null ? 1 : first };
    }

    function shareOf(sheet) {
        var at = parseFloat(sheet.getAttribute('data-sheet-at'));
        return isFinite(at) ? at / 100 : 1;
    }

    function format(share) { return Math.round(share * 10000) / 100 + '%'; }

    /* One task with the drag's own end, for the reason slideOut gives: the platform
       then slides from where the finger let go to the new rest. */
    function rest(sheet, share) {
        sheet.classList.remove(DRAGGING);
        sheet.style.transform = '';
        sheet.style.setProperty('--sheet-rest', format(1 - share));
        sheet.setAttribute('data-sheet-at', format(share));
        var expand = sheet.querySelectorAll('[data-sheet-expand]');
        for (var i = 0; i < expand.length; i++) expand[i].setAttribute('aria-expanded', String(share >= 1));
    }

    /* A snapping sheet opens at its first height, however it was opened — the presenter,
       the app's own showModal() or show(). The open attribute changes synchronously and
       this runs before the first frame, so the panel slides in to that height. */
    function opened(sheet) {
        var s = sheet.matches && sheet.matches('dialog.sheet[data-sheet-snap]') && sheet.open ? snaps(sheet) : null;
        if (s) rest(sheet, s.first);
    }
    new MutationObserver(function (records) {
        records.forEach(function (r) { opened(r.target); });
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['open'], subtree: true });
    document.querySelectorAll('dialog.sheet[data-sheet-snap][open]').forEach(opened);

    var dragged = false;   // the last press moved the sheet, so its click is not a step

    document.addEventListener('click', function (e) {
        var control = e.target instanceof Element ? e.target.closest('[data-sheet-expand]') : null;
        var sheet = control ? control.closest('dialog.sheet[data-sheet-snap]') : null;
        if (!sheet || !sheet.open) return;
        // detail 0 is a click from the keyboard, which no drag came before.
        if (dragged && e.detail !== 0) { dragged = false; return; }
        var list = snaps(sheet).list, now = shareOf(sheet), next = list[0];
        for (var i = 0; i < list.length; i++) {
            if (list[i] > now + 0.001) { next = list[i]; break; }
        }
        rest(sheet, next);
    });

    document.addEventListener('pointerdown', function (e) {
        if (drag || (e.pointerType === 'mouse' && e.button !== 0)) return;

        dragged = false;
        var sheet = gripped(e.target);
        if (!sheet) return;

        var height = sheet.getBoundingClientRect().height;
        var snap = snaps(sheet);
        drag = {
            sheet: sheet,
            id: e.pointerId,
            y0: e.clientY,
            speed: ui._.speed(),
            dy: 0,
            moved: 0,
            captured: false,
            height: height,
            snap: snap,
            // Where it rests now, in px below its full height: zero for a sheet that does not snap.
            rest: snap ? (1 - shareOf(sheet)) * height : 0
        };
        drag.speed.add(e.clientY, e.timeStamp);
        sheet.classList.add(DRAGGING);

        // Stops the drag selecting the header's text. Focus is untouched — a control
        // never reaches here, and the dialog already holds focus.
        e.preventDefault();
    });

    document.addEventListener('pointermove', function (e) {
        if (!drag || e.pointerId !== drag.id) return;
        drag.speed.add(e.clientY, e.timeStamp);

        // Capture on the sheet once the pointer moves, so the gesture survives it leaving
        // the grip — which it does at once, because the grip is at the top and the drag
        // goes down. Not on the press: a press that does not move is a click, and a handle
        // written as a button has to receive it. Not fatal if the browser refuses it: the
        // listeners are on document.
        var moved = Math.abs(e.clientY - drag.y0);
        if (moved > 3 && !drag.captured) {
            drag.captured = true;
            try { drag.sheet.setPointerCapture(e.pointerId); } catch (err) { /* carry on */ }
        }
        drag.moved = Math.max(drag.moved, moved);

        // Never above its full height. A sheet is anchored to the bottom edge, so dragging
        // it further up lifts it off that edge and shows the page through the gap; a sheet
        // resting lower may be dragged up as far as that.
        drag.dy = Math.max(-drag.rest, e.clientY - drag.y0);
        drag.sheet.style.transform = 'translateY(' + (drag.rest + drag.dy) / ui._.zoomOf(drag.sheet) + 'px)';
    });

    function finish(e) {
        if (!drag || e.pointerId !== drag.id) return;

        var d = drag;
        drag = null;

        try { d.sheet.releasePointerCapture(e.pointerId); } catch (err) { /* already gone */ }

        var speed = d.speed.at(e.timeStamp);
        if (d.moved > 3) dragged = true;

        // A cancelled gesture is not a release: the sheet goes back to where it rested.
        if (e.type === 'pointercancel') {
            if (d.snap) rest(d.sheet, shareOf(d.sheet)); else springBack(d.sheet);
            return;
        }
        if (d.snap) { settle(d, speed); return; }
        if (d.dy > d.height * DISTANCE || (speed > FLICK && d.dy > FLICK_FLOOR)) slideOut(d.sheet);
        else springBack(d.sheet);
    }

    /* Where a snapping sheet goes when the finger lifts. A flick goes to the next height
       in its direction, or closes the sheet from its lowest; a slow drag goes to the
       nearest height, and closes the sheet once it is past a quarter of what the lowest
       one shows. */
    function settle(d, speed) {
        var list = d.snap.list, h = Math.max(1, d.height);
        var share = 1 - (d.rest + d.dy) / h;   // what shows where the finger let go
        var from = 1 - d.rest / h;
        var flick = Math.abs(speed) > FLICK && Math.abs(d.dy) > FLICK_FLOOR;
        var lowest = list[0], i;

        if (flick && speed > 0) {
            for (i = list.length - 1; i >= 0; i--) if (list[i] < from - 0.001) { rest(d.sheet, list[i]); return; }
            slideOut(d.sheet);
            return;
        }
        if (flick) {
            for (i = 0; i < list.length; i++) if (list[i] > from + 0.001) { rest(d.sheet, list[i]); return; }
            rest(d.sheet, 1);
            return;
        }
        if (share < lowest * (1 - DISTANCE)) { slideOut(d.sheet); return; }
        var best = lowest;
        for (i = 0; i < list.length; i++) if (Math.abs(list[i] - share) < Math.abs(best - share)) best = list[i];
        rest(d.sheet, best);
    }

    document.addEventListener('pointerup', finish);
    document.addEventListener('pointercancel', finish);

})(window.sednaUi);

/* ── 29-spy.js ──────────────────────────────────────────────── */
/* ── Scroll spy: the section in view ──────────────────────────────────────────
   A nav carrying `data-spy` lists the page's sections as bare fragment links — the
   `.page-toc` contents in 57-navigation-aids.css — and this marks the link to the
   section the reader is in `aria-current="location"`, and takes it off the others:

     <nav class="page-toc" aria-label="On this page" data-spy>
       <ol class="page-toc-list">
         <li><a class="page-toc-link" href="#delivery">Delivery</a></li>
         …

   The section in view is the one whose heading has most recently come into the top
   part of what scrolls it — the frame's `.page`, a `.sedna-scroll`, or the document.
   An IntersectionObserver says which headings are in that band. With none in it, the section is
   the last one whose heading stands above it, read from where the headings are: a jump past
   several of them — the End key, a link, a dragged scrollbar — never brings them through the
   band, and the observer says nothing of what it did not see cross. At the top of the page, before any
   heading has arrived, the first link is current; scrolled to the very end, the last
   one is, though its heading may never reach the band.

   A click on one of the links — 29-fragment.js moves the reader to its heading —
   makes that link current at once and keeps it so until the reader scrolls again: a
   short section near the end can be jumped to and never reach the band.

   A contents that scrolls on its own — `.page-toc` held beside the page, or its rail
   opened — keeps the current link in view: when the section changes and its link is
   near an edge or past it, the list scrolls to bring it to the middle, and when the nav
   changes size it is brought there at once. Only a scroller inside the nav moves, so
   the page never does; a nav with nothing to scroll is left alone.

   Lists the app renders later, and headings a render replaces, are picked up as they
   land; a nav that leaves the page is let go. Nothing here is a public member: the
   attribute is the whole contract, and `aria-current` is an attribute the app does not
   render on these links itself.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {
    // nav → { nav, links, targets, root, io, ro, inside, pinned, pinnedAt, marked }
    var spies = new Map();

    function idOf(link) {
        var href = link.getAttribute('href') || '';
        if (href.length < 2 || href.charAt(0) !== '#') return null;
        try { return decodeURIComponent(href.slice(1)); } catch (e) { return null; }
    }

    function linksOf(nav) {
        var all = nav.querySelectorAll('a[href^="#"]');
        var links = [], targets = [];
        for (var i = 0; i < all.length; i++) {
            var id = idOf(all[i]);
            var target = id && document.getElementById(id);
            if (!target) continue;
            links.push(all[i]);
            targets.push(target);
        }
        return { links: links, targets: targets };
    }


    function scrollingElement(spy) {
        return spy.root || document.scrollingElement || document.documentElement;
    }

    function atEnd(spy) {
        var el = scrollingElement(spy);
        var max = el.scrollHeight - el.clientHeight;
        return max > 1 && el.scrollTop >= max - 1;
    }

    // The scroller between a link and its nav, the nav included, that has something to
    // scroll. `hidden` counts: a rail at rest scrolls, it only shows no bar.
    function listScroller(spy, link) {
        for (var el = link.parentElement; el; el = el.parentElement) {
            if (el.scrollHeight > el.clientHeight + 1) {
                if (ui._.scroller(el, 'y', true)) return el;
            }
            if (el === spy.nav) return null;
        }
        return null;
    }

    // The current link to the middle of its list: always when asked, otherwise only when
    // it is within a quarter of the list's height of an edge, or past one.
    function follow(spy, always) {
        var link = spy.links[spy.marked];
        if (!link) return;
        // A reader tabbing through the list is where their focus is, not where the page is.
        if (!always && spy.nav.contains(document.activeElement)) return;
        var box = listScroller(spy, link);
        if (!box) return;
        var b = box.getBoundingClientRect(), l = link.getBoundingClientRect();
        var edge = Math.min(b.height / 4, 48);
        if (!always && l.top >= b.top + edge && l.bottom <= b.bottom - edge) return;
        // Measured on screen and scrolled in the list's own pixels, which a CSS zoom draws larger.
        var top = box.scrollTop + ((l.top - b.top) - (b.height - l.height) / 2) / ui._.zoomOf(box);
        var smooth = !always && !ui._.reducedMotion();
        box.scrollTo({ top: top, behavior: smooth ? 'smooth' : 'auto' });
    }

    function mark(spy, index) {
        var changed = spy.marked !== index;
        spy.marked = index;
        for (var i = 0; i < spy.links.length; i++) {
            if (i === index) {
                if (spy.links[i].getAttribute('aria-current') !== 'location') spy.links[i].setAttribute('aria-current', 'location');
            } else if (spy.links[i].getAttribute('aria-current') === 'location') {
                spy.links[i].removeAttribute('aria-current');
            }
        }
        if (changed) follow(spy, false);
    }

    function current(spy) {
        if (spy.links.length === 0) return -1;
        if (atEnd(spy)) return spy.links.length - 1;
        var edge = spy.root ? spy.root.getBoundingClientRect().top : 0;
        for (var i = 0; i < spy.targets.length; i++) if (spy.inside.has(spy.targets[i])) return i;
        for (var j = spy.targets.length - 1; j > 0; j--) {
            if (spy.targets[j].getBoundingClientRect().top < edge) return j;
        }
        return 0;
    }

    function update(spy) {
        if (spy.pinned >= 0) mark(spy, spy.pinned);
        else mark(spy, current(spy));
    }

    function stop(nav) {
        var spy = spies.get(nav);
        if (!spy) return;
        spy.io.disconnect();
        if (spy.ro) spy.ro.disconnect();
        spies.delete(nav);
    }

    function start(nav) {
        var found = linksOf(nav);
        var spy = {
            nav: nav,
            links: found.links,
            targets: found.targets,
            root: found.targets.length ? ui._.scrollerOf(found.targets[0]) : null,
            inside: new Set(),
            pinned: -1,
            pinnedAt: null,
            marked: -1,
            io: null,
            ro: null
        };
        // The band is the top two fifths of the scroller: a heading that has come that
        // far is the one being read.
        spy.io = new IntersectionObserver(function (entries) {
            for (var i = 0; i < entries.length; i++) {
                if (entries[i].isIntersecting) spy.inside.add(entries[i].target);
                else spy.inside.delete(entries[i].target);
            }
            update(spy);
        }, { root: spy.root, rootMargin: '0px 0px -60% 0px', threshold: 0 });
        for (var i = 0; i < spy.targets.length; i++) spy.io.observe(spy.targets[i]);
        // A nav that changes size — the page widened past the split's stacking width, a
        // rail opened — has its current link back in the middle at once.
        spy.ro = new ResizeObserver(function () { follow(spy, true); });
        spy.ro.observe(nav);
        spies.set(nav, spy);
        update(spy);
    }

    // The same links to the same headings, all still on the page.
    function unchanged(nav, spy) {
        var found = linksOf(nav);
        if (found.links.length !== spy.links.length) return false;
        for (var i = 0; i < found.links.length; i++) {
            if (found.links[i] !== spy.links[i] || found.targets[i] !== spy.targets[i]) return false;
        }
        return true;
    }

    function sweep() {
        spies.forEach(function (spy, nav) {
            if (!nav.isConnected || !nav.hasAttribute('data-spy')) stop(nav);
        });
        var navs = document.querySelectorAll('[data-spy]');
        for (var i = 0; i < navs.length; i++) {
            var spy = spies.get(navs[i]);
            if (spy && unchanged(navs[i], spy)) continue;
            stop(navs[i]);
            start(navs[i]);
        }
    }

    document.addEventListener('scroll', function (e) {
        var scroller = e.target === document ? null : e.target;
        spies.forEach(function (spy) {
            if (spy.root !== scroller && !(scroller === document.scrollingElement && spy.root === null)) return;
            if (spy.pinned >= 0) {
                // The scroll event of the jump the click made is at the place it landed;
                // the reader's own scroll after it lets the band decide again.
                if (Math.abs(scrollingElement(spy).scrollTop - spy.pinnedAt) < 2) return;
                spy.pinned = -1;
                spy.pinnedAt = null;
            }
            update(spy);
        });
    }, true);

    // After 29-fragment.js, which moved the reader: the link clicked is the section now.
    document.addEventListener('click', function (e) {
        if (!e.defaultPrevented || !(e.target instanceof Element)) return;
        var link = e.target.closest('[data-spy] a[href^="#"]');
        if (!link) return;
        var spy = spies.get(link.closest('[data-spy]'));
        if (!spy) return;
        var index = spy.links.indexOf(link);
        if (index < 0) return;
        spy.pinned = index;
        // The scroll the jump made has already happened, or there was none to make.
        spy.pinnedAt = scrollingElement(spy).scrollTop;
        update(spy);
    });

    var queued = false;
    function queue() {
        if (queued) return;
        queued = true;
        requestAnimationFrame(function () { queued = false; sweep(); });
    }

    function watch() {
        sweep();
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                if (records[i].type === 'attributes' || records[i].addedNodes.length || records[i].removedNodes.length) {
                    queue();
                    return;
                }
            }
        }).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-spy', 'href', 'id'] });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 29-sticky.js ──────────────────────────────────────────────── */
/* ── The sizes of sticky parts ───────────────────────────────────────────────
   A part that sticks to an edge covers what scrolls under it, and the stylesheet needs
   how much: the head of a `.table--sticky` pins under a `.toolbar--sticky`, a pinned
   group row under the head, and every one of them states how far it reaches so that
   focus and a link to a heading stop short of it (`--sticky-reach-start` and `-end`,
   16-frame-page-scroll.css). The sizes change as parts wrap — a toolbar onto two lines
   on a phone, a head cell onto two, a row of actions — and CSS cannot read them. This
   measures each part and writes its border-box size on the element whose contents it
   covers, its host, as a `-measured` property the stylesheet's own token is made of
   (`--table-head-height` is `--table-head-measured`), so a height an app sets itself on
   the host is not replaced by the measurement:

     <div class="page" style="--toolbar-sticky-measured: 86px">
       <div class="toolbar toolbar--sticky">…</div>
       <div class="card"><table class="table table--sticky">…</table></div>
     </div>

     part                                   written on         property
     .toolbar--sticky                       its parent         --toolbar-sticky-measured
     .form-actions--sticky, --save-bar      its parent         --form-actions-measured
     .table--sticky thead                   the table          --table-head-measured, --table-filter-measured
     .table--sticky .tr-group > th          the table          --table-group-measured
     .table--sticky-foot tfoot              the table          --table-foot-measured
     .sticky-group-head                     its parent         --group-head-measured
     .cal-agenda-head                       its parent         --cal-agenda-head-measured
     .cal-week-head                         its parent         --cal-week-head-measured
     .table--pin-start, --pin-end's cell    the table          --table-pin-start-measured, --table-pin-end-measured
     .chat-day                              its parent         --chat-day-measured

   The head's height is the `<thead>` less its filter row, which is written apart; the
   group heads' is the foot of the lowest one, from the scroller's edge. A save bar counts
   only while its form is marked `data-dirty`. Where several parts share a host the
   tallest counts.

   Measured when the page loads, when content arrives, and whenever a part changes size.
   A value already there is not written again, so a re-render that put a host's `style`
   back is answered once and the observer below does not loop. When a part leaves, its
   value goes from its host with it. Without the script the stylesheet assumes one line of
   each. Nothing here is a public member: the properties are the whole contract.

   It also writes `data-table-wide` on a card, or a card's body, whose table is wider than it, and
   30-cards.css lets that one scroll: a table's head sticks to the page while the table fits, and
   the columns stay in reach when it does not.

   It also writes `data-stuck` on a `.toolbar--sticky` while it stands at its edge, which
   35-toolbar.css reads for a compact toolbar: the toolbar's top is where its `top` puts
   it, from the edge of what scrolls, and not before it (the rows are still scrolling
   towards it) or past it (its parent is leaving). A compact toolbar that is shrunk is
   not measured, so the height written is the one it has when it is whole.

   Focus is the one other thing it does. The stylesheet states how far a sticky part
   covers as the `scroll-margin` of what the keyboard reaches, and a browser's own scroll
   to a focused element honours that for a link or a button but not for a text field, which
   it scrolls to its caret and not to its box. So after the keyboard moves focus, a focused
   element that a sticky or fixed box is over, inside the margin its own `scroll-margin-block`
   states, is scrolled out of it, in every scroller round it, and the scrollers are gone
   over again until one moves nothing: what is over an element is found by what is painted,
   and nothing is painted outside the viewport, so a part of an inner scroller that an outer
   scroll has only now brought into view is found by the next pass. Nothing moves for a
   click or a tap, where the browser has kept the element clear already, or for an element
   taller than the room between the parts.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '.toolbar--sticky, .form-actions--sticky, .form-actions--save-bar, .table--sticky, '
        + '.sticky-group-head, .cal-agenda-head, .cal-week-head, .chat-day, .table--pin-start, .table--pin-end';
    // The tables a card holds with nothing round them.
    var IN_CARD = '.card > .table, .card > .tab-panel > .table, .card-body > .table';

    // host -> { property: value } as last written, so what has gone can be taken off.
    var written = new Map();
    var sizes = new ResizeObserver(function () { schedule(); });
    var styles = new MutationObserver(function () { schedule(); });
    var pending = false;

    // Hundredths: exact enough for a head to meet the band, short enough to compare as text.
    // Rounded up, so a row that pins under a part is never a hair above its foot.
    function px(height) {
        return Math.ceil(Math.round(height * 1e4) / 100) / 100 + 'px';
    }

    // In the element's own pixels, which the property is written in: under a CSS zoom — a
    // kiosk frame — the box is drawn larger than that.
    function height(el) {
        return el.getBoundingClientRect().height / ui._.zoomOf(el);
    }

    function width(el) {
        return el.getBoundingClientRect().width / ui._.zoomOf(el);
    }

    function note(want, host, prop, value) {
        var props = want.get(host);
        if (!props) want.set(host, props = {});
        // The tallest of several parts on one host; `value` is a number of pixels.
        if (props[prop] === undefined || value > props[prop]) props[prop] = value;
    }

    function collect(parts, want, watched) {
        for (var i = 0; i < parts.length; i++) {
            var part = parts[i], host = part.parentElement;
            if (!host) continue;

            if (part.matches('.toolbar--sticky')) {
                watched.push(part);
                var held = written.get(host);
                if (part.hasAttribute('data-stuck') && part.matches('.toolbar--compact') && held && held['--toolbar-sticky-measured']) {
                    note(want, host, '--toolbar-sticky-measured', parseFloat(held['--toolbar-sticky-measured']));
                    continue;
                }
                note(want, host, '--toolbar-sticky-measured', height(part));
            } else if (part.matches('.form-actions--sticky, .form-actions--save-bar')) {
                if (part.matches('.form-actions--save-bar') && !part.closest('[data-dirty]')) continue;
                watched.push(part);
                note(want, host, '--form-actions-measured', height(part));
            } else if (part.matches('.sticky-group-head')) {
                watched.push(part);
                // Its own offset and its height: the foot of this head in the stack.
                note(want, host, '--group-head-measured', (parseFloat(getComputedStyle(part).top) || 0) + height(part));
            } else if (part.matches('.cal-agenda-head')) {
                watched.push(part);
                note(want, host, '--cal-agenda-head-measured', height(part));
            } else if (part.matches('.cal-week-head')) {
                watched.push(part);
                note(want, host, '--cal-week-head-measured', height(part));
            } else if (part.matches('.chat-day')) {
                watched.push(part);
                note(want, host, '--chat-day-measured', height(part));
            } else {
                if (part.matches('.table--sticky')) collectTable(part, want, watched);
                collectPins(part, want, watched);
            }
        }
    }

    function collectTable(table, want, watched) {
        var head = table.tHead;
        if (head) {
            watched.push(head);
            var filter = head.querySelector(':scope > .tr-filter');
            var filterHeight = 0;
            if (filter) { watched.push(filter); filterHeight = height(filter); }
            note(want, table, '--table-head-measured', Math.max(0, height(head) - filterHeight));
            note(want, table, '--table-filter-measured', filterHeight);
        }
        var groups = table.querySelectorAll(':scope > tbody > .tr-group > th');
        for (var g = 0; g < groups.length; g++) {
            watched.push(groups[g]);
            note(want, table, '--table-group-measured', height(groups[g]));
        }
        if (table.classList.contains('table--sticky-foot') && table.tFoot) {
            watched.push(table.tFoot);
            note(want, table, '--table-foot-measured', height(table.tFoot));
        }
    }

    // A pinned column is as wide as its cell in any row that has one, and a cell that spans is not pinned.
    function collectPins(table, want, watched) {
        ['start', 'end'].forEach(function (edge) {
            if (!table.classList.contains('table--pin-' + edge)) return;
            var cell = table.querySelector(':scope > * > tr > :' + (edge === 'start' ? 'first' : 'last') + '-child:not([colspan])');
            if (!cell) return;
            watched.push(cell);
            note(want, table, '--table-pin-' + edge + '-measured', width(cell));
        });
    }

    // A pixel of play, as a table's width is a fraction and a box's is not.
    var wide = new Set();
    function markWide(watched) {
        var now = new Set(), tables = document.querySelectorAll(IN_CARD);
        for (var i = 0; i < tables.length; i++) {
            var box = tables[i].parentElement;
            if (box.matches('.tab-panel')) box = box.parentElement;
            watched.push(tables[i], box);
            if (tables[i].offsetWidth > box.clientWidth + 1) now.add(box);
        }
        wide.forEach(function (box) { if (!now.has(box)) box.removeAttribute('data-table-wide'); });
        now.forEach(function (box) { if (!box.hasAttribute('data-table-wide')) box.setAttribute('data-table-wide', ''); });
        wide = now;
    }

    // The parts whose size is observed and the hosts whose style is, so a pass observes only
    // what is new: observing a part again would report its size again, and every report is a pass.
    var observed = new Set(), styled = new Set();

    function refresh() {
        var want = new Map(), watched = [];
        collect(document.querySelectorAll(SELECTOR), want, watched);
        markWide(watched);

        // What has gone: a host that lost a part, or a part that lost its host.
        written.forEach(function (props, host) {
            var now = want.get(host);
            for (var prop in props) {
                if (now && now[prop] !== undefined) continue;
                if (host.isConnected) host.style.removeProperty(prop);
                delete props[prop];
            }
            if (!host.isConnected) written.delete(host);
        });

        want.forEach(function (props, host) {
            var held = written.get(host);
            if (!held) written.set(host, held = {});
            for (var prop in props) {
                var value = px(props[prop]);
                held[prop] = value;
                if (host.style.getPropertyValue(prop) !== value) host.style.setProperty(prop, value);
            }
        });

        var now = new Set(watched);
        observed.forEach(function (part) {
            if (!now.has(part)) { sizes.unobserve(part); observed.delete(part); }
        });
        now.forEach(function (part) {
            if (!observed.has(part)) { sizes.observe(part); observed.add(part); }
        });

        // A host that has gone cannot be unobserved one by one: start again, which is rare.
        var gone = false;
        styled.forEach(function (host) { if (!written.has(host)) gone = true; });
        if (gone) { styles.disconnect(); styled.clear(); }
        written.forEach(function (props, host) {
            if (styled.has(host)) return;
            styles.observe(host, { attributes: true, attributeFilter: ['style'] });
            styled.add(host);
        });
        scheduleStuck();
    }

    function schedule() {
        if (pending) return;
        pending = true;
        requestAnimationFrame(function () { pending = false; refresh(); });
    }

    function watch() {
        refresh();
        stuck();
        window.addEventListener('resize', function () { schedule(); scheduleStuck(); });
        document.fonts.ready.then(schedule, function () {});
        // Content, and a save bar showing: the sizes are styles, and the hosts' styles are watched above.
        new MutationObserver(schedule).observe(document.documentElement, {
            childList: true, subtree: true, attributes: true, attributeFilter: ['data-dirty']
        });
    }

    function stuck() {
        var bars = document.querySelectorAll('.toolbar--sticky');
        for (var i = 0; i < bars.length; i++) {
            var bar = bars[i], scroller = ui._.scrollerOf(bar), edge = 0, pad = 0;
            if (scroller) {
                var box = scroller.getBoundingClientRect();
                var z = ui._.zoomOf(scroller);
                edge = box.top + scroller.clientTop * z;
                pad = (parseFloat(getComputedStyle(scroller).paddingTop) || 0) * z;
            }
            var at = edge + pad + (parseFloat(getComputedStyle(bar).top) || 0) * ui._.zoomOf(bar);
            bar.toggleAttribute('data-stuck', Math.abs(bar.getBoundingClientRect().top - at) <= 0.5);
        }
    }

    var stuckPending = false;
    function scheduleStuck() {
        if (stuckPending) return;
        stuckPending = true;
        requestAnimationFrame(function () { stuckPending = false; stuck(); });
    }
    // `scroll` does not bubble: capture, from every scroller and the document.
    document.addEventListener('scroll', scheduleStuck, { capture: true, passive: true });

    // The scrollers round an element, nearest first, ending with the document (null).
    function scrollersOf(el) {
        var list = [];
        for (var p = el.parentElement; p && p !== document.body && p !== document.documentElement; p = p.parentElement) {
            var down = ui._.scroller(p, 'y'), across = ui._.scroller(p, 'x');
            if (down || across) list.push({ el: p, down: down, across: across });
        }
        list.push({ el: null, down: true, across: true });
        return list;
    }

    // Whether a box that sticks or is fixed, and does not hold `el`, is painted over the point.
    function coveredAt(el, x, y) {
        var hit = document.elementFromPoint(x, y);
        for (var p = hit; p && p !== document.documentElement; p = p.parentElement) {
            var position = getComputedStyle(p).position;
            if (position === 'sticky' || position === 'fixed') return !p.contains(el);
        }
        return false;
    }

    // The keyboard's focus, and only when a box that sticks is over the element and there is room
    // between the parts for it: a click, a tap and an element taller than the free band are left
    // where they are.
    function clear(el) {
        if (!el.isConnected || !ui._.keyboardFocus(el)) return;
        var style = getComputedStyle(el), zoom = ui._.zoomOf(el);
        var top = (parseFloat(style.scrollMarginTop) || 0) * zoom, bottom = (parseFloat(style.scrollMarginBottom) || 0) * zoom;
        // Sideways a browser does not scroll at all for an element of which a small part shows.
        var left = (parseFloat(style.scrollMarginLeft) || 0) * zoom, right = (parseFloat(style.scrollMarginRight) || 0) * zoom;
        if (!top && !bottom && !left && !right) return;
        var scrollers = scrollersOf(el);
        // A pass moves the element in each scroller that has a part over it, nearest first. What is over it is
        // found by what is painted, and nothing is painted outside the viewport: a part of an inner scroller that
        // an outer scroll brings into view is found by the next pass, so the passes go on until one moves nothing.
        for (var pass = 0; pass < scrollers.length; pass++) {
            var moved = false;
            for (var i = 0; i < scrollers.length; i++) {
                var scroller = scrollers[i].el, rect = el.getBoundingClientRect(), edge, z = 1;
                if (scroller) {
                    var box = scroller.getBoundingClientRect();
                    z = ui._.zoomOf(scroller);
                    edge = { top: box.top + scroller.clientTop * z, bottom: box.top + (scroller.clientTop + scroller.clientHeight) * z,
                             left: box.left + scroller.clientLeft * z, right: box.left + (scroller.clientLeft + scroller.clientWidth) * z };
                } else {
                    edge = { top: 0, bottom: document.documentElement.clientHeight, left: 0, right: document.documentElement.clientWidth };
                }
                var by = 0, across = 0;
                // A pixel of play: a sub-pixel overlap of a fractional layout is not worth a scroll.
                if (scrollers[i].down && (top || bottom) && rect.height <= edge.bottom - edge.top - top - bottom) {
                    var x = Math.min(Math.max(rect.left, 0) + Math.min(rect.width / 2, 8), document.documentElement.clientWidth - 1);
                    if (rect.top < edge.top + top - 1) {
                        if (coveredAt(el, x, Math.min(Math.max(rect.top, edge.top) + 1, rect.bottom - 1))) by = rect.top - (edge.top + top);
                    } else if (rect.bottom > edge.bottom - bottom + 1) {
                        if (coveredAt(el, x, Math.max(Math.min(rect.bottom, edge.bottom) - 1, rect.top + 1))) by = rect.bottom - (edge.bottom - bottom);
                    }
                }
                if (scrollers[i].across && (left || right) && rect.width <= edge.right - edge.left - left - right) {
                    var y = Math.min(Math.max(rect.top, 0) + Math.min(rect.height / 2, 8), document.documentElement.clientHeight - 1);
                    if (rect.left < edge.left + left - 1) {
                        if (coveredAt(el, Math.min(Math.max(rect.left, edge.left) + 1, rect.right - 1), y)) across = rect.left - (edge.left + left);
                    } else if (rect.right > edge.right - right + 1) {
                        if (coveredAt(el, Math.max(Math.min(rect.right, edge.right) - 1, rect.left + 1), y)) across = rect.right - (edge.right - right);
                    }
                }
                if (!by && !across) continue;
                moved = true;
                if (scroller) scroller.scrollBy({ top: by / z, left: across / z, behavior: 'instant' });
                else window.scrollBy({ top: by, left: across, behavior: 'instant' });
            }
            if (!moved) break;
        }
    }

    document.addEventListener('focusin', function (e) {
        var el = e.target;
        if (!(el instanceof Element)) return;
        // After the browser's own scroll, which follows the event, and a field's scroll to its caret after that.
        requestAnimationFrame(function () { requestAnimationFrame(function () { clear(el); }); });
    });

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 29-time.js ──────────────────────────────────────────────── */
/* ── Relative time and countdowns ─────────────────────────────────────────────
   A `<time>` the app wrote, kept current: how long ago it was, or how long is left.

     <time datetime="2026-11-08T14:05:00Z" data-relative
           data-tip="8 Nov 2026, 15:05"
           data-seconds="just now"
           data-minutes-one="{n} minute ago" data-minutes="{n} minutes ago"
           data-hours="{n} h ago" data-days="{n} days ago">8 Nov 2026, 15:05</time>

     <time datetime="2026-11-08T14:35:00Z" data-countdown
           data-minutes="{n} min left" data-seconds="{n} s left">30 min left</time>

   THE WORDS ARE THE APP'S. Each unit the element shows has a format of the app's —
   `data-seconds`, `data-minutes`, `data-hours`, `data-days`, `data-weeks`,
   `data-months`, `data-years` — and the script picks the unit and puts the number
   where the format says `{n}`, formatted for the nearest `lang`. A format may also
   name a plural category of that language, `data-minutes-one`, `-two`, `-few`,
   `-many` or `-zero`, chosen through `Intl.PluralRules`; the bare attribute is every
   other number. A format without `{n}` is shown as it is. The script writes nothing
   else: a unit with no format is counted in the next smaller unit that has one, and
   an element with no formats at all is left as the app wrote it.

   The text the app wrote inside is what a reader sees before the script runs, and
   what a page without it keeps. The absolute time is the app's too — `data-tip` or
   `title` on the element. The element holds its text and nothing else: the script
   writes it into the element's own text node, so a Blazor render that leaves the
   text alone leaves the script's alone, and one that changes it is answered at once.

   A relative time counts whole units since, rounded down: "1 minute" from 60
   seconds to 119. A time still ahead reads as no time at all until it passes — a
   server clock a little ahead of the reader's. A countdown counts whole units left,
   also rounded down, but never to zero before it is zero: under the smallest unit it
   shows 1. When it reaches zero it shows 0 and dispatches a bubbling
   `sedna-countdown-end` with `detail.until`, the `datetime` it ended at — once per
   element and `datetime`, so a countdown already over when it is found reports it
   too, and one moved later starts again. From then the element carries `data-ended`,
   and shows the app's `data-over` in place of the 0 where it has one.

   One timer serves every element on the page. It sleeps until the soonest moment any
   of them changes — the next whole unit, or the next unit taking over — and not at
   all while the page is hidden; showing the page brings every element up to date,
   and a countdown that ended meanwhile dispatches then. Elements a render adds, and
   a `datetime`, a format or a `lang` a render changes, are picked up as they land.
   No member: the markup is the whole API. */
(function (ui) {

    var SECOND = 1000, MINUTE = 60 * SECOND, HOUR = 60 * MINUTE, DAY = 24 * HOUR;

    /* The units, smallest first. A unit takes over at its own length, so a month is
       thirty days and a year 365: what reads as "3 months" does not need a calendar. */
    var UNITS = [
        { name: 'seconds', size: SECOND },
        { name: 'minutes', size: MINUTE },
        { name: 'hours', size: HOUR },
        { name: 'days', size: DAY },
        { name: 'weeks', size: 7 * DAY },
        { name: 'months', size: 30 * DAY },
        { name: 'years', size: 365 * DAY }
    ];
    var CATEGORIES = ['zero', 'one', 'two', 'few', 'many'];
    var SELECTOR = 'time[data-relative], time[data-countdown]';

    /* The longest the timer sleeps. Every element would be correct without it; it keeps
       a timer inside what setTimeout can hold, and a page woken from sleep is put right
       by `visibilitychange` anyway. */
    var LONGEST = HOUR;

    var timer = 0;
    var shown = new WeakMap();
    var ended = new WeakMap();
    var formats = Object.create(null);

    /* The formatters for a language, made once. A language the browser does not know
       falls back to its own. */
    function intl(locale) {
        var key = locale || '';
        if (formats[key]) return formats[key];
        var made = {};
        try { made.number = new Intl.NumberFormat(locale || undefined); }
        catch (e) { made.number = new Intl.NumberFormat(); }
        try { made.plural = new Intl.PluralRules(locale || undefined); }
        catch (e) { made.plural = new Intl.PluralRules(); }
        formats[key] = made;
        return made;
    }

    function natural(ms) {
        var i = UNITS.length - 1;
        while (i > 0 && UNITS[i].size > ms) i--;
        return i;
    }

    function has(el, i) { return el.hasAttribute('data-' + UNITS[i].name); }

    /* The unit a span is counted in: its own when the app gave it a format, else the
       next smaller one that has one, else the smallest larger one. -1 for none. */
    function unitFor(el, ms) {
        var start = natural(ms), i;
        for (i = start; i >= 0; i--) if (has(el, i)) return i;
        for (i = start + 1; i < UNITS.length; i++) if (has(el, i)) return i;
        return -1;
    }

    function text(el, unit, n) {
        var host = el.closest('[lang]');
        var tools = intl(host ? host.getAttribute('lang') : '');
        var name = 'data-' + UNITS[unit].name;
        var format = null;
        var category = tools.plural.select(n);
        if (CATEGORIES.indexOf(category) >= 0) format = el.getAttribute(name + '-' + category);
        if (format === null) format = el.getAttribute(name);
        return format.split('{n}').join(tools.number.format(n));
    }

    /* What an element shows now, and how long until that changes. */
    function measure(el, now) {
        var at = Date.parse(el.getAttribute('datetime') || '');
        if (isNaN(at)) return null;
        var countdown = el.hasAttribute('data-countdown');
        var ms = countdown ? at - now : now - at;
        var ahead = 0;
        if (ms < 0) { ahead = -ms; ms = 0; }

        var unit = unitFor(el, ms);
        if (unit < 0) return null;
        var size = UNITS[unit].size;
        var n, wait;

        if (countdown) {
            n = ms > 0 ? Math.max(1, Math.floor(ms / size)) : 0;
            // The count drops as the span falls below a whole unit, and the unit changes
            // as it falls below the one in use: a millisecond past each. Under the last
            // whole unit the next change is the end itself, on the dot.
            wait = ms <= 0 ? Infinity : Math.floor(ms / size) === 0 ? ms : ms % size + 1;
            var floor = UNITS[natural(ms)].size;
            if (ms > floor) wait = Math.min(wait, ms - floor + 1);
        } else {
            n = Math.floor(ms / size);
            wait = size - ms % size;
            var next = natural(ms) + 1;
            if (next < UNITS.length) wait = Math.min(wait, UNITS[next].size - ms);
            wait += ahead;
        }

        var over = countdown && ms === 0;
        return { text: over && el.hasAttribute('data-over') ? el.getAttribute('data-over') : text(el, unit, n), wait: wait, over: over };
    }

    /* Into the element's own text node, so the node Blazor rendered stays the node it
       holds; any further text nodes are emptied rather than removed, for the same
       reason. */
    function write(el, value) {
        shown.set(el, value);
        var first = null;
        for (var node = el.firstChild; node; node = node.nextSibling) {
            if (node.nodeType !== 3) continue;
            if (!first) first = node;
            else if (node.nodeValue) node.nodeValue = '';
        }
        if (!first) el.appendChild(document.createTextNode(value));
        else if (first.nodeValue !== value) first.nodeValue = value;
    }

    function update() {
        clearTimeout(timer);
        timer = 0;
        if (document.visibilityState === 'hidden') return;

        var now = Date.now(), soonest = Infinity, done = [];
        var all = document.querySelectorAll(SELECTOR);
        for (var i = 0; i < all.length; i++) {
            var el = all[i], m = measure(el, now);
            if (!m) continue;
            write(el, m.text);
            if (el.hasAttribute('data-ended') !== m.over) el.toggleAttribute('data-ended', m.over);
            if (m.over) {
                var until = el.getAttribute('datetime');
                if (ended.get(el) !== until) { ended.set(el, until); done.push(el); }
            } else {
                ended.delete(el);
            }
            if (m.wait < soonest) soonest = m.wait;
        }
        if (soonest !== Infinity) timer = setTimeout(update, Math.min(soonest, LONGEST));

        for (var j = 0; j < done.length; j++) {
            done[j].dispatchEvent(new CustomEvent('sedna-countdown-end', {
                bubbles: true,
                detail: { until: done[j].getAttribute('datetime') }
            }));
        }
    }

    /* Which mutations concern a timed element. The script's own writes come back as
       mutations too, and are recognised by the text it wrote. */
    function concerns(records) {
        for (var i = 0; i < records.length; i++) {
            var r = records[i], t = r.target;
            if (r.type === 'characterData') {
                var el = t.parentNode;
                if (el && el.nodeType === 1 && el.matches(SELECTOR) && t.nodeValue !== shown.get(el)
                    && t.nodeValue !== '') return true;
            } else if (r.type === 'attributes') {
                if (r.attributeName === 'lang' || (t.matches && t.matches(SELECTOR))) return true;
            } else {
                for (var j = 0; j < r.addedNodes.length; j++) {
                    var node = r.addedNodes[j];
                    if (node.nodeType !== 1) continue;
                    if (node.matches(SELECTOR) || node.querySelector(SELECTOR)) return true;
                }
                if (t.nodeType === 1 && t.matches(SELECTOR)) return true;
            }
        }
        return false;
    }

    function watch() {
        update();
        var names = ['datetime', 'data-relative', 'data-countdown', 'data-over', 'lang'];
        for (var i = 0; i < UNITS.length; i++) {
            names.push('data-' + UNITS[i].name);
            for (var c = 0; c < CATEGORIES.length; c++) names.push('data-' + UNITS[i].name + '-' + CATEGORIES[c]);
        }
        new MutationObserver(function (records) {
            if (concerns(records)) update();
        }).observe(document.documentElement, {
            childList: true, subtree: true, characterData: true,
            attributes: true, attributeFilter: names
        });
    }

    document.addEventListener('visibilitychange', update);
    window.addEventListener('pageshow', update);

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);

/* ── 29-viewport.js ──────────────────────────────────────────────── */
/* ── A stuck viewport on iOS ─────────────────────────────────────────────────
   Safari on iOS 26 can leave the visual viewport offset after the page has scrolled to
   its end and back, or after the keyboard has closed: `visualViewport.offsetTop` stays
   above zero, and every fixed and sticky element — the bottom bar, a floating button, the
   sticky header of `.layout--flow` — is drawn that far from where it belongs, in the
   middle of the content. It is WebKit's fault and an open bug there; nothing in the
   stylesheet causes or can undo it.

   The visual viewport can also stay shorter than the window after the keyboard has
   gone, which shifts the same elements the same way. Either is the fault.

   Scrolling the document by a pixel and back makes Safari compute the viewport again —
   confirmed on an iPhone by an app that ships this nudge itself.
   This does that, once per occurrence, and only where it can be this fault: a page in
   `.layout--flow`, at phone width, with the visual viewport still offset after things
   settled, nothing focused that has a keyboard, and no pinch zoom — a reader who zoomed
   in has offset the viewport on purpose. Anywhere else it does nothing. */
(function () {

    var timer = 0, nudged = false;

    function typing() {
        var a = document.activeElement;
        return !!a && (a.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(a.tagName));
    }

    function check() {
        var vv = window.visualViewport;
        if (!window.matchMedia('(max-width: 35rem)').matches || !document.querySelector('.layout--flow')) return;
        var shifted = vv.offsetTop > 0.5 || window.innerHeight - vv.height > 1;
        if (!shifted) { nudged = false; return; }
        if (nudged || typing() || Math.abs(vv.scale - 1) > 0.01) return;
        nudged = true;
        window.scrollBy(0, 1);
        // A timer and not a frame: a frame waits on a page that is not being painted.
        setTimeout(function () { window.scrollBy(0, -1); }, 50);
    }

    function settle() {
        clearTimeout(timer);
        timer = setTimeout(check, 150);
    }

    window.addEventListener('scroll', settle, { passive: true });
    window.addEventListener('resize', settle);
    document.addEventListener('focusout', settle);
    window.visualViewport.addEventListener('resize', settle);
    window.visualViewport.addEventListener('scroll', settle);

})();

/* ── 30-markdown.js ──────────────────────────────────────────────── */
/* ── Markdown editor ─────────────────────────────────────────────────────────
   Toolbar + textarea + live preview inside one .md-editor root. Blazor owns the
   value through the textarea's two-way @bind (@bind:event="oninput"); every edit — a
   toolbar command, a shortcut, a pasted link — reaches the textarea as an `input` event,
   which is the whole of its conversation with .NET.

   This part is the wiring: it finds the pieces of an editor, switches its view, keeps the
   preview and the counts current and runs full-screen. The commands, the keyboard and the
   paste and drop of files are 32-markdown-edit.js; the renderer is 31-markdown-render.js.

   init() is idempotent per editor, since Blazor re-renders its host. Call it with no
   argument to wire every .md-editor in the document, with a container to wire the ones
   inside it, or with an editor to wire exactly that one — an app renders editors and
   then calls init(), and does not have to know how many there are or hold a reference
   to each. From C#: ISednaUi.InitMarkdownAsync().

   The markup the app writes (all of it the app's — nothing here draws an element):

     .md-editor [data-md-view="write|preview|split"]
       toolbar     buttons with data-md-cmd="…"; radios with data-md-tab="write|preview|split"
       textarea    [data-md-input]
       preview     [data-md-preview]
       [data-md-count="words|characters|lines"]   a number, filled in as the text changes;
                                                   here or elsewhere in the same .form-field
       [data-md-file-notice]                       shown when a pasted or dropped file is not taken

   insert() puts the app's own text at the caret — from C#, ISednaUi.InsertMarkdownAsync().
   An image is `![description](address)`; the same syntax with the address of a video file
   — .mp4, .m4v, .mov, .webm or .ogv — is a video the browser plays, with controls. An app
   that uploads a picture inserts that text, with the address it uploaded to.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var md = ui.md = ui.md || {};

    /* Counter for the per-editor radio group name. Private. */
    md._seq = 0;

    md.init = function (root) {
        root = root === undefined || root === null || root === document ? document : ui._.el(root);
        if (!root) return;
        // An editor initialises itself; anything else initialises the editors
        // inside it. Each one is wired against its OWN root, so two editors on a
        // page get separate radio groups and separate listeners — which they would
        // not if a shared container were treated as the root.
        var editors = root.matches && root.matches('.md-editor')
            ? [root]
            : root.querySelectorAll('.md-editor');

        for (var i = 0; i < editors.length; i++) md._initOne(editors[i]);
    };

    // How many words, characters (code points) and lines a text holds.
    function counts(text) {
        var chars = 0, words = 0, inWord = false;
        for (var i = 0; i < text.length; i++) {
            var code = text.charCodeAt(i);
            if (code >= 0xdc00 && code <= 0xdfff) continue;
            chars++;
            var space = code === 32 || (code >= 9 && code <= 13) || code === 0xa0 || code === 0x2028 || code === 0x2029;
            if (space) inWord = false;
            else if (!inWord) { inWord = true; words++; }
        }
        return { words: words, characters: chars, lines: text ? text.split('\n').length : 0 };
    }

    /* The one place the script turns a string into markup, named as a contract.

       `md.render` writes every character it outputs itself — text and attribute values
       escaped, an address through ui._.safeHref(), a tag from a fixed list — so what it
       returns is trusted, and the policy below says so to the browser: the Trusted Types
       policy `sedna-ui-markdown`, whose createHTML is the render. An app that enforces
       Trusted Types lists the name in its `trusted-types` directive and nothing else is
       needed; the preview never touches `innerHTML` of a live element with a string.

       The rendered markup is parsed in a detached <template>, then settled into the
       preview one top-level block at a time: the blocks the text left alone are the same
       nodes afterwards, so a playing video, a scrolled code block and a selection inside
       a paragraph survive the typing that happens beside them. */
    var policy = null;
    md.policyName = 'sedna-ui-markdown';
    function trusted(source) {
        if (!policy) policy = window.trustedTypes.createPolicy(md.policyName, { createHTML: md.render });
        return policy.createHTML(source);
    }

    md._paint = function (host, source) {
        var template = document.createElement('template');
        template.innerHTML = trusted(source);
        var next = Array.prototype.slice.call(template.content.childNodes);
        var old = Array.prototype.slice.call(host.childNodes);

        // The blocks the two share at the start and at the end stay as they are.
        var head = 0;
        while (head < old.length && head < next.length && old[head].isEqualNode(next[head])) head++;
        var tail = 0;
        while (tail < old.length - head && tail < next.length - head
            && old[old.length - 1 - tail].isEqualNode(next[next.length - 1 - tail])) tail++;

        var after = old[old.length - tail] || null;
        for (var i = head; i < old.length - tail; i++) host.removeChild(old[i]);
        for (var j = head; j < next.length - tail; j++) host.insertBefore(next[j], after);
    };

    /* One editor. Private: init() is the entry point. */
    md._initOne = function (root) {
        if (!root) return;
        // Wired already: what a render may have replaced is taken again, and a value set from
        // code since reaches the preview and the counts.
        if (root._mdTake) { root._mdTake(); return; }
        if (!root.querySelector('[data-md-input]')) return;
        root.dataset.mdReady = '1';
        var ta = null, preview = null;

        var timer = 0;
        var rendered = null;

        // The preview shows what the text says, but only while it is on screen: in the Write
        // view it is hidden, and rendering it on every key would be work nobody sees. Every
        // way into a view that shows it — the radios, an app writing `data-md-view` — ends in
        // renderPreview(), which does nothing when the text is the one already drawn.
        var showing = function () { return (root.getAttribute('data-md-view') || 'write') !== 'write'; };
        var renderPreview = function (force) {
            clearTimeout(timer);
            if (!preview || (!force && !showing()) || ta.value === rendered) return;
            rendered = ta.value;
            md._paint(preview, ta.value);
        };
        var update = function () {
            // A long text is rendered once the reader pauses, so typing never waits on it.
            if (ta.value.length > 30000 && showing()) {
                clearTimeout(timer);
                timer = setTimeout(renderPreview, 120);
            } else {
                renderPreview();
            }
            // The counts stand in the editor or in the hint line of the field it is in.
            var numbers = (root.closest('.form-field') || root).querySelectorAll('[data-md-count]');
            if (numbers.length) {
                var c = counts(ta.value);
                for (var i = 0; i < numbers.length; i++) {
                    var kind = numbers[i].getAttribute('data-md-count');
                    if (Object.prototype.hasOwnProperty.call(c, kind)) numbers[i].textContent = String(c[kind]);
                }
            }
        };

        // The Write/Preview switch is a .segmented control, so it is a radio
        // group: the checked state comes from the platform and CSS draws it with
        // :has(input:checked). Nothing here toggles a class.
        //
        // The radios need a shared `name` to be one group, and it has to be unique
        // per editor or two editors on a page fight over one selection. Assigned
        // here rather than in the markup, because only this code knows how many
        // roots exist.
        var group = 'sedna-md-view-' + (++md._seq);
        var takeViews = function () {
            var current = root.getAttribute('data-md-view') || 'write';
            root.querySelectorAll('input[data-md-tab]').forEach(function (r) {
                if (r.name === group) return;
                r.name = group;
                r.checked = r.getAttribute('data-md-tab') === current;
            });
        };

        // Switches the view. The height is carried between panes (both are
        // resize:vertical), reading the visible one before the flip. The preview then fills
        // the same box and scrolls internally instead of ballooning its host on long text,
        // and a manual resize in either pane sticks across the switch. Side by side, the
        // grid gives both the height the textarea has. A textarea that grows with its text
        // takes a height back only from a preview the reader resized: any other would end
        // the growing.
        var takeHeight = function () {
            if (!preview || !preview.offsetHeight) return;
            if (getComputedStyle(ta).fieldSizing === 'content' && (!carried || preview.offsetHeight === carried)) return;
            ta.style.height = preview.offsetHeight + 'px';
        };
        var carried = 0;
        var setView = function (view) {
            var was = root.getAttribute('data-md-view') || 'write';
            if (view === was) return;
            if (view === 'preview') {
                renderPreview(true);
                if (preview && was === 'write') preview.style.height = ta.offsetHeight + 'px';
            } else if (view === 'split') {
                renderPreview(true);
                if (preview) preview.style.height = '';
                if (was === 'preview') takeHeight();
            } else {
                if (was === 'preview') takeHeight();
            }
            root.setAttribute('data-md-view', view);
            // Read back rather than taken from the textarea: the preview has a least height.
            if (view === 'preview' && preview) carried = preview.offsetHeight;
        };

        root.addEventListener('click', function (e) {
            var cmdBtn = e.target.closest('[data-md-cmd]');
            if (!cmdBtn || !root.contains(cmdBtn)) return;
            e.preventDefault();
            var cmd = cmdBtn.getAttribute('data-md-cmd');
            if (cmd === 'fullscreen') md._fullscreen(root, cmdBtn);
            else md.apply(ta, cmd);
        });

        root.addEventListener('change', function (e) {
            var radio = e.target.closest('input[data-md-tab]');
            if (!radio || !root.contains(radio) || !radio.checked) return;
            setView(radio.getAttribute('data-md-tab'));
        });

        // Side by side, the preview follows the textarea: the same share of the way down.
        var follow = function () {
            if (!preview || root.getAttribute('data-md-view') !== 'split') return;
            var from = ta.scrollHeight - ta.clientHeight, to = preview.scrollHeight - preview.clientHeight;
            if (from > 0 && to > 0) preview.scrollTop = ta.scrollTop / from * to;
        };

        // A view written by the app, not chosen with the radios, reaches the preview the same way.
        new MutationObserver(function () { renderPreview(); })
            .observe(root, { attributes: true, attributeFilter: ['data-md-view'] });

        // The textarea and the preview as they are now: a render can replace either.
        root._mdTake = function () {
            var input = root.querySelector('[data-md-input]'), shown = root.querySelector('[data-md-preview]');
            if (shown !== preview) { preview = shown; rendered = null; }
            if (input && input !== ta) {
                ta = input;
                ta.addEventListener('scroll', follow);
                ta.addEventListener('input', update);
                md._wire(root, ta);
            }
            takeViews();
            update();
        };
        root._mdTake();
    };

    // Full-screen: the editor fills the window, and the page behind it is inert, so
    // neither the keyboard nor a screen reader reaches what the editor covers. The root
    // keeps its place in the document; `data-md-fullscreen` is what the stylesheet draws. An
    // editor a render removes while it is full-screen leaves full-screen, or the page it
    // covered would stay inert.
    md._fullscreen = function (root, button, on) {
        var is = root.hasAttribute('data-md-fullscreen');
        if (on === undefined) on = !is;
        if (on === is) return;
        var ta = root.querySelector('[data-md-input]');
        var preview = root.querySelector('[data-md-preview]');
        var held = root._mdInert || [];
        if (root._mdUnwatch) { root._mdUnwatch(); root._mdUnwatch = null; }
        if (on) {
            if (ui._.layer) root._mdUnwatch = ui._.layer.whenGone(root, function () { md._fullscreen(root, null, false); });
            // The panes keep the heights they were resized to; full-screen sets its own.
            root._mdHeights = [ta && ta.style.height, preview && preview.style.height];
            if (ta) ta.style.height = '';
            if (preview) preview.style.height = '';
            for (var node = root; node.parentElement; node = node.parentElement) {
                var kids = node.parentElement.children;
                for (var i = 0; i < kids.length; i++) {
                    if (kids[i] !== node && !kids[i].inert && !/^(HEAD|SCRIPT|STYLE|LINK|TEMPLATE)$/.test(kids[i].tagName)) {
                        kids[i].inert = true;
                        held.push(kids[i]);
                    }
                }
            }
            root._mdInert = held;
            root.setAttribute('data-md-fullscreen', '');
        } else {
            root.removeAttribute('data-md-fullscreen');
            held.forEach(function (el) { el.inert = false; });
            root._mdInert = [];
            if (root._mdHeights) {
                if (ta) ta.style.height = root._mdHeights[0] || '';
                if (preview) preview.style.height = root._mdHeights[1] || '';
            }
        }
        root.querySelectorAll('[data-md-cmd="fullscreen"]').forEach(function (b) {
            b.setAttribute('aria-pressed', on ? 'true' : 'false');
        });
        if (ta) ta.focus();
    };

})(window.sednaUi);

/* ── 31-markdown-render.js ──────────────────────────────────────────────── */
/* ── Markdown → HTML ─────────────────────────────────────────────────────────
   `sednaUi.md.render(source)` — the library's own Markdown renderer, which the editor's
   preview and any page showing authored prose use. A part of its own so the editor's wiring
   (30-markdown.js) and its commands (32-markdown-edit.js) stay short; it needs nothing
   from them but the `md` object, which it creates when it comes first.

   What it reads (CommonMark with the GitHub extensions an editor's author expects):

     blocks   paragraphs, ATX and setext headings, blockquotes (nested, with anything
              inside), bullet and numbered lists (nested, tight and loose, a numbered
              list's first number), task lists, fenced code (``` and ~~~, with a
              language), indented code, horizontal rules, tables with alignment
     inline   emphasis, strong, both, ~~strikethrough~~, `code` (with backticks inside),
              links with a title, <autolinks>, bare http(s):// and www. addresses,
              images and videos, link and image references, hard and soft line breaks,
              backslash escapes, character references

   What it does not read, and why:

     raw HTML          Every `<` is text. The preview is a security boundary, and an
                       allow-list of tags is a sanitiser's job, done on the server.
     footnotes, definition lists, math, emoji codes, heading ids, front matter
                       Not CommonMark; each needs markup or an id the page may not have.
     link reference definitions that span lines

   Every string that reaches the output is built here: text and attribute values go through
   esc(), an address through ui._.safeHref(), and what is left — a tag, a class, `align`,
   `start` — is written from a fixed list. Nothing the source says is ever placed as markup.

   The parse is two phases. The blocks are found first, as plain objects holding their raw
   text; the inline syntax of each is read only when the HTML is written, so a reference
   defined below a paragraph still reaches it.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var md = ui.md = ui.md || {};

    // How deep blockquotes and lists nest before the rest is read as plain text, so a
    // line of ten thousand ">" cannot exhaust the stack.
    var MAX_DEPTH = 24;

    // A reference's label ends at 999 characters, as CommonMark has it.
    var MAX_LABEL = 999;

    // What the source may cost beyond reading it once. A link's destination is scanned from each
    // "](" that has one, and the scan of a destination that never ends is paid for out of the
    // work of the whole source: `WORK_PER_CHAR` steps for each character, and `WORK_FLOOR` for a
    // short source. A link's title and a `<…>` destination are read out of the same work. The rows of
    // a table that are shorter than its header are padded with empty cells, up to one cell for each
    // character of the source in the whole document and never fewer than `PAD_FLOOR`. A reference's
    // destination and title are written once for each use of it, up to `EXPANSION` times the source
    // and never less than `EXPANSION_FLOOR` characters.
    var WORK_PER_CHAR = 32;
    var WORK_FLOOR = 4096;
    var PAD_FLOOR = 40000;
    var EXPANSION = 2;
    var EXPANSION_FLOOR = 1048576;

    var NAMED = {
        amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: ' ', copy: '©', reg: '®',
        trade: '™', hellip: '…', mdash: '—', ndash: '–', lsquo: '‘', rsquo: '’',
        ldquo: '“', rdquo: '”', laquo: '«', raquo: '»', bull: '•', middot: '·',
        times: '×', divide: '÷', deg: '°', plusmn: '±', euro: '€', pound: '£',
        yen: '¥', cent: '¢', sect: '§', para: '¶', larr: '←', rarr: '→',
        uarr: '↑', darr: '↓', harr: '↔', ne: '≠', le: '≤', ge: '≥'
    };

    var ESCAPABLE = /[!-\/:-@\[-`{-~]/;
    var PUNCT = /[!-\/:-@\[-`{-~\p{P}\p{S}]/u;
    var ENTITY = /&(#[xX][0-9a-fA-F]{1,6}|#[0-9]{1,7}|[A-Za-z][A-Za-z0-9]{1,31});/;
    var BLANK = /^\s*$/;

    var RE_FENCE = /^( {0,3})(`{3,}|~{3,})(.*)$/;
    var RE_ATX_OPEN = /^ {0,3}(#{1,6})([ \t]|$)/;
    var RE_HR = /^ {0,3}([-*_])(?:[ \t]*\1){2,}[ \t]*$/;
    var RE_QUOTE = /^ {0,3}>/;
    var RE_SETEXT = /^ {0,3}(=+|-+)[ \t]*$/;
    var RE_LIST = /^( {0,3})([-+*]|(\d{1,9})([.)]))( +|$)(.*)$/;
    var RE_DEF = /^ {0,3}\[((?:[^\]\\]|\\.)+)\]:[ \t]*(<[^<>\n]*>|[^\s<]\S*)(?:[ \t]+("(?:[^"\\]|\\.)*"|'(?:[^'\\]|\\.)*'|\((?:[^()\\]|\\.)*\)))?[ \t]*$/;
    var RE_DELIM_CELL = /^:?-+:?$/;

    // A character reference or a backslash escape, in one pass, so `\&amp;` stays an ampersand
    // followed by "amp;" instead of being decoded after it was escaped.
    var RE_UNESC = /\\([!-\/:-@\[-`{-~])|&(#[xX][0-9a-fA-F]{1,6}|#[0-9]{1,7}|[A-Za-z][A-Za-z0-9]{1,31});/g;

    function esc(s) {
        return s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function entity(name) {
        if (name.charAt(0) === '#') {
            var hex = name.charAt(1) === 'x' || name.charAt(1) === 'X';
            var code = parseInt(name.slice(hex ? 2 : 1), hex ? 16 : 10);
            if (!code || code > 0x10ffff || (code >= 0xd800 && code <= 0xdfff)) return '�';
            return String.fromCodePoint(code);
        }
        return Object.prototype.hasOwnProperty.call(NAMED, name) ? NAMED[name] : null;
    }

    function unesc(s) {
        return s.replace(RE_UNESC, function (all, ch, ent) {
            if (ch) return ch;
            var v = entity(ent);
            return v === null ? all : v;
        });
    }

    function normLabel(s) { return s.trim().replace(/\s+/g, ' ').toLowerCase(); }

    function expandTabs(line) {
        var m = /^[ \t]+/.exec(line);
        if (!m || m[0].indexOf('\t') === -1) return line;
        var col = 0;
        for (var i = 0; i < m[0].length; i++) col += m[0].charAt(i) === '\t' ? 4 - (col % 4) : 1;
        return new Array(col + 1).join(' ') + line.slice(m[0].length);
    }

    function indentOf(line) {
        var k = 0;
        while (line.charAt(k) === ' ') k++;
        return k;
    }

    function trimStart(s) { return s.replace(/^[ \t]+/, ''); }

    // An ATX heading: up to three spaces, one to six "#", then a space, a tab or the end.
    // The text is cut by hand, once from each end, so a line costs one pass: the closing "#"
    // run is dropped only when a space or a tab precedes it or it is all there is.
    // Returns { n, raw } or null.
    function atxOf(line) {
        var m = RE_ATX_OPEN.exec(line);
        if (!m) return null;
        var s = line.slice(m[0].length), e = s.length, b = 0;
        while (e > 0 && (s.charAt(e - 1) === ' ' || s.charAt(e - 1) === '\t')) e--;
        var k = e;
        while (k > 0 && s.charAt(k - 1) === '#') k--;
        if (k < e && (k === 0 || s.charAt(k - 1) === ' ' || s.charAt(k - 1) === '\t')) {
            e = k;
            while (e > 0 && (s.charAt(e - 1) === ' ' || s.charAt(e - 1) === '\t')) e--;
        }
        while (b < e && (s.charAt(b) === ' ' || s.charAt(b) === '\t')) b++;
        return { n: m[1].length, raw: s.slice(b, e) };
    }

    // ── Media ────────────────────────────────────────────────────────────────
    // `alt`, `url` and `title` are raw here. The source is kept only when it is http, https
    // or relative — no scheme before its first / ? or # — and an image whose source is not
    // kept is its description, as text.
    function mediaHtml(alt, url, title) {
        if (!/^(https?:|[^:\/?#]*(?:[\/?#]|$))/i.test(url.trim())) return esc(alt);
        url = url.trim();
        var t = title === null ? '' : ' title="' + esc(title) + '"';
        if (/\.(mp4|m4v|mov|webm|ogv)$/i.test(url.split(/[?#]/)[0])) {
            return '<video controls preload="metadata" referrerpolicy="no-referrer" src="' + esc(url) + '"' +
                (alt ? ' aria-label="' + esc(alt) + '"' : '') + t + '></video>';
        }
        return '<img src="' + esc(url) + '" alt="' + esc(alt) + '"' + t + ' loading="lazy" referrerpolicy="no-referrer">';
    }

    function linkOpen(url, title) {
        var safe = ui._.safeHref(url) || '#';
        return '<a href="' + esc(safe) + '"' + (title === null ? '' : ' title="' + esc(title) + '"') +
            ' target="_blank" rel="noopener noreferrer">';
    }

    // ── Inline ───────────────────────────────────────────────────────────────

    function isWs(c) { return c === '' || /\s/.test(c); }
    function isPunct(c) { return c !== '' && PUNCT.test(c); }

    function skipWs(src, j) {
        while (j < src.length && /\s/.test(src.charAt(j))) j++;
        return j;
    }

    // "(" destination "title"? ")" — j is at the "(". Null when it is not one.
    function parseTail(src, j, meter) {
        var n = src.length, k, ch, buf = '', dest, title = null;
        j = skipWs(src, j + 1);
        if (src.charAt(j) === '<') {
            for (k = j + 1; k < n; k++) {
                if (--meter.work < 0) return null;
                ch = src.charAt(k);
                if (ch === '\\' && k + 1 < n) { buf += ch + src.charAt(k + 1); k++; continue; }
                if (ch === '>') break;
                if (ch === '<' || ch === '\n') return null;
                buf += ch;
            }
            if (k >= n) return null;
            dest = buf; j = k + 1;
        } else {
            var depth = 0;
            for (k = j; k < n; k++) {
                if (--meter.work < 0) return null;
                ch = src.charAt(k);
                if (ch === '\\' && k + 1 < n && ESCAPABLE.test(src.charAt(k + 1))) { buf += ch + src.charAt(k + 1); k++; continue; }
                if (ch === '(') depth++;
                else if (ch === ')') { if (depth === 0) break; depth--; }
                else if (/\s/.test(ch) || ch < ' ') break;
                buf += ch;
            }
            if (k >= n || depth !== 0) return null;
            dest = buf; j = k;
        }
        var afterDest = j;
        j = skipWs(src, j);
        var c = src.charAt(j);
        if (j > afterDest && (c === '"' || c === "'" || c === '(')) {
            var close = c === '(' ? ')' : c;
            // A title that found no closer of its kind will find none from any later start
            // either: the characters after it are the same ones.
            if (meter.noTitle[close]) return null;
            buf = '';
            for (k = j + 1; k < n; k++) {
                if (--meter.work < 0) return null;
                ch = src.charAt(k);
                if (ch === '\\' && k + 1 < n) { buf += ch + src.charAt(k + 1); k++; continue; }
                if (ch === close) break;
                buf += ch;
            }
            if (k >= n) { meter.noTitle[close] = true; return null; }
            title = unesc(buf);
            j = skipWs(src, k + 1);
        }
        if (src.charAt(j) !== ')') return null;
        return { dest: unesc(dest), title: title, end: j + 1 };
    }

    var AUTOLINK = /<([A-Za-z][A-Za-z0-9+.\-]{1,31}:[^\s<>]*)>/y;
    var EMAIL = /<([A-Za-z0-9.!#$%&'*+\/=?^_`{|}~\-]+@[A-Za-z0-9](?:[A-Za-z0-9\-]{0,61}[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9\-]{0,61}[A-Za-z0-9])?)+)>/y;
    var BARE = /(?:https?:\/\/|www\.)[^\s<]+/iy;
    var ENT_AT = new RegExp(ENTITY.source, 'y');
    var PLAIN = /[^\\`&\n*_~\[\]!<]+/y;
    var PLAIN_NO_URL = /[^\\`&\n*_~\[\]!<hHwW]+/y;

    // A bare address ends before the punctuation that ends the sentence around it, and
    // before a closing parenthesis it did not open. The parentheses are counted once and the
    // end moves left, so a run of ")" costs one pass.
    function trimBare(url) {
        var end = url.length, open = 0, close = 0, k;
        for (k = 0; k < end; k++) {
            var ch = url.charAt(k);
            if (ch === '(') open++;
            else if (ch === ')') close++;
        }
        while (end > 0) {
            var last = url.charAt(end - 1);
            if (/[?!.,:*_~'";]/.test(last)) { end--; continue; }
            if (last === ')' && close > open) { end--; close--; continue; }
            break;
        }
        return url.slice(0, end);
    }

    // The text of a run of nodes, without markup — what an image's `alt` is. Links and images
    // nest as deep as the source brackets, so the walk keeps its own stack of runs.
    function plainOf(nodes) {
        var s = '', stack = [{ list: nodes, at: 0 }];
        while (stack.length) {
            var top = stack[stack.length - 1];
            if (top.at >= top.list.length) { stack.pop(); continue; }
            var nd = top.list[top.at++];
            if (nd.t === 'text') s += nd.v;
            else if (nd.t === 'html') s += nd.p;
            else if (nd.t === 'delim') s += new Array(nd.n + 1).join(nd.ch);
            else if (nd.t === 'link' || nd.t === 'img') stack.push({ list: nd.kids, at: 0 });
        }
        return s;
    }

    // Emphasis, strong and strikethrough, by the CommonMark delimiter rules: a run opens
    // or closes by what is on each side of it, "_" does not open inside a word, and a
    // closer finds the nearest opener of its own kind. A match writes its tags onto the
    // two delimiter nodes (`opens`, `closes`) and kills the delimiters between them, so
    // nothing is spliced and the indices stay valid. The openers still waiting are a stack
    // of node indices: an opener leaves it when its run is used up or a match kills it, so a
    // closer only ever looks at openers that can still be matched.
    function emphasis(nodes) {
        var bottoms = {}, stack = [];
        for (var ci = 0; ci < nodes.length; ci++) {
            var c = nodes[ci];
            if (c.t !== 'delim') continue;
            while (c.close && c.n > 0) {
                var key = c.ch + (c.orig % 3) + (c.open ? 'o' : '');
                var bottom = Object.prototype.hasOwnProperty.call(bottoms, key) ? bottoms[key] : -1;
                var o = null, sp;
                for (sp = stack.length - 1; sp >= 0 && stack[sp] > bottom; sp--) {
                    var d = nodes[stack[sp]];
                    if (d.ch !== c.ch) continue;
                    if (c.ch === '~') { if (d.n === 2 && c.n === 2) { o = d; break; } continue; }
                    if ((d.close || c.open) && (d.orig + c.orig) % 3 === 0 && !(d.orig % 3 === 0 && c.orig % 3 === 0)) continue;
                    o = d; break;
                }
                if (!o) { bottoms[key] = ci - 1; break; }
                var use = c.ch === '~' ? 2 : (o.n >= 2 && c.n >= 2 ? 2 : 1);
                var tag = c.ch === '~' ? 'del' : (use === 2 ? 'strong' : 'em');
                o.n -= use; c.n -= use;
                o.opens = '<' + tag + '>' + o.opens;
                c.closes += '</' + tag + '>';
                for (var k = sp + 1; k < stack.length; k++) nodes[stack[k]].dead = true;
                stack.length = o.n > 0 ? sp + 1 : sp;
            }
            if (c.open && c.n > 0) stack.push(ci);
        }
    }

    function renderInline(nodes, depth) {
        var out = '';
        for (var i = 0; i < nodes.length; i++) {
            var nd = nodes[i];
            switch (nd.t) {
                case 'text': out += esc(nd.v); break;
                case 'html': out += nd.v; break;
                case 'delim': out += nd.closes + new Array(nd.n + 1).join(nd.ch) + nd.opens; break;
                case 'link':
                    // Past the nesting limit a link is its text, so a thousand nested
                    // brackets cannot exhaust the stack.
                    out += depth > MAX_DEPTH ? esc(plainOf(nd.kids))
                        : linkOpen(nd.dest, nd.title) + renderInline(nd.kids, depth + 1) + '</a>';
                    break;
                case 'img': out += mediaHtml(plainOf(nd.kids), nd.dest, nd.title); break;
            }
        }
        return out;
    }

    // A reference's definition for a use of it, while the uses together stay within what the
    // source allows; past that the label is text.
    function used(st, label) {
        var ref = st.refs[label];
        if (!ref || st.written > st.allowed) return undefined;
        // The escaped length is worked out once, the first time the definition is used.
        if (ref.cost === undefined) ref.cost = esc(ref.dest).length + (ref.title === null ? 0 : esc(ref.title).length);
        st.written += ref.cost;
        return st.written > st.allowed ? undefined : ref;
    }

    function inline(src, st) {
        var nodes = [], brackets = [], text = '', i = 0, n = src.length, m;
        // A link cannot hold a link: when one closes, every "[" still open below it is plain
        // text. That is one index — the brackets under it — which falls as the stack pops.
        var inactiveBelow = 0;
        function popBracket() {
            brackets.pop();
            if (inactiveBelow > brackets.length) inactiveBelow = brackets.length;
        }
        var noClose = {};
        var meter = { work: WORK_PER_CHAR * src.length + WORK_FLOOR, noTitle: {} };
        var bare = /https?:\/\/|www\./i.test(src);
        var plain = bare ? PLAIN_NO_URL : PLAIN;

        function flush() {
            if (text) { nodes.push({ t: 'text', v: text }); text = ''; }
        }
        function html(h, p) { flush(); nodes.push({ t: 'html', v: h, p: p || '' }); }
        // The spaces at the end of the text so far, before the break at `at`. They are counted
        // in the source, which holds the same characters, and never more than the text holds:
        // reading the text itself makes the engine join the pieces it was built from into one
        // string on every line break, which is time that grows with the square of the lines.
        function trailingSpaces(at) {
            var k = at;
            while (k > 0 && src.charAt(k - 1) === ' ') k--;
            return Math.min(at - k, text.length);
        }
        function dropTrailing(spaces) {
            if (spaces > 0) text = text.slice(0, text.length - spaces);
        }

        while (i < n) {
            plain.lastIndex = i;
            if ((m = plain.exec(src))) { text += m[0]; i = plain.lastIndex; continue; }
            var c = src.charAt(i);

            if (c === '\\') {
                var nx = src.charAt(i + 1);
                if (nx === '\n') { dropTrailing(trailingSpaces(i)); html('<br>', '\n'); i += 2; continue; }
                if (nx && ESCAPABLE.test(nx)) { text += nx; i += 2; continue; }
                text += c; i++; continue;
            }

            if (c === '\n') {
                var spaces = trailingSpaces(i), hard = spaces >= 2;
                dropTrailing(spaces);
                if (hard) html('<br>', '\n'); else text += '\n';
                i++; continue;
            }

            if (c === '`') {
                var k = i;
                while (src.charAt(k) === '`') k++;
                var len = k - i, found = -1, endRun = 0;
                if (!noClose[len]) {
                    var runs = /`+/g;
                    runs.lastIndex = k;
                    var r;
                    while ((r = runs.exec(src))) {
                        if (r[0].length === len) { found = r.index; endRun = found + len; break; }
                    }
                    if (found === -1) noClose[len] = true;
                }
                if (found === -1) { text += src.slice(i, k); i = k; continue; }
                var code = src.slice(k, found).replace(/\n/g, ' ');
                if (/^ .* $/.test(code) && /[^ ]/.test(code)) code = code.slice(1, -1);
                html('<code>' + esc(code) + '</code>', code);
                i = endRun; continue;
            }

            if (c === '&') {
                ENT_AT.lastIndex = i;
                var em = ENT_AT.exec(src);
                var ch = em ? entity(em[1]) : null;
                if (ch !== null) { text += ch; i += em[0].length; continue; }
                text += c; i++; continue;
            }

            if (c === '*' || c === '_' || c === '~') {
                var e = i;
                while (src.charAt(e) === c) e++;
                var run = e - i;
                if (c === '~' && run !== 2) { text += src.slice(i, e); i = e; continue; }
                var before = i > 0 ? src.charAt(i - 1) : '', after = e < n ? src.charAt(e) : '';
                var left = !isWs(after) && (!isPunct(after) || isWs(before) || isPunct(before));
                var right = !isWs(before) && (!isPunct(before) || isWs(after) || isPunct(after));
                var canOpen = c === '_' ? left && (!right || isPunct(before)) : left;
                var canClose = c === '_' ? right && (!left || isPunct(after)) : right;
                flush();
                nodes.push({ t: 'delim', ch: c, n: run, orig: run, open: canOpen, close: canClose, dead: false, opens: '', closes: '' });
                i = e; continue;
            }

            if (c === '[' || (c === '!' && src.charAt(i + 1) === '[')) {
                var img = c === '!';
                flush();
                nodes.push({ t: 'text', v: img ? '![' : '[' });
                brackets.push({ idx: nodes.length - 1, pos: i + (img ? 2 : 1), img: img });
                i += img ? 2 : 1; continue;
            }

            if (c === ']') {
                var op = brackets.length ? brackets[brackets.length - 1] : null;
                if (!op) { text += c; i++; continue; }
                if (!op.img && brackets.length <= inactiveBelow) { popBracket(); text += c; i++; continue; }
                var res = null, j = i + 1, label = i - op.pos <= MAX_LABEL ? src.slice(op.pos, i) : null;
                if (src.charAt(j) === '(') {
                    var tail = parseTail(src, j, meter);
                    if (tail) res = { dest: tail.dest, title: tail.title, end: tail.end };
                }
                if (!res) {
                    var ref = null, end = j;
                    if (src.charAt(j) === '[') {
                        var close = src.indexOf(']', j + 1);
                        if (close !== -1) {
                            var l2 = close - j - 1 <= MAX_LABEL ? src.slice(j + 1, close) : null;
                            if (l2 !== null) {
                                ref = l2 === '' && label === null ? null : used(st, normLabel(l2 === '' ? label : l2));
                                end = close + 1;
                            }
                        }
                    } else if (label !== null) {
                        ref = used(st, normLabel(label));
                    }
                    if (ref) res = { dest: ref.dest, title: ref.title, end: end };
                }
                if (!res) {
                    popBracket(); text += c; i++; continue;
                }
                flush();
                var kids = nodes.splice(op.idx).slice(1);
                emphasis(kids);
                nodes.push({ t: op.img ? 'img' : 'link', dest: res.dest, title: res.title, kids: kids });
                popBracket();
                if (!op.img) inactiveBelow = brackets.length;
                i = res.end; continue;
            }

            if (c === '<') {
                AUTOLINK.lastIndex = i;
                var am = AUTOLINK.exec(src);
                if (am) {
                    html(linkOpen(am[1], null) + esc(am[1]) + '</a>', am[1]);
                    i += am[0].length; continue;
                }
                EMAIL.lastIndex = i;
                am = EMAIL.exec(src);
                if (am) {
                    html(linkOpen('mailto:' + am[1], null) + esc(am[1]) + '</a>', am[1]);
                    i += am[0].length; continue;
                }
                text += c; i++; continue;
            }

            // h, H, w, W — only reached when the source holds an address at all.
            if (!brackets.length) {
                var prev = i > 0 ? src.charAt(i - 1) : '';
                if (prev === '' || /[\s*_~(]/.test(prev)) {
                    BARE.lastIndex = i;
                    var bm = BARE.exec(src);
                    if (bm) {
                        var url = trimBare(bm[0]);
                        if (url.replace(/^(?:https?:\/\/|www\.)/i, '').length > 0) {
                            var href = /^www\./i.test(url) ? 'http://' + url : url;
                            html(linkOpen(href, null) + esc(url) + '</a>', url);
                            i += url.length; continue;
                        }
                    }
                }
            }
            text += c; i++;
        }
        flush();
        emphasis(nodes);
        return renderInline(nodes, 0);
    }

    // ── Blocks ───────────────────────────────────────────────────────────────

    function splitRow(line) {
        var s = line.trim();
        if (s.charAt(0) === '|') s = s.slice(1);
        if (s.charAt(s.length - 1) === '|' && s.charAt(s.length - 2) !== '\\') s = s.slice(0, -1);
        var cells = [], cur = '';
        for (var i = 0; i < s.length; i++) {
            var ch = s.charAt(i);
            if (ch === '\\' && s.charAt(i + 1) === '|') { cur += '|'; i++; }
            else if (ch === '|') { cells.push(cur.trim()); cur = ''; }
            else cur += ch;
        }
        cells.push(cur.trim());
        return cells;
    }

    function isDelimRow(line) {
        if (line === undefined || line.indexOf('|') === -1 || line.indexOf('-') === -1) return false;
        var cells = splitRow(line);
        for (var i = 0; i < cells.length; i++) if (!RE_DELIM_CELL.test(cells[i])) return false;
        return true;
    }

    function isTableStart(line, next) {
        return line !== undefined && line.indexOf('|') !== -1 && indentOf(line) < 4 && isDelimRow(next) &&
            splitRow(line).length === splitRow(next).length;
    }

    // Whether a line begins a block that ends the paragraph or the list item above it.
    // `lazy`: any list marker ends it; otherwise only the ones that may interrupt a
    // paragraph — a bullet, or a number that is 1 — and only with text after them.
    function startsBlock(line, lazy) {
        if (indentOf(line) >= 4) return false;
        if (RE_FENCE.test(line) || atxOf(line) || RE_HR.test(line) || RE_QUOTE.test(line)) return true;
        var m = RE_LIST.exec(line);
        if (!m) return false;
        if (lazy) return true;
        if (!m[6].trim()) return false;
        return !m[3] || +m[3] === 1;
    }

    // Whether the first block `lines` hold is a paragraph — what parseBlocks would make of
    // them, without making it. Reference definitions make no block, so they are passed over.
    function startsParagraph(lines) {
        var n = lines.length, m;
        for (var i = 0; i < n; i++) {
            var line = lines[i];
            if (BLANK.test(line)) continue;
            if (indentOf(line) >= 4) return false;
            if ((m = RE_FENCE.exec(line)) && !(m[2].charAt(0) === '`' && m[3].indexOf('`') !== -1)) return false;
            if (atxOf(line) || RE_HR.test(line) || RE_QUOTE.test(line) || RE_LIST.test(line)) return false;
            if (isTableStart(line, lines[i + 1])) return false;
            if (RE_DEF.test(line)) continue;
            for (var j = i + 1; j < n; j++) {
                var pl = lines[j];
                if (BLANK.test(pl)) return true;
                if (indentOf(pl) < 4 && RE_SETEXT.test(pl)) return false;
                if (startsBlock(pl, false) || isTableStart(pl, lines[j + 1])) return true;
            }
            return true;
        }
        return false;
    }

    function parseList(lines, i, st, depth) {
        var n = lines.length, first = RE_LIST.exec(lines[i]);
        var ordered = !!first[3], kind = ordered ? first[4] : first[2];
        var list = { type: 'list', ordered: ordered, start: ordered ? +first[3] : 1, items: [], loose: false };
        while (i < n) {
            var m = RE_LIST.exec(lines[i]);
            if (!m || RE_HR.test(lines[i]) || (m[3] ? m[4] : m[2]) !== kind || !!m[3] !== ordered) break;
            var rest = m[6], spaces = m[5].length;
            var offset;
            if (!rest.trim()) offset = m[1].length + m[2].length + 1;
            else if (spaces >= 5) { offset = m[1].length + m[2].length + 1; rest = new Array(spaces).join(' ') + rest; }
            else offset = m[1].length + m[2].length + spaces;
            var item = [rest];
            i++;
            var gapAfter = false;
            while (i < n) {
                var l = lines[i];
                if (BLANK.test(l)) {
                    var j = i;
                    while (j < n && BLANK.test(lines[j])) j++;
                    if (j < n && indentOf(lines[j]) >= offset) {
                        for (; i < j; i++) item.push('');
                        continue;
                    }
                    var sib = j < n ? RE_LIST.exec(lines[j]) : null;
                    if (sib && !RE_HR.test(lines[j]) && (sib[3] ? sib[4] : sib[2]) === kind && !!sib[3] === ordered) {
                        gapAfter = true;
                        i = j;
                    }
                    break;
                }
                if (indentOf(l) >= offset) { item.push(l.slice(offset)); i++; continue; }
                var prev = item[item.length - 1];
                if (!BLANK.test(prev) && !startsBlock(l, true) && !RE_SETEXT.test(l)) { item.push(trimStart(l)); i++; continue; }
                break;
            }
            // A task is "[ ] " or "[x] " and then text, which is the checkbox's label: an item
            // that has none, or whose first block is not a paragraph, is an ordinary item.
            var task = null, plainFirst = item[0];
            var tm = /^\[([ xX])\][ \t]+(?=\S)/.exec(item[0]);
            if (tm) {
                item[0] = item[0].slice(tm[0].length);
                // Decided before the item is read, so each item is read once however deeply
                // task items nest.
                if (startsParagraph(item)) task = tm[1] !== ' ';
                else item[0] = plainFirst;
            }
            var kids = parseBlocks(item, st, depth + 1);
            var loose = false;
            for (var k = 1; k < kids.length; k++) if (kids[k].gap) loose = true;
            if (gapAfter || loose) list.loose = true;
            list.items.push({ kids: kids, task: task });
        }
        return { node: list, next: i };
    }

    function parseTable(lines, i, st) {
        var head = splitRow(lines[i]), delim = splitRow(lines[i + 1]);
        var aligns = delim.map(function (c) {
            var l = c.charAt(0) === ':', r = c.charAt(c.length - 1) === ':';
            return l && r ? 'center' : l ? 'left' : r ? 'right' : '';
        });
        var rows = [], j = i + 2;
        while (j < lines.length && !BLANK.test(lines[j]) && !startsBlock(lines[j], true)) {
            var cells = splitRow(lines[j]);
            st.padded += Math.max(0, head.length - cells.length);
            if (st.padded > st.padAllowed) break;
            while (cells.length < head.length) cells.push('');
            rows.push(cells.slice(0, head.length));
            j++;
        }
        return { node: { type: 'table', head: head, aligns: aligns, rows: rows }, next: j };
    }

    function parseBlocks(lines, st, depth) {
        var nodes = [], i = 0, n = lines.length, gap = false, m;
        function add(nd) { nd.gap = gap && nodes.length > 0; gap = false; nodes.push(nd); }

        if (depth > MAX_DEPTH) {
            var flat = lines.map(trimStart).join('\n').trimEnd();
            if (flat) add({ type: 'p', raw: flat });
            return nodes;
        }

        // Every pass of the loop below moves past at least one line: a block that takes none
        // (a line a pattern lets through and its reader refuses) is skipped.
        var last = -1;
        while (i < n) {
            if (i === last) { i++; continue; }
            last = i;
            var line = lines[i];
            if (BLANK.test(line)) { gap = true; i++; continue; }

            if (indentOf(line) >= 4) {
                var code = [];
                while (i < n && (BLANK.test(lines[i]) || indentOf(lines[i]) >= 4)) { code.push(lines[i].slice(4)); i++; }
                while (code.length && BLANK.test(code[code.length - 1])) { code.pop(); }
                add({ type: 'code', lang: '', text: code.join('\n') });
                continue;
            }

            if ((m = RE_FENCE.exec(line)) && !(m[2].charAt(0) === '`' && m[3].indexOf('`') !== -1)) {
                var fch = m[2].charAt(0), indent = m[1].length;
                var lang = unesc(m[3].trim().split(/\s+/)[0] || '');
                var closer = new RegExp('^ {0,3}' + (fch === '`' ? '`' : '~') + '{' + m[2].length + ',}[ \\t]*$');
                var body = [];
                for (i++; i < n && !closer.test(lines[i]); i++) {
                    var bl = lines[i], strip = Math.min(indent, indentOf(bl));
                    body.push(bl.slice(strip));
                }
                i++;
                add({ type: 'code', lang: lang, text: body.join('\n') });
                continue;
            }

            if ((m = atxOf(line))) {
                add({ type: 'h', n: m.n, raw: m.raw });
                i++; continue;
            }

            if (RE_HR.test(line)) { add({ type: 'hr' }); i++; continue; }

            if (RE_QUOTE.test(line)) {
                var q = [];
                while (i < n) {
                    var ql = lines[i], qm = /^ {0,3}>[ ]?(.*)$/.exec(ql);
                    if (qm) { q.push(qm[1]); i++; continue; }
                    if (BLANK.test(ql)) break;
                    var lastQ = q[q.length - 1];
                    if (!BLANK.test(lastQ) && !RE_FENCE.test(lastQ) && !atxOf(lastQ) && !RE_HR.test(lastQ) &&
                        !startsBlock(ql, true)) { q.push(ql); i++; continue; }
                    break;
                }
                add({ type: 'quote', kids: parseBlocks(q, st, depth + 1) });
                continue;
            }

            if (RE_LIST.test(line)) {
                var li = parseList(lines, i, st, depth);
                add(li.node); i = li.next;
                continue;
            }

            if (isTableStart(line, lines[i + 1])) {
                var tb = parseTable(lines, i, st);
                add(tb.node); i = tb.next;
                continue;
            }

            if ((m = RE_DEF.exec(line))) {
                var label = normLabel(m[1]);
                if (!st.refs[label]) {
                    var d = m[2].charAt(0) === '<' ? m[2].slice(1, -1) : m[2];
                    var t = m[3] ? unesc(m[3].slice(1, -1)) : null;
                    st.refs[label] = { dest: unesc(d), title: t };
                }
                i++; continue;
            }

            var para = [trimStart(line)], setext = 0;
            i++;
            while (i < n) {
                var pl = lines[i];
                if (BLANK.test(pl)) break;
                if (indentOf(pl) < 4 && (m = RE_SETEXT.exec(pl))) { setext = m[1].charAt(0) === '=' ? 1 : 2; i++; break; }
                if (startsBlock(pl, false) || isTableStart(pl, lines[i + 1])) break;
                para.push(trimStart(pl)); i++;
            }
            var raw = para.join('\n').trimEnd();
            add(setext ? { type: 'h', n: setext, raw: raw } : { type: 'p', raw: raw });
        }
        return nodes;
    }

    // ── Output ───────────────────────────────────────────────────────────────

    var CHECKBOX = { on: '<input type="checkbox" disabled checked> ', off: '<input type="checkbox" disabled> ' };

    function renderBlocks(nodes, tight, st, lead) {
        var out = '';
        for (var i = 0; i < nodes.length; i++) {
            var nd = nodes[i], pre = i === 0 && lead ? lead : '';
            if (pre && nd.type !== 'p') { out += pre; pre = ''; }
            switch (nd.type) {
                case 'p': {
                    // A task's checkbox and the text of its first paragraph are one label.
                    var text = pre ? '<label>' + pre + inline(nd.raw, st) + '</label>' : inline(nd.raw, st);
                    out += tight ? text : '<p>' + text + '</p>';
                    break;
                }
                case 'h':
                    out += '<h' + nd.n + '>' + inline(nd.raw.trim(), st) + '</h' + nd.n + '>';
                    break;
                case 'hr': out += '<hr>'; break;
                case 'code':
                    out += '<pre tabindex="0"><code' + (/^[\w#+.\-]+$/.test(nd.lang) ? ' class="language-' + nd.lang + '"' : '') + '>' +
                        esc(nd.text) + '</code></pre>';
                    break;
                case 'quote':
                    out += '<blockquote>' + renderBlocks(nd.kids, false, st) + '</blockquote>';
                    break;
                case 'list': out += renderList(nd, st); break;
                case 'table': out += renderTable(nd, st); break;
            }
        }
        return out;
    }

    function renderList(list, st) {
        var tag = list.ordered ? 'ol' : 'ul', items = '';
        for (var i = 0; i < list.items.length; i++) {
            var it = list.items[i];
            if (it.task === null) {
                items += '<li>' + renderBlocks(it.kids, !list.loose, st) + '</li>';
            } else {
                var box = it.task ? CHECKBOX.on : CHECKBOX.off;
                items += '<li class="task-list-item">' + renderBlocks(it.kids, !list.loose, st, box) + '</li>';
            }
        }
        var attrs = list.ordered && list.start !== 1 ? ' start="' + list.start + '"' : '';
        return '<' + tag + attrs + '>' + items + '</' + tag + '>';
    }

    function renderTable(t, st) {
        var cell = function (tag, text, k) {
            var a = t.aligns[k] ? ' align="' + t.aligns[k] + '"' : '';
            return '<' + tag + a + '>' + inline(text, st) + '</' + tag + '>';
        };
        var out = '<table role="table" tabindex="0"><thead><tr>';
        for (var k = 0; k < t.head.length; k++) out += cell('th', t.head[k], k);
        out += '</tr></thead>';
        if (t.rows.length) {
            out += '<tbody>';
            for (var r = 0; r < t.rows.length; r++) {
                out += '<tr>';
                for (var c = 0; c < t.rows[r].length; c++) out += cell('td', t.rows[r][c], c);
                out += '</tr>';
            }
            out += '</tbody>';
        }
        return out + '</table>';
    }

    md.render = function (src) {
        if (!src) return '';
        src = String(src).replace(/\r\n?|[\u2028\u2029]/g, '\n').replace(/\u0000/g, '�');
        var st = { refs: Object.create(null), written: 0, allowed: Math.max(EXPANSION_FLOOR, EXPANSION * src.length), padded: 0, padAllowed: Math.max(PAD_FLOOR, src.length) };
        var nodes = parseBlocks(src.split('\n').map(expandTabs), st, 0);
        return renderBlocks(nodes, false, st);
    };

})(window.sednaUi);

/* ── 32-markdown-edit.js ──────────────────────────────────────────────── */
/* ── Markdown editor: editing ────────────────────────────────────────────────
   What happens to the textarea's text: the toolbar's commands, the keyboard, a pasted
   address, a pasted or dropped file.

   Every edit goes through edit(), which types it into the textarea with
   document.execCommand('insertText') — so the browser's own undo steps back over it, one
   command at a time, which assigning `value` does not give. Where the browser refuses, the
   value is written and an `input` event dispatched, and the edit is then not undoable. Either
   way the textarea sees exactly one `input` event, which is what a Blazor binding listens to.

   Commands — `data-md-cmd` on any element of the editor, or sednaUi.md.apply(textarea, cmd):

     bold italic strike code codeblock link image video
     h1 h2 h3 h4 h5 h6      a heading, off again on a line that has that level
     ul ol task quote       a list or a quote, off again on lines that have it
     hr table               a block, on a line of its own
     indent outdent         the list items under the selection, one level
     undo redo              the browser's own
     fullscreen             (30-markdown.js)

   Keys, while the textarea has focus — Ctrl, or Cmd on a Mac. `data-md-keys="off"` on the
   editor turns all of it off.

     Mod+B bold   Mod+I italic   Mod+K link   Mod+E code   Mod+Shift+X strike
     Mod+Shift+7 numbered list   Mod+Shift+8 bullet list   Mod+Shift+9 quote
     Mod+Alt+1…6 heading         Mod+Alt+C code block
     Enter       goes on with the list, task or quote it ends a line of, and an empty
                 item ends it
     Tab         indents a list item (or moves to the next cell of a table), Shift+Tab the
                 other way — only where it can. Everywhere else Tab leaves the field, as
                 it does from any textarea.

   Files — a file pasted or dropped on the textarea sends `sedna-md-file`, bubbling and
   cancelable, with { files: [{ id, name, type, size }], index }. The app takes them by
   cancelling it, reads each with sednaUi.md.file(textarea, id), uploads it and answers with
   insert(). Files nobody takes show the editor's `[data-md-file-notice]`.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var md = ui.md = ui.md || {};

    var IS_MAC = /Mac|iPhone|iPad|iPod/.test(navigator.platform || navigator.userAgent || '');

    function lineStart(v, p) { return p <= 0 ? 0 : v.lastIndexOf('\n', p - 1) + 1; }
    function lineEnd(v, p) { var k = v.indexOf('\n', p); return k === -1 ? v.length : k; }

    // The whole lines a selection touches — not the one it only ends at the start of.
    function lineRange(v, s, e) {
        var last = e > s && v.charAt(e - 1) === '\n' ? e - 1 : e;
        return [lineStart(v, s), lineEnd(v, last)];
    }

    // Replaces v[from, to) with `text`, and selects [a, b) afterwards — by default the
    // caret right after the text. The one place the textarea is written.
    function edit(ta, from, to, text, a, b) {
        var v = ta.value;
        if (v.slice(from, to) !== text) {
            var want = v.slice(0, from) + text + v.slice(to), done = false;
            try {
                ta.focus();
                ta.setSelectionRange(from, to);
                done = text === '' ? document.execCommand('delete') : document.execCommand('insertText', false, text);
            } catch (x) { done = false; }
            if (!done) {
                ta.value = want;
                ta.dispatchEvent(new Event('input', { bubbles: true }));
            }
        }
        if (a === undefined) a = from + text.length;
        ta.setSelectionRange(a, b === undefined ? a : b);
    }

    // ── Inline ───────────────────────────────────────────────────────────────

    // Marks the selection, or takes the marks off a selection that has them — inside it
    // or around it. Whitespace at its ends is left outside, where emphasis can still be read.
    function wrap(ta, open, close, placeholder) {
        var v = ta.value, s = ta.selectionStart, e = ta.selectionEnd;
        while (s < e && /\s/.test(v.charAt(s))) s++;
        while (e > s && /\s/.test(v.charAt(e - 1))) e--;
        var sel = v.slice(s, e);
        if (s > 0 && sel && v.slice(s - open.length, s) === open && v.slice(e, e + close.length) === close) {
            return edit(ta, s - open.length, e + close.length, sel, s - open.length, s - open.length + sel.length);
        }
        if (sel.length > open.length + close.length && sel.slice(0, open.length) === open && sel.slice(sel.length - close.length) === close) {
            var inner = sel.slice(open.length, sel.length - close.length);
            return edit(ta, s, e, inner, s, s + inner.length);
        }
        var body = sel || placeholder;
        edit(ta, s, e, open + body + close, s + open.length, s + open.length + body.length);
    }

    var URLISH = /^(?:https?:\/\/|www\.)\S+$/i;

    // [text](address) and ![text](address): the selection is the text — or, when it is an
    // address, the address. What the reader types next is the part that is still missing.
    function link(ta, open, placeholder, selectAddress) {
        var v = ta.value, s = ta.selectionStart, e = ta.selectionEnd, sel = v.slice(s, e).trim();
        var text, address, a, b;
        if (sel && URLISH.test(sel)) { text = placeholder; address = sel; a = s + open.length; b = a + text.length; }
        else if (sel) {
            text = sel; address = 'https://';
            a = s + open.length; b = a + text.length;
            if (selectAddress) { a = b + 2; b = a + address.length; }
        } else { text = placeholder; address = 'https://'; a = s + open.length; b = a + text.length; }
        edit(ta, s, e, open + text + '](' + address + ')', a, b);
    }

    // ── Lines ────────────────────────────────────────────────────────────────

    var ANY_LIST = /^(\s*)(?:[-*+]|\d+[.)])\s+(?:\[[ xX]\]\s+)?/;
    var HAS = {
        ul: /^\s*[-*+]\s+(?!\[[ xX]\]\s)/,
        ol: /^\s*\d+[.)]\s+/,
        task: /^\s*[-*+]\s+\[[ xX]\]\s+/,
        quote: /^\s*>/
    };

    // A list or a quote, on every line the selection touches: taken off again when every
    // line has it, otherwise put on — in place of any other list marker.
    function listOf(ta, kind) {
        var v = ta.value, r = lineRange(v, ta.selectionStart, ta.selectionEnd);
        var lines = v.slice(r[0], r[1]).split('\n');
        var filled = lines.filter(function (l) { return l.trim(); });
        var off = filled.length > 0 && filled.every(function (l) { return HAS[kind].test(l); });
        var n = 0;
        var out = lines.map(function (l) {
            if (!l.trim() && lines.length > 1) return l;
            if (off) return kind === 'quote' ? l.replace(/^(\s*)>[ ]?/, '$1') : l.replace(ANY_LIST, '$1');
            n++;
            if (kind === 'quote') return '> ' + l;
            var base = l.replace(ANY_LIST, '$1');
            var indent = /^\s*/.exec(base)[0];
            var marker = kind === 'ol' ? n + '. ' : kind === 'task' ? '- [ ] ' : '- ';
            return indent + marker + base.slice(indent.length);
        });
        var text = out.join('\n');
        var empty = lines.length === 1 && !lines[0].trim();
        edit(ta, r[0], r[1], text, empty && !off ? r[0] + text.length : r[0], empty && !off ? r[0] + text.length : r[0] + text.length);
    }

    function heading(ta, level) {
        var v = ta.value, r = lineRange(v, ta.selectionStart, ta.selectionEnd);
        var lines = v.slice(r[0], r[1]).split('\n');
        var marks = new Array(level + 1).join('#');
        var filled = lines.filter(function (l) { return l.trim(); });
        var off = filled.length > 0 && filled.every(function (l) {
            var m = /^ {0,3}(#{1,6})\s+/.exec(l);
            return m && m[1].length === level;
        });
        var out = lines.map(function (l) {
            if (!l.trim() && lines.length > 1) return l;
            var text = l.replace(/^ {0,3}#{1,6}(?:\s+|$)/, '');
            return off ? text : marks + ' ' + text;
        });
        var text = out.join('\n');
        edit(ta, r[0], r[1], text, r[0] + (lines.length === 1 && !off ? text.length : 0), r[0] + text.length);
    }

    // A block of its own — a rule, a table — after the line the selection ends on, or in
    // place of that line when it is empty, with an empty line each side. Without one a
    // rule under a paragraph is the paragraph's underline.
    function block(ta, text, a, b) {
        var v = ta.value, e = ta.selectionEnd;
        var ls = lineStart(v, e), le = lineEnd(v, e);
        var from = /^\s*$/.test(v.slice(ls, le)) ? ls : le;
        var head = v.slice(0, from), tail = v.slice(le);
        var before = head === '' ? '' : /\n\n$/.test(head) ? '' : /\n$/.test(head) ? '\n' : '\n\n';
        var after = /^\n\n/.test(tail) ? '' : '\n';
        var base = from + before.length;
        edit(ta, from, le, before + text + after, a === undefined ? from + before.length + text.length + after.length : base + a,
            a === undefined ? undefined : base + b);
    }

    function codeBlock(ta) {
        var v = ta.value, s = ta.selectionStart, e = ta.selectionEnd;
        var body = v.slice(s, e).replace(/^\n+|\n+$/g, '') || 'code';
        var fence = '```';
        while (body.indexOf(fence) !== -1) fence += '`';
        var pre = s === lineStart(v, s) ? '' : '\n';
        var post = e === lineEnd(v, e) ? '' : '\n';
        edit(ta, s, e, pre + fence + '\n' + body + '\n' + fence + post, s + pre.length + fence.length + 1, s + pre.length + fence.length + 1 + body.length);
    }

    function table(ta) {
        var rows = '| Column | Column | Column |\n| --- | --- | --- |\n|  |  |  |';
        block(ta, rows, 2, 8);
    }

    // ── Lists: Enter, Tab ────────────────────────────────────────────────────

    var ITEM = /^( *)([-*+]|\d{1,9}[.)])( +)/;

    function itemOf(line) {
        var m = ITEM.exec(line);
        return m ? { indent: m[1].length, offset: m[0].length } : null;
    }

    // Whether the caret is inside a fenced code block, where a line that looks like a
    // list item is code.
    function inFence(v, pos) {
        var open = null, k = 0;
        while (k < pos) {
            var end = lineEnd(v, k);
            var m = /^ {0,3}(`{3,}|~{3,})/.exec(v.slice(k, end));
            if (m) {
                if (!open) open = m[1];
                else if (m[1].charAt(0) === open.charAt(0) && m[1].length >= open.length && /^ {0,3}[`~]+\s*$/.test(v.slice(k, end))) open = null;
            }
            k = end + 1;
        }
        return !!open;
    }

    // Enter at the end of a list item, task or quote line: the next line begins with the
    // same marker. An empty item ends the list. Returns whether it did anything.
    function newline(ta) {
        var v = ta.value, s = ta.selectionStart;
        if (s !== ta.selectionEnd) return false;
        var ls = lineStart(v, s), le = lineEnd(v, s), line = v.slice(ls, le);
        // Each ">" is a delimiter and the blanks after it are one run, so the pattern cannot
        // backtrack over a long line of them.
        var m = /^([ \t]*(?:>[ \t]*)*)(?:([-*+])|(\d{1,9})([.)]))([ \t]+)(\[[ xX]\][ \t]+)?/.exec(line);
        var q = /^([ \t]*(?:>[ \t]*)+)/.exec(line);
        if (!m && !q) return false;
        if (inFence(v, ls)) return false;
        if (m) {
            if (s - ls < m[0].length) return false;
            if (!line.slice(m[0].length).trim()) {
                var indent = /^ */.exec(m[1])[0].length;
                if (m[1].indexOf('>') === -1 && indent > 0) return outdent(ta, true);
                edit(ta, ls, le, m[1].indexOf('>') === -1 ? '' : m[1].replace(/\s+$/, ' '));
                return true;
            }
            var marker = m[2] ? m[2] : (+m[3] + 1) + m[4];
            edit(ta, s, s, '\n' + m[1] + marker + m[5] + (m[6] ? '[ ] ' : ''));
            return true;
        }
        if (s - ls < q[0].length) return false;
        if (!line.slice(q[0].length).trim()) { edit(ta, ls, le, ''); return true; }
        edit(ta, s, s, '\n' + q[1]);
        return true;
    }

    function isItem(line) { return ITEM.test(line); }

    // The list items under the selection, one level in. Only where there is a level to go
    // to: the first item of a list, or one already nested a level under the item above,
    // stays where it is, and the key does what it does everywhere else.
    function indent(ta) {
        var v = ta.value, r = lineRange(v, ta.selectionStart, ta.selectionEnd);
        var lines = v.slice(r[0], r[1]).split('\n');
        var filled = lines.filter(function (l) { return l.trim(); });
        if (!filled.length || !filled.every(isItem)) return false;
        var first = itemOf(lines[0]);
        // The nearest line above that is not empty must be an item, and the one to go under.
        var k = r[0], above = null;
        while (k > 0) {
            var ps = lineStart(v, k - 1), pl = v.slice(ps, k - 1);
            if (pl.trim()) { above = pl; break; }
            k = ps;
        }
        var parent = above && itemOf(above);
        if (!first || !parent || first.indent > parent.indent) return false;
        var step = first.indent < parent.indent ? parent.indent - first.indent : parent.offset - parent.indent;
        if (first.indent >= parent.offset) return false;
        var pad = new Array(step + 1).join(' ');
        var text = lines.map(function (l) { return l.trim() ? pad + l : l; }).join('\n');
        edit(ta, r[0], r[1], text, r[0], r[0] + text.length);
        return true;
    }

    // The list items under the selection, one level out: to the indent of the item they
    // were under, or the margin.
    function outdent(ta, caret) {
        var v = ta.value, r = lineRange(v, ta.selectionStart, ta.selectionEnd);
        var lines = v.slice(r[0], r[1]).split('\n');
        var filled = lines.filter(function (l) { return l.trim(); });
        if (!filled.length || !filled.every(isItem)) return false;
        var first = itemOf(lines[0]);
        if (!first || first.indent === 0) return false;
        var target = 0, k = r[0];
        while (k > 0) {
            var ps = lineStart(v, k - 1), pl = v.slice(ps, k - 1), it = itemOf(pl);
            if (it && it.indent < first.indent) { target = it.indent; break; }
            k = ps;
        }
        var cut = first.indent - target;
        var text = lines.map(function (l) {
            var n = Math.min(cut, indentOf(l));
            return l.slice(n);
        }).join('\n');
        if (caret) edit(ta, r[0], r[1], text, r[0] + text.length);
        else edit(ta, r[0], r[1], text, r[0], r[0] + text.length);
        return true;
    }

    function indentOf(l) { var k = 0; while (l.charAt(k) === ' ') k++; return k; }

    // ── Tables: Tab ──────────────────────────────────────────────────────────

    // The positions of a row's cell borders — the pipes that are not escaped.
    function pipes(line) {
        var at = [];
        for (var i = 0; i < line.length; i++) {
            if (line.charAt(i) === '\\') i++;
            else if (line.charAt(i) === '|') at.push(i);
        }
        return at;
    }

    function isRow(line) { return /^\s*\|.*\|\s*$/.test(line) && pipes(line).length >= 2; }
    function isRule(line) { return /^\s*\|(?:\s*:?-+:?\s*\|)+\s*$/.test(line); }

    // Puts the selection on a cell's text, or the caret in an empty cell.
    function toCell(ta, lineStartAt, line, index) {
        var p = pipes(line), from = p[index] + 1, to = p[index + 1];
        var inner = line.slice(from, to), lead = /^ */.exec(inner)[0].length, trail = /\s*$/.exec(inner)[0].length;
        if (lead === inner.length) ta.setSelectionRange(lineStartAt + from + Math.min(1, inner.length), lineStartAt + from + Math.min(1, inner.length));
        else ta.setSelectionRange(lineStartAt + from + lead, lineStartAt + to - trail);
    }

    // Tab and Shift+Tab inside a table row: the next cell, the previous one; Tab in the
    // last cell of the last row adds a row. Returns whether it did anything.
    function cell(ta, back) {
        var v = ta.value, s = ta.selectionStart;
        var ls = lineStart(v, s), le = lineEnd(v, s), line = v.slice(ls, le);
        if (!isRow(line) || isRule(line)) return false;
        var p = pipes(line), col = s - ls, i = 0;
        for (var k = 0; k < p.length; k++) if (p[k] < col) i = k;
        i = Math.min(i, p.length - 2);
        if (!back) {
            if (i + 1 < p.length - 1) { toCell(ta, ls, line, i + 1); return true; }
            var nextStart = le + 1, nextEnd = lineEnd(v, nextStart);
            // The rule under the headings is not a row to type in.
            if (le < v.length && isRule(v.slice(nextStart, nextEnd))) { nextStart = nextEnd + 1; nextEnd = lineEnd(v, nextStart); }
            if (nextStart <= v.length && isRow(v.slice(nextStart, nextEnd))) {
                toCell(ta, nextStart, v.slice(nextStart, nextEnd), 0);
                return true;
            }
            var cells = p.length - 1;
            var row = '\n|' + new Array(cells + 1).join('  |');
            edit(ta, le, le, row, le + 3);
            return true;
        }
        if (i > 0) { toCell(ta, ls, line, i - 1); return true; }
        var prevEnd = ls - 1;
        if (prevEnd < 0) return false;
        var prevStart = lineStart(v, prevEnd), prev = v.slice(prevStart, prevEnd);
        if (isRule(prev) && prevStart > 0) {
            prevEnd = prevStart - 1; prevStart = lineStart(v, prevEnd); prev = v.slice(prevStart, prevEnd);
        }
        if (!isRow(prev)) return false;
        toCell(ta, prevStart, prev, pipes(prev).length - 2);
        return true;
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    // Apply a toolbar command to the current selection. The edit reaches the textarea as
    // an `input` event, so the binding captures the new value. Returns whether `cmd` is one.
    md.apply = function (target, cmd) {
        var ta = ui._.el(target);
        if (!ta || typeof ta.selectionStart !== 'number' || ta.readOnly || ta.disabled) return false;
        var level = /^h([1-6])$/.exec(cmd);
        if (level) heading(ta, +level[1]);
        else switch (cmd) {
            case 'bold':      wrap(ta, '**', '**', 'bold text'); break;
            case 'italic':    wrap(ta, '_', '_', 'italic text'); break;
            case 'strike':    wrap(ta, '~~', '~~', 'struck text'); break;
            case 'code':      wrap(ta, '`', '`', 'code'); break;
            case 'codeblock': codeBlock(ta); break;
            case 'ul':
            case 'ol':
            case 'task':
            case 'quote':     listOf(ta, cmd); break;
            case 'hr':        block(ta, '---'); break;
            case 'table':     table(ta); break;
            case 'link':      link(ta, '[', 'link text', true); break;
            case 'image':     link(ta, '![', 'image description', false); break;
            case 'video':     link(ta, '![', 'video description', false); break;
            case 'indent':    indent(ta); break;
            case 'outdent':   outdent(ta); break;
            case 'undo':
            case 'redo':
                ta.focus();
                try { document.execCommand(cmd); } catch (x) { /* the browser has no history to step */ }
                break;
            default: return false;
        }
        ta.focus();
        return true;
    };

    // Replace the current selection with `text` — a link from the app's own picker, a
    // snippet, a mention — leave the caret right after it, and fire the input event so
    // the binding captures the new value. The same edit apply() makes, without a
    // command's wrapping.
    //
    // It works while focus is elsewhere, which is the usual case: the picker is a
    // dialog opened from the toolbar, and the textarea has been blurred by the time
    // the app has its answer. A textarea keeps selectionStart/selectionEnd across a
    // blur, so the text lands where the caret was, and nothing is stored here to make
    // that true. The one thing that moves the caret is assigning a DIFFERENT value
    // while focus is away; assigning the same value, which is what a Blazor re-render
    // after the input event does, leaves it where it was.
    md.insert = function (target, text) {
        var ta = ui._.el(target);
        if (!ta || typeof ta.selectionStart !== 'number') return;
        text = text == null ? '' : String(text);
        edit(ta, ta.selectionStart, ta.selectionEnd, text);
        ta.focus();
    };

    // ── Keys ─────────────────────────────────────────────────────────────────

    // The command a key chord stands for, or null.
    function chord(e) {
        var mod = IS_MAC ? e.metaKey && !e.ctrlKey : e.ctrlKey && !e.metaKey;
        if (!mod) return null;
        var code = /^(?:Key|Digit)(.)$/.exec(e.code || '');
        if (e.altKey) {
            if (e.shiftKey || !code) return null;
            if (/[1-6]/.test(code[1])) return 'h' + code[1];
            return code[1] === 'C' ? 'codeblock' : null;
        }
        if (e.shiftKey) {
            if (!code) return null;
            return { X: 'strike', 7: 'ol', 8: 'ul', 9: 'quote' }[code[1]] || null;
        }
        // A letter is the one the layout types; a layout with no Latin letters falls back
        // to the key's place on a QWERTY board.
        var letter = /^[a-z]$/i.test(e.key) ? e.key.toLowerCase() : code && /[A-Z]/.test(code[1]) ? code[1].toLowerCase() : '';
        return { b: 'bold', i: 'italic', k: 'link', e: 'code' }[letter] || null;
    }

    // ── Files ────────────────────────────────────────────────────────────────

    var FILES_KEPT = 20, fileSeq = 0, held = new WeakMap();

    // The File behind an id a `sedna-md-file` event named — for the app to upload; null once
    // the editor has let it go, which it does after the last few.
    md.file = function (ta, id) {
        var files = held.get(ui._.el(ta));
        return files && files.get(id) || null;
    };

    // Offers files to the app. Returns whether anything was offered.
    function offer(root, ta, list) {
        list = Array.prototype.slice.call(list || []).filter(Boolean);
        if (!list.length) return false;
        var files = held.get(ui._.el(ta));
        if (!files) held.set(ta, files = new Map());
        var listed = list.map(function (file) {
            var id = 'file-' + (++fileSeq);
            files.set(id, file);
            return { id: id, name: file.name || '', type: file.type || '', size: file.size || 0 };
        });
        while (files.size > FILES_KEPT) files.delete(files.keys().next().value);
        var taken = !ta.dispatchEvent(new CustomEvent('sedna-md-file', {
            bubbles: true, cancelable: true, detail: { files: listed, index: ta.selectionStart }
        }));
        var notice = root.querySelector('[data-md-file-notice]');
        if (notice) notice.hidden = taken;
        return true;
    }

    function hasFiles(dt) {
        return !!dt && Array.prototype.indexOf.call(dt.types || [], 'Files') !== -1;
    }

    /* Wires the keyboard, the paste and the drop of one editor. Private: _initOne calls it. */
    md._wire = function (root, ta) {
        var off = function () { return root.getAttribute('data-md-keys') === 'off' || ta.readOnly || ta.disabled; };

        ta.addEventListener('keydown', function (e) {
            if (e.defaultPrevented || ui._.composing(e) || off()) return;
            var cmd = chord(e);
            if (cmd) { e.preventDefault(); md.apply(ta, cmd); return; }
            var plain = !e.ctrlKey && !e.metaKey && !e.altKey;
            if (e.key === 'Enter' && plain && !e.shiftKey) {
                if (newline(ta)) e.preventDefault();
            } else if (e.key === 'Tab' && plain) {
                var did = e.shiftKey ? (outdent(ta) || cell(ta, true)) : (indent(ta) || cell(ta, false));
                if (did) e.preventDefault();
            }
        });

        // Once per editor: a textarea a render replaced is wired again, its root is not.
        if (!root._mdEscape) root.addEventListener('keydown', root._mdEscape = function (e) {
            if (e.key === 'Escape' && !e.defaultPrevented && !ui._.composing(e) && root.hasAttribute('data-md-fullscreen')) {
                e.preventDefault();
                md._fullscreen(root, null, false);
            }
        });

        ta.addEventListener('paste', function (e) {
            if (e.defaultPrevented || ta.readOnly || ta.disabled) return;
            var data = e.clipboardData;
            if (!data) return;
            var text = data.getData('text/plain');
            var s = ta.selectionStart, end = ta.selectionEnd;
            // An address pasted over a selection makes the selection a link to it.
            if (end > s && !off() && /^(?:https?:\/\/|mailto:)\S+$/i.test(text.trim()) && ta.value.slice(s, end).indexOf('\n') === -1) {
                e.preventDefault();
                edit(ta, s, end, '[' + ta.value.slice(s, end) + '](' + text.trim() + ')');
                return;
            }
            // A picture copied from a screen has no text; a document copied with its pictures
            // has, and is pasted as the text.
            if (!text && data.files && data.files.length) {
                e.preventDefault();
                offer(root, ta, data.files);
            }
        });

        // A file dropped on a textarea would otherwise be opened in the tab, taking the
        // reader's draft with it.
        var drag = 0;
        var clear = function () { drag = 0; root.removeAttribute('data-md-dragging'); };
        ta.addEventListener('dragenter', function (e) {
            if (!hasFiles(e.dataTransfer)) return;
            drag++;
            root.setAttribute('data-md-dragging', '');
        });
        ta.addEventListener('dragover', function (e) {
            if (hasFiles(e.dataTransfer)) e.preventDefault();
        });
        ta.addEventListener('dragleave', function (e) {
            if (hasFiles(e.dataTransfer) && --drag <= 0) clear();
        });
        ta.addEventListener('drop', function (e) {
            if (!hasFiles(e.dataTransfer)) return;
            e.preventDefault();
            clear();
            if (!ta.readOnly && !ta.disabled) offer(root, ta, e.dataTransfer.files);
        });
    };

})(window.sednaUi);

/* ── 40-interop.js ──────────────────────────────────────────────── */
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

/* ── 40-scroll-to.js ──────────────────────────────────────────────── */
/* ── Showing the reader a place in a text ────────────────────────────────────
   `sednaUi.scrollTo(target, scrollPage)` scrolls `target` — an element or an id — to the
   upper third of what scrolls round it: the passage a citation refers to, the record a
   notification is about, the match "next" stopped at. ISednaUi.ScrollToAsync calls it.

   What `scrollIntoView` does not do, and why this is not that call:

   - only the nearest ancestor that scrolls moves. `scrollIntoView` moves the page as well,
     so opening a citation in a panel takes the reader away from the answer they opened it
     from. `scrollPage` true moves what is further out too, up to the page;
   - the element stands in the upper third, where a reader looks for it, with what follows it
     in view. One taller than the third starts at the top. One that already stands there
     whole is left where it is, so going through several does not twitch;
   - focus stays where it is, on the citation or in the search field. For a jump that takes
     the reader along, write a link to a fragment (29-fragment.js).

   What covers the edge is kept clear: the scroller's own `scroll-padding`, the element's
   `scroll-margin`, and the reach of the parts stuck there, `--sticky-reach-start` and `-end`
   (16-frame-page-scroll.css), which the stylesheet states as a `scroll-margin` only for what
   the keyboard and a link reach — a passage in a text is neither. Boxes are in the viewport's
   pixels and scroll offsets in the scroller's own, which a CSS zoom sets apart.

   Answers whether there was something to show: false for no such element, and for one that is
   not drawn. */
(function (ui) {

    // A computed length, of which `scroll-padding` may also be a percentage or `auto`.
    function lengthOf(value, whole) {
        var n = parseFloat(value) || 0;
        return /%$/.test(value) ? n / 100 * whole : n;
    }

    // How far the parts stuck at the two edges reach over `el`, in the viewport's pixels.
    // The tokens are sums the browser has not worked out, so a property that takes a length
    // is given them for the length of this call; nothing is painted in between.
    function reachOf(el) {
        var own = getComputedStyle(el), z = ui._.zoomOf(el), had = el.hasAttribute('style'), reach = {};
        ['start', 'end'].forEach(function (side) {
            var name = 'scroll-margin-block-' + side, read = side === 'start' ? 'scrollMarginTop' : 'scrollMarginBottom';
            var stated = parseFloat(own[read]) || 0;
            var before = el.style.getPropertyValue(name), priority = el.style.getPropertyPriority(name);
            el.style.setProperty(name, 'max(var(--sticky-reach-' + side + ', 0px), var(--page-reach-' + side + ', 0px))', 'important');
            reach[side] = Math.max(stated, parseFloat(own[read]) || 0) * z;
            if (before) el.style.setProperty(name, before, priority);
            else el.style.removeProperty(name);
        });
        // Asked first: Chromium writes the attribute out only when it is read, and one not written
        // yet would come back empty.
        if (!had && el.hasAttribute('style')) el.removeAttribute('style');
        return reach;
    }

    function isPage(scroller) {
        return scroller === document.scrollingElement || scroller.matches('.page, .full-layout--panes');
    }

    // The ancestors that have something to scroll, nearest first, as far as a box fixed to the
    // viewport: what is round a dialog or a popover does not move it.
    function scrollersOf(el) {
        var list = [], root = document.scrollingElement;
        for (var p = el; p; p = p.parentElement) {
            if (p !== el && p !== root && p !== document.body && ui._.scrolls(p, 'y')) list.push(p);
            if (getComputedStyle(p).position === 'fixed') return list;
        }
        if (root && root.scrollHeight > root.clientHeight) list.push(root);
        return list;
    }

    // Where `scroller` has to stand for a box from `top` to `bottom` of the viewport, and how
    // far that takes the box.
    function move(scroller, top, bottom, reach) {
        var root = scroller === document.scrollingElement;
        var own = ui._.zoomOf(scroller), style = getComputedStyle(scroller);
        // The document's offsets are the viewport's pixels whatever zoom it has itself.
        var z = root ? 1 : own, height = root ? window.innerHeight : scroller.clientHeight;
        var edge = root ? 0 : scroller.getBoundingClientRect().top + scroller.clientTop * z;
        var from = edge + lengthOf(style.scrollPaddingTop, height / own * z) * own + reach.start;
        var to = edge + height * z - lengthOf(style.scrollPaddingBottom, height / own * z) * own - reach.end;
        var third = (to - from) / 3, tall = bottom - top;
        var there = top >= from - 0.5 && (tall <= third ? bottom <= from + third + 0.5 : top <= from + third && bottom <= to + 0.5);
        if (there) return 0;

        var want = from + Math.max(0, (third - tall) / 2);
        // The document comes last, so nothing asks how far it really went; the browser stops it at its end.
        var most = root ? Infinity : scroller.scrollHeight - scroller.clientHeight;
        var at = Math.min(most, Math.max(0, scroller.scrollTop + (top - want) / z));
        var by = (at - scroller.scrollTop) * z;
        scroller.scrollTo({ top: at, behavior: ui._.reducedMotion() ? 'instant' : 'smooth' });
        return by;
    }

    ui.scrollTo = function (target, scrollPage) {
        var el = ui._.el(target);
        if (!el || !el.isConnected || !el.getClientRects().length) return false;

        var box = el.getBoundingClientRect(), top = box.top, bottom = box.bottom;
        var scrollers = scrollersOf(el), reach = reachOf(el);
        if (scrollPage && ui._.pageMoved) ui._.pageMoved();
        for (var i = 0; i < scrollers.length; i++) {
            if (!scrollPage && (i || isPage(scrollers[i]))) break;
            // Further out, what counts is what is stuck over the scroller before it.
            if (i) reach = reachOf(scrollers[i - 1].parentElement);
            var by = move(scrollers[i], top, bottom, reach);
            top -= by;
            bottom -= by;
        }
        return true;
    };

})(window.sednaUi);

/* ── 41-panel.js ──────────────────────────────────────────────── */
/* ── A panel that stays ──────────────────────────────────────────────────────
   `popover="manual"` with `role="dialog"`, such as the chat flyover, stays open while the
   reader works on the page. The platform gives an `auto` popover's focus back to what opened
   it and closes it on Escape, and does neither for this one: this part does both. Escape
   closes it from inside, once nothing in it has a use for the key.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var openers = new WeakMap();
    function stays(el) { return el instanceof HTMLElement && el.matches('[popover="manual"][role="dialog"]'); }

    document.addEventListener('beforetoggle', function (e) {
        var panel = e.target;
        if (!stays(panel)) return;
        if (e.newState === 'open') {
            var from = e.source || document.activeElement;
            openers.set(panel, from && from !== document.body && !panel.contains(from) ? from : null);
            return;
        }
        if (!panel.contains(document.activeElement)) return;
        var to = openers.get(panel);
        // While the panel is still shown, so the focus never falls to <body> in between.
        if (to && to.isConnected) to.focus({ preventScroll: true });
    }, true);

    ui._.layer.onEscape(function (e) {
        var panel = e.target instanceof Element ? e.target.closest('[popover="manual"][role="dialog"]:popover-open') : null;
        if (!panel) return;
        // A popover or a dialog opened from inside it is on top, and the key is its own.
        var inner = e.target.closest(':popover-open, dialog[open]');
        if (inner !== panel || panel.querySelector(':popover-open, dialog:modal')) return;
        e.preventDefault();
        panel.hidePopover();
    });

})(window.sednaUi);

/* ── 41-spotlight.js ──────────────────────────────────────────────── */
/* ── Spotlight positioning ───────────────────────────────────────────────────
   `.spotlight-hole` dims the page except one box. The box is what only the browser
   knows, so this measures a target and writes the four values onto the hole:

     sednaUi.spotlight.at(hole, target)
     sednaUi.spotlight.at(hole, target, { pad: 6 })
     sednaUi.spotlight.at(hole, target, { include: '[data-extend]' })
     sednaUi.spotlight.tipAt(tip, rect, { placement: 'auto' })
     var step = sednaUi.spotlight.follow(hole, '[data-step="two"]', { tip: pop });
     sednaUi.spotlight.lock({ allow: pop });

   The steps, the copy and the order are the app's. This is deliberately not a tour:
   a tour is a sequence with its own state, and a library that owned it would also own
   what "next" means, whether a step can be skipped, and where the bubble goes — all
   of which differ per app.

   What is here instead is the geometry and the input model, which are the same in
   every tour and are where the bugs live: measuring a target, unioning it with the UI
   it produced, placing a bubble that does not fall off the viewport, staying attached
   while the page moves, and making the rest of the page inert while one step is live.

   A target is an element, a list of elements, or a CSS selector. Prefer the selector
   for anything long-lived: a framework re-render replaces the node, and an element
   captured once then points at a detached copy.

   The hole is positioned against its offset parent, which has to be positioned.

   A step whose target is inside a <dialog> opened with showModal() is handled here
   and needs nothing from the caller — see "Over an open modal <dialog>" below.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    /* The lock is security-shaped and is not security. Capture-phase guards and
       `pointer-events: none` stop a person, not a script — never treat a live step as
       an authorization boundary. */
    var lock = null;          // { allow, block, gate } while a lock is up, else null
    var marked = null;        // the element currently carrying .spotlight-allowed

    // What the lock lets through whatever the caller passed: the bubble itself, whatever
    // the step has marked usable, and Blazor's reconnect UI — a dropped circuit has to
    // stay recoverable mid-step.
    var ALWAYS = '.spotlight-tip, .spotlight-allowed, #components-reconnect-modal';

    function toArray(v) {
        if (!v) return [];
        if (typeof v === 'string') {
            var found = document.querySelectorAll(v), list = [];
            for (var i = 0; i < found.length; i++) list.push(found[i]);
            return list;
        }
        if (v.nodeType === 1) return [v];
        if (typeof v.length === 'number') {
            var out = [];
            for (var j = 0; j < v.length; j++) {
                var one = toArray(v[j]);
                for (var k = 0; k < one.length; k++) out.push(one[k]);
            }
            return out;
        }
        return [];
    }

    /* An element a framework has rendered but not shown yet has no client rects.
       Unioning its 0×0 box at the document origin would drag the hole into the
       top-left corner, which is why every rect here is filtered rather than trusted. */
    function visible(el) { return !!(el && el.getClientRects().length); }

    function resolve(target, extra) {
        return toArray(target).concat(toArray(extra)).filter(visible);
    }

    /* Every element this file takes may be given as a selector instead, and that is the
       form to prefer: the hole, the bubble and the anchor are all nodes a framework can
       replace on any render, and a reference captured once then points at a detached
       copy. It also means a Blazor app can drive the whole thing from C# with strings,
       rather than threading an ElementReference through every call. */
    function one(v) {
        var list = toArray(v);
        return list.length ? list[0] : null;
    }

    function union(els) {
        var left = Infinity, top = Infinity, right = -Infinity, bottom = -Infinity;
        for (var i = 0; i < els.length; i++) {
            var b = els[i].getBoundingClientRect();
            if (b.left < left) left = b.left;
            if (b.top < top) top = b.top;
            if (b.right > right) right = b.right;
            if (b.bottom > bottom) bottom = b.bottom;
        }
        return {
            left: left, top: top, right: right, bottom: bottom,
            width: right - left, height: bottom - top
        };
    }

    /* Whether the platform is rendering this element in the top layer. */
    function isRaised(el) {
        return !!el && el.matches(':popover-open');
    }

    function isModal(dialog) {
        return !!dialog && dialog.isConnected && dialog.matches(':modal');
    }

    /* The CSS zoom in force where a box is placed. getBoundingClientRect() reports what is
       drawn, zoom applied; `top` and `left` are written in the box's own unzoomed pixels, so
       a spotlight inside a zoomed frame — a wall screen scaled up — was off by the factor.
       Every measured distance is divided by this before it is written. */
    function zoomOf(el) {
        return ui._.zoomOf((el && el.offsetParent) || document.body);
    }

    function offsetParentRect(el) {
        // In the top layer the containing block is the viewport whatever the
        // ancestors say, and offsetParent reports null.
        if (isRaised(el)) return { left: 0, top: 0 };
        var parent = el.offsetParent || document.body;
        return parent.getBoundingClientRect();
    }

    // ── Over an open modal <dialog> ─────────────────────────────────────────
    /* A <dialog> opened with showModal() is in the top layer, which no z-index
       reaches, and it makes everything outside it inert. A step pointing into one
       therefore fails twice over: the hole and the bubble paint underneath it, and
       the bubble's own buttons stop answering — a real click on Next lands on the
       dialog, and focus() on it does nothing at all.

       So while a step's target is inside one, both are raised into the top layer
       AFTER the dialog, as manual popovers, and the bubble is MOVED into it.
       Raising alone does not save the bubble: inertness follows the DOM and not the
       paint order, so a popover above the dialog but outside it is visible and dead.
       The hole needs no move — it is pointer-events: none either way.

       All of it is undone when the step leaves the dialog, when the dialog closes,
       and when the dialog is removed: the attribute, the geometry, and the bubble's
       place in the page. A bubble an app renders inside the dialog itself is raised
       and never moved.

       The bubble is a node a framework owns, so the move leaves a comment behind and
       puts it back there. Keep the bubble last among its siblings while a tour can
       reach a dialog: a sibling inserted immediately before it while it is away
       lands in the dialog instead. */
    var raised = [];    // { el, dialog, home, attr, top, left, width }, one per raised element
    var stage = null;   // the dialog at() is placing into, so tipAt() follows it there

    function raisedEntry(el) {
        for (var i = 0; i < raised.length; i++) if (raised[i].el === el) return raised[i];
        return null;
    }

    /* Moving a node blurs whatever inside it had focus, and the reader who has just
       pressed Next on the bubble is precisely that case. */
    function keepingFocus(el, move) {
        var focused = el.contains(document.activeElement) ? document.activeElement : null;
        move();
        if (focused && focused.isConnected && focused !== document.activeElement) {
            focused.focus({ preventScroll: true });
        }
    }

    // The open modal dialog an element sits in, or null.
    function modalDialog(el) {
        var dialog = el && el.closest ? el.closest('dialog') : null;
        return isModal(dialog) ? dialog : null;
    }

    function raise(el, dialog, move) {
        var entry = raisedEntry(el);
        if (entry && entry.dialog === dialog && isRaised(el)) return;   // already there
        if (entry) lower(entry);
        if (!el || !dialog) return;

        entry = {
            el: el, dialog: dialog, home: null,
            attr: el.getAttribute('popover'),
            top: el.style.top, left: el.style.left, width: el.style.width
        };

        if (move && !dialog.contains(el) && el.parentNode) {
            entry.home = document.createComment('sedna-spotlight');
            el.parentNode.insertBefore(entry.home, el);
            keepingFocus(el, function () { dialog.appendChild(el); });
        }

        el.setAttribute('popover', 'manual');
        // Shown now rather than at load: the top layer orders by promotion, so
        // showing it here is what puts it above the dialog already in there.
        try { el.showPopover(); } catch (e) { /* not connected, or already showing */ }
        raised.push(entry);
    }

    function lower(entry) {
        var at = raised.indexOf(entry);
        if (at >= 0) raised.splice(at, 1);

        var el = entry.el;
        if (isRaised(el)) el.hidePopover();
        if (entry.attr === null) el.removeAttribute('popover');
        else el.setAttribute('popover', entry.attr);

        if (entry.home) {
            // Home — unless it is no longer in the dialog at all, which means the app
            // removed it on purpose and putting it back would resurrect it.
            if (entry.dialog.contains(el)) {
                keepingFocus(el, function () {
                    // Its home went with a re-render: then so does it, rather than
                    // being orphaned in a dialog nobody owns it through.
                    if (entry.home.parentNode) entry.home.parentNode.insertBefore(el, entry.home);
                    else el.remove();
                });
            }
            if (entry.home.parentNode) entry.home.parentNode.removeChild(entry.home);
        }

        // The geometry from before the raise. A viewport coordinate means something
        // else back in an offset parent, and the next placement may never come.
        el.style.top = entry.top;
        el.style.left = entry.left;
        el.style.width = entry.width;
    }

    function lowerOne(el) {
        var entry = el ? raisedEntry(el) : null;
        if (entry) lower(entry);
    }

    /* A raise lasts exactly as long as the dialog it was made over stays open and in
       the document. Called before every placement and from the document's own close
       event, so Escape — or a re-render removing the dialog — never leaves the bubble
       stranded in the top layer of a page that has moved on. */
    function sweep() {
        for (var i = raised.length - 1; i >= 0; i--) {
            if (!isModal(raised[i].dialog)) lower(raised[i]);
        }
        if (!isModal(stage)) stage = null;
    }

    /* Capture, because `close` does not bubble, and delegated from the document
       because a dialog is a node a framework replaces like any other. */
    document.addEventListener('close', function () { if (raised.length) sweep(); }, true);

    // ── The interaction lock ────────────────────────────────────────────────

    function allowed(node) {
        if (!lock) return true;
        if (!(node instanceof Node)) return false;
        var regions = toArray(ALWAYS).concat(toArray(lock.allow));
        for (var i = 0; i < regions.length; i++) {
            if (!regions[i].contains(node)) continue;
            // An opt-out for a control inside a live region the step must not let the
            // reader hit — the Cancel beside the button the step is about.
            if (lock.block && node instanceof Element && node.closest(lock.block)) return false;
            return true;
        }
        return false;
    }

    function mark(el) {
        if (marked && marked !== el) marked.classList.remove('spotlight-allowed');
        marked = el || null;
        if (marked) marked.classList.add('spotlight-allowed');
    }

    function guardPointer(e) {
        if (!allowed(e.target)) { e.stopPropagation(); e.preventDefault(); }
    }

    /* Where a space bar is a character rather than a press. Getting this wrong is how
       a lock takes the space out of someone's typing, and it is invisible until a
       reader tries to write two words. */
    function typing(el) {
        if (el.isContentEditable) return true;
        if (el.tagName === 'TEXTAREA') return true;
        if (el.tagName !== 'INPUT') return false;
        var type = (el.getAttribute('type') || 'text').toLowerCase();
        return type !== 'button' && type !== 'submit' && type !== 'reset'
            && type !== 'checkbox' && type !== 'radio' && type !== 'image' && type !== 'file';
    }

    function guardKey(e) {
        // Only keyboard activation is blocked. Space where it types a character, and
        // space on the page body where it scrolls, both stay free — a lock that
        // swallowed every key would break both.
        if ((e.key !== 'Enter' && e.key !== ' ') || ui._.composing(e)) return;
        var t = e.target;
        if (!(t instanceof Element)) return;
        if (e.key === ' ' && typing(t)) return;
        if (!t.closest('button, a, input, select, textarea, [tabindex]')) return;
        if (!allowed(t)) { e.stopPropagation(); e.preventDefault(); }
    }

    // ── Public surface ──────────────────────────────────────────────────────

    ui.spotlight = {
        /* Puts `hole` over `target`, or over the union of several targets. `pad` grows
           the hole beyond them so the ring does not sit on its edge; it defaults to 4px.
           `include` names extra elements that widen the box without being the anchor —
           a control plus the dropdown it opened. Invisible elements are skipped, and
           null comes back when nothing visible is left, which is the signal to hide the
           hole rather than park it at the origin.

           Returns the rectangle used, in the hole's own coordinate space, so an app can
           place a bubble without measuring twice.

           A target inside an open modal <dialog> raises the hole into the top layer over
           that dialog, which is also what the hole is then placed against: the rectangle
           comes back in viewport coordinates rather than the offset parent's. Pass it to
           tipAt() as usual — the bubble follows the hole there. */
        at: function (hole, target, options) {
            hole = one(hole);
            if (!hole) return null;

            var opts = options || {};
            var pad = (typeof opts.pad === 'number') ? opts.pad : 4;
            var targets = resolve(target, opts.include);

            // Before anything is measured: a raise that has outlived its dialog would
            // otherwise be measured in a coordinate space it no longer occupies.
            sweep();
            if (!targets.length) {
                stage = null;
                raise(hole, null, false);
                return null;
            }

            /* Which dialog — if any — this step is inside. It decides both halves of
               the placement: whether the hole is raised over that dialog, and, through
               `stage`, where tipAt() puts the bubble. */
            stage = null;
            for (var t = 0; !stage && t < targets.length; t++) stage = modalDialog(targets[t]);
            raise(hole, stage, false);

            /* A target out of view is brought into it first — `scroll: 'nearest'` or
               'center' — so a step below the fold does not dim the page around nothing. */
            if (opts.scroll) {
                var first = targets[0];
                var b0 = first.getBoundingClientRect();
                if (b0.bottom < 0 || b0.top > window.innerHeight || b0.right < 0 || b0.left > window.innerWidth
                    || opts.scroll === 'center') {
                    first.scrollIntoView({ block: opts.scroll === 'center' ? 'center' : 'nearest', inline: 'nearest' });
                }
            }

            var box = union(targets);
            var origin = offsetParentRect(hole);
            var z = zoomOf(hole);

            var rect = {
                top: (box.top - origin.top) / z - pad,
                left: (box.left - origin.left) / z - pad,
                width: box.width / z + pad * 2,
                height: box.height / z + pad * 2
            };

            hole.style.top = rect.top + 'px';
            hole.style.left = rect.left + 'px';
            hole.style.width = rect.width + 'px';
            hole.style.height = rect.height + 'px';
            // One target: the ring follows its own rounding, so a pill-shaped button is
            // not highlighted with a rectangle. A union is not any one of their shapes,
            // so the inline value is cleared and the stylesheet's radius applies.
            hole.style.borderRadius = targets.length === 1
                ? getComputedStyle(targets[0]).borderRadius
                : '';

            return rect;
        },

        /* Places `tip` beside the rectangle `at()` returned and reports the side it
           used, so a caller can point an arrow. Options:

             placement  'bottom' (default), 'top', 'left', 'right', or 'auto' —
                        the side with the most free space
             gap        distance from the rectangle, 12
             margin     smallest distance from the boundary's edge, 10
             boundary   what the bubble has to stay inside, the viewport by default.
                        An element or a selector, for a tour that runs inside a panel
                        rather than across the page

           A number is still accepted in place of the options and means `gap`.

           The chosen side flips to its opposite when the preferred one does not fit,
           the bubble is centred on the rectangle's cross axis, and the result is
           clamped into the boundary so a bubble beside an edge anchor stays whole.

           Where the last at() placed into an open modal <dialog>, the bubble is moved
           into that dialog and raised over it first, so it is both visible and usable —
           see "Over an open modal <dialog>" above. */
        tipAt: function (tip, rect, options) {
            tip = one(tip);
            if (!tip || !rect) return null;

            /* The bubble goes wherever the hole went — `stage` is the dialog at()
               last placed into. Module state rather than something hung on `rect`,
               because a rect handed back through C# is JSON and would arrive without
               it, and because there is one spotlight on a page at a time, which the
               lock already assumes. */
            sweep();
            raise(tip, stage, true);

            var opts = (typeof options === 'number') ? { gap: options } : (options || {});
            var gap = (typeof opts.gap === 'number') ? opts.gap : 12;
            var margin = (typeof opts.margin === 'number') ? opts.margin : 10;

            /* `rect` is in the hole's coordinate space and the clamp is against the
               viewport, so the offset between the two is measured rather than assumed:
               park the tip at the origin of that space and read back where it landed.
               That also yields the size, which is what decides which side fits and is
               known only once this step's text is laid out in it.

               The origin, not the rectangle: an absolutely positioned box with only
               `left` set is shrink-to-fit against what remains of its containing block,
               so measuring it beside a right-hand target returns a box far narrower than
               the one that will actually be drawn — and the placement then puts it off
               the edge. Parking at 0 measures it against the full width.

               The measured width is then pinned, because the same shrink-to-fit would
               re-narrow the box the moment it is moved. Cleared first, so a step whose
               text is shorter is not held at the previous step's width. */
            tip.style.width = '';
            tip.style.left = '0px';
            tip.style.top = '0px';
            /* Measured in drawn pixels and placed in the tip's own: under a CSS zoom the
               two differ by the factor (zoomOf), so the measurements are brought into the
               tip's pixels and the viewport with them. */
            var z = zoomOf(tip);
            var probe = tip.getBoundingClientRect();
            var dx = probe.left / z, dy = probe.top / z;
            var w = probe.width / z;
            tip.style.width = w + 'px';
            var h = tip.getBoundingClientRect().height / z;

            var edge = one(opts.boundary);
            var vb = edge ? edge.getBoundingClientRect()
                          : { left: 0, top: 0, right: window.innerWidth, bottom: window.innerHeight };
            var vp = { left: vb.left / z, top: vb.top / z, right: vb.right / z, bottom: vb.bottom / z };
            var r = {
                left: rect.left + dx,
                top: rect.top + dy,
                right: rect.left + dx + rect.width,
                bottom: rect.top + dy + rect.height,
                width: rect.width,
                height: rect.height
            };

            var space = {
                top: r.top - vp.top, bottom: vp.bottom - r.bottom,
                left: r.left - vp.left, right: vp.right - r.right
            };
            var opposite = { top: 'bottom', bottom: 'top', left: 'right', right: 'left' };

            var side = opts.placement || 'bottom';
            if (side === 'auto') {
                side = ['right', 'left', 'bottom', 'top'].sort(function (a, b) {
                    return space[b] - space[a];
                })[0];
            }
            /* Flip only towards more room. A one-way flip can land the bubble on a side
               that is worse than the one it left — which then reads as the clamp having
               shoved it over the thing it is explaining. */
            var need = ((side === 'left' || side === 'right') ? w : h) + gap + margin;
            if (space[side] < need && space[opposite[side]] > space[side]) side = opposite[side];

            var x, y;
            if (side === 'left') { x = r.left - w - gap; y = r.top + r.height / 2 - h / 2; }
            else if (side === 'right') { x = r.right + gap; y = r.top + r.height / 2 - h / 2; }
            else if (side === 'top') { x = r.left + r.width / 2 - w / 2; y = r.top - h - gap; }
            else { x = r.left + r.width / 2 - w / 2; y = r.bottom + gap; }

            x = Math.max(vp.left + margin, Math.min(x, vp.right - w - margin));
            y = Math.max(vp.top + margin, Math.min(y, vp.bottom - h - margin));

            tip.style.left = Math.round(x - dx) + 'px';
            tip.style.top = Math.round(y - dy) + 'px';
            return side;
        },

        /* Keeps the hole — and the bubble, when `tip` is passed — attached to a target
           while the page moves under them. Takes everything `at()` and `tipAt()` take,
           plus:

             tip     the bubble to place beside the hole
             scroll  'nearest' or 'center': bring the target into view when the step
                     starts, once — after that the reader's scrolling is followed
             root    what to watch for DOM changes, `document.body`. A selector or an
                     element; narrowing it is the escape hatch on a very large page
             lock    true, or { interactive, allow, block }, to make the rest of the
                     page inert while this step is live. `interactive` lets the reader
                     act on the anchor itself
             focus   true to move the keyboard focus into the bubble when the step starts and
                     give it back to where it was when the step stops. The bubble is the app's
                     markup and should be a `role="dialog"` with a name and a heading; a bubble
                     that takes no focus is for a hint the reader may ignore, and a tour step
                     the reader has to follow takes it

           Returns { update, stop, side }. `update()` re-places now and returns the side
           used; `stop()` detaches, unlocks, hides the hole and returns both to the page.

           Scroll is listened for in the capture phase so a nested scroller counts, and a
           MutationObserver covers the case neither scroll nor resize fires: a framework
           re-render moving the DOM. The observer must not watch attributes — placing
           writes `style`, which would loop it.

           A <dialog> is the case none of those three cover, which is why its own events
           are listened for as well: opening one with showModal() moves nothing in the
           tree, changes an attribute, and fires neither scroll nor resize. Nor does its
           entrance animation, which moves the target for its whole duration — so the end
           of a dialog's animation or transition re-places too, or the step would rest
           wherever the last placement happened to catch it mid-flight. */
        follow: function (hole, target, options) {
            var opts = options || {};
            var lockOpts = opts.lock === true ? {} : (opts.lock || null);
            var root = one(opts.root) || document.body;
            var raf = 0, stopped = false, observer = null, scrolled = false, back = null;
            var loose = false, seen = false, held = null;   // the lock this step took, and whether it let go

            /* stop() ends a step, and is the app's to call. A page left without it takes the
               hole and the bubble with it, and must not leave the next one locked with nothing
               on it to unlock it: once both have been there and neither is, the lock is let go,
               and taken again if a render brings one back. A lock the next page has taken since
               is that page's, and stays. */
            function hold() {
                if (!lockOpts || stopped) return;
                var box = one(hole), tip = one(opts.tip);
                var gone = !(box && box.isConnected) && !(tip && tip.isConnected);
                if (!gone) seen = true;
                if (!seen || gone === loose) return;
                loose = gone;
                if (!gone) { ui.spotlight.lock(lockOpts); held = lock; }
                else if (lock === held) ui.spotlight.unlock();
            }

            function place() {
                if (stopped) return null;
                hold();
                // Resolved every time rather than captured: when these were given as
                // selectors, a re-render has replaced the nodes they named.
                var box = one(hole);
                // The target is scrolled to once, when the step starts; after that the
                // reader's own scrolling is followed, not fought.
                var rect = ui.spotlight.at(box, target, scrolled ? Object.assign({}, opts, { scroll: null }) : opts);
                scrolled = true;
                if (!rect) {
                    if (box) box.style.display = 'none';
                    if (lockOpts && !loose) mark(null);
                    handle.side = null;
                    return null;
                }
                box.style.display = '';
                // Re-applied every time for the same reason: a re-render can replace the
                // anchor and drop the class with it, and the lock would then shut the
                // live step out of the page.
                if (lockOpts) mark(lockOpts.interactive ? resolve(target)[0] : null);
                handle.side = opts.tip ? ui.spotlight.tipAt(opts.tip, rect, opts) : null;
                return handle.side;
            }

            function schedule() {
                if (raf || stopped) return;
                raf = requestAnimationFrame(function () { raf = 0; place(); });
            }

            /* Capture, because neither `toggle` nor `close` bubbles. Our own raised
               panels fire `toggle` too, and the hole fires `transitionend` as it slides;
               re-placing on those would loop, so only a dialog's counts. */
            function onDialog(e) {
                if (e.target && e.target.tagName === 'DIALOG') schedule();
            }

            var handle = {
                side: null,
                update: function () { return place(); },
                stop: function () {
                    if (stopped) return;
                    stopped = true;
                    if (raf) { cancelAnimationFrame(raf); raf = 0; }
                    window.removeEventListener('scroll', schedule, true);
                    window.removeEventListener('resize', schedule);
                    document.removeEventListener('toggle', onDialog, true);
                    document.removeEventListener('close', onDialog, true);
                    document.removeEventListener('animationend', onDialog, true);
                    document.removeEventListener('transitionend', onDialog, true);
                    if (observer) { observer.disconnect(); observer = null; }
                    if (rootGone) rootGone();
                    if (lockOpts && !loose) ui.spotlight.unlock();
                    var box = one(hole);
                    // Back to the page first: a step that ends while its dialog is
                    // still open must not leave the bubble inside it.
                    lowerOne(box);
                    lowerOne(one(opts.tip));
                    if (box) box.style.display = 'none';
                    handle.side = null;
                    // The focus the step took goes back to where it was, if it is still in the bubble.
                    var tip = one(opts.tip);
                    if (back && back.isConnected && (!document.activeElement || document.activeElement === document.body || (tip && tip.contains(document.activeElement)))) {
                        back.focus({ preventScroll: true });
                    }
                    back = null;
                }
            };

            if (lockOpts) { ui.spotlight.lock(lockOpts); held = lock; }
            window.addEventListener('scroll', schedule, true);
            window.addEventListener('resize', schedule);
            document.addEventListener('toggle', onDialog, true);
            document.addEventListener('close', onDialog, true);
            document.addEventListener('animationend', onDialog, true);
            document.addEventListener('transitionend', onDialog, true);
            observer = new MutationObserver(schedule);
            observer.observe(root, { childList: true, subtree: true });
            // A `root` that leaves takes what is observed with it, and says nothing.
            var rootGone = root === document.body || !ui._.layer ? null : ui._.layer.whenGone(root, schedule);
            place();
            var bubble = opts.focus ? one(opts.tip) : null;
            if (bubble) {
                back = document.activeElement;
                if (!bubble.hasAttribute('tabindex')) bubble.setAttribute('tabindex', '-1');
                bubble.focus({ preventScroll: true });
            }

            return handle;
        },

        /* Makes the page inert except the bubble, anything marked `.spotlight-allowed`
           and whatever `allow` names. Scrolling and typing stay free; only pointer input
           and Enter/Space activation are taken away.

             allow  element, list or selector that stays usable
             block  selector for a control that stays dead even inside an allowed
                    region, '[data-spotlight-block]'

           Hover hints are gated too, because a control the reader cannot press must not
           still explain itself — the coupling every app building this has had to
           discover for itself. Any gate the app had set is chained, not replaced, and
           restored by unlock().

           Over an open modal <dialog> the same guards cover the dialog's own controls:
           while it is open, the dialog is the page. The bubble stays usable because
           the placement has moved it inside. What cannot be reached is anything `allow`
           names OUTSIDE the dialog — the platform has made that inert, and nothing here
           can undo it. */
        lock: function (options) {
            var o = options || {};
            var already = !!lock;

            lock = {
                allow: o.allow || null,
                block: o.block === undefined ? '[data-spotlight-block]' : o.block,
                gate: already ? lock.gate : null
            };
            // A second lock() only re-aims an existing one. Wiring twice would stack a
            // gate on top of our own and leave the app's original unreachable.
            if (already) return;

            document.body.classList.add('spotlight-lock');
            document.addEventListener('pointerdown', guardPointer, true);
            document.addEventListener('click', guardPointer, true);
            document.addEventListener('keydown', guardKey, true);

            if (ui.tips) {
                var previous = ui.tips.gate;
                lock.gate = previous;
                ui.tips.gate = function (el) {
                    if (!allowed(el)) return false;
                    return typeof previous === 'function' ? previous(el) : true;
                };
            }
        },

        /* Ends the lock and puts the app's own hover-hint gate back. */
        unlock: function () {
            if (!lock) return;
            if (ui.tips) ui.tips.gate = lock.gate;
            lock = null;
            mark(null);
            document.body.classList.remove('spotlight-lock');
            document.removeEventListener('pointerdown', guardPointer, true);
            document.removeEventListener('click', guardPointer, true);
            document.removeEventListener('keydown', guardKey, true);
        }
    };

})(window.sednaUi);

/* ── 42-modal-exit.js ──────────────────────────────────────────────── */
/* ── A closing drawer or modal leaves in every engine ───────────────────────
   `dialog.drawer` — a drawer or a sheet — slides in and out with a CSS transition
   that keeps the closing dialog displayed through `display` and `overlay`, both
   `allow-discrete`, and its backdrop fades with it (63-drawer.css). Safari has no
   `overlay` property and takes the dialog away the moment it closes, with its
   backdrop, so the panel vanishes instead of leaving. A `dialog.modal` fades and settles the same way, over its own
   transition (36-modal.css).

   Where the engine lacks `overlay`, this plays the same exit after the fact: the
   closed dialog is held displayed for the length of its own transform transition and
   slid from where an open panel sits to where the stylesheet puts a closed one, and
   then let go. Where it sat is its open transform — none, or the height a snapping
   sheet rests at (`--sheet-rest`) — or, for a sheet dragged shut, where the finger let
   go, which 29-sheet.js hands over. The backdrop is not there to fade, so a held
   modal dialog dims the page itself in 63-drawer.css, with a spread shadow that fades
   over the same duration: the script writes that duration, and the easing, from the
   transform's own. Nothing is added to the page and nothing is decided here — the
   duration, the easing and both ends are read from the stylesheet, so a theme, a
   variant and reduced motion (a zero duration) apply as they do elsewhere.
   `modal.idle` waits for it like any other animation on the dialog.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // Chromium has `overlay` and keeps a closing dialog in the top layer; WebKit does not.
    if (CSS.supports('overlay', 'auto')) return;

    var HELD = 'data-sedna-closing';

    // Dialogs seen open since they last slid out, so a later idle() on a dialog closed
    // long ago never replays the slide; the ones among them that were modal, which are
    // the ones with a backdrop to fade; and where a dragged sheet was let go.
    var opened = new WeakSet();
    var modal = new WeakSet();
    var dropped = new WeakMap();
    function seen(d) {
        opened.add(d);
        dropped.delete(d);
        if (d.matches(':modal')) modal.add(d); else modal.delete(d);
    }
    function watch(record) {
        var d = record.target;
        if (d.tagName === 'DIALOG' && d.open) seen(d);
    }
    new MutationObserver(function (records) { records.forEach(watch); })
        .observe(document.documentElement, { attributes: true, attributeFilter: ['open'], subtree: true });
    document.querySelectorAll('dialog[open]').forEach(seen);

    function seconds(value) {
        return ui._.msOf(value, 0) / 1000;
    }

    // The transform transition's own duration and easing, from the comma lists.
    function timing(style) {
        var props = style.transitionProperty.split(',').map(function (p) { return p.trim(); });
        var at = props.indexOf('transform');
        if (at < 0) at = props.indexOf('all');
        if (at < 0) return null;
        var pick = function (list) { var a = list.split(','); return (a[at % a.length] || '').trim(); };
        var duration = seconds(pick(style.transitionDuration)) * 1000;
        return duration > 0 ? { duration: duration, easing: pick(style.transitionTimingFunction) || 'ease' } : null;
    }

    function release(d) {
        if (!d.hasAttribute(HELD)) return;
        d.removeAttribute(HELD);
        d.style.removeProperty('display');
        d.style.removeProperty('--sedna-exit-duration');
        d.style.removeProperty('--sedna-exit-easing');
    }

    /* Where an open panel sits: where a sheet was let go, else the transform the open
       rules give it — none, but for a snapping sheet the height it rests at. */
    function openTransform(d, style) {
        var drop = dropped.get(d);
        dropped.delete(d);
        // Only a drop that is this close: a sheet dragged shut that asked first may be
        // closed later by its button, from the rest.
        if (drop && performance.now() - drop.time < 250) return drop.transform;
        if (d.hasAttribute('data-sheet-snap')) {
            var rest = style.getPropertyValue('--sheet-rest').trim();
            if (rest) return 'translateY(' + rest + ')';
        }
        return 'none';
    }

    // Starts the exit for a dialog that has just closed, once: from the `close` event,
    // or sooner from modal.idle(), which is called straight after close() and has to
    // see the animation it is about to wait for — the event comes a task later.
    function slideOut(d) {
        if (!d || d.tagName !== 'DIALOG' || d.open || !opened.has(d)) return;
        opened.delete(d);
        if (d.hasAttribute(HELD) || !d.matches('.drawer, .modal')) return;
        var t = timing(getComputedStyle(d));
        if (!t) return;
        // A closed dialog has no box, and a percentage translation has no matrix
        // without one: displayed, it computes to where the stylesheet puts it closed.
        d.setAttribute(HELD, modal.has(d) ? 'modal' : '');
        d.style.setProperty('display', 'flex');
        d.style.setProperty('--sedna-exit-duration', t.duration + 'ms');
        d.style.setProperty('--sedna-exit-easing', t.easing);
        var style = getComputedStyle(d);
        var to = style.transform;
        var from = openTransform(d, style);
        var fromOpacity = '1';   // an open dialog is opaque; a modal fades to what the stylesheet puts closed
        var run = d.animate(
            [{ transform: from, opacity: fromOpacity, visibility: 'visible' }, { transform: to, opacity: style.opacity, visibility: 'visible' }],
            { duration: t.duration, easing: t.easing });
        var done = function () { release(d); };
        run.onfinish = done;
        run.oncancel = done;
    }

    ui._.slideOut = slideOut;
    // 29-sheet.js: the transform a dragged sheet is let go at, as it closes.
    ui._.slideFrom = function (d, transform) { if (transform) dropped.set(d, { transform: transform, time: performance.now() }); };

    document.addEventListener('close', function (e) { slideOut(e.target); }, true);

    // Opened again mid-slide: the slide stops where it is and the open state takes over.
    document.addEventListener('toggle', function (e) {
        var d = e.target;
        if (!d || d.tagName !== 'DIALOG' || !d.open || !d.hasAttribute(HELD)) return;
        d.getAnimations().forEach(function (a) { a.cancel(); });
        release(d);
    }, true);
})(window.sednaUi);

/* ── 42-modal.js ──────────────────────────────────────────────── */
/* ── The dialog presenter ────────────────────────────────────────────────────
   await sednaUi.modal.show(id)    → dialog.showModal(); resolves with returnValue
   sednaUi.modal.close(id, value)  → dialog.close(value)
   await sednaUi.modal.idle(id)    → resolves once a closed dialog's transition ends

   The presenter for markup the app wrote: a `.modal`, a `.drawer` or a `.sheet`,
   each a <dialog>.

   NOT MODAL — data-modeless. A drawer, a sheet or a `.modal--floating` that carries `data-modeless` is
   opened with show() instead: no backdrop, nothing behind it made inert and no focus
   trap, so the page stays usable while it is open — a filter panel the reader keeps
   beside the list it filters. Everything else is the same: show() resolves with its
   returnValue when it closes, and Escape with the focus inside it closes it, which the
   platform does only for a modal one. The platform gives the top layer, a focus trap, Escape-to-close
   and inert content behind it — all four, none reachable from Blazor without
   IJSRuntime, which the consuming rules say an app should not inject. An app that
   followed those rules otherwise fell back to a panel behind an
   `@if` and lost all four.

   A TOGGLE KEPT IN STEP. A control that carries `aria-controls` naming a dialog and an
   `aria-expanded` of its own — the button that opens and closes a docked assistant —
   has its `aria-expanded` set from the dialog's `open` whenever that changes, by
   whatever route: the toggle, the dialog's own close button, Escape, the app.

   show() resolves with the dialog's returnValue when it closes, or null when it
   closed without one — Escape, close() with no value, a button whose value is
   empty. So a confirmation is the app's own markup and one comparison:

     if (await sednaUi.modal.show('delete-queue') === 'delete') …

   SETTLED FROM THE `open` ATTRIBUTE, NEVER FROM THE `close` EVENT. Every way a
   dialog closes — Escape, a <form method="dialog"> submit, close() from anywhere —
   removes the attribute synchronously, and a MutationObserver sees that as a
   microtask. The `close` event is queued as a task instead, and a background or
   non-compositing tab applies close() without ever dispatching it: an await hanging
   off the event never returns, and in a Blazor handler that is an action that
   silently stops working.

   A dialog removed from the document while open settles null too, so a page
   navigated away from under an open dialog does not leave its caller waiting.

   returnValue is cleared as the dialog opens, because the platform keeps the last
   one: without that, Escape on a second opening reports the first opening's button.

   An id that is not a <dialog> resolves null with a console warning rather than a
   throw. The call sites are Blazor event handlers, where an exception crossing the
   interop boundary tears down the circuit — a wrong id should cost a line in the
   console, not the reader's page.

   ASKING BEFORE IT CLOSES — data-close-guard. A dialog holding unsaved work does
   not close on a close request — Escape, a swipe down on a `.sheet`, a
   command="request-close" button. It raises `cancel`, the app asks, and the app
   closes it. In Blazor that is one attribute and one handler:

     <dialog id="reply" class="modal" data-close-guard @oncancel="Dismiss">

   The script refuses the `cancel`, not the app, because Razor cannot: it writes
   `@oncancel:preventDefault` out as a literal attribute, and the render throws.

   Refusing is not enough on its own either. Chromium lets a page refuse a close
   request only so often without a click or a keypress in between — Escape is not
   one — and then fires a `cancel` it cannot cancel and closes the dialog anyway:
   five Escapes in a row through a "discard this?" dialog closed the form under it.
   On a guarded dialog Escape becomes requestClose(), whose `cancel` is always
   cancelable, so the app is asked every time. Escape another handler already took
   — a combo, a drag — and Escape meant for an open popover are left alone, exactly
   as the platform would leave them.

   CLOSED BY A CLICK ON THE BACKDROP — the default. A press and a release that both land on
   the backdrop of a modal `.modal`, `.drawer` or `.sheet` is a close request, as Escape is:
   it closes the dialog with no returnValue, so show() resolves null for both, and on a
   guarded dialog it raises `cancel` and the app decides. A press that starts inside the
   dialog and ends on the backdrop — a text selection dragged too far — closes nothing. A
   dialog where a stray click would lose work opts out with the platform's own attribute:

     <dialog class="modal" closedby="closerequest">    Escape closes it, the backdrop does not
     <dialog class="modal" closedby="none">             neither does

   It is done here, not left to the platform, so the default is the same in every engine and
   a dialog that says nothing is dismissed by its backdrop. A dialog that says
   `closedby="any"` is left to the platform's own light dismiss, and this stands aside. A dialog opened without a modal (`data-modeless`) has no backdrop
   and is not closed by a click on the page beside it unless it says `closedby="any"`. A
   `.lightbox` fills the screen, so there is no backdrop to click: with `closedby="any"` a
   click on its stage beside the picture stands in.

   ASKING BEFORE THE PAGE IS LEFT — data-close-guard with data-dirty. A form, or any
   element, that carries both holds work that is not saved, and closing the tab,
   reloading or following a link out of the app raises the browser's own "leave
   this page?" prompt. Whether the work is unsaved is the app's to say: it writes
   `data-dirty` while what is on screen differs from what was saved and takes it off
   when it saves or discards, and the guard is answered from the attribute as it
   stands when the page is left — nothing is tracked here. In Blazor:

     <form data-close-guard data-dirty="@_dirty" @onsubmit="Save">

   The prompt's words are the browser's; no page can set them. A navigation inside a
   Blazor app never unloads the page, so it raises no prompt: that is NavigationLock's
   OnBeforeInternalNavigation, which asks with the app's own dialog.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // The cap on idle(). A closing transition is --motion-mid; this only has to be
    // longer than any transition an app would give a dialog, and short enough that a
    // background tab, which does not advance animations, is not waited on for long.
    var IDLE_CAP_MS = 1000;

    // One pending promise per open dialog, so a second show() on a dialog that is
    // already open — a Blazor re-render calling it twice — joins the first wait
    // instead of starting a rival one.
    var pending = new WeakMap();

    function dialogById(id, verb) {
        var el = document.getElementById(id);
        if (!el) {
            console.warn('sednaUi.modal.' + verb + ': no element with id "' + id + '".');
            return null;
        }
        if (el.tagName !== 'DIALOG') {
            console.warn('sednaUi.modal.' + verb + ': #' + id + ' is a <' +
                el.tagName.toLowerCase() + '>, not a <dialog>. Only a <dialog> has showModal().');
            return null;
        }
        return el;
    }

    function watch(d) {
        return new Promise(function (resolve) {
            var done = false;
            var attrs = new MutationObserver(check);
            var tree = new MutationObserver(check);

            function check() {
                if (done || (d.open && d.isConnected)) return;
                done = true;
                attrs.disconnect();
                tree.disconnect();
                pending.delete(d);
                // Removed while still open is not an answer, whatever returnValue says.
                resolve(!d.open && d.returnValue ? d.returnValue : null);
            }

            attrs.observe(d, { attributes: true, attributeFilter: ['open'] });
            tree.observe(document, { childList: true, subtree: true });
        });
    }

    ui.modal = {
        show: function (id) {
            var d = dialogById(id, 'show');
            if (!d) return Promise.resolve(null);

            // Already open — by this call before, or by the app's own showModal():
            // showModal() on an open dialog throws InvalidStateError, so join the wait.
            if (!d.open) {
                d.returnValue = '';
                try { if (d.hasAttribute('data-modeless')) d.show(); else d.showModal(); }
                catch (e) {
                    console.warn('sednaUi.modal.show: ' + e.message);
                    return Promise.resolve(null);
                }
            }

            var waiting = pending.get(d);
            if (!waiting) {
                waiting = watch(d);
                pending.set(d, waiting);
            }
            return waiting;
        },

        // The value becomes the dialog's returnValue, which is what show() resolves
        // with — the same place a <form method="dialog"> puts its submitter's value, so
        // both routes out of the dialog are read the same way.
        close: function (id, value) {
            var d = dialogById(id, 'close');
            if (!d || !d.open) return;
            try {
                if (value === undefined || value === null) d.close();
                else d.close(String(value));
            } catch (e) { console.warn('sednaUi.modal.close: ' + e.message); }
        },

        /* Resolves once a dialog that has just closed has finished animating out.

           For something about to remove the dialog from the document, which is what
           an overlay host does after show() resolves: a `.drawer` slides out over
           --motion-mid, and removing it mid-slide cuts the panel off where it stands.
           Reading computed style first is what starts the closing transition, so
           getAnimations() sees it without waiting a frame — and a frame never comes in
           a background tab. A hidden page resolves at once, because nobody can see the
           slide and its animations do not advance; the cap covers the rest. */
        idle: function (id) {
            var d = document.getElementById(id);
            if (!d || d.open) return Promise.resolve();
            if (document.visibilityState === 'hidden') return Promise.resolve();

            // An engine without `overlay` has no closing transition of its own;
            // 42-modal-exit.js plays it, and starts it here so it can be waited for.
            if (ui._.slideOut) ui._.slideOut(d);
            getComputedStyle(d).display;
            // Only what the clock drives: an animation driven by a scroller never finishes.
            var running = d.getAnimations().filter(function (a) { return a.timeline === document.timeline; }).map(function (a) {
                return a.finished.catch(function () { /* cancelled is finished too */ });
            });
            if (!running.length) return Promise.resolve();

            return Promise.race([
                Promise.all(running),
                new Promise(function (r) { setTimeout(r, IDLE_CAP_MS); })
            ]).then(function () { });
        }
    };

    /* The guarded dialog this Escape would close, or null. Focus is inside the top
       modal dialog, since everything else is inert — unless a re-render removed the
       focused control and left focus on the body. With one modal open that one is
       still the one Escape closes; with more, which is on top is not readable, and the
       platform is left to it. */
    function guardedTarget(target) {
        var d = target instanceof Element ? target.closest('dialog') : null;
        if (!d) {
            var open = document.querySelectorAll('dialog:modal');
            d = open.length === 1 ? open[0] : null;
        }
        return d && d.hasAttribute('data-close-guard') && d.matches(':modal') ? d : null;
    }

    ui._.layer.onEscape(function (e) {
        if (document.querySelector(':popover-open:not([popover="manual"])')) return;

        var d = guardedTarget(e.target);
        if (!d) return;

        e.preventDefault();
        d.requestClose();
    });

    /* Escape inside a dialog opened without a modal closes it, as it closes a modal one:
       a close request, so a guarded one asks first. */
    ui._.layer.onEscape(function (e) {
        var d = e.target instanceof Element ? e.target.closest('dialog[data-modeless][open]') : null;
        if (!d || d.matches(':modal')) return;
        if (document.querySelector(':popover-open:not([popover="manual"])')) return;
        e.preventDefault();
        d.requestClose();
    });

    /* A lightbox fills the screen, so its stage and its own ground stand in for the backdrop,
       and only with `closedby="any"`. */
    function dismissible(d) {
        var by = (d.getAttribute('closedby') || '').toLowerCase();
        if (d.classList.contains('lightbox')) return by === 'any';
        if (!d.matches('.modal, .drawer') || !d.matches(':modal')) return false;
        if (by === 'closerequest' || by === 'none') return false;
        return by !== 'any';   // the platform does this one
    }

    ui._.backdropPress(function (e) {
        var t = e.target instanceof Element ? e.target : null;
        var d = t && t.closest('dialog[open]');
        if (!d || !dismissible(d)) return null;
        if (d.classList.contains('lightbox')) {
            return t === d || (t.classList.contains('lightbox-stage') && t.parentElement === d) ? d : null;
        }
        return ui._.onBackdrop(d, e) ? d : null;
    }, function (d) { d.requestClose(); });

    // A toggle's aria-expanded follows the dialog it controls.
    function syncToggles(d) {
        if (!d.id) return;
        var toggles = document.querySelectorAll('[aria-controls][aria-expanded]');
        for (var i = 0; i < toggles.length; i++) {
            var names = (toggles[i].getAttribute('aria-controls') || '').split(/\s+/);
            if (names.indexOf(d.id) < 0) continue;
            var value = d.open ? 'true' : 'false';
            if (toggles[i].getAttribute('aria-expanded') !== value) toggles[i].setAttribute('aria-expanded', value);
        }
    }
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
            if (records[i].target.tagName === 'DIALOG') syncToggles(records[i].target);
        }
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['open'], subtree: true });

    // `cancel` does not bubble, so it is caught on the way down.
    document.addEventListener('cancel', function (e) {
        var d = e.target;
        if (d instanceof Element && d.tagName === 'DIALOG' && d.hasAttribute('data-close-guard')) {
            e.preventDefault();
        }
    }, true);

    // preventDefault() asks for the leave-page prompt; the standard still defines a returnValue as the same ask.
    window.addEventListener('beforeunload', function (e) {
        if (!document.querySelector('[data-close-guard][data-dirty]')) return;
        e.preventDefault();
        e.returnValue = true;
    });

})(window.sednaUi);

/* ── 42-surfaces.js ──────────────────────────────────────────────── */
/* ── Loading a tier 3 surface's module ───────────────────────────────────────
   What every shipped surface's front door needs, once. A surface with an engine — the
   graph, the rich-text editor — keeps the engine out of this script: its front door
   finds the app's elements and imports the surface's own module, beside this file, the
   first time one of them is about to be seen. A page that shows none never downloads
   the engine, and nothing is added to the host page.

     var graphs = ui._.surface({
         name: 'graph',                     names its attributes: data-graph-state, data-graph-frame
         selector: '[data-graph]',          what the app writes
         module: 'Sedna.UI.graph.js',       the ES module beside this file; it exports attach and sweep,
                                            and imports its engine with its own address's query
         eager: 'data-graph-eager',         start at once rather than when scrolled near
         found: function (el) { … }         runs as soon as an element is seen, even while held
     });
     graphs.get(el) → a promise of the module's handle, starting it if need be

   What it owns, for every surface registered:
     * finding elements — on load, after every render that adds one, and lazily: one
       starts when it comes within a screen of the viewport, unless it is eager;
     * disposing one whose element has left the document (the module's `sweep`), so a
       Blazor navigation does not leave an engine running for a page that is gone;
     * starting one again when its element comes back: the sweep forgets what it disposed;
     * a module that did not arrive. Loading is tried a few times; after that the element
       carries `data-<name>-state="error"`, and it is tried again when the browser is back
       online, when the tab is shown again and when the reader scrolls back to it. An
       `attach` that fails sets the same state and is not tried again: the markup is what is
       wrong. An element without a `failed` message of the app's also carries
       `data-surface-fallback`, and the stylesheet shows its text alternative instead;
     * the theme, for what is painted rather than styled: `ui._.onTheme(fn)` runs `fn` when
       anything on the root or in the browser's settings may have changed a colour;
     * paper. A surface prints with the light variant's tokens, set on it — or on the
       frame around it, `data-<name>-frame` or `.<name>-frame`, so that a legend matches — from `beforeprint` to
       `afterprint`, and what is painted is painted again for both;
     * waiting on a prerendered Blazor page. Interactive rendering replaces the markup
       the server prerendered, element for element, once the circuit or the WebAssembly
       runtime has started — so a surface started before that would start twice, in
       markup about to go. When the page carries Blazor's interactive markers, surfaces
       start only once Sedna.UI.lib.module.js calls `sednaUi.surfaces.release`, and the replaced markup
       has settled, or after a few seconds regardless.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // Read while this script is running: currentScript is null once it has finished,
    // and a module is found relative to wherever the app serves this file from.
    var here = (function () {
        return document.currentScript && document.currentScript.src ? document.currentScript.src : null;
    })();

    var surfaces = [];
    var held = false;
    var holdTimer = 0;
    var booted = false;

    /* ── The theme ──
       Every attribute the library writes on the root that can change a colour or a font
       (10-settings.js), and where an app puts its own. */
    var THEME_ATTRIBUTES = ['class', 'style', 'data-theme', 'data-variant', 'data-cvd', 'data-contrast', 'data-density'];
    var THEME_QUERIES = ['(prefers-color-scheme: dark)', '(forced-colors: active)', '(prefers-contrast: more)'];
    var themed = [];

    // `now` is true when the caller cannot wait: the page is about to be printed.
    function recolour(now) {
        themed.slice().forEach(function (fn) { fn(now === true); });
    }

    ui._.onTheme = function (fn) {
        if (!themed.length) {
            new MutationObserver(function () { recolour(false); })
                .observe(document.documentElement, { attributes: true, attributeFilter: THEME_ATTRIBUTES });
            THEME_QUERIES.forEach(function (q) {
                matchMedia(q).addEventListener('change', function () { recolour(false); });
            });
        }
        themed.push(fn);
        return function () { themed = themed.filter(function (f) { return f !== fn; }); };
    };

    /* ── Paper ── */
    var onPaper = [];
    window.addEventListener('beforeprint', function () {
        if (onPaper.length) return;
        surfaces.forEach(function (s) {
            s.begun().forEach(function (el) {
                var host = el.closest('[data-' + s.name + '-frame], .' + s.name + '-frame') || el;
                if (host.hasAttribute('data-variant') || getComputedStyle(host).colorScheme === 'light') return;
                host.setAttribute('data-variant', 'light');
                onPaper.push(host);
            });
        });
        if (!onPaper.length) return;
        surfaces.forEach(function (s) {
            s.begun().forEach(function (el) { if (el.closest('[data-variant="light"]')) el.setAttribute('data-surface-paper', ''); });
        });
        recolour(true);
        document.querySelectorAll('[data-surface-paper] canvas').forEach(asPixels);
    });
    /* What a canvas is painted with while the page is being printed is replayed as drawing
       commands, and Chromium replays an absolute transform from the page's corner: the drawing
       is lost and the corner erased. Pixels put back into it are printed as they are. */
    function asPixels(canvas) {
        var ctx = canvas.width && canvas.height ? canvas.getContext('2d') : null;
        if (!ctx) return;
        try { ctx.putImageData(ctx.getImageData(0, 0, canvas.width, canvas.height), 0, 0); }
        catch { /* A picture from another origin was drawn into it, and it cannot be read. */ }
    }

    window.addEventListener('afterprint', function () {
        if (!onPaper.length) return;
        document.querySelectorAll('[data-surface-paper]').forEach(function (el) { el.removeAttribute('data-surface-paper'); });
        onPaper.splice(0).forEach(function (host) { host.removeAttribute('data-variant'); });
        recolour(true);
    });

    function interactiveMarkers() {
        var walker = document.createTreeWalker(document.documentElement, NodeFilter.SHOW_COMMENT);
        for (var c = walker.nextNode(); c; c = walker.nextNode()) {
            if (c.data.indexOf('Blazor:') === 0 && /"type":"(server|webassembly|auto)"/.test(c.data)) return true;
        }
        return false;
    }

    function release() {
        if (!held) return;
        clearTimeout(holdTimer);
        // The replaced markup is inserted in batches; start once the document has been
        // quiet for a moment, so a surface starts once, in the element that stays.
        var quiet = 0, since = Date.now();
        var settle = new MutationObserver(function () {
            clearTimeout(quiet);
            quiet = setTimeout(done, 60);
            if (Date.now() - since > 1000) done();
        });
        function done() {
            if (!held) return;
            held = false;
            settle.disconnect();
            clearTimeout(quiet);
            surfaces.forEach(function (s) { s.scan(document); });
        }
        settle.observe(document.documentElement, { childList: true, subtree: true });
        quiet = setTimeout(done, 60);
    }

    function boot() {
        if (booted) return;
        booted = true;
        if (interactiveMarkers()) {
            held = true;
            holdTimer = setTimeout(release, 4000);
        }
        surfaces.forEach(function (s) { s.scan(document); });
        // One rendered later is found by the render that added it; one removed is
        // disposed by the render that removed it — checked on a timer, not at once,
        // because Blazor moves an element by removing and re-inserting it.
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var added = records[i].addedNodes;
                for (var j = 0; j < added.length; j++) {
                    if (added[j].nodeType === 1) surfaces.forEach(function (s) { s.scan(added[j]); });
                }
                var removed = records[i].removedNodes;
                for (var k = 0; k < removed.length; k++) {
                    if (removed[k].nodeType === 1) surfaces.forEach(function (s) { s.forget(removed[k]); });
                }
                if (removed.length) surfaces.forEach(function (s) { s.sweepSoon(); });
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }

    // How long to wait before each further try at a module that did not arrive.
    var AGAIN = [400, 1600];

    function surface(spec) {
        var name = spec.name;
        var state = 'data-' + name + '-state';
        var loading = null;
        var tries = 0;
        var seen = '__sednaSeen:' + spec.module;
        var started = '__sednaStarted:' + spec.module;
        var queued = false;
        var begun = new Set();    // elements started and not yet let go
        var missed = new Map();   // elements whose module did not arrive, and whether they have been out of view since

        function fetchModule(again) {
            var url = new URL(spec.module, here || document.baseURI);
            // Safari answers a second import of an address that failed from memory. A surface's
            // engine is imported with the query of its module, so it is asked for again as well.
            if (tries++) url.searchParams.set('retry', String(tries - 1));
            return import(url.href).catch(function (e) {
                if (again >= AGAIN.length) throw e;
                return new Promise(function (next) { setTimeout(next, AGAIN[again]); })
                    .then(function () { return fetchModule(again + 1); });
            });
        }

        function load() {
            if (!loading) {
                loading = fetchModule(0).catch(function (e) {
                    loading = null;
                    throw e;
                });
            }
            return loading;
        }

        function failed(el) {
            el.setAttribute(state, 'error');
            if (!el.querySelector('.' + name + '-empty--failed')) el.setAttribute('data-surface-fallback', '');
        }

        var watching = new IntersectionObserver(function (entries) {
                entries.forEach(function (entry) {
                    var el = entry.target;
                    // One that failed in view is tried again once it has been out of view.
                    if (missed.has(el) && !(entry.isIntersecting && missed.get(el))) {
                        if (!entry.isIntersecting) missed.set(el, true);
                        return;
                    }
                    if (entry.isIntersecting) {
                        watching.unobserve(el);
                        start(el).catch(report);
                    }
                });
            }, { rootMargin: '100% 0px' });

        function start(el) {
            el[started] = true;
            begun.add(el);
            return load().then(function (m) {
                if (missed.delete(el) || el.hasAttribute('data-surface-fallback')) {
                    watching.unobserve(el);
                    el.removeAttribute('data-surface-fallback');
                    el.removeAttribute(state);
                }
                return Promise.resolve(m.attach(el)).catch(function (e) { failed(el); throw e; });
            }, function (e) {
                el[started] = false;
                begun.delete(el);
                failed(el);
                if (el.isConnected) {
                    missed.set(el, false);
                    watching.observe(el);
                }
                throw e;
            });
        }

        function report(e) {
            console.error('Sedna.UI ' + name + ':', e);
        }

        function within(root) {
            var found = [];
            if (root.matches && root.matches(spec.selector)) found.push(root);
            if (root.querySelectorAll) {
                var inner = root.querySelectorAll(spec.selector);
                for (var i = 0; i < inner.length; i++) found.push(inner[i]);
            }
            return found;
        }

        var self = {
            name: name,
            begun: function () { return Array.from(begun); },
            /* Tries again what is still waiting for a module that did not arrive. */
            retry: function () {
                Array.from(missed.keys()).forEach(function (el) {
                    if (!el.isConnected) { missed.delete(el); return; }
                    if (el[started]) return;
                    start(el).catch(report);
                });
            },
            load: load,
            report: report,
            scan: function (root) {
                var found = within(root);
                if (spec.found) found.forEach(spec.found);
                if (held) return;
                found.forEach(function (el) {
                    if (el[seen]) return;
                    el[seen] = true;
                    if (!(spec.eager && el.hasAttribute(spec.eager))) watching.observe(el);
                    else start(el).catch(report);
                });
            },
            // One removed before it ever came near the viewport is no longer watched — and
            // forgotten, so that if Blazor was only moving it, the insert that follows finds it.
            forget: function (root) {
                within(root).forEach(function (el) {
                    if (el[started]) return;
                    watching.unobserve(el);
                    missed.delete(el);
                    el.removeAttribute('data-surface-fallback');
                    el[seen] = false;
                });
            },
            sweepSoon: function () {
                if (queued || !loading) return;
                queued = true;
                setTimeout(function () {
                    queued = false;
                    if (!loading) return;
                    loading.then(function (m) {
                        m.sweep();
                        // Disposed: one that comes back is started afresh by the insert that brings it.
                        begun.forEach(function (el) {
                            if (el.isConnected) return;
                            begun.delete(el);
                            el[started] = el[seen] = false;
                            el.removeAttribute(state);
                        });
                    }).catch(function () { /* nothing to sweep */ });
                }, 0);
            },
            /* A promise of the handle for an element or an id, starting it if need be. */
            get: function (target) {
                var el = typeof target === 'string' ? document.getElementById(target) : target;
                if (!el || !el.matches || !el.matches(spec.selector)) {
                    return Promise.reject(new Error('No ' + spec.selector + ' element: ' + target));
                }
                el[seen] = true;
                watching.unobserve(el);
                return start(el);
            },
            /* Starts every one in `root` (the document by default) at once, rather than
               when it scrolls near. A promise of how many. */
            init: function (root) {
                var list = within(root || document);
                return Promise.all(list.map(self.get)).then(function (all) { return all.length; });
            }
        };
        surfaces.push(self);
        if (booted) self.scan(document);
        return self;
    }

    ui._.surface = surface;

    function retry() { surfaces.forEach(function (s) { s.retry(); }); }
    window.addEventListener('online', retry);
    document.addEventListener('visibilitychange', function () {
        if (document.visibilityState === 'visible') retry();
    });

    ui.surfaces = {
        /* Called by Sedna.UI.lib.module.js once Blazor has started. Nothing else needs to. */
        release: release
    };

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot);
    else setTimeout(boot, 0);

})(window.sednaUi);

/* ── 43-chart.js ──────────────────────────────────────────────── */
/* ── The chart's front door (data-chart) ───────────────────────────────────────
   Every page loads this; few of them show a chart. So this part is small and draws
   nothing: it finds the app's `[data-chart]` elements and imports the chart module —
   Sedna.UI.chart.js, beside this file — the first time one of them is about to be
   seen. A page without a chart never downloads it, and nothing is added to the host
   page.

     <div class="chart" data-chart="column" id="orders" aria-label="Orders per month">
       <table class="chart-data" data-chart-data>…the data, and its text alternative…</table>
       <div class="chart-plot"></div>
     </div>

   Finding charts, starting one when it comes within a screen of the viewport (or at
   once with `data-chart-eager`), waiting on a prerendered Blazor page and disposing one
   whose element has gone are the shared surface loader's (42-surfaces.js). This part
   owns:
     * a chart's role and tab stop, the moment it is found;
     * the legend's buttons — `data-chart-toggle="<series>"` with `aria-pressed` —
       delegated from document, so a legend rendered after load needs no wiring; one
       written `aria-pressed="false"` starts its chart without that series. Which
       chart a button drives: the one named by `data-chart-for` on it or on a container
       around it, else the one it sits inside, else the one in the nearest
       `[data-chart-frame]` around it.

   Everything else is the module's. `sednaUi.chart.get(el)` hands a script its handle.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '[data-chart]';

    var charts = ui._.surface({
        name: 'chart',
        selector: SELECTOR,
        module: 'Sedna.UI.chart.js',
        eager: 'data-chart-eager',
        // Its role and its tab stop at once, even while held: an accessible name on an
        // element with no role is prohibited, and a chart below the fold starts late.
        found: function (el) {
            if (!el.hasAttribute('role')) el.setAttribute('role', 'application');
            if (!el.hasAttribute('tabindex')) el.setAttribute('tabindex', '0');
        }
    });

    function chartOf(el) {
        var named = el.closest('[data-chart-for]');
        if (named && named.getAttribute('data-chart-for')) {
            var target = document.getElementById(named.getAttribute('data-chart-for'));
            if (target && target.matches(SELECTOR)) return target;
        }
        var inside = el.closest(SELECTOR);
        if (inside) return inside;
        var frame = el.closest('[data-chart-frame]');
        return frame ? frame.querySelector(SELECTOR) : null;
    }

    // The module reads the legend's keys by the same rule when a chart starts.
    ui._.chartOf = chartOf;

    ui.chart = {
        /* The chart's handle — an element, or its id — starting it if it has not
           started. Its members are listed in docs/javascript.md. */
        get: charts.get,

        /* Starts every chart in `root` (the document by default) at once, rather than
           when it scrolls near. Returns a promise of how many. */
        init: charts.init
    };

    // A legend key that switches its series. Pressed is shown, which is how a legend
    // reads before anything is switched off.
    document.addEventListener('click', function (e) {
        var key = e.target && e.target.closest ? e.target.closest('[data-chart-toggle]') : null;
        if (!key) return;
        var el = chartOf(key);
        if (!el) return;
        var shown = key.getAttribute('aria-pressed') === 'false';
        key.setAttribute('aria-pressed', shown ? 'true' : 'false');
        var name = key.getAttribute('data-chart-toggle');
        charts.get(el).then(function (chart) { chart.toggle(name, shown); }).catch(charts.report);
    });

})(window.sednaUi);

/* ── 43-graph.js ──────────────────────────────────────────────── */
/* ── The graph's front door (data-graph) ───────────────────────────────────────
   Every page loads this; almost none of them has a graph. So this part is small and
   holds no engine: it finds the app's `[data-graph]` elements, and imports the graph
   module — Sedna.UI.graph.js, beside this file — the first time one of them is about
   to be seen. A page without a graph never downloads the engine, and nothing is added
   to the host page: the module is found relative to this script, wherever the app
   serves it from.

     <div class="graph" data-graph id="deps" aria-label="Service dependencies">
       <ul class="graph-data" data-graph-data>
         <li data-node="api">Orders API</li>
         <li data-node="db">Orders database</li>
         <li data-edge data-source="api" data-target="db">Orders API reads the orders database</li>
       </ul>
       <div class="graph-canvas"></div>
     </div>

   Finding graphs, starting one when it comes within a screen of the viewport (or at
   once with `data-graph-eager`), waiting on a prerendered Blazor page and disposing one
   whose element has gone are the shared surface loader's (42-surfaces.js). This part
   owns:
     * a graph's role and tab stop, the moment it is found;
     * delegating the controls — `data-graph-action`, `data-graph-filter`,
       `data-graph-show`, `data-graph-search`, `data-graph-option` — from document, so a
       control rendered after load needs no wiring. Which graph a control drives: the
       one named by `data-graph-for` on it or on a container around it, else the one it
       sits inside, else the one in the nearest `[data-graph-frame]` around it;
     * the bridge ISednaGraphs calls: `invoke(id, method, args)`.

   Everything else is the module's. `sednaUi.graph.get(el)` hands a script the engine's
   own handle, once it exists.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '[data-graph]';
    var CONTROLS = '[data-graph-action],[data-graph-filter],[data-graph-show],[data-graph-search],[data-graph-option]';

    var graphs = ui._.surface({
        name: 'graph',
        selector: SELECTOR,
        module: 'Sedna.UI.graph.js',
        eager: 'data-graph-eager',
        // Its role and its tab stop at once, even while held: an accessible name on an
        // element with no role is prohibited, and a graph below the fold starts late.
        found: function (el) {
            if (!el.hasAttribute('role')) el.setAttribute('role', 'application');
            if (!el.hasAttribute('tabindex')) el.setAttribute('tabindex', '0');
        }
    });

    // The graph a control drives: named by data-graph-for on it or on a container
    // around it — a panel, a toolbar — else the one it sits in, else the one in the
    // [data-graph-frame] around it.
    function graphOf(el) {
        if (!el || !el.closest) return null;
        if (el.matches(SELECTOR)) return el;
        var named = el.closest('[data-graph-for]');
        if (named && named.getAttribute('data-graph-for')) {
            var target = document.getElementById(named.getAttribute('data-graph-for'));
            if (target) return target;
        }
        var inside = el.closest(SELECTOR);
        if (inside) return inside;
        var frame = el.closest('[data-graph-frame]');
        return frame ? frame.querySelector(SELECTOR) : null;
    }

    ui.graph = {
        /* Starts every graph in `root` (the document by default) that has not been
           started — at once, rather than when it scrolls near. Returns a promise of
           how many it started. */
        init: graphs.init,

        /* The engine's handle for a graph — an element, or its id — starting it if it
           has not started. The handle's members are listed in docs/javascript.md. */
        get: graphs.get,

        /* The ISednaGraphs bridge. `method` is one of the handle's data-in, data-out
           members; the result is plain data or null. An id with no graph behind it
           warns and resolves null rather than throwing: an exception crossing the
           interop boundary from a Blazor handler tears the circuit down. */
        invoke: function (id, method, args) {
            var none = method === 'export' ? new Uint8Array(0) : null;
            var el = document.getElementById(id);
            if (!el || !el.matches(SELECTOR)) {
                console.warn('Sedna.UI graph: no [data-graph] element with id "' + id + '".');
                return Promise.resolve(none);
            }
            return graphs.get(el)
                .then(function (graph) { return graph.invoke(method, args || []); })
                .catch(function (e) {
                    graphs.report(e);
                    return none;
                });
        }
    };

    // Controls, delegated. Nothing happens until the module exists; a control on a page
    // whose graph has not started yet starts it.
    function control(e) {
        var c = e.target && e.target.closest ? e.target.closest(CONTROLS) : null;
        if (!c) return;
        // A text field answers to typing, and a slider to being dragged; everything else
        // to its change or its click.
        var typing = c.hasAttribute('data-graph-search');
        if (e.type === 'input' && !typing && c.type !== 'range') return;
        if (e.type === 'change' && typing) return;
        if (e.type === 'click' && (c.tagName === 'INPUT' || c.tagName === 'SELECT' || c.tagName === 'TEXTAREA')) return;
        var el = graphOf(c);
        if (!el) return;
        graphs.get(el).then(function (graph) { graph.control(c, e.type); }).catch(graphs.report);
    }
    document.addEventListener('click', control);
    document.addEventListener('change', control);
    document.addEventListener('input', control);

})(window.sednaUi);

/* ── 44-editor.js ──────────────────────────────────────────────── */
/* ── The rich-text editor's front door (data-editor) ──────────────────────────
   Every page loads this; few have an editor. So this part holds no engine: the shared
   surface loader (42-surfaces.js) finds the app's `[data-editor]` elements and imports
   the editor module — Sedna.UI.editor.js, beside this file — the first time one of
   them is about to be seen, or at once with `data-editor-eager`. Until then, and on a
   page without the script, the app's textarea holds the value and the form posts it.

     <div class="editor" data-editor id="note">
       <div class="editor-toolbar" role="toolbar" aria-label="Formatting">…</div>
       <div class="editor-body prose" data-editor-body></div>
       <textarea name="note" data-editor-value hidden aria-label="Note"></textarea>
     </div>

   What it owns: `sednaUi.editor` — the handle for an editor, and the bridge
   ISednaEditors calls. Everything else is the module's.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '[data-editor]';

    var editors = ui._.surface({
        name: 'editor',
        selector: SELECTOR,
        module: 'Sedna.UI.editor.js',
        eager: 'data-editor-eager'
    });

    ui.editor = {
        /* Starts every editor in `root` (the document by default) at once. A promise of
           how many. */
        init: editors.init,

        /* The handle for an editor — an element, or its id — starting it if need be. Its
           members are listed in docs/javascript.md. */
        get: editors.get,

        /* The ISednaEditors bridge. `method` is one of the handle's data-in, data-out
           members; the result is plain data or null. An id with no editor behind it warns
           and resolves null rather than throwing into a Blazor circuit. */
        invoke: function (id, method, args) {
            var el = document.getElementById(id);
            if (!el || !el.matches(SELECTOR)) {
                console.warn('Sedna.UI editor: no [data-editor] element with id "' + id + '".');
                return Promise.resolve(null);
            }
            return editors.get(el)
                .then(function (editor) { return editor.invoke(method, args || []); })
                .catch(function (e) {
                    editors.report(e);
                    return null;
                });
        }
    };

})(window.sednaUi);

/* ── 45-orb.js ──────────────────────────────────────────────── */
/* ── The orb's front door (data-orb) ───────────────────────────────────────────
   Every page loads this; few of them show an orb. So this part is small and draws
   nothing: it finds the app's `[data-orb]` elements and imports the orb module —
   Sedna.UI.orb.js, beside this file — the first time one of them is about to be seen.
   A page without an orb never downloads it, and nothing is added to the host page.

     <span class="orb" data-orb="thinking" role="img" aria-label="Thinking"></span>

   Finding orbs, starting one when it comes within a screen of the viewport (or at once
   with `data-orb-eager`), waiting on a prerendered Blazor page and disposing one whose
   element has gone are the shared surface loader's (42-surfaces.js). This part gives an
   orb its role the moment it is found, so the app's `aria-label` names an image even
   before the drawing arrives. The name itself is always the app's.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'orb',
        selector: '[data-orb]',
        module: 'Sedna.UI.orb.js',
        eager: 'data-orb-eager',
        found: function (el) {
            if (!el.hasAttribute('role')) el.setAttribute('role', 'img');
        }
    });

})(window.sednaUi);

/* ── 46-mochi.js ──────────────────────────────────────────────── */
/* ── Mochi out of view ────────────────────────────────────────────────────────
   Mochi is CSS and needs no script; this part only saves the work a Mochi nobody can
   see would cost. A browser keeps running the loops of a drawing that is off screen —
   breathing, blinking, a wave — and every step repaints its clay shading, so a page
   with Mochi all the way down spent most of every frame on drawings below the fold.

   Each `.mochi` is watched as it lands. While it is more than a little way out of the
   viewport it carries

     data-mochi-away     68-mochi.css holds every loop where it is, and does not
                         render the drawing at all

   and the attribute goes again as it comes back, so the loops pick up where they
   stopped. It is an attribute an app never renders, so a Blazor re-render leaves it be,
   and a Mochi the render replaced is watched afresh. Nothing here is a public member.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {


    var seen = new IntersectionObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
            entries[i].target.toggleAttribute('data-mochi-away', !entries[i].isIntersecting);
        }
    }, { rootMargin: '120px' });

    function within(root, fn) {
        if (root.classList && root.classList.contains('mochi')) fn(root);
        if (!root.querySelectorAll) return;
        var all = root.querySelectorAll('.mochi');
        for (var i = 0; i < all.length; i++) fn(all[i]);
    }

    function watch(el) {
        if (el.__sednaMochiSeen) return;
        el.__sednaMochiSeen = true;
        seen.observe(el);
    }

    function forget(el) {
        if (!el.__sednaMochiSeen || el.isConnected) return;
        el.__sednaMochiSeen = false;
        seen.unobserve(el);
    }

    function start() {
        within(document, watch);
        // Childlist only: the mark is an attribute, and watching attributes would loop.
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var added = records[i].addedNodes, removed = records[i].removedNodes;
                for (var j = 0; j < added.length; j++) if (added[j].nodeType === 1) within(added[j], watch);
                for (var k = 0; k < removed.length; k++) if (removed[k].nodeType === 1) within(removed[k], forget);
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();

})(window.sednaUi);

/* ── 47-signature.js ──────────────────────────────────────────────── */
/* ── The signature pad's front door (data-signature) ──────────────────────────
   Every page loads this; few of them show a signature pad. So this part is small and
   draws nothing: it finds the app's `[data-signature]` elements and imports the pad
   module — Sedna.UI.signature.js, beside this file — the first time one of them is
   about to be seen. A page without a pad never downloads it, and nothing is added to
   the host page.

     <div class="form-signature" data-signature>
       <div class="form-signature-pad" data-signature-pad aria-label="Signature, drawn with a mouse, pen or finger">
         <span class="form-signature-hint">Sign here</span>
       </div>
       <input type="hidden" name="signature" data-signature-value>
       <div class="form-signature-actions">
         <button class="btn btn--sm btn--ghost" type="button" data-signature-undo>Undo</button>
         <button class="btn btn--sm btn--ghost" type="button" data-signature-clear>Clear</button>
       </div>
     </div>

   Finding pads, starting one when it comes within a screen of the viewport (or at once
   with `data-signature-eager`), waiting on a prerendered Blazor page and disposing one
   whose element has gone are the shared surface loader's (42-surfaces.js). This part
   gives the pad its role the moment it is found, so the app's `aria-label` names an
   image even before the canvas arrives. The name itself is always the app's.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'signature',
        selector: '[data-signature]',
        module: 'Sedna.UI.signature.js',
        eager: 'data-signature-eager',
        found: function (el) {
            var pad = el.querySelector('[data-signature-pad]');
            if (pad && !pad.hasAttribute('role')) pad.setAttribute('role', 'img');
        }
    });

})(window.sednaUi);

/* ── 48-qr.js ──────────────────────────────────────────────── */
/* ── The QR code's front door (data-qr) ───────────────────────────────────────
   Every page loads this; few of them show a QR code. So this part is small and holds
   no encoder: it finds the app's `[data-qr]` elements and imports the QR module —
   Sedna.UI.qr.js, beside this file — the first time one of them is about to be seen.
   A page without a code never downloads it, and nothing is added to the host page.

     <span class="qr" data-qr="https://example.com/pair/7Q4K" aria-label="QR code to pair the device"></span>
     <button class="btn" type="button" data-qr-download="png" data-qr-for="pair">Save as PNG</button>

   Finding codes, starting one when it comes within a screen of the viewport (or at
   once with `data-qr-eager`), waiting on a prerendered Blazor page and disposing one
   whose element has gone are the shared surface loader's (42-surfaces.js). This part
   gives a code its role the moment it is found, so the app's `aria-label` names an
   image even before the drawing arrives — the name itself is always the app's — and
   owns the buttons that save one:

     * `data-qr-download="svg|png"` on a button or a link the app wrote, delegated from
       document so one rendered later needs no wiring. Which code: the one named by
       `data-qr-for` on it or on a container around it, else the one in the nearest
       `.qr-figure` or `[data-qr-frame]`, else the one it sits inside. `data-qr-size` is
       the picture's side in pixels (1024 by default) and `data-qr-name` the file's name
       without its extension (`qr-code`).
     * `sednaUi.qr.download(target, { format, size, name })` for an app's own control.
       The handle (`get`) also has `toSvg()` and `toBlob()` — the module's, once the
       code has started.

   Everything else is the module's. A save says how it went with the plain events
   `sedna-qr-download` and `sedna-qr-error`, which bubble from the code.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '[data-qr]';

    var codes = ui._.surface({
        name: 'qr',
        selector: SELECTOR,
        module: 'Sedna.UI.qr.js',
        eager: 'data-qr-eager',
        found: function (el) {
            if (!el.hasAttribute('role')) el.setAttribute('role', 'img');
        }
    });

    function codeOf(control) {
        var named = control.closest('[data-qr-for]');
        if (named && named.getAttribute('data-qr-for')) {
            var target = document.getElementById(named.getAttribute('data-qr-for'));
            if (target && target.matches(SELECTOR)) return target;
        }
        var frame = control.closest('.qr-figure, [data-qr-frame]');
        if (frame) {
            var inside = frame.querySelector(SELECTOR);
            if (inside) return inside;
        }
        return control.closest(SELECTOR);
    }

    function download(target, options) {
        return codes.get(target).then(function (handle) { return handle.download(options || {}); });
    }

    ui.qr = {
        /* The code's handle — an element, or its id — starting it if it has not started.
           Its members are listed in docs/javascript.md. */
        get: codes.get,

        /* Saves a code as a file: `{ format: 'svg' | 'png', size: pixels, name }`. A promise
           of `{ format, size, name }` with the name the file was saved under. */
        download: download,

        /* Starts every code in `root` (the document by default) at once. A promise of how many. */
        init: codes.init
    };

    document.addEventListener('click', function (e) {
        var control = e.target && e.target.closest ? e.target.closest('[data-qr-download]') : null;
        if (!control || control.hasAttribute('disabled') || control.getAttribute('aria-disabled') === 'true') return;
        var target = codeOf(control);
        if (!target) return;
        e.preventDefault();
        var size = parseInt(control.getAttribute('data-qr-size'), 10);
        download(target, {
            format: control.getAttribute('data-qr-download'),
            size: size > 0 ? size : undefined,
            name: control.getAttribute('data-qr-name') || undefined
        }).catch(function (err) {
            // The module has already said so on the code, as `sedna-qr-error`.
            console.error('Sedna.UI qr:', err);
        });
    });

})(window.sednaUi);

/* ── 49-barcode.js ──────────────────────────────────────────────── */
/* ── The barcode's front door (data-barcode) ──────────────────────────────────
   Every page loads this; few of them show a barcode. So this part is small and holds no
   encoder: it finds the app's `[data-barcode]` elements and imports the barcode module —
   Sedna.UI.barcode.js, beside this file — the first time one of them is about to be seen.

     <span class="barcode" data-barcode="PK-2026-004711" aria-label="Barcode of parcel PK-2026-004711"></span>

   Finding them, starting one near the viewport (or at once with `data-barcode-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js). This part gives a barcode its role the moment
   it is found, so the app's `aria-label` names an image even before the bars arrive.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'barcode',
        selector: '[data-barcode]',
        module: 'Sedna.UI.barcode.js',
        eager: 'data-barcode-eager',
        found: function (el) {
            if (!el.hasAttribute('role')) el.setAttribute('role', 'img');
        }
    });

})(window.sednaUi);

/* ── 49-crop.js ──────────────────────────────────────────────── */
/* ── The picture crop's front door (data-crop) ────────────────────────────────
   Every page loads this; few of them crop a picture. So this part is small and draws
   nothing: it finds the app's `[data-crop]` elements and imports the crop module —
   Sedna.UI.crop.js, beside this file — the first time one of them is about to be seen.

     <div class="form-crop" data-crop data-crop-ratio="1">
       <div class="form-crop-stage" data-crop-stage>
         <img src="…" alt="The picture you chose">
         <div class="form-crop-frame" data-crop-frame aria-label="Part of the picture that is kept"></div>
       </div>
       <input type="hidden" name="area" data-crop-value>
     </div>

   Finding them, starting one near the viewport (or at once with `data-crop-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js).
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'crop',
        selector: '[data-crop]',
        module: 'Sedna.UI.crop.js',
        eager: 'data-crop-eager'
    });

})(window.sednaUi);

/* ── 49-gantt.js ──────────────────────────────────────────────── */
/* ── The Gantt chart's front door (data-gantt) ────────────────────────────────
   Every page loads this; few of them show a plan. So this part is small and draws nothing:
   it finds the app's `[data-gantt]` elements and imports the chart's module —
   Sedna.UI.gantt.js, beside this file — the first time one of them is about to be seen.

     <div class="gantt" data-gantt data-gantt-label="Warehouse move">
       <table class="table">…one <tr data-gantt-task="…" data-gantt-start="…" data-gantt-end="…"> per task…</table>
     </div>

   Finding them, starting one near the viewport (or at once with `data-gantt-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js). Until then, and without it, the table shows.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'gantt',
        selector: '[data-gantt]',
        module: 'Sedna.UI.gantt.js',
        eager: 'data-gantt-eager'
    });

})(window.sednaUi);

/* ── 49-json-view.js ──────────────────────────────────────────────── */
/* ── The JSON viewer's front door (data-json-view) ────────────────────────────
   Every page loads this; few of them show JSON. So this part is small and reads nothing:
   it finds the app's `[data-json-view]` elements and imports the viewer's module —
   Sedna.UI.json-view.js, beside this file — the first time one of them is about to be seen.

     <div class="json-view" data-json-view data-json-view-label="Order ORD-4209">
       <pre>{ "number": "ORD-4209", "priority": 3 }</pre>
     </div>

   Finding them, starting one near the viewport (or at once with `data-json-view-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js). Until then, and without it, the `<pre>` shows.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'json-view',
        selector: '[data-json-view]',
        module: 'Sedna.UI.json-view.js',
        eager: 'data-json-view-eager'
    });

})(window.sednaUi);

/* ── 50-notify.js ──────────────────────────────────────────────── */
/* ── Desktop notifications and the audio ping ────────────────────────────────
   Both are best-effort: a browser may refuse either, and the caller should stay
   working when it does. Neither ships an asset.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var config = ui._.config;

    // Resolves whether notifications may be shown: at once when the reader has already
    // answered, else once they answer the browser's question. Always a boolean, never
    // undefined — ISednaUi.RequestNotifyAsync reads the answer as one.
    ui.requestNotify = function () {
        try {
            if (!('Notification' in window)) return Promise.resolve(false);
            if (Notification.permission !== 'default') return Promise.resolve(Notification.permission === 'granted');
            return Promise.resolve(Notification.requestPermission()).then(
                function (answer) { return answer === 'granted'; },
                function () { return false; });
        } catch (e) { return Promise.resolve(false); /* notifications unavailable */ }
    };

    ui.notify = function (title, body) {
        try {
            if ('Notification' in window && Notification.permission === 'granted') {
                var opts = { body: body };
                if (config.notifyIcon) opts.icon = config.notifyIcon;
                new Notification(title, opts);
            }
        } catch (e) { /* ignore */ }
    };

    // Short two-tone ping via WebAudio — no audio asset to ship. The context is
    // created lazily; browsers only allow it after a user gesture anyway. `this`
    // is the sednaUi object when called as sednaUi.ping(), so the context is
    // cached across calls on the global rather than rebuilt each time.
    ui.ping = function () {
        try {
            var ctx = this._audio ||
                (this._audio = new AudioContext());
            if (ctx.state === 'suspended') ctx.resume();
            var t = ctx.currentTime;
            var osc = ctx.createOscillator(), gain = ctx.createGain();
            osc.type = 'sine';
            osc.frequency.setValueAtTime(880, t);
            osc.frequency.setValueAtTime(660, t + 0.12);
            gain.gain.setValueAtTime(0.0001, t);
            gain.gain.exponentialRampToValueAtTime(0.12, t + 0.02);
            gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.3);
            osc.connect(gain); gain.connect(ctx.destination);
            osc.start(t); osc.stop(t + 0.32);
        } catch (e) { /* audio unavailable — the visual notification still fires */ }
    };

})(window.sednaUi);

/* ── 51-toast.js ──────────────────────────────────────────────── */
/* ── Toasts ──────────────────────────────────────────────────────────────────
   sednaUi.toast('Dispatched ORD-4182', { kind: 'go' })

   For confirming something that already happened. Anything the user must act on is
   an .alert, which stays until the state changes — a toast that carries a required
   action is an action nobody performs.

   The stack is created on first use and reused, so an app renders nothing and
   positions nothing.

   It is found by `data-sedna-toasts`, not by `.toast-stack`, and that distinction is
   load-bearing: only a stack this code created is appended to, re-labelled or removed.
   Matching the class would adopt a stack the app wrote for its own reasons — a
   server-rendered one, an example of the markup on a documentation page — append into
   it wherever it sits, overwrite its aria-live, and remove it with the last toast.

   The stack is `aria-atomic="false"`, so a new toast is read alone.

   Announced through aria-live on the stack rather than by moving focus: stealing
   focus to say "saved" interrupts whatever the user is typing. `polite` for the
   ordinary kinds and `assertive` for danger, because a failure is worth cutting in
   for and a success is not.

   One of the two pieces of UI the library draws itself (the hover-hint bubble is the
   other): a toast is one line with nothing to author. Its one word of the library's
   own — the close button's label — comes from `dismissLabel`, per call or through
   configure({ toastDismissLabel }), so it is never English in a German app.

   IN THE TOP LAYER, AND INSIDE AN OPEN MODAL. showModal() puts a <dialog> in the top
   layer, above every z-index, so a stack that is merely `position: fixed` paints under
   the dialog's backdrop — the failed save a dialog itself reports is never seen. The
   stack is therefore a manual popover, re-shown for every toast so it is promoted above
   whatever opened since. That alone is not enough: everything outside an open modal is
   inert, and inertness follows the DOM, not the paint order, so a stack painted over
   the dialog but outside it would be visible, unclickable and — being inert — never
   announced. So while a modal is open the stack is MOVED into the one on top, and
   back to <body> when it closes; 41-spotlight.js does the same with its bubble. The
   stack is the library's own node, so moving it disturbs nothing a framework rendered.

   A HANDLE, NOT ONLY A FUNCTION. toast() returns a remover, which JavaScript can
   hold; C# cannot, because a function does not cross the interop boundary. So every
   toast also has an id — toast.show() returns it — and toast.dismiss(id) and
   toast.replace(id, message, opts) act on it: the "Uploading…" toast turns into
   "Uploaded" in place instead of flickering out and back.

   A TOAST THE APP WRITES. toast.present(template, data, opts) shows a toast the app
   wrote, in this same stack — a notification card whose body opens the record it is
   about, with buttons of its own, in the app's words:

     <template id="assigned-toast">
       <div class="toast toast--info">
         <i class="ri-user-received-line" aria-hidden="true"></i>
         <a class="toast-body" data-href data-toast-value="open">
           <strong data-title></strong><span data-text></span>
         </a>
         <button class="toast-close" type="button" aria-label="Dismiss"><i class="ri-close-line" aria-hidden="true"></i></button>
       </div>
     </template>

     sednaUi.toast.present('assigned-toast', { title: 'Assigned to you', text: 'ORD-4182', href: '/orders/4182' }, { timeout: 0 })

   It clones the template's first element and fills its `data-*` slots with text
   (ui._.fill), and `href` becomes the `href` of its `[data-href]` link. It is a
   presenter, not more of the surface: every element and every word is the app's.
   It gets what this stack has — the top layer and a place inside an open modal, the
   hover and focus hold on the timer, dismiss and replace by id — and returns the id.
   toast.result(id) is a promise of how it ended: the `data-toast-value` of the control
   the reader pressed, which also takes the toast away, or null when it was closed by
   its `.toast-close`, dismissed or timed out. It is the presenter's awaited call,
   as modal.show() is a dialog's; nothing calls back. `opts.replace` puts the new
   toast in the place of the one it names, keeping its id and its result — a "+3 more"
   card that counts up in place.

   A PILE, A LIMIT AND A SWIPE. configure({ toastPile: true }) gives the stack
   `.toast-stack--pile`: the newest toast in front and the ones before it peeking out
   behind, opened out by the CSS while the pointer or the focus is on the stack — and
   while it is open every toast in it holds its timer, so none goes while it is being
   read. configure({ toastLimit: n }) shows the newest n; the older ones wait with
   `data-toast-queued`, their timers held, and come back one by one as the toasts in
   front of them go. Either applies from the next toast shown.
   A toast with a close button can also be swiped away toward the edge the stack sits
   on — the inline end, so leftward in a right-to-left page. The swipe writes
   `--toast-swipe` and `--toast-swipe-progress` on the toast and `data-toast-swiping`
   while it lasts, and the CSS moves it; a short one springs back, and the close
   button stays the way to do it without a pointer.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // No prototype: a kind is data, and `constructor` is no kind.
    var ICONS = Object.assign(Object.create(null), {
        go: 'ri-check-line',
        warn: 'ri-alert-line',
        danger: 'ri-error-warning-line',
        info: 'ri-information-line',
        brand: 'ri-megaphone-line',
        secret: 'ri-lock-line'
    });

    var host = null;     // our stack, while it exists
    var unwatch = null;  // stops watching for the stack being taken out with a dialog
    var layer = ui._.layer;

    /* Moves the stack to where it can be seen and reached, promoted above everything
       already in the top layer (00-layer.js). `except` is a dialog that is closing and
       still matches :modal. */
    function raise(except) {
        if (!host) return;
        layer.raise(host, except);
        // A dialog a framework removes takes the stack with it, before any close event
        // can say so; then it comes back to wherever it can be seen.
        if (unwatch) unwatch();
        unwatch = layer.whenGone(host, function () { unwatch = null; if (host && host.children.length) raise(); });
    }

    function stack() {
        if (host && !host.isConnected && host.children.length) {
            raise();     // taken out with a dialog, toasts and all: put it back
            return host;
        }
        if (!host || !host.isConnected) {
            host = document.createElement('div');
            host.className = 'toast-stack';
            // The marker is what makes this OURS: only a stack the library created is
            // ever appended to, re-labelled, or removed.
            host.setAttribute('data-sedna-toasts', '');
            // The region is a status log, not a landmark to navigate to.
            host.setAttribute('role', 'status');
            host.setAttribute('aria-live', 'polite');
            // `status` implies atomic, which reads the whole stack again for each toast added;
            // false makes a new toast read alone.
            host.setAttribute('aria-atomic', 'false');
            host.setAttribute('popover', 'manual');
            watchStack(host);
        }
        host.classList.toggle('toast-stack--pile', !!ui._.config.toastPile);
        raise();
        return host;
    }

    /* The pointer or the focus on a pile opens it out (the CSS), and an open pile is
       being read: every toast in it holds its timer until both have left. */
    var overStack = false;
    var comeFrom = null;   // the element the focus was on before it entered the stack
    function watchStack(el) {
        overStack = false;
        el.addEventListener('mouseenter', function () { overStack = true; syncAll(); });
        el.addEventListener('mouseleave', function () { overStack = false; syncAll(); });
        el.addEventListener('focusin', function (e) {
            // Where the focus came from, for it to go back to when the last toast under it goes.
            if (e.relatedTarget instanceof Element && !el.contains(e.relatedTarget)) comeFrom = e.relatedTarget;
            syncAll();
        });
        // Once the focus has moved: what holds a timer is where it is, not where it was.
        el.addEventListener('focusout', function () { setTimeout(syncAll, 0); });
    }

    /* The control a toast's focus moves to when the toast goes: the next toast's, else the
       previous one's, else where the focus came from. Focus left on a removed node falls to
       <body>, and a reader who dismissed a toast with the keyboard starts again from the top. */
    function reach(toast) {
        return toast && toast.querySelector ? toast.querySelector('button, a[href], [tabindex]') : null;
    }

    // Where the focus goes from a toast that holds it and is about to have no control: a neighbour's,
    // else where it came from.
    function elsewhere(el) {
        var to = reach(el.nextElementSibling) || reach(el.previousElementSibling);
        return to || (comeFrom && comeFrom.isConnected ? comeFrom : null);
    }

    function drop(el) {
        var focused = el.contains(document.activeElement);
        var to = focused ? (reach(el.nextElementSibling) || reach(el.previousElementSibling)) : null;
        if (el.parentNode) el.parentNode.removeChild(el);
        syncAll();
        if (host && !host.children.length) {
            if (unwatch) { unwatch(); unwatch = null; }
            if (host.parentNode) host.parentNode.removeChild(host);
            host = null;
        }
        limit();
        if (focused) {
            to = to || (comeFrom && comeFrom.isConnected ? comeFrom : null);
            if (to) to.focus({ preventScroll: true });
        }
    }

    function entryOf(el) {
        for (var id in live) if (live[id].el === el) return live[id];
        return null;
    }

    /* The newest `toastLimit` toasts show; the ones before them wait, held. Run whenever
       the stack gains or loses a toast. */
    function limit() {
        if (!host) return;
        var max = Math.max(0, Math.floor(Number(ui._.config.toastLimit) || 0));
        var kids = host.children;
        for (var i = 0; i < kids.length; i++) {
            var over = max > 0 && i < kids.length - max;
            if (over) kids[i].setAttribute('data-toast-queued', '');
            else kids[i].removeAttribute('data-toast-queued');
            var entry = entryOf(kids[i]);
            if (entry && entry.queued !== over) { entry.queued = over; sync(entry); }
        }
    }

    // A modal opening or closing moves a stack that is showing toasts with it.
    layer.onChange(function (closing) { if (host && host.children.length) raise(closing); });

    var live = Object.create(null);       // id -> { el, remove, timer, waiters }
    var ended = Object.create(null);      // id -> how a toast that has gone ended, for a result() asked late
    var endedOrder = [];
    var REGION_SETTLE_MS = 150;
    var nextId = 1;

    function end(id, value) {
        ended[id] = value;
        endedOrder.push(id);
        if (endedOrder.length > 100) delete ended[endedOrder.shift()];
    }

    /* The hold on the timer and the values a toast the app wrote can end with. Wired once
       per element: a replaced toast the app wrote is a new element. */
    function wire(entry, el) {
        el.addEventListener('mouseenter', function () { entry.hover = true; sync(entry); });
        el.addEventListener('mouseleave', function () { entry.hover = false; sync(entry); });

        swipe(entry, el);
        el.addEventListener('click', function (e) {
            if (!entry.template) return;
            var t = e.target instanceof Element ? e.target.closest('[data-toast-value], .toast-close') : null;
            if (!t || !el.contains(t)) return;
            // Settled now, so the answer is in before a link navigates away; the element leaves
            // after the click has run its course, so a router listening on the document still
            // sees the link it came from.
            entry.remove(t.hasAttribute('data-toast-value') ? t.getAttribute('data-toast-value') : null, true);
        });
        // A press that became a swipe is not a click on what it started on.
        el.addEventListener('click', function (e) {
            if (!swiped.take()) return;
            e.preventDefault();
            // Immediate: on a click whose target is the toast itself, this and the handler
            // above run on the same node.
            e.stopImmediatePropagation();
        }, true);
    }

    /* Swiping a toast away, with a pointer of any kind. Only a toast the reader could
       close anyway — one with a `.toast-close` — and only toward the inline end, the edge
       the stack is pinned to; the other way it gives a little and springs back. Far
       enough, or quick enough, and it is gone as its close button would take it. The
       script writes two custom properties and the CSS does the moving: `--toast-swipe`,
       the distance, and `--toast-swipe-progress`, how far to gone from 0 to 1. */
    var swiped = ui._.clickGuard();   // a swipe is not a click on what it started on
    var SLOP = 8;           // px a press travels before it is a swipe and not a click
    var FLICK = 32;         // px a quick swipe has to travel
    var FLICK_SPEED = 0.5;  // px per ms
    var FAR = 96;           // px that dismiss at any speed, or a third of a narrower toast

    function swipe(entry, el) {
        var s = null;

        function settle(e) {
            if (!s || e.pointerId !== s.id) return;
            var was = s;
            s = null;
            if (!was.swiping) return;
            if (e.type === 'pointerup') swiped.arm(500);   // a cancelled press sends no click
            var speed = was.speed.at(e.timeStamp) * was.dir;
            if (e.type === 'pointerup' && (was.toward >= Math.min(FAR, el.offsetWidth / 3) || (was.toward >= FLICK && speed >= FLICK_SPEED))) {
                entry.remove(null);
                return;
            }
            el.removeAttribute('data-toast-swiping');
            el.style.removeProperty('--toast-swipe');
            el.style.removeProperty('--toast-swipe-progress');
        }

        el.addEventListener('pointerdown', function (e) {
            if (e.button !== 0 || !e.isPrimary || !el.querySelector('.toast-close')) return;
            s = {
                id: e.pointerId, x: e.clientX, y: e.clientY, speed: ui._.speed(), toward: 0, swiping: false,
                // +1 when the inline end is the right, -1 when it is the left.
                dir: getComputedStyle(el).direction === 'rtl' ? -1 : 1
            };
            s.speed.add(e.clientX, e.timeStamp);
        });
        el.addEventListener('pointermove', function (e) {
            if (!s || e.pointerId !== s.id) return;
            s.speed.add(e.clientX, e.timeStamp);
            var dx = e.clientX - s.x, dy = e.clientY - s.y;
            if (!s.swiping) {
                if (Math.abs(dy) >= SLOP && Math.abs(dy) > Math.abs(dx)) { s = null; return; }   // a scroll, not a swipe
                if (Math.abs(dx) < SLOP) return;
                s.swiping = true;
                s.x = e.clientX;
                dx = 0;
                el.setAttribute('data-toast-swiping', '');
                try { el.setPointerCapture(e.pointerId); } catch (x) { /* a pointer already gone */ }
                window.getSelection().removeAllRanges();
            }
            var toward = dx * s.dir;
            s.toward = toward;
            var moved = toward >= 0 ? toward : Math.max(toward / 4, -SLOP * 2);
            el.style.setProperty('--toast-swipe', moved * s.dir + 'px');
            el.style.setProperty('--toast-swipe-progress', String(Math.min(1, Math.max(0, moved) / Math.max(1, el.offsetWidth))));
        });
        el.addEventListener('pointerup', settle);
        el.addEventListener('pointercancel', settle);
    }

    /* Why a toast's timer is held: the pointer on it, the focus in it, waiting behind the
       limit, or an open pile it is in. */
    function holding(entry) {
        var at = document.activeElement;
        return !!(entry.hover || entry.queued || entry.el.contains(at) ||
            (host && entry.el.parentNode === host && host.classList.contains('toast-stack--pile') && (overStack || host.contains(at))));
    }
    function sync(entry) { if (holding(entry)) hold(entry); else release(entry); }
    function syncAll() { for (var id in live) sync(live[id]); }

    function timeOut(entry, opts) {
        clearTimeout(entry.timer);
        entry.timer = 0;
        // 0 means "stays until dismissed" — for a failure the user has to read, or for
        // work still running that will replace this toast when it ends.
        var ms = !opts || opts.timeout === undefined ? 4000 : opts.timeout;
        entry.left = ms;
        entry.started = Date.now();
        entry.timer = ms > 0 && !entry.held ? setTimeout(function () { entry.remove(null); }, ms) : 0;
    }

    // Fills a toast element for its kind, title and message, with the close button
    // and the timeout. Shared by a new toast and a replaced one, so replacing is
    // exactly showing again in the same place.
    function paint(entry, message, opts) {
        opts = opts || {};
        var el = entry.el;
        // A replaced toast is rebuilt, and the focus its control holds goes to the new one: read
        // before anything is swapped.
        var hadFocus = el.contains(document.activeElement);
        var kind = ICONS[opts.kind] ? opts.kind : 'info';
        stack();

        // A failure interrupts; a confirmation waits its turn.
        host.setAttribute('aria-live', kind === 'danger' ? 'assertive' : 'polite');

        if (entry.template) {
            // A toast the app wrote, replaced by one the library draws: a fresh element.
            var drawn = document.createElement('div');
            wire(entry, drawn);
            entry.el.replaceWith(drawn);
            entry.el = el = drawn;
            entry.template = false;
        }
        el.className = 'toast toast--' + kind;
        el.textContent = '';

        var icon = document.createElement('i');
        icon.className = ICONS[kind];
        icon.setAttribute('aria-hidden', 'true');

        var body = document.createElement('div');
        body.className = 'toast-body';
        if (opts.title) {
            var strong = document.createElement('strong');
            strong.textContent = opts.title;
            body.appendChild(strong);
        }
        // textContent, never innerHTML: the message often contains a value from the
        // server, and this is the one place an app would hand us one.
        body.appendChild(document.createTextNode(message == null ? '' : String(message)));

        el.appendChild(icon);
        el.appendChild(body);

        if (opts.dismissible !== false) {
            var close = document.createElement('button');
            close.type = 'button';
            close.className = 'toast-close';
            close.setAttribute('aria-label', opts.dismissLabel || ui._.config.toastDismissLabel || 'Dismiss');
            var x = document.createElement('i');
            x.className = 'ri-close-line';
            x.setAttribute('aria-hidden', 'true');
            close.appendChild(x);
            close.addEventListener('click', function () { entry.remove(null); });
            el.appendChild(close);
            if (hadFocus) close.focus({ preventScroll: true });
        } else if (hadFocus) {
            // Replaced by a toast with no control: the focus goes on as it does when one closes.
            var next = elsewhere(el);
            if (next) next.focus({ preventScroll: true });
        }

        timeOut(entry, opts);
        syncAll();
    }

    /* A toast does not run out while the reader is on it (WCAG 2.2.1): the pointer over
       it or the focus in it holds the clock, and leaving gives back what was left — at
       least a second, so it does not vanish the instant the pointer moves off. */
    function hold(entry) {
        if (entry.held) return;
        entry.held = true;
        if (!entry.timer) return;
        clearTimeout(entry.timer);
        entry.timer = 0;
        entry.left = Math.max(0, entry.left - (Date.now() - entry.started));
    }
    function release(entry) {
        if (!entry.held) return;
        entry.held = false;
        if (entry.left > 0 && !entry.timer) {
            entry.started = Date.now();
            entry.left = Math.max(entry.left, 1000);
            entry.timer = setTimeout(function () { entry.remove(null); }, entry.left);
        }
    }

    /**
     * message  the line to show; a plain string, inserted as text
     * opts     { kind: 'go'|'warn'|'danger'|'info', title, timeout, dismissible, dismissLabel }
     * returns  a function that removes this toast early; its `id` names the toast for
     *          toast.dismiss() and toast.replace()
     */
    function create() {
        var id = nextId++;
        var entry = {
            id: id, el: document.createElement('div'), timer: 0, held: false, left: 0, started: 0, waiters: [], template: false,
            hover: false, queued: false
        };
        wire(entry, entry.el);

        // `value` is how it ended: a toast the app wrote ends with the value of the control
        // pressed; anything else that takes a toast away ends it with null.
        entry.remove = function (value, later) {
            if (live[id] !== entry) return;
            clearTimeout(entry.timer);
            delete live[id];
            var el = entry.el;
            if (later === true) setTimeout(function () { drop(el); }, 0);
            else drop(el);
            value = typeof value === 'string' ? value : null;
            end(id, value);
            var waiters = entry.waiters;
            entry.waiters = [];
            for (var i = 0; i < waiters.length; i++) waiters[i](value);
        };
        entry.remove.id = id;
        live[id] = entry;
        return entry;
    }

    /* Adds a toast to the stack. A live region announces what is ADDED to it, so it has to be
       in the page before its first toast: a region created with its content already in it is
       read by many screen readers as nothing. A new stack therefore takes its first toast a
       moment after it appears; every later one goes in at once. */
    function add(entry, fresh) {
        if (fresh) {
            entry.el.hidden = true;
            host.appendChild(entry.el);
            setTimeout(function () { entry.el.hidden = false; }, REGION_SETTLE_MS);
        } else {
            host.appendChild(entry.el);
        }
        limit();
        // Shown into an open pile, it waits with the rest of it.
        sync(entry);
    }

    ui.toast = function (message, opts) {
        var entry = create();
        var fresh = !host || !host.isConnected;
        paint(entry, message, opts);
        add(entry, fresh);
        return entry.remove;
    };

    /* Shows a toast and returns its id — the form C# can hold. */
    ui.toast.show = function (message, opts) {
        return ui.toast(message, opts).id;
    };

    /* Removes a toast early. False when it has already gone, which is not an error:
       a timeout and a dismissal race whenever the work ends near the deadline. */
    ui.toast.dismiss = function (id) {
        var entry = live[id];
        if (!entry) return false;
        entry.remove(null);
        return true;
    };

    /* Replaces a toast's kind, title, message and timeout in place, keeping its
       position in the stack. When it has already gone, shows a new one instead — the
       outcome of the work still has to be reported — and returns that one's id. */
    ui.toast.replace = function (id, message, opts) {
        var entry = live[id];
        if (!entry) return ui.toast.show(message, opts);
        paint(entry, message, opts);
        limit();
        return id;
    };

    /* Shows a toast the app wrote in a <template> — an element or its id — with its
       `data-*` slots filled from `data`, and returns its id. False-y when there is no
       such template, with a console warning: a missing template is the app's to fix, and
       an exception would cross into a Blazor circuit. */
    ui.toast.present = function (template, data, opts) {
        opts = opts || {};
        var t = ui._.el(template);
        var slots = Object.create(null), href = null;
        Object.keys(data || {}).forEach(function (k) {
            if (k === 'href') href = data[k]; else slots[k] = data[k];
        });
        var node = t && t.tagName === 'TEMPLATE' ? ui._.fill(t, slots) : null;
        if (!node) {
            console.warn('sednaUi.toast.present: no <template> with the id ' + template + '. The toast is app markup — see the Toast page.');
            return 0;
        }
        var links = node.matches('[data-href]') ? [node] : [];
        Array.prototype.push.apply(links, node.querySelectorAll('[data-href]'));
        var safe = ui._.safeHref(href);
        links.forEach(function (a) {
            a.removeAttribute('data-href');
            if (safe) a.setAttribute('href', safe); else a.removeAttribute('href');
        });

        var entry = opts.replace ? live[opts.replace] : null;
        var fresh = !host || !host.isConnected;
        if (entry) {
            var hadFocus = entry.el.contains(document.activeElement);
            entry.hover = false;   // the pointer enters the new element or is not on it
            wire(entry, node);
            entry.el.replaceWith(node);
            entry.el = node;
            // The control that had the focus is gone with the old card: the new one's first takes it.
            var first = hadFocus ? (reach(node) || elsewhere(node)) : null;
            if (first) first.focus({ preventScroll: true });
        } else {
            entry = create();
            entry.el = node;
            wire(entry, node);
        }
        entry.template = true;
        stack();
        host.setAttribute('aria-live', node.matches('.toast--danger') ? 'assertive' : 'polite');
        if (!node.isConnected) add(entry, fresh);
        else limit();
        timeOut(entry, opts);
        syncAll();
        return entry.id;
    };

    /* How a toast ended, as a promise: the `data-toast-value` of the control the reader
       pressed in a toast the app wrote, or null — closed, dismissed or timed out. A toast
       that has already gone answers at once; an id that never was answers null. */
    ui.toast.result = function (id) {
        var entry = live[id];
        if (!entry) return Promise.resolve(Object.prototype.hasOwnProperty.call(ended, id) ? ended[id] : null);
        return new Promise(function (resolve) { entry.waiters.push(resolve); });
    };

})(window.sednaUi);

