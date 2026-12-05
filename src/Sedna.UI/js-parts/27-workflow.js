/* ── Workflow, follow the step at work ──────────────────────────────────────────
   Opt-in wiring for a .workflow wider than its container, so the step at work stays
   in view while a run moves on:

     <ol class="workflow" data-follow>…</ol>

   The step at work is the last step marked running, else the last one waiting, else
   the first one marked next. When that changes — a render rewrites a data-state, or
   adds steps — the diagram scrolls until the step's node is in the middle, or as near
   as the diagram can scroll: sideways across, and down as well in a diagram run top to
   bottom in a box of fixed height. Only the diagram moves, never the page.

   Following is the same mode as an output pane's, and the reader's to break. Scrolling
   the diagram until the step at work is out of view releases it; scrolling it back
   into view takes it up again. While it is released the diagram carries
   data-follow-paused, and `sedna-follow` fires on each change with
   `detail.following`. A `data-workflow-follow` button brings the step back and
   follows again — the diagram is the one its `aria-controls` names, or the nearest
   following diagram around the button.

   The app owns whether a diagram follows at all: `data-follow` is the switch, and
   adding it again jumps to the step at work.

   The scroll is smooth unless the reader asked for reduced motion. Only a scroll that
   is not this part's own can release following: this part marks the scrolls it makes
   itself, until the browser reports each one ended.

   Out of view. Each part of a diagram — a step, a fork, a loop — that is well out of
   view carries

     data-workflow-away   68-workflow.css lets the browser skip rendering it

   until it comes back. Whenever anything in a diagram moves the browser repaints the
   whole of it, so this is what keeps a run of hundreds of steps as cheap to watch as
   a short one. The margin is half the view on every side, so a part at the edge — and
   the wire it draws into the gap before it — is always drawn. It is an attribute an
   app never renders, so a Blazor re-render leaves it be. Nothing here is a public
   member.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var STATE = '_sednaWorkflow';
    var PAUSED = 'data-follow-paused';
    // How long a smooth scroll gets to start moving before it is landed at once.
    var LAND = 1000;

    function stepAtWork(canvas) {
        var running = canvas.querySelectorAll('.workflow-step[data-state="running"]');
        if (running.length) return running[running.length - 1];
        var waiting = canvas.querySelectorAll('.workflow-step[data-state="waiting"]');
        if (waiting.length) return waiting[waiting.length - 1];
        return canvas.querySelector('.workflow-step[data-state="next"]');
    }

    function nodeOf(step) {
        return step.querySelector(':scope > .workflow-node, :scope > .workflow-end') || step;
    }

    /* "In view" is the node's middle inside what the diagram shows: a reader who nudges
       the diagram a little is still watching the step. Both ways, because a diagram run
       top to bottom in a box of fixed height scrolls down rather than across. */
    function inView(canvas, step) {
        var box = canvas.getBoundingClientRect();
        var node = nodeOf(step).getBoundingClientRect();
        var x = node.left + node.width / 2, y = node.top + node.height / 2;
        return x >= box.left && x <= box.right && y >= box.top && y <= box.bottom;
    }

    function setFollowing(canvas, following) {
        var state = canvas[STATE];
        if (!state) return;
        var enabled = canvas.hasAttribute('data-follow');
        var changed = state.following !== following;
        state.following = following;
        canvas.toggleAttribute(PAUSED, enabled && !following);
        if (!changed || !enabled) return;
        canvas.dispatchEvent(new CustomEvent('sedna-follow', {
            bubbles: true,
            detail: { following: following }
        }));
    }

    /* Whose scroll it is is decided by what the diagram can know. This part marks the scroll it makes, with the
       place it sent the diagram to; a scroll event is its own while the diagram is going to that place, each one
       nearer than the last, and the reader's when it moves away from it or comes with the diagram already there.
       The mark comes down at that scroll's `scrollend`, when this part scrolls again, when the diagram is no
       longer drawn, and when the reader's input that can move it arrives — a wheel that turns the way the
       diagram can go, a finger dragging, a key that scrolls it. A scroll that goes nowhere, or less than a pixel,
       is not marked, because no browser reports its end. Nothing is held for an input that moves nothing: a Tab
       out, a press released elsewhere or a wheel the app cancelled leave nothing behind. */
    var SCROLL_KEYS = { ArrowLeft: 1, ArrowRight: 1, ArrowUp: 1, ArrowDown: 1, PageUp: 1, PageDown: 1, Home: 1, End: 1, ' ': 1 };

    // The positions the diagram can be scrolled to, in the diagram's own direction.
    function rangeOf(canvas) {
        var maxX = canvas.scrollWidth - canvas.clientWidth, maxY = canvas.scrollHeight - canvas.clientHeight;
        var rtl = getComputedStyle(canvas).direction === 'rtl';
        return { x0: rtl ? -maxX : 0, x1: rtl ? 0 : maxX, y0: 0, y1: maxY };
    }

    function centre(canvas, smooth) {
        var state = canvas[STATE];
        var step = stepAtWork(canvas);
        if (!state || !step) return;
        var box = canvas.getBoundingClientRect();
        var node = nodeOf(step).getBoundingClientRect();
        // The rects are in the viewport's pixels and the scroll offset is in the diagram's
        // own, so under a CSS `zoom` on it or above it — the way a wall screen is scaled —
        // the distance is divided back by that zoom, or the step overshoots by its factor.
        var zoom = ui._.zoomOf(canvas);   // the zoom between the diagram's own pixels and the viewport's
        var dx = ((node.left + node.width / 2) - (box.left + box.width / 2)) / zoom;
        var dy = ((node.top + node.height / 2) - (box.top + box.height / 2)) / zoom;
        var smoothly = smooth && !ui._.reducedMotion();
        var left = canvas.scrollLeft, top = canvas.scrollTop;
        // Where it can go, in the direction the diagram runs: scrollLeft is 0 to the most in a left-to-right
        // diagram and the most negative to 0 in a right-to-left one. A diagram that cannot scroll one way is
        // held where it is that way.
        var range = rangeOf(canvas);
        var toX = Math.min(Math.max(left + dx, range.x0), range.x1);
        var toY = Math.min(Math.max(top + dy, range.y0), range.y1);
        clearTimeout(state.land);
        // A scroll that goes nowhere, or less than a pixel, has no scrollend to take the mark down — a
        // browser does not report one for it — so it is not marked and not made.
        if (Math.abs(toX - left) <= 1 && Math.abs(toY - top) <= 1) { state.own = null; return; }
        state.own = { x: toX, y: toY, d: Math.hypot(toX - left, toY - top) };
        // To a place, not by an amount: a smooth scrollBy adds onto one still under way, so
        // a burst of changes would overshoot by the sum of them.
        canvas.scrollTo({ left: left + dx, top: top + dy, behavior: smoothly ? 'smooth' : 'auto' });
        if (!smoothly) return;
        // A smooth scroll runs on animation frames, and a tab that is not being painted
        // gets none: one that has not moved by now is landed at once.
        state.land = setTimeout(function () {
            if (canvas.scrollLeft === left && canvas.scrollTop === top) { state.own = null; centre(canvas, false); }
        }, LAND);
    }

    function bind(canvas) {
        if (canvas[STATE]) return;
        var state = canvas[STATE] = { following: true, own: null, wheel: null, queued: 0, land: 0 };

        function judge() {
            var step = stepAtWork(canvas);
            setFollowing(canvas, !step || inView(canvas, step));
        }
        // Whether this scroll is the one this part made. It is, while the diagram is going to the place it was
        // sent to: each scroll event is nearer to it than the one before. One that moves away from it, or that
        // comes while the diagram already rests there, is the reader's — a drag on an overlay scrollbar, a
        // focus that scrolls, a selection that is dragged past the edge — whatever input made it.
        function mine() {
            var o = state.own;
            if (!o) return false;
            if (state.wheel) {
                var w = state.wheel;
                state.wheel = null;
                if (!w.defaultPrevented) { state.own = null; return false; }
            }
            var d = Math.hypot(o.x - canvas.scrollLeft, o.y - canvas.scrollTop);
            if (d > Math.max(o.d, 1) + 0.5) { state.own = null; return false; }
            o.d = d;
            return true;
        }
        // A wheel is the reader's when it can move the diagram the way it turns — across, or with shift down a
        // diagram that runs across — and is taken at the next scroll, once the app has had its say: a wheel it
        // cancels moves nothing. A finger drags it, and a key that scrolls moves it, where the diagram has room.
        function room(dx, dy) {
            var r = rangeOf(canvas), x = canvas.scrollLeft, y = canvas.scrollTop;
            return (dx < 0 && x > r.x0 + 0.5) || (dx > 0 && x < r.x1 - 0.5) || (dy < 0 && y > r.y0 + 0.5) || (dy > 0 && y < r.y1 - 0.5);
        }
        canvas.addEventListener('wheel', function (e) {
            if (!state.own) return;
            var across = e.shiftKey && !e.deltaX;
            if (room(across ? e.deltaY : e.deltaX, across ? 0 : e.deltaY)) state.wheel = e;
        }, { passive: true });
        canvas.addEventListener('touchmove', function () { if (state.own) state.own = null; }, { passive: true });
        canvas.addEventListener('keydown', function (e) {
            if (!state.own || !SCROLL_KEYS[e.key]) return;
            var r = rangeOf(canvas);
            if (r.x1 - r.x0 > 0.5 || r.y1 - r.y0 > 0.5) state.own = null;
        });

        canvas.addEventListener('scroll', function () { if (!mine()) judge(); });
        // The end of the scrolling is the last look at where it left the diagram, and takes the mark down.
        canvas.addEventListener('scrollend', function () {
            if (mine()) state.own = null;
            else judge();
        });
        // A diagram that is no longer drawn gets no scrolling and no end to it.
        new ResizeObserver(function () { if (!canvas.clientWidth && !canvas.clientHeight) state.own = null; }).observe(canvas);

        // One render rewrites several states at once — the step that finished and the
        // one that started — so the scroll waits for the last of them.
        new MutationObserver(function () {
            if (!canvas.hasAttribute('data-follow') || !state.following) return;
            clearTimeout(state.queued);
            state.queued = setTimeout(function () { centre(canvas, true); }, 0);
        }).observe(canvas, { subtree: true, childList: true, attributes: true, attributeFilter: ['data-state'] });

        // Opens on the step at work. A diagram that fits has nowhere to scroll to.
        centre(canvas, false);
    }

    function follow(canvas) {
        if (!canvas) return;
        bind(canvas);
        setFollowing(canvas, true);
        centre(canvas, true);
    }

    ui.workflow = {
        /* Brings the step at work into view and follows again — for a button, and for
           an app that changes states the observer cannot see. */
        follow: follow,

        /* Whether the step at work is in view, or there is none. */
        isFollowing: function (canvas) {
            if (!canvas) return false;
            var step = stepAtWork(canvas);
            return !step || inView(canvas, step);
        }
    };

    function canvasFor(button) {
        var id = button.getAttribute('aria-controls');
        if (id) return document.getElementById(id);
        for (var el = button.parentElement; el; el = el.parentElement) {
            var found = el.querySelector('.workflow[data-follow]');
            if (found) return found;
        }
        return null;
    }

    document.addEventListener('click', function (e) {
        var button = e.target && e.target.closest ? e.target.closest('[data-workflow-follow]') : null;
        if (!button) return;
        var canvas = canvasFor(button);
        if (!canvas) return;
        e.preventDefault();
        follow(canvas);
    });

    function bindAll(root) {
        var found = (root || document).querySelectorAll('.workflow[data-follow]');
        for (var i = 0; i < found.length; i++) bind(found[i]);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () { bindAll(document); });
    } else {
        bindAll(document);
    }

    // A diagram rendered later is picked up here, and the app switching `data-follow`
    // off and on again is seen by the same observer.
    new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
            var record = records[i];
            if (record.type === 'attributes') {
                var canvas = record.target;
                if (!canvas.matches || !canvas.matches('.workflow')) continue;
                var on = canvas.hasAttribute('data-follow');
                if (on && record.oldValue !== null) continue;
                if (on) follow(canvas);
                else canvas.removeAttribute(PAUSED);
                continue;
            }
            var added = record.addedNodes;
            for (var j = 0; j < added.length; j++) {
                if (added[j].nodeType !== 1) continue;
                if (added[j].matches && added[j].matches('.workflow[data-follow]')) bind(added[j]);
                bindAll(added[j]);
            }
        }
    }).observe(document.documentElement, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeOldValue: true,
        attributeFilter: ['data-follow']
    });

    // ── Out of view ──
    // Swept when what is in view can change — a scroll anywhere, a resize, a change
    // inside a diagram — and never while a diagram only sits there moving its light: an
    // observer of every part is checked again on every frame that paints.
    //
    // A part let go keeps the size it had, written on it as its `contain-intrinsic-size`: the
    // content box the browser last gave it — that property sets the content box, and the padding
    // is added around it — which is fractional, so a diagram with parts let go is exactly the
    // size it is with none. Only a diagram that changes size without the sweep having
    // done it — a media query, a font, a panel beside it, the root font size — has its own parts
    // brought back, and let go again at the size they have then.
    var AWAY = 'data-workflow-away';
    var KEPT = 'contain-intrinsic-size';
    var queued = false;
    // A diagram's border box as it was last seen.
    var seen = new WeakMap();
    // The diagrams observed. Gone from the page, unobserved.
    var diagrams = new Map();
    // The marks and the kept sizes are this script's own writes: what they cause is not looked at.
    var own = null;
    var rootSize = parseFloat(getComputedStyle(document.documentElement).fontSize);

    function sizeOf(entry) {
        var box = entry.borderBoxSize && entry.borderBoxSize[0];
        return box ? { w: box.inlineSize, h: box.blockSize } : { w: entry.contentRect.width, h: entry.contentRect.height };
    }

    var diagramWatch = new ResizeObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
            var now = sizeOf(entries[i]), was = seen.get(entries[i].target);
            seen.set(entries[i].target, now);
            if (was && (Math.abs(was.w - now.w) > 0.01 || Math.abs(was.h - now.h) > 0.01)) release(entries[i].target);
        }
    });

    // The content box a drawn part has, asked of the browser once and then let go of: it is what
    // `contain-intrinsic-size` sets, the padding and the border being added around it, and it is in
    // the part's own pixels, whatever zoom is above it. A part is only ever asked while it is drawn.
    var pending = new Set();
    var measure = new ResizeObserver(function (entries) {
        for (var i = 0; i < entries.length; i++) {
            var part = entries[i].target;
            measure.unobserve(part);
            pending.delete(part);
            var box = entries[i].contentBoxSize && entries[i].contentBoxSize[0];
            if (!part.isConnected || part.hasAttribute(AWAY) || !box) continue;
            part.style.setProperty(KEPT, box.inlineSize + 'px ' + box.blockSize + 'px');
            part.setAttribute(AWAY, '');
        }
        // What was let go may have come back into view meanwhile: the sweep says.
        soon();
    });

    function sweep(diagram) {
        var box = diagram.getBoundingClientRect();
        var vw = window.innerWidth, vh = window.innerHeight;
        // What can be seen of the diagram, with half the view again on every side.
        var left = Math.max(box.left, 0) - vw / 2, right = Math.min(box.right, vw) + vw / 2;
        var top = Math.max(box.top, 0) - vh / 2, bottom = Math.min(box.bottom, vh) + vh / 2;
        var items = diagram.children;
        for (var i = 0; i < items.length; i++) {
            var part = items[i];
            var gone = part.hasAttribute(AWAY);
            var r = part.getBoundingClientRect();
            // A part that has no size has not been drawn: the browser has none of it to keep, and
            // letting it go would fold it to nothing for good. It is left alone until it has one.
            if (r.width === 0 && r.height === 0 && !gone) continue;
            var away = r.right < left || r.left > right || r.bottom < top || r.top > bottom;
            if (gone === away) {
                // An app's render can rewrite the style attribute and take the kept size with it.
                if (gone && !part.style.getPropertyValue(KEPT)) { part.removeAttribute(AWAY); soon(); }
                continue;
            }
            if (away) {
                if (!pending.has(part)) { pending.add(part); measure.observe(part); }
                continue;
            }
            part.style.removeProperty(KEPT);
            part.removeAttribute(AWAY);
        }
        var mine = diagrams.get(diagram);
        if (mine) mine.takeRecords();
    }

    // What has left the page is let go of: a diagram's observers, and a part not yet measured.
    function forget() {
        diagrams.forEach(function (watch, diagram) {
            if (!diagram.isConnected) { diagramWatch.unobserve(diagram); watch.disconnect(); diagrams.delete(diagram); }
        });
        pending.forEach(function (part) {
            if (!part.isConnected) { measure.unobserve(part); pending.delete(part); }
        });
    }

    function sweepAll() {
        queued = false;
        var now = parseFloat(getComputedStyle(document.documentElement).fontSize);
        var rootChanged = now !== rootSize;
        rootSize = now;
        forget();
        var all = document.querySelectorAll('.workflow');
        for (var i = 0; i < all.length; i++) {
            if (!diagrams.has(all[i])) { diagrams.set(all[i], inside(all[i])); diagramWatch.observe(all[i]); }
            // Every size kept was in the old root size, whether or not the diagram's own box moved.
            if (rootChanged) release(all[i]);
            else sweep(all[i]);
        }
    }

    // A state that resizes a node, a part added or taken away, and an app's render of a part's style,
    // inside one diagram only. What the sweep writes is taken back from it.
    function inside(diagram) {
        var watch = new MutationObserver(function (records) {
            var again = false;
            for (var i = 0; i < records.length; i++) {
                var t = records[i].target;
                if (records[i].attributeName === 'style') {
                    // A part let go that has lost its kept size is brought back, and let go again at the size it then has.
                    if (t.hasAttribute && t.hasAttribute(AWAY) && !t.style.getPropertyValue(KEPT)) { t.removeAttribute(AWAY); again = true; }
                } else again = true;
            }
            watch.takeRecords();
            if (again) soon();
        });
        watch.observe(diagram, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-state', 'class', 'style'] });
        return watch;
    }

    // Two frames on, and a part with a size only: a part has to be drawn once before it is let go,
    // or the browser has no size of it to keep and it folds to nothing — at load, for a part just
    // added, and where the frames passed before the page painted it.
    function soon() {
        if (queued) return;
        queued = true;
        requestAnimationFrame(function () { requestAnimationFrame(sweepAll); });
    }

    // The parts of one diagram, brought back: they are let go again at the size they have now.
    function release(diagram) {
        var gone = diagram.querySelectorAll(':scope > [' + AWAY + ']');
        for (var i = 0; i < gone.length; i++) {
            gone[i].removeAttribute(AWAY);
            gone[i].style.removeProperty(KEPT);
        }
        var mine = diagrams.get(diagram);
        if (mine) mine.takeRecords();
        soon();
    }

    function inDiagram(node) {
        var el = node.nodeType === 1 ? node : node.parentElement;
        return !!(el && el.closest && (el.closest('.workflow') || el.querySelector('.workflow')));
    }

    function watchAll() {
        soon();
        document.addEventListener('scroll', soon, { capture: true, passive: true });
        window.addEventListener('resize', soon, { passive: true });
        // A diagram added to the page or taken away, and the root's own attributes — its font size. Nothing else on the
        // page is looked at: a diagram's own changes are watched on the diagram.
        own = new MutationObserver(function (records) {
            var added = false;
            for (var i = 0; i < records.length; i++) {
                if (records[i].removedNodes.length) forget();
                if (!added && [].some.call(records[i].addedNodes, inDiagram)) added = true;
            }
            if (added) soon();
        });
        own.observe(document.documentElement, { childList: true, subtree: true });
        new MutationObserver(soon).observe(document.documentElement, { attributes: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watchAll);
    else watchAll();

})(window.sednaUi);
