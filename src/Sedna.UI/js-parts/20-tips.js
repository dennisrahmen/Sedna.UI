/* ── Hover hints (data-tip) ──────────────────────────────────────────────────
   One floating bubble, driven by [data-tip] through delegation on document — so
   it covers content rendered after load (Blazor re-renders) with no re-wiring.
   The bubble is appended to <body> and fixed-positioned, so a card's or table's
   overflow never clips it (a pure-CSS ::after tooltip is clipped).

   The collapsed rail's labels are these hints: a rail link's `data-tip` names it, and
   is placed beside the icon, on the side the text runs to, unless it says otherwise.
   `data-tip-pos` takes `top`, `bottom`, `left` and `right`, which are physical, and
   `inline-start` and `inline-end`, which follow the trigger's direction.

   The bubble is hoverable, so a hint can be read and selected without it going away
   (WCAG 1.4.13): leaving the trigger gives a moment to reach it. While it shows, the
   trigger is `aria-describedby` the bubble, and the link is taken away with it. What the
   hint says is the app's text, and where it is the only carrier of content on an element
   a keyboard cannot reach, the app writes that content as text of its own.

   On touch there is no hover, so press and hold shows the hint instead — see the
   pointer handlers at the end.

   Over an open modal <dialog> the bubble would be painted under it, so it is a manual
   popover moved into the modal on top whenever it shows (ui._.layer, 00-layer.js). It
   goes when its trigger leaves the document — a render that replaced the element while
   it was hovered — and Escape dismisses it without closing the dialog it sits in.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui.tips = (function () {
        var tipEl = null, showTimer = null, current = null, leaveTimer = null, clearTimer = null, described = null;
        var owner = null;       // the element a hint placed with `at` belongs to
        var SHOW_DELAY = 130;   // ms — long enough not to flash on a passing cursor; `--tip-delay` on the trigger says otherwise
        var LEAVE_GRACE = 200;  // ms — to cross the gap between a trigger and its bubble
        var FADE = 250;         // ms — past the bubble's own fade, after which it is taken down

        var unwatch = null;
        function ensureEl() {
            if (!tipEl) {
                tipEl = document.createElement('div');
                tipEl.className = 'sedna-tip';
                tipEl.setAttribute('role', 'tooltip');
                tipEl.setAttribute('popover', 'manual');
                tipEl.id = 'sedna-tip';
                tipEl.addEventListener('mouseover', function () { clearTimeout(leaveTimer); });
                tipEl.addEventListener('mouseout', function (e) {
                    if (e.relatedTarget && (tipEl.contains(e.relatedTarget) || (current && current.contains(e.relatedTarget)))) return;
                    leaveSoon();
                });
            }
            clearTimeout(clearTimer);
            tipEl.inert = false;
            // Into the modal on top, if one is open, and above it.
            ui._.layer.raise(tipEl);
            return tipEl;
        }

        function trigger(t) {
            if (!t || !t.closest) return null;
            var el = t.closest('[data-tip]');
            if (!el) return null;
            // Optional app gate — e.g. a guided tour suppressing hints outside
            // the live step. Set sednaUi.tips.gate = function (el) { … }.
            if (typeof api.gate === 'function' && !api.gate(el)) return null;
            // Off altogether — the reader switched hints off in the app's settings.
            // The C# form of the gate, since a predicate does not cross into C#.
            if (api.enabled === false) return null;
            return el;
        }

        // True when the trigger, or anything inside it, is narrower than its own text
        // and clips the rest — a truncated label.
        function clipped(el) {
            var nodes = [el].concat(Array.prototype.slice.call(el.querySelectorAll('*')));
            for (var i = 0; i < nodes.length; i++) {
                var n = nodes[i];
                if (n.scrollWidth > n.clientWidth + 1 && getComputedStyle(n).overflowX !== 'visible') return true;
            }
            return false;
        }

        function place(el) {
            var tip = el.getAttribute('data-tip');
            if (!tip) return hide();
            // Redundant when the trigger's own visible text already spells out
            // the whole hint (innerText respects CSS visibility, so a hidden
            // label correctly counts as absent). Not when that text is cut off,
            // though: an ellipsis hides exactly the part the hint would give back.
            var vis = (el.innerText || '').trim();
            if (vis && vis.indexOf(tip) !== -1 && !clipped(el)) return hide();

            owner = null;
            put(tip, el.getBoundingClientRect(), side(el));
            link(el, tip);
            if (unwatch) unwatch();
            unwatch = ui._.layer.whenGone(el, function () { unwatch = null; if (current === el || held === el) { held = null; hide(); } });
        }

        // `data-tip-pos`, with the two logical sides turned into the physical one the trigger reads.
        function side(el) {
            var pos = el.getAttribute('data-tip-pos') || (el.closest('.sidebar') ? 'inline-end' : null);
            if (pos !== 'inline-start' && pos !== 'inline-end') return pos;
            var rtl = getComputedStyle(el).direction === 'rtl';
            return (pos === 'inline-end') !== rtl ? 'right' : 'left';
        }

        // The trigger is described by the bubble while it shows, unless its own name already says the
        // same: a rail link is named by its label and the hint is that label.
        function link(el, tip) {
            unlink();
            var name = (el.getAttribute('aria-label') || el.textContent || '').trim().replace(/\s+/g, ' ');
            if (name === tip.trim().replace(/\s+/g, ' ')) return;
            var ids = (el.getAttribute('aria-describedby') || '').split(/\s+/).filter(Boolean);
            if (ids.indexOf(tipEl.id) >= 0) return;
            ids.push(tipEl.id);
            el.setAttribute('aria-describedby', ids.join(' '));
            described = el;
        }

        function unlink() {
            if (!described) return;
            var ids = (described.getAttribute('aria-describedby') || '').split(/\s+/).filter(function (id) { return id && id !== 'sedna-tip'; });
            if (ids.length) described.setAttribute('aria-describedby', ids.join(' '));
            else described.removeAttribute('aria-describedby');
            described = null;
        }

        // The bubble, holding `text`, beside the viewport rectangle `r`.
        function put(text, r, preferred) {
            var box = ensureEl();
            box.textContent = text;
            // Measure at the origin with a settled width, then position.
            box.style.left = '0px';
            box.style.top = '0px';
            box.classList.add('sedna-tip--visible');

            var b = box.getBoundingClientRect();
            var pos = preferred || 'top';
            var gap = 8, m = 6, vw = window.innerWidth, vh = window.innerHeight;

            // The preferred side, else the one across from it, else below, else above: the first
            // with room, so the bubble never covers what it is about. With room on none of them
            // it is below or above, whichever has more.
            var room = { top: r.top, bottom: vh - r.bottom, left: r.left, right: vw - r.right };
            var across = { top: 'bottom', bottom: 'top', left: 'right', right: 'left' };
            if (!across[pos]) pos = 'top';
            var fits = function (side) {
                return room[side] >= (side === 'left' || side === 'right' ? b.width : b.height) + gap + m;
            };
            pos = [pos, across[pos], 'bottom', 'top'].filter(fits)[0] || (room.bottom >= room.top ? 'bottom' : 'top');

            var x, y;
            if (pos === 'left')        { x = r.left - b.width - gap; y = r.top + r.height / 2 - b.height / 2; }
            else if (pos === 'right')  { x = r.right + gap;          y = r.top + r.height / 2 - b.height / 2; }
            else if (pos === 'bottom') { x = r.left + r.width / 2 - b.width / 2; y = r.bottom + gap; }
            else                       { x = r.left + r.width / 2 - b.width / 2; y = r.top - b.height - gap; }

            // Keep the whole bubble inside the viewport.
            x = Math.max(m, Math.min(x, vw - b.width - m));
            y = Math.max(m, Math.min(y, vh - b.height - m));
            // The bubble's own pixels, which are not the viewport's inside a zoomed dialog.
            var z = ui._.zoomOf(box);
            box.style.left = Math.round(x / z) + 'px';
            box.style.top = Math.round(y / z) + 'px';
        }

        function show(el) {
            if (current === el) return;   // already showing / queued for this one
            current = el;
            clearTimeout(showTimer);
            showTimer = setTimeout(function () { if (current === el) place(el); },
                ui._.msOf(getComputedStyle(el).getPropertyValue('--tip-delay'), SHOW_DELAY));
        }

        function hide() {
            current = null;
            owner = null;
            clearTimeout(showTimer);
            clearTimeout(leaveTimer);
            if (unwatch) { unwatch(); unwatch = null; }
            unlink();
            if (!tipEl || !tipEl.classList.contains('sedna-tip--visible')) return;
            tipEl.classList.remove('sedna-tip--visible');
            // Out of the accessibility tree and the pointer's reach at once; its text and its
            // popover go when the fade has run, so a hidden bubble holds nothing to be read.
            tipEl.inert = true;
            clearTimeout(clearTimer);
            clearTimer = setTimeout(function () {
                if (tipEl.classList.contains('sedna-tip--visible')) return;
                tipEl.textContent = '';
                if (tipEl.matches(':popover-open')) tipEl.hidePopover();
            }, FADE);
        }

        // Leaving the trigger: a moment to reach the bubble before it goes.
        function leaveSoon() {
            clearTimeout(leaveTimer);
            leaveTimer = setTimeout(hide, LEAVE_GRACE);
        }
        // Dismissible without moving the pointer or the focus (WCAG 1.4.13). Inside an open
        // dialog or popover the press is taken, so the container the hint sits in stays
        // open and the next Escape closes it. Anywhere else the press goes on as well: a
        // graph, a combo or a menu that clears something on Escape still hears it.
        document.addEventListener('keydown', function (e) {
            if (e.key !== 'Escape' || !tipEl || !tipEl.classList.contains('sedna-tip--visible')) return;
            hide();
            var t = e.target instanceof Element ? e.target : null;
            if (t && t.closest('dialog[open], :popover-open')) {
                e.preventDefault();
                e.stopPropagation();
            }
        }, true);

        document.addEventListener('mouseover', function (e) {
            var el = trigger(e.target);
            if (el) { clearTimeout(leaveTimer); show(el); }
        });
        document.addEventListener('mouseout', function (e) {
            var el = trigger(e.target);
            if (!el || el !== current) return;
            // Ignore moves that stay inside the same trigger (e.g. onto its icon).
            if (e.relatedTarget && (el.contains(e.relatedTarget) || (tipEl && tipEl.contains(e.relatedTarget)))) return;
            leaveSoon();
        });
        document.addEventListener('focusin', function (e) {
            var el = trigger(e.target);
            // Only the keyboard's focus: a click focuses its button too, and would show
            // the hint the press is about to dismiss.
            if (el && ui._.keyboardFocus(el)) { current = el; place(el); }   // no delay for keyboard focus
        });
        // A hint placed with `at` stays while the focus or the press is its owner's: a tap on a
        // chart shows the hint first, and the browser sends its mousedown and moves the focus after.
        function owned(node) { return !!owner && node instanceof Node && owner.contains(node); }
        document.addEventListener('focusout', function (e) {
            if (!owned(e.relatedTarget)) hide();
        });
        document.addEventListener('mousedown', function (e) {
            if (tipEl && e.target instanceof Node && tipEl.contains(e.target)) return;   // selecting the hint's text
            if (owned(e.target)) return;
            if (!held) hide();   // a click dismisses its own hint; a long press is showing it
        });

        /* Touch has no hover, so a hint would never appear at all. Press and hold
           shows it, as the platform shows a link's address: the trigger's own action
           does not fire — the click that follows a long press is swallowed — and the
           hint stays a moment after the finger lifts, so it can be read with the
           finger out of the way. A tap is unchanged, because the hold is `ui._.hold`,
           longer than any tap — the same hold that lifts a drag item in 26-drag.js. */
        var HOLD = ui._.hold, LINGER = 1500;
        var holdTimer = null, held = null, lingerTimer = null, pressGuard = ui._.clickGuard();

        function release() {
            clearTimeout(holdTimer);
            holdTimer = null;
            if (!held) return;
            var el = held;
            held = null;
            clearTimeout(lingerTimer);
            lingerTimer = setTimeout(function () { if (current === el) hide(); }, LINGER);
        }

        document.addEventListener('pointerdown', function (e) {
            if (e.pointerType !== 'touch') return;
            var el = trigger(e.target);
            if (!el) return;
            clearTimeout(holdTimer);
            holdTimer = setTimeout(function () {
                held = el;
                pressGuard.arm();
                current = el;
                place(el);
            }, HOLD);
        }, true);
        document.addEventListener('pointerup', release, true);
        document.addEventListener('pointercancel', release, true);
        document.addEventListener('pointermove', function (e) {
            // A finger that moves is scrolling, not holding.
            if (e.pointerType === 'touch' && holdTimer && !held) { clearTimeout(holdTimer); holdTimer = null; }
        }, true);
        // The press that showed the hint is not also the press that acts.
        document.addEventListener('click', function (e) {
            if (!pressGuard.take()) return;
            e.preventDefault();
            e.stopPropagation();
        }, true);
        document.addEventListener('contextmenu', function (e) {
            if (held || holdTimer) e.preventDefault();
        });
        window.addEventListener('scroll', hide, true);   // capture: any scroll container
        window.addEventListener('resize', hide);

        var api = {
            gate: null,
            enabled: true,
            hide: hide,
            /* The same bubble for something that is not an element — a record drawn on
               the graph's canvas. `rect` is in viewport pixels ({ left, top, right,
               bottom, width, height }, as getBoundingClientRect returns); `pos` is
               top, bottom, left or right, and flips like data-tip-pos. Shows at once:
               the caller has already decided the pointer is resting. `hide()` takes it
               down, and so does the next hint anywhere on the page. `of` is the element the
               hint belongs to: a press or the focus inside it leaves the hint standing. */
            at: function (rect, text, pos, of) {
                if (!text || !rect || api.enabled === false) return hide();
                current = null;
                owner = of || null;
                unlink();
                clearTimeout(showTimer);
                clearTimeout(leaveTimer);
                put(String(text), rect, pos);
            },
            // A boolean, where the gate is a function: what an app holds in C#.
            setEnabled: function (on) {
                api.enabled = on !== false;
                if (!api.enabled) hide();
            }
        };
        return api;
    })();

})(window.sednaUi);
