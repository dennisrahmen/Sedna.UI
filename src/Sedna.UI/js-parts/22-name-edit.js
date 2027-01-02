/* ── A name edited where it stands ───────────────────────────────────────────
   Renaming a file, a folder, a branch of a tree: the app renders a field in the place of
   the name, in a table's row, a `.tree-row` or a `.file-tile`, for as long as it is edited.

     <span class="name-edit">
       <input class="form-input form-input--sm" data-name-edit="f-12" value="stock-check.xlsx" aria-label="Name">
     </span>

   The value of `data-name-edit` says what is renamed. The field takes the focus when it appears, with
   the name selected up to its ending: "stock-check" of "stock-check.xlsx", and all of a name that has none
   or of a folder, `data-name-edit-all`. On the field, bubbling:

     sedna-name-save     { item, value }   Enter, or leaving the field with a name that changed
     sedna-name-cancel   { item }          Escape, or leaving it with a name that did not

   The app saves the name and renders it in the place of the field, or keeps the field and says why under it:

     <span class="name-edit">
       <input … aria-invalid="true" aria-describedby="name-12">
       <span class="form-error" id="name-12">There is a file with this name.</span>
     </span>

   What was typed is the reader's. It is kept by item until the edit ends, so a render that
   draws the field again, or a virtualized list that takes the row out of the page and
   brings it back, has the text, the caret and the focus where they were. The field is
   filled with an `input` event, so a binding hears it.
   A link around the name is a `<span>` while it is edited: a field cannot stand in a link.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var FIELD = 'input[data-name-edit]';
    var edits = new Map();        // item → { value, from, start, end, sent, field, focused, over, home }
    var known = new WeakSet();

    function itemOf(field) { return field.getAttribute('data-name-edit'); }

    function send(field, name, detail) {
        field.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true, detail: detail }));
    }

    function stem(field) {
        var dot = field.hasAttribute('data-name-edit-all') ? -1 : field.value.lastIndexOf('.');
        return dot > 0 ? dot : field.value.length;
    }

    function keep(field) {
        var edit = edits.get(itemOf(field));
        if (!edit || edit.field !== field) return;
        edit.value = field.value;
        edit.start = field.selectionStart;
        edit.end = field.selectionEnd;
    }

    function begin(field) {
        known.add(field);
        var item = itemOf(field), edit = edits.get(item);
        if (!edit || edit.over) {
            edit = { value: field.value, from: field.value, start: 0, end: stem(field), sent: null, focused: true };
            edits.set(item, edit);
        } else if (field.value !== edit.value) {
            field.value = edit.value;
            field.dispatchEvent(new Event('input', { bubbles: true }));
        }
        edit.field = field;
        edit.home = field.closest('tr, [role="row"], [role="treeitem"]');
        if (!edit.focused) return;
        field.focus({ preventScroll: true });
        try { field.setSelectionRange(edit.start, edit.end); } catch (e) { /* a type with no selection */ }
    }

    function save(field) {
        var edit = edits.get(itemOf(field));
        if (!edit) return;
        keep(field);
        edit.sent = field.value;
        edit.over = true;
        send(field, 'sedna-name-save', { item: itemOf(field), value: field.value });
    }

    function cancel(field) {
        var edit = edits.get(itemOf(field));
        if (edit) edit.over = true;
        send(field, 'sedna-name-cancel', { item: itemOf(field) });
    }

    // Before the list's own keys: Enter opens a row, and Escape leaves a control for it.
    document.addEventListener('keydown', function (e) {
        var field = e.target;
        if (!(field instanceof Element) || !field.matches(FIELD) || ui._.composing(e)) return;
        if (e.key === 'Enter') {
            e.preventDefault();
            if (!e.repeat) save(field);
        } else if (e.key === 'Escape') {
            e.preventDefault();
            cancel(field);
        }
    }, true);

    document.addEventListener('input', function (e) {
        if (!(e.target instanceof Element) || !e.target.matches(FIELD)) return;
        var edit = edits.get(itemOf(e.target));
        // Typed on after a refusal: the edit goes on.
        if (edit) edit.over = false;
        keep(e.target);
    }, true);

    document.addEventListener('selectionchange', function () {
        var field = document.activeElement;
        if (field && field.matches(FIELD)) keep(field);
    });

    document.addEventListener('focusin', function (e) {
        if (!(e.target instanceof Element) || !e.target.matches(FIELD)) return;
        var edit = edits.get(itemOf(e.target));
        if (edit) edit.focused = true;
    });

    /* Leaving the field ends the edit. A field that is being taken out of the page was not left,
       and nor was one whose window lost the focus. */
    document.addEventListener('focusout', function (e) {
        var field = e.target;
        if (!(field instanceof Element) || !field.matches(FIELD)) return;
        var edit = edits.get(itemOf(field));
        setTimeout(function () {
            if (!edit || edit.over || !field.isConnected || !document.hasFocus() || document.activeElement === field) return;
            edit.focused = false;
            // A name the app has refused is not sent again.
            if (field.value === edit.sent) return;
            if (field.value === edit.from) cancel(field);
            else save(field);
        }, 0);
    });

    function refresh() {
        Array.from(document.querySelectorAll(FIELD)).forEach(function (field) { if (!known.has(field)) begin(field); });
        edits.forEach(function (edit, item) {
            if (!edit.over || edit.field.isConnected) return;
            edits.delete(item);
            // The name stands where the field was; the focus goes back to its row.
            var a = document.activeElement;
            if (edit.focused && (a === null || a === document.body) && edit.home && edit.home.isConnected && edit.home.hasAttribute('tabindex'))
                edit.home.focus({ preventScroll: true });
        });
    }

    var scheduled = false;
    function watch() {
        refresh();
        new MutationObserver(function () {
            if (scheduled || (!edits.size && !document.querySelector(FIELD))) return;
            scheduled = true;
            Promise.resolve().then(function () { scheduled = false; refresh(); });
        }).observe(document.documentElement, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);
