/* ═══════════════════════════════════════════════════════════════════════════
   GENERATED FILE — DO NOT EDIT.

   Built by build/bundle-js.sh from src/Sedna.UI/barcode-parts/. Edit the part
   that owns the behaviour and re-run that script; a guard test fails the build
   if this file and the parts disagree. Adding a part needs no change here —
   the directory is the source of truth.

   Contents, in load order:
     10-code128.js
     20-ean.js
     50-barcode.js
     99-exports.js
   ═══════════════════════════════════════════════════════════════════════════ */

/* ── 10-code128.js ──────────────────────────────────────────────── */
/* ── Code 128 ─────────────────────────────────────────────────────────────────
   ISO/IEC 15417, as written. Three character sets share one table of patterns: A holds
   capitals and control characters, B capitals and small letters, C two digits at once. The
   text is encoded in the fewest symbols, changing set where that pays for itself.

   A symbol is six widths, bar and space in turn, eleven modules in all; the stop has a
   seventh. Both encoders return their widths as one array that starts with a bar.
   ─────────────────────────────────────────────────────────────────────────── */
const PATTERNS = ('212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 '
    + '123122 123221 223211 221132 221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 '
    + '232121 111323 131123 131321 112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 '
    + '313121 211331 231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 '
    + '111422 121124 121421 141122 141221 112214 112412 122114 122411 142112 142211 241211 221114 413111 241112 134111 '
    + '111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 '
    + '114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 2331112').split(' ');

const SHIFT = 98, START = 103, STOP = 106;
/* What changes to a set, from any of the others. */
const TO = [101, 100, 99];
const PAIR = /^[0-9]{2}$/;

/* A character's value in set A (0) or B (1), or -1 where the set does not hold it. */
function valueIn(set, code) {
    if (code >= 32 && code < 96) return code - 32;
    if (set === 0) return code < 32 ? code + 64 : -1;
    return code >= 96 && code < 128 ? code - 32 : -1;
}

/* The text's widths, or null for a character Code 128 does not hold. */
function code128(text) {
    const n = text.length;
    // From the end: the fewest symbols for the rest of the text in each set, and the first step there.
    const cost = new Array(n + 1), step = new Array(n + 1);
    cost[n] = [0, 0, 0];
    for (let i = n - 1; i >= 0; i--) {
        const code = text.charCodeAt(i);
        const stay = [Infinity, Infinity, Infinity], how = [null, null, null];
        for (const set of [0, 1]) {
            const own = valueIn(set, code), other = valueIn(1 - set, code);
            if (own >= 0) { stay[set] = 1 + cost[i + 1][set]; how[set] = { values: [own], next: i + 1, set }; }
            else if (other >= 0) { stay[set] = 2 + cost[i + 1][set]; how[set] = { values: [SHIFT, other], next: i + 1, set }; }
        }
        if (PAIR.test(text.slice(i, i + 2))) { stay[2] = 1 + cost[i + 2][2]; how[2] = { values: [Number(text.slice(i, i + 2))], next: i + 2, set: 2 }; }
        cost[i] = stay.slice();
        step[i] = how.slice();
        for (const set of [0, 1, 2]) for (const to of [0, 1, 2]) {
            if (1 + stay[to] < cost[i][set]) { cost[i][set] = 1 + stay[to]; step[i][set] = { values: [TO[to]], next: i, set: to }; }
        }
    }
    const least = Math.min(...cost[0]);
    if (!n || least === Infinity) return null;
    // B first among equals: it is the set most readers' own examples start with.
    let set = [1, 2, 0].find(s => cost[0][s] === least);
    const values = [START + set];
    for (let i = 0; i < n;) {
        const s = step[i][set];
        values.push(...s.values);
        i = s.next;
        set = s.set;
    }
    values.push(values.reduce((sum, v, i) => sum + v * Math.max(1, i), 0) % 103, STOP);
    return Array.from(values.map(v => PATTERNS[v]).join(''), Number);
}

/* ── 20-ean.js ──────────────────────────────────────────────── */
/* ── EAN-13 and EAN-8 ─────────────────────────────────────────────────────────
   ISO/IEC 15420, as written: seven or eight digits are an EAN-8, twelve or thirteen an
   EAN-13. The last digit checks the others. Left out, it is worked out; written, it has to
   be right — a wrong one is a number mistyped, and nothing is drawn.
   ─────────────────────────────────────────────────────────────────────────── */
const DIGITS = ['3211', '2221', '2122', '1411', '1132', '1231', '1114', '1312', '1213', '3112'];
/* An EAN-13's first digit has no bars: it says which of the left six are drawn mirrored. */
const MIRRORED = ['000000', '001011', '001101', '001110', '010011', '011001', '011100', '010101', '010110', '011010'];

/* The digits with their check digit, or null for what is not an EAN. */
function eanDigits(text) {
    const digits = text.replace(/[\s-]/g, '');
    if (!/^([0-9]{7,8}|[0-9]{12,13})$/.test(digits)) return null;
    const long = digits.length > 8, body = digits.slice(0, long ? 12 : 7);
    // Weighted three and one in turn, from the right.
    const sum = Array.from(body).reduceRight((total, d, i) => total + d * ((body.length - i) % 2 ? 3 : 1), 0);
    const whole = body + (10 - sum % 10) % 10;
    return digits.length === whole.length && digits !== whole ? null : whole;
}

function ean(text) {
    const whole = eanDigits(text);
    if (!whole) return null;
    const long = whole.length === 13, digits = Array.from(long ? whole.slice(1) : whole, Number);
    const mirrored = long ? MIRRORED[whole[0]] : '0000', half = digits.length / 2;
    const left = digits.slice(0, half).map((d, i) => (mirrored[i] === '1' ? Array.from(DIGITS[d]).reverse().join('') : DIGITS[d]));
    const right = digits.slice(half).map(d => DIGITS[d]);
    return Array.from('111' + left.join('') + '11111' + right.join('') + '111', Number);
}

/* ── 50-barcode.js ──────────────────────────────────────────────── */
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

/* ── 99-exports.js ──────────────────────────────────────────────── */
/* ── The module's surface ─────────────────────────────────────────────────────
   Only the front door in Sedna.UI.js imports this module, and it calls these two.
   ─────────────────────────────────────────────────────────────────────────── */
export { attach, sweep };

