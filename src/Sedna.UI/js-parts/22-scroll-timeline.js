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
