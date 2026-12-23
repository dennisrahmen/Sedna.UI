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
            var o = getComputedStyle(p).overflowY;
            if ((o === 'auto' || o === 'scroll') && p.scrollHeight > p.clientHeight) return true;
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
