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

    function mark(el) {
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
