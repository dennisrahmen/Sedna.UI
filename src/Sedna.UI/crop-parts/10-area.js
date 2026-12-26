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
