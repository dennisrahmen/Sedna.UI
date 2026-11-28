/* ── The height of a sticky toolbar ──────────────────────────────────────────
   A `.table--sticky` head pins under a `.toolbar--sticky` that shares its parent, at
   `--toolbar-sticky-reach` (35-toolbar.css). The reach needs the toolbar's height, which
   changes as the toolbar wraps — onto two lines on a phone, onto one again when the
   window widens — and CSS cannot read it. This measures each sticky toolbar and writes
   its border-box height on its parent:

     <div class="page" style="--toolbar-sticky-height: 86px">
       <div class="toolbar toolbar--sticky">…</div>
       <div class="card"><table class="table table--sticky">…</table></div>
     </div>

   Measured when the page loads, when content arrives, and whenever a toolbar changes
   size. A value already there is not written again, so a re-render that put the parent's
   `style` back is answered once and the observer below does not loop. When a toolbar
   leaves, the height goes from its parent with it. Without the script the stylesheet
   assumes one line. Nothing here is a public member: the property is the whole contract.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var PROP = '--toolbar-sticky-height';
    var SELECTOR = '.toolbar--sticky';

    // [toolbar, parent] for every toolbar measured, so a parent whose toolbar left is
    // cleared and a toolbar that moved is cleared from the parent it left.
    var held = [];
    var sizes = 'ResizeObserver' in window ? new ResizeObserver(function () { schedule(); }) : null;
    var styles = 'MutationObserver' in window ? new MutationObserver(function () { schedule(); }) : null;
    var pending = false;

    function hasToolbar(parent) {
        for (var c = parent.firstElementChild; c; c = c.nextElementSibling) {
            if (c.matches(SELECTOR) && c.isConnected) return true;
        }
        return false;
    }

    function write(parent, value) {
        if (parent.style.getPropertyValue(PROP) === value) return;
        parent.style.setProperty(PROP, value);
    }

    function refresh() {
        var kept = [];
        for (var i = 0; i < held.length; i++) {
            var toolbar = held[i][0], parent = held[i][1];
            if (toolbar.isConnected && toolbar.parentElement === parent) { kept.push(held[i]); continue; }
            if (sizes) sizes.unobserve(toolbar);
            if (parent.style.getPropertyValue(PROP) && !hasToolbar(parent)) parent.style.removeProperty(PROP);
        }
        held = kept;

        var all = document.querySelectorAll(SELECTOR);
        for (var j = 0; j < all.length; j++) {
            var bar = all[j], host = bar.parentElement;
            if (!host) continue;
            var known = false;
            for (var k = 0; k < held.length; k++) if (held[k][0] === bar) { known = true; break; }
            if (!known) {
                held.push([bar, host]);
                if (sizes) sizes.observe(bar);
                if (styles) styles.observe(host, { attributes: true, attributeFilter: ['style'] });
            }
            // Hundredths: exact enough for the head to meet the band, short enough to
            // compare as text.
            write(host, Math.floor(bar.getBoundingClientRect().height * 100) / 100 + 'px');
        }
        return all.length;
    }

    function schedule() {
        if (pending) return;
        pending = true;
        requestAnimationFrame(function () { pending = false; refresh(); });
    }

    function watch() {
        refresh();
        window.addEventListener('resize', schedule);
        if (document.fonts && document.fonts.ready) document.fonts.ready.then(schedule, function () {});
        if (!('MutationObserver' in window)) return;
        // Content only: the height is a style, and the parents' styles are watched above.
        new MutationObserver(schedule).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);
