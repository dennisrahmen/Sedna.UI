/* ── The sizes of sticky parts ───────────────────────────────────────────────
   A part that sticks to an edge covers what scrolls under it, and the stylesheet needs
   how much: the head of a `.table--sticky` pins under a `.toolbar--sticky`, a pinned
   group row under the head, and every one of them states how far it reaches so that
   focus and a link to a heading stop short of it (`--sticky-reach-start` and `-end`,
   16-frame-page-scroll.css). The sizes change as parts wrap — a toolbar onto two lines
   on a phone, a head cell onto two, a row of actions — and CSS cannot read them. This
   measures each part and writes its border-box size on the element whose contents it
   covers, its host, as a `-measured` property the stylesheet's own token is made of
   (`--table-head-height` is `--table-head-measured`), so a height an app sets itself on
   the host is not replaced by the measurement:

     <div class="page" style="--toolbar-sticky-measured: 86px">
       <div class="toolbar toolbar--sticky">…</div>
       <div class="card"><table class="table table--sticky">…</table></div>
     </div>

     part                                   written on         property
     .toolbar--sticky                       its parent         --toolbar-sticky-measured
     .form-actions--sticky, --save-bar      its parent         --form-actions-measured
     .table--sticky thead                   the table          --table-head-measured, --table-filter-measured
     .table--sticky .tr-group > th          the table          --table-group-measured
     .table--sticky-foot tfoot              the table          --table-foot-measured
     .sticky-group-head                     its parent         --group-head-measured
     .cal-agenda-head                       its parent         --cal-agenda-head-measured
     .cal-week-head                         its parent         --cal-week-head-measured
     .table--pin-start, --pin-end's cell    the table          --table-pin-start-measured, --table-pin-end-measured
     .chat-day                              its parent         --chat-day-measured

   The head's height is the `<thead>` less its filter row, which is written apart; the
   group heads' is the foot of the lowest one, from the scroller's edge. A save bar counts
   only while its form is marked `data-dirty`. Where several parts share a host the
   tallest counts.

   Measured when the page loads, when content arrives, and whenever a part changes size.
   A value already there is not written again, so a re-render that put a host's `style`
   back is answered once and the observer below does not loop. When a part leaves, its
   value goes from its host with it. Without the script the stylesheet assumes one line of
   each. Nothing here is a public member: the properties are the whole contract.

   It also writes `data-table-wide` on a card, or a card's body, whose table is wider than it, and
   30-cards.css lets that one scroll: a table's head sticks to the page while the table fits, and
   the columns stay in reach when it does not.

   It also writes `data-stuck` on a `.toolbar--sticky` while it stands at its edge, which
   35-toolbar.css reads for a compact toolbar: the toolbar's top is where its `top` puts
   it, from the edge of what scrolls, and not before it (the rows are still scrolling
   towards it) or past it (its parent is leaving). A compact toolbar that is shrunk is
   not measured, so the height written is the one it has when it is whole.

   Focus is the one other thing it does. The stylesheet states how far a sticky part
   covers as the `scroll-margin` of what the keyboard reaches, and a browser's own scroll
   to a focused element honours that for a link or a button but not for a text field, which
   it scrolls to its caret and not to its box. So after the keyboard moves focus, a focused
   element that a sticky or fixed box is over, inside the margin its own `scroll-margin-block`
   states, is scrolled out of it, in every scroller round it, and the scrollers are gone
   over again until one moves nothing: what is over an element is found by what is painted,
   and nothing is painted outside the viewport, so a part of an inner scroller that an outer
   scroll has only now brought into view is found by the next pass. Nothing moves for a
   click or a tap, where the browser has kept the element clear already, or for an element
   taller than the room between the parts.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '.toolbar--sticky, .form-actions--sticky, .form-actions--save-bar, .table--sticky, '
        + '.sticky-group-head, .cal-agenda-head, .cal-week-head, .chat-day, .table--pin-start, .table--pin-end';
    // The tables a card holds with nothing round them.
    var IN_CARD = '.card > .table, .card > .tab-panel > .table, .card-body > .table';

    // host -> { property: value } as last written, so what has gone can be taken off.
    var written = new Map();
    var sizes = new ResizeObserver(function () { schedule(); });
    var styles = new MutationObserver(function () { schedule(); });
    var pending = false;

    // Hundredths: exact enough for a head to meet the band, short enough to compare as text.
    // Rounded up, so a row that pins under a part is never a hair above its foot.
    function px(height) {
        return Math.ceil(Math.round(height * 1e4) / 100) / 100 + 'px';
    }

    // In the element's own pixels, which the property is written in: under a CSS zoom — a
    // kiosk frame — the box is drawn larger than that.
    function height(el) {
        return el.getBoundingClientRect().height / ui._.zoomOf(el);
    }

    function width(el) {
        return el.getBoundingClientRect().width / ui._.zoomOf(el);
    }

    function note(want, host, prop, value) {
        var props = want.get(host);
        if (!props) want.set(host, props = {});
        // The tallest of several parts on one host; `value` is a number of pixels.
        if (props[prop] === undefined || value > props[prop]) props[prop] = value;
    }

    function collect(parts, want, watched) {
        for (var i = 0; i < parts.length; i++) {
            var part = parts[i], host = part.parentElement;
            if (!host) continue;

            if (part.matches('.toolbar--sticky')) {
                watched.push(part);
                var held = written.get(host);
                if (part.hasAttribute('data-stuck') && part.matches('.toolbar--compact') && held && held['--toolbar-sticky-measured']) {
                    note(want, host, '--toolbar-sticky-measured', parseFloat(held['--toolbar-sticky-measured']));
                    continue;
                }
                note(want, host, '--toolbar-sticky-measured', height(part));
            } else if (part.matches('.form-actions--sticky, .form-actions--save-bar')) {
                if (part.matches('.form-actions--save-bar') && !part.closest('[data-dirty]')) continue;
                watched.push(part);
                note(want, host, '--form-actions-measured', height(part));
            } else if (part.matches('.sticky-group-head')) {
                watched.push(part);
                // Its own offset and its height: the foot of this head in the stack.
                note(want, host, '--group-head-measured', (parseFloat(getComputedStyle(part).top) || 0) + height(part));
            } else if (part.matches('.cal-agenda-head')) {
                watched.push(part);
                note(want, host, '--cal-agenda-head-measured', height(part));
            } else if (part.matches('.cal-week-head')) {
                watched.push(part);
                note(want, host, '--cal-week-head-measured', height(part));
            } else if (part.matches('.chat-day')) {
                watched.push(part);
                note(want, host, '--chat-day-measured', height(part));
            } else {
                if (part.matches('.table--sticky')) collectTable(part, want, watched);
                collectPins(part, want, watched);
            }
        }
    }

    function collectTable(table, want, watched) {
        var head = table.tHead;
        if (head) {
            watched.push(head);
            var filter = head.querySelector(':scope > .tr-filter');
            var filterHeight = 0;
            if (filter) { watched.push(filter); filterHeight = height(filter); }
            note(want, table, '--table-head-measured', Math.max(0, height(head) - filterHeight));
            note(want, table, '--table-filter-measured', filterHeight);
        }
        var groups = table.querySelectorAll(':scope > tbody > .tr-group > th');
        for (var g = 0; g < groups.length; g++) {
            watched.push(groups[g]);
            note(want, table, '--table-group-measured', height(groups[g]));
        }
        if (table.classList.contains('table--sticky-foot') && table.tFoot) {
            watched.push(table.tFoot);
            note(want, table, '--table-foot-measured', height(table.tFoot));
        }
    }

    // A pinned column is as wide as its cell in any row that has one, and a cell that spans is not pinned.
    function collectPins(table, want, watched) {
        ['start', 'end'].forEach(function (edge) {
            if (!table.classList.contains('table--pin-' + edge)) return;
            var cell = table.querySelector(':scope > * > tr > :' + (edge === 'start' ? 'first' : 'last') + '-child:not([colspan])');
            if (!cell) return;
            watched.push(cell);
            note(want, table, '--table-pin-' + edge + '-measured', width(cell));
        });
    }

    // A pixel of play, as a table's width is a fraction and a box's is not.
    var wide = new Set();
    function markWide(watched) {
        var now = new Set(), tables = document.querySelectorAll(IN_CARD);
        for (var i = 0; i < tables.length; i++) {
            var box = tables[i].parentElement;
            if (box.matches('.tab-panel')) box = box.parentElement;
            watched.push(tables[i], box);
            if (tables[i].offsetWidth > box.clientWidth + 1) now.add(box);
        }
        wide.forEach(function (box) { if (!now.has(box)) box.removeAttribute('data-table-wide'); });
        now.forEach(function (box) { if (!box.hasAttribute('data-table-wide')) box.setAttribute('data-table-wide', ''); });
        wide = now;
    }

    // The parts whose size is observed and the hosts whose style is, so a pass observes only
    // what is new: observing a part again would report its size again, and every report is a pass.
    var observed = new Set(), styled = new Set();

    function refresh() {
        var want = new Map(), watched = [];
        collect(document.querySelectorAll(SELECTOR), want, watched);
        markWide(watched);

        // What has gone: a host that lost a part, or a part that lost its host.
        written.forEach(function (props, host) {
            var now = want.get(host);
            for (var prop in props) {
                if (now && now[prop] !== undefined) continue;
                if (host.isConnected) host.style.removeProperty(prop);
                delete props[prop];
            }
            if (!host.isConnected) written.delete(host);
        });

        want.forEach(function (props, host) {
            var held = written.get(host);
            if (!held) written.set(host, held = {});
            for (var prop in props) {
                var value = px(props[prop]);
                held[prop] = value;
                if (host.style.getPropertyValue(prop) !== value) host.style.setProperty(prop, value);
            }
        });

        var now = new Set(watched);
        observed.forEach(function (part) {
            if (!now.has(part)) { sizes.unobserve(part); observed.delete(part); }
        });
        now.forEach(function (part) {
            if (!observed.has(part)) { sizes.observe(part); observed.add(part); }
        });

        // A host that has gone cannot be unobserved one by one: start again, which is rare.
        var gone = false;
        styled.forEach(function (host) { if (!written.has(host)) gone = true; });
        if (gone) { styles.disconnect(); styled.clear(); }
        written.forEach(function (props, host) {
            if (styled.has(host)) return;
            styles.observe(host, { attributes: true, attributeFilter: ['style'] });
            styled.add(host);
        });
        scheduleStuck();
    }

    function schedule() {
        if (pending) return;
        pending = true;
        requestAnimationFrame(function () { pending = false; refresh(); });
    }

    function watch() {
        refresh();
        stuck();
        window.addEventListener('resize', function () { schedule(); scheduleStuck(); });
        document.fonts.ready.then(schedule, function () {});
        // Content, and a save bar showing: the sizes are styles, and the hosts' styles are watched above.
        new MutationObserver(schedule).observe(document.documentElement, {
            childList: true, subtree: true, attributes: true, attributeFilter: ['data-dirty']
        });
    }

    function stuck() {
        var bars = document.querySelectorAll('.toolbar--sticky');
        for (var i = 0; i < bars.length; i++) {
            var bar = bars[i], scroller = ui._.scrollerOf(bar), edge = 0, pad = 0;
            if (scroller) {
                var box = scroller.getBoundingClientRect();
                var z = ui._.zoomOf(scroller);
                edge = box.top + scroller.clientTop * z;
                pad = (parseFloat(getComputedStyle(scroller).paddingTop) || 0) * z;
            }
            var at = edge + pad + (parseFloat(getComputedStyle(bar).top) || 0) * ui._.zoomOf(bar);
            bar.toggleAttribute('data-stuck', Math.abs(bar.getBoundingClientRect().top - at) <= 0.5);
        }
    }

    var stuckPending = false;
    function scheduleStuck() {
        if (stuckPending) return;
        stuckPending = true;
        requestAnimationFrame(function () { stuckPending = false; stuck(); });
    }
    // `scroll` does not bubble: capture, from every scroller and the document.
    document.addEventListener('scroll', scheduleStuck, { capture: true, passive: true });

    // The scrollers round an element, nearest first, ending with the document (null).
    function scrollersOf(el) {
        var list = [];
        for (var p = el.parentElement; p && p !== document.body && p !== document.documentElement; p = p.parentElement) {
            var style = getComputedStyle(p), down = /auto|scroll/.test(style.overflowY), across = /auto|scroll/.test(style.overflowX);
            if (down || across) list.push({ el: p, down: down, across: across });
        }
        list.push({ el: null, down: true, across: true });
        return list;
    }

    // Whether a box that sticks or is fixed, and does not hold `el`, is painted over the point.
    function coveredAt(el, x, y) {
        var hit = document.elementFromPoint(x, y);
        for (var p = hit; p && p !== document.documentElement; p = p.parentElement) {
            var position = getComputedStyle(p).position;
            if (position === 'sticky' || position === 'fixed') return !p.contains(el);
        }
        return false;
    }

    // The keyboard's focus, and only when a box that sticks is over the element and there is room
    // between the parts for it: a click, a tap and an element taller than the free band are left
    // where they are.
    function clear(el) {
        if (!el.isConnected || !el.matches(':focus-visible')) return;
        var style = getComputedStyle(el), zoom = ui._.zoomOf(el);
        var top = (parseFloat(style.scrollMarginTop) || 0) * zoom, bottom = (parseFloat(style.scrollMarginBottom) || 0) * zoom;
        // Sideways a browser does not scroll at all for an element of which a small part shows.
        var left = (parseFloat(style.scrollMarginLeft) || 0) * zoom, right = (parseFloat(style.scrollMarginRight) || 0) * zoom;
        if (!top && !bottom && !left && !right) return;
        var scrollers = scrollersOf(el);
        // A pass moves the element in each scroller that has a part over it, nearest first. What is over it is
        // found by what is painted, and nothing is painted outside the viewport: a part of an inner scroller that
        // an outer scroll brings into view is found by the next pass, so the passes go on until one moves nothing.
        for (var pass = 0; pass < scrollers.length; pass++) {
            var moved = false;
            for (var i = 0; i < scrollers.length; i++) {
                var scroller = scrollers[i].el, rect = el.getBoundingClientRect(), edge, z = 1;
                if (scroller) {
                    var box = scroller.getBoundingClientRect();
                    z = ui._.zoomOf(scroller);
                    edge = { top: box.top + scroller.clientTop * z, bottom: box.top + (scroller.clientTop + scroller.clientHeight) * z,
                             left: box.left + scroller.clientLeft * z, right: box.left + (scroller.clientLeft + scroller.clientWidth) * z };
                } else {
                    edge = { top: 0, bottom: document.documentElement.clientHeight, left: 0, right: document.documentElement.clientWidth };
                }
                var by = 0, across = 0;
                // A pixel of play: a sub-pixel overlap of a fractional layout is not worth a scroll.
                if (scrollers[i].down && (top || bottom) && rect.height <= edge.bottom - edge.top - top - bottom) {
                    var x = Math.min(Math.max(rect.left, 0) + Math.min(rect.width / 2, 8), document.documentElement.clientWidth - 1);
                    if (rect.top < edge.top + top - 1) {
                        if (coveredAt(el, x, Math.min(Math.max(rect.top, edge.top) + 1, rect.bottom - 1))) by = rect.top - (edge.top + top);
                    } else if (rect.bottom > edge.bottom - bottom + 1) {
                        if (coveredAt(el, x, Math.max(Math.min(rect.bottom, edge.bottom) - 1, rect.top + 1))) by = rect.bottom - (edge.bottom - bottom);
                    }
                }
                if (scrollers[i].across && (left || right) && rect.width <= edge.right - edge.left - left - right) {
                    var y = Math.min(Math.max(rect.top, 0) + Math.min(rect.height / 2, 8), document.documentElement.clientHeight - 1);
                    if (rect.left < edge.left + left - 1) {
                        if (coveredAt(el, Math.min(Math.max(rect.left, edge.left) + 1, rect.right - 1), y)) across = rect.left - (edge.left + left);
                    } else if (rect.right > edge.right - right + 1) {
                        if (coveredAt(el, Math.max(Math.min(rect.right, edge.right) - 1, rect.left + 1), y)) across = rect.right - (edge.right - right);
                    }
                }
                if (!by && !across) continue;
                moved = true;
                if (scroller) scroller.scrollBy({ top: by / z, left: across / z, behavior: 'instant' });
                else window.scrollBy({ top: by, left: across, behavior: 'instant' });
            }
            if (!moved) break;
        }
    }

    document.addEventListener('focusin', function (e) {
        var el = e.target;
        if (!(el instanceof Element)) return;
        // After the browser's own scroll, which follows the event, and a field's scroll to its caret after that.
        requestAnimationFrame(function () { requestAnimationFrame(function () { clear(el); }); });
    });

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);
