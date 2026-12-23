/* ── Moving a dialog by its header ───────────────────────────────────────────
   A window the reader puts out of the way: `data-movable` on a `dialog.modal`, floating or not.

     <dialog class="modal modal--sm modal--floating" data-modeless data-movable id="late">
       <div class="modal-header">
         <button type="button" data-move-handle aria-label="Move this window" class="…">…</button>
         …
       </div>

   A press on `.modal-header`, except on a control in it, drags the dialog. `data-move-handle` is a
   button the app writes in the header for the reader who has no pointer: the arrow keys move the
   dialog a step, Shift four steps, and Home puts it back; dragging it works too. Escape during a
   drag puts the dialog back where the drag began and closes nothing.

   Two properties on the dialog say where it is, `--move-x` and `--move-y`, in the dialog's own pixels
   from where the stylesheet puts it, and nothing else is written. It keeps them when it closes, so it opens where
   the reader left it. The header never leaves the window: its full height stays inside, and enough
   of its width to take hold of, checked again when the dialog opens and when the window resizes.

   NOT ONLY BY DRAGGING. `sednaUi.move.by(dialog, x, y)` moves one by pixels within the same bounds
   and `sednaUi.move.reset(dialog)` puts it back, for a button the app writes. `dialog` is the
   element or its id; both say whether it moved.

   SEVERAL AT ONCE. Each open `.modal--floating` carries `--float-index`, the lowest number no other
   open one has, and the stylesheet offsets it by that many steps.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var STEP = 16, KEEP = 48;
    var CONTROL = 'a[href], button, input, select, textarea, summary, label, [contenteditable]:not([contenteditable="false"]), [tabindex]';

    function dialogOf(ref) {
        var d = typeof ref === 'string' ? document.getElementById(ref) : ref;
        return d instanceof Element && d.matches('dialog.modal[data-movable]') ? d : null;
    }

    function at(d) {
        return {
            x: parseFloat(d.style.getPropertyValue('--move-x')) || 0,
            y: parseFloat(d.style.getPropertyValue('--move-y')) || 0
        };
    }

    // Moves `d` to `x`, `y`, or as near as keeps its header in the window. False when it stays put.
    function place(d, x, y) {
        var was = at(d), head = (d.querySelector('.modal-header') || d).getBoundingClientRect();
        if (d.open && head.width) {
            // The header is measured as it is drawn, which under a CSS zoom is not the dialog's own pixels.
            var root = document.documentElement, keep = Math.min(KEEP, head.width), z = ui._.zoomOf(d);
            var dx = Math.max(keep - head.right, Math.min(root.clientWidth - keep - head.left, (x - was.x) * z));
            var dy = Math.max(-head.top, Math.min(root.clientHeight - head.bottom, (y - was.y) * z));
            x = was.x + dx / z;
            y = was.y + dy / z;
        }
        x = Math.round(x);
        y = Math.round(y);
        if (x === was.x && y === was.y) return false;
        d.style.setProperty('--move-x', x + 'px');
        d.style.setProperty('--move-y', y + 'px');
        return true;
    }

    function reset(d) {
        var was = at(d);
        d.style.removeProperty('--move-x');
        d.style.removeProperty('--move-y');
        return was.x !== 0 || was.y !== 0;
    }

    ui.move = {
        by: function (ref, x, y) {
            var d = dialogOf(ref);
            if (!d) return false;
            var was = at(d);
            return place(d, was.x + (Number(x) || 0), was.y + (Number(y) || 0));
        },
        reset: function (ref) {
            var d = dialogOf(ref);
            return d ? reset(d) : false;
        }
    };

    /* ── The pointer ──────────────────────────────────────────────────────── */

    var drag = null;

    document.addEventListener('pointerdown', function (e) {
        // Control and a click is a Mac's secondary click.
        if (drag || e.button !== 0 || e.ctrlKey || e.defaultPrevented || !(e.target instanceof Element)) return;
        var head = e.target.closest('.modal-header');
        var d = head ? dialogOf(head.closest('dialog')) : null;
        if (!d || !d.open) return;
        if (!e.target.closest('[data-move-handle]')) {
            var control = e.target.closest(CONTROL);
            if (control && head.contains(control)) return;
        }
        var from = at(d);
        drag = { d: d, id: e.pointerId, x: e.clientX, y: e.clientY, from: from, zoom: ui._.zoomOf(d) };
        try { head.setPointerCapture(e.pointerId); } catch (err) { /* the pointer has gone already */ }
    });

    document.addEventListener('pointermove', function (e) {
        if (!drag || e.pointerId !== drag.id) return;
        if (!drag.d.isConnected) { drag = null; return; }
        place(drag.d, drag.from.x + (e.clientX - drag.x) / drag.zoom, drag.from.y + (e.clientY - drag.y) / drag.zoom);
    });

    function end(e) { if (drag && e.pointerId === drag.id) drag = null; }
    document.addEventListener('pointerup', end);
    document.addEventListener('pointercancel', end);

    /* ── The keyboard ─────────────────────────────────────────────────────── */

    // Capture, so a drag's Escape is taken before the dialog's own.
    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || !drag || ui._.composing(e)) return;
        e.preventDefault();
        e.stopPropagation();
        var was = drag;
        drag = null;
        place(was.d, was.from.x, was.from.y);
    }, true);

    var KEYS = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey || !(e.target instanceof Element) || ui._.composing(e)) return;
        if (!e.target.closest('[data-move-handle]')) return;
        var d = dialogOf(e.target.closest('dialog'));
        if (!d) return;
        if (e.key === 'Home') {
            e.preventDefault();
            reset(d);
            return;
        }
        var way = KEYS[e.key];
        if (!way) return;
        e.preventDefault();
        var step = e.shiftKey ? 4 * STEP : STEP, was = at(d);
        place(d, was.x + way[0] * step, was.y + way[1] * step);
    });

    /* ── Opening, and the window changing size ────────────────────────────── */

    function index(d) {
        var taken = Object.create(null), others = document.querySelectorAll('dialog.modal--floating[open]');
        for (var i = 0; i < others.length; i++) {
            if (others[i] !== d) taken[others[i].style.getPropertyValue('--float-index') || '0'] = true;
        }
        var n = 0;
        while (taken[n]) n++;
        if (n) d.style.setProperty('--float-index', String(n));
        else d.style.removeProperty('--float-index');
    }

    function settle(d) {
        if (!dialogOf(d)) return;
        var now = at(d);
        place(d, now.x, now.y);
    }

    function opened(d) {
        if (d.tagName !== 'DIALOG') return;
        if (!d.open) {
            // Closed under the pointer, by a timer or a render: opened again, it is not still held.
            if (drag && drag.d === d) drag = null;
            return;
        }
        if (d.matches('.modal--floating')) index(d);
        settle(d);
    }

    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) opened(records[i].target);
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['open'], subtree: true });

    // One the server rendered open never had its attribute change.
    function openedAlready() {
        document.querySelectorAll('dialog.modal[data-movable][open], dialog.modal--floating[open]').forEach(opened);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', openedAlready);
    else openedAlready();

    window.addEventListener('resize', function () {
        document.querySelectorAll('dialog.modal[data-movable][open]').forEach(settle);
    });

})(window.sednaUi);
