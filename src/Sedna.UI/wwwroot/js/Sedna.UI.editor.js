/*! Sedna.UI — generated, comments stripped. The commented copy ships in the package as readable/Sedna.UI.editor.js. */
const { default: Quill } = await import(new URL('../lib/quill/quill.js' + new URL(import.meta.url).search, import.meta.url).href);
const FORMATS = ['bold', 'italic', 'underline', 'strike', 'code', 'script', 'link', 'image', 'video',
    'header', 'list', 'blockquote', 'code-block', 'align', 'indent', 'color', 'background', 'table',
    'direction', 'divider', 'mention'];
const TABLE_PARTS = ['table-row', 'table-body', 'table-container'];
const CONTROL = '[data-editor-format],[data-editor-action],[data-fullscreen]';
const warned = new Set();
function warnOnce(key, message) {
    if (warned.has(key)) return;
    warned.add(key);
    console.warn('Sedna.UI editor: ' + message);
}
function controlsOf(el) {
    return Array.from(el.querySelectorAll(CONTROL)).filter(c => c.closest('[data-editor]') === el);
}
function readMarkup(el) {
    const value = el.querySelector('textarea[data-editor-value]');
    const body = el.querySelector('[data-editor-body]') || el.querySelector('.editor-body');
    const toolbar = el.querySelector('[role="toolbar"]') || el.querySelector('.editor-toolbar');
    const link = el.querySelector('[data-editor-link]');
    const media = el.querySelector('[data-editor-media]');
    const slash = el.querySelector('[data-editor-slash]');
    const notice = el.querySelector('[data-editor-file-notice]');
    const bar = el.querySelector('[data-editor-media-bar]');
    const mention = el.querySelector('[data-editor-mention]');
    return { value, body, toolbar, link, media, slash, notice, bar, mention };
}
function formatsOf(el) {
    const named = (el.getAttribute('data-editor-formats') || '').split(/\s+/).filter(Boolean);
    const offered = controlsOf(el).map(c => c.getAttribute('data-editor-format')).filter(Boolean);
    const acted = controlsOf(el).map(c => c.getAttribute('data-editor-action'));
    const wanted = new Set(named.length ? named : offered);
    if (acted.includes('indent') || acted.includes('outdent') || wanted.has('list')) wanted.add('indent');
    if (acted.some(a => a && a.startsWith('table-'))) wanted.add('table');
    if (acted.includes('rule')) wanted.add('divider');
    if (el.querySelector('[data-editor-mention]')) wanted.add('mention');
    for (const f of wanted) {
        if (!FORMATS.includes(f)) {
            warnOnce('format:' + f, `"${f}" is not a format the editor offers; it is ignored.`);
            wanted.delete(f);
        }
    }
    if (wanted.has('table')) TABLE_PARTS.forEach(p => wanted.add(p));
    return [...wanted];
}
function listen(e, target, type, fn, opts) {
    target.addEventListener(type, fn, opts);
    e.cleanups.push(() => target.removeEventListener(type, fn, opts));
}
function composing(ev) {
    return window.sednaUi._.composing(ev);
}
const LANGUAGE = /^[A-Za-z0-9][A-Za-z0-9+#._-]{0,31}$/;
const languageOf = value => (typeof value === 'string' && LANGUAGE.test(value) ? value : 'plain');
const escapeCode = text => String(text).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;').replace(/'/g, '&#39;');
(() => {
    const Container = Quill.import('formats/code-block-container');
    const Block = Quill.import('formats/code-block');
    class SednaCodeBlock extends Block {
        static create(value) { return super.create(typeof value === 'string' ? languageOf(value) : value); }
        static formats(node) { return languageOf(node.getAttribute('data-language')); }
        format(name, value) {
            super.format(name, name === this.statics.blotName && value ? languageOf(value) : value);
        }
    }
    class SednaCodeBlockContainer extends Container {
        html(index, length) {
            const [child] = this.children.find(index);
            return `<pre data-language="${child ? languageOf(child.domNode.getAttribute('data-language')) : 'plain'}">\n`
                + `${escapeCode(this.code(index, length))}\n</pre>`;
        }
    }
    SednaCodeBlock.requiredContainer = SednaCodeBlockContainer;
    SednaCodeBlockContainer.allowedChildren = [SednaCodeBlock];
    Quill.register({
        'formats/code-block': SednaCodeBlock,
        'formats/code-block-container': SednaCodeBlockContainer,
    }, true);
})();
const ROW = /^(?:row-[A-Za-z0-9]{1,16}|[0-9]{1,6})$/;
const rowId = () => 'row-' + Math.random().toString(36).slice(2, 6);
const rowOf = value => ((typeof value === 'string' || typeof value === 'number') && ROW.test(String(value)) ? String(value) : null);
(() => {
    const Cell = Quill.import('formats/table');
    if (!Cell) return;
    class SednaTableCell extends Cell {
        static create(value) { return super.create(rowOf(value) ?? undefined); }
        static formats(node) { return rowOf(node.getAttribute('data-row')) ?? undefined; }
        format(name, value) {
            super.format(name, name === this.statics.blotName && value ? (rowOf(value) ?? rowId()) : value);
        }
    }
    Quill.register({ 'formats/table': SednaTableCell }, true);
})();
const VALUE = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value');
function htmlOf(quill) {
    if (quill.getLength() <= 1 && !quill.getContents().ops.some(op => typeof op.insert === 'object')) return '';
    return quill.getSemanticHTML()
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
    e.pending = false;
    clearTimeout(e.writeTimer);
    e.loading = true;
    try {
        e.quill.setContents(e.quill.clipboard.convert({ html: html || '' }), 'silent');
        e.quill.history.clear();
    } finally {
        e.loading = false;
    }
    e.written = [];
    reflect(e);
}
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
    const form = ta.form;
    if (form) {
        const onSubmit = () => flush(e);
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
    const onPress = ev => { if (ev.type !== 'keydown' || ev.ctrlKey || ev.metaKey || ev.altKey || ev.key === 'Enter') flush(e); };
    document.addEventListener('visibilitychange', onHide);
    window.addEventListener('pagehide', onLeave);
    for (const type of ['pointerdown', 'click', 'keydown']) e.el.addEventListener(type, onPress, true);
    e.cleanups.push(() => {
        document.removeEventListener('visibilitychange', onHide);
        window.removeEventListener('pagehide', onLeave);
        for (const type of ['pointerdown', 'click', 'keydown']) e.el.removeEventListener(type, onPress, true);
    });
    if (form) {
        const onReset = () => setTimeout(() => { if (!e.disposed) load(e, VALUE.get.call(ta)); }, 0);
        form.addEventListener('reset', onReset);
        e.cleanups.push(() => form.removeEventListener('reset', onReset));
    }
}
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
function left(e) {
    flush(e);
    if (!e.changed) return;
    e.changed = false;
    e.value.dispatchEvent(new Event('change', { bubbles: true }));
}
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
function limitOf(e) {
    const n = parseInt(e.value.getAttribute('maxlength') ?? '', 10);
    return n > 0 ? n : 0;
}
function wireLimit(e) {
    const q = e.quill;
    q.on('text-change', (delta, old, source) => {
        const max = limitOf(e);
        const length = q.getText().replace(/\n$/, '').length;
        if (source === 'user' && !e.setting && max && length > max) {
            const over = length - max;
            const caret = caretAfter(delta) ?? (q.getSelection()?.index ?? length);
            let from = Math.max(0, caret - over);
            let cut = over;
            if (from > 0 && /^[\uD800-\uDBFF][\uDC00-\uDFFF]$/.test(q.getText(from - 1, 2))) {
                from -= 1;
                cut += 1;
            }
            q.deleteText(from, cut, 'silent');
            q.setSelection(from, 0, 'silent');
            if (!e.el.hasAttribute('aria-invalid')) {
                e.el.setAttribute('aria-invalid', 'true');
                e.limitMarked = true;
            }
        } else if (e.limitMarked && source !== 'silent') {
            e.limitMarked = false;
            e.el.removeAttribute('aria-invalid');
        }
    });
}
function isOn(format, name, value) {
    const now = format[name];
    if (name === 'list' && value === 'check') return now === 'checked' || now === 'unchecked';
    if (value === null || value === '') return !!now && now !== false;
    return String(now) === value;
}
function reflect(e) {
    if (e.disposed) return;
    const q = e.quill;
    const range = q.getSelection() || e.lastRange;
    let format = {};
    try { format = range ? q.getFormat(range) : {}; } catch (x) { format = {}; }
    for (const c of e.controls) {
        const name = c.getAttribute('data-editor-format');
        if (name) {
            if (MEDIA.includes(name)) continue;
            if (c.tagName === 'SELECT') {
                const now = format[name];
                c.value = now === undefined || now === false || now === null ? '' : String(now);
            } else if (c.tagName === 'INPUT') {
                const now = format[name];
                if (typeof now === 'string' && /^#[0-9a-f]{6}$/i.test(now)) c.value = now;
            } else {
                c.setAttribute('aria-pressed', isOn(format, name, c.getAttribute('value')) ? 'true' : 'false');
            }
            continue;
        }
        const action = c.getAttribute('data-editor-action');
        const inTable = !!format.table;
        const idle = action === 'undo' ? q.history.stack.undo.length === 0
            : action === 'redo' ? q.history.stack.redo.length === 0
                : action === 'table-insert' ? inTable
                    : action && action.startsWith('table-') ? !inTable : false;
        c.disabled = idle || !q.isEnabled();
    }
    keepStop(e);
}
function keepStop(e) {
    if (!e.toolbar) return;
    const list = e.controls.filter(c => c.tagName === 'BUTTON' && e.toolbar.contains(c));
    const stop = list.find(b => b.tabIndex === 0 && !b.disabled) || list.find(b => !b.disabled);
    for (const b of list) b.tabIndex = b === stop ? 0 : -1;
}
function applyFormat(e, c) {
    const q = e.quill;
    const name = c.getAttribute('data-editor-format');
    if (name === 'link') return openLink(e);
    if (MEDIA.includes(name)) return openMedia(e, name);
    const range = q.getSelection(true);
    if (!range) return;
    if (c.tagName === 'SELECT' || c.tagName === 'INPUT') {
        q.format(name, c.value || false, 'user');
    } else {
        const value = c.getAttribute('value');
        const on = isOn(q.getFormat(range), name, value);
        const next = name === 'list' && value === 'check' ? 'unchecked' : (value || true);
        q.format(name, on ? false : next, 'user');
    }
    reflect(e);
}
function tableAction(q, action) {
    const table = q.getModule('table');
    if (!table) return;
    q.getSelection(true);
    switch (action) {
        case 'table-insert': table.insertTable(2, 2); break;
        case 'table-row-above': table.insertRowAbove(); break;
        case 'table-row-below': table.insertRowBelow(); break;
        case 'table-column-before': table.insertColumnLeft(); break;
        case 'table-column-after': table.insertColumnRight(); break;
        case 'table-row-delete': table.deleteRow(); break;
        case 'table-column-delete': table.deleteColumn(); break;
        case 'table-delete': table.deleteTable(); break;
        default: break;
    }
}
function act(e, c) {
    const q = e.quill;
    const action = c.getAttribute('data-editor-action');
    switch (action) {
        case 'undo': q.history.undo(); break;
        case 'redo': q.history.redo(); break;
        case 'indent': q.getSelection(true); q.format('indent', '+1', 'user'); break;
        case 'outdent': q.getSelection(true); q.format('indent', '-1', 'user'); break;
        case 'table-insert': case 'table-row-above': case 'table-row-below':
        case 'table-column-before': case 'table-column-after':
        case 'table-row-delete': case 'table-column-delete': case 'table-delete':
            tableAction(q, action); break;
        case 'rule': insertRule(e); break;
        case 'clean': {
            const range = q.getSelection(true);
            if (!range) break;
            if (range.length === 0) Object.keys(q.getFormat(range)).forEach(f => q.format(f, false, 'user'));
            else q.removeFormat(range.index, range.length, 'user');
            break;
        }
        default:
            warnOnce('action:' + action, `"${action}" is not an editor action.`);
    }
    reflect(e);
}
function wireToolbar(e) {
    const on = (target, type, fn, opts) => listen(e, target, type, fn, opts);
    const buttons = () => e.controls.filter(c => c.tagName === 'BUTTON' && e.toolbar && e.toolbar.contains(c));
    on(e.el, 'click', ev => {
        const c = ev.target.closest(CONTROL);
        if (!c || c.tagName === 'SELECT' || c.tagName === 'INPUT' || !e.controls.includes(c) || c.disabled) return;
        if (c.hasAttribute('data-editor-format')) applyFormat(e, c);
        else if (c.hasAttribute('data-editor-action')) act(e, c);
    });
    on(e.el, 'change', ev => {
        const c = ev.target.closest('select[data-editor-format], input[data-editor-format]');
        if (!c || !e.controls.includes(c)) return;
        applyFormat(e, c);
        e.quill.focus();
    });
    on(e.el, 'mousedown', ev => {
        const c = ev.target.closest(CONTROL);
        if (c && c.tagName === 'BUTTON' && e.controls.includes(c)) ev.preventDefault();
    });
    if (!e.toolbar) return;
    const rove = target => {
        for (const b of buttons()) b.tabIndex = b === target ? 0 : -1;
    };
    keepStop(e);
    on(e.toolbar, 'focusin', ev => {
        if (ev.target.tagName === 'BUTTON' && e.controls.includes(ev.target)) rove(ev.target);
    });
    on(e.toolbar, 'keydown', ev => {
        const list = buttons();
        const i = list.indexOf(ev.target);
        if (ev.key === 'Escape') {
            ev.preventDefault();
            e.quill.focus();
            return;
        }
        if (i < 0 || ev.altKey || ev.ctrlKey || ev.metaKey) return;
        const rtl = getComputedStyle(e.toolbar).direction === 'rtl';
        const step = { ArrowRight: rtl ? -1 : 1, ArrowLeft: rtl ? 1 : -1 }[ev.key];
        let next = null;
        if (step) next = list[(i + step + list.length) % list.length];
        else if (ev.key === 'Home') next = list[0];
        else if (ev.key === 'End') next = list[list.length - 1];
        if (!next) return;
        ev.preventDefault();
        rove(next);
        next.focus();
    });
}
function toToolbar(e) {
    if (!e.toolbar) return true;
    const stop = e.controls.find(c => e.toolbar.contains(c) && c.tabIndex === 0 && !c.disabled)
        || e.controls.find(c => e.toolbar.contains(c) && !c.disabled);
    if (!stop) return true;
    stop.focus();
    return false;
}
function linkAt(q, range) {
    const Link = Quill.import('formats/link');
    const [blot, offset] = q.scroll.descendant(Link, range.index);
    if (!blot) return null;
    return { index: range.index - offset, length: blot.length(), href: Link.formats(blot.domNode) };
}
function openLink(e) {
    const panel = e.link;
    if (!panel) {
        warnOnce('link', 'a link control needs the app\'s [data-editor-link] form inside the editor.');
        return;
    }
    const q = e.quill;
    const range = q.getSelection(true);
    if (!range) return;
    const existing = linkAt(q, range);
    e.linking = { range, existing };
    const url = panel.querySelector('[data-editor-link-url]');
    const remove = panel.querySelector('[data-editor-link-remove]');
    if (url) url.value = existing ? existing.href : '';
    if (remove) remove.hidden = !existing;
    panel.hidden = false;
    place(e, panel, existing || range);
    (url || panel).focus({ preventScroll: true });
}
function place(e, panel, range) {
    const bounds = e.quill.getBounds(range.index, range.length);
    if (!bounds) return;
    const frame = e.el.getBoundingClientRect();
    const box = e.quill.container.getBoundingClientRect();
    panel.style.transform = 'translate(0px, 0px)';
    const own = panel.getBoundingClientRect();
    let x = box.left - frame.left + bounds.left;
    let y = box.top - frame.top + bounds.bottom + 6;
    x = Math.max(8, Math.min(x, frame.width - own.width - 8));
    if (y + own.height > frame.height - 8) y = Math.max(8, box.top - frame.top + bounds.top - own.height - 6);
    const z = window.sednaUi._.zoomOf(panel);
    panel.style.transform = `translate(${Math.round(x / z)}px, ${Math.round(y / z)}px)`;
}
function closeLink(e, refocus) {
    if (!e.link || e.link.hidden) return;
    e.link.hidden = true;
    const was = e.linking;
    e.linking = null;
    if (refocus) {
        e.quill.focus();
        if (was) e.quill.setSelection(was.range.index + was.range.length, 0, 'silent');
    }
}
function saveLink(e) {
    const was = e.linking;
    if (!was) return;
    const q = e.quill;
    const href = (e.link.querySelector('[data-editor-link-url]')?.value || '').trim();
    const { range, existing } = was;
    if (!href) {
        if (existing) q.formatText(existing.index, existing.length, 'link', false, 'user');
    } else if (existing) {
        q.formatText(existing.index, existing.length, 'link', href, 'user');
    } else if (range.length > 0) {
        q.formatText(range.index, range.length, 'link', href, 'user');
    } else {
        q.insertText(range.index, href, 'link', href, 'user');
        was.range = { index: range.index, length: href.length };
    }
    closeLink(e, true);
    reflect(e);
}
function removeLink(e) {
    const was = e.linking;
    if (was && was.existing) e.quill.formatText(was.existing.index, was.existing.length, 'link', false, 'user');
    closeLink(e, true);
    reflect(e);
}
function wireLink(e) {
    const panel = e.link;
    if (!panel) return;
    const on = (target, type, fn, opts) => listen(e, target, type, fn, opts);
    on(panel, 'click', ev => {
        if (ev.target.closest('[data-editor-link-save]')) saveLink(e);
        else if (ev.target.closest('[data-editor-link-remove]')) removeLink(e);
        else if (ev.target.closest('[data-editor-link-cancel]')) closeLink(e, true);
    });
    on(panel, 'keydown', ev => {
        if (composing(ev)) return;
        if (ev.key === 'Enter' && ev.target.matches('input')) {
            ev.preventDefault();
            saveLink(e);
        } else if (ev.key === 'Escape') {
            ev.preventDefault();
            ev.stopPropagation();
            closeLink(e, true);
        }
    });
    on(document, 'pointerdown', ev => {
        if (!panel.hidden && !panel.contains(ev.target) && !ev.target.closest?.('[data-editor-format="link"]')) closeLink(e, false);
    }, true);
}
const BLOCKS = ['header', 'list', 'blockquote', 'code-block', 'align'];
const SLASH = /(?:^|\s)\/([^/\n]{0,32})$/;
let slashIds = 0;
function slashItems(e) {
    if (!e.slash) return [];
    return Array.from(e.slash.querySelectorAll('.menu-item[data-editor-block]'))
        .filter(item => item.closest('[data-editor-slash]') === e.slash);
}
function slashUsable(e, item) {
    const name = item.getAttribute('data-editor-block');
    if (name === 'paragraph') return true;
    if (BLOCKS.includes(name) && e.formats.includes(name)) return true;
    warnOnce('block:' + name, `the slash menu offers "${name}", which this editor does not accept; the item is not shown.`);
    return false;
}
function slashAt(e, caret) {
    const q = e.quill;
    const range = caret == null ? q.getSelection() : { index: caret, length: 0 };
    if (!range || range.length) return null;
    const [line, offset] = q.getLine(range.index);
    if (!line) return null;
    let format = {};
    try { format = q.getFormat(range.index, 0); } catch (x) { format = {}; }
    if (format['code-block']) return null;
    const before = q.getText(range.index - offset, offset);
    const m = SLASH.exec(before);
    if (!m || /^\s/.test(m[1])) return null;
    return { start: range.index - m[1].length - 1, end: range.index, query: m[1] };
}
function setActive(e, item) {
    for (const it of slashItems(e)) {
        const on = it === item;
        it.toggleAttribute('data-active', on);
        it.setAttribute('aria-selected', on ? 'true' : 'false');
    }
    if (item) {
        e.quill.root.setAttribute('aria-activedescendant', item.id);
        item.scrollIntoView({ block: 'nearest' });
    } else {
        e.quill.root.removeAttribute('aria-activedescendant');
    }
}
function shownItems(e) {
    return slashItems(e).filter(item => !item.hidden);
}
function closeSlash(e) {
    if (!e.slash || e.slash.hidden) return;
    e.slash.hidden = true;
    e.slashOpen = null;
    setActive(e, null);
    e.quill.root.removeAttribute('aria-controls');
}
function placeSlash(e, index) {
    const menu = e.slash;
    const b = e.quill.getBounds(index, 0);
    if (!b) return;
    const frame = e.el.getBoundingClientRect();
    const box = e.quill.container.getBoundingClientRect();
    menu.style.transform = 'translate(0px, 0px)';
    const own = menu.getBoundingClientRect();
    const rtl = getComputedStyle(e.quill.root).direction === 'rtl';
    let x = box.left - frame.left + (rtl ? b.right - own.width : b.left);
    x = Math.max(0, Math.min(x, frame.width - own.width));
    let y = box.top - frame.top + b.bottom + 4;
    if (frame.top + y + own.height > window.innerHeight - 8) y = box.top - frame.top + b.top - own.height - 4;
    const z = window.sednaUi._.zoomOf(menu);
    menu.style.transform = `translate(${Math.round(x / z)}px, ${Math.round(y / z)}px)`;
}
function updateSlash(e, typed, caret) {
    if (!e.slash || e.disposed) return;
    const at = slashAt(e, caret);
    if (!at) {
        e.slashDismissed = null;
        closeSlash(e);
        return;
    }
    if (e.slashDismissed === at.start || (!typed && e.slash.hidden)) return;
    const score = window.sednaUi._.score;
    let any = false;
    for (const item of slashItems(e)) {
        const label = (item.getAttribute('data-label') || item.textContent || '').trim();
        const match = slashUsable(e, item) && (!at.query || score(at.query, label, 0) >= 0);
        item.hidden = !match;
        if (match) any = true;
    }
    for (const kid of e.slash.querySelectorAll('.menu-label, .menu-sep')) kid.hidden = !!at.query;
    if (!any) {
        closeSlash(e);
        return;
    }
    const wasOpen = !e.slash.hidden;
    e.slashOpen = at;
    if (!wasOpen) {
        e.slash.setAttribute('role', 'listbox');
        for (const item of slashItems(e)) {
            item.setAttribute('role', 'option');
            if (!item.id) item.id = 'sedna-slash-' + (++slashIds);
        }
        if (!e.slash.id) e.slash.id = 'sedna-slash-menu-' + (++slashIds);
        e.slash.hidden = false;
        e.quill.root.setAttribute('aria-controls', e.slash.id);
    }
    const shown = shownItems(e);
    const current = shown.find(item => item.hasAttribute('data-active'));
    setActive(e, current || shown[0]);
    placeSlash(e, at.start);
}
function applySlash(e, item) {
    const at = e.slashOpen;
    if (!at || !item) return;
    const q = e.quill;
    const caret = (q.getSelection() || { index: at.end }).index;
    const name = item.getAttribute('data-editor-block');
    const raw = item.getAttribute('value');
    closeSlash(e);
    q.deleteText(at.start, Math.max(0, caret - at.start), 'user');
    q.setSelection(at.start, 0, 'silent');
    if (name === 'paragraph') {
        for (const f of BLOCKS) if (e.formats.includes(f)) q.formatLine(at.start, 0, f, false, 'user');
    } else {
        const value = name === 'list' && raw === 'check' ? 'unchecked' : (raw || true);
        q.formatLine(at.start, 0, name, value, 'user');
    }
    q.setSelection(at.start, 0, 'silent');
    reflect(e);
}
function caretAfter(delta) {
    let index = 0, after = null;
    for (const op of delta.ops || []) {
        if (typeof op.retain === 'number') index += op.retain;
        else if (typeof op.insert === 'string') { index += op.insert.length; after = index; }
        else if (op.insert) { index += 1; after = index; }
    }
    return after;
}
function moveSlash(e, step) {
    const shown = shownItems(e);
    if (!shown.length) return;
    const i = shown.findIndex(item => item.hasAttribute('data-active'));
    setActive(e, shown[(i + step + shown.length) % shown.length]);
}
function wireSlash(e) {
    if (!e.slash) return;
    e.slash.hidden = true;
    const on = (target, type, fn, opts) => listen(e, target, type, fn, opts);
    const q = e.quill;
    q.on('text-change', (delta, old, source) => { if (source === 'user') updateSlash(e, true, caretAfter(delta)); });
    q.on('selection-change', range => {
        if (!range) closeSlash(e);
        else if (!e.slash.hidden) updateSlash(e, false);
    });
    on(e.el, 'keydown', ev => {
        if (e.slash.hidden || composing(ev) || ev.target !== q.root) return;
        const plain = !ev.altKey && !ev.ctrlKey && !ev.metaKey && !ev.shiftKey;
        if (ev.key === 'ArrowDown' && plain) moveSlash(e, 1);
        else if (ev.key === 'ArrowUp' && plain) moveSlash(e, -1);
        else if ((ev.key === 'Enter' || ev.key === 'Tab') && plain) {
            applySlash(e, shownItems(e).find(item => item.hasAttribute('data-active')));
        } else if (ev.key === 'Escape') {
            e.slashDismissed = e.slashOpen ? e.slashOpen.start : null;
            closeSlash(e);
        } else return;
        ev.preventDefault();
        ev.stopPropagation();
    }, true);
    on(e.slash, 'mousedown', ev => { if (ev.target.closest('.menu-item')) ev.preventDefault(); });
    on(e.slash, 'click', ev => {
        const item = ev.target.closest('.menu-item[data-editor-block]');
        if (item && slashItems(e).includes(item) && !item.hidden) applySlash(e, item);
    });
    on(e.slash, 'pointermove', ev => {
        const item = ev.target.closest('.menu-item[data-editor-block]');
        if (item && !item.hidden && !item.hasAttribute('data-active')) setActive(e, item);
    });
}
const Delta = Quill.import('delta');
const MEDIA = ['image', 'video'];
function mediaUrl(url) {
    const s = String(url ?? '').trim();
    if (!s) return null;
    try {
        const { protocol } = new URL(s, document.baseURI);
        return protocol === 'http:' || protocol === 'https:' ? s : null;
    } catch (x) {
        return null;
    }
}
const INLINE_TYPES = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];
const INLINE_MAX = 2000000;
function inlineImage(url) {
    const s = String(url ?? '').trim();
    return /^data:image\/(?:png|jpeg|gif|webp);base64,[A-Za-z0-9+/=\s]+$/i.test(s) ? s : null;
}
function inlineBytes(s) {
    const b64 = s.slice(s.indexOf(',') + 1).replace(/\s/g, '');
    return Math.floor(b64.length * 3 / 4) - (b64.endsWith('==') ? 2 : b64.endsWith('=') ? 1 : 0);
}
function imageUrlFor(e, url) {
    const kept = mediaUrl(url);
    if (kept) return kept;
    const inline = e.inline ? inlineImage(url) : null;
    return inline && inlineBytes(inline) <= e.inline.max ? inline : null;
}
function sizeOf(value) {
    if (value === undefined) return undefined;
    const s = String(value ?? '').trim();
    if (!s) return '';
    return /^\d{1,6}$/.test(s) && Number(s) > 0 ? String(Number(s)) : null;
}
function sizeEvent(value) {
    const n = sizeOf(value);
    return n ? Number(n) : null;
}
const QuillImage = Quill.import('formats/image');
const ALIGNS = ['start', 'end', 'center'];
const IMAGE_ATTRIBUTES = ['alt', 'height', 'width', 'data-align'];
function kept(name, value) {
    if (name === 'data-align') return ALIGNS.includes(value);
    if (name === 'width' || name === 'height') return !!sizeOf(value);
    return true;
}
function setSize(node, name, value) {
    const size = sizeOf(value);
    if (size) node.setAttribute(name, size);
    else node.removeAttribute(name);
}
class SednaImage extends QuillImage {
    static sanitize(url) { return mediaUrl(url) ?? inlineImage(url) ?? '//:0'; }
    static formats(node) {
        return IMAGE_ATTRIBUTES.reduce((f, name) => {
            if (!node.hasAttribute(name)) return f;
            const value = node.getAttribute(name);
            if (kept(name, value)) f[name] = value;
            return f;
        }, {});
    }
    format(name, value) {
        if (name === 'width' || name === 'height') return setSize(this.domNode, name, value);
        if (name !== 'data-align') return super.format(name, value);
        if (ALIGNS.includes(value)) this.domNode.setAttribute(name, value);
        else this.domNode.removeAttribute(name);
    }
}
const BlockEmbed = Quill.import('blots/block/embed');
const VIDEO_ATTRIBUTES = ['width', 'height', 'poster', 'aria-label', 'data-align'];
class SednaVideo extends BlockEmbed {
    static blotName = 'video';
    static tagName = 'VIDEO';
    static create(value) {
        const node = super.create(value);
        node.setAttribute('controls', '');
        node.setAttribute('src', mediaUrl(value) ?? '//:0');
        return node;
    }
    static value(node) {
        return node.getAttribute('src') || node.querySelector('source[src]')?.getAttribute('src') || '';
    }
    static formats(node) {
        return VIDEO_ATTRIBUTES.reduce((f, name) => {
            if (!node.hasAttribute(name)) return f;
            const value = node.getAttribute(name);
            if (kept(name, value)) f[name] = value;
            return f;
        }, {});
    }
    format(name, value) {
        if (name === 'width' || name === 'height') return setSize(this.domNode, name, value);
        if (!VIDEO_ATTRIBUTES.includes(name)) return super.format(name, value);
        if (name === 'poster' && value) value = mediaUrl(value);
        if (name === 'data-align' && !ALIGNS.includes(value)) value = null;
        if (value) this.domNode.setAttribute(name, value);
        else this.domNode.removeAttribute(name);
    }
}
Quill.register({ 'formats/image': SednaImage, 'formats/video': SednaVideo }, true);
function mediaMatchers(e) {
    const image = (node, delta) => {
        const src = node.getAttribute('src');
        if (imageUrlFor(e, src)) return delta;
        if (e.inline && inlineImage(src)) notify(e, true);
        return new Delta();
    };
    const video = (node, delta) => (mediaUrl(SednaVideo.value(node)) ? delta : new Delta());
    return [['img', image], ['video', video]];
}
const FILE_TYPES = ['image/png', 'image/jpeg', 'image/gif', 'image/webp', 'image/avif', 'image/svg+xml',
    'video/mp4', 'video/webm'];
const FILES_KEPT = 20;
let fileSeq = 0;
const QuillUploader = Quill.import('modules/uploader');
class SednaUploader extends QuillUploader {
    upload(range, files) {
        const all = Array.from(files || []).filter(Boolean);
        if (all.length) this.options.handler.call(this, range, all);
    }
}
Quill.register({ 'modules/uploader': SednaUploader }, true);
function uploaderFor(e) {
    return {
        mimetypes: FILE_TYPES,
        handler: (range, files) => {
            const kept = files.filter(file => FILE_TYPES.includes(file.type));
            let taken = false;
            if (kept.length) {
                const listed = kept.map(file => {
                    const id = 'file-' + (++fileSeq);
                    e.files.set(id, file);
                    return { id, name: file.name || '', type: file.type || '', size: file.size || 0 };
                });
                while (e.files.size > FILES_KEPT) e.files.delete(e.files.keys().next().value);
                if (range) e.lastRange = range;
                taken = !e.emit('sedna-editor-file', { files: listed, index: range ? range.index : null }, true);
            }
            if (!taken && e.inline) {
                const inlined = kept.filter(file => INLINE_TYPES.includes(file.type) && file.size <= e.inline.max);
                inlineFiles(e, inlined, range);
                notify(e, inlined.length < files.length);
                return;
            }
            notify(e, !taken || kept.length < files.length);
        },
    };
}
function inlineFiles(e, files, range) {
    if (!files.length) return;
    const q = e.quill;
    let at = range ? range.index : (q.getSelection()?.index ?? q.getLength() - 1);
    const read = file => new Promise(resolve => {
        const reader = new FileReader();
        reader.onload = () => resolve(typeof reader.result === 'string' ? reader.result : null);
        reader.onerror = () => resolve(null);
        reader.readAsDataURL(file);
    });
    (async () => {
        for (const file of files) {
            const url = await read(file);
            if (e.disposed || !url || !imageUrlFor(e, url)) continue;
            q.insertEmbed(at, 'image', url, 'user');
            at += 1;
        }
        if (!e.disposed) q.setSelection(at, 0, 'user');
    })();
}
function notify(e, show) {
    const notice = e.notice;
    if (!notice) return;
    cancelAnimationFrame(e.noticeFrame);
    if (!show) {
        notice.hidden = true;
        return;
    }
    if (notice.hidden) {
        notice.hidden = false;
        return;
    }
    notice.hidden = true;
    e.noticeFrame = requestAnimationFrame(() => { if (!e.disposed) notice.hidden = false; });
}
function fileOf(e, id) {
    return e.files.get(id) ?? null;
}
function wirePaste(e) {
    const q = e.quill;
    const onPaste = ev => {
        const data = ev.clipboardData;
        const html = data?.getData('text/html');
        if (ev.defaultPrevented || !q.isEnabled() || !html || !data.files?.length) return;
        ev.preventDefault();
        const range = q.getSelection(true);
        if (range) q.clipboard.onPaste(range, { html, text: data.getData('text/plain') });
    };
    q.root.addEventListener('paste', onPaste, true);
    e.cleanups.push(() => q.root.removeEventListener('paste', onPaste, true));
}
function mediaAt(q, range) {
    if (!range || range.length !== 1) return null;
    const op = q.getContents(range.index, 1).ops[0];
    if (!op || typeof op.insert !== 'object') return null;
    const kind = MEDIA.find(k => k in op.insert);
    if (!kind) return null;
    const alt = op.attributes?.[kind === 'image' ? 'alt' : 'aria-label'] ?? '';
    const width = String(op.attributes?.width ?? '');
    const height = String(op.attributes?.height ?? '');
    return { kind, index: range.index, src: String(op.insert[kind] ?? ''), alt, width, height };
}
const SELECTED = 'data-editor-selected';
function mediaKindAt(q, index) {
    if (index < 0 || index >= q.getLength()) return null;
    const op = q.getContents(index, 1).ops[0];
    if (!op || typeof op.insert !== 'object') return null;
    return MEDIA.find(k => k in op.insert) ?? null;
}
function markPicked(e) {
    const q = e.quill;
    for (const node of q.root.querySelectorAll(`[${SELECTED}]`)) node.removeAttribute(SELECTED);
    e.pickedNode = null;
    const picked = e.picked;
    if (!picked) {
        syncBar(e);
        return;
    }
    let node = q.getLeaf(picked.index + 1)[0]?.domNode;
    if (!node?.matches?.('img, video')) node = q.getLine(picked.index)[0]?.domNode;
    if (node?.matches?.('img, video')) {
        node.setAttribute(SELECTED, '');
        e.pickedNode = node;
    }
    syncBar(e);
}
function unpick(e) {
    if (!e.picked) return;
    e.picked = null;
    markPicked(e);
}
function pick(e, kind, index) {
    const q = e.quill;
    if (mediaKindAt(q, index) !== kind) return;
    e.picked = { kind, index, sel: null };
    if (kind === 'image') {
        q.setSelection(index, 1, 'user');
    } else {
        const at = q.getSelection();
        if (at) e.picked.sel = { index: at.index, length: at.length };
    }
    markPicked(e);
}
function pickedRange(e) {
    const picked = e.picked;
    if (!picked || mediaKindAt(e.quill, picked.index) !== picked.kind) return null;
    return { index: picked.index, length: 1 };
}
function wirePick(e) {
    const q = e.quill;
    const on = (target, type, fn, opts) => listen(e, target, type, fn, opts);
    on(q.root, 'click', ev => {
        if (!q.isEnabled() || ev.button) return;
        const node = ev.target.closest?.('img, video');
        const blot = node && Quill.find(node);
        if (!blot) return;
        pick(e, node.tagName === 'IMG' ? 'image' : 'video', q.getIndex(blot));
    });
    on(q.root, 'keydown', ev => {
        if (!ev.shiftKey || ev.altKey || ev.ctrlKey || ev.metaKey || composing(ev) || !q.isEnabled()) return;
        if (ev.key !== 'ArrowLeft' && ev.key !== 'ArrowRight') return;
        const r = q.getSelection();
        if (!r || r.length) return;
        const next = ev.key === 'ArrowRight';
        let at = -1;
        if (!next) at = mediaKindAt(q, r.index - 1) === 'video' ? r.index - 1 : -1;
        else if (mediaKindAt(q, r.index) === 'video') at = r.index;
        else if (q.getText(r.index, 1) === '\n' && mediaKindAt(q, r.index + 1) === 'video') at = r.index + 1;
        if (at < 0) return;
        ev.preventDefault();
        pick(e, 'video', at);
    }, true);
    q.on('text-change', () => { if (!e.mediaing && !e.keepPick) unpick(e); });
    q.on('selection-change', range => {
        const p = e.picked;
        if (!p || e.mediaing) return;
        if (!range && e.bar && e.bar.contains(document.activeElement)) return;
        let still;
        if (p.kind === 'image') {
            still = range && range.index === p.index && range.length === 1;
        } else {
            if (!p.sel && range) p.sel = { index: range.index, length: range.length };
            still = range && p.sel && range.index === p.sel.index && range.length === p.sel.length;
        }
        if (!still) unpick(e);
    });
}
function insertMedia(e, kind, url, alt, range, size = {}) {
    const q = e.quill;
    if (!q.scroll.query(kind)) {
        warnOnce('media:' + kind, `this editor does not take a ${kind}: offer data-editor-format="${kind}" or name it in data-editor-formats.`);
        return null;
    }
    const src = kind === 'image' ? imageUrlFor(e, url) : mediaUrl(url);
    if (!src) return null;
    const sizes = { width: sizeOf(size.width), height: sizeOf(size.height) };
    if (sizes.width === null || sizes.height === null) return null;
    const at = range || q.getSelection() || e.lastRange || { index: q.getLength() - 1, length: 0 };
    const text = String(alt ?? '').trim();
    const was = mediaAt(q, at);
    for (const name of ['width', 'height']) {
        if (sizes[name] === undefined) sizes[name] = was && was.kind === kind ? was[name] : '';
    }
    q.updateContents(new Delta().retain(at.index).delete(at.length).insert({ [kind]: src }), 'user');
    const index = [at.index, at.index + 1].find(i => {
        const op = q.getContents(i, 1).ops[0];
        return op && typeof op.insert === 'object' && op.insert[kind] === src;
    }) ?? at.index;
    if (text) q.formatText(index, 1, kind === 'image' ? 'alt' : 'aria-label', text, 'user');
    for (const name of ['width', 'height']) {
        if (sizes[name]) q.formatText(index, 1, name, sizes[name], 'user');
    }
    q.setSelection(index + 1, 0, 'silent');
    e.lastRange = { index: index + 1, length: 0 };
    return stateOf(e);
}
function fieldOf(panel, name, kind) {
    return Array.from(panel.querySelectorAll(`[${name}]`)).find(f => {
        const only = f.closest('[data-editor-media-for]');
        return !only || only.getAttribute('data-editor-media-for') === kind;
    }) || null;
}
function openMedia(e, kind) {
    const q = e.quill;
    const picked = pickedRange(e);
    let range = picked || q.getSelection(true) || e.lastRange;
    if (!range) return;
    const on = mediaAt(q, range);
    const existing = on && on.kind === kind ? on : null;
    if (picked && !existing) range = { index: picked.index + 1, length: 0 };
    const asked = e.emit('sedna-editor-media', {
        kind, src: existing?.src ?? '', alt: existing?.alt ?? '',
        width: sizeEvent(existing?.width), height: sizeEvent(existing?.height),
    }, true);
    const panel = e.media;
    if (!asked || !panel) {
        if (asked) warnOnce('media', 'an image or video control needs the app\'s [data-editor-media] form inside the editor, or a sedna-editor-media listener that cancels the event and inserts.');
        return;
    }
    e.mediaing = { kind, range };
    panel.setAttribute('data-editor-media-kind', kind);
    for (const part of panel.querySelectorAll('[data-editor-media-for]')) {
        part.hidden = part.getAttribute('data-editor-media-for') !== kind;
    }
    const url = fieldOf(panel, 'data-editor-media-url', kind);
    const alt = fieldOf(panel, 'data-editor-media-alt', kind);
    if (url) {
        url.value = existing ? existing.src : '';
        url.removeAttribute('aria-invalid');
    }
    if (alt) alt.value = existing ? existing.alt : '';
    for (const name of ['width', 'height']) {
        const field = fieldOf(panel, `data-editor-media-${name}`, kind);
        if (!field) continue;
        field.value = existing ? existing[name] : '';
        field.removeAttribute('aria-invalid');
    }
    panel.hidden = false;
    place(e, panel, range);
    (url || panel).focus({ preventScroll: true });
}
function closeMedia(e, refocus) {
    if (!e.media || e.media.hidden) return;
    e.media.hidden = true;
    const was = e.mediaing;
    e.mediaing = null;
    unpick(e);
    if (refocus) {
        e.quill.focus();
        if (was) e.quill.setSelection(was.range.index + was.range.length, 0, 'silent');
    }
}
function saveMedia(e) {
    const was = e.mediaing;
    if (!was) return;
    const url = fieldOf(e.media, 'data-editor-media-url', was.kind);
    const alt = fieldOf(e.media, 'data-editor-media-alt', was.kind);
    const given = (url?.value || '').trim();
    if (!given) return closeMedia(e, true);
    const size = {};
    const bad = [];
    for (const name of ['width', 'height']) {
        const field = fieldOf(e.media, `data-editor-media-${name}`, was.kind);
        if (!field) continue;
        size[name] = sizeOf(field.validity?.badInput ? 'x' : field.value);
        if (size[name] === null) bad.push(field);
    }
    const urlBad = !(was.kind === 'image' ? imageUrlFor(e, given) : mediaUrl(given));
    if (urlBad && url) url.setAttribute('aria-invalid', 'true');
    for (const field of bad) field.setAttribute('aria-invalid', 'true');
    if (urlBad || bad.length) {
        (urlBad && url ? url : bad[0]).focus();
        return;
    }
    e.mediaing = null;
    e.media.hidden = true;
    unpick(e);
    e.quill.focus();
    insertMedia(e, was.kind, given, alt?.value, was.range, size);
    reflect(e);
}
function wireMedia(e) {
    wirePaste(e);
    wirePick(e);
    const panel = e.media;
    if (!panel) return;
    const on = (target, type, fn, opts) => listen(e, target, type, fn, opts);
    on(panel, 'click', ev => {
        if (ev.target.closest('[data-editor-media-save]')) saveMedia(e);
        else if (ev.target.closest('[data-editor-media-cancel]')) closeMedia(e, true);
    });
    on(panel, 'keydown', ev => {
        if (composing(ev)) return;
        if (ev.key === 'Enter' && ev.target.matches('input')) {
            ev.preventDefault();
            saveMedia(e);
        } else if (ev.key === 'Escape') {
            ev.preventDefault();
            ev.stopPropagation();
            closeMedia(e, true);
        }
    });
    on(panel, 'input', ev => {
        if (ev.target.matches('[data-editor-media-url],[data-editor-media-width],[data-editor-media-height]')) ev.target.removeAttribute('aria-invalid');
    });
    on(document, 'pointerdown', ev => {
        if (!panel.hidden && !panel.contains(ev.target) && !ev.target.closest?.('[data-editor-format="image"],[data-editor-format="video"]')) closeMedia(e, false);
    }, true);
}
function takeMediaRange(e) {
    const was = e.mediaing;
    if (!was) return null;
    closeMedia(e, false);
    return was.range;
}
const BAR_CONTROL = '[data-editor-media-size],[data-editor-media-align],[data-editor-media-edit],[data-editor-media-remove]';
function barControls(e) {
    if (!e.bar) return [];
    return Array.from(e.bar.querySelectorAll(BAR_CONTROL)).filter(c => !c.hidden && !c.closest('[data-editor-media-for][hidden]'));
}
function syncBar(e) {
    const bar = e.bar;
    if (!bar || e.disposed) return;
    const node = e.pickedNode;
    const picked = pickedRange(e);
    if (!node || !picked) {
        bar.hidden = true;
        return;
    }
    for (const part of bar.querySelectorAll('[data-editor-media-for]')) {
        part.hidden = part.getAttribute('data-editor-media-for') !== e.picked.kind;
    }
    const width = node.getAttribute('width') || '';
    const align = node.getAttribute('data-align') || '';
    for (const c of bar.querySelectorAll('[data-editor-media-size]')) {
        const size = c.getAttribute('data-editor-media-size');
        c.setAttribute('aria-pressed', String(sizeOf(size) === (sizeOf(width) || '') && !node.hasAttribute('height')));
    }
    for (const c of bar.querySelectorAll('[data-editor-media-align]')) {
        c.setAttribute('aria-pressed', String(c.getAttribute('data-editor-media-align') === align));
    }
    bar.hidden = false;
    placeBar(e);
}
function placeBar(e) {
    const bar = e.bar;
    const node = e.pickedNode;
    if (!bar || bar.hidden || !node) return;
    const frame = e.el.getBoundingClientRect();
    const rect = node.getBoundingClientRect();
    bar.style.transform = 'translate(0px, 0px)';
    const own = bar.getBoundingClientRect();
    const rtl = getComputedStyle(e.quill.root).direction === 'rtl';
    let x = (rtl ? rect.right - own.width : rect.left) - frame.left;
    x = Math.max(8, Math.min(x, frame.width - own.width - 8));
    let y = rect.top - frame.top - own.height - 6;
    if (y < 8) y = Math.min(rect.bottom - frame.top + 6, frame.height - own.height - 8);
    const z = window.sednaUi._.zoomOf(bar);
    bar.style.transform = `translate(${Math.round(x / z)}px, ${Math.round(y / z)}px)`;
}
function barAct(e, c) {
    const p = pickedRange(e);
    if (!p) return;
    const q = e.quill;
    const kind = e.picked.kind;
    if (c.hasAttribute('data-editor-media-edit')) {
        openMedia(e, kind);
        return;
    }
    e.keepPick = true;
    try {
        if (c.hasAttribute('data-editor-media-remove')) {
            e.keepPick = false;
            q.deleteText(p.index, 1, 'user');
            q.focus();
            return;
        }
        if (c.hasAttribute('data-editor-media-size')) {
            const width = sizeOf(c.getAttribute('data-editor-media-size'));
            if (width === null) return;
            q.formatText(p.index, 1, 'width', width || false, 'user');
            q.formatText(p.index, 1, 'height', false, 'user');
        } else if (c.hasAttribute('data-editor-media-align')) {
            q.formatText(p.index, 1, 'data-align', c.getAttribute('data-editor-media-align') || false, 'user');
        }
    } finally {
        e.keepPick = false;
    }
    markPicked(e);
}
function toBar(e) {
    const list = barControls(e);
    if (!e.bar || e.bar.hidden || !list.length) return false;
    const stop = list.find(c => c.tabIndex === 0) || list[0];
    for (const c of list) c.tabIndex = c === stop ? 0 : -1;
    stop.focus();
    return true;
}
function wireBar(e) {
    const bar = e.bar;
    if (!bar) return;
    bar.hidden = true;
    const on = (target, type, fn, opts) => listen(e, target, type, fn, opts);
    on(bar, 'click', ev => {
        const c = ev.target.closest(BAR_CONTROL);
        if (c && bar.contains(c) && !c.disabled) barAct(e, c);
    });
    on(bar, 'mousedown', ev => { if (ev.target.closest(BAR_CONTROL)) ev.preventDefault(); });
    on(bar, 'keydown', ev => {
        const list = barControls(e);
        const i = list.indexOf(ev.target);
        if (ev.key === 'Escape') {
            ev.preventDefault();
            ev.stopPropagation();
            const p = pickedRange(e);
            e.quill.focus();
            if (p && e.picked.kind === 'image') e.quill.setSelection(p.index, 1, 'silent');
            return;
        }
        if (i < 0 || ev.altKey || ev.ctrlKey || ev.metaKey) return;
        const rtl = getComputedStyle(bar).direction === 'rtl';
        const step = { ArrowRight: rtl ? -1 : 1, ArrowLeft: rtl ? 1 : -1 }[ev.key];
        let next = null;
        if (step) next = list[(i + step + list.length) % list.length];
        else if (ev.key === 'Home') next = list[0];
        else if (ev.key === 'End') next = list[list.length - 1];
        if (!next) return;
        ev.preventDefault();
        for (const c of list) c.tabIndex = c === next ? 0 : -1;
        next.focus();
    });
    on(e.quill.root, 'scroll', () => placeBar(e));
    on(window, 'resize', () => placeBar(e));
    for (const c of bar.querySelectorAll(BAR_CONTROL)) c.tabIndex = -1;
}
const SednaRule = (() => {
    const BlockEmbed = Quill.import('blots/block/embed');
    return class SednaRule extends BlockEmbed {
        static blotName = 'divider';
        static tagName = 'HR';
    };
})();
Quill.register({ 'formats/divider': SednaRule }, true);
function insertRule(e, at) {
    const q = e.quill;
    if (!q.scroll.query('divider')) return false;
    const range = at || q.getSelection(true) || e.lastRange;
    if (!range) return false;
    q.updateContents(new Delta().retain(range.index).delete(range.length).insert({ divider: true }), 'user');
    const index = [range.index, range.index + 1].find(i => q.getContents(i, 1).ops[0]?.insert?.divider) ?? range.index;
    q.setSelection(index + 1, 0, 'silent');
    e.lastRange = { index: index + 1, length: 0 };
    reflect(e);
    return true;
}
const INLINE_MARKS = [
    { format: 'bold', pattern: /\*\*([^*\s](?:[^*]*[^*\s])?)\*\*$/, mark: 2, last: '*' },
    { format: 'strike', pattern: /~~([^~\s](?:[^~]*[^~\s])?)~~$/, mark: 2, last: '~' },
    { format: 'code', pattern: /`([^`]+)`$/, mark: 1, last: '`' },
    { format: 'italic', pattern: /(?<![*\w])\*([^*\s](?:[^*]*[^*\s])?)\*$/, mark: 1, last: '*' },
];
function autoformatBindings(e) {
    const has = f => e.formats.includes(f);
    const plain = { list: false, 'code-block': false };
    const line = (range, ctx, fn) => {
        const q = e.quill;
        q.history.cutoff();
        const start = range.index - ctx.prefix.length;
        q.deleteText(start, ctx.prefix.length, 'user');
        fn(start);
        q.history.cutoff();
        reflect(e);
        return false;
    };
    return {
        'sedna heading': {
            key: ' ', collapsed: true, format: plain, prefix: /^#{1,6}$/,
            handler(range, ctx) {
                if (!has('header')) return true;
                return line(range, ctx, start => e.quill.formatLine(start, 0, 'header', ctx.prefix.length, 'user'));
            },
        },
        'sedna quote': {
            key: ' ', collapsed: true, format: plain, prefix: /^>$/,
            handler(range, ctx) {
                if (!has('blockquote')) return true;
                return line(range, ctx, start => e.quill.formatLine(start, 0, 'blockquote', true, 'user'));
            },
        },
        'sedna rule': {
            key: 'Enter', collapsed: true, format: plain, prefix: /^---$/, suffix: /^$/,
            handler(range, ctx) {
                if (!has('divider')) return true;
                return line(range, ctx, start => insertRule(e, { index: start, length: 0 }));
            },
        },
        'sedna code block': {
            key: 'Enter', collapsed: true, format: plain, prefix: /^```$/, suffix: /^$/,
            handler(range, ctx) {
                if (!has('code-block')) return true;
                return line(range, ctx, start => e.quill.formatLine(start, 0, 'code-block', true, 'user'));
            },
        },
    };
}
function wireAutoformat(e) {
    const q = e.quill;
    q.on('text-change', (delta, old, source) => {
        if (source !== 'user' || e.autoformatting || !e.formats.some(f => INLINE_MARKS.some(m => m.format === f))) return;
        const typed = delta.ops.find(op => typeof op.insert === 'string');
        if (!typed || typed.insert.length !== 1 || !INLINE_MARKS.some(m => m.last === typed.insert)) return;
        const caret = caretAfter(delta);
        if (caret == null) return;
        const [block, offset] = q.getLine(caret);
        if (!block) return;
        const here = q.getFormat(caret - 1, 1);
        if (here['code-block'] || here.code) return;
        const before = q.getText(caret - offset, offset);
        for (const rule of INLINE_MARKS) {
            if (!e.formats.includes(rule.format)) continue;
            const m = rule.pattern.exec(before);
            if (!m) continue;
            const start = caret - offset + m.index;
            e.autoformatting = true;
            try {
                q.history.cutoff();
                q.updateContents(new Delta().retain(start).delete(rule.mark).retain(m[1].length, { [rule.format]: true }).delete(rule.mark), 'user');
                q.setSelection(start + m[1].length, 0, 'silent');
                q.format(rule.format, false, 'silent');
                q.history.cutoff();
            } finally {
                e.autoformatting = false;
            }
            break;
        }
    });
}
const MENTION = /(?:^|\s)@([^\s@]{0,40})$/;
const SednaMention = (() => {
    const Inline = Quill.import('blots/inline');
    return class SednaMention extends Inline {
        static blotName = 'mention';
        static tagName = 'DATA';
        static create(value) {
            const node = super.create();
            node.setAttribute('value', String(value).slice(0, 200));
            return node;
        }
        static formats(node) { return node.getAttribute('value'); }
        format(name, value) {
            if (name !== this.statics.blotName || !value) super.format(name, value);
            else this.domNode.setAttribute('value', String(value).slice(0, 200));
        }
    };
})();
Quill.register({ 'formats/mention': SednaMention }, true);
let mentionIds = 0;
function mentionItems(e) {
    if (!e.mention) return [];
    return Array.from(e.mention.querySelectorAll('.menu-item[data-mention-value]'))
        .filter(item => item.closest('[data-editor-mention]') === e.mention && !item.disabled && item.getAttribute('aria-disabled') !== 'true');
}
const mentionLabel = item => String(item.getAttribute('data-label') || item.textContent || '').trim();
function mentionAt(e, caret) {
    const q = e.quill;
    const range = caret == null ? q.getSelection() : { index: caret, length: 0 };
    if (!range || range.length) return null;
    const [line, offset] = q.getLine(range.index);
    if (!line) return null;
    let format = {};
    try { format = q.getFormat(range.index, 0); } catch (x) { format = {}; }
    if (format['code-block'] || format.code) return null;
    const m = MENTION.exec(q.getText(range.index - offset, offset));
    if (!m) return null;
    return { start: range.index - m[1].length - 1, end: range.index, query: m[1] };
}
function setMentionActive(e, item) {
    for (const it of mentionItems(e)) {
        const on = it === item;
        it.toggleAttribute('data-active', on);
        it.setAttribute('aria-selected', on ? 'true' : 'false');
    }
    if (item) {
        e.quill.root.setAttribute('aria-activedescendant', item.id);
        item.scrollIntoView({ block: 'nearest' });
    } else if (e.slash?.hidden !== false) {
        e.quill.root.removeAttribute('aria-activedescendant');
    }
}
const shownMentions = e => mentionItems(e).filter(item => !item.hidden);
function closeMention(e) {
    if (!e.mention || e.mention.hidden) return;
    e.mention.hidden = true;
    e.mentionOpen = null;
    setMentionActive(e, null);
    e.quill.root.removeAttribute('aria-controls');
}
function placeMention(e, index) {
    const menu = e.mention;
    const b = e.quill.getBounds(index, 0);
    if (!b) return;
    const frame = e.el.getBoundingClientRect();
    const box = e.quill.container.getBoundingClientRect();
    menu.style.transform = 'translate(0px, 0px)';
    const own = menu.getBoundingClientRect();
    const rtl = getComputedStyle(e.quill.root).direction === 'rtl';
    let x = box.left - frame.left + (rtl ? b.right - own.width : b.left);
    x = Math.max(0, Math.min(x, frame.width - own.width));
    let y = box.top - frame.top + b.bottom + 4;
    if (frame.top + y + own.height > window.innerHeight - 8) y = box.top - frame.top + b.top - own.height - 4;
    const z = window.sednaUi._.zoomOf(menu);
    menu.style.transform = `translate(${Math.round(x / z)}px, ${Math.round(y / z)}px)`;
}
function updateMention(e, typed, caret) {
    if (!e.mention || e.disposed) return;
    const at = mentionAt(e, caret);
    if (!at || !e.formats.includes('mention')) {
        e.mentionDismissed = null;
        closeMention(e);
        return;
    }
    if (e.mentionDismissed === at.start || (!typed && e.mention.hidden)) return;
    const own = e.mentionQuery !== at.query || e.mention.hidden;
    let appAnswers = e.mentionAppAnswers;
    if (own && typed) {
        e.mentionQuery = at.query;
        appAnswers = !e.emit('sedna-editor-mention', { query: at.query }, true);
        e.mentionAppAnswers = appAnswers;
    }
    renderMention(e, at, appAnswers);
}
function renderMention(e, at, appAnswers) {
    const score = window.sednaUi._.score;
    let any = false;
    for (const item of mentionItems(e)) {
        const match = appAnswers || !at.query
            || score(at.query, mentionLabel(item), 0) >= 0
            || score(at.query, item.getAttribute('data-mention-value') || '', 0) >= 0;
        item.hidden = !match;
        if (match) any = true;
    }
    if (!any) {
        closeMention(e);
        return;
    }
    const wasOpen = !e.mention.hidden;
    e.mentionOpen = at;
    if (!wasOpen) {
        e.mention.setAttribute('role', 'listbox');
        if (!e.mention.id) e.mention.id = 'sedna-mention-menu-' + (++mentionIds);
        e.mention.hidden = false;
        e.quill.root.setAttribute('aria-controls', e.mention.id);
    }
    for (const item of mentionItems(e)) {
        item.setAttribute('role', 'option');
        if (!item.id) item.id = 'sedna-editor-mention-' + (++mentionIds);
    }
    const shown = shownMentions(e);
    setMentionActive(e, shown.find(item => item.hasAttribute('data-active')) || shown[0]);
    placeMention(e, at.start);
}
function applyMention(e, item) {
    const at = e.mentionOpen;
    if (!at || !item) return;
    const q = e.quill;
    const caret = (q.getSelection() || { index: at.end }).index;
    const label = '@' + mentionLabel(item);
    const value = item.getAttribute('data-mention-value');
    closeMention(e);
    q.history.cutoff();
    q.updateContents(new Delta().retain(at.start).delete(Math.max(0, caret - at.start)).insert(label, { mention: value }).insert(' '), 'user');
    q.setSelection(at.start + label.length + 1, 0, 'silent');
    q.history.cutoff();
    reflect(e);
}
function setMentions(e, list) {
    const menu = e.mention;
    const template = menu?.querySelector('template[data-editor-mention-item]');
    if (!menu || !template) {
        warnOnce('mentions', 'mentions() needs a [data-editor-mention] menu with a <template data-editor-mention-item> inside the editor.');
        return 0;
    }
    for (const old of menu.querySelectorAll('[data-editor-mention-made]')) old.remove();
    let made = 0;
    for (const entry of Array.isArray(list) ? list : []) {
        const value = String(entry?.value ?? '').trim();
        if (!value) continue;
        const row = window.sednaUi._.fill(template, { label: entry.label ?? value, note: entry.note, icon: entry.icon });
        if (!row) continue;
        row.setAttribute('data-mention-value', value);
        row.setAttribute('data-label', String(entry.label ?? value));
        row.setAttribute('data-editor-mention-made', '');
        menu.append(row);
        made++;
    }
    const at = mentionAt(e);
    if (at && e.formats.includes('mention') && e.mentionDismissed !== at.start) renderMention(e, at, true);
    return made;
}
function wireMention(e) {
    if (!e.mention) return;
    e.mention.hidden = true;
    const on = (target, type, fn, opts) => listen(e, target, type, fn, opts);
    const q = e.quill;
    q.on('text-change', (delta, old, source) => { if (source === 'user') updateMention(e, true, caretAfter(delta)); });
    q.on('selection-change', range => {
        if (!range) closeMention(e);
        else if (!e.mention.hidden) updateMention(e, false);
    });
    on(e.el, 'keydown', ev => {
        if (e.mention.hidden || composing(ev) || ev.target !== q.root) return;
        const plain = !ev.altKey && !ev.ctrlKey && !ev.metaKey && !ev.shiftKey;
        const shown = shownMentions(e);
        const move = step => {
            const i = shown.findIndex(item => item.hasAttribute('data-active'));
            if (shown.length) setMentionActive(e, shown[(i + step + shown.length) % shown.length]);
        };
        if (ev.key === 'ArrowDown' && plain) move(1);
        else if (ev.key === 'ArrowUp' && plain) move(-1);
        else if ((ev.key === 'Enter' || ev.key === 'Tab') && plain) applyMention(e, shown.find(item => item.hasAttribute('data-active')));
        else if (ev.key === 'Escape') {
            e.mentionDismissed = e.mentionOpen ? e.mentionOpen.start : null;
            closeMention(e);
        } else return;
        ev.preventDefault();
        ev.stopPropagation();
    }, true);
    on(e.mention, 'mousedown', ev => { if (ev.target.closest('.menu-item')) ev.preventDefault(); });
    on(e.mention, 'click', ev => {
        const item = ev.target.closest('.menu-item[data-mention-value]');
        if (item && mentionItems(e).includes(item) && !item.hidden) applyMention(e, item);
    });
    on(e.mention, 'pointermove', ev => {
        const item = ev.target.closest('.menu-item[data-mention-value]');
        if (item && !item.hidden && !item.hasAttribute('data-active')) setMentionActive(e, item);
    });
}
const editors = new Map();
function wireLabels(e, labels) {
    if (e.unlabel) e.unlabel();
    const onLabel = ev => {
        if (e.value.disabled) return;
        ev.preventDefault();
        e.quill.focus();
    };
    labels.forEach(l => l.addEventListener('click', onLabel));
    e.unlabel = () => labels.forEach(l => l.removeEventListener('click', onLabel));
}
function describe(e) {
    const ta = e.value;
    const root = e.quill.root;
    root.setAttribute('role', 'textbox');
    root.setAttribute('aria-multiline', 'true');
    const labelledBy = ta.getAttribute('aria-labelledby');
    const labels = ta.id ? Array.from(document.querySelectorAll(`label[for="${CSS.escape(ta.id)}"]`)) : [];
    if (labelledBy) {
        root.setAttribute('aria-labelledby', labelledBy);
    } else if (labels.length) {
        root.setAttribute('aria-labelledby', labels.map((l, i) => {
            if (!l.id) l.id = `${ta.id}-label${i ? '-' + i : ''}`;
            return l.id;
        }).join(' '));
    } else if (ta.getAttribute('aria-label')) {
        root.setAttribute('aria-label', ta.getAttribute('aria-label'));
    }
    wireLabels(e, labelledBy ? [] : labels);
    const describedBy = ta.getAttribute('aria-describedby');
    if (describedBy) root.setAttribute('aria-describedby', describedBy);
    else root.removeAttribute('aria-describedby');
    if (ta.getAttribute('aria-invalid') === 'true') root.setAttribute('aria-invalid', 'true');
    else if (!e.el.hasAttribute('aria-invalid')) root.removeAttribute('aria-invalid');
    if (ta.placeholder) root.setAttribute('data-placeholder', ta.placeholder);
    const off = ta.disabled || ta.readOnly;
    e.quill.enable(!off);
    root.setAttribute('aria-readonly', off ? 'true' : 'false');
    reflect(e);
}
function start(e) {
    const { value, body, toolbar, link, media, slash, notice, bar, mention } = readMarkup(e.el);
    if (!value || !body) {
        e.el.setAttribute('data-editor-state', 'error');
        throw new Error('a [data-editor] element needs a <textarea data-editor-value> and a <div class="editor-body"> inside it.');
    }
    Object.assign(e, { value, body, toolbar, link, media, slash, notice, bar, mention, controls: controlsOf(e.el) });
    e.el.setAttribute('data-editor-state', 'loading');
    const formats = formatsOf(e.el);
    e.formats = formats;
    e.inline = null;
    if (e.el.hasAttribute('data-editor-inline-images')) {
        if (formats.includes('image')) {
            const max = Number(e.el.getAttribute('data-editor-inline-max'));
            e.inline = { max: Number.isFinite(max) && max > 0 ? max : INLINE_MAX };
        } else {
            warnOnce('inline-images', 'data-editor-inline-images needs an editor that takes images: offer data-editor-format="image" or name it in data-editor-formats.');
        }
    }
    e.quill = new Quill(body, {
        formats,
        modules: {
            toolbar: false,
            history: { delay: 800, maxStack: 200, userOnly: true },
            clipboard: { matchers: mediaMatchers(e) },
            uploader: uploaderFor(e),
            table: formats.includes('table'),
            keyboard: {
                bindings: {
                    toolbar: { key: 'F10', altKey: true, handler: () => (toBar(e) ? false : toToolbar(e)) },
                    link: { key: 'k', shortKey: true, handler: () => { if (e.link) openLink(e); return !e.link; } },
                    tab: { key: 'Tab', handler: () => true },
                    ...autoformatBindings(e),
                },
            },
        },
    });
    load(e, value.value);
    watchValue(e);
    watchRequired(e);
    describe(e);
    wireToolbar(e);
    wireLink(e);
    wireMedia(e);
    wireSlash(e);
    wireBar(e);
    wireLimit(e);
    wireMention(e);
    wireAutoformat(e);
    const q = e.quill;
    q.on('text-change', (delta, old, source) => {
        changed(e);
        if (source === 'user') notify(e, false);
    });
    q.on('editor-change', () => reflect(e));
    q.on('selection-change', range => { if (range) e.lastRange = range; });
    const onFocusOut = ev => { if (!e.el.contains(ev.relatedTarget)) left(e); };
    e.el.addEventListener('focusout', onFocusOut);
    e.cleanups.push(() => e.el.removeEventListener('focusout', onFocusOut));
    const attrs = new MutationObserver(() => { if (!e.disposed) describe(e); });
    attrs.observe(value, { attributes: true, attributeFilter: ['disabled', 'readonly', 'aria-label', 'aria-labelledby', 'aria-describedby', 'aria-invalid', 'placeholder'] });
    e.cleanups.push(() => attrs.disconnect());
    e.cleanups.push(() => wireLabels(e, []));
    e.el.setAttribute('data-editor-state', 'ready');
    e.emit('sedna-editor-ready', stateOf(e));
}
function dispose(e) {
    if (e.disposed) return;
    flush(e);
    e.disposed = true;
    editors.delete(e.el);
    e.cleanups.splice(0).forEach(off => { try { off(); } catch (x) { /* ignore */ } });
    e.el.removeAttribute('data-editor-state');
}
function makeApi(e) {
    return {
        get element() { return e.el; },
        get quill() { return e.quill; },
        state: () => stateOf(e),
        html: () => { flush(e); return htmlOf(e.quill); },
        set: html => {
            e.setting = true;
            try {
                e.quill.setContents(e.quill.clipboard.convert({ html: html || '' }), 'user');
            } finally {
                e.setting = false;
            }
            return stateOf(e);
        },
        insert: text => {
            const range = e.quill.getSelection() || e.lastRange || { index: e.quill.getLength() - 1, length: 0 };
            e.quill.insertText(range.index, String(text ?? ''), 'user');
            e.quill.setSelection(range.index + String(text ?? '').length, 0, 'silent');
            return stateOf(e);
        },
        insertImage: (url, alt, width, height) => insertMedia(e, 'image', url, alt, takeMediaRange(e), { width, height }),
        insertVideo: (url, label, width, height) => insertMedia(e, 'video', url, label, takeMediaRange(e), { width, height }),
        mentions: list => setMentions(e, list),
        focus: () => e.quill.focus(),
        enable: on => {
            e.value.disabled = on === false;
            describe(e);
        },
        file: id => fileOf(e, id),
        invoke: (method, args) => invoke(e, method, args),
        destroy: () => dispose(e),
    };
}
function invoke(e, method, args) {
    const a = args || [];
    const api = e.api;
    switch (method) {
        case 'state': return api.state();
        case 'set': return api.set(a[0]);
        case 'insert': return api.insert(a[0]);
        case 'image': return api.insertImage(a[0], a[1], a[2], a[3]);
        case 'video': return api.insertVideo(a[0], a[1], a[2], a[3]);
        case 'mentions': return api.mentions(a[0]);
        case 'focus': api.focus(); return null;
        case 'enable': api.enable(a[0] !== false); return null;
        case 'file': return api.file(a[0]);
        default:
            warnOnce('invoke:' + method, `"${method}" is not an editor method.`);
            return null;
    }
}
function attach(el) {
    let e = editors.get(el);
    if (!e) {
        e = { el, written: [], pending: false, writeTimer: 0, files: new Map(), cleanups: [], disposed: false, changed: false, loading: false, lastRange: null };
        e.emit = (name, detail, cancelable) => el.dispatchEvent(new CustomEvent(name, { bubbles: true, cancelable: !!cancelable, detail }));
        e.api = makeApi(e);
        editors.set(el, e);
        try {
            start(e);
        } catch (x) {
            dispose(e);
            el.setAttribute('data-editor-state', 'error');
            return Promise.reject(x);
        }
    }
    return Promise.resolve(e.api);
}
function sweep() {
    for (const e of [...editors.values()]) if (!e.el.isConnected) dispose(e);
}
export { attach, sweep };
