/* ── The value ────────────────────────────────────────────────────────────────
   The textarea is the field: it is what a form posts, what Blazor's `@bind` reads and
   writes, and what a page without the script shows. The editor loads its document from
   the textarea and writes every change back to it, as HTML, with the events a textarea
   sends while it is typed in — `input` at each change, `change` when the editor loses
   focus after one — so `@bind` and `@bind:event="oninput"` both work unchanged.

   A value written to the textarea from outside — by Blazor, when the bound field
   changes in C#, or by a script — is loaded into the editor. The textarea's `value` is
   watched for that on the element itself, which is how Blazor writes it; a value this
   editor wrote a moment ago, arriving back, is its own echo and is ignored.

   A change is written back at once while the document is short. A long one is serialised
   once after a pause in the typing instead of at every key — the HTML of a long document
   takes longer than a key press — and the textarea holds the current document whenever
   anything reads it: when the focus leaves the editor, when a pointer or a click lands in it,
   when a key with a modifier or Enter is pressed in it, when its form is submitted or its
   data read, when the page is hidden or leaves, when the editor is read through its handle,
   and when a script reads the textarea's `value`.

   What is loaded is cut down to the formats the editor accepts: markup it cannot hold —
   a script, a style, an attribute — does not survive the load, and the value written
   back is the editor's own clean HTML. That is a convenience, not a sanitiser: what
   arrives at a server is still the server's to check.
   ─────────────────────────────────────────────────────────────────────────── */

const VALUE = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value');

/* The document as HTML. An empty document is the empty string, not an empty paragraph.
   Quill writes every space in the semantic HTML as a non-breaking one; a lone one is
   put back as a space, and a run keeps all but its first, so it still shows as a run.
   A document that ends in a video has an empty line after it, which Quill must hold and
   the reader did not write: it is left out, so a value ending in a video loads and is
   written back as it was. */
function htmlOf(quill) {
    if (quill.getLength() <= 1 && !quill.getContents().ops.some(op => typeof op.insert === 'object')) return '';
    return quill.getSemanticHTML()
        // What the editor puts on the page for itself is not the document: the mark on a chosen
        // media, and the cursor Quill holds for a format switched off at the caret.
        .replace(/ data-editor-selected(?:="")?/g, '')
        .replace(/<span class="ql-cursor">[^<]*<\/span>/g, '')
        .replace(/(?:&nbsp;)+/g, run => ' ' + '&nbsp;'.repeat(run.length / 6 - 1))
        .replace(/(<\/video>|<hr>)<p><\/p>$/, '$1');
}

function stateOf(e, known) {
    flush(e);
    const html = known ?? htmlOf(e.quill);
    const text = e.quill.getText().replace(/\n$/, '');
    return { html, text, length: text.length, isEmpty: html === '' };
}

function load(e, html) {
    // Whatever was waiting to be written belongs to the document this replaces.
    e.pending = false;
    clearTimeout(e.writeTimer);
    e.loading = true;
    try {
        e.quill.setContents(e.quill.clipboard.convert({ html: html || '' }), 'silent');
        e.quill.history.clear();
    } finally {
        e.loading = false;
    }
    // What was loaded is not something this editor wrote: a value set from outside later
    // — '' to reset a form — must load even when it equals what was loaded first.
    e.written = [];
    reflect(e);
}

// What this editor wrote, and when, so a value Blazor echoes back a round trip late is
// recognised and not loaded over newer typing. Only a recent write counts: a value the
// app sets from outside, even one the editor held a few changes ago, always loads.
const ECHO_MS = 3000;
function remember(e, html) {
    const now = Date.now();
    e.written = e.written.filter(w => now - w.at < ECHO_MS);
    e.written.push({ html, at: now });
}
function isEcho(e, v) {
    const now = Date.now();
    return e.written.some(w => w.html === v && now - w.at < ECHO_MS);
}

function watchValue(e) {
    const ta = e.value;
    Object.defineProperty(ta, 'value', {
        configurable: true,
        get() { flush(e); return VALUE.get.call(this); },
        set(v) {
            VALUE.set.call(this, v);
            const value = v ?? '';
            if (e.disposed || value === htmlOf(e.quill) || isEcho(e, value)) return;
            load(e, value);
        },
    });
    e.cleanups.push(() => { delete ta.value; });

    // A form reads the field's own value, not this property: the document is written first.
    const form = ta.form;
    if (form) {
        const onSubmit = () => flush(e);
        // `new FormData(form)` has collected its entries by the time this event is sent: this
        // field's entry, and only its, is replaced by the document as written now.
        const onFormData = ev => {
            const before = VALUE.get.call(ta);
            if (!flush(e) || !ta.name || ta.matches(':disabled')) return;
            const entries = ev.formData.getAll(ta.name), at = entries.indexOf(before);
            if (at < 0) return;
            entries[at] = VALUE.get.call(ta);
            ev.formData.delete(ta.name);
            entries.forEach(value => ev.formData.append(ta.name, value));
        };
        form.addEventListener('submit', onSubmit, true);
        form.addEventListener('formdata', onFormData);
        e.cleanups.push(() => {
            form.removeEventListener('submit', onSubmit, true);
            form.removeEventListener('formdata', onFormData);
        });
    }
    const onHide = () => { if (document.visibilityState === 'hidden') flush(e); };
    const onLeave = () => flush(e);
    // What an app does next may read the field: a button pressed in the editor, a shortcut such as
    // Ctrl+Enter. Capturing, so the field is current before the app's own handlers hear it.
    const onPress = ev => { if (ev.type !== 'keydown' || ev.ctrlKey || ev.metaKey || ev.altKey || ev.key === 'Enter') flush(e); };
    document.addEventListener('visibilitychange', onHide);
    window.addEventListener('pagehide', onLeave);
    for (const type of ['pointerdown', 'click', 'keydown']) e.el.addEventListener(type, onPress, true);
    e.cleanups.push(() => {
        document.removeEventListener('visibilitychange', onHide);
        window.removeEventListener('pagehide', onLeave);
        for (const type of ['pointerdown', 'click', 'keydown']) e.el.removeEventListener(type, onPress, true);
    });

    // A form reset puts the textarea back without going through its value.
    if (form) {
        const onReset = () => setTimeout(() => { if (!e.disposed) load(e, VALUE.get.call(ta)); }, 0);
        form.addEventListener('reset', onReset);
        e.cleanups.push(() => form.removeEventListener('reset', onReset));
    }
}

/* A change the document has had. A short document is written at once; a long one after a
   pause, which each further change restarts. */
const WRITE_AT_ONCE = 5000;
const WRITE_PAUSE = 200;
function changed(e) {
    if (e.loading) return;
    if (e.quill.getLength() <= WRITE_AT_ONCE) {
        e.pending = true;
        flush(e);
        return;
    }
    e.pending = true;
    clearTimeout(e.writeTimer);
    e.writeTimer = setTimeout(() => flush(e), WRITE_PAUSE);
}

// Writes what is waiting to be written, if anything. Whether there was.
function flush(e) {
    if (!e.pending) return false;
    e.pending = false;
    clearTimeout(e.writeTimer);
    e.writeTimer = 0;
    written(e);
    return true;
}

function written(e) {
    if (e.loading) return;
    const html = htmlOf(e.quill);
    if (html === VALUE.get.call(e.value)) return;
    remember(e, html);
    VALUE.set.call(e.value, html);
    e.changed = true;
    if (html !== '' && e.el.hasAttribute('aria-invalid')) {
        e.el.removeAttribute('aria-invalid');
        e.quill.root.removeAttribute('aria-invalid');
    }
    e.value.dispatchEvent(new Event('input', { bubbles: true }));
    e.emit('sedna-editor-change', stateOf(e, html));
}

// `change` once the focus leaves the editor after an edit, as a textarea sends it.
function left(e) {
    flush(e);
    if (!e.changed) return;
    e.changed = false;
    e.value.dispatchEvent(new Event('change', { bubbles: true }));
}

/* A required textarea that is hidden cannot take the browser's own check — the browser
   refuses to submit a form over a field it cannot focus. So the editor holds the
   requirement: an empty one stops the submit, is marked invalid and takes the focus. */
function watchRequired(e) {
    const ta = e.value;
    const form = ta.form;
    if (!ta.required) return;
    ta.required = false;
    e.required = true;
    e.quill.root.setAttribute('aria-required', 'true');
    if (!form) return;
    const onSubmit = event => {
        if (e.disposed || !e.required || htmlOf(e.quill) !== '') return;
        // What the browser itself does not check: a form or a button that says not to, and a
        // field that is disabled or read-only.
        if (form.noValidate || event.submitter?.formNoValidate || ta.matches(':disabled') || ta.readOnly) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        e.el.setAttribute('aria-invalid', 'true');
        e.quill.root.setAttribute('aria-invalid', 'true');
        ta.dispatchEvent(new Event('invalid', { cancelable: true }));
        e.quill.focus();
    };
    form.addEventListener('submit', onSubmit, true);
    e.cleanups.push(() => {
        form.removeEventListener('submit', onSubmit, true);
        ta.required = true;
    });
}
