/* Catalogue chrome — READ ONLY.
   ───────────────────────────────────────────────────────────────────────────
   This file NEVER writes to the DOM. Blazor owns the document under global
   interactivity, and anything this mutated would be reverted the next time the
   subtree re-rendered — silently, and only sometimes. So every function here
   returns data, C# renders it, and the handlers below are the exceptions: one
   moves focus and the others cancel an event, and neither is DOM state.

   The catalogue's shell, examples, code blocks and toggles are all Blazor, and the
   topbar search is the library's own script. What is left is the one thing only
   the browser knows: the computed value of a token.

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

    return {
        readTokenValues: readTokenValues,
        nonce: nonce
    };

})();

/* "/" focuses the topbar search. A document-level key handler is not something
   Blazor offers, and focusing an element is not a DOM mutation, so this one stays
   here. Everything the box then does is sednaUi.search.

   Guarded on `e.target instanceof Element`: a keydown dispatched at `document`
   has no closest(). */
document.addEventListener('keydown', function (e) {
    if (e.key !== '/' || e.ctrlKey || e.metaKey || e.altKey) return;
    if (!(e.target instanceof Element)) return;
    if (e.target.closest('input, textarea, select, [contenteditable]')) return;

    var box = document.getElementById('cat-search');
    if (!box) return;
    e.preventDefault();
    box.focus();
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
