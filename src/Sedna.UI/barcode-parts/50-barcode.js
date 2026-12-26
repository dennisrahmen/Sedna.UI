/* ── A barcode ────────────────────────────────────────────────────────────────
   `attach` starts one on the app's `[data-barcode]` element: an `<svg>` inside it, hidden
   from assistive technology because the element's own `aria-label` names it, holding one
   path of the bars. The stylesheet colours it and gives it its height; the script says how
   many modules wide it is, `--barcode-modules`.

   `data-barcode` is the text and `data-barcode-type` how it is written: `code128`, which is
   the default, or `ean`. Both are watched. `data-barcode-state` says how it went: `ready`,
   `empty` for no text, `invalid` for a text the type does not hold, which draws nothing.
   ─────────────────────────────────────────────────────────────────────────── */
const SVG_NS = 'http://www.w3.org/2000/svg';
const barcodes = new Set();

function render(b) {
    const el = b.el, text = el.getAttribute('data-barcode') || '';
    const type = (el.getAttribute('data-barcode-type') || 'code128').trim().toLowerCase();
    const widths = !text ? null : type === 'ean' ? ean(text) : type === 'code128' ? code128(text) : null;
    let d = '', x = 0;
    for (const [i, w] of (widths || []).entries()) {
        if (i % 2 === 0) d += `M${x} 0h${w}v1h-${w}z`;
        x += w;
    }
    b.modules = x;
    b.path.setAttribute('d', d);
    b.svg.setAttribute('viewBox', `0 0 ${Math.max(1, x)} 1`);
    // Written again when the app's own render has replaced the style attribute.
    if (el.style.getPropertyValue('--barcode-modules') !== (x ? String(x) : '')) el.style.setProperty('--barcode-modules', x ? String(x) : '');
    const state = x ? 'ready' : text ? 'invalid' : 'empty';
    if (state === 'invalid' && b.said !== text + type) {
        b.said = text + type;
        console.warn(`Sedna.UI barcode: "${text}" is not a text the type "${type}" holds.`);
    }
    if (el.getAttribute('data-barcode-state') !== state) el.setAttribute('data-barcode-state', state);
    snap(b);
}

/* A module is a whole number of the screen's own pixels, the most that fit, so that bars meant to be
   the same are the same: a scanner reads narrow even bars and fails on wide uneven ones. What is left
   over goes to the quiet zone. With less than a pixel for a module, or before the barcode has a width,
   the stylesheet's own share stands. */
function snap(b) {
    const { el, svg } = b;
    svg.style.removeProperty('--barcode-side');
    if (!b.modules) return;
    const zoom = window.sednaUi._.zoomOf(el), ratio = (window.devicePixelRatio || 1) * zoom;
    const quiet = Math.max(0, parseFloat(getComputedStyle(el).getPropertyValue('--barcode-quiet')) || 0);
    const whole = el.getBoundingClientRect().width / zoom * ratio, room = whole / (b.modules + 2 * quiet);
    const module = Math.floor(room + 0.01);
    if (module < 1) return;
    const side = module * b.modules;
    svg.style.setProperty('--barcode-side', side / ratio + 'px');
    svg.style.setProperty('--barcode-gap', Math.round((whole - side) / 2) / ratio + 'px');
}

const sizes = new ResizeObserver(entries => {
    for (const e of entries) if (e.target.__sednaBarcode) snap(e.target.__sednaBarcode);
});
window.addEventListener('resize', () => { for (const b of barcodes) snap(b); });

const changes = new MutationObserver(records => {
    for (const el of new Set(records.map(r => r.target))) if (el.__sednaBarcode) render(el.__sednaBarcode);
});

/* Starts the barcode on an element the app wrote. */
function attach(el) {
    if (el.__sednaBarcode) return el.__sednaBarcode.handle;
    const svg = document.createElementNS(SVG_NS, 'svg'), path = document.createElementNS(SVG_NS, 'path');
    for (const [name, value] of [['aria-hidden', 'true'], ['focusable', 'false'], ['preserveAspectRatio', 'none'], ['shape-rendering', 'crispEdges']]) svg.setAttribute(name, value);
    svg.append(path);
    el.prepend(svg);
    const b = { el, svg, path, modules: 0, said: '', handle: { element: el } };
    el.__sednaBarcode = b;
    barcodes.add(b);
    render(b);
    sizes.observe(el);
    changes.observe(el, { attributes: true, attributeFilter: ['data-barcode', 'data-barcode-type', 'style'] });
    return b.handle;
}

/* Disposes every barcode whose element is no longer in the document. */
function sweep() {
    for (const b of barcodes) {
        if (b.el.isConnected) continue;
        barcodes.delete(b);
        sizes.unobserve(b.el);
        b.svg.remove();
        b.el.removeAttribute('data-barcode-state');
        b.el.style.removeProperty('--barcode-modules');
        delete b.el.__sednaBarcode;
    }
}
