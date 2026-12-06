/* ── Images and videos ────────────────────────────────────────────────────────
   An image is `<img src alt>` inside a line, as Quill writes it; a video is a block of
   its own, `<video controls src>` — never autoplaying, never an iframe. Both are formats
   like any other: an editor holds them only when its toolbar offers them —

     <button … data-editor-format="image" aria-label="Image"><i class="ri-image-line"></i></button>
     <button … data-editor-format="video" aria-label="Video"><i class="ri-video-line"></i></button>

   — or `data-editor-formats` names them, so a pasted picture is cut away from an editor
   that cannot take one. What is kept is an address the editor can show: http, https or
   a relative one. A `data:` image, a `javascript:` anything and a file pasted or dropped
   into the document are not kept. Uploading is the app's: the app puts the file where it
   can be fetched and hands the editor the address.

   A media control opens the app's own form, written once inside the editor and placed
   at the caret as the link form is:

     <div class="editor-media" data-editor-media hidden>
       <input class="form-input" type="url" data-editor-media-url aria-label="Address" />
       <input class="form-input" type="text" data-editor-media-alt aria-label="Description" />
       <button class="btn btn--sm" type="button" data-editor-media-save>Insert</button>
       <button class="btn btn--ghost btn--sm" type="button" data-editor-media-cancel>Cancel</button>
     </div>

   It says which it is for in `data-editor-media-kind` — image or video — and shows only
   the elements inside it whose `data-editor-media-for` names that kind, or that carry
   none: a field marked for one kind is the field for that kind. Opened on an image or a video, it is filled with its address and description and
   Insert replaces it. An address the editor would not keep marks the address field
   `aria-invalid` and leaves the form open.

   The size is two optional fields, `[data-editor-media-width]` and `[data-editor-media-height]`,
   in pixels: the width and height attributes of the image or video, filled when the form
   opens on one. Empty is no attribute, so the browser keeps the aspect ratio; anything but
   a whole number above zero marks the field `aria-invalid` and leaves the form open. A form
   without the fields leaves the size of the media it replaces as it was.

   Before the form opens, the editor sends `sedna-editor-media`, cancelable, with
   `{ kind, src, alt, width, height }` — the media under the caret, or empty strings and
   nulls. An app that would rather open its own dialog — with an upload in it — cancels it
   and answers with `insertImage(url, alt, width, height)` or `insertVideo(url, label, width,
   height)`, which put the media where the caret was.

   A click on an image or a video in the document chooses it: the editor selects it as one
   unit, marks it `data-editor-selected` — which `44-rich-text.css` draws as an outline in the
   focus-ring token — and the image or video control then opens the form filled with it, so
   Insert changes that media rather than adding a second. A video's controls keep their clicks
   as the browser has them, so the frame of the video chooses it, and so does Shift+Arrow from
   the line before it or after it. Typing, a click elsewhere or moving the caret lets it go.

   A file pasted or dropped in sends `sedna-editor-file`, cancelable: an app that takes
   the files cancels it. One that is not taken — not cancelled, or not an image or a video
   the editor knows — shows the app's own notice, written once inside the editor, so the
   reader knows why nothing appeared:

     <p class="editor-notice form-warning" role="alert" data-editor-file-notice hidden>
       <i class="ri-image-line" aria-hidden="true"></i> Pictures cannot be pasted here. Add them as attachments.
     </p>

   It hides again at the next change to the document, or the next file that is taken.

   KEPT INLINE. A form with nowhere to upload to — a feedback dialog whose whole HTML goes
   out in one request — opts in with `data-editor-inline-images` on the `.editor`. A pasted
   or dropped picture nobody takes is then written into the document as a `data:` address,
   and one already in the HTML loaded or pasted is kept. Only a raster picture — PNG, JPEG,
   GIF or WebP, never SVG, which is a document that can carry script — and only up to
   `data-editor-inline-max` bytes each (2000000 by default); a larger one, or another type,
   shows the notice. `sedna-editor-file` is still sent first, so an app with a store takes
   the file as before. The editor must take images. Without the attribute nothing changes:
   a `data:` address is dropped.
   ─────────────────────────────────────────────────────────────────────────── */

const Delta = Quill.import('delta');
const MEDIA = ['image', 'video'];

/* The address as given, if it is one the editor keeps — http, https or relative, resolved
   the way the browser would resolve it — or null. */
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

/* A raster picture written into its own address — `data:image/png;base64,…` — or null. */
const INLINE_TYPES = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];
const INLINE_MAX = 2000000;
function inlineImage(url) {
    const s = String(url ?? '').trim();
    return /^data:image\/(?:png|jpeg|gif|webp);base64,[A-Za-z0-9+/=\s]+$/i.test(s) ? s : null;
}

/* The bytes an inline picture holds, from the length of its base64. */
function inlineBytes(s) {
    const b64 = s.slice(s.indexOf(',') + 1).replace(/\s/g, '');
    return Math.floor(b64.length * 3 / 4) - (b64.endsWith('==') ? 2 : b64.endsWith('=') ? 1 : 0);
}

/* An image address this editor keeps: one any editor keeps, or — where it opted in — a
   raster picture inline, under its cap. Null otherwise. */
function imageUrlFor(e, url) {
    const kept = mediaUrl(url);
    if (kept) return kept;
    const inline = e.inline ? inlineImage(url) : null;
    return inline && inlineBytes(inline) <= e.inline.max ? inline : null;
}

/* A width or a height as the attribute holds it: a whole number of pixels above zero, of at
   most six digits.
   `undefined` for no say in it, '' for none — null, '' and a number field's empty — the
   number as written for a good one, and null for what is not one. */
function sizeOf(value) {
    if (value === undefined) return undefined;
    const s = String(value ?? '').trim();
    if (!s) return '';
    return /^\d{1,6}$/.test(s) && Number(s) > 0 ? String(Number(s)) : null;
}

/* A size for what an event says: the number, or null for none and for one that is not a
   number of pixels. */
function sizeEvent(value) {
    const n = sizeOf(value);
    return n ? Number(n) : null;
}

/* Quill's image, keeping only the addresses above: anything else is written as Quill
   writes an address it refuses, and the clipboard below has already dropped it. */
const QuillImage = Quill.import('formats/image');
/* How a picture or a video sits against its text: `data-align` on the element, `start`,
   `end` or `center` — logical edges, so the same HTML mirrors in a right-to-left document.
   An attribute rather than a class: it is the editor's own, survives as plain HTML, and
   `.prose img[data-align]` styles it wherever the HTML is shown. Any other value is dropped. */
const ALIGNS = ['start', 'end', 'center'];
const IMAGE_ATTRIBUTES = ['alt', 'height', 'width', 'data-align'];

/* Whether an attribute read from the document's markup is a value the format holds: an
   alignment from the list, a size that is a whole number of pixels above zero. */
function kept(name, value) {
    if (name === 'data-align') return ALIGNS.includes(value);
    if (name === 'width' || name === 'height') return !!sizeOf(value);
    return true;
}

// A size written to the element — or removed, when it is not a whole number above zero.
function setSize(node, name, value) {
    const size = sizeOf(value);
    if (size) node.setAttribute(name, size);
    else node.removeAttribute(name);
}
class SednaImage extends QuillImage {
    // An inline raster picture is a format any editor can hold; whether one may enter is
    // decided per editor where it arrives — the paste and load matchers, insertImage, the
    // media form and a pasted file — by imageUrlFor.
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

/* A video the browser plays itself. Quill's own `video` is an iframe — a page from
   anywhere, framed inside the document — so this replaces it under the same name. */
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

    // `<video src>`, or the first `<source src>` inside it — which is written back as `src`.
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

/* What arrives as HTML — a paste, the textarea's value — loses an image or a video whose
   address this editor would not keep, rather than keeping a broken one. An inline picture
   over the cap of an editor that keeps them says so with the notice. */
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

/* A file pasted or dropped into the document is not inlined: uploading is the app's. The
   editor says a file arrived — `sedna-editor-file`, with an id per file — and keeps the
   File under that id, where the app reads it (handle.file(id); from C#,
   ISednaEditors.OpenFileAsync) and answers with insertImage once it is uploaded. A paste
   that carries HTML as well — a picture copied from a page — is pasted as HTML, so its
   address is kept rather than the file.

   The app says it took them by cancelling the event. What it did not take — and a file of
   any other type, which the event never names — shows the notice. */
const FILE_TYPES = ['image/png', 'image/jpeg', 'image/gif', 'image/webp', 'image/avif', 'image/svg+xml',
    'video/mp4', 'video/webm'];
const FILES_KEPT = 20;
let fileSeq = 0;

/* Quill's uploader hands on only the types it lists, and drops every other file in
   silence. This one hands on all of them, so the handler can say which were not taken. */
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
                // Not taken, in an editor that keeps pictures inline: each raster one under the
                // cap is written into the document; anything else still shows the notice.
                const inlined = kept.filter(file => INLINE_TYPES.includes(file.type) && file.size <= e.inline.max);
                inlineFiles(e, inlined, range);
                notify(e, inlined.length < files.length);
                return;
            }
            notify(e, !taken || kept.length < files.length);
        },
    };
}

/* Reads each picture as a `data:` address and puts it where the paste or the drop was, in
   order, the caret after the last. */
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

/* Shows the app's notice, or hides it. Shown again while it is already showing, it is
   hidden for a frame first, so a screen reader hears the alert a second time. */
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

// The image or video the selection is exactly, as its kind, index, address and description — or null.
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

/* ── Choosing the media in the document ──────────────────────────────────────────
   `e.picked` is the media the reader clicked, as its kind and index. An image is selected
   as a range of one, as Quill holds it; a video, a block of its own, cannot be a selection
   of one in any engine — the browser collapses it — so it is held here, beside the caret as
   it was, and let go when the caret moves. Either way the media form and the insert read it from here, and the replacement is a
   delta that needs no selection. The node is marked `data-editor-selected`: an attribute
   Quill's HTML never writes, since the value comes from its delta. */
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
    // A leaf is found by an index inside it, and the index of an edge is the one before; so an
    // image is the leaf at the index after its own, and a video is the block at its own.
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
        // The caret stays where the reader put it: it is how the choice is let go.
        const at = q.getSelection();
        if (at) e.picked.sel = { index: at.index, length: at.length };
    }
    markPicked(e);
}

// The range of the chosen media, while it is still there — or null.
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
    // Shift+Arrow towards a video from the line before it or after it chooses it, as the same
    // keys select an image. Heard before Quill's own keyboard, which moves the selection by one
    // and skips a heard key that was cancelled.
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
    // Choosing is not a state of the document: what changes it, or the caret leaving the media,
    // lets it go — except while the media form is open on it.
    q.on('text-change', () => { if (!e.mediaing && !e.keepPick) unpick(e); });
    q.on('selection-change', range => {
        const p = e.picked;
        if (!p || e.mediaing) return;
        // The focus going to the media bar is not the caret leaving the media.
        if (!range && e.bar && e.bar.contains(document.activeElement)) return;
        let still;
        if (p.kind === 'image') {
            still = range && range.index === p.index && range.length === 1;
        } else {
            // A click on a video can move the caret after it is chosen: the first range is the caret.
            if (!p.sel && range) p.sel = { index: range.index, length: range.length };
            still = range && p.sel && range.index === p.sel.index && range.length === p.sel.length;
        }
        if (!still) unpick(e);
    });
}

/* Puts an image or a video in place of the range — the caret, the media it is on — and
   the caret after it. Null when the editor does not take that kind or the address is not
   one it keeps, or a size is not a number of pixels. A size not given — undefined — is the
   size of the media it replaces; given empty, there is none. */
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
    // A video put in the middle of a line starts a line of its own, one place on — and Quill
    // formats the place it was asked for, so the description is written once it is there.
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

// The form's field for this kind: the first one not set aside for the other kind.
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
    // A chosen image asked for a video, or the reverse, is not replaced: the new one goes after it.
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
    // The size as the attribute holds it, so a value the form would refuse — a percentage —
    // is shown, and is the reader's to correct or clear.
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
    // A size is a whole number of pixels, or its field says it is not. A number field holding
    // text it cannot read answers an empty value, and its validity says what it was.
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
    // A press anywhere else closes it, leaving the focus where the press put it.
    on(document, 'pointerdown', ev => {
        if (!panel.hidden && !panel.contains(ev.target) && !ev.target.closest?.('[data-editor-format="image"],[data-editor-format="video"]')) closeMedia(e, false);
    }, true);
}

/* The range an insert from the app replaces: the open media form's, which it then closes,
   or none — the caret, as insertMedia finds it. */
function takeMediaRange(e) {
    const was = e.mediaing;
    if (!was) return null;
    closeMedia(e, false);
    return was.range;
}
