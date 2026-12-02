/* ── Toolbars, delegated ─────────────────────────────────────────────────────
   Every element with role="toolbar" is one tab stop, and the arrow keys move between
   its controls: the keyboard half of the toolbar pattern, which the role promises and
   markup cannot give. Nothing is added to the markup.

     <div class="chat-actions" role="toolbar" aria-label="Message actions">
       <button class="btn btn--icon" type="button" aria-label="Copy">…</button>
       <button class="btn btn--icon" type="button" aria-label="Retry">…</button>
     </div>

   · Tab enters the toolbar on the control last used — the first, to begin with — and
     leaves it on the next Tab: the other controls carry tabindex="-1", which this
     writes and keeps, so a render the app makes does not need to know of it.
   · Left and Right move to the next and the previous control, wrapping at the ends and
     mirrored right to left; with aria-orientation="vertical" it is Up and Down instead.
     Home and End go to the first and the last.
   · Alt, Ctrl and Meta with a key are the browser's and are left alone.
   · A control that keeps the arrow keys for itself — a text field, a slider, a list —
     keeps them, and a key it cannot use at the end of its text leaves the toolbar.
   · A disabled control, one that is not shown — `hidden`, `aria-hidden`, `display: none`,
     `visibility: hidden`, however the app hides it — and a control inside a menu, a popover or
     a dialog the toolbar holds are not stops. An `aria-disabled` one is: it can be
     reached and says why it does nothing.
   · There is always one stop. When the control holding it is disabled, hidden or removed — an
     undo button does all three — the stop moves to the first control that can take it, as the
     toolbar changes: its children, and the `disabled`, `hidden`, `aria-hidden`, `class` and
     `style` of what is inside it are watched — the last two only on a control or on what holds one.

   A rich-text editor's toolbar is the editor's own and is left to 44-editor.js. The
   selection toolbar (22-selection.js) uses `ui._.toolbar.items` for the control it
   opens on and takes its arrows from here.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var BAR = '[role="toolbar"]';
    var CONTROL = 'button, [href], input:not([type="hidden"]), select, textarea, summary, [role="button"], [tabindex]';
    // What a toolbar holds that is not part of its row: the list a button opens.
    var OWN = '.menu, [role="menu"], [popover], dialog, ' + BAR;

    var kept = new WeakMap();      // the stop last used in each toolbar
    var watched = new WeakSet();   // the toolbars being watched for a change in their controls
    var pending = new Set();       // toolbars to settle once the change in hand is done

    /* A rich-text editor draws its own toolbar and keeps its own keys. */
    function owned(bar) { return !!bar.closest('[data-editor]'); }

    function inRow(bar, el) {
        for (var p = el.parentElement; p && p !== bar; p = p.parentElement) {
            if (p.matches(OWN)) return false;
        }
        return true;
    }

    /* The controls of `bar` that are stops: in order, not disabled, not nested in a list
       of their own. `shown` leaves out one that is not rendered, as a key can only land on
       what is there. */
    function items(bar, shown) {
        var out = [], all = bar.querySelectorAll(CONTROL);
        for (var i = 0; i < all.length; i++) {
            var c = all[i];
            if (c.disabled || !inRow(bar, c)) continue;
            if (shown !== false && (!c.getClientRects().length || c.closest('[aria-hidden="true"]') || getComputedStyle(c).visibility === 'hidden')) continue;
            out.push(c);
        }
        return out;
    }

    function setStop(bar, stop) {
        var all = items(bar, false);
        for (var i = 0; i < all.length; i++) {
            var on = all[i] === stop;
            if (on) { if (all[i].getAttribute('tabindex') !== '0') all[i].setAttribute('tabindex', '0'); }
            else if (all[i].getAttribute('tabindex') !== '-1') all[i].setAttribute('tabindex', '-1');
        }
        kept.set(bar, stop);
    }

    /* One stop in `bar`: the one last used while it is still there, else the first. */
    function rove(bar) {
        if (owned(bar)) return;
        watch(bar);
        var list = items(bar), last = kept.get(bar);
        var stop = last && list.indexOf(last) !== -1 ? last : list[0];
        // A toolbar whose controls are all hidden for now — message actions that show on hover —
        // still has one stop, so they are not all tabbable the moment they appear.
        if (!stop) {
            var all = items(bar, false);
            stop = last && all.indexOf(last) !== -1 ? last : all[0];
        }
        if (stop) setStop(bar, stop);
    }

    /* A toolbar's controls change under it — disabled, hidden, taken away — and the stop has
       to follow, or every control is left at -1 and Tab cannot enter. Changes arrive together,
       so each toolbar settles once. The tab stops are written outside the filter, so this
       does not hear itself. */
    function changes(r) {
        if (r.type !== 'attributes') return true;
        if (r.attributeName !== 'class' && r.attributeName !== 'style') return true;
        var t = r.target;
        return t.nodeType === 1 && (t.matches(CONTROL) || !!t.querySelector(CONTROL));
    }

    function watch(bar) {
        if (watched.has(bar)) return;
        watched.add(bar);
        new MutationObserver(function (records) {
            // A class or a style only changes a stop when it is on a control or on something that holds
            // one (a group a render hides); on an icon or a word inside a control it changes nothing.
            if (!records.some(changes)) return;
            pending.add(bar);
            Promise.resolve().then(function () {
                pending.forEach(function (b) { if (b.isConnected) rove(b); });
                pending.clear();
            });
        }).observe(bar, {
            childList: true, subtree: true, attributes: true,
            attributeFilter: ['disabled', 'hidden', 'aria-hidden', 'class', 'style']
        });
    }

    function roveAll(root) {
        var scope = root && root.querySelectorAll ? root : document;
        var bars = scope.querySelectorAll(BAR);
        for (var i = 0; i < bars.length; i++) rove(bars[i]);
        if (scope !== document && scope.matches && scope.matches(BAR)) rove(scope);
        var holder = scope !== document && scope.closest ? scope.closest(BAR) : null;
        if (holder) rove(holder);
    }

    ui._.toolbar = { items: items };

    document.addEventListener('focusin', function (e) {
        var bar = e.target instanceof Element ? e.target.closest(BAR) : null;
        if (!bar || owned(bar)) return;
        var list = items(bar);
        if (list.indexOf(e.target) !== -1) setStop(bar, e.target);
    });

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey) return;
        if (!(e.target instanceof Element)) return;
        var bar = e.target.closest(BAR);
        if (!bar || owned(bar)) return;
        var list = items(bar), at = list.indexOf(e.target);
        if (at < 0) return;

        var vertical = bar.getAttribute('aria-orientation') === 'vertical';
        var rtl = getComputedStyle(bar).direction === 'rtl';
        var next = vertical ? 'ArrowDown' : rtl ? 'ArrowLeft' : 'ArrowRight';
        var prev = vertical ? 'ArrowUp' : rtl ? 'ArrowRight' : 'ArrowLeft';
        var to = -1;
        if (e.key === next) to = at + 1;
        else if (e.key === prev) to = at - 1;
        else if (e.key === 'Home') to = 0;
        else if (e.key === 'End') to = list.length - 1;
        else return;

        // A field keeps its own keys; one it cannot use is not a move, nor a scroll of the page.
        if (ui._.keepsKeys(e.target)) {
            if (ui._.keyIdle(e.target, e.key)) e.preventDefault();
            return;
        }
        e.preventDefault();
        list[(to + list.length) % list.length].focus();
    });

    function start() {
        roveAll();
        // A toolbar that arrives later, or controls that arrive in one: childlist only.
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                var added = records[i].addedNodes;
                for (var j = 0; j < added.length; j++) {
                    if (added[j].nodeType === 1) roveAll(added[j]);
                }
            }
        }).observe(document.documentElement, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();

})(window.sednaUi);
