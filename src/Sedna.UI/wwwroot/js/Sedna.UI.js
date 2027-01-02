/*! Sedna.UI — generated, comments stripped. The commented copy ships in the package as readable/Sedna.UI.js. */
window.sednaUi = window.sednaUi || {};
(function (ui) {
    var config = {
        storagePrefix: 'sedna.',
        notifyIcon: null,
        langCookie: false,
        themeDefault: 'sedna',
        toastDismissLabel: 'Dismiss',
        toastPile: false,
        toastLimit: 0
    };
    function key(k) { return config.storagePrefix + k; }
    function readRaw(k) {
        try { return localStorage.getItem(k); } catch (e) { return null; }
    }
    var LANGUAGE = /^[A-Za-z]{2,3}(?:-[A-Za-z0-9]{1,8}){0,6}$/;
    function language(v) {
        return typeof v === 'string' && v.length <= 35 && LANGUAGE.test(v) ? v : '';
    }
    function cookieTail(ended) {
        return ';path=/;max-age=' + (ended ? 0 : 31536000) + ';SameSite=Lax' + (location.protocol === 'https:' ? ';Secure' : '');
    }
    function score(needle, haystack, penalty) {
        if (!needle) return 1;
        if (!haystack) return -1;
        var n = needle.toLowerCase();
        var h = haystack.toLowerCase();
        var idx = h.indexOf(n);
        if (idx === 0) return 1000 - penalty;                       // prefix
        if (idx > 0) {
            var wordStart = /[\s\-_/.]/.test(h[idx - 1]);
            return (wordStart ? 800 : 600) - idx - penalty;
        }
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
                if (sum >= 0) s = Math.max(s, sum / words.length - 50);
            }
            if (s >= 0) out.push({ record: record, s: s, i: i });
        });
        out.sort(function (a, b) { return b.s - a.s || a.i - b.i; });
        return out.map(function (r) { return r.record; });
    }
    function fill(template, slots) {
        if (!template) return null;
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
    var HOLD = 300;
    function safeHref(url) {
        if (url == null) return null;
        var s = String(url).trim();
        if (!s) return null;
        return /^(https?:|mailto:|tel:|[^:\/?#]*(?:[\/?#]|$))/i.test(s) ? s : null;
    }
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
        var from = repeated ? at + 1 : Math.max(at, 0);
        for (var i = 0; i < items.length; i++) {
            var item = items[(from + i) % items.length];
            var label = String(labelOf(item) || '').trim().toLowerCase();
            if (label.indexOf(search) === 0) return item;
        }
        return null;
    }
    function keepsKeys(el) {
        if (el.isContentEditable) return true;
        var tag = el.tagName;
        if (tag === 'TEXTAREA' || tag === 'SELECT') return true;
        if (tag !== 'INPUT') return false;
        return !/^(button|checkbox|submit|reset|image|color|file)$/i.test(el.type);
    }
    function keyIdle(el, k) {
        if (!/^(ArrowLeft|ArrowRight|Home|End)$/.test(k)) return false;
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
        if (el.tagName === 'TEXTAREA' && (k === 'Home' || k === 'End')) return false;
        var back = getComputedStyle(el).direction === 'rtl';
        var towardsStart = k === 'Home' || k === (back ? 'ArrowRight' : 'ArrowLeft');
        return towardsStart ? start === 0 : end === length;
    }
    function composing(e) {
        return !!e && (e.isComposing === true || e.keyCode === 229);
    }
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
    function coalesce(fn) {
        var queued = false;
        return function () {
            if (queued) return;
            queued = true;
            queueMicrotask(function () { queued = false; fn(); });
        };
    }
    function onChecked(fn) {
        document.addEventListener('transitionrun', function (e) {
            if (e.propertyName === '--sedna-checked') fn();
        });
    }
    function reducedMotion() { return window.matchMedia('(prefers-reduced-motion: reduce)').matches; }
    function zoomOf(el) {
        var z = el.currentCSSZoom;
        if (typeof z === 'number' && z > 0) return z;
        z = 1;
        for (var at = el; at; at = at.parentElement) z *= parseFloat(getComputedStyle(at).zoom) || 1;
        return z;
    }
    function msOf(value, fallback) {
        var s = String(value).trim(), n = parseFloat(s);
        if (!isFinite(n)) return fallback;
        return /[^m]s$/.test(s) ? n * 1000 : n;
    }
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
    function el(target) {
        if (typeof target === 'string') return document.getElementById(target);
        return target instanceof Element ? target : null;
    }
    var named = 0;
    function idOf(node, prefix) {
        if (!node.id) node.id = prefix + ++named;
        return node.id;
    }
    function targeting(panel) {
        return panel.id ? document.querySelector('[popovertarget="' + CSS.escape(panel.id) + '"]') : null;
    }
    function sheetWidth() { return window.matchMedia('(max-width: 767px)').matches; }
    function scroller(node, axis, script) {
        var style = getComputedStyle(node), o = axis === 'x' ? style.overflowX : style.overflowY;
        return o === 'auto' || o === 'scroll' || (script === true && o === 'hidden');
    }
    function scrolls(node, axis) {
        return (axis === 'x' ? node.scrollWidth > node.clientWidth : node.scrollHeight > node.clientHeight)
            && scroller(node, axis);
    }
    function scrollerOf(node) {
        for (var p = node.parentElement; p && p !== document.body && p !== document.documentElement; p = p.parentElement) {
            if (scroller(p, 'y')) return p;
        }
        return null;
    }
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
                for (i -= 2; i >= 0 && time - points[i].time < FLICK_WINDOW; i--) first = points[i];
                return (last.at - first.at) / Math.max(1, time - first.time);
            }
        };
    }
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
    function onBackdrop(dialog, e) {
        if (e.target !== dialog) return false;
        var r = dialog.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    }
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
        if (ui.settings) ui.settings.apply();
    };
})(window.sednaUi);
(function (ui) {
    var opened = [];     // modal dialogs, in the order they opened — the top layer's order
    var listeners = [];
    function isModal(el) {
        return !!el && el.isConnected && el.matches('dialog:modal');
    }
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
    var closers = [];
    window.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || ui._.composing(e)) return;
        for (var i = 0; i < closers.length && !e.defaultPrevented; i++) closers[i](e);
    });
    var watched = [];
    var observer = null;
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
(function (ui) {
    var root = document.documentElement;
    function pointer(yes) {
        if (yes === (root.getAttribute('data-input') === 'pointer')) return;
        if (yes) root.setAttribute('data-input', 'pointer');
        else root.removeAttribute('data-input');
    }
    if (window.matchMedia('(hover: none) and (pointer: coarse)').matches) pointer(true);
    document.addEventListener('pointerdown', function () { pointer(true); }, true);
    document.addEventListener('keydown', function (e) {
        if (!ui._.composing(e) && ['Shift', 'Control', 'Alt', 'Meta'].indexOf(e.key) < 0) pointer(false);
    }, true);
    document.addEventListener('keyup', function (e) { if (e.key === 'Tab') pointer(false); }, true);
    ui._.keyboardFocus = function (el) {
        return el.matches(':focus-visible') && root.getAttribute('data-input') !== 'pointer';
    };
})(window.sednaUi);
(function (ui) {
    var core = ui._;
    var config = core.config, key = core.key, readRaw = core.readRaw;
    function systemPrefersLight() {
        return window.matchMedia('(prefers-color-scheme: light)').matches;
    }
    function bootTag() {
        return document.querySelector('script[data-variant-default], script[data-theme-default], '
            + 'script[data-app-attrs], script[src*="Sedna.UI.boot"]');
    }
    function variantDefault() {
        var tag = bootTag();
        var v = tag && tag.getAttribute('data-variant-default');
        return (v === 'light' || v === 'dark' || v === 'system') ? v : 'dark';
    }
    function variantMode() {
        var v = readRaw(key('variant'));
        return (v === 'light' || v === 'dark' || v === 'system') ? v : variantDefault();
    }
    (function () {
        var tag = bootTag();
        var name = tag && tag.getAttribute('data-theme-default');
        if (name && config.themeDefault === 'sedna') config.themeDefault = name;
    })();
    function appNames() {
        var tag = document.querySelector('script[data-app-attrs]');
        var list = ((tag && tag.getAttribute('data-app-attrs')) || '').split(/\s+/);
        return list.filter(function (name) { return /^[a-z][a-z0-9-]*$/.test(name); });
    }
    function storedContrast(stored) {
        if (stored === 'more' || stored === 'off' || stored === 'system') return stored;
        var attr = document.documentElement.getAttribute('data-contrast');
        return (attr === 'more' || attr === 'off') ? attr : 'system';
    }
    function storedDensity(stored) {
        var density = stored === null ? document.documentElement.getAttribute('data-density') : stored;
        return density === 'compact' || density === 'touch' ? density : 'comfortable';
    }
    var listeners = [];
    function notify() {
        var current = ui.settings.load();
        listeners.slice().forEach(function (fn) {
            try { fn(current); } catch (e) { /* a bad listener is not the theme's problem */ }
        });
    }
    var own = document.documentElement.sednaOwn || {};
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
                lang:    core.language(g('lang')) || document.documentElement.lang
                             || (navigator.language || 'en').slice(0, 2).toLowerCase(),
                theme:   g('theme') || config.themeDefault,
                variant: variantMode(),
                cvd:     (g('cvd') === null ? document.documentElement.getAttribute('data-cvd') : g('cvd')) === '1',
                contrast: storedContrast(g('contrast')),
                density: storedDensity(g('density')),
                dir:     g('dir') === 'rtl' ? 'rtl' : (g('dir') === 'ltr' ? 'ltr'
                             : (document.documentElement.dir || 'ltr'))
            };
        },
        save: function (k, value) {
            if (value === null || value === undefined) { forget(k); this.apply(); return; }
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
            var contrast = g('contrast');
            put('data-contrast', contrast === 'more' || contrast === 'off' ? contrast : contrast === 'system' ? null : undefined);
            var density = g('density');
            put('data-density', density === 'compact' || density === 'touch' ? density : density === 'comfortable' ? null : undefined);
            var dir = g('dir');
            put('dir', dir === 'rtl' || dir === 'ltr' ? dir : undefined);
            appNames().forEach(function (name) {
                var value = g(name);
                put('data-app-' + name, value === null ? undefined : value);
            });
            notify();
        },
        onChange: function (fn) {
            if (typeof fn !== 'function') return function () { };
            listeners.push(fn);
            return function () {
                var at = listeners.indexOf(fn);
                if (at >= 0) listeners.splice(at, 1);
            };
        }
    };
    window.addEventListener('storage', function (e) {
        try {
            if (e.storageArea !== localStorage) return;
            if (e.key !== null && e.key.indexOf(key('')) !== 0) return;
        } catch (x) { return; }
        ui.settings.apply();
    });
    window.matchMedia('(prefers-color-scheme: light)').addEventListener('change', function () {
        if (variantMode() === 'system') ui.settings.apply();
    });
})(window.sednaUi);
(function (ui) {
    var EMPTY_CLONE = 'select:has(> button > selectedcontent:empty)';
    function repair(root) {
        var found = (root || document).querySelectorAll(EMPTY_CLONE);
        var n = 0;
        for (var i = 0; i < found.length; i++) {
            var sel = found[i];
            if (sel.multiple || sel.selectedIndex < 0) continue;
            sel.selectedIndex = sel.selectedIndex;
            n++;
        }
        return n;
    }
    ui.select = {
        refresh: function (root) { return repair(root); }
    };
    var queued = false;
    function schedule() {
        if (queued) return;
        queued = true;
        setTimeout(function () { queued = false; repair(); }, 0);
    }
    function onMutations(records) {
        for (var i = 0; i < records.length; i++) {
            if (records[i].addedNodes.length) { schedule(); return; }
        }
    }
    schedule();
    document.addEventListener('DOMContentLoaded', schedule);
    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) schedule();
    });
    new MutationObserver(onMutations)
        .observe(document.documentElement, { childList: true, subtree: true });
})(window.sednaUi);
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
            ui._.layer.raise(tipEl);
            return tipEl;
        }
        function trigger(t) {
            if (!t || !t.closest) return null;
            var el = t.closest('[data-tip]');
            if (!el) return null;
            if (typeof api.gate === 'function' && !api.gate(el)) return null;
            if (api.enabled === false) return null;
            return el;
        }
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
            var vis = (el.innerText || '').trim();
            if (vis && vis.indexOf(tip) !== -1 && !clipped(el)) return hide();
            owner = null;
            put(tip, el.getBoundingClientRect(), side(el));
            link(el, tip);
            if (unwatch) unwatch();
            unwatch = ui._.layer.whenGone(el, function () { unwatch = null; if (current === el || held === el) { held = null; hide(); } });
        }
        function side(el) {
            var pos = el.getAttribute('data-tip-pos') || (el.closest('.sidebar') ? 'inline-end' : null);
            if (pos !== 'inline-start' && pos !== 'inline-end') return pos;
            var rtl = getComputedStyle(el).direction === 'rtl';
            return (pos === 'inline-end') !== rtl ? 'right' : 'left';
        }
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
        function put(text, r, preferred) {
            var box = ensureEl();
            box.textContent = text;
            box.style.left = '0px';
            box.style.top = '0px';
            box.classList.add('sedna-tip--visible');
            var b = box.getBoundingClientRect();
            var pos = preferred || 'top';
            var gap = 8, m = 6, vw = window.innerWidth, vh = window.innerHeight;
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
            x = Math.max(m, Math.min(x, vw - b.width - m));
            y = Math.max(m, Math.min(y, vh - b.height - m));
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
            tipEl.inert = true;
            clearTimeout(clearTimer);
            clearTimer = setTimeout(function () {
                if (tipEl.classList.contains('sedna-tip--visible')) return;
                tipEl.textContent = '';
                if (tipEl.matches(':popover-open')) tipEl.hidePopover();
            }, FADE);
        }
        function leaveSoon() {
            clearTimeout(leaveTimer);
            leaveTimer = setTimeout(hide, LEAVE_GRACE);
        }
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
            if (e.relatedTarget && (el.contains(e.relatedTarget) || (tipEl && tipEl.contains(e.relatedTarget)))) return;
            leaveSoon();
        });
        document.addEventListener('focusin', function (e) {
            var el = trigger(e.target);
            if (el && ui._.keyboardFocus(el)) { current = el; place(el); }   // no delay for keyboard focus
        });
        function owned(node) { return !!owner && node instanceof Node && owner.contains(node); }
        document.addEventListener('focusout', function (e) {
            if (!owned(e.relatedTarget)) hide();
        });
        document.addEventListener('mousedown', function (e) {
            if (tipEl && e.target instanceof Node && tipEl.contains(e.target)) return;   // selecting the hint's text
            if (owned(e.target)) return;
            if (!held) hide();   // a click dismisses its own hint; a long press is showing it
        });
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
            if (e.pointerType === 'touch' && holdTimer && !held) { clearTimeout(holdTimer); holdTimer = null; }
        }, true);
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
            at: function (rect, text, pos, of) {
                if (!text || !rect || api.enabled === false) return hide();
                current = null;
                owner = of || null;
                unlink();
                clearTimeout(showTimer);
                clearTimeout(leaveTimer);
                put(String(text), rect, pos);
            },
            setEnabled: function (on) {
                api.enabled = on !== false;
                if (!api.enabled) hide();
            }
        };
        return api;
    })();
})(window.sednaUi);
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
    function set(box, on) {
        if (box.checked === on || !changeable(box)) return;
        box.checked = on;
        changing = true;
        try { box.dispatchEvent(new Event('change', { bubbles: true })); }
        finally { changing = false; }
    }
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
(function (ui) {
    var RESTORE_MS = 1400;
    var timers = new WeakMap();   // a button -> the end of its flash
    function textFor(btn) {
        if (btn.hasAttribute('data-copy')) return btn.getAttribute('data-copy') || '';
        var id = btn.getAttribute('data-copy-target');
        var node = id
            ? document.getElementById(id)
            : (btn.closest('.code-block') || document).querySelector('pre');
        return node ? (node.innerText || node.textContent || '') : '';
    }
    function flash(btn, ok) {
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
        ui.copyText(text).then(function (ok) { flash(btn, ok); });
    });
})(window.sednaUi);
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
        syncReadouts();
    }
    ui.range = {
        refresh: function () { syncAll(); }
    };
    function init() {
        syncAll();
        document.addEventListener('input', onInput, true);
        document.addEventListener('reset', function () { setTimeout(soon, 0); }, true);
        new MutationObserver(soon).observe(document.documentElement, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})(window.sednaUi);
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
        var opens = e.altKey && /^Arrow/.test(e.key);
        if (e.key === 'Tab' || e.key === 'Escape' || e.ctrlKey || e.metaKey || (e.altKey && !opens)) return;
        if (t instanceof HTMLInputElement && t.type === 'text') return;   // a combo's input carries `readonly` itself
        e.preventDefault();
    }, true);
    document.addEventListener('mousedown', function (e) {
        if (e.target instanceof HTMLSelectElement && readonly(e.target)) e.preventDefault();
    }, true);
})();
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
    function buttonOf(field) {
        var named = field.id ? document.querySelector('[data-reveal][aria-controls~="' + CSS.escape(field.id) + '"]') : null;
        if (named || !field.parentElement) return named;
        var beside = field.parentElement.querySelectorAll('[data-reveal]');
        for (var i = 0; i < beside.length; i++) if (fieldOf(beside[i]) === field) return beside[i];
        return null;
    }
    function mask(scope) {
        var fields = scope.querySelectorAll('input[data-sedna-revealed]');
        for (var i = 0; i < fields.length; i++) show(fields[i], buttonOf(fields[i]), false);
    }
    document.addEventListener('submit', function (e) {
        if (e.target instanceof HTMLFormElement) mask(e.target);
    }, true);
    window.addEventListener('pageshow', function (e) { if (e.persisted) mask(document); });
    document.addEventListener('click', function (e) {
        var t = e.target;
        var button = t instanceof Element ? t.closest('[data-reveal]') : null;
        if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return;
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
(function (ui) {
    function isBox(list) { return list.classList.contains('listbox'); }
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
    function say(host, kind, from, to, rows) {
        ui._.say(liveFor(host), 'data-transfer-' + kind, {
            count: rows.length, items: rows.map(textOf).join(', '), from: nameOf(from), to: nameOf(to)
        });
    }
    function carry(from, to, rows) {
        var inOrder = sorted(to);
        for (var i = 0; i < rows.length; i++) {
            unselect(from, rows[i]);
            if (inOrder) place(to, rows[i]); else to.appendChild(rows[i]);
        }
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
    function request(host, direction, rows) {
        var pair = lists(host);
        var from = direction === 'add' ? pair.from : pair.to;
        var to = direction === 'add' ? pair.to : pair.from;
        if (!from || !to) return 0;
        if (!rows.length) { say(host, 'none', from, to, rows); return 0; }
        var values = rows.map(valueOf);
        var kind = direction === 'add' ? 'added' : 'removed';
        rows.forEach(function (row) { unselect(from, row); });
        var allowed = host.dispatchEvent(new CustomEvent('sedna-transfer', {
            bubbles: true, composed: true, cancelable: true,
            detail: { direction: direction, values: values }
        }));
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
    document.addEventListener('formdata', function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        var hosts = Array.prototype.slice.call(form.querySelectorAll('[data-transfer][data-transfer-managed]'));
        if (form.matches('[data-transfer][data-transfer-managed]')) hosts.unshift(form);
        for (var i = 0; i < hosts.length; i++) {
            var to = hosts[i].querySelector('[data-transfer-to]');
            var name = to ? (isBox(to) ? to.getAttribute('data-transfer-name') : to.name) : '';
            if (!name || to.matches(':disabled')) continue;
            e.formData.delete(name);
            rowsOf(to).forEach(function (row) {
                var off = isBox(to) ? row.getAttribute('aria-disabled') === 'true' : row.disabled;
                if (!off) e.formData.append(name, valueOf(row));
            });
        }
    });
})(window.sednaUi);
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
(function (ui) {
    function scrolledElement(target) {
        if (target === document || target === window) return document.documentElement;
        return target && target.nodeType === 1 ? target : null;
    }
    function stale(scroller, panel, trigger) {
        if (!scroller || !trigger) return false;
        if (panel === scroller || panel.contains(scroller)) return false;
        return scroller !== trigger && scroller.contains(trigger);
    }
    function closeMenus(scroller) {
        var toggle = document.querySelector('[data-menu-toggle][aria-expanded="true"]');
        if (!toggle) return;
        var anchor = toggle.closest('.menu-anchor');
        var panel = anchor ? anchor.querySelector('.menu') : null;
        if (panel && stale(scroller, panel, toggle)) ui.menu.closeAll();
    }
    function closePopovers(scroller) {
        var open = document.querySelectorAll('.popover:popover-open');
        for (var i = 0; i < open.length; i++) {
            var panel = open[i];
            var trigger = ui.popover ? ui.popover.triggerOf(panel)
                : ui._.targeting(panel);
            if (stale(scroller, panel, trigger)) {
                panel.hidePopover();
            }
        }
    }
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
    function closeCombos(scroller) {
        var open = document.querySelectorAll('[data-combo] .form-combo-input[aria-expanded="true"]');
        for (var i = 0; i < open.length; i++) {
            var host = open[i].closest('[data-combo]');
            if (host.classList.contains('form-combo--inline')) continue;
            if (ui._.sheetWidth() && !host.hasAttribute('data-combo-anchored')) continue;
            var panel = host.querySelector('.form-combo-panel');
            var box = host.querySelector('.form-combo-box');
            if (panel && stale(scroller, panel, box) && !ui._.comboStands(host)) ui.combo.close(host);
        }
    }
    document.addEventListener('scroll', function (e) {
        var scroller = scrolledElement(e.target);
        if (!scroller) return;
        closeMenus(scroller);
        closePointMenus(scroller);
        closePopovers(scroller);
        closeCombos(scroller);
    }, true);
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
            var now = ui.popover ? ui.popover.triggerOf(panel) : null;
            if (now && now !== trigger) return;
            if (panel.matches(':popover-open')) panel.hidePopover();
        }));
    }, true);
})(window.sednaUi);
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
    function rowsOf(grid) {
        return Array.prototype.filter.call(grid.rows, function (r) {
            return r.cells.length > 0 && r.getClientRects().length > 0;
        });
    }
    function cellsOf(row) { return Array.prototype.slice.call(row.cells); }
    function colOf(cell) {
        var col = 0;
        for (var c = cell.previousElementSibling; c; c = c.previousElementSibling) col += c.colSpan || 1;
        return col;
    }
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
    function lostFocus() {
        var a = document.activeElement;
        return (a === null || a === document.body) && document.hasFocus();
    }
    function controlsIn(cell) {
        return Array.prototype.filter.call(cell.querySelectorAll(CONTROLS), function (el) {
            return !el.classList.contains('cell-editor') && cellOf(el) === cell;
        });
    }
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
    function reveal(cell) {
        var x = scroller(cell, 'x');
        if (x && getComputedStyle(cell).position !== 'sticky') {
            var box = x.getBoundingClientRect();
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
            var a = document.activeElement;
            if (s.rowEdit && holder === grid && (lostFocus() || (s.rowEdit.contains(a) && a.classList.contains('cell-editor'))))
                cell.focus({ preventScroll: true });
            s.rowEdit = null;
        }
    }
    var unseen = new ResizeObserver(function (entries) {
        entries.forEach(function (e) {
            if (!e.target.getClientRects().length) return;
            unseen.unobserve(e.target);
            refresh(e.target);
        });
    });
    function firstStop(grid, rows) {
        var marked = grid.querySelectorAll('td[tabindex="0"], th[tabindex="0"]');
        for (var i = 0; i < marked.length; i++) if (gridOf(marked[i]) === grid) return marked[i];
        for (var r = 0; r < rows.length; r++) if (rows[r].parentElement === grid.tBodies[0]) return rows[r].cells[0];
        return rows[0].cells[0];
    }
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
    function pageRows(grid, cell) {
        var y = scroller(cell, 'y');
        var height = y ? y.clientHeight * ui._.zoomOf(y) : window.innerHeight;
        var row = cell.parentElement.getBoundingClientRect().height || 1;
        var head = grid.tHead && y && getComputedStyle(grid.tHead).position === 'sticky' ? grid.tHead.getBoundingClientRect().height : 0;
        var foot = grid.tFoot && y && getComputedStyle(grid.tFoot).position === 'sticky' ? grid.tFoot.getBoundingClientRect().height : 0;
        return Math.max(1, Math.floor((height - head - foot) / row) - 1);
    }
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
    function begin(grid, cell, caretAtEnd) {
        var editor = editorOf(cell);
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
    var loading = [];           // rows opened with data-tree-lazy, waiting for their children
    function isTree(grid) { return grid.getAttribute('role') === 'treegrid'; }
    function levelOf(row) {
        var n = parseInt(row.getAttribute('aria-level'), 10);
        return n > 0 ? n : 1;
    }
    function bodyRows(grid) {
        var out = [];
        for (var b = 0; grid.tBodies && b < grid.tBodies.length; b++) {
            var rows = grid.tBodies[b].rows;
            for (var i = 0; i < rows.length; i++) if (rows[i].cells.length) out.push(rows[i]);
        }
        return out;
    }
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
    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || !(e.target instanceof Element) || ui._.composing(e)) return;
        if (ui.drag && ui.drag.active && ui.drag.active() !== null) return;
        var cell = cellOf(e.target);
        if (!cell) return;
        var grid = gridOf(cell);
        var layer = e.target.closest('[popover], [role="menu"], [role="listbox"], dialog');
        if (layer && cell.contains(layer)) return;
        if (e.key !== 'Tab' && e.target.matches('input[aria-expanded="true"]')) return;
        for (var k = 0; k < core.keys.length; k++) {
            if (core.keys[k](e, grid, cell)) return;
        }
        if (e.target !== cell) {
            var editor = editorOf(cell);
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
            if (rowsOf(grid).indexOf(anchor.parentElement) < 0) anchor = s.anchor = cell;
            go(grid, cell);
            pick(grid, anchor, cell);
            return;
        }
        var control = e.target.closest(CONTROLS);
        if (control && control !== cell && cell.contains(control)) return;
        clearPick(grid);
        activate(grid, cell);
    });
    document.addEventListener('dblclick', function (e) {
        var cell = e.target instanceof Element ? cellOf(e.target) : null;
        if (!cell || cell.hasAttribute('data-editing') || rowEditing(cell)) return;
        var grid = gridOf(cell);
        begin(grid, cell, true);
    });
    ui.grid = {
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
        expanded: function (grid) {
            grid = ui._.el(grid);
            if (!grid) return [];
            return bodyRows(grid).filter(function (r) { return expandable(r) && expanded(r); }).map(valueOf);
        },
        refresh: function (grid) {
            refresh(ui._.el(grid));
        }
    };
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
(function (ui) {
    function rowsOf(head) {
        var rows = [];
        for (var el = head.nextElementSibling; el && !el.classList.contains('sticky-group-head'); el = el.nextElementSibling)
            rows.push(el);
        return rows;
    }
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
    function applyAll() {
        var toggles = document.querySelectorAll('[data-group-toggle]'), folded = new Set();
        for (var i = 0; i < toggles.length; i++) apply(toggles[i]).forEach(function (row) { folded.add(row); });
        var marked = document.querySelectorAll('[data-group-hidden]');
        for (var j = 0; j < marked.length; j++) if (!folded.has(marked[j])) marked[j].removeAttribute('data-group-hidden');
    }
    ui.groups = {
        toggle: function (target) {
            var toggle = ui._.el(target);
            if (!toggle) return;
            toggle.setAttribute('aria-expanded', toggle.getAttribute('aria-expanded') === 'false' ? 'true' : 'false');
            apply(toggle);
        },
        refresh: function () { applyAll(); }
    };
    document.addEventListener('click', function (e) {
        var toggle = e.target instanceof Element ? e.target.closest('[data-group-toggle]') : null;
        if (!toggle) return;
        if (toggle.getAttribute('data-group-toggle') === 'managed') return;
        ui.groups.toggle(toggle);
    });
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
(function (ui) {
    var typed = new WeakMap();
    var anchors = new WeakMap();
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
        values: function (target) {
            var box = ui._.el(target);
            return box ? optionsOf(box).filter(isOn).map(valueOf) : [];
        }
    };
})(window.sednaUi);
(function (ui) {
    var HOLDER = '.menu-anchor, .user-widget';
    function panelOf(toggle) {
        var anchor = toggle.closest(HOLDER);
        return anchor ? anchor.querySelector('.menu') : null;
    }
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
        if (open && ui._.layer) {
            var toggleStays = ui._.layer.whenGone(toggle, function () { if (panel.isConnected) { lower(panel); panel.hidden = true; } });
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
    function outside(panel, e) {
        var r = panel.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    }
    ui.menu = {
        closeAll: function () { closeAll(null); }
    };
    document.addEventListener('click', function (e) {
        var toggle = e.target.closest('[data-menu-toggle]');
        if (toggle) {
            var panel = panelOf(toggle);
            if (!panel) return;
            e.preventDefault();
            var open = toggle.getAttribute('aria-expanded') === 'true';
            closeAll(toggle);
            setOpen(toggle, panel, !open);
            return;
        }
        var item = e.target.closest('.menu-item');
        if (item && item.hasAttribute('data-menu-sub')) return;
        if (item) {
            var home = item.closest(HOLDER);
            var back = home ? home.querySelector('[data-menu-toggle]') : null;
            closeAll(null);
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
        e.preventDefault();
        closeSub(opener);
        opener.focus();
    });
    ui._.layer.onEscape(function (e) {
        var open = document.querySelector('[data-menu-toggle][aria-expanded="true"]');
        if (!open) return;
        e.preventDefault();
        closeAll(null);
        open.focus();
    });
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
        setTimeout(function () {
            if (!menu.contains(document.activeElement)) closeMenu(menu);
        }, 0);
    });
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
    function syncSub(anchor, inside) {
        var sub = anchor.querySelector(':scope > .menu-sub');
        if (!sub) return;
        var open = inside || anchor.hasAttribute('data-open') || anchor.hasAttribute('data-hover') || anchor.matches(':hover, :focus-within');
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        var waiting = !!menu && menu.hasAttribute('data-sub-waiting') && !anchor.hasAttribute('data-closing') && !anchor.hasAttribute('data-open');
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
    function closeSub(item) {
        var anchor = item.closest('.menu-sub-anchor');
        if (!anchor) return;
        anchor.setAttribute('data-closed', '');
        setSub(item, false);
    }
    document.addEventListener('keydown', function (e) {
        var first = e.key === 'ArrowDown' || e.key === 'Home' || e.key === 'PageUp';
        if ((!first && ['ArrowUp', 'End', 'PageDown'].indexOf(e.key) < 0) || e.defaultPrevented || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || ui._.composing(e)) return;
        var btn = e.target === document.body ? document.querySelector('[data-menu-toggle][aria-expanded="true"]') : e.target;
        if (!(btn instanceof Element) || !btn.matches('[data-menu-toggle], [popovertarget]')) return;
        var panel = btn.hasAttribute('data-menu-toggle') ? panelOf(btn) : document.getElementById(btn.getAttribute('popovertarget'));
        if (!panel || !panel.classList.contains('menu')) return;
        var shown = btn.hasAttribute('data-menu-toggle') ? btn.getAttribute('aria-expanded') === 'true' : panel.matches(':popover-open');
        if (!shown && e.key.indexOf('Arrow') !== 0) return;
        e.preventDefault();
        if (!shown) btn.click();
        var list = items(panel);
        var to = first ? list[0] : list[list.length - 1];
        if (!filterOf(panel) && to) to.focus();
    });
    document.addEventListener('keydown', function (e) {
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
            if (!typed.has(menu)) typed.set(menu, {});
            next = ui._.typeahead(typed.get(menu), e.key, list, item, labelOf);
        }
        if (!next) return;
        e.preventDefault();
        next.focus();
    });
    var typed = new WeakMap();   // a menu -> the letters typed into it so far
    function labelOf(item) { return item.getAttribute('data-label') || item.textContent; }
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
        var kids = menu.children, group = [], live = false;
        function close() {
            for (var g = 0; g < group.length; g++) {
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
    var held = null;   // { anchor, menu, hull, rect, near, timer, x, y } while a submenu is held for the pointer
    function delayOf(anchor) {
        return ui._.msOf(getComputedStyle(anchor).getPropertyValue('--menu-sub-close-delay'), 0);
    }
    function settle(anchor) {
        if (held && held.anchor === anchor) { clearTimeout(held.timer); held = null; }
        anchor.removeAttribute('data-closing');
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        if (menu && !menu.querySelector('.menu-sub-anchor[data-closing]')) menu.removeAttribute('data-sub-waiting');
    }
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
    function distance(r, x, y) {
        var dx = Math.max(r.left - x, 0, x - r.right), dy = Math.max(r.top - y, 0, y - r.bottom);
        return Math.sqrt(dx * dx + dy * dy);
    }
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
        var d = distance(held.rect, e.clientX, e.clientY);
        if (d < held.near) {
            held.near = d;
            clearTimeout(held.timer);
            held.timer = setTimeout(rest, delayOf(held.anchor));
        }
    }, true);
    document.addEventListener('pointerover', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (!anchor) return;
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        settle(anchor);   // back on a held row, or on its submenu: the hold is over
        anchor.removeAttribute('data-closed');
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
    var point = null;
    var origins = new WeakMap();   // a menu opened at a point -> the element it is about, or null
    function pointAt(x, y) {
        if (!point) {
            point = document.createElement('span');
            point.setAttribute('aria-hidden', 'true');
            point.className = 'menu-point';
            document.body.appendChild(point);
        }
        var z = ui._.zoomOf(point.parentElement);
        point.style.left = Math.round(x / z) + 'px';
        point.style.top = Math.round(y / z) + 'px';
        return point;
    }
    function openAt(panel, x, y, on) {
        panel = ui._.el(panel);
        on = ui._.el(on);
        if (!panel) return false;
        if (down.size) {
            if (touching) { holdGuard.arm(); mute = true; }
            waiting.push(function () { show(panel, x, y, on); });
            return true;
        }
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
        panel.setAttribute('data-menu-at-point', '');
        try { panel.showPopover(); } catch (err2) { panel.removeAttribute('data-menu-at-point'); return; }
        if (startFilter(panel)) return;
        var first = items(panel)[0];
        if (first) first.focus();
    }
    ui.menu.openAt = openAt;
    ui._.menuOrigin = function (panel) { return origins.has(panel) ? origins.get(panel) : undefined; };
    var down = new Set();   // the pointers that are down
    var touching = false;   // the last press was a finger's
    var released = false;   // a finger has lifted and its click has not come yet
    var RELEASE = 500;      // ms that click may take
    var releaseTimer = 0;
    var mute = false;       // a menu was asked for in this press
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
    function away() { down.clear(); wake(); }
    window.addEventListener('blur', away);
    document.addEventListener('visibilitychange', function () { if (document.hidden) away(); });
    document.addEventListener('mousedown', function (e) {
        if (e.button !== 2 && !(e.button === 0 && e.ctrlKey)) return;
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        if (!on || !document.getElementById(on.getAttribute('data-menu-context'))) return;
        e.preventDefault();
    });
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
    document.addEventListener('click', function (e) {
        var item = e.target instanceof Element ? e.target.closest('.menu-item') : null;
        if (!item || item.hasAttribute('data-menu-sub')) return;
        var panel = item.closest('.menu[popover]:not([data-menu-raised])');
        if (panel && panel.matches(':popover-open')) panel.hidePopover();
    });
})(window.sednaUi);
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
    document.addEventListener('focusout', function (e) {
        var field = e.target;
        if (!(field instanceof Element) || !field.matches(FIELD)) return;
        var edit = edits.get(itemOf(field));
        setTimeout(function () {
            if (!edit || edit.over || !field.isConnected || !document.hasFocus() || document.activeElement === field) return;
            edit.focused = false;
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
(function (ui) {
    var triggers = new WeakMap();
    var pinned = new WeakSet();   // hover cards a click has pinned open
    function isOpen(panel) {
        return panel.matches(':popover-open');
    }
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
        if (trigger && was && was !== trigger && isOpen(panel)) {
            if (was.hasAttribute('data-popover') && expandable(was)) was.setAttribute('aria-expanded', 'false');
            hide(panel);
        }
        try {
            if (trigger) panel.showPopover({ source: trigger });
            else panel.showPopover();
        } catch (err) { /* already open, or not a popover */ }
    }
    function hide(panel) {
        if (panel && panel.matches(':popover-open')) panel.hidePopover();
    }
    ui.popover = {
        show: function (panel, trigger) { show(ui._.el(panel), ui._.el(trigger)); },
        hide: function (panel) { hide(ui._.el(panel)); },
        toggle: function (target, trigger) {
            var panel = ui._.el(target);
            if (!panel) return;
            if (isOpen(panel)) hide(panel); else show(panel, ui._.el(trigger));
        },
        triggerOf: function (target) {
            var panel = ui._.el(target);
            return panel ? triggers.get(panel) || ui._.targeting(panel) : null;
        }
    };
    function target(trigger) {
        var id = trigger.getAttribute('data-popover');
        return id ? document.getElementById(id) : null;
    }
    var pending = null;   // { panel, trigger, observer } while the app fills a panel
    function cancelFill() {
        if (pending) pending.observer.disconnect();
        pending = null;
    }
    function request(panel, trigger, pin) {
        cancelFill();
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
    var wasOpen = null, wasAt = null;
    document.addEventListener('pointerdown', function (e) {
        var trigger = e.target instanceof Element ? e.target.closest('[data-popover]') : null;
        var panel = trigger ? target(trigger) : null;
        wasOpen = wasAt = null;
        if (panel && isOpen(panel)) { wasOpen = panel; wasAt = triggers.get(panel) || null; }
    }, true);
    function openAt(panel, trigger) {
        var at = wasOpen === panel ? wasAt : (isOpen(panel) ? triggers.get(panel) : null);
        wasOpen = wasAt = null;
        return at === trigger;
    }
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
        if (trigger && !press) enter(trigger);
    });
    document.addEventListener('focusout', function (e) {
        var el = e.target instanceof Element ? e.target : null;
        if (el && (el.closest('[data-popover][data-popover-hover]') || (hovered && hovered.contains(el)))) leave();
    });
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
        if (fired && e.type === 'pointercancel') held = null;
    }
    document.addEventListener('pointerup', lift, true);
    document.addEventListener('pointercancel', lift, true);
    document.addEventListener('click', function (e) {
        if (!pressedOn || !(e.target instanceof Node) || !pressedOn.contains(e.target) || !pressed.take()) return;
        pressedOn = null;
        e.preventDefault();
        e.stopImmediatePropagation();
    }, true);
    document.addEventListener('contextmenu', function (e) {
        if ((press && press.trigger.contains(e.target)) || (pressedOn && pressedOn.contains(e.target))) e.preventDefault();
    }, true);
    document.addEventListener('keydown', function (e) {
        held = null;
        if (e.key === 'Escape' && !ui._.composing(e)) { clearTimeout(hoverTimer); cancelFill(); }
    }, true);
    document.addEventListener('toggle', function (e) {
        var panel = e.target;
        if (!panel || !panel.matches || !panel.matches('[popover]')) return;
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
    function reach(grid, index) {
        var s = stateOf(grid), rows = rowsOf(grid), row = rowAt(grid, index, rows);
        s.at = index;
        if (row) {
            s.pending = null;
            s.value = valueOf(row);
            settle(grid, rows, row);
            row.focus({ preventScroll: true });
            row.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            ui._.grid.revealRow(row);
            return row;
        }
        s.value = null;
        s.pending = s.pending && s.pending.index === index ? s.pending : { index: index, tries: 0 };
        settle(grid, rows, null);
        holder = grid;
        if (document.activeElement !== grid) grid.focus({ preventScroll: true });
        scrollTowards(grid, index, rows);
        return null;
    }
    function lostFocus() {
        var a = document.activeElement;
        return (a === null || a === document.body) && document.hasFocus();
    }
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
    function target(e, grid, rows, at) {
        var count = countOf(grid, rows), cols = columnsOf(grid, rows), last = count - 1;
        var tiles = grid.tagName !== 'TABLE';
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
    document.addEventListener('mousedown', function (e) {
        if (e.shiftKey && e.button === 0 && rowOf(e.target) && !e.target.closest('input, textarea, select')) e.preventDefault();
    });
    document.addEventListener('click', function (e) {
        if (opening || !(e.target instanceof Element)) return;
        var link = e.target.closest('a[data-row-open]');
        if (link && rowOf(link)) e.preventDefault();
    }, true);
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
        go: function (grid, index) {
            grid = ui._.el(grid);
            if (!grid || !grid.matches(SELECTOR)) return;
            var rows = rowsOf(grid), last = countOf(grid, rows) - 1;
            if (last < 0) return;
            index = Math.max(0, Math.min(last, Math.round(Number(index)) || 0));
            only(grid, reach(grid, index), index);
        },
        values: function (grid) {
            grid = ui._.el(grid);
            return grid ? rowsOf(grid).filter(selected).map(valueOf) : [];
        }
    };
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
(function (ui) {
    var SELECTOR = '.sedna-scroll-x, .sedna-scroll-fit';
    var sizes = new ResizeObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
            var t = entries[i].target;
            var el = t.matches(SELECTOR) ? t : t.closest(SELECTOR);
            if (el) mark(el);
        }
    });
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
        if (!e.cancelable || e.defaultPrevented || e.ctrlKey || e.shiftKey || !e.deltaY || Math.abs(e.deltaX) > Math.abs(e.deltaY)) return;
        if (!frame.hasAttribute('data-scroll-page-first') || !frame.hasAttribute('data-scroll-fit')) return;
        if (scrollsInside(e.target, frame)) return;
        var scroller = ui._.scrollerOf(frame), page = scroller || document.scrollingElement;
        var off = frame.getBoundingClientRect().top - dockOf(frame, scroller);
        if (Math.abs(off) <= 1 || (off < 0 && e.deltaY > 0)) return;
        var room = e.deltaY > 0 ? page.scrollHeight - page.clientHeight - page.scrollTop : page.scrollTop;
        if (room <= 1) return;
        var z = ui._.zoomOf(page);
        var by = e.deltaY * (e.deltaMode === 1 ? 16 : e.deltaMode === 2 ? page.clientHeight * z : 1);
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
        var holder = scope !== document && scope.closest ? scope.closest(SELECTOR) : null;
        if (holder) { mark(holder); track(holder); }
    }
    document.addEventListener('scroll', function (e) {
        var el = e.target;
        if (el && el.classList && el.matches(SELECTOR)) mark(el);
    }, true);
    window.addEventListener('resize', function () { markAll(); });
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
(function (ui) {
    function fits(el) {
        return el.scrollHeight <= el.clientHeight + 1 && el.scrollWidth <= el.clientWidth + 1;
    }
    function restart(scroller) {
        var driven = document.getAnimations().filter(function (a) {
            return a.timeline && a.timeline.source === scroller && a.effect && a.effect.target;
        });
        var targets = [], holders = [];
        driven.forEach(function (a) {
            var t = a.effect.target, list = a.effect.pseudoElement ? holders : targets;
            if (list.indexOf(t) < 0) list.push(t);
        });
        targets.forEach(function (t) { t.style.animation = 'none'; });
        holders.forEach(function (t) { t.setAttribute('data-sedna-retime', ''); });
        void document.documentElement.offsetWidth;
        targets.forEach(function (t) {
            t.style.removeProperty('animation');
            if (!t.getAttribute('style')) t.removeAttribute('style');
        });
        holders.forEach(function (t) { t.removeAttribute('data-sedna-retime'); });
    }
    document.addEventListener('scroll', function (e) {
        var el = e.target === document ? document.scrollingElement : e.target;
        if (el && el.nodeType === 1 && fits(el)) restart(el);
    }, true);
})(window.sednaUi);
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
    function read() {
        var sel = window.getSelection();
        if (!sel.rangeCount || sel.isCollapsed) return null;
        var host = hostOf(sel.anchorNode);
        if (!host || hostOf(sel.focusNode) !== host) return null;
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
        bar.style.left = '0px';
        bar.style.top = '0px';
        var z = ui._.zoomOf(bar), w = bar.offsetWidth * z, h = bar.offsetHeight * z;
        var vw = document.documentElement.clientWidth, vh = document.documentElement.clientHeight;
        var side = 'top';
        var top = rect.top - GAP - h;
        if (top < MARGIN) { side = 'bottom'; top = rect.bottom + GAP; }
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
        if (open && !open.bar.contains(document.activeElement)) close(false);
    }
    function controls(bar) { return ui._.toolbar.items(bar); }
    document.addEventListener('pointerdown', function (e) {
        if (open && open.bar.contains(e.target)) return;
        pressing = true;
    }, true);
    document.addEventListener('mousedown', function (e) {
        if (open && open.bar.contains(e.target)) e.preventDefault();
    }, true);
    function released() {
        if (!pressing) return;
        pressing = false;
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
    document.addEventListener('scroll', function (e) {
        if (!open) return;
        var t = e.target;
        if (t && t.nodeType === 1 && open.bar.contains(t)) return;
        close(false);
    }, true);
    window.addEventListener('resize', function () { if (open) update(); });
    ui.selection = {
        current: function () {
            return open ? { text: open.text, item: open.item, source: open.host.id || null } : null;
        },
        close: function () { close(true); }
    };
})(window.sednaUi);
(function (ui) {
    var BAR = '[role="toolbar"]';
    var CONTROL = 'button, [href], input:not([type="hidden"]), select, textarea, summary, [role="button"], [tabindex]';
    var OWN = '.menu, [role="menu"], [popover], dialog, ' + BAR;
    var kept = new WeakMap();      // the stop last used in each toolbar
    var watched = new WeakSet();   // the toolbars being watched for a change in their controls
    var pending = new Set();       // toolbars to settle once the change in hand is done
    function owned(bar) { return !!bar.closest('[data-editor]'); }
    function inRow(bar, el) {
        for (var p = el.parentElement; p && p !== bar; p = p.parentElement) {
            if (p.matches(OWN)) return false;
        }
        return true;
    }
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
    function rove(bar) {
        if (owned(bar)) return;
        watch(bar);
        var list = items(bar), last = kept.get(bar);
        var stop = last && list.indexOf(last) !== -1 ? last : list[0];
        if (!stop) {
            var all = items(bar, false);
            stop = last && all.indexOf(last) !== -1 ? last : all[0];
        }
        if (stop) setStop(bar, stop);
    }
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
        if (ui._.keepsKeys(e.target)) {
            if (ui._.keyIdle(e.target, e.key)) e.preventDefault();
            return;
        }
        e.preventDefault();
        list[(to + list.length) % list.length].focus();
    });
    function start() {
        roveAll();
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
    function setExpanded(item, open) {
        if (!expandable(item) || expanded(item) === open) return false;
        var tree = treeOf(item);
        item.setAttribute('aria-expanded', String(open));
        var lazy = open && item.hasAttribute('data-tree-lazy');
        if (lazy && item.getAttribute('aria-busy') !== 'true') {
            item.setAttribute('aria-busy', 'true');
            loading.push(item);
        }
        if (!open && tree && !inCombo(tree)) {
            var group = groupOf(item);
            if (group && group.contains(document.activeElement)) focusItem(tree, item);
            settleStop(tree);
        }
        if (open) send(item, 'sedna-tree-expand', { item: valueOf(item), lazy: lazy });
        else send(item, 'sedna-tree-collapse', { item: valueOf(item), lazy: false });
        return true;
    }
    function settleLoading() {
        loading = loading.filter(function (item) {
            if (!item.isConnected) return false;
            if (item.hasAttribute('data-tree-lazy') && !childrenOf(item).length) return true;
            item.removeAttribute('aria-busy');
            return false;
        });
    }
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
    function filter(tree, query) {
        var items = itemsOf(tree);
        if (!query) {
            items.forEach(function (i) { if (i.hidden) i.hidden = false; });
            return;
        }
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
        if (!tree || target.closest('[data-name-edit]')) return;
        if (!inCombo(tree) && document.activeElement !== item) focusItem(tree, item, { preventScroll: true });
        if (target.closest('.tree-toggle')) { setExpanded(item, !expanded(item)); return; }
        if (pick(item)) return;
        if (expandable(item) && !target.closest('a[href]')) setExpanded(item, !expanded(item));
    });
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
        st.s = clamp(Math.round(s * 100) / 100, 0, 1);
        st.v = clamp(Math.round(v * 100) / 100, 0, 1);
        var changed = render(picker);
        if (changed.length) { dispatch(changed, 'input'); dispatch(changed, 'change'); }
    }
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
        document.addEventListener('input', onInput, true);
        document.addEventListener('change', onChange, true);
        document.addEventListener('pointerdown', onPointerDown);
        document.addEventListener('pointermove', onPointerMove);
        document.addEventListener('pointerup', onPointerUp);
        document.addEventListener('pointercancel', onPointerUp);
        document.addEventListener('keydown', onKeyDown);
        ['focusin', 'pointerdown', 'keydown'].forEach(function (type) {
            document.addEventListener(type, function (e) {
                var picker = e.target.closest && e.target.closest(PICKER);
                if (picker && own(picker, '[data-color-value]').some(news)) render(picker, e.target.hasAttribute('data-color-value') ? e.target : null);
            }, true);
        });
        document.addEventListener('reset', function (e) {
            var form = e.target;
            setTimeout(function () { if (form && form.querySelectorAll) resync(form); }, 0);
        }, true);
        new MutationObserver(soon).observe(document.documentElement, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})(window.sednaUi);
(function (ui) {
    var holds = ui._.holds;
    var MATCH = 'sedna-combo-match';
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
    function setQuery(input, text) {
        if (input.value === text) return;
        input.value = text;
        quiet = true;
        try { input.dispatchEvent(new Event('input', { bubbles: true })); }
        finally { quiet = false; }
    }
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
    function nothing(host) {
        var q = query(host);
        var none = !!q && !fromServer(host) && options(host).every(function (o) { return o.hidden; });
        if (empty.get(host) === none) return;
        empty.set(host, none);
        if (none) say(host, 'empty', { query: q });
    }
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
    function activeOf(host) {
        var list = listOf(host);
        return list ? list.querySelector('.form-combo-option[data-active], .form-combo-group-action[data-active], [role="treeitem"][data-active]') : null;
    }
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
    function settle(host, fresh) {
        var active = activeOf(host), rows = reachable(host);
        if (!fresh && active && stops(host).indexOf(active) >= 0) { setActive(host, active); return; }
        if (modeOf(host) === 'free') { setActive(host, null); return; }
        var chosen = rows.filter(function (o) { return o.getAttribute('aria-selected') === 'true'; })[0];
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
    function page(host) {
        var list = listOf(host), row = activeOf(host) || reachable(host)[0];
        return Math.max(1, Math.floor((list ? list.clientHeight : 0) / ((row && row.offsetHeight) || 1)) - 1);
    }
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
    var stood = new WeakMap();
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
    function untree(host, value) {
        var tree = treeOf(host);
        ui._.tree.items(tree).forEach(function (item) {
            if (ui._.tree.valueOf(item) !== value) return;
            if (item.hasAttribute('aria-checked')) ui._.tree.setChecked(item, false);
            else ui._.tree.setSelected(item, false);
        });
        syncTree(host);
    }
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
    function splitter(host) {
        var input = inputOf(host);
        var email = host.getAttribute('data-combo-validate') === 'email' ||
            (input && (input.type === 'email' || input.getAttribute('inputmode') === 'email'));
        return email ? /[,;\s]+/ : /[,;\r\n\t]+/;
    }
    function commit(host, raw) {
        var input = inputOf(host);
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
            entries.forEach(function (entry) {
                input.value = entry;
                input.dispatchEvent(new Event('change', { bubbles: true }));
            });
        }
        setQuery(input, '');
        close(host);
    }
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
    ui.combo = {
        open: function (target) { var host = hostOf(ui._.el(target)); if (host) open(host); },
        close: function (target) { var host = hostOf(ui._.el(target)); if (host) close(host); }
    };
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
        var wasOpen = isOpen(host);
        if (document.activeElement !== input) input.focus();
        var toggle = e.target.closest('.form-combo-toggle');
        openedByPress = toggle && !wasOpen && isOpen(host) ? toggle : null;
        if (inBox && !e.target.closest('button, .chip') && modeOf(host) !== 'free') {
            if (wasOpen) close(host); else open(host);
        }
    });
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
                    (isTreeItem(active) ? ui._.tree.rowOf(active) || active : active).click();
                    return;
                }
                if (mode === 'free') {
                    if (input.value.trim()) { e.preventDefault(); commit(host, input.value); }
                    return;
                }
                e.preventDefault();
                if (!openNow) open(host);
                return;
            case 'ArrowRight':
            case 'ArrowLeft':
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
    document.addEventListener('scroll', function (e) {
        var list = e.target;
        if (!list || !list.classList || !list.classList.contains('form-combo-list')) return;
        var host = hostOf(list);
        if (host) requestMore(host);
    }, true);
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
    function markAll() {
        Array.from(document.querySelectorAll('[data-combo]')).forEach(function (host) {
            if (host.querySelector('.form-combo-group-action')) mark(host);
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', markAll);
    else markAll();
})(window.sednaUi);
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
(function (ui) {
    var GROUP = '.cal-month, .cal-months, .cal-years';
    var ITEM = 'button.cal-day, button.cal-pick';
    function groupOf(el) { return el && el.closest ? el.closest(GROUP) : null; }
    function itemsOf(group) {
        return Array.from(group.querySelectorAll(ITEM)).filter(function (b) { return groupOf(b) === group; });
    }
    function off(b) { return b.disabled || b.getAttribute('aria-disabled') === 'true'; }
    function enabled(list) { return list.filter(function (b) { return !off(b); }); }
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
            if (g.querySelector(ITEM)) rove(g, g.contains(document.activeElement) ? groupHolds(g) : null);
        });
    }
    function groupHolds(group) {
        var list = enabled(itemsOf(group));
        for (var i = 0; i < list.length; i++) if (list[i].getAttribute('tabindex') === '0') return list[i];
        return null;
    }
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
        new MutationObserver(soon).observe(document.documentElement,
            { childList: true, subtree: true, attributes: true, attributeFilter: ['aria-pressed', 'disabled'] });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();
})(window.sednaUi);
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
    function follow() {
        var area = field(document.activeElement);
        if (area) refresh(area);
    }
    document.addEventListener('selectionchange', follow);
    document.addEventListener('keyup', follow);
    document.addEventListener('pointerup', follow);
    document.addEventListener('focusin', function (e) { var area = field(e.target); if (area) refresh(area); });
    document.addEventListener('focusout', function (e) { var area = field(e.target); if (area) clear(mirrorOf(area)); });
    document.addEventListener('scroll', function (e) {
        var area = field(e.target);
        var mirror = area ? mirrorOf(area) : null;
        if (mirror) mirror.scrollTop = area.scrollTop;
    }, true);
    window.addEventListener('resize', follow);
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
            var area = field(records[i].target);
            if (area && area === document.activeElement) refresh(area);
            else if (area) clear(mirrorOf(area));
        }
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['data-suggestion'], subtree: true });
    ui.ghost = {
        refresh: function (area) { area = field(area); if (area) refresh(area); },
        accept: function (area) { area = field(area); return area ? accept(area) : false; },
        dismiss: function (area) { area = field(area); if (area) dismiss(area); }
    };
})(window.sednaUi);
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
        close: close
    };
    document.addEventListener('input', function (e) {
        var field = fieldOf(e.target);
        if (field) update(field, true);
    });
    document.addEventListener('keyup', function (e) {
        if (!open || e.target !== open.field) return;
        if (/^(ArrowLeft|ArrowRight|Home|End)$/.test(e.key)) update(open.field, false);
    });
    document.addEventListener('click', function (e) {
        if (open && e.target === open.field) update(open.field, false);
    });
    window.addEventListener('keydown', function (e) {
        if (open && !open.list.isConnected) close();
        if (!open || e.target !== open.field || ui._.composing(e)) return;
        var plain = !e.altKey && !e.ctrlKey && !e.metaKey && !e.shiftKey;
        if (e.key === 'ArrowDown' && plain) move(1);
        else if (e.key === 'ArrowUp' && plain) move(-1);
        else if ((e.key === 'PageUp' || e.key === 'PageDown') && plain) {
            var ends = shown(open.list);
            if (ends.length) setActive(open.list, open.field, ends[e.key === 'PageUp' ? 0 : ends.length - 1]);
        } else if (plain && ui._.keyIdle(open.field, e.key)) {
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
    document.addEventListener('scroll', function (e) {
        if (!open) return;
        var scroller = e.target === document ? document.documentElement : e.target;
        if (!scroller || scroller.nodeType !== 1 || scroller === open.field) return;
        if (open.list === scroller || open.list.contains(scroller)) return;
        if (scroller.contains(open.field)) close();
    }, true);
})(window.sednaUi);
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
        filter: function (target, query) {
            var input = ui._.el(target);
            if (!input) return 0;
            if (typeof query === 'string') input.value = query;
            return apply(input);
        },
        showArea: function (itemOrPanelId) {
            var named = typeof itemOrPanelId === 'string'
                && document.querySelector('[data-nav-area][aria-controls="' + CSS.escape(itemOrPanelId) + '"]');
            var item = named || ui._.el(itemOrPanelId);
            if (item && item.matches('[data-nav-area]')) showArea(item);
        },
        moveRegion: function (step) { return moveRegion(step < 0 ? -1 : 1); }
    };
    var lastY = new WeakMap();
    document.addEventListener('scroll', function (e) {
        var bars = document.querySelectorAll('.bottombar[data-hide-on-scroll]');
        if (bars.length === 0) return;
        var root = document.scrollingElement;
        var scroller = e.target === document ? root : e.target;
        if (!scroller || scroller.nodeType !== 1) return;
        var y = scroller.scrollTop;
        var over = scroller === root && y >= root.scrollHeight - root.clientHeight - 1
            && document.querySelector('.layout--flow > .content > .bottombar[data-hide-on-scroll]');
        if (over) { over.removeAttribute('data-away'); lastY.set(scroller, y); return; }
        var last = lastY.has(scroller) ? lastY.get(scroller) : 0;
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
        var link = e.target.closest('.nav[data-filtering] .nav-scroll .nav-link');
        if (link) {
            var input = link.closest('.nav').querySelector('[data-nav-filter]');
            if (input) setTimeout(function () { clear(input); }, 0);
        }
    });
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
        return r.right > 0 && r.left < window.innerWidth;
    }
    function landmark(el) {
        if (el.tagName === 'DIALOG') return !el.matches(':modal');
        if (!el.hasAttribute('role') && (el.tagName === 'HEADER' || el.tagName === 'FOOTER') &&
            !el.matches('.topbar, .bottombar') &&
            el.parentElement && el.parentElement.closest('article, aside, main, nav, section')) return false;
        return true;
    }
    function regions() {
        var all = Array.prototype.filter.call(document.querySelectorAll(REGION), landmark);
        return all.filter(function (el) {
            for (var i = 0; i < all.length; i++) {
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
    function moveRegion(step) {
        if (document.querySelector('dialog:modal')) return null;
        var list = regions();
        if (!list.length) return null;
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
(function (ui) {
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
        if (row && (state.fresh || row.id !== state.id)) s.pane.scrollTop = 0;
        state.fresh = false;
        activate(s, row);
    }
    function move(s, row) {
        stateOf(s.input).moved = true;
        activate(s, row);
        row.scrollIntoView({ block: 'nearest' });
    }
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
    var watch = new MutationObserver(function (records) {
        var s = find(document.activeElement);
        if (!s) return;
        s.kind.changed(s);
        settle(s);
        var answered = records.some(function (r) {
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
        settle(s);
        var state = stateOf(s.input), rows = rowsOf(s), at = rows.indexOf(state.row);
        if (e.key === 'Enter') {
            if (!state.row) return;
            e.preventDefault();
            if (!e.repeat && (state.moved || !busy(s))) state.row.click();
            return;
        }
        if (!rows.length) {
            if (ui._.keyIdle(e.target, e.key)) e.preventDefault();
            return;
        }
        e.preventDefault();
        if (e.key === 'ArrowDown') move(s, rows[(at + 1) % rows.length]);
        else if (e.key === 'ArrowUp') move(s, rows[(at - 1 + rows.length) % rows.length]);
        else move(s, e.key === 'Home' ? rows[0] : rows[rows.length - 1]);
    });
    function over(target) {
        if (!(target instanceof Element) || !target.closest('[role="listbox"]')) return null;
        var s = find(document.activeElement);
        return s && s.list.contains(target) ? s : null;
    }
    document.addEventListener('mousedown', function (e) {
        if (over(e.target)) e.preventDefault();
    });
    document.addEventListener('click', function (e) {
        if (!(e.target instanceof Element)) return;
        var row = e.target.closest('[role="option"]');
        if (!row || row.getAttribute('aria-disabled') === 'true') return;
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        for (var i = 0; i < kinds.length; i++) {
            var input = kinds[i].inputOf(row);
            if (input) { done(input); return; }
        }
    });
    function done(input) {
        setTimeout(function () {
            var s = find(input);
            if (s) s.kind.picked(s);
        });
    }
    function reset(input) {
        states.delete(input);
        if (!input.value) return;
        input.value = '';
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
(function (ui) {
    function isOff(tab) { return !!tab.disabled || tab.getAttribute('aria-disabled') === 'true'; }
    function tabsIn(list) {
        return Array.prototype.filter.call(list.querySelectorAll('[role="tab"]'), function (t) { return !isOff(t); });
    }
    function bringIn(strip, tab) {
        if (!strip || strip.scrollWidth <= strip.clientWidth) return;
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
            all[i].tabIndex = isIt ? 0 : -1;
            var panel = document.getElementById(all[i].getAttribute('aria-controls') || '');
            if (panel) {
                if (isIt) panel.hidden = false;
                else panel.setAttribute('hidden', 'until-found');
                stop(panel);
            }
        }
    }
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
    var closing = null;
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
        if (managed(list)) return;
        e.preventDefault();
        select(list, tab);
    });
    document.addEventListener('click', function (e) {
        var link = e.target instanceof Element ? e.target.closest('.tabs > a.tab, .topbar-nav > a.topbar-nav-link') : null;
        if (link) bringIn(link.parentElement, link);
    });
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
    var CURRENT = '[role="tab"][aria-selected="true"], :is(.tab, .topbar-nav-link)[aria-current]:not([aria-current="false"])';
    function showCurrent(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var strips = scope.querySelectorAll('.tabs, .topbar-nav');
        for (var i = 0; i < strips.length; i++) {
            var now = strips[i].querySelector(CURRENT);
            if (now) bringIn(strips[i], now);
        }
    }
    function showAdded(node) {
        var strip = node.closest('.tabs[data-tabs]');
        if (!strip || strip === node) return;
        var tab = node.matches('[role="tab"]') ? node : node.querySelector('[role="tab"]');
        if (tab && tab.getAttribute('aria-selected') === 'true') bringIn(strip, tab);
    }
    function watch() {
        showCurrent();
        syncPanels();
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
            if (!e.repeat) close.click();
            return;
        }
        var tabs = tabsIn(list);
        var at = tabs.indexOf(tab);
        if (at < 0) return;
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
    var stack = [];
    function here() { return stack.length ? stack[stack.length - 1].id : null; }
    function on(c, page) { return (c.page || null) === (page || null); }
    function rank(query, page) {
        var here = commands.filter(function (c) { return on(c, page); });
        return ui._.rank(here, query, function (c) { return [[c.label, 0], [c.keywords, 200, true]]; });
    }
    var fill = ui._.fill;
    function template(name) {
        return dialog.querySelector('template[data-palette-' + name + ']');
    }
    function busy() { return dialog.getAttribute('aria-busy') === 'true'; }
    function render(query, keep) {
        if (dialog.matches(SERVED)) return;
        var page = here();
        var ranked = rank(query, page);
        if (query) {
            ranked = ranked.filter(function (c) { return !c.pinned; });
            shown = ranked.concat(commands.filter(function (c) { return c.pinned && on(c, page); }));
        } else {
            shown = ranked;
        }
        at = 0;
        list.textContent = '';
        trail();
        if (!ranked.length && query && !busy()) {
            var empty = fill(template('empty'), { query: query });
            if (empty) list.appendChild(empty);
        }
        var lastGroup = null;
        shown.forEach(function (c, i) {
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
        if (typeof c.run === 'function') c.run();
        render('');
        input.focus();
    }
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
        all[at].scrollIntoView({ block: 'nearest' });
    }
    function run(i) {
        var c = shown[i];
        if (c && c.opens) { enter(c); return; }
        close();
        if (!c) return;
        if (typeof c.run === 'function') c.run();
        else if (ui._.safeHref(c.href)) go(ui._.safeHref(c.href));
    }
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
        var own = dialog;
        input.addEventListener('input', function () { render(input.value); });
        input.addEventListener('keydown', function (e) {
            if (ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey) return;
            if (e.key === 'ArrowDown') { e.preventDefault(); highlight(at + 1); }
            else if (e.key === 'ArrowUp') { e.preventDefault(); highlight(at - 1); }
            else if (e.key === 'Home') { e.preventDefault(); highlight(0); }
            else if (e.key === 'End') { e.preventDefault(); highlight(items().length - 1); }
            else if (e.key === 'Enter') { e.preventDefault(); if (items().length) run(at); }
            else if (e.key === 'Backspace' && !input.value && stack.length) { e.preventDefault(); back(); }
        });
        own.addEventListener('keydown', function (e) {
            if (e.key === 'Escape' && stack.length && !ui._.composing(e)) { e.preventDefault(); back(); }
        });
        own.addEventListener('click', function (e) {
            if (e.target.closest && e.target.closest('[data-palette-back]')) back();
        });
        new MutationObserver(function () {
            if (own === dialog && own.open) render(input.value);
        }).observe(own, { attributes: true, attributeFilter: ['aria-busy'] });
        return true;
    }
    function close() {
        if (dialog && dialog.open) dialog.close();
    }
    ui.palette = {
        register: function (list_) {
            commands = Array.isArray(list_) ? list_.slice() : [];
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
        back: function () { return !!(dialog && dialog.open) && back(); },
        rank: rank
    };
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
    document.addEventListener('close', function (e) {
        if (!(e.target instanceof Element) || !e.target.matches('dialog' + SERVED)) return;
        var field = inputOf(e.target);
        if (field) ui._.rows.reset(field);
    }, true);
    ui._.backdropPress(function (e) {
        var d = e.target instanceof Element ? e.target.closest('dialog.palette[open], dialog[data-palette][open]') : null;
        return d && ui._.onBackdrop(d, e) ? d : null;
    }, function (d) { d.close(); });
    document.addEventListener('keydown', function (e) {
        if ((e.key !== 'k' && e.key !== 'K') || ui._.composing(e)) return;
        if (!e.ctrlKey && !e.metaKey) return;
        if (e.defaultPrevented) return;
        var found = document.querySelector('dialog[data-palette]');
        if (!found) return;
        if (!commands.length && !found.matches(SERVED)) return;
        e.preventDefault();
        ui.palette.open();
    });
})(window.sednaUi);
(function (ui) {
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
    function rank(query) {
        if (!String(query || '').trim()) return [];
        return ui._.rank(items, query, function (i) {
            return [[i.title, 0], [i.code, 150], [i.keywords, 250, true], [i.meta, 350]];
        });
    }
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
        if (panel.classList.contains('search-panel--anchored')) return;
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
        all[at].scrollIntoView({ block: 'nearest' });
    }
    function pick(i, e) {
        var item = shown[i];
        var node = (!e && item && item.href) ? document.getElementById(list.id + '-item-' + i) : null;
        close();
        reset(input);
        if (!item) return;
        if (typeof item.run === 'function') {
            if (e) e.preventDefault();
            item.run();
            return;
        }
        if (node && node.click) node.click();
    }
    function reset(target) {
        if (!target || !target.value) return;
        target.value = '';
        target.dispatchEvent(new Event('input', { bubbles: true }));
    }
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
        register: function (list_) {
            items = Array.isArray(list_) ? list_.slice() : [];
            if (!input || !served(input)) close();
        },
        rank: rank,
        close: close
    };
    function adopt(target) {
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
        if (!items.length) return;
        if (!adopt(target)) return;
        if (!target.value.trim()) { close(); ui._.rows.hush(live()); return; }
        render(target.value);
    });
    document.addEventListener('keydown', function (e) {
        var target = e.target;
        if (!(target instanceof Element) || !target.matches('[data-search]') || ui._.composing(e)) return;
        if (e.key === 'Escape') {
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
    function show() {
        if (!input.value.trim()) close();
        else if (panel.textContent.trim()) { if (wanted) open(); }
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
        picked: function (s) { ui._.rows.reset(s.input); }
    });
    function want(e) {
        if (e.target instanceof Element && e.target.matches('[data-search]') && served(e.target)) wanted = true;
    }
    document.addEventListener('input', want, true);
    document.addEventListener('focusin', want, true);
    document.addEventListener('mousemove', function (e) {
        var row = e.target instanceof Element && e.target.closest('.search-item[role="option"]:not([aria-disabled="true"])');
        if (!row || !panel || !panel.contains(row) || row.getAttribute('aria-selected') === 'true') return;
        var s = ui._.rows.find(document.activeElement);
        if (s && s.list.contains(row)) ui._.rows.move(s, row);
    });
    window.addEventListener('resize', place);
    document.addEventListener('scroll', place, true);
})(window.sednaUi);
(function (ui) {
    var SLOP = 4;          // px a mouse or a handle press moves before it is a drag
    var TOUCH_SLOP = 10;   // px a finger may drift during the hold before it is a scroll
    var EDGE = 48;         // px from a scroller's edge where auto-scroll starts
    var SPEED = 16;        // px per 60 Hz frame at the edge itself; scaled by the time a frame took
    var FRAME = 1000 / 60; // ms one such frame lasts
    var REST = 700;        // ms the pointer rests on a closed branch before it opens
    var LONGEST = 3;       // frames of time one tick may count, so a stalled tab does not leap
    var CONTROL = 'a[href], button, input, select, textarea, label, summary, [contenteditable], [data-resize]';
    var drag = null;           // the drag in progress
    var press = null;          // a press that may become one
    var swallowUntil = 0;      // the click that follows a pointer drag is not a click
    var swallowKeyup = false;  // nor is the keyup of the Space that picked an item up
    var scripted = false;      // the drag in progress was asked for by ui.drag.move
    var cancelledPointer = null; // a pointer drag Escape ended, whose release is still to come
    function isZone(el) { return !!el && el.nodeType === 1 && el.hasAttribute('data-drag-zone'); }
    function passes(el) {
        return !!el && el.nodeType === 1 && (el.classList.contains('panel-grid-contents') || el.classList.contains('file-grid-row'));
    }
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
    function selected(item) {
        if (item.getAttribute('aria-selected') === 'true') return true;
        var boxes = item.querySelectorAll('input[data-drag-select]');
        for (var i = 0; i < boxes.length; i++) {
            if (boxes[i].checked && boxes[i].closest('[data-drag-item]') === item) return true;
        }
        return false;
    }
    function carriedWith(item, from) {
        if (!selected(item) || isCells(from)) return [item];
        return itemsOf(from).filter(function (el) {
            return el === item || (selected(el) && !disabled(el));
        });
    }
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
    function pointerOnly(handle) { return handle.getAttribute('data-drag-handle') === 'pointer'; }
    function keyboardOnly(handle) { return handle.getAttribute('data-drag-handle') === 'keyboard'; }
    function keyOwner(item) {
        var handle = handleOf(item);
        return handle && !pointerOnly(handle) ? handle : item;
    }
    function effectOf(item, from) {
        var own = item.getAttribute('data-drag-effect');
        if (isCells(from)) return 'move';
        return (own || from.getAttribute('data-drag-effect')) === 'copy' ? 'copy' : 'move';
    }
    function axisOf(zone) { return zone.getAttribute('data-drag-axis') || 'y'; }
    function isCells(zone) { return !!zone && axisOf(zone) === 'cells' && !!ui._.panels; }
    function resting(zone) { return isCells(zone) && ui._.panels.resting(zone); }
    function cellOf(index) { var c = drag.cells.cols; return { x: index % c, y: Math.floor(index / c) }; }
    function indexOfCell(cell) { return cell.y * drag.cells.cols + cell.x; }
    function panelNow(back) {
        var s = drag.cells, list = (!back && s.result) || s.start;
        var p = ui._.panels.find(list, drag.detail.item);
        return { position: list.indexOf(p), x: p.x, y: p.y };
    }
    function isInto(zone) { return !!zone && axisOf(zone) === 'into'; }
    function isSlot(zone) { return !!zone && (axisOf(zone) === 'slot' || isInto(zone)); }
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
    function send(el, name, detail, cancelable) {
        return el.dispatchEvent(new CustomEvent(name, {
            bubbles: true, composed: true, cancelable: !!cancelable, detail: detail
        }));
    }
    function liveFor(el) {
        for (var n = el; n && n.nodeType === 1; n = n.parentElement) {
            var live = n.matches('[data-drag-live]') ? n : n.querySelector('[data-drag-live]');
            if (live) return live;
        }
        return null;
    }
    function announce(kind) {
        if (!drag || (drag.mode !== 'keyboard' && kind !== 'drop' && kind !== 'cancel')) return;
        if (scripted && kind !== 'drop') return;
        var live = liveFor(drag.item);
        if (!live) return;
        var back = kind === 'cancel' || !drag.zone;
        var zone = back ? (drag.home || drag.from) : drag.zone;
        var from = zone.hasAttribute('data-drag-' + kind) ? zone : live;
        var count = others(zone).length + 1;
        var index = back ? drag.start : drag.index;
        var cell = drag.cells ? panelNow(back) : null;
        if (cell) index = cell.position;
        ui._.say(live, 'data-drag-' + kind, {
            item: drag.name, items: drag.carried.length, zone: zoneName(zone), position: index + 1, count: count,
            column: cell && cell.x + 1, row: cell && cell.y + 1
        }, from);
    }
    function clearEdge() {
        if (drag.edge) drag.edge.removeAttribute('data-drop-edge');
        drag.edge = null;
    }
    function setOver(zone) {
        if (drag.over === zone) return;
        if (drag.over) drag.over.removeAttribute('data-drop-over');
        if (drag.over && drag.into) drag.over.removeAttribute('data-drop-state');
        if (zone && drag.into) {
            if (stateOf(zone) !== 'valid') zone = null;
            else zone.setAttribute('data-drop-state', 'valid');
        }
        drag.over = zone;
        if (zone) zone.setAttribute('data-drop-over', '');
    }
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
        if (drag.cells) {
            if (valid) ui._.panels.moveTo(drag.cells, drag.detail.item, cellOf(index));
            else ui._.panels.moveTo(drag.cells, drag.detail.item, cellOf(drag.start));
            return;
        }
        if (valid && !isInto(zone)) markEdge(zone, index, y);
        else clearEdge();
    }
    function begin(item, mode, x, y, id) {
        var from = zoneOf(item);
        var all = itemsOf(from);
        var fromIndex = all.indexOf(item);
        var carried = carriedWith(item, from);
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
            zoom: ui._.zoomOf(item),
            into: isInto(from), card: null, spring: null, springTimer: 0,
            zone: null, index: fromIndex, over: null, edge: null, zones: [], frame: 0, cells: null
        };
        if (isCells(from)) {
            drag.cells = ui._.panels.begin(from);
            start = drag.start = drag.index = indexOfCell(ui._.panels.find(drag.cells.start, detail.item));
        }
        if (!drag.into) Array.from(document.querySelectorAll('[data-drag-zone]')).forEach(function (zone) {
            var group = zone.getAttribute('data-drag-group');
            if (zone !== from && (!group || group !== from.getAttribute('data-drag-group'))) return;
            var takes = carried.every(function (el) { return accepts(zone, el, from, effect); });
            zone.setAttribute('data-drop-state', takes ? 'valid' : 'invalid');
            drag.zones.push(zone);
        });
        drag.home = null;
        if (drag.zones.some(validSlot)) {
            var flipped = rtl(from);
            drag.home = mode === 'keyboard'
                ? slotAt(flipped ? rect.right - 4 : rect.left + 4, rect.top + Math.min(4, rect.height / 2))
                : slotAt(x, y);
        }
        item.setAttribute('data-dragging', mode);
        if (drag.into) item.setAttribute('data-drag-into', '');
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
            item.style.setProperty('--drag-name', '"' + drag.name.replace(/["\\]/g, '\\$&') + '"');
        }
        if (mode === 'pointer' && drag.into) showCard();
        else if (mode === 'pointer') lift(item, rect);
        if (ui.tips && ui.tips.hide) ui.tips.hide();
        window.getSelection().removeAllRanges();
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
    function found() {
        if (drag.item.isConnected || !drag.from.isConnected) return;
        var back = itemsOf(drag.from).filter(function (el) { return el.getAttribute('data-drag-item') === drag.detail.item; })[0];
        if (!back) return;
        drag.item = back;
        back.setAttribute('data-dragging', drag.mode);
        back.setAttribute('data-drag-into', '');
    }
    function places() {
        return Array.from(document.querySelectorAll('[data-drag-zone][data-drag-group]')).filter(function (z) {
            return z.getClientRects().length > 0 && stateOf(z) === 'valid';
        });
    }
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
    function finish(commit) {
        if (!drag) return false;
        var d = drag;
        cancelAnimationFrame(d.frame);
        if (d.unwatch) d.unwatch();
        clearTimeout(d.springTimer);
        var zone = d.zone;
        var landed = commit && zone && stateOf(zone) === 'valid' && (d.into || d.item.isConnected);
        var moved = landed && (zone !== d.from || !d.together || d.index !== d.start) && zone !== d.home;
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
        var arranged = d.cells ? ui._.panels.end(d.cells, moved) : null;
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
        if (went && d.detail.keyboard) refocus(id, keyOwner(d.item) !== d.item);
        else if (d.detail.keyboard && d.item.isConnected) {
            keyOwner(d.item).scrollIntoView({ block: 'nearest', inline: 'nearest' });
        }
        return !!moved;
    }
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
        setTimeout(function () { if (attempt()) done(); }, 0);
    }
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
        var top = el.scrollTop, left = el.scrollLeft;
        el.scrollBy({ left: dx, top: dy, behavior: 'instant' });
        return el.scrollTop !== top || el.scrollLeft !== left;
    }
    function autoScroll(x, y, frames) {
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
            var by = shift();
            d.item.style.setProperty('--drag-left', (d.left0 + by.x) / z + 'px');
            d.item.style.setProperty('--drag-top', (d.top0 + by.y) / z + 'px');
            d.tx = Math.round((d.x - d.x0 - by.x) / z);
            d.ty = Math.round((d.y - d.y0 - by.y) / z);
        } else if (d.lifted) {
            d.tx = Math.round((d.x - d.x0) / z);
            d.ty = Math.round((d.y - d.y0) / z);
        } else if (d.copy) {
            var box = d.item.getBoundingClientRect();
            d.tx = Math.round((d.x - d.grabX - box.left) / z);
            d.ty = Math.round((d.y - d.grabY - box.top) / z);
        } else {
            var r = d.item.getBoundingClientRect();
            d.tx = Math.round((d.x - d.grabX - (r.left - d.tx * z)) / z);
            d.ty = Math.round((d.y - d.grabY - (r.top - d.ty * z)) / z);
        }
        d.item.style.setProperty('--drag-x', d.tx + 'px');
        d.item.style.setProperty('--drag-y', d.ty + 'px');
        var zone = zoneAt(d.x, d.y);
        var valid = zone && stateOf(zone) === 'valid';
        if (d.cells) {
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
        swallowUntil = 0;
        if (drag || press || !e.isPrimary) return;
        if (e.pointerType === 'mouse' && e.button !== 0) return;
        var item = liftable(e.target);
        if (!item) return;
        var onHandle = !!handleOf(item);
        press = { item: item, id: e.pointerId, x: e.clientX, y: e.clientY, touch: e.pointerType === 'touch', handle: onHandle, timer: 0 };
        if (press.touch && !onHandle) {
            press.timer = setTimeout(function () {
                if (!press) return;
                var p = press;
                press = null;
                begin(p.item, 'pointer', p.x, p.y, p.id);
            }, ui._.hold);
            return;
        }
        var control = e.target.closest(CONTROL);
        if (onHandle || !control || control === item || !item.contains(control)) e.preventDefault();
    });
    document.addEventListener('pointermove', function (e) {
        if (drag && drag.mode === 'pointer') {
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
        if (commit) {
            drag.x = e.clientX;
            drag.y = e.clientY;
            update();
        }
        swallowUntil = e.pointerType === 'touch' ? 0 : e.timeStamp + 500;
        finish(commit);
    }
    document.addEventListener('pointerup', function (e) { release(e, true); });
    document.addEventListener('pointercancel', function (e) { release(e, false); });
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
    function slotToward(zone, key) {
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
            if (!inLine && drag.into && distance > 1 && Math.hypot(dx, dy) < asideDistance) { aside = z; asideDistance = Math.hypot(dx, dy); }
            if (!inLine) return;
            if (distance > 1 && distance < bestDistance) { best = z; bestDistance = distance; }
        });
        return best || aside;
    }
    function boxOf(el) {
        var row = el.getAttribute('role') === 'treeitem' ? ui._.tree.rowOf(el) : null;
        return (row || el).getBoundingClientRect();
    }
    function move(key) {
        var zone = drag.zone && stateOf(drag.zone) === 'valid' ? drag.zone : drag.from;
        if (drag.cells) {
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
    function sayLocked(e) {
        var item = e.target instanceof Element ? e.target.closest('[data-drag-item]') : null;
        if (!item || e.target !== keyOwner(item) || !disabled(item)) return;
        if (ui._.say(liveFor(item), 'data-drag-locked', { item: itemName(item) })) e.preventDefault();
    }
    var MOVES = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageUp', 'PageDown'];
    document.addEventListener('keydown', function (e) {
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
        if ((e.key !== ' ' && e.key !== 'Enter') || e.repeat || e.altKey || e.ctrlKey || e.metaKey || e.defaultPrevented) return;
        var item = keyTarget(e.target);
        if (!item) { sayLocked(e); return; }
        e.preventDefault();
        swallowKeyup = e.key === ' ';
        begin(item, 'keyboard', 0, 0);
    });
    document.addEventListener('keyup', function (e) {
        if (!swallowKeyup || e.key !== ' ') return;
        swallowKeyup = false;
        e.preventDefault();
    }, true);
    document.addEventListener('focusout', function (e) {
        if (!drag || drag.mode !== 'keyboard') return;
        var owner = keyOwner(drag.item);
        if (e.target === owner && !owner.contains(e.relatedTarget)) finish(false);
    });
    ui.drag = {
        cancel: function () { finish(false); },
        active: function () { return drag ? drag.detail.item : null; },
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
(function (ui) {
    var DEPTH = '_drDropDepth';
    var OVER = 'dropzone--over';
    function zoneOf(target) {
        return target instanceof Element ? target.closest('.dropzone[data-dropzone]:not([data-dropzone="page"])') : null;
    }
    function pageZone() { return document.querySelector('[data-dropzone="page"]'); }
    function carriesFiles(e) {
        var types = e.dataTransfer && e.dataTransfer.types;
        if (!types) return false;
        for (var i = 0; i < types.length; i++) if (types[i] === 'Files') return true;
        return false;
    }
    function takes(input) { return !input || !input.matches(':disabled'); }
    var pageDepth = 0;
    function setPage(on) {
        var page = pageZone();
        if (!on) { pageDepth = 0; setPlace(null); }
        if (page) page.classList.toggle(OVER, on);
    }
    function deliver(input, list) {
        if (!input || !takes(input) || !list || !list.length) return;
        var transfer = new DataTransfer();
        var many = input.multiple ? list.length : Math.min(1, list.length);
        for (var i = 0; i < many; i++) transfer.items.add(list[i]);
        input.files = transfer.files;
        input.dispatchEvent(new Event('change', { bubbles: true }));
    }
    function pageInput(page) {
        var id = page.getAttribute('data-dropzone-input');
        var named = id ? document.getElementById(id) : null;
        return named && named.matches('input[type="file"]') ? named : page.querySelector('input[type="file"]');
    }
    function dropped(transfer, folders) {
        var files = Array.from(transfer.files), paths = files.map(function (f) { return f.name; }), names = [];
        var entries = Array.from(transfer.items || []).filter(function (i) { return i.kind === 'file'; })
            .map(function (i) { return i.webkitGetAsEntry ? i.webkitGetAsEntry() : null; });
        if (!entries.some(function (e) { return e && e.isDirectory; }))
            return { now: true, files: files, paths: paths, folders: names };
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
    function read(entry, under) {
        var path = under + entry.name;
        if (entry.isFile) return new Promise(function (resolve) {
            entry.file(function (f) { resolve([{ file: f, path: path }]); }, function () { resolve([]); });
        });
        var reader = entry.createReader(), found = [];
        return new Promise(function (resolve) {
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
    var place = null;
    function setPlace(el) {
        if (el === place) return;
        if (place) place.removeAttribute('data-dropzone-over');
        place = el;
        if (el) el.setAttribute('data-dropzone-over', '');
    }
    function placeOf(target) { return target instanceof Element ? target.closest('[data-dropzone-target]') : null; }
    function zoneInput(zone) { return zone.querySelector('input[type="file"]'); }
    function over(e, input) {
        e.preventDefault();
        if (e.dataTransfer) e.dataTransfer.dropEffect = takes(input) ? 'copy' : 'none';
    }
    function setOver(zone, on) {
        zone.classList.toggle(OVER, on);
        if (!on) zone[DEPTH] = 0;
    }
    ui.dropzone = {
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
    function place(d, x, y) {
        var was = at(d), head = (d.querySelector('.modal-header') || d).getBoundingClientRect();
        if (d.open && head.width) {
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
    var drag = null;
    document.addEventListener('pointerdown', function (e) {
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
            if (drag && drag.d === d) drag = null;
            return;
        }
        if (d.matches('.modal--floating')) index(d);
        settle(d);
    }
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) opened(records[i].target);
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['open'], subtree: true });
    function openedAlready() {
        document.querySelectorAll('dialog.modal[data-movable][open], dialog.modal--floating[open]').forEach(opened);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', openedAlready);
    else openedAlready();
    window.addEventListener('resize', function () {
        document.querySelectorAll('dialog.modal[data-movable][open]').forEach(settle);
    });
})(window.sednaUi);
(function (ui) {
    function whole(value, fallback) {
        var n = Math.round(Number(value));
        return isFinite(n) ? n : fallback;
    }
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
        var order = list.slice().sort(function (a, b) {
            if (a.y !== b.y) return a.y - b.y;
            if (a === mover || b === mover) return (a === mover) === down ? 1 : -1;
            return a.x - b.x;
        });
        var placed = [];
        order.forEach(function (p) {
            var y = p.y, hit;
            while ((hit = blocker(p, y, placed))) y = hit.y + hit.h;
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
    var AXES = ['x', 'y', 'w', 'h'];
    var HOLD = 3000;          // ms a preview waits for the app to render the arrangement
    var held = [];            // grids whose preview waits for the app
    function isGrid(el) {
        return !!el && el.nodeType === 1 && el.hasAttribute('data-drag-zone')
            && el.getAttribute('data-drag-axis') === 'cells';
    }
    function panelsOf(grid) {
        return ui._.zoneChildren(grid).filter(function (el) {
            return el.hasAttribute('data-drag-item');
        });
    }
    function gridAbove(el) {
        var p = el && el.parentElement;
        while (p && p.classList.contains('panel-grid-contents')) p = p.parentElement;
        return isGrid(p) ? p : null;
    }
    function stacked(grid) {
        var first = panelsOf(grid)[0];
        return !!first && getComputedStyle(first).getPropertyValue('--panel-stacked').trim() === '1';
    }
    function resting(grid) { return !grid.hasAttribute('data-arrange') || stacked(grid); }
    function read(grid) {
        return panelsOf(grid).map(function (el) {
            var cs = getComputedStyle(el), p = { id: el.getAttribute('data-drag-item') };
            AXES.forEach(function (a) { p[a] = whole(parseFloat(cs.getPropertyValue('--panel-' + a)), a === 'w' || a === 'h' ? 1 : 0); });
            return p;
        });
    }
    function px(value) { var n = parseFloat(value); return isFinite(n) ? n : 0; }
    function bandOf(grid) {
        if (getComputedStyle(grid).getPropertyValue('--panel-row-offset').trim() !== '1') return null;
        for (var i = 0; i < grid.children.length; i++) {
            var el = grid.children[i];
            if (el.classList.contains('panel-grid-band') && el.getClientRects().length) return el;
        }
        return null;
    }
    function geometry(grid) {
        var cs = getComputedStyle(grid), r = grid.getBoundingClientRect();
        var z = ui._.zoomOf(grid);
        var drawn = function (value) { return px(value) * z; };
        var cols = Math.max(1, whole(parseFloat(cs.getPropertyValue('--panel-cols')), 24));
        var gapY = drawn(cs.rowGap);
        var left = r.left + drawn(cs.borderLeftWidth) + drawn(cs.paddingLeft);
        var right = r.right - drawn(cs.borderRightWidth) - drawn(cs.paddingRight);
        var top = r.top + drawn(cs.borderTopWidth) + drawn(cs.paddingTop);
        var band = bandOf(grid);
        if (band) top = band.getBoundingClientRect().bottom + gapY;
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
    function show(grid, result, mark) {
        panelsOf(grid).forEach(function (el) {
            var p = find(result, el.getAttribute('data-drag-item'));
            if (!p) return;
            AXES.forEach(function (a) { el.style.setProperty('--panel-preview-' + a, String(p[a])); });
        });
        if (mark) AXES.forEach(function (a) { grid.style.setProperty('--panel-drop-' + a, String(mark[a])); });
    }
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
    function changed(s) { return !!s.result && !same(s.result, s.start); }
    function end(s, keep) {
        keep = keep && changed(s);
        if (keep) hold(s); else clear(s);
        return keep ? copy(s.result) : null;
    }
    function copy(panels) {
        return panels.map(function (p) { return { id: p.id, x: p.x, y: p.y, w: p.w, h: p.h }; });
    }
    function moveTo(s, id, cell) {
        var was = find(s.start, id);
        s.result = arrange(s.start, s.cols, { id: id, x: cell.x, y: cell.y, w: was.w, h: was.h });
        s.cell = cell;
        var now = find(s.result, id);
        show(s.grid, s.result, now);
        return now;
    }
    function cellAt(s, id, box) {
        var g = s.geo = geometry(s.grid);
        var dx = g.rtl ? g.right - box.right : box.left - g.left;
        var w = find(s.start, id).w;
        return {
            x: Math.max(0, Math.min(s.cols - w, Math.round(dx / g.pitchX))),
            y: Math.max(0, Math.round((box.top - g.top) / g.pitchY))
        };
    }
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
    function gridOfPanel(el) {
        var grid = gridAbove(el);
        return grid && el.hasAttribute('data-drag-item') ? grid : null;
    }
    function ratioOf(el) {
        var raw = el.getAttribute('data-panel-ratio');
        if (!raw) return null;
        var parts = raw.split(/[:/]/);
        var r = parts.length === 2 ? parseFloat(parts[0]) / parseFloat(parts[1]) : parseFloat(raw);
        return isFinite(r) && r > 0 ? r : null;
    }
    function sized(s, panel, w, h, limits, lead) {
        var g = s.geo, ratio = ratioOf(panel);
        function clampW(v) { return Math.max(limits.w[0], Math.min(limits.w[1], v)); }
        function clampH(v) { return Math.max(limits.h[0], Math.min(limits.h[1], v)); }
        w = clampW(w);
        h = clampH(h);
        if (!ratio) return { w: w, h: h };
        function hFor(cw) { return Math.max(1, Math.round((cw * g.col + (cw - 1) * g.gapX) / ratio / g.pitchY + g.gapY / g.pitchY)); }
        function wFor(ch) { return Math.max(1, Math.round((ch * g.row + (ch - 1) * g.gapY) * ratio / g.pitchX + g.gapX / g.pitchX)); }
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
    function resizeTo(s, panel, size) {
        var id = panel.getAttribute('data-drag-item');
        var was = find(s.start, id);
        s.result = arrange(s.start, s.cols, { id: id, x: was.x, y: was.y, w: size.w, h: size.h });
        show(s.grid, s.result, null);
        return find(s.result, id);
    }
    ui.panels = {
        arrange: function (panels, columns, moved) { return copy(arrange(panels, columns, moved)); }
    };
    ui._.panels = {
        isGrid: isGrid, resting: resting, gridOfPanel: gridOfPanel,
        begin: begin, changed: changed, end: end, find: find,
        moveTo: moveTo, cellAt: cellAt, stepFrom: stepFrom,
        sized: sized, resizeTo: resizeTo
    };
})(window.sednaUi);
(function (ui) {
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
    function size(p) {
        var r = p.measured.getBoundingClientRect();
        return (p.block ? r.height : r.width) / ui._.zoomOf(p.target);
    }
    function sign(handle, p) {
        var m = p.measured.getBoundingClientRect(), h = handle.getBoundingClientRect();
        if (p.block) return (m.top + m.height / 2) <= (h.top + h.height / 2) ? 1 : -1;
        var before = (m.left + m.width / 2) <= (h.left + h.width / 2);
        return before ? 1 : -1;
    }
    function lengthOf(text) {
        var s = String(text === null || text === undefined ? '' : text).trim();
        var n = parseFloat(s);
        return /rem$/.test(s) ? n * (parseFloat(getComputedStyle(document.documentElement).fontSize) || 16) : n;
    }
    function bounds(handle) {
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
        if (panels) event.detail.panels = panels;
        p.target.dispatchEvent(event);
    }
    function foldAt(handle) {
        var f = lengthOf(handle.getAttribute('data-resize-fold'));
        return isNaN(f) ? null : f;
    }
    function sayDrawn(handle) {
        var p = parts(handle);
        if (p) handle.setAttribute('aria-valuenow', String(Math.round(size(p))));
    }
    function restore(handle, p, before, now) {
        if (before) p.target.style.setProperty(p.property, before);
        else p.target.style.removeProperty(p.property);
        if (now === null) sayDrawn(handle);
        else handle.setAttribute('aria-valuenow', now);
    }
    function fold(handle, p, before, now) {
        restore(handle, p, before, now);
        var value = parseFloat(before);
        done(p, isNaN(value) ? null : value, true);
    }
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
        step: function (target, n) { return grow(ui._.el(target), Number(n)); }
    };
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
                if (folding && released) fold(handle, a0.p, before, now);
                else if (folding) restore(handle, a0.p, before, now);
                else list.forEach(function (a) { if (a.value !== a.start) done(a.p, a.value); });
            }
        };
    }
    function dimOf(property) { return property === '--panel-h' ? 'h' : 'w'; }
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
    function panelPreview(s, target, want, limits, lead) {
        var P = ui._.panels;
        return P.resizeTo(s, target, P.sized(s, target, want.w, want.h, limits, lead));
    }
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
    document.addEventListener('pointerdown', function (e) {
        if (e.button !== 0 || !e.isPrimary) return;
        var handle = e.target instanceof Element ? e.target.closest('[data-resize]') : null;
        if (!handle) return;
        var list = axes(handle);
        if (!list) return;
        var grid = panelGrid(list[0].p.target);
        if (grid && ui._.panels.resting(grid)) return;
        e.preventDefault();
        try { handle.setPointerCapture(e.pointerId); } catch (err) { /* already released */ }
        handle.setAttribute('data-resizing', '');
        var session = grid
            ? panelSession(handle, list, grid, e.clientX, e.clientY)
            : sizeSession(handle, list, e.clientX, e.clientY);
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
    function arrow(handle, key) {
        var block = handle.getAttribute('aria-orientation') !== 'vertical';
        var forward = block ? { ArrowDown: 1, ArrowUp: -1 } : { ArrowRight: 1, ArrowLeft: -1 };
        return forward[key] || 0;
    }
    function grow(handle, n) {
        if (!(handle instanceof Element) || !handle.hasAttribute('data-resize')) return false;
        var p = parts(handle);
        if (!p || !isFinite(n) || !n) return false;
        var grid = panelGrid(p.target);
        if (grid) return !ui._.panels.resting(grid) && panelGrow(handle, p, grid, Math.round(n));
        var a = { handle: handle, p: p, aria: true };
        var current = size(p), wanted = current + stepOf(handle) * n;
        var before = p.target.style.getPropertyValue(p.property), now = handle.getAttribute('aria-valuenow');
        if (foldAt(handle) !== null && wanted < current && current <= bounds(handle).min + 0.5) {
            fold(handle, p, before, now);
            return true;
        }
        var value = apply(a, wanted);
        if (Math.abs(value - current) < 0.5) { restore(handle, p, before, now); return false; }
        done(p, value);
        return true;
    }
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
        if (!e.altKey || !e.shiftKey) return;
        var grip = ownGrip(el);
        if (grip && press(grip, e.key, 1)) e.preventDefault();
    });
    if (ui._.grid) {
        ui._.grid.keys.push(function (e, grid, cell) {
            var el = e.target;
            if (el === cell || !el.hasAttribute('data-resize') || e.altKey || e.ctrlKey || e.metaKey) return false;
            return e.key === 'Home' || arrow(el, e.key) !== 0;
        });
    }
})(window.sednaUi);
(function (ui) {
    var STATE = '_sednaFollow';
    var TOLERANCE = 4;
    var PAUSED = 'data-follow-paused';
    var PANES = '.output, .chat';
    var FOLLOWED = '.output[data-follow], .chat[data-follow]';
    function atBottom(pane) {
        return pane.scrollHeight - pane.clientHeight - pane.scrollTop <= TOLERANCE;
    }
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
        pane[STATE] = { following: true };
        toBottom(pane);
        pane.addEventListener('scroll', function () {
            var state = pane[STATE];
            if (pane.scrollTop === state.top) return;
            state.top = pane.scrollTop;
            setFollowing(pane, atBottom(pane));
        });
        pane.addEventListener('toggle', function (e) {
            if (e.target && e.target.tagName === 'DETAILS' && e.target.open) setFollowing(pane, atBottom(pane));
        }, true);
        new MutationObserver(function () { keepUp(pane); })
            .observe(pane, { childList: true, subtree: true, characterData: true });
        new ResizeObserver(function () { keepUp(pane); }).observe(pane);
        pane.addEventListener('load', function () { keepUp(pane); }, true);
    }
    function follow(pane) {
        if (!pane) return;
        bind(pane);
        toBottom(pane);
        setFollowing(pane, true);
    }
    ui.output = {
        follow: function (pane) { follow(ui._.el(pane)); },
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
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
            var record = records[i];
            if (record.type === 'attributes') {
                var pane = record.target;
                if (!pane.matches || !pane.matches(PANES)) continue;
                var on = pane.hasAttribute('data-follow');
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
(function (ui) {
    var STATE = '_sednaWorkflow';
    var PAUSED = 'data-follow-paused';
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
        var zoom = ui._.zoomOf(canvas);   // the zoom between the diagram's own pixels and the viewport's
        var dx = ((node.left + node.width / 2) - (box.left + box.width / 2)) / zoom;
        var dy = ((node.top + node.height / 2) - (box.top + box.height / 2)) / zoom;
        var smoothly = smooth && !ui._.reducedMotion();
        var left = canvas.scrollLeft, top = canvas.scrollTop;
        var range = rangeOf(canvas);
        var toX = Math.min(Math.max(left + dx, range.x0), range.x1);
        var toY = Math.min(Math.max(top + dy, range.y0), range.y1);
        var under = state.own;
        state.own = { x: toX, y: toY, d: Math.hypot(toX - left, toY - top), at: { x: left, y: top }, carry: under ? { x: under.x - left, y: under.y - top } : null };
        var mark = state.own;
        canvas.scrollTo({ left: left + dx, top: top + dy, behavior: smoothly ? 'smooth' : 'auto' });
        if (!smoothly) return;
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
        function mine() {
            var o = state.own;
            if (!o) return false;
            var x = canvas.scrollLeft, y = canvas.scrollTop;
            var d = Math.hypot(o.x - x, o.y - y);
            if (d > Math.max(o.d, 1) + 0.5) {
                var carry = o.carry;
                if (!carry || (x - o.at.x) * carry.x + (y - o.at.y) * carry.y <= 0) { state.own = null; return false; }
                o.d = d;
                return true;
            }
            if (d < o.d - 0.5) {
                o.carry = null;
                o.d = d;
                o.moved = true;
            }
            return true;
        }
        canvas.addEventListener('scroll', function () { if (!mine()) judge(); });
        canvas.addEventListener('scrollend', function () {
            if (state.queued || (state.own && !state.own.moved)) return;
            judge();
        });
        new MutationObserver(function () {
            if (!canvas.hasAttribute('data-follow') || !state.following) return;
            clearTimeout(state.queued);
            state.queued = setTimeout(function () { state.queued = 0; centre(canvas, true); }, 0);
        }).observe(canvas, { subtree: true, childList: true, attributes: true, attributeFilter: ['data-state'] });
        centre(canvas, false);
    }
    function follow(canvas) {
        if (!canvas) return;
        bind(canvas);
        setFollowing(canvas, true);
        centre(canvas, true);
    }
    ui.workflow = {
        follow: function (canvas) { follow(ui._.el(canvas)); },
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
    var AWAY = 'data-workflow-away';
    var KEPT = 'contain-intrinsic-size';
    var queued = false;
    var seen = new WeakMap();
    var diagrams = new Map();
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
        soon();
    });
    function sweep(diagram) {
        var box = diagram.getBoundingClientRect();
        var vw = window.innerWidth, vh = window.innerHeight;
        var left = Math.max(box.left, 0) - vw / 2, right = Math.min(box.right, vw) + vw / 2;
        var top = Math.max(box.top, 0) - vh / 2, bottom = Math.min(box.bottom, vh) + vh / 2;
        var items = diagram.children;
        for (var i = 0; i < items.length; i++) {
            var part = items[i];
            var gone = part.hasAttribute(AWAY);
            var r = part.getBoundingClientRect();
            if (r.width === 0 && r.height === 0 && !gone) continue;
            var away = r.right < left || r.left > right || r.bottom < top || r.top > bottom;
            if (gone === away) {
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
            if (rootChanged) release(all[i]);
            else sweep(all[i]);
        }
    }
    function inside(diagram) {
        var watch = new MutationObserver(function (records) {
            var again = false;
            for (var i = 0; i < records.length; i++) {
                var t = records[i].target;
                if (records[i].attributeName === 'style') {
                    if (t.hasAttribute && t.hasAttribute(AWAY) && !t.style.getPropertyValue(KEPT)) { t.removeAttribute(AWAY); again = true; }
                } else again = true;
            }
            watch.takeRecords();
            if (again) soon();
        });
        watch.observe(diagram, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-state', 'class', 'style'] });
        return watch;
    }
    function soon() {
        if (queued) return;
        queued = true;
        requestAnimationFrame(function () { requestAnimationFrame(sweepAll); });
    }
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
(function (ui) {
    var OPEN = 'data-clamp-open';
    var FITS = 'data-clamp-fits';
    function blockOf(button) {
        var id = button.getAttribute('aria-controls');
        var named = id && document.getElementById(id);
        return named || button.previousElementSibling;
    }
    function isOpen(button) { return button.getAttribute('aria-expanded') === 'true'; }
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
        toggle: function (target, open) {
            var button = ui._.el(target);
            if (!button) return false;
            var next = open === undefined ? !isOpen(button) : !!open;
            button.setAttribute('aria-expanded', String(next));
            measure(button);
            var block = blockOf(button);
            if (!next && block && block.getBoundingClientRect().top < 0) block.scrollIntoView({ block: 'start' });
            return next;
        },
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
        new MutationObserver(schedule).observe(document.documentElement, { childList: true, subtree: true, characterData: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();
})(window.sednaUi);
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
        if (block.classList.contains(CLAMPED)) {
            var pre = block.querySelector('pre');
            if (pre) pre.scrollTop = 0;
        }
    });
})(window.sednaUi);
(function (ui) {
    var said = new WeakMap();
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
        if (slides.length && edges(track).end && !edges(track).start) return slides.length - 1;
        return best;
    }
    function edges(track) {
        var max = track.scrollWidth - track.clientWidth;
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
        if (!ui._.say(live, 'data-carousel-say', { position: index + 1, count: slides.length, label: label }) && label) {
            ui._.sayText(live, label);
        }
    }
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
        var left = track.scrollLeft + (back ? -by : by) / ui._.zoomOf(track);
        left = back ? Math.max(-max, Math.min(0, left)) : Math.max(0, Math.min(max, left));
        var smooth = !ui._.reducedMotion();
        heading.delete(c);
        if (Math.abs(left - track.scrollLeft) < 1) { mark(c, true); return index; }
        track.scrollTo({ left: left, behavior: smooth ? 'smooth' : 'instant' });
        if (!smooth) mark(c, true);
        else heading.set(c, index);
        return index;
    }
    function from(c) {
        return heading.has(c) ? heading.get(c) : current(c);
    }
    ui.carousel = {
        go: go,
        next: function (el) { var c = rootOf(el); return c ? go(c, from(c) + 1) : -1; },
        prev: function (el) { var c = rootOf(el); return c ? go(c, from(c) - 1) : -1; },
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
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var added = records[i].addedNodes;
                for (var j = 0; j < added.length; j++) {
                    if (added[j].nodeType !== 1) continue;
                    var c = rootOf(added[j]);
                    if (c) mark(c, false);
                    else markAll(added[j]);
                }
                var from = records[i].removedNodes.length && rootOf(records[i].target);
                if (from) mark(from, false);
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();
})(window.sednaUi);
(function (ui) {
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
        if (link.closest('[data-spy]')) {
            history.replaceState(history.state, '', location.pathname + location.search + link.getAttribute('href'));
        }
    });
})(window.sednaUi);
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
    function named(target) {
        return target === undefined || target === null ? document.documentElement : ui._.el(target);
    }
    function toggle(element) {
        var target = named(element);
        if (!target) return Promise.resolve(false);
        if (document.fullscreenElement === target) {
            return document.exitFullscreen().then(function () { sync(); return false; }, function () { sync(); return true; });
        }
        if (!target.requestFullscreen) return Promise.resolve(false);
        return target.requestFullscreen().then(function () { sync(); return true; }, function () { sync(); return false; });
    }
    ui.fullscreen = {
        toggle: toggle,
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
(function (ui) {
    var DISTANCE = 0.25;
    var FLICK = 0.5;
    var FLICK_FLOOR = 24;
    var DRAGGING = 'sheet--dragging';
    var drag = null;
    function gripped(target) {
        if (!(target instanceof Element)) return null;
        var control = target.closest('button, a, input, select, textarea, [contenteditable]');
        if (control && !control.classList.contains('sheet-handle')) return null;
        var grip = target.closest('.sheet-handle, .drawer-header');
        if (!grip) return null;
        var sheet = grip.closest('dialog.sheet[data-sheet]');
        return sheet && sheet.hasAttribute('open') && grip.parentElement === sheet ? sheet : null;
    }
    function slideOut(sheet) {
        if (ui._.slideFrom) ui._.slideFrom(sheet, sheet.style.transform);
        sheet.classList.remove(DRAGGING);   // the transition comes back…
        sheet.style.transform = '';         // …and the target becomes .sheet's own
        sheet.requestClose();               //    translateY(100%), once [open] goes
    }
    function springBack(sheet) {
        sheet.classList.remove(DRAGGING);
        sheet.style.transform = '';
    }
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
    function rest(sheet, share) {
        sheet.classList.remove(DRAGGING);
        sheet.style.transform = '';
        sheet.style.setProperty('--sheet-rest', format(1 - share));
        sheet.setAttribute('data-sheet-at', format(share));
        var expand = sheet.querySelectorAll('[data-sheet-expand]');
        for (var i = 0; i < expand.length; i++) expand[i].setAttribute('aria-expanded', String(share >= 1));
    }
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
            rest: snap ? (1 - shareOf(sheet)) * height : 0
        };
        drag.speed.add(e.clientY, e.timeStamp);
        sheet.classList.add(DRAGGING);
        e.preventDefault();
    });
    document.addEventListener('pointermove', function (e) {
        if (!drag || e.pointerId !== drag.id) return;
        drag.speed.add(e.clientY, e.timeStamp);
        var moved = Math.abs(e.clientY - drag.y0);
        if (moved > 3 && !drag.captured) {
            drag.captured = true;
            try { drag.sheet.setPointerCapture(e.pointerId); } catch (err) { /* carry on */ }
        }
        drag.moved = Math.max(drag.moved, moved);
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
        if (e.type === 'pointercancel') {
            if (d.snap) rest(d.sheet, shareOf(d.sheet)); else springBack(d.sheet);
            return;
        }
        if (d.snap) { settle(d, speed); return; }
        if (d.dy > d.height * DISTANCE || (speed > FLICK && d.dy > FLICK_FLOOR)) slideOut(d.sheet);
        else springBack(d.sheet);
    }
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
(function (ui) {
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
    function listScroller(spy, link) {
        for (var el = link.parentElement; el; el = el.parentElement) {
            if (el.scrollHeight > el.clientHeight + 1) {
                if (ui._.scroller(el, 'y', true)) return el;
            }
            if (el === spy.nav) return null;
        }
        return null;
    }
    function follow(spy, always) {
        var link = spy.links[spy.marked];
        if (!link) return;
        if (!always && spy.nav.contains(document.activeElement)) return;
        var box = listScroller(spy, link);
        if (!box) return;
        var b = box.getBoundingClientRect(), l = link.getBoundingClientRect();
        var edge = Math.min(b.height / 4, 48);
        if (!always && l.top >= b.top + edge && l.bottom <= b.bottom - edge) return;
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
        spy.io = new IntersectionObserver(function (entries) {
            for (var i = 0; i < entries.length; i++) {
                if (entries[i].isIntersecting) spy.inside.add(entries[i].target);
                else spy.inside.delete(entries[i].target);
            }
            update(spy);
        }, { root: spy.root, rootMargin: '0px 0px -60% 0px', threshold: 0 });
        for (var i = 0; i < spy.targets.length; i++) spy.io.observe(spy.targets[i]);
        spy.ro = new ResizeObserver(function () { follow(spy, true); });
        spy.ro.observe(nav);
        spies.set(nav, spy);
        update(spy);
    }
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
                if (Math.abs(scrollingElement(spy).scrollTop - spy.pinnedAt) < 2) return;
                spy.pinned = -1;
                spy.pinnedAt = null;
            }
            update(spy);
        });
    }, true);
    document.addEventListener('click', function (e) {
        if (!e.defaultPrevented || !(e.target instanceof Element)) return;
        var link = e.target.closest('[data-spy] a[href^="#"]');
        if (!link) return;
        var spy = spies.get(link.closest('[data-spy]'));
        if (!spy) return;
        var index = spy.links.indexOf(link);
        if (index < 0) return;
        spy.pinned = index;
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
(function (ui) {
    var SELECTOR = '.toolbar--sticky, .form-actions--sticky, .form-actions--save-bar, .table--sticky, '
        + '.sticky-group-head, .cal-agenda-head, .cal-week-head, .chat-day, .table--pin-start, .table--pin-end';
    var IN_CARD = '.card > .table, .card > .tab-panel > .table, .card-body > .table';
    var written = new Map();
    var sizes = new ResizeObserver(function () { schedule(); });
    var styles = new MutationObserver(function () { schedule(); });
    var pending = false;
    function px(height) {
        return Math.ceil(Math.round(height * 1e4) / 100) / 100 + 'px';
    }
    function height(el) {
        return el.getBoundingClientRect().height / ui._.zoomOf(el);
    }
    function width(el) {
        return el.getBoundingClientRect().width / ui._.zoomOf(el);
    }
    function note(want, host, prop, value) {
        var props = want.get(host);
        if (!props) want.set(host, props = {});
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
    function collectPins(table, want, watched) {
        ['start', 'end'].forEach(function (edge) {
            if (!table.classList.contains('table--pin-' + edge)) return;
            var cell = table.querySelector(':scope > * > tr > :' + (edge === 'start' ? 'first' : 'last') + '-child:not([colspan])');
            if (!cell) return;
            watched.push(cell);
            note(want, table, '--table-pin-' + edge + '-measured', width(cell));
        });
    }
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
    var observed = new Set(), styled = new Set();
    function refresh() {
        var want = new Map(), watched = [];
        collect(document.querySelectorAll(SELECTOR), want, watched);
        markWide(watched);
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
    document.addEventListener('scroll', scheduleStuck, { capture: true, passive: true });
    function scrollersOf(el) {
        var list = [];
        for (var p = el.parentElement; p && p !== document.body && p !== document.documentElement; p = p.parentElement) {
            var down = ui._.scroller(p, 'y'), across = ui._.scroller(p, 'x');
            if (down || across) list.push({ el: p, down: down, across: across });
        }
        list.push({ el: null, down: true, across: true });
        return list;
    }
    function coveredAt(el, x, y) {
        var hit = document.elementFromPoint(x, y);
        for (var p = hit; p && p !== document.documentElement; p = p.parentElement) {
            var position = getComputedStyle(p).position;
            if (position === 'sticky' || position === 'fixed') return !p.contains(el);
        }
        return false;
    }
    function clear(el) {
        if (!el.isConnected || !ui._.keyboardFocus(el)) return;
        var style = getComputedStyle(el), zoom = ui._.zoomOf(el);
        var top = (parseFloat(style.scrollMarginTop) || 0) * zoom, bottom = (parseFloat(style.scrollMarginBottom) || 0) * zoom;
        var left = (parseFloat(style.scrollMarginLeft) || 0) * zoom, right = (parseFloat(style.scrollMarginRight) || 0) * zoom;
        if (!top && !bottom && !left && !right) return;
        var scrollers = scrollersOf(el);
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
        requestAnimationFrame(function () { requestAnimationFrame(function () { clear(el); }); });
    });
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();
})(window.sednaUi);
(function (ui) {
    var SECOND = 1000, MINUTE = 60 * SECOND, HOUR = 60 * MINUTE, DAY = 24 * HOUR;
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
    var LONGEST = HOUR;
    var timer = 0;
    var shown = new WeakMap();
    var ended = new WeakMap();
    var formats = Object.create(null);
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
(function (ui) {
    var md = ui.md = ui.md || {};
    md._seq = 0;
    md.init = function (root) {
        root = root === undefined || root === null || root === document ? document : ui._.el(root);
        if (!root) return;
        var editors = root.matches && root.matches('.md-editor')
            ? [root]
            : root.querySelectorAll('.md-editor');
        for (var i = 0; i < editors.length; i++) md._initOne(editors[i]);
    };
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
        var head = 0;
        while (head < old.length && head < next.length && old[head].isEqualNode(next[head])) head++;
        var tail = 0;
        while (tail < old.length - head && tail < next.length - head
            && old[old.length - 1 - tail].isEqualNode(next[next.length - 1 - tail])) tail++;
        var after = old[old.length - tail] || null;
        for (var i = head; i < old.length - tail; i++) host.removeChild(old[i]);
        for (var j = head; j < next.length - tail; j++) host.insertBefore(next[j], after);
    };
    md._initOne = function (root) {
        if (!root) return;
        if (root._mdTake) { root._mdTake(); return; }
        if (!root.querySelector('[data-md-input]')) return;
        root.dataset.mdReady = '1';
        var ta = null, preview = null;
        var timer = 0;
        var rendered = null;
        var showing = function () { return (root.getAttribute('data-md-view') || 'write') !== 'write'; };
        var renderPreview = function (force) {
            clearTimeout(timer);
            if (!preview || (!force && !showing()) || ta.value === rendered) return;
            rendered = ta.value;
            md._paint(preview, ta.value);
        };
        var update = function () {
            if (ta.value.length > 30000 && showing()) {
                clearTimeout(timer);
                timer = setTimeout(renderPreview, 120);
            } else {
                renderPreview();
            }
            var numbers = (root.closest('.form-field') || root).querySelectorAll('[data-md-count]');
            if (numbers.length) {
                var c = counts(ta.value);
                for (var i = 0; i < numbers.length; i++) {
                    var kind = numbers[i].getAttribute('data-md-count');
                    if (Object.prototype.hasOwnProperty.call(c, kind)) numbers[i].textContent = String(c[kind]);
                }
            }
        };
        var group = 'sedna-md-view-' + (++md._seq);
        var takeViews = function () {
            var current = root.getAttribute('data-md-view') || 'write';
            root.querySelectorAll('input[data-md-tab]').forEach(function (r) {
                if (r.name === group) return;
                r.name = group;
                r.checked = r.getAttribute('data-md-tab') === current;
            });
        };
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
        var follow = function () {
            if (!preview || root.getAttribute('data-md-view') !== 'split') return;
            var from = ta.scrollHeight - ta.clientHeight, to = preview.scrollHeight - preview.clientHeight;
            if (from > 0 && to > 0) preview.scrollTop = ta.scrollTop / from * to;
        };
        new MutationObserver(function () { renderPreview(); })
            .observe(root, { attributes: true, attributeFilter: ['data-md-view'] });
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
(function (ui) {
    var md = ui.md = ui.md || {};
    var MAX_DEPTH = 24;
    var MAX_LABEL = 999;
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
    function isWs(c) { return c === '' || /\s/.test(c); }
    function isPunct(c) { return c !== '' && PUNCT.test(c); }
    function skipWs(src, j) {
        while (j < src.length && /\s/.test(src.charAt(j))) j++;
        return j;
    }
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
                    out += depth > MAX_DEPTH ? esc(plainOf(nd.kids))
                        : linkOpen(nd.dest, nd.title) + renderInline(nd.kids, depth + 1) + '</a>';
                    break;
                case 'img': out += mediaHtml(plainOf(nd.kids), nd.dest, nd.title); break;
            }
        }
        return out;
    }
    function used(st, label) {
        var ref = st.refs[label];
        if (!ref || st.written > st.allowed) return undefined;
        if (ref.cost === undefined) ref.cost = esc(ref.dest).length + (ref.title === null ? 0 : esc(ref.title).length);
        st.written += ref.cost;
        return st.written > st.allowed ? undefined : ref;
    }
    function inline(src, st) {
        var nodes = [], brackets = [], text = '', i = 0, n = src.length, m;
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
    function startsBlock(line, lazy) {
        if (indentOf(line) >= 4) return false;
        if (RE_FENCE.test(line) || atxOf(line) || RE_HR.test(line) || RE_QUOTE.test(line)) return true;
        var m = RE_LIST.exec(line);
        if (!m) return false;
        if (lazy) return true;
        if (!m[6].trim()) return false;
        return !m[3] || +m[3] === 1;
    }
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
            var task = null, plainFirst = item[0];
            var tm = /^\[([ xX])\][ \t]+(?=\S)/.exec(item[0]);
            if (tm) {
                item[0] = item[0].slice(tm[0].length);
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
    var CHECKBOX = { on: '<input type="checkbox" disabled checked> ', off: '<input type="checkbox" disabled> ' };
    function renderBlocks(nodes, tight, st, lead) {
        var out = '';
        for (var i = 0; i < nodes.length; i++) {
            var nd = nodes[i], pre = i === 0 && lead ? lead : '';
            if (pre && nd.type !== 'p') { out += pre; pre = ''; }
            switch (nd.type) {
                case 'p': {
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
(function (ui) {
    var md = ui.md = ui.md || {};
    var IS_MAC = /Mac|iPhone|iPad|iPod/.test(navigator.platform || navigator.userAgent || '');
    function lineStart(v, p) { return p <= 0 ? 0 : v.lastIndexOf('\n', p - 1) + 1; }
    function lineEnd(v, p) { var k = v.indexOf('\n', p); return k === -1 ? v.length : k; }
    function lineRange(v, s, e) {
        var last = e > s && v.charAt(e - 1) === '\n' ? e - 1 : e;
        return [lineStart(v, s), lineEnd(v, last)];
    }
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
    var ANY_LIST = /^(\s*)(?:[-*+]|\d+[.)])\s+(?:\[[ xX]\]\s+)?/;
    var HAS = {
        ul: /^\s*[-*+]\s+(?!\[[ xX]\]\s)/,
        ol: /^\s*\d+[.)]\s+/,
        task: /^\s*[-*+]\s+\[[ xX]\]\s+/,
        quote: /^\s*>/
    };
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
    var ITEM = /^( *)([-*+]|\d{1,9}[.)])( +)/;
    function itemOf(line) {
        var m = ITEM.exec(line);
        return m ? { indent: m[1].length, offset: m[0].length } : null;
    }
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
    function newline(ta) {
        var v = ta.value, s = ta.selectionStart;
        if (s !== ta.selectionEnd) return false;
        var ls = lineStart(v, s), le = lineEnd(v, s), line = v.slice(ls, le);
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
    function indent(ta) {
        var v = ta.value, r = lineRange(v, ta.selectionStart, ta.selectionEnd);
        var lines = v.slice(r[0], r[1]).split('\n');
        var filled = lines.filter(function (l) { return l.trim(); });
        if (!filled.length || !filled.every(isItem)) return false;
        var first = itemOf(lines[0]);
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
    function toCell(ta, lineStartAt, line, index) {
        var p = pipes(line), from = p[index] + 1, to = p[index + 1];
        var inner = line.slice(from, to), lead = /^ */.exec(inner)[0].length, trail = /\s*$/.exec(inner)[0].length;
        if (lead === inner.length) ta.setSelectionRange(lineStartAt + from + Math.min(1, inner.length), lineStartAt + from + Math.min(1, inner.length));
        else ta.setSelectionRange(lineStartAt + from + lead, lineStartAt + to - trail);
    }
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
    md.insert = function (target, text) {
        var ta = ui._.el(target);
        if (!ta || typeof ta.selectionStart !== 'number') return;
        text = text == null ? '' : String(text);
        edit(ta, ta.selectionStart, ta.selectionEnd, text);
        ta.focus();
    };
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
        var letter = /^[a-z]$/i.test(e.key) ? e.key.toLowerCase() : code && /[A-Z]/.test(code[1]) ? code[1].toLowerCase() : '';
        return { b: 'bold', i: 'italic', k: 'link', e: 'code' }[letter] || null;
    }
    var FILES_KEPT = 20, fileSeq = 0, held = new WeakMap();
    md.file = function (ta, id) {
        var files = held.get(ui._.el(ta));
        return files && files.get(id) || null;
    };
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
            if (end > s && !off() && /^(?:https?:\/\/|mailto:)\S+$/i.test(text.trim()) && ta.value.slice(s, end).indexOf('\n') === -1) {
                e.preventDefault();
                edit(ta, s, end, '[' + ta.value.slice(s, end) + '](' + text.trim() + ')');
                return;
            }
            if (!text && data.files && data.files.length) {
                e.preventDefault();
                offer(root, ta, data.files);
            }
        });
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
(function (ui) {
    var readRaw = ui._.readRaw;
    ui.openTab = function (url) {
        var address = ui._.safeHref(url) || (/^blob:/i.test(String(url == null ? '' : url).trim()) ? String(url).trim() : null);
        if (!address) return false;
        var parsed;
        try { parsed = new URL(address, document.baseURI); } catch (e) { return false; }   // `new URL` throws on an address that cannot be parsed
        if (!/^(https?|blob):$/.test(parsed.protocol)) return false;
        window.open(parsed.href, '_blank', 'noopener,noreferrer');
        return true;
    };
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
    var RETURN_MS = 5000;    // how long a page that is still rendering is brought back to its place
    var left = new Map();    // the key of a history entry -> where its page stood
    var back = null;         // after Back or Forward, until settled: where the page and the window
    function pageColumn() { return document.querySelector('.page, .full-layout--panes'); }
    function scrolledUp(box, from) { return box.scrollTop < from - 1 && box.scrollTop < box.scrollHeight - box.clientHeight - 1; }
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
    if (window.navigation) navigation.addEventListener('currententrychange', function (e) {
        if (!e.navigationType || e.navigationType === 'replace') return;
        settled();
        var page = pageColumn(), now = navigation.currentEntry;
        left.set(e.from.key, { page: page ? page.scrollTop : 0, win: window.scrollY });
        var was = e.navigationType === 'traverse' && now ? left.get(now.key) : null;
        if (!was) return;
        back = { page: was.page, win: was.win, observer: new MutationObserver(restore), timer: setTimeout(settled, RETURN_MS) };
        back.observer.observe(document.documentElement, { childList: true, subtree: true, attributes: true, characterData: true });
    });
    ['wheel', 'pointerdown', 'keydown', 'click'].forEach(function (type) {
        document.addEventListener(type, settled, { capture: true, passive: true });
    });
    ui.scrollPageTop = function () {
        if (back) { if (!back.placed) { back.placed = true; back.at = null; toTop(); } restore(); }
        else toTop();
    };
    ui._.pageMoved = settled;
    ui.timeZone = function () {
        return Intl.DateTimeFormat().resolvedOptions().timeZone || null;
    };
    ui.getItem = function (k) { return readRaw(k); };
    ui.setItem = function (k, value) {
        try {
            if (value === null || value === undefined) localStorage.removeItem(k);
            else localStorage.setItem(k, value);
        } catch (e) { /* ignore */ }
    };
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
(function (ui) {
    function lengthOf(value, whole) {
        var n = parseFloat(value) || 0;
        return /%$/.test(value) ? n / 100 * whole : n;
    }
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
        if (!had && el.hasAttribute('style')) el.removeAttribute('style');
        return reach;
    }
    function isPage(scroller) {
        return scroller === document.scrollingElement || scroller.matches('.page, .full-layout--panes');
    }
    function scrollersOf(el) {
        var list = [], root = document.scrollingElement;
        for (var p = el; p; p = p.parentElement) {
            if (p !== el && p !== root && p !== document.body && ui._.scrolls(p, 'y')) list.push(p);
            if (getComputedStyle(p).position === 'fixed') return list;
        }
        if (root && root.scrollHeight > root.clientHeight) list.push(root);
        return list;
    }
    function move(scroller, top, bottom, reach) {
        var root = scroller === document.scrollingElement;
        var own = ui._.zoomOf(scroller), style = getComputedStyle(scroller);
        var z = root ? 1 : own, height = root ? window.innerHeight : scroller.clientHeight;
        var edge = root ? 0 : scroller.getBoundingClientRect().top + scroller.clientTop * z;
        var from = edge + lengthOf(style.scrollPaddingTop, height / own * z) * own + reach.start;
        var to = edge + height * z - lengthOf(style.scrollPaddingBottom, height / own * z) * own - reach.end;
        var third = (to - from) / 3, tall = bottom - top;
        var there = top >= from - 0.5 && (tall <= third ? bottom <= from + third + 0.5 : top <= from + third && bottom <= to + 0.5);
        if (there) return 0;
        var want = from + Math.max(0, (third - tall) / 2);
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
            if (i) reach = reachOf(scrollers[i - 1].parentElement);
            var by = move(scrollers[i], top, bottom, reach);
            top -= by;
            bottom -= by;
        }
        return true;
    };
})(window.sednaUi);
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
        if (to && to.isConnected) to.focus({ preventScroll: true });
    }, true);
    ui._.layer.onEscape(function (e) {
        var panel = e.target instanceof Element ? e.target.closest('[popover="manual"][role="dialog"]:popover-open') : null;
        if (!panel) return;
        var inner = e.target.closest(':popover-open, dialog[open]');
        if (inner !== panel || panel.querySelector(':popover-open, dialog:modal')) return;
        e.preventDefault();
        panel.hidePopover();
    });
})(window.sednaUi);
(function (ui) {
    var lock = null;          // { allow, block, gate } while a lock is up, else null
    var marked = null;        // the element currently carrying .spotlight-allowed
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
    function visible(el) { return !!(el && el.getClientRects().length); }
    function resolve(target, extra) {
        return toArray(target).concat(toArray(extra)).filter(visible);
    }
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
    function isRaised(el) {
        return !!el && el.matches(':popover-open');
    }
    function isModal(dialog) {
        return !!dialog && dialog.isConnected && dialog.matches(':modal');
    }
    function zoomOf(el) {
        return ui._.zoomOf((el && el.offsetParent) || document.body);
    }
    function offsetParentRect(el) {
        if (isRaised(el)) return { left: 0, top: 0 };
        var parent = el.offsetParent || document.body;
        return parent.getBoundingClientRect();
    }
    var raised = [];    // { el, dialog, home, attr, top, left, width }, one per raised element
    var stage = null;   // the dialog at() is placing into, so tipAt() follows it there
    function raisedEntry(el) {
        for (var i = 0; i < raised.length; i++) if (raised[i].el === el) return raised[i];
        return null;
    }
    function keepingFocus(el, move) {
        var focused = el.contains(document.activeElement) ? document.activeElement : null;
        move();
        if (focused && focused.isConnected && focused !== document.activeElement) {
            focused.focus({ preventScroll: true });
        }
    }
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
            if (entry.dialog.contains(el)) {
                keepingFocus(el, function () {
                    if (entry.home.parentNode) entry.home.parentNode.insertBefore(el, entry.home);
                    else el.remove();
                });
            }
            if (entry.home.parentNode) entry.home.parentNode.removeChild(entry.home);
        }
        el.style.top = entry.top;
        el.style.left = entry.left;
        el.style.width = entry.width;
    }
    function lowerOne(el) {
        var entry = el ? raisedEntry(el) : null;
        if (entry) lower(entry);
    }
    function sweep() {
        for (var i = raised.length - 1; i >= 0; i--) {
            if (!isModal(raised[i].dialog)) lower(raised[i]);
        }
        if (!isModal(stage)) stage = null;
    }
    document.addEventListener('close', function () { if (raised.length) sweep(); }, true);
    function allowed(node) {
        if (!lock) return true;
        if (!(node instanceof Node)) return false;
        var regions = toArray(ALWAYS).concat(toArray(lock.allow));
        for (var i = 0; i < regions.length; i++) {
            if (!regions[i].contains(node)) continue;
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
    function typing(el) {
        if (el.isContentEditable) return true;
        if (el.tagName === 'TEXTAREA') return true;
        if (el.tagName !== 'INPUT') return false;
        var type = (el.getAttribute('type') || 'text').toLowerCase();
        return type !== 'button' && type !== 'submit' && type !== 'reset'
            && type !== 'checkbox' && type !== 'radio' && type !== 'image' && type !== 'file';
    }
    function guardKey(e) {
        if ((e.key !== 'Enter' && e.key !== ' ') || ui._.composing(e)) return;
        var t = e.target;
        if (!(t instanceof Element)) return;
        if (e.key === ' ' && typing(t)) return;
        if (!t.closest('button, a, input, select, textarea, [tabindex]')) return;
        if (!allowed(t)) { e.stopPropagation(); e.preventDefault(); }
    }
    ui.spotlight = {
        at: function (hole, target, options) {
            hole = one(hole);
            if (!hole) return null;
            var opts = options || {};
            var pad = (typeof opts.pad === 'number') ? opts.pad : 4;
            var targets = resolve(target, opts.include);
            sweep();
            if (!targets.length) {
                stage = null;
                raise(hole, null, false);
                return null;
            }
            stage = null;
            for (var t = 0; !stage && t < targets.length; t++) stage = modalDialog(targets[t]);
            raise(hole, stage, false);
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
            hole.style.borderRadius = targets.length === 1
                ? getComputedStyle(targets[0]).borderRadius
                : '';
            return rect;
        },
        tipAt: function (tip, rect, options) {
            tip = one(tip);
            if (!tip || !rect) return null;
            sweep();
            raise(tip, stage, true);
            var opts = (typeof options === 'number') ? { gap: options } : (options || {});
            var gap = (typeof opts.gap === 'number') ? opts.gap : 12;
            var margin = (typeof opts.margin === 'number') ? opts.margin : 10;
            tip.style.width = '';
            tip.style.left = '0px';
            tip.style.top = '0px';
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
        follow: function (hole, target, options) {
            var opts = options || {};
            var lockOpts = opts.lock === true ? {} : (opts.lock || null);
            var root = one(opts.root) || document.body;
            var raf = 0, stopped = false, observer = null, scrolled = false, back = null;
            var loose = false, seen = false, held = null;   // the lock this step took, and whether it let go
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
                var box = one(hole);
                var rect = ui.spotlight.at(box, target, scrolled ? Object.assign({}, opts, { scroll: null }) : opts);
                scrolled = true;
                if (!rect) {
                    if (box) box.style.display = 'none';
                    if (lockOpts && !loose) mark(null);
                    handle.side = null;
                    return null;
                }
                box.style.display = '';
                if (lockOpts) mark(lockOpts.interactive ? resolve(target)[0] : null);
                handle.side = opts.tip ? ui.spotlight.tipAt(opts.tip, rect, opts) : null;
                return handle.side;
            }
            function schedule() {
                if (raf || stopped) return;
                raf = requestAnimationFrame(function () { raf = 0; place(); });
            }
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
                    lowerOne(box);
                    lowerOne(one(opts.tip));
                    if (box) box.style.display = 'none';
                    handle.side = null;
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
        lock: function (options) {
            var o = options || {};
            var already = !!lock;
            lock = {
                allow: o.allow || null,
                block: o.block === undefined ? '[data-spotlight-block]' : o.block,
                gate: already ? lock.gate : null
            };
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
(function (ui) {
    if (CSS.supports('overlay', 'auto')) return;
    var HELD = 'data-sedna-closing';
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
    function openTransform(d, style) {
        var drop = dropped.get(d);
        dropped.delete(d);
        if (drop && performance.now() - drop.time < 250) return drop.transform;
        if (d.hasAttribute('data-sheet-snap')) {
            var rest = style.getPropertyValue('--sheet-rest').trim();
            if (rest) return 'translateY(' + rest + ')';
        }
        return 'none';
    }
    function slideOut(d) {
        if (!d || d.tagName !== 'DIALOG' || d.open || !opened.has(d)) return;
        opened.delete(d);
        if (d.hasAttribute(HELD) || !d.matches('.drawer, .modal')) return;
        var t = timing(getComputedStyle(d));
        if (!t) return;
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
    ui._.slideFrom = function (d, transform) { if (transform) dropped.set(d, { transform: transform, time: performance.now() }); };
    document.addEventListener('close', function (e) { slideOut(e.target); }, true);
    document.addEventListener('toggle', function (e) {
        var d = e.target;
        if (!d || d.tagName !== 'DIALOG' || !d.open || !d.hasAttribute(HELD)) return;
        d.getAnimations().forEach(function (a) { a.cancel(); });
        release(d);
    }, true);
})(window.sednaUi);
(function (ui) {
    var IDLE_CAP_MS = 1000;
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
        close: function (id, value) {
            var d = dialogById(id, 'close');
            if (!d || !d.open) return;
            try {
                if (value === undefined || value === null) d.close();
                else d.close(String(value));
            } catch (e) { console.warn('sednaUi.modal.close: ' + e.message); }
        },
        idle: function (id) {
            var d = document.getElementById(id);
            if (!d || d.open) return Promise.resolve();
            if (document.visibilityState === 'hidden') return Promise.resolve();
            if (ui._.slideOut) ui._.slideOut(d);
            getComputedStyle(d).display;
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
    ui._.layer.onEscape(function (e) {
        var d = e.target instanceof Element ? e.target.closest('dialog[data-modeless][open]') : null;
        if (!d || d.matches(':modal')) return;
        if (document.querySelector(':popover-open:not([popover="manual"])')) return;
        e.preventDefault();
        d.requestClose();
    });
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
    document.addEventListener('cancel', function (e) {
        var d = e.target;
        if (d instanceof Element && d.tagName === 'DIALOG' && d.hasAttribute('data-close-guard')) {
            e.preventDefault();
        }
    }, true);
    window.addEventListener('beforeunload', function (e) {
        if (!document.querySelector('[data-close-guard][data-dirty]')) return;
        e.preventDefault();
        e.returnValue = true;
    });
})(window.sednaUi);
(function (ui) {
    var here = (function () {
        return document.currentScript && document.currentScript.src ? document.currentScript.src : null;
    })();
    var surfaces = [];
    var held = false;
    var holdTimer = 0;
    var booted = false;
    var THEME_ATTRIBUTES = ['class', 'style', 'data-theme', 'data-variant', 'data-cvd', 'data-contrast', 'data-density'];
    var THEME_QUERIES = ['(prefers-color-scheme: dark)', '(forced-colors: active)', '(prefers-contrast: more)'];
    var themed = [];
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
                        begun.forEach(function (el) {
                            if (el.isConnected) return;
                            begun.delete(el);
                            el[started] = el[seen] = false;
                            el.removeAttribute(state);
                        });
                    }).catch(function () { /* nothing to sweep */ });
                }, 0);
            },
            get: function (target) {
                var el = typeof target === 'string' ? document.getElementById(target) : target;
                if (!el || !el.matches || !el.matches(spec.selector)) {
                    return Promise.reject(new Error('No ' + spec.selector + ' element: ' + target));
                }
                el[seen] = true;
                watching.unobserve(el);
                return start(el);
            },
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
        release: release
    };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot);
    else setTimeout(boot, 0);
})(window.sednaUi);
(function (ui) {
    var SELECTOR = '[data-chart]';
    var charts = ui._.surface({
        name: 'chart',
        selector: SELECTOR,
        module: 'Sedna.UI.chart.js',
        eager: 'data-chart-eager',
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
    ui._.chartOf = chartOf;
    ui.chart = {
        get: charts.get,
        init: charts.init
    };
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
(function (ui) {
    var SELECTOR = '[data-graph]';
    var CONTROLS = '[data-graph-action],[data-graph-filter],[data-graph-show],[data-graph-search],[data-graph-option]';
    var graphs = ui._.surface({
        name: 'graph',
        selector: SELECTOR,
        module: 'Sedna.UI.graph.js',
        eager: 'data-graph-eager',
        found: function (el) {
            if (!el.hasAttribute('role')) el.setAttribute('role', 'application');
            if (!el.hasAttribute('tabindex')) el.setAttribute('tabindex', '0');
        }
    });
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
        init: graphs.init,
        get: graphs.get,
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
    function control(e) {
        var c = e.target && e.target.closest ? e.target.closest(CONTROLS) : null;
        if (!c) return;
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
(function (ui) {
    var SELECTOR = '[data-editor]';
    var editors = ui._.surface({
        name: 'editor',
        selector: SELECTOR,
        module: 'Sedna.UI.editor.js',
        eager: 'data-editor-eager'
    });
    ui.editor = {
        init: editors.init,
        get: editors.get,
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
        get: codes.get,
        download: download,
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
            console.error('Sedna.UI qr:', err);
        });
    });
})(window.sednaUi);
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
(function (ui) {
    ui._.surface({
        name: 'crop',
        selector: '[data-crop]',
        module: 'Sedna.UI.crop.js',
        eager: 'data-crop-eager'
    });
})(window.sednaUi);
(function (ui) {
    ui._.surface({
        name: 'gantt',
        selector: '[data-gantt]',
        module: 'Sedna.UI.gantt.js',
        eager: 'data-gantt-eager'
    });
})(window.sednaUi);
(function (ui) {
    ui._.surface({
        name: 'json-view',
        selector: '[data-json-view]',
        module: 'Sedna.UI.json-view.js',
        eager: 'data-json-view-eager'
    });
})(window.sednaUi);
(function (ui) {
    var config = ui._.config;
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
(function (ui) {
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
    function raise(except) {
        if (!host) return;
        layer.raise(host, except);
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
            host.setAttribute('data-sedna-toasts', '');
            host.setAttribute('role', 'status');
            host.setAttribute('aria-live', 'polite');
            host.setAttribute('aria-atomic', 'false');
            host.setAttribute('popover', 'manual');
            watchStack(host);
        }
        host.classList.toggle('toast-stack--pile', !!ui._.config.toastPile);
        raise();
        return host;
    }
    var overStack = false;
    var comeFrom = null;   // the element the focus was on before it entered the stack
    function watchStack(el) {
        overStack = false;
        el.addEventListener('mouseenter', function () { overStack = true; syncAll(); });
        el.addEventListener('mouseleave', function () { overStack = false; syncAll(); });
        el.addEventListener('focusin', function (e) {
            if (e.relatedTarget instanceof Element && !el.contains(e.relatedTarget)) comeFrom = e.relatedTarget;
            syncAll();
        });
        el.addEventListener('focusout', function () { setTimeout(syncAll, 0); });
    }
    function reach(toast) {
        return toast && toast.querySelector ? toast.querySelector('button, a[href], [tabindex]') : null;
    }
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
    function wire(entry, el) {
        el.addEventListener('mouseenter', function () { entry.hover = true; sync(entry); });
        el.addEventListener('mouseleave', function () { entry.hover = false; sync(entry); });
        swipe(entry, el);
        el.addEventListener('click', function (e) {
            if (!entry.template) return;
            var t = e.target instanceof Element ? e.target.closest('[data-toast-value], .toast-close') : null;
            if (!t || !el.contains(t)) return;
            entry.remove(t.hasAttribute('data-toast-value') ? t.getAttribute('data-toast-value') : null, true);
        });
        el.addEventListener('click', function (e) {
            if (!swiped.take()) return;
            e.preventDefault();
            e.stopImmediatePropagation();
        }, true);
    }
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
        var ms = !opts || opts.timeout === undefined ? 4000 : opts.timeout;
        entry.left = ms;
        entry.started = Date.now();
        entry.timer = ms > 0 && !entry.held ? setTimeout(function () { entry.remove(null); }, ms) : 0;
    }
    function paint(entry, message, opts) {
        opts = opts || {};
        var el = entry.el;
        var hadFocus = el.contains(document.activeElement);
        var kind = ICONS[opts.kind] ? opts.kind : 'info';
        stack();
        host.setAttribute('aria-live', kind === 'danger' ? 'assertive' : 'polite');
        if (entry.template) {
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
            var next = elsewhere(el);
            if (next) next.focus({ preventScroll: true });
        }
        timeOut(entry, opts);
        syncAll();
    }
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
    function create() {
        var id = nextId++;
        var entry = {
            id: id, el: document.createElement('div'), timer: 0, held: false, left: 0, started: 0, waiters: [], template: false,
            hover: false, queued: false
        };
        wire(entry, entry.el);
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
    function add(entry, fresh) {
        if (fresh) {
            entry.el.hidden = true;
            host.appendChild(entry.el);
            setTimeout(function () { entry.el.hidden = false; }, REGION_SETTLE_MS);
        } else {
            host.appendChild(entry.el);
        }
        limit();
        sync(entry);
    }
    ui.toast = function (message, opts) {
        var entry = create();
        var fresh = !host || !host.isConnected;
        paint(entry, message, opts);
        add(entry, fresh);
        return entry.remove;
    };
    ui.toast.show = function (message, opts) {
        return ui.toast(message, opts).id;
    };
    ui.toast.dismiss = function (id) {
        var entry = live[id];
        if (!entry) return false;
        entry.remove(null);
        return true;
    };
    ui.toast.replace = function (id, message, opts) {
        var entry = live[id];
        if (!entry) return ui.toast.show(message, opts);
        paint(entry, message, opts);
        limit();
        return id;
    };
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
    ui.toast.result = function (id) {
        var entry = live[id];
        if (!entry) return Promise.resolve(Object.prototype.hasOwnProperty.call(ended, id) ? ended[id] : null);
        return new Promise(function (resolve) { entry.waiters.push(resolve); });
    };
})(window.sednaUi);
