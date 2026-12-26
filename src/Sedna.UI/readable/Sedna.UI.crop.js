/* ═══════════════════════════════════════════════════════════════════════════
   GENERATED FILE — DO NOT EDIT.

   Built by build/bundle-js.sh from src/Sedna.UI/crop-parts/. Edit the part
   that owns the behaviour and re-run that script; a guard test fails the build
   if this file and the parts disagree. Adding a part needs no change here —
   the directory is the source of truth.

   Contents, in load order:
     10-area.js
     50-crop.js
     99-exports.js
   ═══════════════════════════════════════════════════════════════════════════ */

/* ── 10-area.js ──────────────────────────────────────────────── */
/* ── The area ─────────────────────────────────────────────────────────────────
   `x,y,width,height` in whole pixels of the picture itself, from its top left corner as
   it is shown: what every image library's crop takes, and the same on every screen.
   The functions here take and return `{ x, y, w, h }`, not yet rounded, and keep it
   inside a picture of W × H; `ratio` is width to height, or 0 for any shape.
   ─────────────────────────────────────────────────────────────────────────── */
function clamp(v, lo, hi) { return Math.min(Math.max(v, lo), Math.max(lo, hi)); }

/* "1", "1.5", "16/9" and "16:9". Anything else is any shape. */
function parseRatio(raw) {
    const m = /^\s*(\d*\.?\d+)\s*(?:[/:]\s*(\d*\.?\d+)\s*)?$/.exec(raw || '');
    const r = m ? Number(m[1]) / Number(m[2] || 1) : 0;
    return Number.isFinite(r) && r > 0 ? r : 0;
}

function parseArea(raw) {
    const n = String(raw || '').split(',').map(s => (s.trim() ? Number(s) : NaN));
    return n.length === 4 && n.every(Number.isFinite) && n[2] > 0 && n[3] > 0 ? { x: n[0], y: n[1], w: n[2], h: n[3] } : null;
}

/* Whole pixels, still inside the picture, and exactly as wide as high when that is the shape. */
function rounded(a, W, H, ratio) {
    const w = clamp(Math.round(a.w), 1, W);
    const h = clamp(Math.round(ratio ? w / ratio : a.h), 1, H);
    return { x: clamp(Math.round(a.x), 0, W - w), y: clamp(Math.round(a.y), 0, H - h), w, h };
}

/* The largest area of a shape, in the middle. */
function largest(W, H, ratio) {
    const w = ratio ? Math.min(W, H * ratio) : W;
    const h = ratio ? w / ratio : H;
    return { x: (W - w) / 2, y: (H - h) / 2, w, h };
}

/* An area given a size about a point of itself — `ax`, `ay` from 0 to 1, the corner or the
   middle that stays — no smaller than `min`, and no larger than the picture has room for there. */
function resized(a, w, h, ax, ay, W, H, ratio, min) {
    const px = a.x + a.w * ax, py = a.y + a.h * ay;
    const room = (at, size, k) => Math.min(k > 0 ? at / k : Infinity, k < 1 ? (size - at) / (1 - k) : Infinity);
    let maxW = room(px, W, ax), maxH = room(py, H, ay);
    if (ratio) {
        maxW = Math.min(maxW, maxH * ratio);
        w = clamp(w, Math.min(Math.max(min, min * ratio), maxW), maxW);
        h = w / ratio;
    } else {
        w = clamp(w, Math.min(min, maxW), maxW);
        h = clamp(h, Math.min(min, maxH), maxH);
    }
    return { x: px - w * ax, y: py - h * ay, w, h };
}

function moved(a, dx, dy, W, H) {
    return { x: clamp(a.x + dx, 0, W - a.w), y: clamp(a.y + dy, 0, H - a.h), w: a.w, h: a.h };
}

/* An area from outside, or one whose shape has changed: about its own middle, inside the picture. */
function settled(a, W, H, ratio, min) {
    let w = Math.min(a.w, W), h = Math.min(a.h, H);
    if (ratio) {
        const side = Math.sqrt(w * h * ratio);
        w = Math.min(side, W, H * ratio);
        h = w / ratio;
    }
    const cx = a.x + a.w / 2, cy = a.y + a.h / 2;
    const at = moved({ x: cx - w / 2, y: cy - h / 2, w, h }, 0, 0, W, H);
    return w >= min && h >= min ? at : resized(at, Math.max(w, min), Math.max(h, min), at.x + w / 2 > W / 2 ? 1 : 0, at.y + h / 2 > H / 2 ? 1 : 0, W, H, ratio, min);
}

/* ── 50-crop.js ──────────────────────────────────────────────── */
/* ── A picture crop ───────────────────────────────────────────────────────────
   `attach` starts one on the app's `[data-crop]`. The app wrote the picture and the frame
   over it; this module adds the shade around the frame and the handles on it, both hidden
   from assistive technology, and writes four custom properties the stylesheet places them by.

     * the area is in the field, `[data-crop-value]`: read when the picture has loaded, the
       largest one of the shape when the field is empty, and written with `input` while it
       changes by key and `input` then `change` when a change is finished;
     * a value written to the field from outside is shown, and a form reset is followed;
     * another picture in the same `<img>` starts afresh, unless the field was given an area for it;
     * `data-crop-ratio` is the shape and `data-crop-min` the smallest side in the picture's
       pixels. Both are followed when they change;
     * `disabled` or `readonly` on the field locks it.

   A press on the frame moves it and one on a handle resizes it. With the focus on the frame the
   arrows move it, Shift and the arrows resize it from its top left corner, and + and − resize it
   about its middle. A `[data-crop-action]` button does one of those steps.
   ─────────────────────────────────────────────────────────────────────────── */
const crops = new Set();

/* Smaller than this on the screen, the handles would cover the frame. */
const SHOWN_MIN = 56;

const EDGES = { nw: [0, 0], ne: [1, 0], se: [1, 1], sw: [0, 1], n: [0.5, 0], e: [1, 0.5], s: [0.5, 1], w: [0, 0.5] };

/* What each key and button does: a move, or a change of size about a point. */
const STEPS = {
    left: { dx: -1 }, right: { dx: 1 }, up: { dy: -1 }, down: { dy: 1 },
    larger: { dw: 2, dh: 2, at: 0.5 }, smaller: { dw: -2, dh: -2, at: 0.5 },
    wider: { dw: 1, at: 0 }, narrower: { dw: -1, at: 0 }, taller: { dh: 1, at: 0 }, shorter: { dh: -1, at: 0 },
};
const KEYS = { ArrowLeft: ['left', 'narrower'], ArrowRight: ['right', 'wider'], ArrowUp: ['up', 'shorter'], ArrowDown: ['down', 'taller'] };

function locked(c) { return c.value.disabled || c.value.hasAttribute('readonly'); }

function text(a) { return `${a.x},${a.y},${a.w},${a.h}`; }

/* The smallest side, in the picture's pixels: what the app asks for, and what can still be held. */
function smallest(c) {
    const asked = Number(c.el.getAttribute('data-crop-min')) || 0;
    const shown = c.img.clientWidth ? SHOWN_MIN * c.W / c.img.clientWidth : 1;
    return Math.min(Math.max(asked, shown, 1), c.W, c.H);
}

function place(c) {
    const a = c.area, s = c.stage.style;
    s.setProperty('--crop-x', `${a.x / c.W * 100}%`);
    s.setProperty('--crop-y', `${a.y / c.H * 100}%`);
    s.setProperty('--crop-w', `${a.w / c.W * 100}%`);
    s.setProperty('--crop-h', `${a.h / c.H * 100}%`);
    c.stage.toggleAttribute('data-crop-locked', locked(c));
    if (locked(c)) c.frame.setAttribute('aria-disabled', 'true'); else c.frame.removeAttribute('aria-disabled');
    c.el.querySelectorAll('[data-crop-action]').forEach(b => { b.disabled = locked(c); });
}

/* Writes the area to the field and tells the page. `done` is a change finished. */
function write(c, done) {
    const v = text(rounded(c.area, c.W, c.H, c.ratio));
    if (v !== c.native.get.call(c.value)) {
        c.written = v;
        c.native.set.call(c.value, v);
        c.value.dispatchEvent(new Event('input', { bubbles: true }));
    }
    if (done && v !== c.told) {
        c.told = v;
        c.value.dispatchEvent(new Event('change', { bubbles: true }));
    }
}

/* The app's sentence with the area in it, for a reader who cannot see the frame move. */
function say(c) {
    const live = c.el.querySelector('[data-crop-announce]');
    if (!live) return;
    const a = rounded(c.area, c.W, c.H, c.ratio);
    const words = { x: a.x, y: a.y, width: a.w, height: a.h };
    live.textContent = live.getAttribute('data-crop-announce').replace(/\{(x|y|width|height)\}/g, (_, k) => words[k]);
}

/* The picture has arrived, or its shape was changed. */
function begin(c) {
    if (c.disposed || !c.img.complete || !c.img.naturalWidth) return;
    const field = c.native.get.call(c.value), given = parseArea(field);
    const another = c.src !== null && c.src !== c.img.currentSrc;
    c.src = c.img.currentSrc;
    c.W = c.img.naturalWidth;
    c.H = c.img.naturalHeight;
    c.ratio = parseRatio(c.el.getAttribute('data-crop-ratio'));
    // An area this crop wrote belongs to the picture before.
    const keep = given && !(another && field === c.written);
    c.drag = null;
    c.area = keep ? settled(given, c.W, c.H, c.ratio, smallest(c)) : largest(c.W, c.H, c.ratio);
    c.told = field;
    place(c);
    c.el.setAttribute('data-crop-state', 'ready');
    write(c, true);
}

function failed(c) {
    c.drag = null;
    c.el.setAttribute('data-crop-state', 'error');
}

function step(c, name) {
    if (!c.area || locked(c)) return false;
    if (name === 'reset') c.area = largest(c.W, c.H, c.ratio);
    else {
        const s = STEPS[name];
        if (!s) return false;
        const by = Math.max(1, Math.min(c.W, c.H) / 50);
        if (s.at === undefined) c.area = moved(c.area, (s.dx || 0) * by, (s.dy || 0) * by, c.W, c.H);
        else {
            // With a fixed shape a change of either side is a change of both.
            const w = c.ratio && !s.dw ? c.area.w + s.dh * by * c.ratio : c.area.w + (s.dw || 0) * by;
            c.area = resized(c.area, w, c.area.h + (s.dh || 0) * by, s.at, s.at, c.W, c.H, c.ratio, smallest(c));
        }
    }
    place(c);
    return true;
}

function key(c, e) {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const name = KEYS[e.key] ? KEYS[e.key][e.shiftKey ? 1 : 0] : e.key === '+' || e.key === '=' ? 'larger' : e.key === '-' ? 'smaller' : null;
    if (!name || locked(c)) return;
    e.preventDefault();
    if (step(c, name)) write(c, false);
}

/* A held key is one change, finished when it is let go. */
function keyDone(c) {
    if (!c.area || c.told === c.native.get.call(c.value)) return;
    write(c, true);
    say(c);
}

function down(c, e) {
    if (c.drag || !c.area || locked(c) || !e.isPrimary || (e.pointerType === 'mouse' && e.button !== 0)) return;
    e.preventDefault();
    c.frame.focus({ preventScroll: true });
    try { c.frame.setPointerCapture(e.pointerId); } catch (x) { /* followed without capture */ }
    const handle = e.target.closest('[data-crop-edge]');
    c.drag = { id: e.pointerId, x: e.clientX, y: e.clientY, from: c.area, edge: handle ? EDGES[handle.getAttribute('data-crop-edge')] : null };
    c.stage.setAttribute('data-crop-moving', '');
}

function move(c, e) {
    const d = c.drag;
    if (!d || e.pointerId !== d.id) return;
    e.preventDefault();
    const box = c.img.getBoundingClientRect();
    if (!box.width || !box.height) return;
    const dx = (e.clientX - d.x) * c.W / box.width, dy = (e.clientY - d.y) * c.H / box.height;
    if (!d.edge) c.area = moved(d.from, dx, dy, c.W, c.H);
    else {
        // The corner or the side across from the one held stays where it is.
        const [ex, ey] = d.edge, sx = (ex - 0.5) * 2, sy = (ey - 0.5) * 2;
        let w = d.from.w + dx * sx;
        const h = d.from.h + dy * sy;
        if (c.ratio) w = Math.abs(dx) >= Math.abs(dy) * c.ratio ? w : h * c.ratio;
        c.area = resized(d.from, w, h, 1 - ex, 1 - ey, c.W, c.H, c.ratio, smallest(c));
    }
    place(c);
}

function up(c, e) {
    if (!c.drag || e.pointerId !== c.drag.id) return;
    c.drag = null;
    c.stage.removeAttribute('data-crop-moving');
    write(c, true);
    say(c);
}

let delegated = false;
function delegate() {
    if (delegated) return;
    delegated = true;
    document.addEventListener('click', e => {
        const button = e.target && e.target.closest ? e.target.closest('[data-crop-action]') : null;
        const host = button && button.closest('[data-crop]');
        const c = host && host.__sednaCrop;
        if (!c || !step(c, button.getAttribute('data-crop-action'))) return;
        write(c, true);
        say(c);
    });
}

/* A value set by Blazor or a script, and a form reset. */
function watchValue(c) {
    const field = c.value, native = c.native;
    const show = () => {
        const given = parseArea(native.get.call(field));
        if (c.disposed || !c.area || c.drag) return;
        c.area = given ? settled(given, c.W, c.H, c.ratio, smallest(c)) : largest(c.W, c.H, c.ratio);
        place(c);
    };
    Object.defineProperty(field, 'value', {
        configurable: true,
        get() { return native.get.call(this); },
        set(v) {
            native.set.call(this, v);
            const value = v == null ? '' : String(v);
            // What this crop wrote, arriving back from the app.
            if (value === c.written || (c.area && value === text(rounded(c.area, c.W, c.H, c.ratio)))) return;
            show();
        },
    });
    c.cleanups.push(() => { delete field.value; });
    if (field.form) {
        const form = field.form, onReset = () => setTimeout(show, 0);
        form.addEventListener('reset', onReset);
        c.cleanups.push(() => form.removeEventListener('reset', onReset));
    }
}

/* Starts a crop on an element the app wrote. Returns its handle, or null when the markup lacks a part. */
function attach(el) {
    if (el.__sednaCrop) return el.__sednaCrop.handle;
    const stage = el.querySelector('[data-crop-stage]'), img = stage && stage.querySelector('img');
    const frame = stage && stage.querySelector('[data-crop-frame]');
    const value = el.querySelector('input[data-crop-value], textarea[data-crop-value]');
    if (!img || !frame || !value) {
        el.setAttribute('data-crop-state', 'error');
        console.warn('Sedna.UI crop: a [data-crop] needs a [data-crop-stage] holding an <img> and a [data-crop-frame], and an input[data-crop-value].');
        return null;
    }
    delegate();
    const drawn = (className, parent) => {
        const s = document.createElement('span');
        s.className = className;
        s.setAttribute('aria-hidden', 'true');
        parent.append(s);
        return s;
    };
    const added = [drawn('form-crop-shade', stage)];
    for (const edge of Object.keys(EDGES)) {
        const h = drawn('form-crop-handle', frame);
        h.setAttribute('data-crop-edge', edge);
        added.push(h);
    }
    // The arrows are the frame's, so a screen reader has to pass them on.
    if (!frame.hasAttribute('role')) frame.setAttribute('role', 'application');
    if (!frame.hasAttribute('tabindex')) frame.tabIndex = 0;

    const proto = value instanceof HTMLTextAreaElement ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
    const c = {
        el, stage, img, frame, value, added, native: Object.getOwnPropertyDescriptor(proto, 'value'),
        area: null, W: 0, H: 0, ratio: 0, src: null, written: null, told: null, drag: null, cleanups: [], disposed: false,
    };
    c.handle = {
        element: el,
        /** The area in the picture's own pixels, or null until the picture has loaded. */
        get area() {
            if (!c.area) return null;
            const a = rounded(c.area, c.W, c.H, c.ratio);
            return { x: a.x, y: a.y, width: a.w, height: a.h };
        },
        /** The largest area of the shape, as the reset button does. */
        reset() { if (step(c, 'reset')) write(c, true); },
    };
    el.__sednaCrop = c;
    crops.add(c);

    const on = (target, type, fn) => {
        const handler = e => fn(c, e);
        target.addEventListener(type, handler);
        c.cleanups.push(() => target.removeEventListener(type, handler));
    };
    on(frame, 'pointerdown', down);
    on(frame, 'pointermove', move);
    ['pointerup', 'pointercancel', 'lostpointercapture'].forEach(type => on(frame, type, up));
    on(frame, 'keydown', key);
    on(frame, 'keyup', keyDone);
    on(frame, 'blur', keyDone);
    on(img, 'load', begin);
    on(img, 'error', failed);
    watchValue(c);

    const attributes = new MutationObserver(records => {
        if (records.some(r => r.target === el) && c.area) {
            c.ratio = parseRatio(el.getAttribute('data-crop-ratio'));
            c.area = settled(c.area, c.W, c.H, c.ratio, smallest(c));
            place(c);
            write(c, true);
        } else if (c.area) place(c);
    });
    attributes.observe(el, { attributes: true, attributeFilter: ['data-crop-ratio', 'data-crop-min'] });
    attributes.observe(value, { attributes: true, attributeFilter: ['disabled', 'readonly'] });
    c.cleanups.push(() => attributes.disconnect());

    if (img.complete && img.src && !img.naturalWidth) failed(c);
    else begin(c);
    return c.handle;
}

/* Disposes every crop whose element is no longer in the document. */
function sweep() {
    for (const c of crops) {
        if (c.el.isConnected) continue;
        crops.delete(c);
        c.disposed = true;
        c.cleanups.forEach(fn => fn());
        c.added.forEach(s => s.remove());
        c.el.removeAttribute('data-crop-state');
        delete c.el.__sednaCrop;
    }
}

/* ── 99-exports.js ──────────────────────────────────────────────── */
/* ── The module's surface ─────────────────────────────────────────────────────
   Only the front door in Sedna.UI.js imports this module, and it calls these two.
   ─────────────────────────────────────────────────────────────────────────── */
export { attach, sweep };

