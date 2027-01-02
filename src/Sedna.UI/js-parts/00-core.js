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
