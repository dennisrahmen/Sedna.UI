/* ── Days, months and years: one tab stop and the arrow keys ─────────────────
   A date picker's grid of days (`.cal-month`), its grid of months (`.cal-months`) and its
   grid of years (`.cal-years`) are rows of `<button>`s the app writes:

     <div class="cal-month cal-month--mini">
       <div class="cal-row">
         <span class="cal-day cal-day--outside"></span>
         <button class="cal-day" type="button" aria-label="Tuesday 1 September 2026" aria-pressed="false">1</button>
         …

   A grid with a button for each day would be 31 tab stops. This keeps ONE of them: the day
   in the grid that is chosen (`aria-pressed="true"`), else today (`aria-current`), else the
   first enabled one, and moves it as the reader moves. The arrow keys move between buttons —
   Left and Right by one (mirrored in a right-to-left page), Up and Down to the button in the
   row above or below nearest across, Home and End to the first and last of the row — and skip a
   disabled button (`disabled` or `aria-disabled="true"`). An arrow with nowhere to go — the edge
   of the grid — is left to the page. A press of Enter or Space is the button's own. The part writes
   `tabindex` on the app's buttons, an attribute a render leaves alone while the app writes none.

   A month grid whose days are not buttons — a calendar of events — is left as it is.
   This part adds no member to `sednaUi`.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var GROUP = '.cal-month, .cal-months, .cal-years';
    var ITEM = 'button.cal-day, button.cal-pick';

    function toArray(list) { return Array.prototype.slice.call(list); }

    function groupOf(el) { return el && el.closest ? el.closest(GROUP) : null; }

    function itemsOf(group) {
        return toArray(group.querySelectorAll(ITEM)).filter(function (b) { return groupOf(b) === group; });
    }

    // A day the reader cannot choose: disabled, or marked so for assistive technology.
    function off(b) { return b.disabled || b.getAttribute('aria-disabled') === 'true'; }
    function enabled(list) { return list.filter(function (b) { return !off(b); }); }

    // The one that holds the tab stop: the chosen one, else the current one, else the first.
    function stopOf(list) {
        var on = enabled(list);
        for (var i = 0; i < on.length; i++) if (on[i].getAttribute('aria-pressed') === 'true') return on[i];
        for (var j = 0; j < on.length; j++) if (on[j].hasAttribute('aria-current')) return on[j];
        return on[0] || null;
    }

    function rove(group, stop) {
        var list = itemsOf(group);
        stop = stop || stopOf(list);
        list.forEach(function (b) {
            var want = b === stop ? '0' : '-1';
            if (b.getAttribute('tabindex') !== want) b.setAttribute('tabindex', want);
        });
    }

    function init() {
        toArray(document.querySelectorAll(GROUP)).forEach(function (g) {
            // Where the reader is, the stop stays; elsewhere it follows what is chosen.
            if (g.querySelector(ITEM)) rove(g, g.contains(document.activeElement) ? groupHolds(g) : null);
        });
    }

    // The enabled button that holds the tab stop now, if there is one.
    function groupHolds(group) {
        var list = enabled(itemsOf(group));
        for (var i = 0; i < list.length; i++) if (list[i].getAttribute('tabindex') === '0') return list[i];
        return null;
    }

    // The enabled button in the next row up or down, nearest across.
    function across(list, from, down) {
        var here = from.getBoundingClientRect();
        var best = null, bestTop = null, bestGap = null;
        enabled(list).forEach(function (b) {
            var r = b.getBoundingClientRect();
            var dy = down ? r.top - here.top : here.top - r.top;
            if (dy < 1) return;
            var gap = Math.abs((r.left + r.width / 2) - (here.left + here.width / 2));
            if (bestTop === null || dy < bestTop - 1 || (Math.abs(dy - bestTop) <= 1 && gap < bestGap)) {
                best = b; bestTop = dy; bestGap = gap;
            }
        });
        return best;
    }

    function rowOf(list, from) {
        var top = from.getBoundingClientRect().top;
        return enabled(list).filter(function (b) { return Math.abs(b.getBoundingClientRect().top - top) < 1; });
    }

    function target(group, from, key) {
        var all = itemsOf(group), on = enabled(all);
        var at = on.indexOf(from);
        var rtl = getComputedStyle(group).direction === 'rtl';
        if (key === 'ArrowRight') return on[at + (rtl ? -1 : 1)] || null;
        if (key === 'ArrowLeft') return on[at + (rtl ? 1 : -1)] || null;
        if (key === 'ArrowDown') return across(all, from, true);
        if (key === 'ArrowUp') return across(all, from, false);
        var row = rowOf(all, from);
        if (key === 'Home') return row[rtl ? row.length - 1 : 0] || null;
        if (key === 'End') return row[rtl ? 0 : row.length - 1] || null;
        return null;
    }

    document.addEventListener('keydown', function (e) {
        if (ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
        if (!/^(Arrow(Left|Right|Up|Down)|Home|End)$/.test(e.key)) return;
        var from = e.target instanceof Element ? e.target.closest(ITEM) : null;
        var group = from ? groupOf(from) : null;
        if (!group) return;
        // At the edge of the grid there is nowhere to go, and the key goes on to the page.
        var next = target(group, from, e.key);
        if (!next) return;
        e.preventDefault();
        rove(group, next);
        next.focus();
    });

    document.addEventListener('focusin', function (e) {
        var from = e.target instanceof Element ? e.target.closest(ITEM) : null;
        var group = from ? groupOf(from) : null;
        if (group && !off(from)) rove(group, from);
    });

    var queued = false;
    function soon() {
        if (queued) return;
        queued = true;
        (window.queueMicrotask || setTimeout)(function () { queued = false; init(); });
    }

    function start() {
        init();
        if (typeof MutationObserver === 'function') {
            // A render that swaps the days or marks a different one chosen moves the stop.
            new MutationObserver(soon).observe(document.documentElement,
                { childList: true, subtree: true, attributes: true, attributeFilter: ['aria-pressed', 'disabled'] });
        }
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();

})(window.sednaUi);
