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
