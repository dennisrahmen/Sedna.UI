/* ── Combo field, delegated ──────────────────────────────────────────────────
   The keyboard, the open state and the filtering behind `.form-combo`. Add
   data-combo to the field, naming what it picks:

     data-combo="single"    one value; picking closes the list
     data-combo="multi"     chips; the list stays open while you pick
     data-combo="free"      what is typed becomes a chip; suggestions are optional

     data-combo-source="server"   the app filters, so the script does not hide rows
     data-combo-managed           the script keeps the selection itself (see below)

   THE SELECTION IS THE PAGE'S. In a Blazor app the chips and the options render
   from the app's state, and this file turns key presses into the events that app
   already handles:

     Enter on an option        clicks it
     Enter on a group action   clicks it
     a data-combo-toggle-group action clicked
                               clicks each row of its group that has to change
     Backspace, twice          clicks the last chip's .chip-dismiss
     free entry committed      one `change` on the input per entry, then clears it
     the list scrolled down    clicks the .form-combo-more after it

   So `@onclick` on an option and a chip's dismiss button, `@onchange` on a free
   entry's input and `@bind:event="oninput"` for the query are the whole
   integration. The script adds, removes and selects nothing in that markup —
   Blazor holds references to it, and a node this file inserted or removed would
   break its next render.

   What it DOES write is attributes the app never renders: aria-expanded and
   aria-activedescendant on the input, `hidden` on a filtered option, data-active
   on the keyboard's option or group action, data-armed on a chip, and
   data-all-selected on a group heading whose every row is selected. None of
   those is in Blazor's render tree, so a diff never reverts them. The match highlight is painted
   through the CSS Custom Highlight API and touches no text node at all.

   data-combo-managed is for a page with no app behind it — a static form, this
   catalogue. The script then selects options, fills `.form-combo-value` and the
   `input[data-combo-field]` of a single select, and builds each chip from the
   `<template data-combo-chip>` in the field, putting the value into any hidden
   input the template holds so the form posts it. `{label}` in the template's
   attributes is replaced with the chip's label. Leave data-combo-managed off
   wherever C# renders the chips: both would add one.

   THE FIELD'S CHANGES ARE SAID. The nearest `[data-combo-live]` is the app's polite live region,
   and its attributes are the app's sentences — {label}, {labels} and {query} filled in:

     data-combo-added="{label} added."          a chip was added (a managed field)
     data-combo-removed="{label} removed."      a chip was removed (a managed field)
     data-combo-cleared="Every address removed."
     data-combo-invalid="{labels} is not an e-mail address."   an entry was refused
     data-combo-empty="Nothing matches {query}."   the filter left no option

   A sentence the app did not write is not said. `data-combo-invalid` is also written into the
   `[data-combo-error]` element, shown while an entry is refused and hidden again once none is,
   so the message the input's `aria-describedby` names says why it is `aria-invalid`. Where C#
   renders the chips the app says what it changed in its own region; the script has no part in it.

   A TREE SELECT is the same field with a `.tree` (role="tree") in the panel in place of
   the listbox. Its items are the options: ↓ ↑ move between the visible ones, → ← open
   and close a branch while nothing is typed (mirrored in RTL), Enter clicks the item's
   row, and typing hides the branches with no match and opens those holding one. The
   tree's own script (22-tree.js) picks or ticks the item on that click and dispatches
   its events; a managed field then shows the picks — the picked item's label, or a chip
   per picked item, a whole ticked branch being one chip.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var score = ui._.score;
    var MATCH = 'sedna-combo-match';

    /* An address has one @ and a dot in its domain. The browser's own `type=email`
       check accepts `ops@example`, which is exactly the typo a recipient field has
       to catch. */
    var EMAIL = /^[^\s@]+@[^\s@.]+(\.[^\s@.]+)+$/;

    var quiet = false;        // true while this file dispatches its own input event
    var lastMore = null;      // the .form-combo-more clicked last, and when
    var lastMoreAt = 0;
    var openedByPress = null; // a toggle whose own press opened its field through focus


    function hostOf(node) {
        var el = node && node.nodeType === 1 ? node : node && node.parentElement;
        return el && el.closest ? el.closest('[data-combo]') : null;
    }

    function inputOf(host) { return host.querySelector('.form-combo-input'); }
    function boxOf(host) { return host.querySelector('.form-combo-box'); }
    function listOf(host) { return host.querySelector('.form-combo-list, .form-combo-panel > [role="tree"]'); }
    function treeOf(host) { return host.querySelector('.form-combo-panel > [role="tree"]'); }
    function isTreeItem(el) { return !!el && el.getAttribute('role') === 'treeitem'; }
    function inline(host) { return host.classList.contains('form-combo--inline'); }
    function managed(host) { return host.hasAttribute('data-combo-managed'); }
    function fromServer(host) { return host.getAttribute('data-combo-source') === 'server'; }

    function modeOf(host) {
        var mode = host.getAttribute('data-combo');
        return mode === 'multi' || mode === 'free' ? mode : 'single';
    }

    function isOpen(host) {
        var input = inputOf(host);
        return !!input && input.getAttribute('aria-expanded') === 'true';
    }

    function isComboInput(el) {
        return !!(el && el.classList && el.classList.contains('form-combo-input') && hostOf(el));
    }

    function options(host) {
        var list = listOf(host);
        return list ? Array.from(list.querySelectorAll('.form-combo-option')) : [];
    }

    function enabled(option) { return option.getAttribute('aria-disabled') !== 'true'; }
    function selected(option) { return option.getAttribute('aria-selected') === 'true'; }

    function reachable(host) {
        var tree = treeOf(host);
        if (tree) return ui._.tree.visible(tree).filter(enabled);
        return options(host).filter(function (o) { return !o.hidden && enabled(o); });
    }

    /* Where the arrow keys stop, in document order: every reachable option, and the
       action in each group heading that is on screen. An action is never where the
       keyboard starts — settle() picks from the options — so Enter straight after
       opening never ticks a whole group. */
    function stops(host) {
        if (treeOf(host)) return reachable(host);
        var list = listOf(host);
        if (!list) return [];
        return Array.from(list.querySelectorAll('.form-combo-option, .form-combo-group-action')).filter(function (el) {
            if (el.classList.contains('form-combo-option')) return !el.hidden && enabled(el);
            var heading = el.closest('.form-combo-group');
            return !el.disabled && !(heading && heading.hidden);
        });
    }

    // ── Groups ─────────────────────────────────────────────────────────────────

    /* A group is its heading and the options after it, up to the next heading. */
    function rowsOf(heading) {
        var rows = [];
        for (var next = heading.nextElementSibling; next && !next.classList.contains('form-combo-group'); next = next.nextElementSibling) {
            if (next.classList.contains('form-combo-option')) rows.push(next);
        }
        return rows;
    }

    function multiselectable(host) {
        var list = listOf(host);
        return !!list && list.getAttribute('aria-multiselectable') === 'true';
    }

    /* data-all-selected on each heading whose every enabled row is selected, which
       is what picks the label a group action shows. Rows hidden by the query count:
       the action is about the group, not about what the query left. */
    function mark(host) {
        if (!multiselectable(host)) return;
        Array.from(listOf(host).querySelectorAll('.form-combo-group')).forEach(function (heading) {
            var rows = rowsOf(heading).filter(enabled);
            var all = rows.length > 0 && rows.every(selected);
            if (heading.hasAttribute('data-all-selected') !== all) {
                if (all) heading.setAttribute('data-all-selected', '');
                else heading.removeAttribute('data-all-selected');
            }
        });
    }

    /* Selects every enabled row of the group, or, when every one already is,
       deselects them all — by clicking each row that has to change, so the app's
       own click handler on an option is all it takes, and a managed field selects
       them through the same path a pointer does. */
    function toggleGroup(host, action) {
        var heading = action.closest('.form-combo-group');
        if (!heading || !multiselectable(host)) return;
        var rows = rowsOf(heading).filter(enabled);
        var all = rows.length > 0 && rows.every(selected);
        rows.forEach(function (o) { if (selected(o) === all) o.click(); });
        mark(host);
    }

    function chips(host) {
        var box = boxOf(host);
        return box ? Array.from(box.querySelectorAll(':scope > .chip')) : [];
    }

    /* The text an option is matched on. `.form-combo-option-text` when the row has
       one, so a trailing code or count is not searched as if it were the name. */
    function textOf(option) {
        if (isTreeItem(option)) return ui._.tree.labelEl(option);
        return option.querySelector('.form-combo-option-text') || option;
    }

    function labelOf(option) {
        return option.hasAttribute('data-label')
            ? option.getAttribute('data-label')
            : textOf(option).textContent.trim();
    }

    function valueOf(option) {
        return option.hasAttribute('data-value') ? option.getAttribute('data-value') : labelOf(option);
    }

    function query(host) {
        var input = inputOf(host);
        return input ? input.value.trim() : '';
    }

    /* Sets the query and says so, so a binding on the input — Blazor's included —
       sees the same value the reader does. */
    function setQuery(input, text) {
        if (input.value === text) return;
        input.value = text;
        quiet = true;
        try { input.dispatchEvent(new Event('input', { bubbles: true })); }
        finally { quiet = false; }
    }

    // ── Filtering and the highlight ────────────────────────────────────────

    function filter(host) {
        var tree = treeOf(host);
        if (tree) {
            if (!fromServer(host)) ui._.tree.filter(tree, query(host));
            paint(host);
            return;
        }
        if (!fromServer(host)) {
            var q = query(host);
            options(host).forEach(function (o) {
                var hide = !!q && score(q, labelOf(o), 0) < 0;
                if (o.hidden !== hide) o.hidden = hide;
            });

            // A group heading goes when every row under it has.
            var list = listOf(host), heading = null, any = false;
            if (list) {
                Array.from(list.children).forEach(function (child) {
                    if (child.classList.contains('form-combo-group')) {
                        if (heading && heading.hidden === any) heading.hidden = !any;
                        heading = child;
                        any = false;
                    } else if (child.classList.contains('form-combo-option') && !child.hidden) {
                        any = true;
                    }
                });
                if (heading && heading.hidden === any) heading.hidden = !any;
            }
        }
        mark(host);
        paint(host);
        nothing(host);
    }

    /* The filter left no option: said once, and again after something matched in between. */
    function nothing(host) {
        var q = query(host);
        var none = !!q && !fromServer(host) && options(host).every(function (o) { return o.hidden; });
        if (empty.get(host) === none) return;
        empty.set(host, none);
        if (none) say(host, 'empty', { query: q });
    }

    /* Where the query sits in a label, as [start, end) runs: the substring when
       there is one, otherwise each character of the subsequence `score` found. */
    function runs(q, text) {
        var n = q.toLowerCase(), h = text.toLowerCase();
        var at = h.indexOf(n);
        if (at >= 0) return [[at, at + n.length]];

        var out = [], from = 0;
        for (var i = 0; i < n.length; i++) {
            if (n[i] === ' ') continue;
            var found = h.indexOf(n[i], from);
            if (found < 0) return [];
            var last = out[out.length - 1];
            if (last && last[1] === found) last[1] = found + 1;
            else out.push([found, found + 1]);
            from = found + 1;
        }
        return out;
    }

    function rangesIn(root, spans) {
        var walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
        var nodes = [], node;
        while ((node = walker.nextNode())) nodes.push(node);

        var out = [];
        spans.forEach(function (span) {
            var range = document.createRange(), offset = 0, started = false;
            for (var i = 0; i < nodes.length; i++) {
                var len = nodes[i].data.length;
                if (!started && span[0] < offset + len) {
                    range.setStart(nodes[i], span[0] - offset);
                    started = true;
                }
                if (started && span[1] <= offset + len) {
                    range.setEnd(nodes[i], span[1] - offset);
                    out.push(range);
                    return;
                }
                offset += len;
            }
        });
        return out;
    }

    function paint(host) {
        var q = query(host);
        if (!q || !isOpen(host)) { CSS.highlights.delete(MATCH); return; }

        var highlight = new Highlight();
        var tree = treeOf(host);
        (tree ? ui._.tree.items(tree) : options(host)).forEach(function (o) {
            if (o.hidden) return;
            var target = textOf(o);
            rangesIn(target, runs(q, target.textContent)).forEach(function (r) { highlight.add(r); });
        });
        CSS.highlights.set(MATCH, highlight);
    }

    // ── The keyboard's option ──────────────────────────────────────────────

    function activeOf(host) {
        var list = listOf(host);
        return list ? list.querySelector('.form-combo-option[data-active], .form-combo-group-action[data-active], [role="treeitem"][data-active]') : null;
    }

    /* `option` is an option or a group action: both are where the keyboard can be. */
    function setActive(host, option, scroll) {
        var input = inputOf(host), list = listOf(host);
        if (list) Array.from(list.querySelectorAll('[data-active]')).forEach(function (o) {
            if (o !== option) o.removeAttribute('data-active');
        });

        if (!option) {
            if (input) input.removeAttribute('aria-activedescendant');
            return;
        }
        if (!option.hasAttribute('data-active')) option.setAttribute('data-active', '');
        input.setAttribute('aria-activedescendant', ui._.idOf(option, 'sedna-combo-option-'));
        if (scroll && option.scrollIntoView) option.scrollIntoView({ block: 'nearest' });
    }

    /* Keeps the keyboard's option valid after a filter or a render. A free entry
       has none until an arrow key picks one, so Enter adds what was typed. */
    function settle(host, fresh) {
        var active = activeOf(host), rows = reachable(host);
        if (!fresh && active && stops(host).indexOf(active) >= 0) { setActive(host, active); return; }
        if (modeOf(host) === 'free') { setActive(host, null); return; }

        var chosen = rows.filter(function (o) { return o.getAttribute('aria-selected') === 'true'; })[0];
        // In a filtered tree the first row may be a parent kept only for its match; the
        // keyboard starts on the first item that matches itself.
        var q = query(host);
        var first = q && treeOf(host)
            ? rows.filter(function (o) { return score(q, ui._.tree.labelOf(o), 0) >= 0; })[0]
            : null;
        setActive(host, (!q && chosen) || first || rows[0] || null, true);
    }

    function move(host, step) {
        var rows = stops(host);
        if (!rows.length) return;
        var at = rows.indexOf(activeOf(host));
        go(host, rows, at < 0 ? (step > 0 ? 0 : rows.length - 1) : at + step);
    }

    function go(host, rows, to) {
        if (!rows.length) return;
        setActive(host, rows[Math.max(0, Math.min(rows.length - 1, to))], true);
        requestMore(host);
    }

    /* How many rows the list shows at once, which is how far Page Up and Page Down go. */
    function page(host) {
        var list = listOf(host), row = activeOf(host) || reachable(host)[0];
        return Math.max(1, Math.floor((list ? list.clientHeight : 0) / ((row && row.offsetHeight) || 1)) - 1);
    }

    // ── Open and closed ────────────────────────────────────────────────────

    function open(host) {
        var input = inputOf(host);
        if (!input || input.disabled || input.readOnly) return;
        if (!host.querySelector('.form-combo-panel')) return;

        if (!isOpen(host)) input.setAttribute('aria-expanded', 'true');
        filter(host);
        settle(host);
        stand(host);
        requestMore(host);
    }

    /* On a phone the panel is a sheet on the bottom edge, and a field low on the page would be
       under it, with what is typed in it out of sight. The field goes to the top of what scrolls
       round it, clear of what is stuck there; where nothing can scroll it that far, the panel
       hangs off the field instead, as on a wider screen (`data-combo-anchored`). */
    var stood = new WeakMap();
    /* Whether a field is still where opening its list put it: the scroll that did so is not the reader's. */
    ui._.comboStands = function (host) {
        return stood.has(host) && Math.abs(boxOf(host).getBoundingClientRect().top - stood.get(host)) < 1;
    };

    function stand(host) {
        var panel = host.querySelector('.form-combo-panel'), box = boxOf(host);
        host.removeAttribute('data-combo-anchored');
        stood.delete(host);
        if (!box || inline(host) || !ui._.sheetWidth()) return;
        if (!covered()) return;
        box.scrollIntoView({ block: 'start', behavior: 'instant' });
        if (covered()) host.setAttribute('data-combo-anchored', '');
        stood.set(host, box.getBoundingClientRect().top);

        function covered() { return box.getBoundingClientRect().bottom > panel.getBoundingClientRect().top; }
    }

    function close(host) {
        var input = inputOf(host);
        if (!input) return;
        if (!inline(host) && isOpen(host)) input.setAttribute('aria-expanded', 'false');
        setActive(host, null);
        paint(host);
    }

    // ── Chips ──────────────────────────────────────────────────────────────

    function disarm(host) {
        chips(host).forEach(function (c) { if (c.hasAttribute('data-armed')) c.removeAttribute('data-armed'); });
    }

    function backspace(host, e) {
        var all = chips(host), last = all[all.length - 1];
        if (!last) return;
        e.preventDefault();

        if (!last.hasAttribute('data-armed')) { last.setAttribute('data-armed', ''); return; }
        last.removeAttribute('data-armed');
        var dismiss = last.querySelector('.chip-dismiss');
        if (dismiss) dismiss.click();
    }

    function findChip(host, value) {
        var key = String(value).toLowerCase();
        return chips(host).filter(function (c) {
            return (c.getAttribute('data-value') || '').toLowerCase() === key;
        })[0] || null;
    }

    /* One sentence in the app's words into the field's live region. */
    function say(host, kind, values) {
        return ui._.say(host.querySelector('[data-combo-live]'), 'data-combo-' + kind, values);
    }

    var refused = new WeakMap();
    var empty = new WeakMap();

    function addChip(host, value, label) {
        var chip = ui._.fill(host.querySelector('template[data-combo-chip]'));
        var input = inputOf(host);
        if (!chip || !input || findChip(host, value)) return;

        chip.setAttribute('data-value', value);
        [chip].concat(Array.from(chip.querySelectorAll('*'))).forEach(function (el) {
            Array.from(el.attributes).forEach(function (a) {
                if (a.value.indexOf('{label}') >= 0) el.setAttribute(a.name, a.value.split('{label}').join(label));
            });
        });
        var text = chip.querySelector('.chip-label');
        if (text) text.textContent = label;
        Array.from(chip.querySelectorAll('input[type="hidden"]')).forEach(function (h) { h.value = value; });

        input.parentNode.insertBefore(chip, input);
        say(host, 'added', { label: label });
    }

    function unselect(host, value) {
        options(host).forEach(function (o) {
            if (valueOf(o) === value) o.setAttribute('aria-selected', 'false');
        });
    }

    function validate(host) {
        if (host.getAttribute('data-combo-validate') !== 'email') return;
        var input = inputOf(host), bad = false;
        chips(host).forEach(function (c) {
            var invalid = !EMAIL.test(c.getAttribute('data-value') || '');
            c.classList.toggle('chip--invalid', invalid);
            bad = bad || invalid;
        });
        if (bad) input.setAttribute('aria-invalid', 'true');
        else input.removeAttribute('aria-invalid');

        // The message the input's aria-describedby names, and one announcement when the set refused changes.
        var labels = chips(host).filter(function (c) { return c.classList.contains('chip--invalid'); })
            .map(function (c) { return c.getAttribute('data-value') || ''; }).join(', ');
        var error = host.querySelector('[data-combo-error]');
        var sentence = host.querySelector('[data-combo-live]');
        var text = sentence ? (sentence.getAttribute('data-combo-invalid') || '').replace(/\{(labels|label)\}/g, function () { return labels; }) : '';
        if (error) {
            if (bad && text) error.textContent = text;
            error.hidden = !(bad && text);
        }
        if (refused.get(host) !== labels) {
            refused.set(host, labels);
            if (bad) say(host, 'invalid', { label: labels, labels: labels });
        }
    }

    /* A managed field's own selection. Only ever reached with data-combo-managed —
       an app's markup is the app's. */
    function selectManaged(host, option) {
        var mode = modeOf(host), value = valueOf(option), label = labelOf(option);

        if (mode === 'single') {
            options(host).forEach(function (o) { o.setAttribute('aria-selected', String(o === option)); });
            var shown = host.querySelector('.form-combo-value');
            if (shown) shown.textContent = label;
            var field = host.querySelector('input[data-combo-field]');
            if (field) field.value = value;
            return;
        }

        var on = mode === 'free' || option.getAttribute('aria-selected') !== 'true';
        option.setAttribute('aria-selected', String(on));
        if (on) addChip(host, value, label);
        else {
            var chip = findChip(host, value);
            if (chip) chip.remove();
        }
        validate(host);
    }

    /* A managed tree select's picks, read back from the tree after its script has
       changed them: the label of the one picked, or a chip per pick. */
    function syncTree(host) {
        var tree = treeOf(host);
        var picks = ui._.tree.picked(tree);
        if (modeOf(host) === 'single') {
            var one = picks[0];
            var shown = host.querySelector('.form-combo-value');
            if (shown) shown.textContent = one ? ui._.tree.labelOf(one) : '';
            var field = host.querySelector('input[data-combo-field]');
            if (field) field.value = one ? ui._.tree.valueOf(one) : '';
            return;
        }
        var values = picks.map(ui._.tree.valueOf);
        chips(host).forEach(function (c) {
            if (values.indexOf(c.getAttribute('data-value')) < 0) c.remove();
        });
        picks.forEach(function (item) { addChip(host, ui._.tree.valueOf(item), ui._.tree.labelOf(item)); });
        validate(host);
    }

    /* Unpicks or unticks the tree item a dismissed chip stood for. */
    function untree(host, value) {
        var tree = treeOf(host);
        ui._.tree.items(tree).forEach(function (item) {
            if (ui._.tree.valueOf(item) !== value) return;
            if (item.hasAttribute('aria-checked')) ui._.tree.setChecked(item, false);
            else ui._.tree.setSelected(item, false);
        });
        syncTree(host);
    }

    /* A tree item's row was clicked. The tree's script, which hears the click first, has
       already picked, ticked, opened or closed it. */
    function pickedTree(host, item, onToggle) {
        var input = inputOf(host);
        var pickable = (item.hasAttribute('aria-selected') || item.hasAttribute('aria-checked')) && enabled(item);
        if (managed(host) && pickable && !onToggle) syncTree(host);
        var clear = function () { if (input.value) setQuery(input, ''); };
        if (onToggle || !pickable || modeOf(host) === 'multi') {
            if (isOpen(host)) setActive(host, item);
            input.focus();
            if (pickable && !onToggle) setTimeout(clear, 0);
            return;
        }
        close(host);
        input.focus();
        setTimeout(clear, 0);
    }

    function picked(host, option) {
        if (option.getAttribute('aria-disabled') === 'true') return;
        var input = inputOf(host);
        if (managed(host)) { selectManaged(host, option); mark(host); }

        // The query is emptied after the click has finished reaching the app, not
        // during it: emptying fires `input`, and an app that drops its server results on
        // an empty query removed the clicked row — and its @onclick — before Blazor
        // delivered the click.
        var clear = function () { if (input.value) setQuery(input, ''); };
        if (modeOf(host) === 'multi') {
            setActive(host, option);
            setTimeout(clear, 0);
            input.focus();
            return;
        }
        close(host);
        input.focus();
        setTimeout(clear, 0);
    }

    // ── Free entry ─────────────────────────────────────────────────────────

    /* An address never holds a space, so a pasted list of them may be split on one.
       Any other entry — a tag, a place — may, so it is split on commas, semicolons
       and line breaks only. */
    function splitter(host) {
        var input = inputOf(host);
        var email = host.getAttribute('data-combo-validate') === 'email' ||
            (input && (input.type === 'email' || input.getAttribute('inputmode') === 'email'));
        return email ? /[,;\s]+/ : /[,;\r\n\t]+/;
    }

    function commit(host, raw) {
        var input = inputOf(host);
        /* An array, not an object used as a set: the keys are whatever the reader
           typed, and `constructor` or `__proto__` as a property name reads a value
           that is already there — the entry was skipped as a duplicate — or writes
           to the prototype. */
        var seen = chips(host).map(function (c) { return (c.getAttribute('data-value') || '').toLowerCase(); });
        var entries = [];

        String(raw).split(splitter(host)).forEach(function (part) {
            var entry = part.trim(), key = entry.toLowerCase();
            if (!entry || seen.indexOf(key) >= 0) return;
            seen.push(key);
            entries.push(entry);
        });

        if (managed(host)) {
            entries.forEach(function (entry) { addChip(host, entry, entry); });
            validate(host);
        } else {
            /* One `change` per entry, carrying that entry as the input's value. The
               value cannot carry a list: a text input strips line breaks from
               whatever is assigned to it. */
            entries.forEach(function (entry) {
                input.value = entry;
                input.dispatchEvent(new Event('change', { bubbles: true }));
            });
        }

        setQuery(input, '');
        close(host);
    }

    // ── Server lists: the next page ────────────────────────────────────────

    /* Clicks the panel's .form-combo-more once the list is scrolled to within a row
       of its end — or at once, when the page is too short to scroll. The button
       sits after the list, not in it: a listbox may hold only options.

       Nothing is clicked while the list is busy, and the same button is not
       clicked twice inside a second — an app that re-renders one button for every
       page would otherwise be asked for the next page before the last arrived. */
    function requestMore(host) {
        var list = listOf(host);
        if (!list || !isOpen(host) || list.getAttribute('aria-busy') === 'true') return;

        var more = host.querySelector('.form-combo-more');
        if (!more || more.disabled || more.hidden) return;

        var row = more.offsetHeight || list.clientHeight / 8;
        if (list.scrollHeight - list.scrollTop - list.clientHeight > row) return;
        if (more === lastMore && Date.now() - lastMoreAt < 1000) return;

        lastMore = more;
        lastMoreAt = Date.now();
        more.click();
    }

    // ── Public ─────────────────────────────────────────────────────────────

    ui.combo = {
        /* Opens or closes the field that `target`, an element or its id, is or is inside. */
        open: function (target) { var host = hostOf(ui._.el(target)); if (host) open(host); },
        close: function (target) { var host = hostOf(ui._.el(target)); if (host) close(host); }
    };

    // ── Delegated handlers ─────────────────────────────────────────────────

    /* Focus stays in the input for the whole interaction, which is what the
       combobox pattern asks for — so a press anywhere else in the field is
       cancelled before it can move focus and close the list under the pointer. The
       click that follows still lands. */
    document.addEventListener('mousedown', function (e) {
        var host = hostOf(e.target);
        if (!host) return;
        var input = inputOf(host);
        if (!input || input.disabled || e.target === input) return;

        var inPanel = e.target.closest('.form-combo-panel');
        var inBox = e.target.closest('.form-combo-box');
        if (!inPanel && !inBox) return;
        if (inPanel && e.target.closest('input, textarea, select')) return;

        e.preventDefault();
        // Read before focusing: a collapsed field opens on focus, and toggling after
        // that would shut the list the same press just opened.
        var wasOpen = isOpen(host);
        if (document.activeElement !== input) input.focus();
        var toggle = e.target.closest('.form-combo-toggle');
        openedByPress = toggle && !wasOpen && isOpen(host) ? toggle : null;

        if (inBox && !e.target.closest('button, .chip') && modeOf(host) !== 'free') {
            if (wasOpen) close(host); else open(host);
        }
    });

    /* A collapsed field shows every chip once it has focus, and the list with them —
       the reader came to change the picks, and the whole set is only readable next
       to the options. Focus only: Escape closes it and it stays closed. */
    document.addEventListener('focusin', function (e) {
        var input = e.target;
        if (!isComboInput(input)) return;
        var host = hostOf(input);
        if (!host.classList.contains('form-combo--collapse') || modeOf(host) === 'free') return;
        if (e.relatedTarget && host.contains(e.relatedTarget)) return;
        open(host);
    });

    document.addEventListener('click', function (e) {
        var host = hostOf(e.target);
        if (!host) return;
        var input = inputOf(host);
        if (!input) return;

        if (e.target === input) {
            if (!isOpen(host) && modeOf(host) !== 'free') open(host);
            return;
        }

        var option = e.target.closest('.form-combo-option');
        if (option && host.contains(option)) { picked(host, option); return; }

        var item = treeOf(host) && e.target.closest('[role="treeitem"]');
        if (item && host.contains(item)) { pickedTree(host, item, !!e.target.closest('.tree-toggle')); return; }

        /* A group heading's action. Without data-combo-toggle-group it is the app's
           button, and this only keeps the keyboard on it. */
        var action = e.target.closest('.form-combo-group-action');
        if (action && host.contains(action)) {
            if (action.hasAttribute('data-combo-toggle-group')) toggleGroup(host, action);
            if (isOpen(host)) setActive(host, action);
            input.focus();
            return;
        }

        var dismiss = e.target.closest('.chip-dismiss');
        if (dismiss && dismiss.closest('.form-combo-box')) {
            if (managed(host)) {
                var chip = dismiss.closest('.chip');
                var value = chip.getAttribute('data-value');
                var gone = (chip.querySelector('.chip-label') || chip).textContent.trim();
                chip.remove();
                say(host, 'removed', { label: gone });
                if (value !== null) {
                    if (treeOf(host)) untree(host, value);
                    else unselect(host, value);
                }
                validate(host);
            }
            input.focus();
            return;
        }

        /* A managed free entry's invalid chip goes back into the input to be fixed. */
        var label = e.target.closest('.chip--invalid .chip-label');
        if (label && managed(host) && modeOf(host) === 'free') {
            var bad = label.closest('.chip');
            var text = bad.getAttribute('data-value') || label.textContent;
            bad.remove();
            validate(host);
            input.value = text;
            input.focus();
            return;
        }

        if (e.target.closest('.form-combo-clear')) {
            if (managed(host)) {
                chips(host).forEach(function (c) { c.remove(); });
                say(host, 'cleared');
                options(host).forEach(function (o) { o.setAttribute('aria-selected', 'false'); });
                var tree = treeOf(host);
                if (tree) ui._.tree.items(tree).forEach(function (i) {
                    if (i.hasAttribute('aria-checked')) ui._.tree.setChecked(i, false);
                    else ui._.tree.setSelected(i, false);
                });
                var shown = host.querySelector('.form-combo-value');
                if (shown) shown.textContent = '';
                var field = host.querySelector('input[data-combo-field]');
                if (field) field.value = '';
                validate(host);
            }
            setQuery(input, '');
            input.focus();
            return;
        }

        var toggle = e.target.closest('.form-combo-toggle');
        if (toggle) {
            if (openedByPress === toggle) openedByPress = null;
            else if (isOpen(host)) close(host);
            else open(host);
            input.focus();
        }
    });

    document.addEventListener('keydown', function (e) {
        var input = e.target;
        if (!isComboInput(input) || ui._.composing(e)) return;
        var host = hostOf(input), mode = modeOf(host), openNow = isOpen(host);

        if (e.key !== 'Backspace') disarm(host);

        switch (e.key) {
            case 'ArrowDown':
            case 'ArrowUp':
                if (!host.querySelector('.form-combo-panel') || e.ctrlKey || e.metaKey) return;
                e.preventDefault();
                if (e.altKey && e.key === 'ArrowUp') { close(host); return; }
                if (!openNow) { open(host); return; }
                move(host, e.key === 'ArrowDown' ? 1 : -1);
                return;

            case 'Home':
            case 'End':
                // The caret's keys while there is text; with none, the list's. Either way not the
                // page's: a scroll moves the field from under its panel, which closes it.
                if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
                if (input.value) { if (ui._.keyIdle(input, e.key)) e.preventDefault(); return; }
                if (!host.querySelector('.form-combo-panel')) return;
                e.preventDefault();
                if (openNow) go(host, stops(host), e.key === 'Home' ? 0 : Infinity);
                return;

            case 'PageUp':
            case 'PageDown':
                if (!openNow || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
                e.preventDefault();
                move(host, e.key === 'PageUp' ? -page(host) : page(host));
                return;

            case 'Enter':
                var active = openNow ? activeOf(host) : null;
                if (active) {
                    e.preventDefault();
                    // A tree item is picked through its row, which is what the tree's own
                    // click handler listens on.
                    (isTreeItem(active) ? ui._.tree.rowOf(active) || active : active).click();
                    return;
                }
                if (mode === 'free') {
                    if (input.value.trim()) { e.preventDefault(); commit(host, input.value); }
                    return;
                }
                // A combo never submits its form on Enter, as a <select> does not.
                e.preventDefault();
                if (!openNow) open(host);
                return;

            case 'ArrowRight':
            case 'ArrowLeft':
                // In a tree select with nothing typed, the branch keys; with a query they
                // move the caret in it, as in any text field.
                var at = openNow && !input.value && treeOf(host) ? activeOf(host) : null;
                if (!at || !isTreeItem(at)) return;
                e.preventDefault();
                var to = ui._.tree.step(at, e.key);
                setActive(host, to && enabled(to) ? to : at, true);
                return;

            case 'Escape':
                if (openNow && !inline(host)) {
                    e.preventDefault();
                    close(host);
                    setQuery(input, '');
                } else if (input.value) {
                    e.preventDefault();
                    setQuery(input, '');
                }
                return;

            case 'Tab':
                // A free entry commits through the `change` the blur fires.
                if (mode !== 'free') close(host);
                return;

            case ',':
            case ';':
                if (mode === 'free') {
                    e.preventDefault();
                    if (input.value.trim()) commit(host, input.value);
                }
                return;

            case 'Backspace':
                if (mode === 'single' || input.value || input.selectionStart) { disarm(host); return; }
                backspace(host, e);
                return;
        }
    });

    document.addEventListener('input', function (e) {
        var input = e.target;
        if (!isComboInput(input)) return;
        var host = hostOf(input);

        if (quiet) {
            if (isOpen(host)) { filter(host); settle(host); }
            return;
        }

        disarm(host);
        if (modeOf(host) === 'free' && /[,;\r\n]/.test(input.value)) { commit(host, input.value); return; }

        if (!isOpen(host)) { if (input.value) open(host); return; }
        var list = listOf(host);
        if (list) list.scrollTop = 0;
        filter(host);
        settle(host, true);
    });

    document.addEventListener('paste', function (e) {
        var input = e.target;
        if (!isComboInput(input)) return;
        var host = hostOf(input);
        if (modeOf(host) !== 'free' || !e.clipboardData) return;

        var text = e.clipboardData.getData('text');
        if (!splitter(host).test(text.trim())) return;

        e.preventDefault();
        var v = input.value;
        commit(host, v.slice(0, input.selectionStart) + text + v.slice(input.selectionEnd));
    });

    /* A free entry's input fires its own `change` when it loses focus with text in
       it — which would reach the app as one unsplit entry, before the commit below
       sends the same text again split. So the platform's is stopped at the window,
       ahead of every other listener, and replaced by the commit. Only a trusted
       event is: the ones commit() dispatches pass through. */
    window.addEventListener('change', function (e) {
        var input = e.target;
        if (!e.isTrusted || !isComboInput(input)) return;
        var host = hostOf(input);
        if (modeOf(host) !== 'free') return;

        e.stopImmediatePropagation();
        if (input.value.trim()) commit(host, input.value);
    }, true);

    document.addEventListener('focusout', function (e) {
        var host = hostOf(e.target);
        if (!host) return;
        if (e.relatedTarget && host.contains(e.relatedTarget)) return;

        disarm(host);
        if (!isComboInput(e.target)) return;
        if (modeOf(host) !== 'free' && e.target.value) setQuery(e.target, '');
        close(host);
    });

    // `scroll` does not bubble, hence capture.
    document.addEventListener('scroll', function (e) {
        var list = e.target;
        if (!list || !list.classList || !list.classList.contains('form-combo-list')) return;
        var host = hostOf(list);
        if (host) requestMore(host);
    }, true);

    /* After a render. An app's new rows arrive without `hidden`, the keyboard's
       option may have been replaced, and a first page shorter than the list needs
       the next one asked for with no scroll to trigger it. Only fields that are
       open are looked at, so a page with none open pays one query per mutation
       batch. `hidden` and data-active are attributes, which this does not observe,
       so nothing here re-triggers it. */
    /* A heading's data-all-selected follows its rows' aria-selected, which an app's
       render changes without adding or removing a node — so that one attribute is
       observed too, and a batch that changed nothing else only re-marks the field. */
    new MutationObserver(function (records) {
        var focused = document.activeElement;
        if (isComboInput(focused)) {
            var own = hostOf(focused);
            if (modeOf(own) === 'free' && !isOpen(own) && focused.value.trim() && listOf(own)) open(own);
        }

        var openInputs = document.querySelectorAll('[data-combo] .form-combo-input[aria-expanded="true"]');
        for (var i = 0; i < openInputs.length; i++) {
            var host = hostOf(openInputs[i]);
            var mine = records.filter(function (r) { return host.contains(r.target); });
            if (!mine.length) continue;
            if (mine.every(function (r) { return r.type === 'attributes'; })) { mark(host); continue; }
            filter(host);
            settle(host);
            requestMore(host);
        }
    }).observe(document.documentElement, {
        childList: true, subtree: true, characterData: true,
        attributes: true, attributeFilter: ['aria-selected']
    });

    /* A list that is open from the start — `.form-combo--inline` — shows its group
       actions' labels before anything has been opened or rendered. */
    function markAll() {
        Array.from(document.querySelectorAll('[data-combo]')).forEach(function (host) {
            if (host.querySelector('.form-combo-group-action')) mark(host);
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', markAll);
    else markAll();

})(window.sednaUi);
