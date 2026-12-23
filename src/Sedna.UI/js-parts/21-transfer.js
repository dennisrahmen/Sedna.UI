/* ── Transfer list, delegated ────────────────────────────────────────────────
   Two lists and the buttons between them: the reader chooses rows in one list and presses
   Add or Remove, or double-clicks a row. Add `data-transfer` to the container and mark the
   two lists and the buttons:

     <div class="transfer" data-transfer>
       <div class="form-field">
         <label class="form-label" for="t-from">Available</label>
         <select class="form-select" id="t-from" multiple size="6" data-transfer-from>…</select>
       </div>
       <div class="transfer-actions">
         <button class="btn btn--icon" type="button" data-transfer-add    aria-label="Add">…</button>
         <button class="btn btn--icon" type="button" data-transfer-remove aria-label="Remove">…</button>
       </div>
       <div class="form-field">
         <label class="form-label" for="t-to">Notified</label>
         <select class="form-select" id="t-to" name="notified" multiple size="6" data-transfer-to>…</select>
       </div>
       <p class="visually-hidden" aria-live="polite" data-transfer-live
          data-transfer-added="{count} added to {to}: {items}."
          data-transfer-removed="{count} removed from {from}: {items}."
          data-transfer-none="Nothing is chosen to move."></p>
     </div>

   THE APP MOVES THE ROWS. A press names the chosen rows and dispatches, on the container, a
   bubbling, cancelable `sedna-transfer` with `{ direction, values }` — `direction` is "add" or
   "remove", `values` the rows' values (an option's `value`, a listbox row's `data-value` or
   else its text). The script moves nothing, so the rows stay the framework's own: the app
   moves them in its state and renders. The rows it named are no longer chosen when the event
   arrives, which is what a move means.

   `data-transfer-managed` on the container is for a page with no app behind it — static
   markup posting a form. Then the script moves the rows itself, after the event, unless a
   handler cancelled it — the contract is the same in both modes: keeping the destination
   alphabetical where it already was, scrolls the first row moved into view, and sends `change`
   (and, for a listbox, `sedna-listbox-select`) on both lists after each move. It must not be
   used where a framework renders the rows: the script would be moving elements the framework
   owns. The destination is posted whole: a delegated `formdata` listener sets, under the
   destination's name, the value of every row in it — a select's own `name`, a listbox's
   `data-transfer-name` — and changes no DOM, so a form carries the answer however the rows
   were chosen. A handler that cancels `sedna-transfer` stops the move and its announcement.

   THE MOVE IS ANNOUNCED. The nearest `[data-transfer-live]` carries one sentence per outcome,
   in the app's own words, with {count}, {items} (the rows' text), {from} and {to} (the lists'
   names) filled in; a move with no sentence says nothing. Leave the element empty in the
   markup: this writes its text. A sentence repeated is made a change, so it is read again.

   A double-click on a row moves it on its own, which is what people try first. Selection is
   the platform's: a plain click chooses ONE row and drops the previous one, Ctrl or Shift
   extends — a staging choice, so nothing accumulates between moves. The lists may be
   `<select multiple>` or `.listbox`es (22-listbox.js).

   With scripting blocked the two lists are still two list boxes, still labelled; the buttons
   do nothing, which is why they are not the only way to choose.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    function isBox(list) { return list.classList.contains('listbox'); }

    /* A select's options, or a listbox's rows — a real array either way, taken before anything
       moves, because a live HTMLCollection would shorten underneath the loop that appends. */
    function rowsOf(list) {
        return isBox(list)
            ? Array.prototype.filter.call(list.querySelectorAll('[role="option"]'), function (o) { return o.closest('.listbox') === list; })
            : Array.prototype.slice.call(list.options);
    }
    function textOf(row) { return (row.text !== undefined ? row.text : row.textContent || '').trim(); }

    function selectedIn(list) {
        return rowsOf(list).filter(function (o) {
            return isBox(list)
                ? o.getAttribute('aria-selected') === 'true' && o.getAttribute('aria-disabled') !== 'true'
                : o.selected && !o.disabled;
        });
    }

    function unselect(list, row) {
        if (isBox(list)) { row.setAttribute('aria-selected', 'false'); row.removeAttribute('data-active'); }
        else row.selected = false;
    }

    /* Alphabetical, and only where the list was already in order. Re-sorting a list
       whose order is meaningful — a priority, a pipeline — would silently destroy
       it, so the check is whether the destination is sorted before the move, not a
       setting somebody has to know about. */
    function sorted(list) {
        var rows = rowsOf(list);
        for (var i = 1; i < rows.length; i++) {
            if (textOf(rows[i - 1]).localeCompare(textOf(rows[i])) > 0) return false;
        }
        return true;
    }

    function place(list, row) {
        var rows = rowsOf(list), at = null;
        for (var i = 0; i < rows.length; i++) {
            if (textOf(rows[i]).localeCompare(textOf(row)) > 0) { at = rows[i]; break; }
        }
        (at ? at.parentNode : list).insertBefore(row, at);
    }

    function valueOf(row) {
        if (row instanceof HTMLOptionElement) return row.value;
        var v = row.getAttribute && row.getAttribute('data-value');
        return v !== null && v !== undefined ? v : textOf(row);
    }

    /* The words a list goes by: its aria-label, the text of what aria-labelledby points at, or its label. */
    function nameOf(list) {
        if (!list) return '';
        var label = list.getAttribute('aria-label');
        if (label) return label.trim();
        var ids = (list.getAttribute('aria-labelledby') || '').split(/\s+/).filter(Boolean);
        var text = ids.map(function (id) { var el = document.getElementById(id); return el ? el.textContent.trim() : ''; }).join(' ').trim();
        if (text) return text;
        var own = list.labels && list.labels[0];
        return own ? own.textContent.trim() : '';
    }

    function liveFor(host) {
        for (var n = host; n && n.nodeType === 1; n = n.parentElement) {
            var live = n.matches('[data-transfer-live]') ? n : n.querySelector('[data-transfer-live]');
            if (live) return live;
        }
        return null;
    }

    /* One sentence in the app's words. The same sentence twice is not a change, so a screen
       reader would stay silent on the second one: a trailing no-break space makes it one. */
    function say(host, kind, from, to, rows) {
        var live = liveFor(host);
        var sentence = live && live.getAttribute('data-transfer-' + kind);
        if (!sentence) return;
        var said = sentence.replace(/\{(count|items|from|to)\}/g, function (all, name) {
            if (name === 'count') return String(rows.length);
            if (name === 'items') return rows.map(textOf).join(', ');
            return nameOf(name === 'from' ? from : to);
        });
        live.textContent = live.textContent === said ? said + '\u00a0' : said;
    }

    /* Only for a page with no framework behind it: the script moves the rows itself. */
    function carry(from, to, rows) {
        var inOrder = sorted(to);
        for (var i = 0; i < rows.length; i++) {
            unselect(from, rows[i]);
            if (inOrder) place(to, rows[i]); else to.appendChild(rows[i]);
        }

        // Nothing arrives chosen, and the destination's own choice is cleared: choosing is a staging act.
        if (isBox(to)) {
            rowsOf(to).forEach(function (o) { unselect(to, o); });
            to.removeAttribute('aria-activedescendant');
        } else to.selectedIndex = -1;
        if (rows[0].scrollIntoView) rows[0].scrollIntoView({ block: 'nearest' });

        notify(from);
        notify(to);
    }

    function notify(list) {
        list.dispatchEvent(new Event('change', { bubbles: true, composed: true }));
        if (isBox(list)) {
            list.dispatchEvent(new CustomEvent('sedna-listbox-select', {
                bubbles: true, composed: true,
                detail: { values: ui.listbox ? ui.listbox.values(list) : [] }
            }));
        }
    }

    function lists(host) {
        return {
            from: host.querySelector('[data-transfer-from]'),
            to: host.querySelector('[data-transfer-to]')
        };
    }

    /* A press: the chosen rows of one list go to the other. Returns how many were named. */
    function request(host, direction, rows) {
        var pair = lists(host);
        var from = direction === 'add' ? pair.from : pair.to;
        var to = direction === 'add' ? pair.to : pair.from;
        if (!from || !to) return 0;
        if (!rows.length) { say(host, 'none', from, to, rows); return 0; }

        var values = rows.map(valueOf);
        var kind = direction === 'add' ? 'added' : 'removed';
        // The rows named are no longer chosen when the event arrives, wherever the app puts them.
        rows.forEach(function (row) { unselect(from, row); });

        var allowed = host.dispatchEvent(new CustomEvent('sedna-transfer', {
            bubbles: true, composed: true, cancelable: true,
            detail: { direction: direction, values: values }
        }));
        // One contract for both modes: a cancel stops the move, and its announcement.
        if (!allowed) return 0;

        if (host.hasAttribute('data-transfer-managed')) carry(from, to, rows);
        say(host, kind, from, to, rows);
        return rows.length;
    }

    ui.transfer = {
        /* Names the rows chosen in the first list for the second. `host` is the element with
           data-transfer, or any element inside it. Returns how many rows were named, so a
           caller can tell "nothing was chosen" from "it did not run". */
        add: function (host) {
            var el = host && host.closest ? host.closest('[data-transfer]') : null;
            if (!el) return 0;
            var pair = lists(el);
            return request(el, 'add', pair.from ? selectedIn(pair.from) : []);
        },
        remove: function (host) {
            var el = host && host.closest ? host.closest('[data-transfer]') : null;
            if (!el) return 0;
            var pair = lists(el);
            return request(el, 'remove', pair.to ? selectedIn(pair.to) : []);
        }
    };

    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-transfer] [data-transfer-add], [data-transfer] [data-transfer-remove]');
        if (!btn || btn.disabled) return;

        e.preventDefault();
        if (btn.hasAttribute('data-transfer-add')) ui.transfer.add(btn);
        else ui.transfer.remove(btn);
    });

    /* The row under the pointer, not the whole selection: a double-click is aimed at
       one row, and taking the selection with it would move rows the reader had
       chosen minutes ago and forgotten about. */
    document.addEventListener('dblclick', function (e) {
        var option = e.target.closest('[data-transfer] option, [data-transfer] [role="option"]');
        if (!option || option.disabled || option.getAttribute('aria-disabled') === 'true') return;

        var list = option.closest('select, .listbox');
        var host = option.closest('[data-transfer]');
        if (!list || !host) return;

        var pair = lists(host);
        if (list !== pair.from && list !== pair.to) return;

        e.preventDefault();
        request(host, list === pair.from ? 'add' : 'remove', [option]);
    });

    /* The destination of a managed transfer is posted whole, whatever was chosen in it: a
       select posts only its chosen options and a listbox posts nothing. Sets the form's data
       and touches no element. */
    document.addEventListener('formdata', function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        var hosts = Array.prototype.slice.call(form.querySelectorAll('[data-transfer][data-transfer-managed]'));
        if (form.matches('[data-transfer][data-transfer-managed]')) hosts.unshift(form);
        for (var i = 0; i < hosts.length; i++) {
            var to = hosts[i].querySelector('[data-transfer-to]');
            var name = to ? (isBox(to) ? to.getAttribute('data-transfer-name') : to.name) : '';
            // A disabled select posts nothing, here as anywhere.
            if (!name || to.matches(':disabled')) continue;
            e.formData.delete(name);
            rowsOf(to).forEach(function (row) {
                var off = isBox(to) ? row.getAttribute('aria-disabled') === 'true' : row.disabled;
                if (!off) e.formData.append(name, valueOf(row));
            });
        }
    });

})(window.sednaUi);
