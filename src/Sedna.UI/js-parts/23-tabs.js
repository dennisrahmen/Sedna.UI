/* ── Tabs, delegated ─────────────────────────────────────────────────────────
   Opt-in wiring for .tabs, and the reason it exists is the keyboard: the CSS can
   colour a selected tab, but arrow-key movement between tabs and the single-stop
   tab order are behaviour, and a tablist without them is a tablist in name only.

   Add data-tabs to the .tabs container. Each tab needs role="tab",
   aria-controls="<panel id>" and aria-selected; each panel needs role="tabpanel"
   and a matching id.

     <div class="tabs" role="tablist" data-tabs>
       <button class="tab" type="button" role="tab" aria-selected="true"  aria-controls="p1">Open</button>
       <button class="tab" type="button" role="tab" aria-selected="false" aria-controls="p2" tabindex="-1">All</button>
     </div>
     <div class="tab-panel" role="tabpanel" id="p1" tabindex="0">…</div>
     <div class="tab-panel" role="tabpanel" id="p2" tabindex="0" hidden="until-found">…</div>

   The panels a tab hides are `hidden="until-found"`, so the browser's find-in-page
   still searches them and, on a match, shows that panel: `beforematch` selects its tab
   — a click, in a managed list. A text-only panel takes tabindex="0", so the keyboard can reach its text; the script holds that stop to the shown
   panel (a hidden one takes -1), and a panel the tabs hide has no padding, border or margin.

   The arrows follow the tablist's `aria-orientation`: Left and Right in a horizontal
   one (swapped in a right-to-left page), Up and Down in a vertical one. Home and End
   go to the ends. Alt, Ctrl and Meta with a key are the browser's and are left alone.
   A tab that is disabled or `aria-disabled="true"` is passed over and cannot be
   selected, by a click or by `sednaUi.tabs.select`. The selected tab is scrolled into
   view in a strip that scrolls.

   A tablist whose selection the app keeps — a Blazor component rendering
   aria-selected from its own state — takes data-tabs="managed" instead. The script
   then owns only the keyboard: an arrow, Home or End moves focus to the next tab and
   CLICKS it, and the app's own click handler changes the selection and renders
   aria-selected, tabindex and the panels' hidden. Nothing here writes those, so there
   are never two things setting them. SednaTabs.Tab and SednaTabs.Panel in C# render
   the attributes. The combo field works the same way: the page owns the selection,
   and the script clicks.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    function isOff(tab) { return !!tab.disabled || tab.getAttribute('aria-disabled') === 'true'; }

    function tabsIn(list) {
        return Array.prototype.filter.call(list.querySelectorAll('[role="tab"]'), function (t) { return !isOff(t); });
    }

    /* Brings `tab` wholly into view along its strip, and moves nothing else: the page is not
       scrolled to a strip that is off screen. Right to left needs nothing of its own, as the
       distances are measured on screen. */
    function bringIn(strip, tab) {
        if (!strip || strip.scrollWidth <= strip.clientWidth) return;
        // Measured on screen and scrolled in the strip's own pixels, which a CSS zoom draws larger.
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
            // Roving tabindex: only the selected tab is a tab stop, so Tab moves past
            // the whole tablist rather than through every tab in it.
            all[i].tabIndex = isIt ? 0 : -1;

            var panel = document.getElementById(all[i].getAttribute('aria-controls') || '');
            // Found by the browser's own search, which then asks for it by `beforematch`.
            if (panel) {
                if (isIt) panel.hidden = false;
                else panel.setAttribute('hidden', 'until-found');
                stop(panel);
            }
        }
    }

    /* A panel written with a tab stop (a text-only one, so the keyboard can reach its text) has it
       only while it is shown: a hidden panel is laid out, and would otherwise be reachable. */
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

    function managed(list) { return list.getAttribute('data-tabs') === 'managed'; }

    ui.tabs = {
        // Selects a tab programmatically: by element, by the tab's own id or by the id of
        // the panel it controls. In a managed tablist that is a click on it, which the
        // app's handler answers.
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
        // The app's own handler selects a managed tab.
        if (managed(list)) return;
        e.preventDefault();
        select(list, tab);
    });

    // A match inside a panel the browser's find found: its tab is selected.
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

    /* A strip that opens with its current tab past the edge shows it: the selected tab of a
       tablist, the current area of the topbar. */
    function showCurrent(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var strips = scope.querySelectorAll('.tabs[data-tabs], .topbar-nav');
        for (var i = 0; i < strips.length; i++) {
            var now = strips[i].querySelector('[role="tab"][aria-selected="true"], .topbar-nav-link.active, .topbar-nav-link[aria-current="page"]');
            if (now) bringIn(strips[i], now);
        }
    }

    function watch() {
        showCurrent();
        syncPanels();
        // Childlist only: what is written back is a scroll position, not a node.
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                for (var j = 0; j < records[i].addedNodes.length; j++) {
                    if (records[i].addedNodes[j].nodeType === 1) { showCurrent(records[i].addedNodes[j]); syncPanels(records[i].addedNodes[j]); }
                }
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

    document.addEventListener('keydown', function (e) {
        if (e.altKey || e.ctrlKey || e.metaKey) return;
        var tab = e.target.closest('[data-tabs] [role="tab"]');
        if (!tab) return;

        var list = tab.closest('[data-tabs]');
        var tabs = tabsIn(list);
        var at = tabs.indexOf(tab);
        if (at < 0) return;

        // Home/End as well as the arrows: with a dozen tabs, holding an arrow key to
        // reach the last one is the kind of thing that makes people use a mouse.
        // In a right-to-left page the next tab is to the LEFT, so the horizontal arrows
        // swap — as they do for drag and drop and the editor's toolbar.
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
