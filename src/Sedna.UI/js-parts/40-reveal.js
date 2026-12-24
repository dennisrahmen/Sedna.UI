/* ── Showing the reader a place in a text ────────────────────────────────────
   `sednaUi.reveal(target, scrollPage)` scrolls `target` — an element or an id — to the
   upper third of what scrolls round it: the passage a citation refers to, the record a
   notification is about, the match "next" stopped at. ISednaUi.RevealAsync calls it.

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
            var style = getComputedStyle(p);
            if (p !== el && p !== root && p !== document.body && /^(auto|scroll)$/.test(style.overflowY) && p.scrollHeight > p.clientHeight) list.push(p);
            if (style.position === 'fixed') return list;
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

    ui.reveal = function (target, scrollPage) {
        var el = typeof target === 'string' ? document.getElementById(target) : target;
        if (!el || !el.isConnected || !el.getClientRects().length) return false;

        var box = el.getBoundingClientRect(), top = box.top, bottom = box.bottom;
        var scrollers = scrollersOf(el), reach = reachOf(el);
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
