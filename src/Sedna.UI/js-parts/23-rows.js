/* ── Rows the app renders under an input ─────────────────────────────────────
   The keyboard over a result list whose rows the app writes on each keystroke, for the
   command palette (24-palette.js) and the header search (25-search.js). As in the combo
   field with data-combo-source="server", the app owns the rows and this file turns the
   keys into the click the app already handles. Focus stays in the input.

   What is written onto the app's elements is attributes the app does not render: the
   combobox and listbox roles, aria-activedescendant on the input, aria-selected on each
   row, `tabindex="-1"` on a row that is a link or a button, and an id on a row that has none.

   A RENDER KEEPS THE READER'S PLACE. Until an arrow key moves it the active row is the
   first one, whatever arrives. Once moved it is that row: the same element while its id
   stands, else the row that carries the id now — a framework reuses an element for another
   record, and writes a record into another element. So a row's id names its record.

   WHILE THE LIST IS BUSY — aria-busy="true" on it or on an element around it in the surface —
   its rows still answer the query before. Enter then picks only a row the reader moved to.

   THE RESULT IS SAID. The surface's live region is the app's, and so are its sentences,
   {count} and {query} filled in: `data-say-results`, `data-say-empty` and `data-say-loading`.
   The palette and the search say theirs through the same region where the script fills the list.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    /* A kind is one of the surfaces: { find(input), changed(surface), picked(surface) }.
       `find` answers { input, list, root, pane, live, dismissed } for an input it serves, else
       null. `dismissed` says the reader closed the surface: nothing more is said for it. */
    var kinds = [];
    var states = new WeakMap();   // input → { row, id, moved, fresh, typed }
    var told = new WeakMap();     // live region → what it last said


    function find(input) {
        if (!(input instanceof Element)) return null;
        for (var i = 0; i < kinds.length; i++) {
            var surface = kinds[i].find(input);
            if (surface) { surface.kind = kinds[i]; return surface; }
        }
        return null;
    }

    function stateOf(input) {
        if (!states.has(input)) states.set(input, { row: null, id: '', moved: false, fresh: true, typed: false });
        return states.get(input);
    }

    function rowsOf(s) {
        return Array.from(s.list.querySelectorAll('[role="option"]')).filter(function (row) {
            // In a panel that is closed, no row is.
            return !row.closest('[hidden]') && row.getAttribute('aria-disabled') !== 'true';
        });
    }

    function busy(s) {
        var by = s.list.closest('[aria-busy="true"]');
        return !!by && s.root.contains(by);
    }

    function write(el, name, value) {
        if (el.getAttribute(name) !== value) el.setAttribute(name, value);
    }

    function activate(s, row) {
        var state = stateOf(s.input);
        s.list.querySelectorAll('[role="option"]').forEach(function (other) {
            write(other, 'aria-selected', String(other === row));
        });
        state.row = row;
        if (!row) {
            state.id = '';
            s.input.removeAttribute('aria-activedescendant');
            return;
        }
        write(s.input, 'aria-activedescendant', ui._.idOf(row, 'sedna-row-'));
        state.id = row.id;
    }

    function settle(s) {
        var state = stateOf(s.input), rows = rowsOf(s), row = null;

        rows.forEach(function (r) { if (r.matches('a[href], button')) write(r, 'tabindex', '-1'); });

        if (state.moved) {
            row = rows.filter(function (r) { return r === state.row && r.id === state.id; })[0] ||
                rows.filter(function (r) { return r.id === state.id; })[0] || null;
            if (!row) state.moved = false;
        }
        if (row) { activate(s, row); return; }

        row = rows[0] || null;
        // A new answer is read from its top, with the heading over its first row in view.
        if (row && (state.fresh || row.id !== state.id)) s.pane.scrollTop = 0;
        state.fresh = false;
        activate(s, row);
    }

    function move(s, row) {
        stateOf(s.input).moved = true;
        activate(s, row);
        row.scrollIntoView({ block: 'nearest' });
    }

    /* One sentence in the app's words. Said once per state and query: a second render of the
       same answer is not news. */
    function tell(live, kind, count, query) {
        if (!live) return;
        var key = kind === 'loading' ? kind : [kind, count, query].join('\n');
        if (told.get(live) === key) return;
        told.set(live, key);
        ui._.say(live, 'data-say-' + kind, { count: count, query: query });
    }

    function hush(live) {
        if (!live || !told.has(live)) return;
        told.delete(live);
        live.textContent = '';
    }

    function announce(s) {
        var state = stateOf(s.input), query = s.input.value.trim();
        if (!query) { hush(s.live); return; }
        if (!state.typed || s.dismissed) return;
        var count = rowsOf(s).length;
        tell(s.live, busy(s) ? 'loading' : count ? 'results' : 'empty', count, query);
    }

    /* Only while a served input has the focus: a list nobody types over has no active row. */
    var watch = new MutationObserver(function (records) {
        var s = find(document.activeElement);
        if (!s) return;
        s.kind.changed(s);
        settle(s);
        var answered = records.some(function (r) {
            // The script hides and shows a list that is its own panel.
            if (r.attributeName === 'hidden' && r.target === s.root) return false;
            return s.list.contains(r.target) || (r.attributeName === 'aria-busy' && s.root.contains(r.target));
        });
        if (answered) announce(s);
    });

    document.addEventListener('focusin', function (e) {
        watch.disconnect();
        var s = find(e.target);
        if (!s) return;
        watch.observe(document.documentElement, {
            childList: true, subtree: true,
            attributes: true, attributeFilter: ['id', 'hidden', 'aria-disabled', 'aria-busy']
        });
        s.kind.changed(s);
        settle(s);
    });

    document.addEventListener('input', function (e) {
        var s = find(e.target);
        if (!s) return;
        var state = stateOf(s.input);
        state.moved = false;
        state.fresh = true;
        state.typed = true;
        s.kind.changed(s);
        settle(s);
        if (!s.input.value.trim()) hush(s.live);
    });

    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || ui._.composing(e) || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
        if (['ArrowDown', 'ArrowUp', 'Home', 'End', 'Enter'].indexOf(e.key) < 0) return;
        var s = find(e.target);
        if (!s) return;

        // The rows are read when the key is pressed, so a render since the last one counts.
        settle(s);
        var state = stateOf(s.input), rows = rowsOf(s), at = rows.indexOf(state.row);
        if (e.key === 'Enter') {
            if (!state.row) return;
            e.preventDefault();
            if (!e.repeat && (state.moved || !busy(s))) state.row.click();
            return;
        }
        if (!rows.length) {
            // Nothing to move over, and nothing for the page to scroll by either.
            if (ui._.keyIdle(e.target, e.key)) e.preventDefault();
            return;
        }
        e.preventDefault();
        if (e.key === 'ArrowDown') move(s, rows[(at + 1) % rows.length]);
        else if (e.key === 'ArrowUp') move(s, rows[(at - 1 + rows.length) % rows.length]);
        else move(s, e.key === 'Home' ? rows[0] : rows[rows.length - 1]);
    });

    /* The surface a pointer is over, from the list rather than the input. */
    function over(target) {
        if (!(target instanceof Element) || !target.closest('[role="listbox"]')) return null;
        var s = find(document.activeElement);
        return s && s.list.contains(target) ? s : null;
    }

    // A press on a row must not take the focus: typing goes on where it was.
    document.addEventListener('mousedown', function (e) {
        if (over(e.target)) e.preventDefault();
    });

    document.addEventListener('click', function (e) {
        if (!(e.target instanceof Element)) return;
        var row = e.target.closest('[role="option"]');
        if (!row || row.getAttribute('aria-disabled') === 'true') return;
        // A link opened elsewhere leaves the reader here.
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        for (var i = 0; i < kinds.length; i++) {
            var input = kinds[i].inputOf(row);
            if (input) { done(input); return; }
        }
    });

    /* After the click has reached everyone: this handler may run before a framework's, and
       clearing the query first would have the app render the row away under its own click. */
    function done(input) {
        setTimeout(function () {
            var s = find(input);
            if (s) s.kind.picked(s);
        });
    }

    /* The next time this input is used starts from the first row. */
    function reset(input) {
        states.delete(input);
        if (!input.value) return;
        input.value = '';
        // The event is what a framework's binding hears; assigning the value alone is not.
        input.dispatchEvent(new Event('input', { bubbles: true }));
        states.delete(input);
    }

    ui._.rows = {
        serve: function (kind) { kinds.push(kind); },
        move: move,
        find: find,
        tell: tell,
        hush: hush,
        reset: reset
    };

})(window.sednaUi);
