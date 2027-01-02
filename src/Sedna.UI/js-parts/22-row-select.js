/* ── Whole rows, picked as a file manager picks them ─────────────────────────
   A `role="grid"` with `data-row-select` is one tab stop over its rows, and a row is
   picked whole: a table of files, or a `.file-grid` of tiles.

     <table class="table" role="grid" aria-label="Files" aria-multiselectable="true" data-row-select>
       <tbody>
         <tr data-value="f-12" aria-selected="false">
           <td><a class="file-cell" href="/files/12" data-row-open>…</a></td>
         </tr>
       </tbody>
     </table>

     <div class="file-grid" role="grid" aria-label="Files" aria-multiselectable="true" data-row-select>
       <div class="file-tile" role="row" data-value="f-12" aria-selected="false">
         <div role="gridcell">…</div>
       </div>
     </div>

   A row is a `<tr>` or a `role="row"` with a `data-value`, which is what an event names it
   by; `data-label` overrides the text type-to-find reads. `aria-multiselectable="true"` picks
   several. `aria-disabled="true"` on a row is reached and not picked.

     click              picks the row and drops the others
     Ctrl or ⌘ click    adds the row, or takes it out
     Shift click        picks from where the last pick began; with Ctrl or ⌘, adds that range
     ↓ ↑                next and previous row, or the tile below and above, and picks it
     ← →                previous and next tile, mirrored in RTL
     Home End           first and last row
     Page Up, Page Down a screenful
     Shift with a move  extends the choice
     Ctrl with a move   moves and picks nothing
     Space              adds the row, or takes it out
     Ctrl+A (⌘A)        every row
     Escape             none; or from a control back to its row
     a letter           type to find
     Enter              opens the row, and so does a double-click
     F2                 into the row's own controls, where ← → move between them

   OPENING. `data-row-open` on the row's link, or on the row itself, says that the row
   opens. A click on such a link picks the row, as one anywhere on the row does; a
   double-click and Enter send `sedna-row-open`, and then follow the link unless a handler
   cancelled it. A finger has no double-click: a tap opens, and while something is picked it
   adds and takes out. Every other link and button in a row does its own job.

   A CHECKBOX of the row, `<input type="checkbox" data-row-check>`, is kept in step with the
   row and adds or takes it out.

   ROWS THAT ARE NOT IN THE PAGE. A virtualized list renders a window of its rows, so each row
   carries `aria-rowindex`, counted from 1 with a table's header row first, and the grid
   `aria-rowcount`. A key that leads to a row outside the window scrolls there and takes the
   focus once the row has been rendered. What is picked is said in row numbers, so a range may
   run over rows nobody has rendered. On the grid, bubbling:

     sedna-row-select   { item, reset, from, to, selected, items }
                        The whole change, and the app keeps the choice: clear it if `reset`, then set
                        rows `from` to `to`, both counted from 0 and both included, to
                        `selected`. `to` is less than `from` when there is nothing to set.
                        `item` is the row it came from, or null; `items` the picked rows that
                        are in the page, which is every one in a list that is not virtualized.
     sedna-row-open     { item, index }   cancelable
     sedna-row-find     { text, index }   letters that match no row in the page, in a list
                        with more rows than are in it: the app looks in its data and calls
                        `sednaUi.rowSelect.go(grid, index)`

   The script writes `aria-selected` on the rows in the page at once, and the app renders the
   same from its own copy. Key each row by its value (`@key`), so a row keeps its element.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var SELECTOR = '[role="grid"][data-row-select]';
    var CONTROLS = 'a[href], button, input, select, textarea, label, summary, [contenteditable=""], [contenteditable="true"]';
    var TRIES = 20;             // renders a jump waits for before it gives up on its row

    var states = new WeakMap(); // grid → { at, value, anchor, typed, pending, own, any }
    var tamed = new WeakSet();  // controls taken out of the tab order
    var holder = null;          // the grid the reader is in, kept while a render takes its focus away
    var opening = false;        // the click being dispatched is ours, and opens
    var finger = false;         // the last press was a finger's

    function gridOf(el) { return el && el.closest ? el.closest(SELECTOR) : null; }

    function stateOf(grid) {
        var s = states.get(grid);
        if (!s) states.set(grid, s = { at: null, value: null, anchor: null, typed: {}, pending: null, own: false, any: false });
        return s;
    }

    function rowsOf(grid) {
        return Array.from(grid.querySelectorAll('tr[data-value], [role="row"][data-value]')).filter(function (r) {
            return gridOf(r) === grid && r.getClientRects().length > 0;
        });
    }

    function rowOf(el) {
        var row = el && el.closest ? el.closest('tr[data-value], [role="row"][data-value]') : null;
        return row && gridOf(row) ? row : null;
    }

    function heads(grid) { return grid.tHead ? grid.tHead.rows.length : 0; }

    /* A row's number in the whole list, from 0. */
    function indexOf(grid, row, rows) {
        var n = parseInt(row.getAttribute('aria-rowindex'), 10);
        return n > 0 ? n - 1 - heads(grid) : (rows || rowsOf(grid)).indexOf(row);
    }

    function countOf(grid, rows) {
        var n = parseInt(grid.getAttribute('aria-rowcount'), 10);
        if (n > 0) return n - heads(grid);
        return rows.length ? indexOf(grid, rows[rows.length - 1], rows) + 1 : 0;
    }

    function rowAt(grid, index, rows) {
        rows = rows || rowsOf(grid);
        for (var i = 0; i < rows.length; i++) if (indexOf(grid, rows[i], rows) === index) return rows[i];
        return null;
    }

    function multi(grid) { return grid.getAttribute('aria-multiselectable') === 'true'; }
    function disabled(row) { return row.getAttribute('aria-disabled') === 'true'; }
    function selected(row) { return row.getAttribute('aria-selected') === 'true'; }
    function valueOf(row) { return row.getAttribute('data-value'); }

    function labelOf(row) {
        if (row.hasAttribute('data-label')) return row.getAttribute('data-label');
        var name = row.querySelector('.file-name');
        if (name) return name.textContent;
        var cells = row.cells || [];
        for (var i = 0; i < cells.length; i++) if (cells[i].textContent.trim()) return cells[i].textContent;
        return row.textContent;
    }

    function controlsIn(row) {
        return Array.from(row.querySelectorAll(CONTROLS)).filter(function (el) {
            return el.tagName !== 'LABEL' && rowOf(el) === row && !el.disabled && el.getClientRects().length > 0;
        });
    }

    function opens(row) { return row.hasAttribute('data-row-open') || !!row.querySelector('[data-row-open]'); }

    function send(el, name, detail, cancelable) {
        return el.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true, cancelable: !!cancelable, detail: detail }));
    }

    /* ── Picking ────────────────────────────────────────────────────────────── */

    function write(row, on) {
        var want = on ? 'true' : 'false';
        if (row.getAttribute('aria-selected') !== want) row.setAttribute('aria-selected', want);
        mirror(row);
    }

    function mirror(row) {
        var box = row.querySelector('input[data-row-check]');
        if (box && box.checked !== selected(row)) box.checked = selected(row);
    }

    function set(grid, item, reset, from, to, on) {
        var rows = rowsOf(grid), s = stateOf(grid);
        rows.forEach(function (row) {
            var i = indexOf(grid, row, rows);
            if (i >= from && i <= to) { if (!disabled(row)) write(row, on); else if (reset) write(row, false); }
            else if (reset) write(row, false);
        });
        var items = rows.filter(selected).map(valueOf);
        mark(grid, rows);
        s.any = items.length > 0 || (on && to >= from) || (!reset && s.any && countOf(grid, rows) > rows.length);
        send(grid, 'sedna-row-select', { item: item, reset: reset, from: from, to: to, selected: on, items: items });
    }

    /* A grid of tiles shows every checkbox while one tile is picked: a state of the grid, which costs
       nothing where nobody asks, as a `:has()` over `aria-selected` would on every page. */
    function mark(grid, rows) { grid.toggleAttribute('data-row-picked', rows.some(selected)); }

    function only(grid, row, index) {
        stateOf(grid).anchor = index;
        if (row && disabled(row)) return;
        set(grid, row ? valueOf(row) : null, true, index, index, true);
    }

    function toggle(grid, row, index, on) {
        stateOf(grid).anchor = index;
        if (disabled(row)) return;
        if (!multi(grid)) { only(grid, row, index); return; }
        set(grid, valueOf(row), false, index, index, on === undefined ? !selected(row) : on);
    }

    function extend(grid, row, index, add) {
        var s = stateOf(grid);
        if (s.anchor === null) s.anchor = index;
        set(grid, row ? valueOf(row) : null, !add, Math.min(s.anchor, index), Math.max(s.anchor, index), true);
    }

    /* ── Where the reader is ────────────────────────────────────────────────── */

    /* One tab stop: the row the reader is on, or the grid itself while that row is not in
       the page. */
    function settle(grid, rows, active) {
        var s = stateOf(grid);
        rows.forEach(function (r) {
            var want = r === active ? '0' : '-1';
            if (r.getAttribute('tabindex') !== want) r.setAttribute('tabindex', want);
        });
        if (!active && rows.length) {
            if (grid.getAttribute('tabindex') !== '0') grid.setAttribute('tabindex', '0');
            s.own = true;
        } else if (s.own) {
            s.own = false;
            grid.removeAttribute('tabindex');
        }
    }

    function scrollTowards(grid, index, rows) {
        if (!rows.length) return;
        var first = rows[0], last = rows[rows.length - 1];
        var from = indexOf(grid, first, rows), to = indexOf(grid, last, rows);
        var a = first.getBoundingClientRect(), b = last.getBoundingClientRect();
        var box = ui._.scrollerOf(first) || document.scrollingElement;
        var page = box === document.scrollingElement;
        var z = page ? 1 : ui._.zoomOf(box);
        var each = (b.bottom - a.top) / z / (to - from + 1);
        var top = page ? 0 : box.getBoundingClientRect().top;
        var place = box.scrollTop + (a.top - top) / z + (index - from) * each;
        box.scrollTo({ top: Math.max(0, place - box.clientHeight / 2), behavior: 'instant' });
    }

    /* Puts the focus on a row, scrolling to it first when it is not in the page. */
    function reach(grid, index) {
        var s = stateOf(grid), rows = rowsOf(grid), row = rowAt(grid, index, rows);
        s.at = index;
        if (row) {
            s.pending = null;
            s.value = valueOf(row);
            settle(grid, rows, row);
            row.focus({ preventScroll: true });
            row.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            // And out from under a sticky header.
            ui._.grid.revealRow(row);
            return row;
        }
        s.value = null;
        s.pending = s.pending && s.pending.index === index ? s.pending : { index: index, tries: 0 };
        settle(grid, rows, null);
        // The row that has the focus is about to be taken out of the page.
        holder = grid;
        if (document.activeElement !== grid) grid.focus({ preventScroll: true });
        scrollTowards(grid, index, rows);
        return null;
    }

    function lostFocus() {
        var a = document.activeElement;
        return (a === null || a === document.body) && document.hasFocus();
    }

    /* After a render: the controls of the new rows are out of the tab order, the stop is on
       the reader's row, and focus that fell to the page is back in the grid. */
    function refresh(grid) {
        var s = stateOf(grid), rows = rowsOf(grid);
        rows.forEach(function (row) {
            mirror(row);
            Array.from(row.querySelectorAll(CONTROLS)).forEach(function (el) {
                if (el.tagName === 'LABEL' || tamed.has(el) || rowOf(el) !== row) return;
                tamed.add(el);
                el.setAttribute('tabindex', '-1');
            });
        });
        mark(grid, rows);
        if (!rows.length) return;

        var row = null;
        if (s.at === null) {
            row = rows.filter(selected)[0] || rows[0];
        } else {
            // The same record first: a sort or a filter has given it another number.
            if (s.value !== null) row = rows.filter(function (r) { return valueOf(r) === s.value; })[0] || null;
            s.at = Math.min(s.at, Math.max(0, countOf(grid, rows) - 1));
            row = row || rowAt(grid, s.at, rows);
        }
        if (row && s.at !== null) { s.at = indexOf(grid, row, rows); s.value = valueOf(row); }

        if (s.pending) {
            if (document.activeElement !== grid && !lostFocus()) s.pending = null;
            else if (rowAt(grid, s.pending.index, rows)) { reach(grid, s.pending.index); return; }
            else if (s.pending.tries++ < TRIES) { scrollTowards(grid, s.pending.index, rows); return; }
            else s.pending = null;
        }
        settle(grid, rows, row);
        if (holder === grid && lostFocus()) (row || grid).focus({ preventScroll: true });
    }

    /* How many tiles stand side by side: the most rows that share a line. */
    function columnsOf(grid, rows) {
        if (grid.tagName === 'TABLE') return 1;
        var most = 1, run = 0, top = null;
        rows.forEach(function (r) {
            var t = r.getBoundingClientRect().top;
            run = top !== null && Math.abs(t - top) < 2 ? run + 1 : 1;
            top = t;
            most = Math.max(most, run);
        });
        return most;
    }

    function linesShown(grid, rows) {
        var box = ui._.scrollerOf(rows[0]);
        var height = box ? box.clientHeight * ui._.zoomOf(box) : window.innerHeight;
        var next = rows[columnsOf(grid, rows)];
        var line = next ? next.getBoundingClientRect().top - rows[0].getBoundingClientRect().top : rows[0].getBoundingClientRect().height;
        var head = grid.tHead && getComputedStyle(grid.tHead).position === 'sticky' ? grid.tHead.getBoundingClientRect().height : 0;
        return Math.max(1, Math.floor((height - head) / Math.max(1, line)) - 1);
    }

    /* The row a key leads to, or null for a key that is no move. */
    function target(e, grid, rows, at) {
        var count = countOf(grid, rows), cols = columnsOf(grid, rows), last = count - 1;
        var tiles = grid.tagName !== 'TABLE';
        // ⌘ with an arrow and Ctrl with a page key are the browser's.
        if (e.metaKey || (e.ctrlKey && /^Page/.test(e.key))) return null;
        function down(lines) {
            var line = Math.min(Math.floor(at / cols) + lines, Math.floor(last / cols));
            return Math.max(at, Math.min(last, line * cols + at % cols));
        }
        function up(lines) { return Math.max(0, Math.floor(at / cols) - lines) * cols + at % cols; }
        var forward = getComputedStyle(grid).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight';
        switch (e.key) {
            case 'ArrowDown': return down(1);
            case 'ArrowUp': return up(1);
            case 'PageDown': return down(linesShown(grid, rows));
            case 'PageUp': return up(linesShown(grid, rows));
            case 'Home': return 0;
            case 'End': return last;
            case 'ArrowLeft':
            case 'ArrowRight':
                return tiles ? Math.max(0, Math.min(last, at + (e.key === forward ? 1 : -1))) : null;
        }
        return null;
    }

    function open(grid, row) {
        if (disabled(row)) return;
        if (!send(grid, 'sedna-row-open', { item: valueOf(row), index: indexOf(grid, row) }, true)) return;
        var link = row.querySelector('a[href][data-row-open]');
        if (!link) return;
        opening = true;
        try { link.click(); } finally { opening = false; }
    }

    /* ── Events ─────────────────────────────────────────────────────────────── */

    function inControl(e, row) {
        var layer = e.target.closest('[popover], [role="menu"], [role="listbox"], dialog');
        if (layer && row.contains(layer)) return;
        if (e.key === 'Escape') {
            if (e.target.getAttribute('aria-expanded') === 'true') return;
            e.preventDefault();
            row.focus();
            return;
        }
        if (ui._.keepsKeys(e.target) || e.altKey || e.ctrlKey || e.metaKey || !/^Arrow(Left|Right)$/.test(e.key)) return;
        var all = controlsIn(row), at = all.indexOf(e.target);
        var forward = getComputedStyle(row).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight';
        var next = all[at + (e.key === forward ? 1 : -1)];
        e.preventDefault();
        if (next) next.focus();
    }

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || !(e.target instanceof Element) || ui._.composing(e)) return;
        if (ui.drag && ui.drag.active && ui.drag.active() !== null) return;
        var grid = gridOf(e.target);
        if (!grid) return;
        var row = rowOf(e.target);
        if (e.target !== grid && e.target !== row) { if (row) inControl(e, row); return; }

        var rows = rowsOf(grid), s = stateOf(grid);
        if (!rows.length || e.altKey) return;
        if (row) { s.at = indexOf(grid, row, rows); s.value = valueOf(row); }
        var at = s.at === null ? 0 : s.at;
        var primary = e.ctrlKey || e.metaKey;

        if (primary && (e.key === 'a' || e.key === 'A')) {
            if (!multi(grid)) return;
            e.preventDefault();
            set(grid, null, true, 0, countOf(grid, rows) - 1, true);
            return;
        }
        var to = target(e, grid, rows, at);
        if (to !== null) {
            e.preventDefault();
            var before = s.anchor === null ? at : s.anchor;
            var landed = reach(grid, to);
            if (e.shiftKey && multi(grid)) { s.anchor = before; extend(grid, landed, to, e.ctrlKey); }
            else if (!e.ctrlKey) only(grid, landed, to);
            else s.anchor = to;
            return;
        }
        if (e.key === 'Escape') {
            if (!s.any && !rows.some(selected)) return;
            e.preventDefault();
            set(grid, null, true, 0, -1, false);
            return;
        }
        if (!row) return;
        if (e.key === ' ') {
            e.preventDefault();
            if (e.shiftKey && multi(grid)) extend(grid, row, at, primary);
            else toggle(grid, row, at);
        } else if (e.key === 'Enter' && !primary && !e.shiftKey) {
            e.preventDefault();
            if (!e.repeat) open(grid, row);
        } else if (e.key === 'F2') {
            var first = controlsIn(row)[0];
            if (first) { e.preventDefault(); first.focus(); }
        } else if (e.key.length === 1 && !primary) {
            e.preventDefault();
            var hit = ui._.typeahead(s.typed, e.key, rows, row, labelOf);
            if (hit) { var i = indexOf(grid, hit, rows); reach(grid, i); only(grid, hit, i); }
            else if (countOf(grid, rows) > rows.length) send(grid, 'sedna-row-find', { text: s.typed.text, index: at });
        }
    });

    document.addEventListener('focusin', function (e) {
        var grid = gridOf(e.target);
        holder = grid;
        if (!grid) return;
        var s = stateOf(grid), row = rowOf(e.target);
        if (row) {
            var rows = rowsOf(grid);
            s.at = indexOf(grid, row, rows);
            s.value = valueOf(row);
            settle(grid, rows, row);
        } else if (e.target === grid && !s.pending && s.at !== null) reach(grid, s.at);
    });

    document.addEventListener('pointerdown', function (e) {
        finger = e.pointerType === 'touch';
        if (!gridOf(e.target)) holder = null;
    }, true);

    // A Shift click picks rows and must not select the text between them.
    document.addEventListener('mousedown', function (e) {
        if (e.shiftKey && e.button === 0 && rowOf(e.target) && !e.target.closest('input, textarea, select')) e.preventDefault();
    });

    /* The row's link picks, and opens only when `open` clicks it. Captured, so it is
       cancelled before the app's router hears it. */
    document.addEventListener('click', function (e) {
        if (opening || !(e.target instanceof Element)) return;
        var link = e.target.closest('a[data-row-open]');
        if (link && rowOf(link)) e.preventDefault();
    }, true);

    /* What was pressed when it is a control with a job of its own, and not the row. */
    function ownControl(target, row) {
        var control = target.closest(CONTROLS);
        return control && row.contains(control) && !control.matches('a[data-row-open]') ? control : null;
    }

    document.addEventListener('click', function (e) {
        if (opening || !(e.target instanceof Element)) return;
        var row = rowOf(e.target), grid = row && gridOf(row);
        if (!grid) return;
        var index = indexOf(grid, row), primary = e.ctrlKey || e.metaKey;
        var control = ownControl(e.target, row);
        if (control) {
            if (!control.matches('input[data-row-check]')) return;
            if (e.shiftKey && multi(grid)) extend(grid, row, index, true);
            else toggle(grid, row, index, control.checked);
            mirror(row);
            return;
        }
        reach(grid, index);
        if (finger && opens(row) && !stateOf(grid).any && !rowsOf(grid).some(selected)) open(grid, row);
        else if (e.shiftKey && multi(grid)) extend(grid, row, index, primary);
        else if (primary || (finger && multi(grid))) toggle(grid, row, index);
        else only(grid, row, index);
    });

    document.addEventListener('dblclick', function (e) {
        if (finger || e.shiftKey || e.ctrlKey || e.metaKey || !(e.target instanceof Element)) return;
        var row = rowOf(e.target);
        if (row && !ownControl(e.target, row)) open(gridOf(row), row);
    });

    ui.rowSelect = {
        /* Goes to a row by its number in the whole list, from 0, and picks it alone, as an
           arrow key does: the answer to `sedna-row-find`. */
        go: function (grid, index) {
            grid = ui._.el(grid);
            if (!grid || !grid.matches(SELECTOR)) return;
            var rows = rowsOf(grid), last = countOf(grid, rows) - 1;
            if (last < 0) return;
            index = Math.max(0, Math.min(last, Math.round(Number(index)) || 0));
            only(grid, reach(grid, index), index);
        },
        /* The `data-value`s of the picked rows that are in the page, in document order. */
        values: function (grid) {
            grid = ui._.el(grid);
            return grid ? rowsOf(grid).filter(selected).map(valueOf) : [];
        }
    };

    /* ── How many tiles fit ─────────────────────────────────────────────────────
       A virtualized `.file-grid` renders lines of tiles, `.file-grid-row`, so the app has to
       know how many stand in one. `data-tile-columns` on the grid holds the number the app
       rendered with; when the grid has room for another, `sedna-tile-columns` says it, and
       the app renders its lines again. */
    var sized = new WeakSet();

    function measure(grid) {
        if (!grid.isConnected || !grid.getClientRects().length) return;
        var tracks = getComputedStyle(grid).gridTemplateColumns.split(' ').filter(function (t) { return /px$/.test(t); }).length;
        if (tracks && String(tracks) !== grid.getAttribute('data-tile-columns')) send(grid, 'sedna-tile-columns', { columns: tracks });
    }

    var sizes = new ResizeObserver(function (entries) { entries.forEach(function (e) { measure(e.target); }); });

    function refreshAll() {
        Array.from(document.querySelectorAll(SELECTOR)).forEach(refresh);
        Array.from(document.querySelectorAll('[data-tile-columns]')).forEach(function (grid) {
            if (sized.has(grid)) return;
            sized.add(grid);
            sizes.observe(grid);
        });
    }

    var scheduled = false;
    function watch() {
        refreshAll();
        new MutationObserver(function () {
            if (scheduled || !document.querySelector(SELECTOR + ', [data-tile-columns]')) return;
            scheduled = true;
            requestAnimationFrame(function () { scheduled = false; refreshAll(); });
        }).observe(document.documentElement, {
            childList: true, subtree: true, attributes: true,
            attributeFilter: ['data-value', 'aria-rowindex', 'aria-rowcount', 'aria-selected']
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);
