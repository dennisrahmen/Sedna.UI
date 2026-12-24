/* ── Anchored panels close when the page moves under them ────────────────────
   CSS anchor positioning places `.menu` and `.popover` against the control that
   opened them, with no measuring in JavaScript. That is the right trade and it
   stays — but Chromium computes an anchored `position: fixed` panel's offset when
   the panel becomes VISIBLE and does not recompute it while the anchor scrolls.
   The panel is pinned to the viewport, the trigger travels out from under it, and
   the gap grows by exactly the scroll distance and stays there. Measured on the
   catalogue's own pages: a `.menu` 4px under its trigger sat 154px under it after
   a 150px scroll, and scrolling back overshot to −146px. Hiding and re-showing the
   panel puts it right, which is what identifies the cause.

   So the panel closes instead. A dropdown whose trigger has scrolled away is
   stale rather than merely misplaced, and closing it is what a platform menu
   does — which is why this is the fix rather than repositioning in JavaScript.
   Nothing here measures anything or writes a coordinate: the CSS is still the
   whole positioning model, and it is right every time a panel opens.

   The collapsed rail's flyout (12-frame-collapsed-rail.css) has the same mechanism
   and no fix: it is a CSS hover state with no open/closed to toggle. It is also
   the mildest case — the pointer has to stay on the rail item for the flyout to
   exist at all, and leaving closes it.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    /* The scrolled node as an element. A document-level scroll reports the
       document, which is not one. */
    function scrolledElement(target) {
        if (target === document || target === window) return document.documentElement;
        return target && target.nodeType === 1 ? target : null;
    }

    /* One rule for both panels: close it when the scroll actually moved its
       trigger, and never when the scroll came from inside the panel — a long menu
       is itself a scroller, and so is a `.sedna-scroll` within one. */
    function stale(scroller, panel, trigger) {
        if (!scroller || !trigger) return false;
        if (panel === scroller || panel.contains(scroller)) return false;
        return scroller !== trigger && scroller.contains(trigger);
    }

    function closeMenus(scroller) {
        var toggle = document.querySelector('[data-menu-toggle][aria-expanded="true"]');
        if (!toggle) return;

        // A user widget's panel is absolute in the widget: it moves with its trigger.
        var anchor = toggle.closest('.menu-anchor');
        var panel = anchor ? anchor.querySelector('.menu') : null;
        if (panel && stale(scroller, panel, toggle)) ui.menu.closeAll();
    }

    function closePopovers(scroller) {
        // :popover-open is the platform's own state and the only honest way to ask.
        var open = document.querySelectorAll('.popover:popover-open');

        for (var i = 0; i < open.length; i++) {
            var panel = open[i];
            /* `popovertarget` IS the anchor — 65-popover.css requires opening a
               popover from one, which is also what makes the invoker the implicit
               anchor position-area places against. So the same test applies, with
               no need for an API that exposes the invoker. */
            var trigger = ui.popover ? ui.popover.triggerOf(panel)
                : ui._.targeting(panel);

            if (stale(scroller, panel, trigger)) {
                panel.hidePopover();
            }
        }
    }

    /* A menu opened at the pointer (22-menu.js) hangs off a point fixed to the viewport, so
       the page moving under it is what makes it stale: a scroll that moves the element it
       is about, or any scroll outside it when it is about no element. A `.menu[popover]`
       opened by a popovertarget button follows the button, as a popover does. */
    function closePointMenus(scroller) {
        var open = document.querySelectorAll('.menu[popover]:not([data-menu-raised]):popover-open');

        for (var i = 0; i < open.length; i++) {
            var panel = open[i];
            var origin = ui._.menuOrigin ? ui._.menuOrigin(panel) : undefined;
            var close = origin === null
                ? !(panel === scroller || panel.contains(scroller))
                : stale(scroller, panel, origin === undefined ? ui._.targeting(panel) : origin);
            if (close) {
                panel.hidePopover();
            }
        }
    }

    /* A combo field's panel hangs off its box the same way. An inline one is in
       the flow and has nothing to go stale. */
    function closeCombos(scroller) {
        var open = document.querySelectorAll('[data-combo] .form-combo-input[aria-expanded="true"]');
        for (var i = 0; i < open.length; i++) {
            var host = open[i].closest('[data-combo]');
            if (host.classList.contains('form-combo--inline')) continue;
            // A sheet on the bottom edge hangs off nothing: the page may move behind it.
            if (ui._.sheetWidth() && !host.hasAttribute('data-combo-anchored')) continue;
            var panel = host.querySelector('.form-combo-panel');
            var box = host.querySelector('.form-combo-box');
            if (panel && stale(scroller, panel, box) && !ui._.comboStands(host)) ui.combo.close(host);
        }
    }

    /* Capture, because `scroll` does not bubble: without it a scroll on anything
       but the document goes unheard, and the frame's own `.page` is a container.
       Delegated from document, so a panel rendered by a later Blazor render is
       covered with nothing re-bound.

       Every branch opens with one querySelector that finds nothing, which is the
       case on every scroll event but a handful. */
    document.addEventListener('scroll', function (e) {
        var scroller = scrolledElement(e.target);
        if (!scroller) return;
        closeMenus(scroller);
        closePointMenus(scroller);
        closePopovers(scroller);
        closeCombos(scroller);
    }, true);

    /* The same rule for a trigger that leaves the document: a render that replaces the
       button an open popover hangs off leaves the panel pointing at nothing. It closes,
       as it would on a scroll that moved the trigger away (ui._.layer.whenGone). A menu
       does the same from 22-menu.js, where it opens. */
    /* What the panel hangs off is read when it opens — `beforetoggle` runs inside the call that opens
       it — and not when `toggle` arrives, a task later, by which time a render may have removed the
       invoker and left nothing to find. */
    var openedFrom = new WeakMap();
    var watching = new WeakMap();   // an open panel -> stops watching for its trigger leaving
    function invokerOf(panel, source) {
        return source || (ui.popover ? ui.popover.triggerOf(panel) : ui._.targeting(panel));
    }
    document.addEventListener('beforetoggle', function (e) {
        var panel = e.target;
        if (!panel || e.newState !== 'open' || !panel.matches || !panel.matches('.popover')) return;
        var trigger = invokerOf(panel, e.source);
        if (trigger) openedFrom.set(panel, trigger); else openedFrom.delete(panel);
    }, true);
    document.addEventListener('toggle', function (e) {
        var panel = e.target;
        if (!panel || !panel.matches || !panel.matches('.popover')) return;
        if (watching.has(panel)) { watching.get(panel)(); watching.delete(panel); }
        if (e.newState !== 'open') return;
        var trigger = openedFrom.get(panel) || invokerOf(panel, null);
        openedFrom.delete(panel);
        if (!trigger) return;
        watching.set(panel, ui._.layer.whenGone(trigger, function () {
            // A panel shared by many triggers may have moved on to another since.
            var now = ui.popover ? ui.popover.triggerOf(panel) : null;
            if (now && now !== trigger) return;
            if (panel.matches(':popover-open')) panel.hidePopover();
        }));
    }, true);

})(window.sednaUi);
