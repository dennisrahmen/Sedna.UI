/* ── Menus, delegated ────────────────────────────────────────────────────────
   Opt-in wiring for the .menu panel, so a plain HTML page (or a Razor page that
   would rather not hold the state) gets a working dropdown:

     <div class="menu-anchor">
       <button data-menu-toggle aria-expanded="false">Actions</button>
       <div class="menu" hidden>…</div>
     </div>

   The `hidden` attribute is the closed state, not a class: a panel that is
   `hidden` is out of the accessibility tree and out of the tab order, which a
   `display:none` class also achieves but an `opacity:0` one does not.

   Delegated from document, so a menu rendered by a later Blazor render works with
   nothing re-bound. A `.user-widget` takes the place of the `.menu-anchor` for the
   header's user menu: its `.user-trigger` carries `data-menu-toggle`. An app that holds
   the state of its menu itself, to have it open with scripting blocked, leaves the
   attribute off, and nothing here touches that menu.

   An open panel is raised into the top layer, so a panel it sits in — a popover, a drawer,
   a card that scrolls — cannot clip it or move it, whatever that panel's overflow,
   transform or containment. See `raise` below.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    // What holds a toggle and its panel.
    var HOLDER = '.menu-anchor, .user-widget';

    function panelOf(toggle) {
        var anchor = toggle.closest(HOLDER);
        return anchor ? anchor.querySelector('.menu') : null;
    }

    /* ── The top layer ─────────────────────────────────────────────────────
       A dropdown and a submenu are `position: fixed` and placed against their trigger, which
       an ancestor can still defeat: a `transform`, `filter` or `contain` makes it the
       containing block of everything fixed inside it, and its `overflow` then clips the
       panel — an inbox's submenu was cut at the inbox's edge. Nothing in the top layer can
       be clipped by what it sits in, so an open panel is put there: the script gives it
       `popover="manual"` and shows it, and the panel keeps the place CSS gave it, because
       the platform's own popover styles are undone for it (58-menu.css, `data-menu-raised`).
       `manual` leaves dismissing to this part, as before: a click outside, Escape and Tab
       close it here, and the platform's light dismiss never runs.

       A panel that is drawn in the flow — the sheet on a phone — is left where it is: the
       top layer would take it out of the flow it is drawn in. So is the user widget's: it is
       placed against the widget and not against an anchor, and nothing in a header clips it. */
    function raise(panel, open) {
        if (!panel) return;
        try {
            if (!open) {
                if (panel.hasAttribute('data-menu-raised') && panel.matches(':popover-open')) panel.hidePopover();
                return;
            }
            if (panel.hasAttribute('popover') && !panel.hasAttribute('data-menu-raised')) return;   // a menu at the pointer
            if (!panel.hasAttribute('data-menu-raised')) {
                if (getComputedStyle(panel).position === 'static') return;
                panel.setAttribute('data-menu-raised', '');
                panel.setAttribute('popover', 'manual');
            }
            if (getComputedStyle(panel).position === 'static') return;
            if (!panel.matches(':popover-open')) panel.showPopover();
        } catch (err) { /* the panel stays where it is */ }
    }

    function lower(panel) {
        var subs = panel.querySelectorAll('.menu-sub[data-menu-raised]');
        for (var i = 0; i < subs.length; i++) raise(subs[i], false);
        raise(panel, false);
        resetSubs(panel);
    }

    /* A closed menu forgets what held its submenus open. An item picked in a raised submenu hides
       it under the pointer, so no pointerout reaches the anchor to say the pointer has left: it
       would keep `data-hover` and the delay, and show the submenu open when the menu is opened again. */
    function resetSubs(panel) {
        var anchors = panel.querySelectorAll('.menu-sub-anchor');
        for (var i = 0; i < anchors.length; i++) {
            settle(anchors[i]);
            anchors[i].removeAttribute('data-hover');
            anchors[i].removeAttribute('data-open');
            anchors[i].removeAttribute('data-closed');
            syncSub(anchors[i]);
        }
        panel.removeAttribute('data-sub-waiting');
    }

    var watching = new WeakMap();   // an open menu -> stops watching for its toggle leaving

    function setOpen(toggle, panel, open) {
        if (watching.has(panel)) { watching.get(panel)(); watching.delete(panel); }
        if (!open) lower(panel);
        panel.hidden = !open;
        toggle.setAttribute('aria-expanded', String(open));
        if (open && !toggle.closest('.fab-dial') && !panel.matches('.user-widget > .menu')) raise(panel, true);
        if (open) startFilter(panel);
        // A render that removes the toggle of an open menu leaves the panel pointing at
        // nothing; it closes, as a hint does when its trigger goes.
        if (open && ui._.layer) {
            var toggleStays = ui._.layer.whenGone(toggle, function () { if (panel.isConnected) { lower(panel); panel.hidden = true; } });
            // And one that removes or replaces the open panel leaves a toggle that says it is open.
            var panelStays = ui._.layer.whenGone(panel, function () { toggle.setAttribute('aria-expanded', 'false'); });
            watching.set(panel, function () { toggleStays(); panelStays(); });
        }
    }

    function closeAll(except) {
        var toggles = document.querySelectorAll('[data-menu-toggle][aria-expanded="true"]');
        for (var i = 0; i < toggles.length; i++) {
            if (toggles[i] === except) continue;
            var panel = panelOf(toggles[i]);
            if (panel) setOpen(toggles[i], panel, false);
        }
    }

    /* On a phone a dropdown is a bottom sheet (58-menu.css), and the page above it is
       the panel's own ::before: a press there is on the panel element and outside its box,
       which is a press outside the menu. */
    function outside(panel, e) {
        var r = panel.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    }

    ui.menu = {
        // Closes every open menu. An app calls this after navigating, so a menu does
        // not survive into a back-navigation from the browser cache.
        closeAll: function () { closeAll(null); }
    };

    document.addEventListener('click', function (e) {
        var toggle = e.target.closest('[data-menu-toggle]');

        if (toggle) {
            var panel = panelOf(toggle);
            if (!panel) return;
            e.preventDefault();
            var open = toggle.getAttribute('aria-expanded') === 'true';
            // Only one menu open at a time: two panels overlapping is never wanted,
            // and the second one silently covers the first.
            closeAll(toggle);
            setOpen(toggle, panel, !open);
            return;
        }

        // A click inside a panel that is not on an item leaves it open; a click on
        // an item closes it, because the item did something.
        var item = e.target.closest('.menu-item');
        if (item && item.hasAttribute('data-menu-sub')) return;
        if (item) {
            var home = item.closest(HOLDER);
            var back = home ? home.querySelector('[data-menu-toggle]') : null;
            closeAll(null);
            // The panel the focus was in is hidden; it goes back to the control that opened it,
            // as it does on Escape and as a menu at the pointer does natively.
            if (back) setTimeout(function () {
                var at = document.activeElement;
                if (!at || at === document.body || !at.isConnected || at.closest('[hidden]')) {
                    back.focus({ preventScroll: true });
                }
            }, 0);
            return;
        }
        var menu = e.target.closest('.menu');
        if (menu && !(e.target === menu && outside(menu, e))) return;

        closeAll(null);
    });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || ui._.composing(e)) return;
        var sub = e.target instanceof Element ? e.target.closest('.menu-sub') : null;
        var opener = sub && sub.parentElement ? sub.parentElement.querySelector(':scope > [data-menu-sub]') : null;
        if (!opener) return;
        // Escape in a submenu closes that submenu and nothing above it: the press is taken
        // (defaultPrevented), and the handler for the dropdown below, like any other part, leaves a
        // taken Escape alone.
        e.preventDefault();
        closeSub(opener);
        opener.focus();
    });

    ui._.layer.onEscape(function (e) {
        var open = document.querySelector('[data-menu-toggle][aria-expanded="true"]');
        if (!open) return;
        // The Escape closed the menu, and nothing else: not a dialog or a drawer it is in.
        e.preventDefault();
        closeAll(null);
        // Focus goes back to the control that opened it. Without this, focus is left
        // on a node that has just been hidden and the next Tab starts from the top
        // of the document.
        open.focus();
    });

    /* ── Tab leaves a menu ─────────────────────────────────────────────────
       Each item is a Tab stop of its own, and the Tab or Shift+Tab that takes the focus out
       of an open menu closes it, as the WAI-ARIA menu pattern does: a dropdown, a menu at the
       pointer and a `.menu[popover]` a popovertarget button opened. The focus goes on where
       the key sent it — nothing is held back and nothing moved. A menu held by the app, with
       no `data-menu-toggle`, is the app's to close. */
    function outermost(el) {
        var menu = el.closest('.menu');
        for (var up = menu && menu.parentElement ? menu.parentElement.closest('.menu') : null; up;
            up = up.parentElement ? up.parentElement.closest('.menu') : null) menu = up;
        return menu;
    }

    function closeMenu(menu) {
        if (menu.hasAttribute('popover') && !menu.hasAttribute('data-menu-raised')) {
            if (menu.matches(':popover-open')) menu.hidePopover();
            return;
        }
        var anchor = menu.closest(HOLDER);
        var toggle = anchor ? anchor.querySelector('[data-menu-toggle]') : null;
        if (toggle && panelOf(toggle) === menu && toggle.getAttribute('aria-expanded') === 'true') setOpen(toggle, menu, false);
    }

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Tab' || e.defaultPrevented) return;
        var menu = e.target instanceof Element ? outermost(e.target) : null;
        if (!menu) return;
        // The focus moves as the key's own default action, which has run by the next task.
        setTimeout(function () {
            if (!menu.contains(document.activeElement)) closeMenu(menu);
        }, 0);
    });

    /* ── Moving through a menu with the keyboard ───────────────────────────
       Up and Down move between the items of the open menu that has the focus, Home and
       End, and the page keys, go to its ends; Right on a `[data-menu-sub]` item opens its submenu and enters
       it, Left in a submenu goes back to the item that opened it. Items that are
       disabled are passed over. */
    function items(menu) {
        return Array.prototype.filter.call(menu.querySelectorAll('.menu-item'), function (el) {
            return el.closest('.menu') === menu && !el.disabled && el.getAttribute('aria-disabled') !== 'true'
                && el.getClientRects().length > 0;
        });
    }

    function subOf(item) {
        var anchor = item.closest('.menu-sub-anchor');
        return anchor ? anchor.querySelector(':scope > .menu-sub') : null;
    }

    /* A submenu is open while the pointer or the focus is in its anchor, or the keyboard
       opened it, unless it was closed with the key and the focus has not left: CSS shows it,
       and this puts what is shown in the top layer and says so in aria-expanded. */
    function syncSub(anchor, inside) {
        var sub = anchor.querySelector(':scope > .menu-sub');
        if (!sub) return;
        // `inside`: an event on something in the anchor has just said the pointer or the focus is
        // there. :hover and :focus-within are not updated until after the event, and a submenu taken
        // out of the top layer on that stale answer is gone from under the pointer before its click.
        var open = inside || anchor.hasAttribute('data-open') || anchor.hasAttribute('data-hover') || anchor.matches(':hover, :focus-within');
        // Shut with the key, or waiting behind the row whose submenu is still held for the pointer.
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        var waiting = !!menu && menu.hasAttribute('data-sub-waiting') && !anchor.hasAttribute('data-closing') && !anchor.hasAttribute('data-open');
        // A menu that is closed holds no submenu open: WebKit reports the pointer leaving an item
        // some frames after the pick hid it, while :hover still names the anchor.
        var shut = !!menu && (menu.hasAttribute('hidden') || (menu.hasAttribute('popover') && !menu.matches(':popover-open')));
        open = open && !shut && !anchor.hasAttribute('data-closed') && !waiting;
        raise(sub, open);
        var opener = anchor.querySelector(':scope > [data-menu-sub]');
        if (opener) opener.setAttribute('aria-expanded', String(open));
    }

    function setSub(item, open) {
        var anchor = item.closest('.menu-sub-anchor');
        if (!anchor) return;
        if (open) { anchor.setAttribute('data-open', ''); anchor.removeAttribute('data-closed'); }
        else anchor.removeAttribute('data-open');
        syncSub(anchor);
    }

    /* Closed with the key while the focus is still on its item, which CSS would show again. */
    function closeSub(item) {
        var anchor = item.closest('.menu-sub-anchor');
        if (!anchor) return;
        anchor.setAttribute('data-closed', '');
        setSub(item, false);
    }

    /* Down and Up on the control that opens a menu — a dropdown's toggle, or the button of a
       `.menu[popover]` — open it if it is closed and enter it at its first or last item.
       Enter and Space stay as they are: they open it with the focus where it is. */
    document.addEventListener('keydown', function (e) {
        var first = e.key === 'ArrowDown' || e.key === 'Home' || e.key === 'PageUp';
        if ((!first && ['ArrowUp', 'End', 'PageDown'].indexOf(e.key) < 0) || e.defaultPrevented || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || ui._.composing(e)) return;
        // Safari gives a button that is clicked no focus: with nothing focused, the keys are the open menu's.
        var btn = e.target === document.body ? document.querySelector('[data-menu-toggle][aria-expanded="true"]') : e.target;
        if (!(btn instanceof Element) || !btn.matches('[data-menu-toggle], [popovertarget]')) return;
        var panel = btn.hasAttribute('data-menu-toggle') ? panelOf(btn) : document.getElementById(btn.getAttribute('popovertarget'));
        if (!panel || !panel.classList.contains('menu')) return;
        var shown = btn.hasAttribute('data-menu-toggle') ? btn.getAttribute('aria-expanded') === 'true' : panel.matches(':popover-open');
        // The other keys scroll the page while the menu is closed, and would close an open one by it.
        if (!shown && e.key.indexOf('Arrow') !== 0) return;
        e.preventDefault();
        if (!shown) btn.click();
        var list = items(panel);
        var to = first ? list[0] : list[list.length - 1];
        if (!filterOf(panel) && to) to.focus();
    });

    document.addEventListener('keydown', function (e) {
        // A chord with Alt, Ctrl or Meta is the browser's; the typeahead below says so too.
        if (e.altKey || e.ctrlKey || e.metaKey) return;
        var item = e.target instanceof Element ? e.target.closest('.menu-item') : null;
        var menu = item ? item.closest('.menu') : null;
        if (!menu) return;
        var list = items(menu), at = list.indexOf(item), next = null, filter = filterOf(menu);
        if (e.key === 'ArrowDown') next = list[(at + 1) % list.length];
        else if (e.key === 'ArrowUp' && at === 0 && filter) next = filter;
        else if (e.key === 'ArrowUp') next = list[(at - 1 + list.length) % list.length];
        else if (e.key === 'Home' || e.key === 'PageUp') next = list[0];
        else if (e.key === 'End' || e.key === 'PageDown') next = list[list.length - 1];
        else if (e.key === (getComputedStyle(menu).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight') && item.hasAttribute('data-menu-sub')) {
            var sub = subOf(item);
            if (sub) { setSub(item, true); next = items(sub)[0]; }
        } else if (e.key === (getComputedStyle(menu).direction === 'rtl' ? 'ArrowRight' : 'ArrowLeft') && menu.classList.contains('menu-sub')) {
            var opener = menu.parentElement && menu.parentElement.querySelector(':scope > [data-menu-sub]');
            if (opener) { closeSub(opener); next = opener; }
        } else if (e.key.length === 1 && e.key !== ' ') {
            // A letter goes to the next item whose label starts with it, as in a platform menu.
            if (!typed.has(menu)) typed.set(menu, {});
            next = ui._.typeahead(typed.get(menu), e.key, list, item, labelOf);
        }
        if (!next) return;
        e.preventDefault();
        next.focus();
    });

    var typed = new WeakMap();   // a menu -> the letters typed into it so far

    function labelOf(item) { return item.getAttribute('data-label') || item.textContent; }

    /* ── A menu that filters ───────────────────────────────────────────────
       An `<input data-menu-filter>` the app writes inside a `.menu` narrows its items as
       the reader types, ranked by the same matcher as the palette (ui._.score): an item
       that does not match is `hidden`, and so is a `.menu-label` or a `.menu-sep` with
       nothing left under it. The panel carries `data-menu-empty` while nothing matches,
       which shows the app's own `.menu-empty` row. The menu opens with the filter empty
       and focused; Down moves to the first item and Up from it comes back, Enter chooses
       the first item, and the arrows skip what is hidden. Submenus are not searched. */
    function filterOf(menu) {
        var f = menu.querySelector('[data-menu-filter]');
        return f && f.closest('.menu') === menu ? f : null;
    }

    function own(menu, el) { return el.closest('.menu') === menu; }

    function applyFilter(input) {
        var menu = input.closest('.menu');
        if (!menu) return;
        var query = input.value.trim(), shown = 0;
        var all = menu.querySelectorAll('.menu-item');
        for (var i = 0; i < all.length; i++) {
            if (!own(menu, all[i])) continue;
            var match = !query || ui._.score(query, String(labelOf(all[i]) || '').trim(), 0) >= 0;
            all[i].hidden = !match;
            if (match) shown++;
        }
        // A child that holds items — a submenu's anchor — goes with them, and a heading or
        // a rule goes with the items after it, up to the next one.
        var kids = menu.children, group = [], live = false;
        function close() {
            for (var g = 0; g < group.length; g++) {
                // A rule divides groups the filter has already mixed; a heading stays over what is left of its own.
                group[g].hidden = !!query && (group[g].classList.contains('menu-sep') || !live);
            }
            group = []; live = false;
        }
        for (var k = 0; k < kids.length; k++) {
            var kid = kids[k];
            if (kid.classList.contains('menu-label') || kid.classList.contains('menu-sep')) { close(); group.push(kid); continue; }
            if (kid.classList.contains('menu-item')) { if (!kid.hidden) live = true; continue; }
            var inner = Array.prototype.filter.call(kid.querySelectorAll('.menu-item'), function (el) { return own(menu, el); });
            if (!inner.length) continue;
            var visible = inner.some(function (el) { return !el.hidden; });
            kid.hidden = !visible;
            if (visible) live = true;
        }
        close();
        if (query && !shown) menu.setAttribute('data-menu-empty', ''); else menu.removeAttribute('data-menu-empty');
    }

    /* Opening starts from the whole list, with the reader typing. The value is cleared
       through an input event, so a Blazor binding on the filter hears it. */
    function startFilter(menu) {
        var filter = filterOf(menu);
        if (!filter) return false;
        if (filter.value) {
            filter.value = '';
            filter.dispatchEvent(new Event('input', { bubbles: true }));
        } else {
            applyFilter(filter);
        }
        filter.focus();
        return true;
    }

    document.addEventListener('input', function (e) {
        var filter = e.target instanceof Element && e.target.hasAttribute('data-menu-filter') ? e.target : null;
        if (filter) applyFilter(filter);
    });

    document.addEventListener('keydown', function (e) {
        var filter = e.target instanceof Element && e.target.hasAttribute('data-menu-filter') ? e.target : null;
        var menu = filter ? filter.closest('.menu') : null;
        if (!menu || ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey) return;
        var first = items(menu)[0];
        if (!first) return;
        if (e.key === 'ArrowDown') { e.preventDefault(); first.focus(); }
        else if (e.key === 'Enter') { e.preventDefault(); first.click(); }
    });

    /* A submenu says it is open while the pointer or the focus is in it. The CSS opens it
       on :hover and :focus-within; this keeps aria-expanded true to what is shown, and
       raises what is shown (above). */
    document.addEventListener('focusout', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (!anchor || anchor.contains(e.relatedTarget)) return;
        anchor.removeAttribute('data-closed');
        var opener = anchor.querySelector(':scope > [data-menu-sub]');
        if (opener) setSub(opener, false);
    });
    document.addEventListener('focusin', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (anchor) syncSub(anchor, true);
    });

    /* ── The pointer leaving a submenu's row ───────────────────────────────
       A pointer heading for an open submenu crosses the rows beside its own, and closing at
       once would take the submenu away before it arrives. When the pointer leaves, the submenu
       is held (`data-closing`) while the pointer stays inside the polygon of its own position
       at that moment and the four corners of the submenu: the way to it, and the width of it.
       The hold ends as soon as the pointer leaves the polygon, or rests for
       `--menu-sub-close-delay` without coming nearer to the submenu, and the row the pointer
       is on then opens its own submenu at once. While the hold lasts, a neighbouring row's
       submenu waits, so the one the pointer is heading for stays on top. 0s closes at once. */
    var held = null;   // { anchor, menu, hull, rect, near, timer, x, y } while a submenu is held for the pointer

    // A time in ms. The token is registered as a <time> (58-menu.css), so what is read is the
    // engine's resolved value — in seconds or milliseconds, whatever was written, a calc() included.
    function delayOf(anchor) {
        return ui._.msOf(getComputedStyle(anchor).getPropertyValue('--menu-sub-close-delay'), 0);
    }

    function settle(anchor) {
        if (held && held.anchor === anchor) { clearTimeout(held.timer); held = null; }
        anchor.removeAttribute('data-closing');
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        if (menu && !menu.querySelector('.menu-sub-anchor[data-closing]')) menu.removeAttribute('data-sub-waiting');
    }

    // The convex hull of points, counter-clockwise (monotone chain).
    function hullOf(points) {
        var pts = points.slice().sort(function (a, b) { return a.x - b.x || a.y - b.y; });
        function cross(o, a, b) { return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x); }
        var lower = [], upper = [], k;
        for (k = 0; k < pts.length; k++) {
            while (lower.length >= 2 && cross(lower[lower.length - 2], lower[lower.length - 1], pts[k]) <= 0) lower.pop();
            lower.push(pts[k]);
        }
        for (k = pts.length - 1; k >= 0; k--) {
            while (upper.length >= 2 && cross(upper[upper.length - 2], upper[upper.length - 1], pts[k]) <= 0) upper.pop();
            upper.push(pts[k]);
        }
        lower.pop(); upper.pop();
        return lower.concat(upper);
    }

    function inside(hull, x, y) {
        if (hull.length < 3) return false;
        for (var i = 0; i < hull.length; i++) {
            var a = hull[i], b = hull[(i + 1) % hull.length];
            if ((b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x) < 0) return false;
        }
        return true;
    }

    // How far a point is from a rectangle: 0 inside it.
    function distance(r, x, y) {
        var dx = Math.max(r.left - x, 0, x - r.right), dy = Math.max(r.top - y, 0, y - r.bottom);
        return Math.sqrt(dx * dx + dy * dy);
    }

    /* The hold is over: the held row lets go, and the row the pointer is on opens its submenu. */
    function release(x, y) {
        var h = held;
        if (!h) return;
        settle(h.anchor);
        h.anchor.removeAttribute('data-hover');
        var under = document.elementFromPoint(x, y);
        var row = under ? under.closest('.menu-sub-anchor') : null;
        Array.prototype.forEach.call(h.menu.querySelectorAll(':scope > .menu-sub-anchor'), function (a) {
            if (a === row) a.setAttribute('data-hover', '');
            syncSub(a);
        });
    }

    function rest() {
        if (held) release(held.x, held.y);
    }

    document.addEventListener('pointermove', function (e) {
        if (!held || e.pointerType === 'touch') return;
        held.x = e.clientX;
        held.y = e.clientY;
        if (!inside(held.hull, e.clientX, e.clientY)) { release(e.clientX, e.clientY); return; }
        // Nearer to the submenu: the pointer is on its way, and the rest starts again.
        var d = distance(held.rect, e.clientX, e.clientY);
        if (d < held.near) {
            held.near = d;
            clearTimeout(held.timer);
            held.timer = setTimeout(rest, delayOf(held.anchor));
        }
    }, true);

    /* The pointer is the one thing that holds a submenu open without a key: `data-hover` on its
       anchor from the pointer arriving on the row or on the submenu until it leaves both. It is
       written from the pointer's own events and not left to :hover and :focus-within, which do not
       reach the anchor from inside a submenu in the top layer in Chromium: the press on an item
       there moved the focus, the anchor had neither, and the submenu was gone before the click. */
    document.addEventListener('pointerover', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (!anchor) return;
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        settle(anchor);   // back on a held row, or on its submenu: the hold is over
        anchor.removeAttribute('data-closed');
        // A neighbour's submenu is held for the pointer: this row opens when the hold ends.
        if (menu && menu.hasAttribute('data-sub-waiting')) { syncSub(anchor); return; }
        anchor.setAttribute('data-hover', '');
        syncSub(anchor, true);
    });
    document.addEventListener('pointerout', function (e) {
        var anchor = e.target instanceof Element ? e.target.closest('.menu-sub-anchor') : null;
        if (!anchor || anchor.contains(e.relatedTarget)) return;
        var wait = anchor.hasAttribute('data-open') || anchor.hasAttribute('data-closed') ? 0 : delayOf(anchor);
        var menu = anchor.parentElement ? anchor.parentElement.closest('.menu') : null;
        var sub = anchor.querySelector(':scope > .menu-sub');
        if (wait > 0 && menu && sub && e.pointerType !== 'touch' && anchor.hasAttribute('data-hover')) {
            if (held) release(e.clientX, e.clientY);
            var r = sub.getBoundingClientRect();
            var hull = hullOf([
                { x: e.clientX, y: e.clientY },
                { x: r.left, y: r.top }, { x: r.right, y: r.top }, { x: r.right, y: r.bottom }, { x: r.left, y: r.bottom }
            ]);
            anchor.setAttribute('data-closing', '');
            menu.setAttribute('data-sub-waiting', '');
            held = {
                anchor: anchor, menu: menu, hull: hull, rect: r, x: e.clientX, y: e.clientY,
                near: distance(r, e.clientX, e.clientY), timer: setTimeout(rest, wait)
            };
            return;
        }
        anchor.removeAttribute('data-hover');
        syncSub(anchor);
    });

    /* ── A menu at the pointer ─────────────────────────────────────────────
       `data-menu-context="<id>"` on any element opens the `.menu[popover]` of that id
       where the reader right-clicked it, or below the element for the ContextMenu key
       and Shift+F10, and moves the focus to its first item. The point is a 0×0 anchor
       nobody sees, so 58-menu.css places and flips the panel at the screen's edges with
       position-area, as it places a dropdown. The element the menu opened on carries
       `data-menu-context-target` while it is open, for the app to read.

       `openAt(panel, x, y, on)` is the same from the app's own code — for a menu the app
       decides to open, after checks of its own, which `data-menu-context` would skip. The
       panel and the element it is about are elements or ids, so C# can name them
       (ISednaUi.OpenMenuAtAsync), and it answers whether a menu opened. A scroll that
       moves the element it opened on closes it, and a menu opened at a bare point closes
       on any scroll outside it: the page has moved out from under it (22-anchored.js). */
    var point = null;
    var origins = new WeakMap();   // a menu opened at a point -> the element it is about, or null

    function pointAt(x, y) {
        if (!point) {
            point = document.createElement('span');
            point.setAttribute('aria-hidden', 'true');
            point.className = 'menu-point';
            document.body.appendChild(point);
        }
        // In the point's own pixels: its parent's zoom, as it has no box to measure one by.
        var z = ui._.zoomOf(point.parentElement);
        point.style.left = Math.round(x / z) + 'px';
        point.style.top = Math.round(y / z) + 'px';
        return point;
    }

    function openAt(panel, x, y, on) {
        panel = ui._.el(panel);
        on = ui._.el(on);
        if (!panel) return false;
        // Safari on macOS raises contextmenu on the press, and a long press on a touch screen
        // raises it with the finger still down; the release that follows would light-dismiss a
        // panel opened then. So while a pointer is down the menu opens on its release or
        // cancel — whoever asked for it, the contextmenu handler below or the app.
        if (down.size) {
            // The click that follows a finger's release would close it, or press what is under it.
            if (touching) { holdGuard.arm(); mute = true; }
            waiting.push(function () { show(panel, x, y, on); });
            return true;
        }
        // Asked for at the finger's release, before the click that follows it.
        if (released) {
            holdGuard.arm(RELEASE);
            mute = true;
            setTimeout(function () { show(panel, x, y, on); }, 0);
            return true;
        }
        show(panel, x, y, on);
        return true;
    }

    function show(panel, x, y, on) {
        pointAt(x, y);
        origins.set(panel, on);
        var was = document.querySelector('[data-menu-context-target]');
        if (was) was.removeAttribute('data-menu-context-target');
        if (on) on.setAttribute('data-menu-context-target', '');
        if (panel.matches(':popover-open')) panel.hidePopover();
        // Anchored to the point only while it is opened there: opened by its button, the
        // panel is placed against the button, the invoker.
        panel.setAttribute('data-menu-at-point', '');
        try { panel.showPopover(); } catch (err2) { panel.removeAttribute('data-menu-at-point'); return; }
        if (startFilter(panel)) return;
        var first = items(panel)[0];
        if (first) first.focus();
    }

    ui.menu.openAt = openAt;
    /* What a menu opened at a point is about: the element, null for a bare point, and
       undefined for a menu that was not opened at a point. Private, for 22-anchored.js. */
    ui._.menuOrigin = function (panel) { return origins.has(panel) ? origins.get(panel) : undefined; };

    var down = new Set();   // the pointers that are down
    var touching = false;   // the last press was a finger's
    var released = false;   // a finger has lifted and its click has not come yet
    var RELEASE = 500;      // ms that click may take
    var releaseTimer = 0;
    var mute = false;       // a menu was asked for in this press
    // A browser follows a tap with the mouse's press and click, and the press alone dismisses a menu
    // opened in between. Cancelling the touch's end is what stops them; the guard is for a click that
    // comes all the same. On the window, after every handler of the app's own.
    window.addEventListener('touchend', function (e) {
        if (mute && e.cancelable) e.preventDefault();
        mute = false;
    }, { passive: false });
    function settled() { clearTimeout(releaseTimer); released = false; }
    document.addEventListener('pointerdown', function (e) {
        down.add(e.pointerId);
        touching = e.pointerType === 'touch';
        mute = false;
        settled();
    }, true);
    var waiting = [];       // menus that open on the release
    function wake() {
        var list = waiting;
        waiting = [];
        if (list.length) setTimeout(function () { list.forEach(function (open) { open(); }); }, 0);
    }
    function lifted(e) { down.delete(e.pointerId); wake(); }
    document.addEventListener('pointerup', function (e) {
        if (e.pointerType === 'touch') { released = true; releaseTimer = setTimeout(settled, RELEASE); }
        lifted(e);
    }, true);
    document.addEventListener('pointercancel', lifted, true);
    // A button let go outside the window, or over another app, has no release here. The window
    // that loses the focus or is hidden has no pointer down in it any more.
    function away() { down.clear(); wake(); }
    window.addEventListener('blur', away);
    document.addEventListener('visibilitychange', function () { if (document.hidden) away(); });

    /* A secondary press selects the word under it before the contextmenu event, on macOS,
       so the text flashed selected and then the menu opened over it. The press is cancelled
       on an element that has a menu at the pointer, which is the only place the selection
       is the browser's own default for a gesture the app has taken over; a primary press
       there still selects, and so does a secondary press anywhere else. Ctrl+click is the
       secondary press on a Mac. */
    document.addEventListener('mousedown', function (e) {
        if (e.button !== 2 && !(e.button === 0 && e.ctrlKey)) return;
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        if (!on || !document.getElementById(on.getAttribute('data-menu-context'))) return;
        e.preventDefault();
    });

    /* A finger held on an element with a menu at the pointer opens it, after the hold the hover
       hints use (ui._.hold). Android raises `contextmenu` for a long press and iOS does not, so
       the hold is the one route for both; the `contextmenu` that follows it is only refused. The
       menu opens when the finger lifts (openAt), and the click that follows is taken. A finger
       that moves is scrolling. */
    var holding = null;   // { id, x, y, timer, fired } while a finger is down on such an element
    var holdGuard = ui._.clickGuard();

    function cancelHold() {
        if (holding && !holding.fired) clearTimeout(holding.timer);
        if (holding && !holding.fired) holding = null;
    }

    document.addEventListener('pointerdown', function (e) {
        holding = null;
        if (e.pointerType !== 'touch') return;
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        var panel = on ? document.getElementById(on.getAttribute('data-menu-context')) : null;
        if (!panel) return;
        var h = holding = { id: e.pointerId, x: e.clientX, y: e.clientY, fired: false };
        h.timer = setTimeout(function () {
            h.fired = true;
            holdGuard.arm();
            openAt(panel, h.x, h.y, on);
        }, ui._.hold);
    }, true);
    document.addEventListener('pointermove', function (e) {
        if (!holding || holding.fired || e.pointerId !== holding.id) return;
        if (Math.abs(e.clientX - holding.x) > 10 || Math.abs(e.clientY - holding.y) > 10) cancelHold();
    }, true);
    document.addEventListener('pointerup', cancelHold, true);
    document.addEventListener('pointercancel', cancelHold, true);
    document.addEventListener('click', function (e) {
        settled();
        if (!holdGuard.take()) return;
        e.preventDefault();
        e.stopPropagation();
    }, true);

    document.addEventListener('contextmenu', function (e) {
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        if (!on) return;
        if (holding && holding.fired) { e.preventDefault(); return; }
        var panel = document.getElementById(on.getAttribute('data-menu-context'));
        if (!panel) return;
        e.preventDefault();
        openAt(panel, e.clientX, e.clientY, on);
    });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'ContextMenu' && !(e.key === 'F10' && e.shiftKey)) return;
        if (ui._.composing(e)) return;
        var on = e.target instanceof Element ? e.target.closest('[data-menu-context]') : null;
        if (!on) return;
        var panel = document.getElementById(on.getAttribute('data-menu-context'));
        if (!panel) return;
        e.preventDefault();
        var r = on.getBoundingClientRect();
        openAt(panel, r.left, r.bottom, on);
    });

    document.addEventListener('toggle', function (e) {
        var panel = e.target;
        if (e.newState !== 'closed' || !panel || !panel.matches || !panel.matches('.menu[popover]:not([data-menu-raised])')) return;
        var on = origins.get(panel);
        origins.delete(panel);
        panel.removeAttribute('data-menu-at-point');
        resetSubs(panel);
        if (on && on.hasAttribute('data-menu-context-target')) on.removeAttribute('data-menu-context-target');
    }, true);

    /* An item chosen in a menu at the pointer closes it, as it closes a dropdown. */
    document.addEventListener('click', function (e) {
        var item = e.target instanceof Element ? e.target.closest('.menu-item') : null;
        if (!item || item.hasAttribute('data-menu-sub')) return;
        var panel = item.closest('.menu[popover]:not([data-menu-raised])');
        if (panel && panel.matches(':popover-open')) panel.hidePopover();
    });

})(window.sednaUi);
