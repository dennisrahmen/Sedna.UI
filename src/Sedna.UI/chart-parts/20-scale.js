/* ── Numbers and scales ───────────────────────────────────────────────────────
   The one thing the chart writes that the app did not is the numbers on an axis —
   a tick is no value in the data. They are written in the page's language, through
   `Intl.NumberFormat`, with the options the app names in `data-chart-format` as JSON:

     data-chart-format='{"notation":"compact"}'
     data-chart-format='{"style":"currency","currency":"EUR","maximumFractionDigits":0}'
     data-chart-format='{"style":"percent"}'

   A value in the data is said in the app's own words — the cell's text — and the
   format only writes one the app gave as a bare number, in JSON or a call.

   The value axis runs over nice steps (1, 2, 2.5, 5 × 10ⁿ), as many as there is room
   for, and takes in zero unless `data-chart-min` says otherwise: a bar that does not
   start at zero misstates its value. `data-chart-min` and `data-chart-max` fix either
   end; `data-chart-min="auto"` lets a line or a scatter start near its lowest value.
   ─────────────────────────────────────────────────────────────────────────── */

function languageOf(el) {
    const holder = el.closest('[lang]');
    return (holder && holder.getAttribute('lang')) || document.documentElement.lang || undefined;
}

function formatter(el) {
    const lang = languageOf(el);
    let options = {};
    const raw = el.getAttribute('data-chart-format');
    if (raw) {
        try {
            options = JSON.parse(raw) || {};
        } catch (e) {
            warnOnce('format:' + raw, 'data-chart-format is not JSON. Write the Intl.NumberFormat options, e.g. {"notation":"compact"}.');
        }
    }
    let full, percent;
    try {
        full = new Intl.NumberFormat(lang, options);
    } catch (e) {
        warnOnce('format-options:' + raw, 'data-chart-format names options Intl.NumberFormat refuses.');
        full = new Intl.NumberFormat(lang);
    }
    try { percent = new Intl.NumberFormat(lang, { style: 'percent', maximumFractionDigits: 1 }); }
    catch (e) { percent = new Intl.NumberFormat(undefined, { style: 'percent' }); }
    // A tick needs no more digits than its step has, and no trailing zeros.
    const ticks = new Map();
    return {
        lang,
        value: v => full.format(v),
        percent: v => percent.format(v),
        /* Every tick of an axis, with as many digits as it takes for no two to read
           alike — a compact `2K` beside `2K` says nothing. */
        ticksOf(axis) {
            let out = [];
            for (let extra = 0; extra <= 3; extra++) {
                out = axis.ticks.map(t => this.tick(t, axis, extra));
                if (new Set(out).size === out.length) break;
            }
            return out;
        },
        tick(v, axis, extra = 0) {
            // A percentage is a hundred times the number, so it needs two digits fewer.
            const wanted = Math.max(0, decimalsOf(axis.step) - (options.style === 'percent' ? 2 : 0));
            // Numbers that are small all the way are written as powers of ten; the others keep
            // every digit that sets two of them apart.
            const powers = wanted > 6 && Math.max(Math.abs(axis.lo), Math.abs(axis.hi)) < 1e-3;
            const digits = powers ? 1 + extra : Math.min(12, wanted + extra);
            const key = digits + (powers ? 'e' : '');
            if (!ticks.has(key)) {
                const o = Object.assign({}, options, { maximumFractionDigits: digits });
                o.minimumFractionDigits = Math.min(o.minimumFractionDigits ?? 0, digits);
                if (powers) o.notation = 'scientific';
                delete o.maximumSignificantDigits;
                delete o.minimumSignificantDigits;
                let f;
                try { f = new Intl.NumberFormat(lang, o); } catch (e) { f = full; }
                ticks.set(key, f);
            }
            return ticks.get(key).format(v);
        },
    };
}

// The last digits of a sum of fractions are the machine's, not the axis's.
const clean = v => +v.toPrecision(14);

/* How many digits behind the point a step has: 0.25 has two, 1e-7 seven. */
function decimalsOf(step) {
    const [mantissa, power] = clean(Math.abs(step)).toExponential().split('e');
    return Math.max(0, (mantissa.split('.')[1] || '').length - Number(power));
}

// Far more than there is ever room for: an axis always ends.
const MOST_TICKS = 200;

function niceStep(span, count) {
    const raw = span / Math.max(1, count);
    const mag = Math.pow(10, Math.floor(Math.log10(raw)));
    const f = raw / mag;
    return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10) * mag;
}

/* Ticks from lo to hi, about `count` of them, widened to whole steps. */
function niceAxis(lo, hi, count, fixed) {
    if (!Number.isFinite(lo) || !Number.isFinite(hi)) { lo = 0; hi = 1; }
    // Far enough from the largest number there is for the distance between the ends to be one.
    lo = Math.max(lo, -8e307);
    hi = Math.min(hi, 8e307);
    if (lo === hi) {
        if (lo === 0) hi = 1;
        else if (lo > 0) lo = fixed.min ?? 0;
        else hi = fixed.max ?? 0;
        if (lo === hi) { lo -= 1; hi += 1; }
    }
    // Closer together than the numbers around them can say: a step the ends can be told apart by.
    const step = Math.max(niceStep(Math.abs(hi - lo), count), Math.max(Math.abs(lo), Math.abs(hi)) * 1e-14, 1e-300);
    const a = fixed.min ?? clean(Math.floor(lo / step + 1e-9) * step);
    const top = fixed.max ?? clean(Math.ceil(hi / step - 1e-9) * step);
    const b = top > a ? top : a + step;
    // Counted, not added up: a step lost in the rounding would never reach the end.
    const first = Math.ceil(a / step - 1e-9);
    const last = Math.min(first + MOST_TICKS, Math.floor(b / step + 1e-6));
    const ticks = [];
    for (let k = first; k <= last; k++) ticks.push(clean(k * step));
    return { lo: a, hi: b, step, ticks };
}

function attrNumber(el, name) {
    const raw = el.getAttribute(name);
    return raw === null || raw === 'auto' ? null : plainNumber(raw);
}

/* Where a bar and an area stand: zero, or the end of the axis nearest to it. */
const baseline = (lo, hi) => Math.max(lo, Math.min(0, hi));

/* A linear scale from data to pixels. */
function linear(lo, hi, from, to) {
    const span = hi - lo || 1;
    const f = v => from + ((v - lo) / span) * (to - from);
    f.lo = lo; f.hi = hi; f.from = from; f.to = to;
    return f;
}
