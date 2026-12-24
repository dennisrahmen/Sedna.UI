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
