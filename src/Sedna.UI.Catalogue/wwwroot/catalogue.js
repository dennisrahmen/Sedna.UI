/* Catalogue chrome.
   ───────────────────────────────────────────────────────────────────────────
   This file changes no element, class, attribute or text. Blazor owns the document
   under global interactivity, and anything this mutated would be reverted the next
   time the subtree re-rendered — silently, and only sometimes. What a function reads
   it returns, and C# renders it. What the handlers do instead of writing: they move
   the focus, cancel an event, open and close a dialog, and call sednaUi. takeOver()
   alone fills a field, with what the reader had typed into the same one before.

   The rest of the page works without the circuit because it is here and not in C#:
   the search's index, the palette and the appearance settings.

   Nothing here is part of Sedna.UI. The library's own script is separate and
   loaded first.
   ─────────────────────────────────────────────────────────────────────────── */
window.sednaUiCatalogue = (function () {

    /* Computed values for a list of token names, in the theme currently applied.
       Read from the root element rather than from the stylesheet text: a token can
       be remapped by [data-theme], [data-variant], [data-cvd], a media query or an
       app override, and only the browser knows which won. */
    function readTokenValues(names) {
        var computed = getComputedStyle(document.documentElement);
        var probe = document.createElement('i');
        probe.hidden = true;
        document.body.appendChild(probe);
        var canvas = document.createElement('canvas');
        canvas.width = canvas.height = 1;
        var ctx = canvas.getContext('2d', { willReadFrequently: true });
        var out = {};
        for (var i = 0; i < names.length; i++) {
            out[names[i]] = painted(computed.getPropertyValue(names[i]).trim());
        }
        probe.remove();
        return out;

        /* A colour worked out from a main colour is a long formula, or the colour the browser
           serialised it as. Either way, what is shown, and what crosses the circuit, is the colour that is
           painted: #rrggbb, or rgba() when it lets the surface through. Anything that is not a colour
           function stays as written. */
        function painted(value) {
            if (/^(?:color|oklch|oklab|lab|lch|color-mix|rgba?|hsla?|hwb)\(/i.test(value)) return paint(value);
            // A colour inside a longer value, such as a shadow's.
            return value.replace(/(?:color|oklch|oklab|lab|lch|hwb)\((?:[^()]|\([^()]*\))*\)/gi, paint);
        }

        function paint(value) {
            probe.style.color = '';
            probe.style.color = value;
            if (!probe.style.color) return value;
            ctx.clearRect(0, 0, 1, 1);
            ctx.fillStyle = getComputedStyle(probe).color;
            ctx.fillRect(0, 0, 1, 1);
            var d = ctx.getImageData(0, 0, 1, 1).data;
            if (d[3] === 255) {
                return '#' + [d[0], d[1], d[2]].map(function (v) { return (v < 16 ? '0' : '') + v.toString(16); }).join('');
            }
            return 'rgba(' + d[0] + ', ' + d[1] + ', ' + d[2] + ', ' + (d[3] / 255).toFixed(2) + ')';
        }
    }

    /* The nonce of the page's Content Security Policy, as the brand <style> in the head carries it:
       the one the response was made with, for an inline <style> a component draws later. */
    function nonce() {
        var style = document.querySelector('style[nonce]');
        return style && style.nonce ? style.nonce : null;
    }

    /* ── Search ───────────────────────────────────────────────────────────
       The index is a file, asked for once, when the reader first uses the search. The box
       names its address, which changes with its content. */
    var index = null;      // the promise of the index
    var pages = [];        // the palette's commands with nothing typed: every page

    function command(item, words) {
        return {
            label: item.title,
            href: item.href,
            icon: item.icon,
            group: item.group,
            note: item.tag || item.code || item.meta,
            // What was typed, so the palette keeps every row the search ranked.
            keywords: words || item.keywords
        };
    }

    function loadIndex() {
        var box = document.getElementById('cat-search');
        if (index || !box) return index || Promise.resolve();
        index = fetch(box.getAttribute('data-cat-index')).then(function (answer) {
            if (!answer.ok) throw new Error(String(answer.status));
            return answer.json();
        }).then(function (items) {
            window.sednaUi.search.register(items);
            pages = items.filter(function (item) { return item.group; }).map(function (item) { return command(item); });
            window.sednaUi.palette.register(pages);
            // Typed before the index was here: the search hears it again.
            var now = document.getElementById('cat-search');
            if (now && now.value && document.activeElement === now) now.dispatchEvent(new Event('input', { bubbles: true }));
        }).catch(function () {
            index = null;   // the next use tries again
        });
        return index;
    }

    /* An example that ranks the index as soon as it is shown: the index is loaded for it, and
       its field hears its own words again once there is something to rank. */
    function indexFor(id) {
        return loadIndex().then(function () {
            var field = document.getElementById(id);
            if (field) field.dispatchEvent(new Event('input', { bubbles: true }));
        });
    }

    function openPalette() {
        inPalette = '';
        return loadIndex().then(function () { window.sednaUi.palette.open(); });
    }

    /* The palette finds what the box finds, in the same order: with something typed its
       commands are the search's results. */
    var ROWS = 40;
    function paletteFollows(words) {
        var typed = words.trim();
        window.sednaUi.palette.register(typed
            ? window.sednaUi.search.rank(typed).slice(0, ROWS).map(function (item) { return command(item, typed); })
            : pages);
    }

    /* ── Before the circuit ───────────────────────────────────────────────
       When it connects, Blazor draws the page again and the elements the server sent go, with
       the dialog the reader had open and the words in the box. */
    var typed = '';
    var navOpen = false;
    var inPalette = null;

    function takeOver() {
        var nav = document.getElementById('cat-nav');
        if (navOpen && nav && !nav.open) nav.showModal();

        var box = document.getElementById('cat-search');
        if (typed && box && !box.value) {
            box.value = typed;
            box.focus();
            box.dispatchEvent(new Event('input', { bubbles: true }));
        }

        var palette = document.querySelector('dialog[data-palette]');
        if (inPalette !== null && palette && !palette.open) {
            var words = inPalette;
            window.sednaUi.palette.open();
            var field = palette.querySelector('.palette-input');
            if (words && field) {
                field.value = words;
                field.dispatchEvent(new Event('input', { bubbles: true }));
            }
        }
    }

    document.addEventListener('focusin', function (e) {
        if (e.target.id === 'cat-search') loadIndex();
    });

    // In the capture phase, before the palette draws its rows from what is registered.
    document.addEventListener('input', function (e) {
        if (e.target.id === 'cat-search') typed = e.target.value;
        else if (e.target.closest('dialog[data-palette]')) {
            inPalette = e.target.value;
            paletteFollows(inPalette);
        }
    }, true);

    // close does not bubble.
    document.addEventListener('close', function (e) {
        if (!(e.target instanceof Element)) return;
        if (e.target.id === 'cat-nav') navOpen = false;
        if (!e.target.matches('dialog[data-palette]')) return;
        inPalette = null;
        paletteFollows('');
    }, true);

    // A window made wide enough for the sidebar has it twice while the drawer is open.
    window.matchMedia('(max-width: 56.25rem)').addEventListener('change', function (e) {
        var nav = document.getElementById('cat-nav');
        if (!e.matches && nav && nav.open) nav.close();
    });

    document.addEventListener('click', function (e) {
        if (!(e.target instanceof Element)) return;
        var opener = e.target.closest('[commandfor="cat-nav"], [data-cat-search]');
        if (!opener) return;
        // A closed dialog gives the focus back to what had it, and Safari gives a button
        // that is clicked none.
        opener.focus();
        if (opener.hasAttribute('data-cat-search')) openPalette();
        else navOpen = true;
    });

    /* ── Appearance ───────────────────────────────────────────────────────
       A control names its setting. A checkbox says which of the two values it wants; the theme
       button takes the one that is not showing. C# hears of it through ISednaSettings. */
    var VALUES = { variant: ['dark', 'light'], cvd: ['0', '1'], contrast: ['system', 'more'], density: ['comfortable', 'compact'], dir: ['ltr', 'rtl'] };

    function save(control, on) {
        var name = control.getAttribute('data-cat-setting');
        var value = VALUES[name][on ? 1 : 0];
        // Off has to look off to a reader whose system asks for more contrast, too.
        if (value === 'system' && window.matchMedia('(prefers-contrast: more)').matches) value = 'off';
        window.sednaUi.settings.save(name, value);
    }

    document.addEventListener('click', function (e) {
        var button = e.target instanceof Element ? e.target.closest('button[data-cat-setting]') : null;
        if (button) save(button, document.documentElement.getAttribute('data-variant') !== 'light');
    });
    document.addEventListener('change', function (e) {
        if (e.target instanceof Element && e.target.matches('input[data-cat-setting]')) save(e.target, e.target.checked);
    });

    return {
        readTokenValues: readTokenValues,
        nonce: nonce,
        openPalette: openPalette,
        indexFor: indexFor,
        takeOver: takeOver
    };

})();

/* "/" goes to the search: the box, or the palette where the box has no room. Ctrl-K and
   Cmd-K open the palette, here rather than in the library's script, which leaves the key to
   the browser until commands are registered. */
document.addEventListener('keydown', function (e) {
    if (e.defaultPrevented || !(e.target instanceof Element)) return;

    if ((e.key === 'k' || e.key === 'K') && (e.ctrlKey || e.metaKey) && !e.altKey && !e.shiftKey) {
        if (e.isComposing) return;
        e.preventDefault();
        window.sednaUiCatalogue.openPalette();
        return;
    }

    if (e.key !== '/' || e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.target.closest('input, textarea, select, [contenteditable]')) return;
    var box = document.getElementById('cat-search');
    if (!box) return;
    e.preventDefault();
    if (box.checkVisibility()) box.focus();
    else window.sednaUiCatalogue.openPalette();
});

/* A placeholder link in a demo goes nowhere. `href="#"` is how an example says
   "some link", and under the host page's <base href="/"> it means the landing page,
   so clicking a demo's nav item or breadcrumb left the page being read. Blazor
   ignores a click something has already cancelled, and this file loads before it. */
document.addEventListener('click', function (e) {
    if (!(e.target instanceof Element)) return;
    if (e.target.closest('.ex-demo a[href="#"]')) e.preventDefault();
});

/* A composer in a demo has nowhere to send to: submitting its form would load the page
   again. A live one's own handler still hears the event. */
document.addEventListener('submit', function (e) {
    if (e.target instanceof Element && e.target.closest('.ex-demo .chat-composer')) e.preventDefault();
});
