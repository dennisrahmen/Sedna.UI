/* ═══════════════════════════════════════════════════════════════════════════
   GENERATED FILE — DO NOT EDIT.

   Built by build/bundle-js.sh from src/Sedna.UI/chart-parts/. Edit the part
   that owns the behaviour and re-run that script; a guard test fails the build
   if this file and the parts disagree. Adding a part needs no change here —
   the directory is the source of truth.

   Contents, in load order:
     10-model.js
     20-scale.js
     21-time.js
     30-svg.js
     40-axes.js
     41-marks.js
     42-limits.js
     43-flow.js
     50-active.js
     51-tip.js
     52-keyboard.js
     60-chart.js
     99-exports.js
   ═══════════════════════════════════════════════════════════════════════════ */

/* ── 10-model.js ──────────────────────────────────────────────── */
/* ── The model: the app's table, or its JSON, read into one shape ────────────────
   A chart's data is the app's markup. The table is the data and the text alternative
   at once — visually hidden, read by a screen reader, readable with scripting off:

     <table class="chart-data" data-chart-data>
       <thead><tr><th>Month</th><th data-tone="1">2026</th><th data-tone="6">2025</th></tr></thead>
       <tbody>
         <tr><th>Jan</th><td>1 240</td><td data-value="1100">1,100</td></tr>
       </tbody>
     </table>

   The header row names the series, one column each, after the first; each body row is
   one category — its `<th>` the label, each cell a value. A cell's number is its
   `data-value`, else its text read as a plain number (`1240`, `-3.5`; spaces dropped).
   Its text is what the tooltip and the announcement say, so it is written the way the
   app writes a number. An empty cell, or one that is no number, is a gap.

   For a long series the app writes JSON instead, in `data-chart-json` on the chart's
   element — an attribute, so a Blazor component binds it and a render redraws — or
   hands the handle `set(data)`:

     data-chart-json='{ "categories": ["Jan", "Feb"],
       "series": [{ "name": "2026", "tone": "1", "values": [1240, 1310] }] }'

   Every shape lands here as { categories: [{ label, x, at, total, tone }], series: [{ name, tone,
   shape, line, values: [{ v, text }] }], limits: [{ name, v, text, tone }] }. `at` is the
   category as it was written, which a time axis reads (21-time.js); the limits are 42-limits.js's, and
   `total` is a waterfall's (43-flow.js).
   ─────────────────────────────────────────────────────────────────────────── */
const TYPES = ['line', 'area', 'column', 'bar', 'pie', 'donut', 'scatter', 'waterfall', 'funnel'];
const TONES = new Set(['1', '2', '3', '4', '5', '6', 'go', 'warn', 'danger', 'info', 'muted', 'brand', 'secret']);

/* A marker shape per series, so a series is told apart by its shape as well as its
   colour — the second channel the closest series colours need. In this order, so a
   legend swatch can name the same shape: `.chart-swatch--square` is series two's. */
const SHAPES = ['circle', 'square', 'diamond', 'triangle', 'triangle-down', 'cross'];

/* Past six the tones start again, so the shape moves on by one and the line is broken: series
   seven is series one's colour with series two's marker on a dashed line. Every combination of
   the three is one series only, up to eighteen — and nobody reads a chart that far. */
const LINES = ['solid', 'dashed', 'dotted'];
const MANY = 12;

const warned = new Set();
function warnOnce(key, message) {
    if (warned.has(key)) return;
    warned.add(key);
    console.warn('Sedna.UI chart: ' + message);
}

function text(value) {
    if (value === undefined || value === null) return '';
    return String(value).trim();
}

function toneOf(value, fallback) {
    const s = text(value);
    if (!s) return fallback;
    if (TONES.has(s)) return s;
    warnOnce('tone:' + s, `"${s}" is not a series tone. Use 1–6, go, warn, danger, info, muted, brand or secret.`);
    return fallback;
}

function shapeOf(value, index) {
    const s = text(value);
    if (s && SHAPES.includes(s)) return s;
    if (s) warnOnce('shape:' + s, `"${s}" is not a marker shape. Use ${SHAPES.join(', ')}.`);
    return SHAPES[(index + Math.floor(index / SHAPES.length)) % SHAPES.length];
}

function lineOf(value, index) {
    const s = text(value);
    if (LINES.includes(s)) return s;
    if (s) warnOnce('line:' + s, `"${s}" is not a line. Use ${LINES.join(', ')}.`);
    return LINES[Math.floor(index / SHAPES.length) % LINES.length];
}

/* A series that names no tone takes the run, 1 to 6, over and over. */
const toneAt = index => String((index % 6) + 1);

/* A plain number from a cell or an attribute: digits, one point, a sign. Spaces of any
   width are dropped, so `1 240` reads; a comma is not guessed at, because it is a
   decimal point in half the world — such a cell carries `data-value`. */
function plainNumber(value) {
    if (typeof value === 'number') return Number.isFinite(value) ? value : null;
    const s = text(value).replace(/[\s  ]/g, '').replace(/^−/, '-');
    if (!s || !/^[-+]?(\d+\.?\d*|\.\d+)(e[-+]?\d+)?$/i.test(s)) return null;
    const n = Number(s);
    return Number.isFinite(n) ? n : null;
}

function cellNumber(cell) {
    return plainNumber(cell.hasAttribute('data-value') ? cell.getAttribute('data-value') : cell.textContent);
}

/* A category's time as the app wrote it: the cell's value, a `<time>`'s, or the cell's text. */
function cellTime(cell) {
    const time = cell.querySelector('time[datetime]');
    return cell.getAttribute('data-value') ?? (time ? time.getAttribute('datetime') : text(cell.textContent));
}

const nothing = () => ({ categories: [], series: [], limits: [] });

function fromTable(table) {
    const head = table.tHead && table.tHead.rows.length ? table.tHead.rows[0] : table.rows[0];
    if (!head) return nothing();
    const series = Array.from(head.cells).slice(1).map((th, i) => ({
        name: text(th.textContent),
        tone: toneOf(th.getAttribute('data-tone'), toneAt(i)),
        shape: shapeOf(th.getAttribute('data-shape'), i),
        line: lineOf(th.getAttribute('data-line'), i),
        values: [],
    }));
    const rows = [];
    for (const body of Array.from(table.tBodies)) rows.push(...Array.from(body.rows));
    const categories = [];
    for (const row of rows) {
        if (row === head || !row.cells.length) continue;
        const cells = Array.from(row.cells);
        categories.push({
            label: text(cells[0].textContent),
            x: cellNumber(cells[0]),
            at: cellTime(cells[0]),
            total: row.hasAttribute('data-chart-total'),
            tone: row.hasAttribute('data-tone') ? toneOf(row.getAttribute('data-tone'), null) : null,
        });
        series.forEach((s, i) => {
            const cell = cells[i + 1];
            s.values.push(cell ? { v: cellNumber(cell), text: text(cell.textContent) } : { v: null, text: '' });
        });
    }
    const limits = [];
    for (const row of table.tFoot ? Array.from(table.tFoot.rows) : []) {
        if (!row.hasAttribute('data-chart-limit') || row.cells.length < 2) continue;
        const v = cellNumber(row.cells[1]);
        if (v !== null) limits.push({ name: text(row.cells[0].textContent), v, text: text(row.cells[1].textContent), tone: toneOf(row.getAttribute('data-tone'), 'muted') });
    }
    return { categories, series, limits };
}

/* The JSON shape, and what `set(data)` takes. A category is a label or { label, x,
   tone }; a value is a number, null, or { value, text }. */
function fromObject(data, format) {
    if (!data || typeof data !== 'object') return nothing();
    const categories = (Array.isArray(data.categories) ? data.categories : []).map(c =>
        c !== null && typeof c === 'object'
            ? { label: text(c.label), x: plainNumber(c.x ?? c.label), at: c.x ?? c.label, bare: !text(c.label), total: c.total === true, tone: c.tone ? toneOf(c.tone, null) : null }
            : { label: text(c), x: plainNumber(c), at: c, bare: true, tone: null });
    const series = (Array.isArray(data.series) ? data.series : []).map((s, i) => ({
        name: text(s && s.name),
        tone: toneOf(s && s.tone, toneAt(i)),
        shape: shapeOf(s && s.shape, i),
        line: lineOf(s && s.line, i),
        values: categories.map((_, j) => {
            const raw = s && Array.isArray(s.values) ? s.values[j] : null;
            const v = raw !== null && typeof raw === 'object' ? plainNumber(raw.value) : plainNumber(raw);
            const said = raw !== null && typeof raw === 'object' && raw.text !== undefined ? text(raw.text) : '';
            return { v, text: said || (v === null ? '' : format.value(v)) };
        }),
    }));
    const limits = (Array.isArray(data.limits) ? data.limits : []).map(l => ({
        name: text(l && l.name), v: plainNumber(l && l.value), tone: toneOf(l && l.tone, 'muted'), text: text(l && l.text),
    })).filter(l => l.v !== null);
    for (const l of limits) if (!l.text) l.text = format.value(l.v);
    return { categories, series, limits };
}

function readJson(raw) {
    try {
        return JSON.parse(raw || 'null');
    } catch (e) {
        warnOnce('json', 'data-chart-json is not valid JSON.');
        return null;
    }
}

/* Where a chart's data is: an app's call, else its JSON, else its table. */
function readData(c) {
    const data = dataOf(c);
    if (data.series.length > MANY) {
        warnOnce('many', `${data.series.length} series are more than a reader can tell apart. Show the few that matter and add the rest up as one.`);
    }
    return data;
}

function dataOf(c) {
    if (c.given) return fromObject(c.given, c.format);
    if (c.el.hasAttribute('data-chart-json')) return fromObject(readJson(c.el.getAttribute('data-chart-json')), c.format);
    const table = c.el.querySelector('table[data-chart-data]');
    return table ? fromTable(table) : nothing();
}

function typeOf(el) {
    const t = text(el.getAttribute('data-chart')) || 'line';
    if (TYPES.includes(t)) return t;
    warnOnce('type:' + t, `"${t}" is not a chart type. Use ${TYPES.join(', ')}.`);
    return 'line';
}

/* ── 20-scale.js ──────────────────────────────────────────────── */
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

/* ── 21-time.js ──────────────────────────────────────────────── */
/* ── Time ─────────────────────────────────────────────────────────────────────
   `data-chart-time` on a line, an area or a scatter places each category by its time instead
   of one after another: readings that came at uneven times stand as far apart as they were.

     <div class="chart" data-chart="line" data-chart-time …>
       … <th scope="row"><time datetime="2026-03-02T09:10">2 March, 09:10</time></th> …

   A category's time is its cell's `data-value`, else the `datetime` of a `<time>` in it, else
   its text; in JSON its `x`, else its label. ISO 8601: a day, or a day and a time. A category
   that JSON gives as a time alone is named in the page's language.

   A time with no offset is drawn as it is written. One with an offset, or `Z`, is a moment, and
   the axis shows it on the clock of the zone the attribute names — `data-chart-time="Europe/Berlin"`
   — or else on the reader's own. Moments are what is placed, so the hour a clock is put back is
   an hour wide.

   The axis is labelled at whole seconds, minutes, hours, days, weeks, months or years, the finest
   of them there is room for. Among hours a midnight says its day, and among months a January its year.
   ─────────────────────────────────────────────────────────────────────────── */
const SECOND = 1000, MINUTE = 60 * SECOND, HOUR = 60 * MINUTE, DAY = 24 * HOUR;

const TIME_STEPS = [
    ...[1, 5, 15, 30].map(n => ({ every: n * SECOND, words: 'second' })),
    ...[1, 5, 15, 30].map(n => ({ every: n * MINUTE, words: 'time' })),
    ...[1, 3, 6, 12].map(n => ({ every: n * HOUR, words: 'time' })),
    { every: DAY, words: 'day' }, { every: 2 * DAY, words: 'day' },
    { every: 7 * DAY, from: 4 * DAY, words: 'day' },    // 5 January 1970 was a Monday
    ...[1, 3, 6].map(n => ({ months: n, words: 'month' })),
    ...[1, 2, 5, 10, 20, 50, 100, 500, 1000].map(n => ({ months: 12 * n, words: 'year' })),
];

const WORDS = {
    second: { hour: '2-digit', minute: '2-digit', second: '2-digit' },
    time: { hour: '2-digit', minute: '2-digit' },
    day: { day: 'numeric', month: 'short' },
    month: { month: 'short' },
    year: { year: 'numeric' },
};

const ISO = /^(\d{4})-(\d\d)(?:-(\d\d)(?:[T ](\d\d):(\d\d)(?::(\d\d)(?:[.,](\d+))?)?\s*(Z|[+-]\d\d(?::?\d\d)?)?)?)?$/i;

/* A time as it was written: its reading on a clock, and the offset it named, if it did. */
function readTime(raw) {
    if (typeof raw === 'number') return Number.isFinite(raw) ? { clock: raw, offset: 0 } : null;
    const m = ISO.exec(text(raw));
    if (!m) return null;
    const clock = Date.UTC(+m[1], m[2] - 1, +(m[3] || 1), +(m[4] || 0), +(m[5] || 0), +(m[6] || 0), +((m[7] || '') + '000').slice(0, 3));
    // The thirtieth of February is no day.
    if (new Date(clock).getUTCMonth() !== m[2] - 1) return null;
    let offset = null;
    if (m[8]) {
        const z = m[8].toUpperCase();
        const digits = z.replace(/\D/g, '').padEnd(4, '0');
        offset = z === 'Z' ? 0 : (z[0] === '-' ? -1 : 1) * (digits.slice(0, 2) * HOUR + digits.slice(2) * MINUTE);
    }
    return { clock, offset, timed: !!m[4] };
}

/* A zone's clock: how far it is ahead of UTC at a moment, and the moment it reads a given time. */
function clockOf(zone) {
    if (zone === 'UTC') return { ahead: () => 0, moment: clock => clock };
    const f = new Intl.DateTimeFormat('en-US', {
        timeZone: zone, hourCycle: 'h23', year: 'numeric', month: 'numeric', day: 'numeric', hour: 'numeric', minute: 'numeric', second: 'numeric',
    });
    const ahead = at => {
        const parts = f.formatToParts(at);
        const read = type => +parts.find(p => p.type === type).value;
        return Date.UTC(read('year'), read('month') - 1, read('day'), read('hour'), read('minute'), read('second')) - Math.floor(at / SECOND) * SECOND;
    };
    // Asked twice: the first answer may be the other side of a change of the clocks.
    return { ahead, moment: clock => clock - ahead(clock - ahead(clock)) };
}

/* Whether the chart has a time axis, and the clock it is read on. Sets every category's `x`. */
function readTimes(c) {
    c.time = null;
    if (!c.el.hasAttribute('data-chart-time')) return;
    if (!['line', 'area', 'scatter'].includes(c.type)) {
        warnOnce('time-type', `data-chart-time is for a line, an area or a scatter; a ${c.type} keeps its categories in a row.`);
        return;
    }
    const read = c.data.categories.map(cat => readTime(cat.at));
    let zone = text(c.el.getAttribute('data-chart-time')), clock = null;
    if (zone === 'true') zone = '';
    if (!zone) zone = read.some(t => t && t.offset !== null) ? undefined : 'UTC';
    try { clock = clockOf(zone); }
    catch (e) {
        warnOnce('zone:' + zone, `"${zone}" is not a time zone. Use a name such as Europe/Berlin.`);
        clock = clockOf(undefined);
    }
    const lang = c.format.lang, made = new Map();
    // Written from the clock's own reading, so the formatter has nothing to shift.
    const say = (at, options) => {
        const key = JSON.stringify(options);
        if (!made.has(key)) made.set(key, new Intl.DateTimeFormat(lang, Object.assign({ timeZone: 'UTC' }, options)));
        return made.get(key).format(at);
    };
    c.time = { clock, say };

    const timed = read.some(t => t && t.timed !== false);
    let last = -Infinity, ordered = true;
    c.data.categories.forEach((cat, j) => {
        const t = read[j];
        cat.x = !t ? null : t.offset === null ? clock.moment(t.clock) : t.clock - t.offset;
        if (!t) { warnOnce('time:' + cat.at, `"${cat.at}" is not a time. Write ISO 8601, such as 2026-03-02T09:10.`); return; }
        if (cat.x < last) ordered = false;
        last = cat.x;
        if (cat.bare) cat.label = say(cat.x + clock.ahead(cat.x), timed ? { dateStyle: 'medium', timeStyle: 'short' } : { dateStyle: 'medium' });
    });
    if (!ordered && c.type !== 'scatter') warnOnce('time-order', 'the rows of a chart with a time axis are not in the order of their times, so its line runs back on itself.');
}

/* The labelled moments of one step between two others. */
function timesBetween(time, step, lo, hi) {
    const { ahead, moment } = time.clock;
    const from = lo + ahead(lo), out = [];
    let clock, k;
    const at = i => {
        if (!step.months) return i * step.every + (step.from || 0);
        const d = new Date(0);
        d.setUTCFullYear(Math.floor(i * step.months / 12), (i * step.months) % 12, 1);
        return d.getTime();
    };
    if (step.months) {
        const d = new Date(from);
        k = Math.floor((d.getUTCFullYear() * 12 + d.getUTCMonth()) / step.months);
    } else k = Math.floor((from - (step.from || 0)) / step.every);
    for (let n = 0; n <= MOST_TICKS; k++, n++) {
        clock = at(k);
        const t = moment(clock);
        if (t > hi) break;
        // An hour the clock skips reads as the one after it.
        if (t < lo || (out.length && t <= out[out.length - 1].t)) continue;
        out.push({ t, clock });
    }
    return out;
}

/* The finest step whose labels stand clear of each other, each kept inside the drawing. Where the
   next coarser one has none, as three hours have no midnight, every second or third is left. */
function timeAxis(c, scale, lo, hi) {
    const m = c.measure, w = c.size.w;
    const words = (step, clock) => {
        if ((step.words === 'second' || step.words === 'time') && clock % DAY === 0) return c.time.say(clock, WORDS.day);
        if (step.words === 'month' && new Date(clock).getUTCMonth() === 0) return c.time.say(clock, WORDS.year);
        return c.time.say(clock, WORDS[step.words]);
    };
    const place = (step, moments) => moments.map(({ t, clock }) => {
        const said = words(step, clock), half = m.width(said) / 2;
        return { t, said, half, at: Math.max(half, Math.min(w - half, scale(t))) };
    });
    const clear = some => some.every((p, i) => !i || Math.abs(p.at - some[i - 1].at) - p.half - some[i - 1].half >= 12);
    let placed = [];
    for (const step of TIME_STEPS) {
        if ((hi - lo) / (step.every || step.months * 28 * DAY) > MOST_TICKS) continue;
        const next = place(step, timesBetween(c.time, step, lo, hi));
        if (!next.length) break;
        placed = next;
        if (clear(placed)) break;
    }
    // Less than a second in all.
    if (!placed.length) placed = place(TIME_STEPS[0], [{ t: lo, clock: lo + c.time.clock.ahead(lo) }]);
    for (let every = 2, all = placed; !clear(placed); every++) placed = all.filter((_, i) => i % every === 0);
    return { scale, axis: { ticks: placed.map(p => p.t) }, text: placed.map(p => p.said), at: placed.map(p => p.at) };
}

/* ── 30-svg.js ──────────────────────────────────────────────── */
/* ── Drawing in SVG ───────────────────────────────────────────────────────────
   The chart is SVG elements in the page, so its colour is CSS: every mark carries
   the `.series-*` class of its tone, and `54-chart.css` paints it `currentColor`.
   The browser resolves the token through every layer of the theme — the variant,
   colour vision, contrast, forced colours, the app's brand — exactly as it does for a
   legend swatch wearing the same class, and repaints it the moment any of them
   changes. The class is the probe; nothing here reads or names a colour.

   Every element is made with `createElementNS` and every word goes in as
   `textContent` — a category label and a tick are data, never markup.
   ─────────────────────────────────────────────────────────────────────────── */
const SVG_NS = 'http://www.w3.org/2000/svg';

function node(tag, attrs, parent) {
    const e = document.createElementNS(SVG_NS, tag);
    if (attrs) for (const k in attrs) if (attrs[k] !== null && attrs[k] !== undefined) e.setAttribute(k, attrs[k]);
    if (parent) parent.appendChild(e);
    return e;
}

function label(parent, x, y, words, cls, anchor, baseline) {
    const t = node('text', { x: round(x), y: round(y), class: cls, 'text-anchor': anchor || 'middle', 'dominant-baseline': baseline || 'auto' }, parent);
    t.textContent = words;
    return t;
}

const round = v => Math.round(v * 10) / 10;

function toneClass(tone) {
    return 'series-' + (tone || '1');
}

/* ── Patterns ──
   A filled mark says its series by colour alone. With patterns it says it by a hatch as well:
   one for each tone, cut out of the mark in the colour of the ground, so the mark keeps its
   colour and its edge. On with `data-chart-patterns`, and by itself for a reader who asked for
   more contrast or whose browser paints in the system's colours; `data-chart-patterns="none"`
   keeps it off. The legend's swatches follow through `data-chart-patterned` on the frame, by
   the same tones (54-chart.css). */
const PATTERNS = {
    1: null, brand: null, go: 'M0 8 L8 0 M-2 2 L2 -2 M6 10 L10 6', muted: 'M4 0 V8',
    2: 'M0 8 L8 0 M-2 2 L2 -2 M6 10 L10 6', 3: 'M2 2 h0.01 M6 6 h0.01', 4: 'M0 4 H8',
    5: 'M0 8 L8 0 M0 0 L8 8', 6: 'M4 0 V8',
    warn: 'M2 2 h0.01 M6 6 h0.01', danger: 'M0 8 L8 0 M0 0 L8 8', info: 'M0 4 H8', secret: 'M0 0 L8 8 M-2 6 L2 10 M6 -2 L10 2',
};
let patternIds = 0;

function patterned(c) {
    const asked = c.el.getAttribute('data-chart-patterns');
    if (asked !== null) return asked !== 'none';
    const contrast = document.documentElement.getAttribute('data-contrast');
    return matchMedia('(forced-colors: active)').matches || contrast === 'more'
        || (contrast === null && matchMedia('(prefers-contrast: more)').matches);
}

/* Paints a filled mark in its tone's pattern, declared the first time the drawing needs it. */
function fillIn(c, mark, tone) {
    const d = c.patterns && PATTERNS[tone || '1'];
    if (!d) return mark;
    let id = c.patterns.get(tone);
    if (!id) {
        id = 'sedna-chart-pattern-' + (++patternIds);
        c.patterns.set(tone, id);
        const defs = c.svg.querySelector('defs') || node('defs', null, c.svg);
        const p = node('pattern', { id, width: 8, height: 8, patternUnits: 'userSpaceOnUse' }, defs);
        node('rect', { width: 8, height: 8, class: 'chart-mark ' + toneClass(tone) }, p);
        node('path', { d, class: 'chart-pattern' }, p);
    }
    // Which drawing to fill with; the stylesheet does the painting (54-chart.css).
    mark.style.setProperty('--chart-fill', `url(#${id})`);
    return mark;
}

/* A series' marker, centred on (x, y), about `r` across its middle. */
function markerPath(shape, x, y, r) {
    const p = (...pts) => 'M' + pts.map(([px, py]) => `${round(px)} ${round(py)}`).join(' L') + ' Z';
    switch (shape) {
        case 'square': {
            const s = r * 0.88;
            return p([x - s, y - s], [x + s, y - s], [x + s, y + s], [x - s, y + s]);
        }
        case 'diamond': {
            const s = r * 1.25;
            return p([x, y - s], [x + s, y], [x, y + s], [x - s, y]);
        }
        case 'triangle':
            return p([x, y - r * 1.2], [x + r * 1.15, y + r * 0.8], [x - r * 1.15, y + r * 0.8]);
        case 'triangle-down':
            return p([x, y + r * 1.2], [x + r * 1.15, y - r * 0.8], [x - r * 1.15, y - r * 0.8]);
        case 'cross': {
            const a = r * 1.1, w = r * 0.42;
            return p([x - w, y - a], [x + w, y - a], [x + w, y - w], [x + a, y - w], [x + a, y + w], [x + w, y + w],
                [x + w, y + a], [x - w, y + a], [x - w, y + w], [x - a, y + w], [x - a, y - w], [x - w, y - w]);
        }
        default: {
            // A circle as a path, so every marker is one kind of element.
            return `M${round(x - r)} ${round(y)} a${round(r)} ${round(r)} 0 1 0 ${round(2 * r)} 0 a${round(r)} ${round(r)} 0 1 0 ${round(-2 * r)} 0 Z`;
        }
    }
}

/* Text widths, measured in the chart's own font without putting anything on screen. */
let measurer = null;
function measure(svg) {
    if (!measurer) measurer = document.createElement('canvas').getContext('2d');
    const style = getComputedStyle(svg);
    measurer.font = `${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
    const size = parseFloat(style.fontSize) || 12;
    // Digits are drawn at one width (54-chart.css); the measure is taken with the widest of them.
    return { size, width: words => measurer.measureText(String(words).replace(/\d/g, '0')).width };
}

/* A label longer than `room` is cut, and ends in an ellipsis; the whole of it is in
   the table, the tooltip and the announcement. */
function fit(words, room, width) {
    if (width(words) <= room) return words;
    let lo = 0, hi = words.length;
    while (lo < hi) {
        const mid = (lo + hi + 1) >> 1;
        if (width(words.slice(0, mid) + '…') <= room) lo = mid; else hi = mid - 1;
    }
    return lo > 0 ? words.slice(0, lo).trimEnd() + '…' : '';
}

/* ── 40-axes.js ──────────────────────────────────────────────── */
/* ── Axes ─────────────────────────────────────────────────────────────────────
   Every chart but a pie sits on two axes: one of categories (or, for a scatter, of
   numbers) and one of values. A column, a line and an area run their categories
   across, a bar runs them down. The value axis's numbers sit at the start of the
   line, its gridlines run across the plot, and zero gets a stronger line of its own.

   Right to left, the categories run from the right and the value axis's numbers sit on
   the right — the first category is where a reader of that language starts. A bar
   grows from the right. The value axis itself still rises upwards: up is more in every
   script.

   Each axis may carry a name, `data-chart-y-label` and `data-chart-x-label`: the upright one's
   above its numbers, the other's under its labels at the far end. Neither is turned on its side.

   Labels are thinned to every second, third… when they would collide, and cut with an
   ellipsis when a single one has no room; every one is whole in the table.
   ─────────────────────────────────────────────────────────────────────────── */

/* Visible series, with their index in the data, in order. */
function shownSeries(c) {
    const out = [];
    c.data.series.forEach((s, i) => { if (!c.hidden.has(s.name)) out.push({ s, i }); });
    return out;
}

/* The lowest and highest the value axis has to show. */
function valueExtent(c, shown, stacked) {
    let lo = Infinity, hi = -Infinity;
    const n = c.data.categories.length;
    if (c.steps) {
        for (const step of c.steps) if (step) {
            lo = Math.min(lo, step.from, step.to);
            hi = Math.max(hi, step.from, step.to);
        }
    } else if (stacked) {
        for (let j = 0; j < n; j++) {
            let up = 0, down = 0;
            for (const { s } of shown) {
                const v = s.values[j] && s.values[j].v;
                if (v === null || v === undefined) continue;
                if (v >= 0) up += v; else down += v;
            }
            lo = Math.min(lo, down);
            hi = Math.max(hi, up);
        }
    } else {
        for (const { s } of shown) for (const p of s.values) {
            if (p.v === null) continue;
            lo = Math.min(lo, p.v);
            hi = Math.max(hi, p.v);
        }
    }
    if (lo === Infinity) { lo = 0; hi = 0; }
    return { lo, hi };
}

/* Where everything goes: the plot's rectangle, the value scale and the category
   positions, worked out from the room there is and the width of the labels. */
function layoutCartesian(c, shown, stacked) {
    const { w, h } = c.size;
    const m = c.measure;
    const fs = m.size;
    const across = c.type !== 'bar';
    const scatter = c.type === 'scatter';
    const cats = c.data.categories;
    const n = cats.length;

    const fixed = { min: attrNumber(c.el, 'data-chart-min'), max: attrNumber(c.el, 'data-chart-max') };
    const auto = c.el.getAttribute('data-chart-min') === 'auto' && (c.type === 'line' || scatter);
    let { lo, hi } = valueExtent(c, shown, stacked);
    for (const { v } of c.data.limits) { lo = Math.min(lo, v); hi = Math.max(hi, v); }
    if (!auto && fixed.min === null) { lo = Math.min(lo, 0); hi = Math.max(hi, 0); }
    if (fixed.min !== null) lo = Math.min(fixed.min, hi);
    if (fixed.max !== null) hi = Math.max(fixed.max, lo);

    const pad = 8;
    const names = { x: text(c.el.getAttribute('data-chart-x-label')), y: text(c.el.getAttribute('data-chart-y-label')) };
    const named = { x: names.x ? fs + 6 : 0, y: names.y ? fs + 10 : 0 };
    const top = Math.ceil(fs * 0.6) + 2 + named.y;
    const catWidths = cats.map(cat => m.width(cat.label));
    const widest = catWidths.length ? Math.max(...catWidths) : 0;

    let plot, values, catAt, band, xAxis = null, over = null;
    const inside = axis => c.data.limits.filter(l => l.v >= axis.lo && l.v <= axis.hi);
    if (across) {
        const bottom = fs + 12 + named.x;
        const plotH = Math.max(10, h - top - bottom);
        const axis = niceAxis(lo, hi, Math.max(2, Math.floor(plotH / (fs * 3.2))), fixed);
        const tickText = c.format.ticksOf(axis);
        const gutter = Math.ceil(Math.max(0, ...tickText.map(m.width))) + 10;
        const startPad = gutter;
        let endPad = pad, xAxisTicks, xAxisText;
        if (scatter && !c.time) {
            // The last number is centred on the plot's end, so half of it needs room past it.
            const xs = cats.map(cat => cat.x).filter(x => x !== null);
            xAxisTicks = niceAxis(xs.length ? Math.min(...xs) : 0, xs.length ? Math.max(...xs) : 1,
                Math.max(2, Math.floor((w - startPad - pad) / 90)), {});
            xAxisText = c.format.ticksOf(xAxisTicks);
            endPad = Math.max(pad, Math.ceil(m.width(xAxisText[xAxisText.length - 1] ?? '') / 2) + 2);
        } else if (!c.time && (c.type === 'line' || c.type === 'area')) {
            endPad = Math.max(pad, Math.ceil(Math.min(widest, 120) / 2));
        }

        const x0 = c.rtl ? endPad : startPad;
        const x1 = w - (c.rtl ? startPad : endPad);
        plot = { x0, x1, y0: top, y1: top + plotH };
        values = linear(axis.lo, axis.hi, plot.y1, plot.y0);
        values.axis = axis;
        values.text = tickText;
        const span = x1 - x0;
        if (c.time) {
            const xs = cats.map(cat => cat.x).filter(x => x !== null);
            let first = xs.length ? xs.reduce((a, b) => Math.min(a, b)) : 0, last = xs.length ? xs.reduce((a, b) => Math.max(a, b)) : 0;
            // One moment stands in the middle of its day.
            if (first === last) { first -= DAY / 2; last += DAY / 2; }
            const sx = c.rtl ? linear(first, last, x1 - pad, x0 + pad) : linear(first, last, x0 + pad, x1 - pad);
            xAxis = timeAxis(c, sx, first, last);
            catAt = j => (cats[j].x === null ? null : sx(cats[j].x));
            // The times are as far apart as they are, so the nearest one is the one meant.
            band = span;
        } else if (scatter) {
            const sx = c.rtl ? linear(xAxisTicks.lo, xAxisTicks.hi, x1, x0) : linear(xAxisTicks.lo, xAxisTicks.hi, x0, x1);
            xAxis = { scale: sx, axis: xAxisTicks, text: xAxisText };
            catAt = j => (cats[j].x === null ? null : sx(cats[j].x));
            band = 0;
        } else if (c.type === 'column' || c.steps) {
            band = span / Math.max(1, n);
            catAt = j => (c.rtl ? x1 - (j + 0.5) * band : x0 + (j + 0.5) * band);
        } else {
            band = span / Math.max(1, n);
            const inset = n > 1 ? Math.min(band / 2, Math.max(pad, Math.min(widest, 120) / 2)) : span / 2;
            const step = n > 1 ? (span - 2 * inset) / (n - 1) : 0;
            catAt = j => (c.rtl ? x1 - inset - j * step : x0 + inset + j * step);
        }
    } else {
        const bottom = fs + 12 + named.x;
        let labelRoom = Math.min(Math.ceil(widest), Math.floor(w * 0.35)) + 10;
        const x0 = c.rtl ? pad : labelRoom;
        const x1 = w - (c.rtl ? labelRoom : pad);
        // The number at either end needs half its width inside the box.
        const axisGuess = niceAxis(lo, hi, Math.max(2, Math.floor((x1 - x0) / 80)), fixed);
        const tickText = c.format.ticksOf(axisGuess);
        const half = Math.ceil(Math.max(0, ...tickText.map(m.width)) / 2);
        const more = Math.max(0, half - labelRoom);
        labelRoom += more;
        plot = { x0: c.rtl ? x0 + half : x0 + more, x1: c.rtl ? x1 - more : x1 - half, y0: pad + named.y, y1: h - bottom };
        values = c.rtl ? linear(axisGuess.lo, axisGuess.hi, plot.x1, plot.x0) : linear(axisGuess.lo, axisGuess.hi, plot.x0, plot.x1);
        values.axis = axisGuess;
        values.text = tickText;
        values.labelRoom = labelRoom;
        over = placeOver(c, values, inside(axisGuess));
        plot.y0 += over.length ? (1 + Math.max(...over.map(o => o.row))) * (fs + 4) : 0;
        band = (plot.y1 - plot.y0) / Math.max(1, n);
        catAt = j => plot.y0 + (j + 0.5) * band;
    }
    return { plot, values, catAt, band, across, xAxis, catWidths, names, over, limits: inside(values.axis) };
}

/* A line of centred labels, each { at, words }: every one is whole inside the drawing, and where two would
   touch, only every second, third… is left, counted from the one at `from`. */
function lineUp(c, all, from = 0) {
    const placed = all.map(({ at, words }) => {
        const half = c.measure.width(words) / 2;
        return { words, half, at: Math.max(half, Math.min(c.size.w - half, at)) };
    });
    for (let every = 1; ; every++) {
        const some = placed.filter((_, i) => i % every === from % every);
        if (every >= placed.length || some.every((p, i) => !i || Math.abs(p.at - some[i - 1].at) - p.half - some[i - 1].half >= 4)) return some;
    }
}

function drawAxes(c, g, L) {
    const { plot, values, across, xAxis } = L;
    const m = c.measure;
    const fs = m.size;
    const grid = node('g', { class: 'chart-grid' }, g);
    const ticks = node('g', { class: 'chart-ticks' }, g);
    const axisLine = (x1, y1, x2, y2) => node('line', { x1: round(x1), y1: round(y1), x2: round(x2), y2: round(y2), class: 'chart-axis' }, g);

    values.axis.ticks.forEach((t, k) => {
        const p = round(values(t));
        if (across) {
            node('line', { x1: plot.x0, x2: plot.x1, y1: p, y2: p }, grid);
            label(ticks, c.rtl ? plot.x1 + 8 : plot.x0 - 8, p, values.text[k], 'chart-tick', c.rtl ? 'start' : 'end', 'central');
        } else {
            node('line', { x1: p, x2: p, y1: plot.y0, y2: plot.y1 }, grid);
        }
    });
    const under = (labels, cls) => { for (const p of labels) label(ticks, round(p.at), plot.y1 + fs + 4, p.words, cls, 'middle'); };
    // Zero keeps its number whichever are left out.
    if (!across) under(lineUp(c, values.axis.ticks.map((t, k) => ({ at: values(t), words: values.text[k] })), Math.max(0, values.axis.ticks.indexOf(0))), 'chart-tick');

    // Zero, where the values cross it; else the axis the values stand on.
    const zero = values.axis.lo <= 0 && values.axis.hi >= 0 ? 0 : values.axis.lo;
    const z = values(zero);
    if (across) axisLine(plot.x0, z, plot.x1, z);
    else axisLine(z, plot.y0, z, plot.y1);

    const edge = c.rtl ? { start: c.size.w, end: plot.x0, anchor: 'end', far: 'start' } : { start: 0, end: plot.x1, anchor: 'start', far: 'end' };
    if (L.names.y) label(ticks, edge.start, fs, fit(L.names.y, c.size.w, m.width), 'chart-axis-name', edge.anchor);
    if (L.names.x) label(ticks, edge.end, plot.y1 + 2 * fs + 10, fit(L.names.x, plot.x1 - plot.x0, m.width), 'chart-axis-name', edge.far);

    if (xAxis) {
        xAxis.axis.ticks.forEach((t, k) => {
            const p = round(xAxis.scale(t));
            node('line', { x1: p, x2: p, y1: plot.y0, y2: plot.y1 }, grid);
        });
        under(lineUp(c, xAxis.axis.ticks.map((t, k) => ({ at: xAxis.at ? xAxis.at[k] : xAxis.scale(t), words: xAxis.text[k] }))), 'chart-tick');
        return;
    }

    const cats = c.data.categories;
    const n = cats.length;
    if (!n) return;
    if (across) {
        const spacing = n > 1 ? Math.abs(L.catAt(1) - L.catAt(0)) : plot.x1 - plot.x0;
        const widest = Math.max(...L.catWidths);
        const every = Math.max(1, Math.ceil((widest + 12) / Math.max(0.01, spacing)));
        const room = Math.max(24, every * spacing - 8);
        const some = [];
        for (let j = 0; j < n; j += every) some.push({ at: L.catAt(j), words: fit(cats[j].label, room, m.width) });
        under(lineUp(c, some), 'chart-tick chart-category');
    } else {
        const every = Math.max(1, Math.ceil((fs + 4) / Math.max(0.01, L.band)));
        const room = values.labelRoom - 10;
        for (let j = 0; j < n; j += every) {
            label(ticks, c.rtl ? plot.x1 + 8 : plot.x0 - 8, L.catAt(j), fit(cats[j].label, room, m.width),
                'chart-tick chart-category', c.rtl ? 'start' : 'end', 'central');
        }
    }
}

/* ── 41-marks.js ──────────────────────────────────────────────── */
/* ── Marks ────────────────────────────────────────────────────────────────────
   What each type draws, and the points the reader moves between. Every point is
   recorded in `c.points` — its series, its category, where it is on the plot and the
   box it fills — so the pointer, the keyboard and the tooltip all read one list.

     line      a line per series, with a marker at every value; a gap where a value is missing
     area      a line per series over its filled area; stacked with data-chart-stack
     column    a bar per value, side by side in its category; stacked with data-chart-stack
     bar       the same, lying down: categories run down the side
     scatter   a marker per value, at the category's own number across and the value up
     waterfall, funnel   one series, in 43-flow.js
     pie       one series, a slice per category; donut is the same with a hole

   A single series in a column or a bar chart may colour a category on its own:
   `data-tone` on the row.
   ─────────────────────────────────────────────────────────────────────────── */

/* A marker on every value while there is room for it; past this many in a series,
   only the point the reader is on is marked. */
const MARKERS_UP_TO = 60;

/* With a few categories a bar stops here and the room goes between them: a slab half the plot
   wide says no more than a bar, and reads as an area. */
const WIDEST_BAR = 48;

/* A box with its two corners on one side rounded and the other two square — the outer end of
   a stack: `side` is the edge that carries the radius. */
function roundedEnd(box, side, r) {
    const { x, y, w, h } = box, x1 = x + w, y1 = y + h;
    const f = round;
    switch (side) {
        case 'top':    return `M${f(x)} ${f(y1)}V${f(y + r)}A${f(r)} ${f(r)} 0 0 1 ${f(x + r)} ${f(y)}H${f(x1 - r)}A${f(r)} ${f(r)} 0 0 1 ${f(x1)} ${f(y + r)}V${f(y1)}Z`;
        case 'bottom': return `M${f(x)} ${f(y)}H${f(x1)}V${f(y1 - r)}A${f(r)} ${f(r)} 0 0 1 ${f(x1 - r)} ${f(y1)}H${f(x + r)}A${f(r)} ${f(r)} 0 0 1 ${f(x)} ${f(y1 - r)}Z`;
        case 'right':  return `M${f(x)} ${f(y)}H${f(x1 - r)}A${f(r)} ${f(r)} 0 0 1 ${f(x1)} ${f(y + r)}V${f(y1 - r)}A${f(r)} ${f(r)} 0 0 1 ${f(x1 - r)} ${f(y1)}H${f(x)}Z`;
        default:       return `M${f(x1)} ${f(y)}H${f(x + r)}A${f(r)} ${f(r)} 0 0 0 ${f(x)} ${f(y + r)}V${f(y1 - r)}A${f(r)} ${f(r)} 0 0 0 ${f(x + r)} ${f(y1)}H${f(x1)}Z`;
    }
}

function drawCartesian(c, g) {
    drawMarks(c, g);
    drawLimits(c, g, c.layout);
}

function drawMarks(c, g) {
    const shown = shownSeries(c);
    const stacked = c.el.hasAttribute('data-chart-stack') && (c.type === 'column' || c.type === 'bar' || c.type === 'area');
    const L = layoutCartesian(c, shown, stacked);
    c.layout = L;
    drawAxes(c, g, L);
    const marks = node('g', { class: 'chart-marks' }, g);
    const cats = c.data.categories;
    const n = cats.length;
    const v = L.values;

    if (c.steps) { drawSteps(c, marks, L); return; }
    if (c.type === 'column' || c.type === 'bar') {
        const across = L.across;
        const abreast = stacked ? 1 : Math.max(1, shown.length);
        const width = Math.min(L.band * (abreast < 2 ? 0.62 : 0.78), WIDEST_BAR * abreast);
        const each = width / abreast;
        for (let j = 0; j < n; j++) {
            let up = 0, down = 0;
            // The last series above the baseline and the last below it: the ends of the stack.
            const outer = { up: -1, down: -1 };
            if (stacked) shown.forEach(({ s, i }) => {
                const value = s.values[j] && s.values[j].v;
                if (value > 0) outer.up = i; else if (value < 0) outer.down = i;
            });
            shown.forEach(({ s, i }, k) => {
                const value = s.values[j] && s.values[j].v;
                if (value === null || value === undefined) return;
                let from, to;
                if (stacked) {
                    from = value >= 0 ? up : down;
                    to = from + value;
                    if (value >= 0) up = to; else down = to;
                } else {
                    from = baseline(v.axis.lo, v.axis.hi);
                    to = value;
                }
                const a = v(from), b = v(to);
                const centre = L.catAt(j);
                const offset = stacked ? 0 : (k - (shown.length - 1) / 2) * each * (across && c.rtl ? -1 : 1);
                const mid = centre + offset;
                const gap = each > 6 && !stacked ? 1 : 0;
                const box = across
                    ? { x: mid - each / 2 + gap, y: Math.min(a, b), w: Math.max(1, each - 2 * gap), h: Math.max(0.5, Math.abs(b - a)) }
                    : { x: Math.min(a, b), y: mid - each / 2 + gap, w: Math.max(0.5, Math.abs(b - a)), h: Math.max(1, each - 2 * gap) };
                const tone = shown.length === 1 && cats[j].tone ? cats[j].tone : s.tone;
                // In a stack only the end of the whole stack is rounded: the segments join square, and
                // the baseline end is the stack's own foot. `end` is the side of the box that is the
                // outer end of the stack, or null for a segment that is not the last on its side of the
                // baseline. A bar on its own is rounded at both ends, as it always was.
                const radius = Math.min(2, box.w / 2, box.h / 2);
                const end = !stacked ? 'both' : value === 0 || outer[value > 0 ? 'up' : 'down'] !== i ? null
                    : across ? (b < a ? 'top' : 'bottom') : (b > a ? 'right' : 'left');
                const cls = 'chart-mark chart-bar ' + toneClass(tone);
                if (end === 'both' || !end || radius <= 0) {
                    fillIn(c, node('rect', {
                        x: round(box.x), y: round(box.y), width: round(box.w), height: round(box.h),
                        rx: end === 'both' && radius > 0 ? round(radius) : null,
                        class: cls,
                    }, marks), tone);
                } else fillIn(c, node('path', { d: roundedEnd(box, end, radius), class: cls }, marks), tone);
                const tip = across ? { x: mid, y: value >= 0 ? box.y : box.y + box.h } : { x: (value >= 0) === !c.rtl ? box.x + box.w : box.x, y: mid };
                c.points.push({ s: i, i: j, x: tip.x, y: tip.y, box, tone, shape: s.shape });
            });
        }
        return;
    }

    // Lines, areas, scatter: a point per value.
    const lowest = v(baseline(v.axis.lo, v.axis.hi));
    const running = new Array(n).fill(0);
    const areas = node('g', { class: 'chart-areas' }, marks);
    const lines = node('g', { class: 'chart-lines' }, marks);
    const dots = node('g', { class: 'chart-markers' }, marks);
    for (const { s, i } of shown) {
        const pts = [];
        for (let j = 0; j < n; j++) {
            let value = s.values[j] && s.values[j].v;
            const x = L.catAt(j);
            // A stack has no gap: a missing value adds nothing to the layer below.
            if ((value === null || value === undefined) && stacked) value = 0;
            if (value === null || value === undefined || x === null) { pts.push(null); continue; }
            const before = stacked ? running[j] : null;
            const total = stacked ? before + value : value;
            if (stacked) running[j] = total;
            const p = { s: i, i: j, x, y: v(total), floor: stacked ? v(before) : lowest, tone: s.tone, shape: s.shape };
            pts.push(p);
            c.points.push(p);
        }
        if (c.type !== 'scatter') {
            // A path of runs; a missing value breaks the line rather than inventing one.
            let d = '', area = '', run = [];
            const flush = () => {
                if (!run.length) return;
                d += 'M' + run.map(p => `${round(p.x)} ${round(p.y)}`).join(' L');
                if (c.type === 'area') {
                    area += 'M' + run.map(p => `${round(p.x)} ${round(p.y)}`).join(' L')
                        + ' L' + run.slice().reverse().map(p => `${round(p.x)} ${round(p.floor)}`).join(' L') + ' Z';
                }
                run = [];
            };
            for (const p of pts) { if (p) run.push(p); else flush(); }
            flush();
            if (area) fillIn(c, node('path', { d: area, class: 'chart-mark chart-area ' + toneClass(s.tone) }, areas), s.tone);
            if (d) node('path', { d, class: 'chart-mark chart-line ' + (s.line === 'dashed' ? 'chart-line--dashed ' : s.line === 'dotted' ? 'chart-line--dotted ' : '') + toneClass(s.tone) }, lines);
        }
        const count = pts.filter(Boolean).length;
        const markers = c.type === 'scatter' || (c.type === 'line' && count <= MARKERS_UP_TO) || (c.type === 'area' && count <= 24 && !stacked);
        if (markers) {
            const r = c.type === 'scatter' ? 4.5 : 3.5;
            for (const p of pts) {
                if (!p) continue;
                node('path', { d: markerPath(s.shape, p.x, p.y, r), class: 'chart-mark chart-marker ' + toneClass(s.tone) }, dots);
            }
        }
    }
}

function drawPie(c, g) {
    const series = shownSeries(c)[0] || (c.data.series[0] ? { s: c.data.series[0], i: 0 } : null);
    c.layout = null;
    if (!series) return;
    const { w, h } = c.size;
    const r = Math.max(4, Math.min(w, h) / 2 - 6);
    const r0 = c.type === 'donut' ? r * 0.62 : 0;
    const cx = w / 2, cy = h / 2;
    const cats = c.data.categories;
    const slices = [];
    let total = 0;
    cats.forEach((cat, j) => {
        if (c.hidden.has(cat.label)) return;
        const value = series.s.values[j] && series.s.values[j].v;
        if (value === null || value === undefined || value <= 0) return;
        slices.push({ j, value, tone: cat.tone || toneAt(j) });
        total += value;
    });
    c.pie = { cx, cy, r, r0, total };
    const marks = node('g', { class: 'chart-marks' }, g);
    let angle = -Math.PI / 2;
    for (const slice of slices) {
        const sweep = (slice.value / total) * Math.PI * 2;
        const a0 = angle, a1 = angle + sweep;
        angle = a1;
        fillIn(c, node('path', { d: slicePath(cx, cy, r0, r, a0, a1), class: 'chart-mark chart-slice ' + toneClass(slice.tone) }, marks), slice.tone);
        const mid = (a0 + a1) / 2;
        const at = r0 ? (r0 + r) / 2 : r * 0.62;
        c.points.push({
            s: series.i, i: slice.j, x: cx + Math.cos(mid) * at, y: cy + Math.sin(mid) * at,
            slice: { a0, a1, r0, r }, tone: slice.tone, shape: series.s.shape, share: slice.value / total,
        });
    }
}

function slicePath(cx, cy, r0, r, a0, a1) {
    const pt = (rad, a) => `${round(cx + Math.cos(a) * rad)} ${round(cy + Math.sin(a) * rad)}`;
    if (a1 - a0 >= Math.PI * 2 - 1e-6) {
        // The whole circle: two half arcs, since one arc cannot end where it starts.
        const mid = a0 + Math.PI;
        const outer = `M${pt(r, a0)} A${round(r)} ${round(r)} 0 1 1 ${pt(r, mid)} A${round(r)} ${round(r)} 0 1 1 ${pt(r, a0)} Z`;
        if (!r0) return outer;
        return outer + ` M${pt(r0, a0)} A${round(r0)} ${round(r0)} 0 1 0 ${pt(r0, mid)} A${round(r0)} ${round(r0)} 0 1 0 ${pt(r0, a0)} Z`;
    }
    const large = a1 - a0 > Math.PI ? 1 : 0;
    if (!r0) return `M${round(cx)} ${round(cy)} L${pt(r, a0)} A${round(r)} ${round(r)} 0 ${large} 1 ${pt(r, a1)} Z`;
    return `M${pt(r, a0)} A${round(r)} ${round(r)} 0 ${large} 1 ${pt(r, a1)} L${pt(r0, a1)} A${round(r0)} ${round(r0)} 0 ${large} 0 ${pt(r0, a0)} Z`;
}

/* ── 42-limits.js ──────────────────────────────────────────────── */
/* ── Targets and limits ───────────────────────────────────────────────────────
   A line across the plot at one value: the target a figure has to reach, the limit it must not
   pass. It is a row in the table's foot, so it is in the text alternative as well:

     <tfoot>
       <tr data-chart-limit data-tone="danger"><th scope="row">Limit</th><td colspan="2">1500</td></tr>
     </tfoot>

   The heading names it, the first cell is its value, read as every cell is, and `data-tone` colours
   it, `muted` without one. In JSON it is `"limits": [{ "name": "Limit", "value": 1500, "tone": "danger" }]`.

   The value axis takes it in, so a target nobody has reached yet is on the chart; past an end the
   app fixed it is not drawn. It lies over the marks, dashed, with its name and value beside it: above
   the line, or under it where another name stands already. On a bar chart it runs upright and its
   name stands over the plot.
   ─────────────────────────────────────────────────────────────────────────── */
function limitWords(limit) {
    return [limit.name, limit.text].filter(Boolean).join(' ');
}

/* The rows of names a bar chart needs over its plot, with each limit's place in them. */
function placeOver(c, values, limits) {
    const m = c.measure, ends = [];
    return limits.map(limit => {
        const words = fit(limitWords(limit), c.size.w, m.width);
        const width = m.width(words), at = values(limit.v);
        // From the line towards the reading's end, or back from it where that has no room.
        const right = c.rtl ? at - width < 0 : at + width <= c.size.w;
        const x0 = Math.max(0, right ? at : at - width);
        let row = ends.findIndex(taken => taken.every(([a, b]) => x0 > b + 8 || x0 + width < a - 8));
        if (row < 0) row = ends.push([]) - 1;
        ends[row].push([x0, x0 + width]);
        return { limit, words, x: x0, row };
    });
}

function drawLimits(c, g, L) {
    if (!L.limits.length) return;
    const { plot, values, across } = L;
    const fs = c.measure.size;
    const layer = node('g', { class: 'chart-limits' }, g);
    const line = (limit, a) => node('line', Object.assign({ class: 'chart-limit ' + toneClass(limit.tone) }, a), layer);
    if (!across) {
        for (const { limit, words, x, row } of L.over) {
            const at = round(values(limit.v)), y = plot.y0 - 5 - row * (fs + 4);
            line(limit, { x1: at, x2: at, y1: round(y + 2), y2: round(plot.y1) });
            label(layer, x, y, words, 'chart-limit-name', 'start');
        }
        return;
    }
    const taken = [];
    const free = y => y - fs >= 0 && y <= plot.y1 && taken.every(t => Math.abs(t - y) >= fs + 2);
    for (const limit of L.limits) {
        const at = round(values(limit.v));
        line(limit, { x1: round(plot.x0), x2: round(plot.x1), y1: at, y2: at });
        const above = at - 5, below = at + fs + 3;
        const y = free(above) || !free(below) ? above : below;
        taken.push(y);
        label(layer, c.rtl ? plot.x0 : plot.x1, y, fit(limitWords(limit), plot.x1 - plot.x0, c.measure.width), 'chart-limit-name', c.rtl ? 'start' : 'end');
    }
}

/* ── 43-flow.js ──────────────────────────────────────────────── */
/* ── Waterfall and funnel ─────────────────────────────────────────────────────
   Two charts of one series, the first shown.

   Waterfall — how a figure came to be what it is. Every row is a change, and its column starts
   where the one before ended; a thin line carries the level across. A row marked
   `data-chart-total` stands on zero instead: its value is the level there, and with an empty
   cell the level so far. A rise takes the series' own tone, a fall `2`, a total `muted`, and a
   row's `data-tone` any other: only the app knows which way is good.

   Funnel — how many are left at each stage. A bar per row, as long as its value, in the middle
   of the plot, joined to the next one, with the stage's name before it and its value after it.
   ─────────────────────────────────────────────────────────────────────────── */

/* Where each category's column starts and ends, or null for one with no value. Fills in a total
   the app left empty, so everything that reads the value reads the level. */
function readSteps(c) {
    c.steps = null;
    if (c.type !== 'waterfall') return;
    const series = firstShown(c);
    if (!series) return;
    let level = 0;
    c.steps = c.data.categories.map((cat, j) => {
        const cell = series.s.values[j] || (series.s.values[j] = { v: null, text: '' });
        if (cat.total) {
            if (cell.v === null) cell.v = level;
            level = cell.v;
            return { from: 0, to: level };
        }
        if (cell.v === null) return null;
        const from = level;
        // Tenths add up to a tail of digits nobody wrote.
        level = Number((level + cell.v).toPrecision(12));
        return { from, to: level };
    });
}

function firstShown(c) {
    return shownSeries(c)[0] || (c.data.series[0] ? { s: c.data.series[0], i: 0 } : null);
}

function drawSteps(c, marks, L) {
    const series = firstShown(c), v = L.values, lines = node('g', { class: 'chart-joins' }, marks);
    const width = Math.min(L.band * 0.62, WIDEST_BAR), forward = c.rtl ? -1 : 1;
    let before = null;
    c.steps.forEach((step, j) => {
        if (!step) return;
        const x = L.catAt(j), a = v(step.from), b = v(step.to);
        if (before) {
            const y = round(v(before.level));
            node('line', { x1: round(before.x + forward * width / 2), x2: round(x - forward * width / 2), y1: y, y2: y, class: 'chart-join' }, lines);
        }
        before = { x, level: step.to };
        const cat = c.data.categories[j], rise = step.to >= step.from;
        const tone = cat.tone || (cat.total ? 'muted' : rise ? series.s.tone : '2');
        const box = { x: x - width / 2, y: Math.min(a, b), w: Math.max(1, width), h: Math.max(1, Math.abs(b - a)) };
        fillIn(c, node('rect', {
            x: round(box.x), y: round(box.y), width: round(box.w), height: round(box.h), rx: round(Math.min(2, box.w / 2, box.h / 2)),
            class: 'chart-mark chart-bar ' + toneClass(tone),
        }, marks), tone);
        c.points.push({ s: series.i, i: j, x, y: rise ? box.y : box.y + box.h, box, tone, shape: series.s.shape, total: step.to });
    });
}

function drawFunnel(c, g) {
    const series = firstShown(c), cats = c.data.categories, m = c.measure, { w, h } = c.size;
    const stages = [];
    // Clear of the focus outline, which is drawn inside the chart's edge.
    const edge = 6;
    cats.forEach((cat, j) => {
        const cell = series.s.values[j];
        if (cell && cell.v !== null && cell.v >= 0) stages.push({ j, cat, v: cell.v, text: cell.text || c.format.value(cell.v) });
    });
    const most = Math.max(...stages.map(s => s.v)), first = stages[0].v;
    // The names before the bars and the values after them, each as wide as its widest up to a share of the plot.
    const names = Math.min(Math.ceil(Math.max(...stages.map(s => m.width(s.cat.label)))), Math.floor(w * 0.35));
    const figures = Math.min(Math.ceil(Math.max(...stages.map(s => m.width(s.text)))), Math.floor(w * 0.3));
    const plot = { x0: (c.rtl ? figures : names) + edge + 10, x1: w - (c.rtl ? names : figures) - edge - 10, y0: 0, y1: h };
    const band = h / stages.length, centre = (plot.x0 + plot.x1) / 2;
    const widthOf = v => (most ? Math.max(2, (plot.x1 - plot.x0) * v / most) : 2);
    const row = new Map(stages.map((s, k) => [s.j, (k + 0.5) * band]));
    c.layout = { plot, band, across: false, catAt: j => row.get(j) ?? -Infinity };

    const ticks = node('g', { class: 'chart-ticks' }, g), marks = node('g', { class: 'chart-marks' }, g);
    const joins = node('g', { class: 'chart-joins' }, marks);
    const thick = band * 0.66, start = c.rtl ? w - edge : edge, end = c.rtl ? edge : w - edge;
    stages.forEach((s, k) => {
        const y = row.get(s.j), wide = widthOf(s.v), tone = s.cat.tone || series.s.tone;
        if (band >= m.size + 2) {
            label(ticks, start, y, fit(s.cat.label, names, m.width), 'chart-tick chart-category', c.rtl ? 'end' : 'start', 'central');
            label(ticks, end, y, fit(s.text, figures, m.width), 'chart-tick chart-figure', c.rtl ? 'start' : 'end', 'central');
        }
        const next = stages[k + 1];
        if (next) {
            const a = wide / 2, b = widthOf(next.v) / 2, y0 = round(y + thick / 2), y1 = round(y + band - thick / 2);
            node('path', { d: `M${round(centre - a)} ${y0}L${round(centre + a)} ${y0}L${round(centre + b)} ${y1}L${round(centre - b)} ${y1}Z`, class: 'chart-mark chart-taper ' + toneClass(tone) }, joins);
        }
        const box = { x: centre - wide / 2, y: y - thick / 2, w: wide, h: thick };
        fillIn(c, node('rect', {
            x: round(box.x), y: round(box.y), width: round(box.w), height: round(box.h), rx: round(Math.min(2, box.w / 2, box.h / 2)),
            class: 'chart-mark chart-bar ' + toneClass(tone),
        }, marks), tone);
        c.points.push({
            s: series.i, i: s.j, x: centre, y: box.y, box, tone, shape: series.s.shape,
            share: first ? s.v / first : NaN, step: k && stages[k - 1].v ? s.v / stages[k - 1].v : NaN, total: first,
        });
    });
}

/* ── 50-active.js ──────────────────────────────────────────────── */
/* ── The point the reader is on ───────────────────────────────────────────────
   One point at a time is active: the one under the pointer, or the one the keyboard
   moved to. It is ringed, its category is marked — a guide line through a line or an
   area, a band behind a column or a bar — and the tooltip says what it is. The ring is
   drawn in a layer of its own, so moving it never redraws the chart.

   `fields` is everything the app's words can name, for the tooltip's slots and the
   announcements alike:

     {series}    the series' name, its column heading
     {category}  the category's label, its row heading
     {value}     the value as the app wrote it — the cell's text
     {number}    the bare number
     {percent}   its share of the category's total — of the whole in a pie, of the first stage in a funnel
     {total}     the category's total, in the format — in a waterfall the level after it, in a
                 funnel the first stage
     {step}      in a funnel, its share of the stage before
     {index}     which category, from 1;  {count}  how many there are
   ─────────────────────────────────────────────────────────────────────────── */

function fields(c, p) {
    const s = c.data.series[p.s];
    const cat = c.data.categories[p.i];
    const cell = s && s.values[p.i];
    const v = cell ? cell.v : null;
    let total = 0;
    if (c.pie) total = c.pie.total;
    else for (const { s: other } of shownSeries(c)) {
        const o = other.values[p.i] && other.values[p.i].v;
        if (o !== null && o !== undefined) total += o;
    }
    if (p.total !== undefined) total = p.total;
    const share = p.share ?? (total ? v / total : null);
    return {
        // The app's markup names the fields, so a name that is none is empty.
        __proto__: null,
        series: s ? s.name : '',
        category: cat ? cat.label : '',
        value: cell ? cell.text || (v === null ? '' : c.format.value(v)) : '',
        number: v === null ? '' : String(v),
        percent: share === null || !Number.isFinite(share) ? '' : c.format.percent(share),
        total: c.format.value(total),
        step: Number.isFinite(p.step) ? c.format.percent(p.step) : '',
        index: String(p.i + 1),
        count: String(c.data.categories.length),
    };
}

function fillTemplate(template, f) {
    return template.replace(/\{([a-z]+)\}/g, (_, name) => (f[name] ?? ''))
        .replace(/\s+([,.;:])/g, '$1')
        .replace(/([,.;:])(?=[,.;:])/g, '')
        .replace(/\s{2,}/g, ' ')
        .trim();
}

function samePoint(a, b) {
    return !!a && !!b && a.s === b.s && a.i === b.i;
}

/* Whether its points are bars, each in a band of its category. */
function barred(c) { return c.type === 'column' || c.type === 'bar' || c.type === 'waterfall' || c.type === 'funnel'; }

/* The point under the pointer, by what is drawn there. */
function pick(c, x, y) {
    const pts = c.points;
    if (!pts.length) return null;
    if (c.pie) {
        const { cx, cy, r, r0 } = c.pie;
        const d = Math.hypot(x - cx, y - cy);
        if (d > r + 4 || d < r0 - 2) return null;
        let a = Math.atan2(y - cy, x - cx);
        if (a < -Math.PI / 2) a += Math.PI * 2;
        return pts.find(p => a >= p.slice.a0 && a < p.slice.a1) || null;
    }
    const L = c.layout;
    if (!L) return null;
    const { plot } = L;
    if (x < plot.x0 - 24 || x > plot.x1 + 24 || y < plot.y0 - 24 || y > plot.y1 + 24) return null;
    if (c.type === 'scatter') {
        let best = null, bestD = 32;
        for (const p of pts) {
            const d = Math.hypot(p.x - x, p.y - y);
            if (d < bestD) { bestD = d; best = p; }
        }
        return best;
    }
    if (barred(c)) {
        const hit = pts.find(p => x >= p.box.x - 1 && x <= p.box.x + p.box.w + 1 && y >= p.box.y - 1 && y <= p.box.y + p.box.h + 1);
        if (hit) return hit;
    }
    // The nearest category along the axis, then the nearest of its points across it.
    const along = L.across ? x : y;
    let j = -1, jd = Infinity;
    for (const p of pts) {
        const d = Math.abs((L.across ? p.x : p.y) - along);
        const centre = Math.abs(L.catAt(p.i) - along);
        const dd = barred(c) ? centre : d;
        if (dd < jd) { jd = dd; j = p.i; }
    }
    if (j < 0 || jd > Math.max(L.band, 24)) return null;
    let best = null, bestD = Infinity;
    for (const p of pts) {
        if (p.i !== j) continue;
        const d = L.across ? Math.abs((p.box ? p.box.y + p.box.h / 2 : p.y) - y) : Math.abs((p.box ? p.box.x + p.box.w / 2 : p.x) - x);
        if (d < bestD) { bestD = d; best = p; }
    }
    return best;
}

function drawActive(c) {
    const layer = c.focusLayer, under = c.underLayer;
    if (!layer || !under) return;
    layer.replaceChildren();
    under.replaceChildren();
    const p = c.active;
    c.el.toggleAttribute('data-chart-active', !!p);
    if (!p) return;
    const L = c.layout;
    if (p.slice) {
        node('path', { d: slicePath(c.pie.cx, c.pie.cy, p.slice.r0, p.slice.r + 3, p.slice.a0, p.slice.a1), class: 'chart-ring' }, layer);
        return;
    }
    if (L && (c.type === 'line' || c.type === 'area')) {
        node('line', { x1: round(p.x), x2: round(p.x), y1: L.plot.y0, y2: L.plot.y1, class: 'chart-guide' }, under);
    } else if (L && barred(c)) {
        const at = L.catAt(p.i);
        const half = L.band / 2;
        const band = L.across
            ? { x: at - half, y: L.plot.y0, width: L.band, height: L.plot.y1 - L.plot.y0 }
            : { x: L.plot.x0, y: at - half, width: L.plot.x1 - L.plot.x0, height: L.band };
        // Behind the bars, in the layer drawn before them.
        node('rect', { x: round(band.x), y: round(band.y), width: round(band.width), height: round(band.height), class: 'chart-band' }, under);
    }
    if (p.box) {
        node('rect', { x: round(p.box.x - 2), y: round(p.box.y - 2), width: round(p.box.w + 4), height: round(p.box.h + 4), rx: 3, class: 'chart-ring' }, layer);
        return;
    }
    node('path', { d: markerPath(p.shape, p.x, p.y, 4.5), class: 'chart-mark chart-marker chart-marker--active ' + toneClass(p.tone) }, layer);
    node('circle', { cx: round(p.x), cy: round(p.y), r: 8.5, class: 'chart-ring' }, layer);
}

/* ── 51-tip.js ──────────────────────────────────────────────── */
/* ── The tooltip ──────────────────────────────────────────────────────────────
   Pointing at a point, or reaching it by keyboard, says what it is.

   With nothing else written, that is the library's own hover-hint bubble — the same
   `.sedna-tip` every `data-tip` on the page uses — holding the category, the series and
   the value as the app wrote them.

   A richer tooltip is the app's markup, written once inside the chart and filled per
   point:

     <div class="chart-tip" data-chart-tip hidden>
       <span class="chart-tip-title" data-chart-field="category"></span>
       <span class="chart-tip-row">
         <span class="chart-tip-swatch"></span>
         <span data-chart-field="series"></span>
         <span class="chart-tip-value" data-chart-field="value"></span>
       </span>
     </div>

   Every `[data-chart-field]` gets that field of the point as text — never as markup —
   and one that is empty is hidden, with any element marked `data-chart-if="name"`.
   `data-chart-tone` on the tip is the point's tone, which colours `.chart-tip-swatch`.

   A `<template data-chart-tip-row>` inside the tip makes it say the whole category:
   the row is cloned once per series shown, in the place the template sits, and filled
   with that series' point; the one the reader is on carries `data-chart-current`.
   ─────────────────────────────────────────────────────────────────────────── */

/* Fills the slots in `root`, itself included; `outside` leaves the cloned rows alone. The
   template's own slots are never filled: one Blazor rendered has them in the page's tree. */
function fillSlots(root, f, outside) {
    const all = (sel) => (root.matches(sel) ? [root] : []).concat(Array.from(root.querySelectorAll(sel)));
    for (const slot of all('[data-chart-field]')) {
        if (slot.closest('template') || (outside && slot.closest('[data-chart-row]'))) continue;
        const value = f[slot.getAttribute('data-chart-field')] ?? '';
        slot.textContent = value;
        slot.hidden = value === '';
    }
    for (const dep of all('[data-chart-if]')) {
        if (dep.closest('template') || (outside && dep.closest('[data-chart-row]'))) continue;
        dep.hidden = !(f[dep.getAttribute('data-chart-if')] ?? '');
    }
}

function tipOf(c) {
    return c.el.querySelector('[data-chart-tip]');
}

function showTip(c, p) {
    const tip = tipOf(c);
    if (!tip) {
        const f = fields(c, p);
        const said = c.data.series.length > 1 && !c.pie ? `${f.series}: ${f.value}` : f.value;
        const words = [f.category, said].filter(Boolean).join(' — ');
        const host = c.svg.getBoundingClientRect();
        const b = p.box || { x: p.x - 6, y: p.y - 6, w: 12, h: 12 };
        const z = window.sednaUi._.zoomOf(c.el);
        const r = { left: host.left + b.x * z, top: host.top + b.y * z, width: b.w * z, height: b.h * z };
        r.right = r.left + r.width;
        r.bottom = r.top + r.height;
        if (words) window.sednaUi.tips.at(r, words, 'top', c.el);
        return;
    }
    const f = fields(c, p);
    for (const old of tip.querySelectorAll('[data-chart-row]')) old.remove();
    const row = tip.querySelector('template[data-chart-tip-row]');
    if (row && !c.pie) {
        let after = row;
        // In .content when the parser filled the template, in the element itself when Blazor
        // did: its renderer appends into the element.
        const source = row.content && row.content.firstElementChild ? row.content : row;
        for (const { s, i } of shownSeries(c)) {
            const point = c.points.find(q => q.s === i && q.i === p.i);
            if (!point) continue;
            const made = Array.from(source.children, el => el.cloneNode(true));
            for (const el of made) {
                el.setAttribute('data-chart-row', '');
                el.setAttribute('data-chart-tone', point.tone || s.tone);
                el.toggleAttribute('data-chart-current', i === p.s);
                fillSlots(el, fields(c, point), false);
            }
            after.after(...made);
            if (made.length) after = made[made.length - 1];
        }
        // The rows say each series; the rest of the tip says the category.
        fillSlots(tip, f, true);
    } else {
        fillSlots(tip, f, false);
    }
    tip.setAttribute('data-chart-tone', p.tone || '1');
    placeTip(c, tip, p);
}

function placeTip(c, tip, p) {
    const stage = c.el.getBoundingClientRect();
    const host = c.svg.getBoundingClientRect();
    tip.hidden = false;
    tip.style.transform = 'translate(0px, 0px)';
    const t = tip.getBoundingClientRect();
    const ox = host.left - stage.left, oy = host.top - stage.top;
    // The point is in the drawing's pixels, the boxes in the viewport's: a CSS zoom sets them apart.
    const z = window.sednaUi._.zoomOf(c.el);
    const px = ox + p.x * z, py = oy + p.y * z;
    const gap = 12;
    // Beside the point, on the side the reading runs to; the other side when that has no room.
    let x = c.rtl ? px - gap - t.width : px + gap;
    if (x + t.width > stage.width - 4 || x < 4) x = c.rtl ? px + gap : px - gap - t.width;
    let y = py - t.height - gap;
    if (y < 4) y = py + gap;
    x = Math.max(4, Math.min(x, stage.width - t.width - 4));
    y = Math.max(4, Math.min(y, Math.max(4, stage.height - t.height - 4)));
    tip.style.transform = `translate(${Math.round(x / z)}px, ${Math.round(y / z)}px)`;
}

function hideTip(c) {
    const tip = tipOf(c);
    if (tip) tip.hidden = true;
    else window.sednaUi.tips.hide();
}

/* ── 52-keyboard.js ──────────────────────────────────────────────── */
/* ── The keyboard, and what a screen reader hears ─────────────────────────────
   The chart is one stop in the tab order, and inside it the keys move between points:

     ← →            the previous / next category — across the chart, as it is drawn,
                    so right is the next one in a left-to-right page and the previous
                    one in a right-to-left page
     ↑ ↓            the next / previous series at the same category
                    (a bar chart and a funnel lie down, so there ↑ ↓ move between categories and
                    ← → between series)
     Home / End     the first / last category
     Enter, Space   choose the point: `sedna-chart-select`
     Escape         let go of the point

   A pie has one series, so every arrow walks its slices.

   Every move is said through the app's live region, in the app's words:

     <p class="visually-hidden" data-chart-live aria-live="polite"
        data-chart-announce="{category}, {series}: {value}."
        data-chart-announce-select="{category} chosen."></p>

   The region is the one inside the chart, else the one inside the `[data-chart-frame]`
   around it. With none, the ring still moves and the tooltip still says the point.

   The chart's element gets `tabindex="0"` and `role="application"` unless the app wrote
   its own. Its name — `aria-label` — and `aria-roledescription`, if the app wants the
   word "chart" said, are the app's to write. The table inside it is the text
   alternative a screen reader can read as a table.
   ─────────────────────────────────────────────────────────────────────────── */

function liveOf(c) {
    const inside = c.el.querySelector('[data-chart-live]');
    if (inside) return inside;
    const frame = c.el.closest('[data-chart-frame]');
    return frame ? frame.querySelector('[data-chart-live]') : null;
}

function announce(c, p, which) {
    const region = liveOf(c);
    if (!region || !p) return;
    const template = region.getAttribute(which === 'select' ? 'data-chart-announce-select' : 'data-chart-announce')
        ?? (which === 'select' ? '' : '{category} {series} {value}');
    if (!template) return;
    const words = fillTemplate(template, fields(c, p));
    // Cleared first, so the same point said twice is still a change.
    region.textContent = '';
    clearTimeout(c.saying);
    c.saying = setTimeout(() => { region.textContent = words; }, 30);
}

/* The points of one series in the order a reader meets them: by category, or for a
   scatter by its number across. */
function inOrder(c, series) {
    const pts = c.points.filter(p => p.s === series);
    if (c.type === 'scatter') pts.sort((a, b) => (c.data.categories[a.i].x - c.data.categories[b.i].x) || a.i - b.i);
    return pts;
}

function firstPoint(c) {
    if (c.pie) return c.points[0] || null;
    const shown = shownSeries(c);
    for (const { i } of shown) {
        const pts = inOrder(c, i);
        if (pts.length) return pts[0];
    }
    return null;
}

function along(c, from, step) {
    if (c.pie) {
        const at = c.points.findIndex(p => samePoint(p, from));
        return c.points[(at + step + c.points.length) % c.points.length] || null;
    }
    const pts = inOrder(c, from.s);
    const at = pts.findIndex(p => samePoint(p, from));
    return pts[at + step] || null;
}

function across(c, from, step) {
    if (c.pie) return along(c, from, step);
    const shown = shownSeries(c).map(x => x.i);
    let k = shown.indexOf(from.s);
    for (k += step; k >= 0 && k < shown.length; k += step) {
        const hit = c.points.find(p => p.s === shown[k] && p.i === from.i);
        if (hit) return hit;
    }
    return null;
}

function ends(c, from, last) {
    if (c.pie) return c.points[last ? c.points.length - 1 : 0] || null;
    const pts = inOrder(c, from ? from.s : (firstPoint(c) || {}).s);
    return pts[last ? pts.length - 1 : 0] || null;
}

function onKey(c, e) {
    if (e.target !== c.el || e.altKey || e.ctrlKey || e.metaKey) return;
    c.el.removeAttribute('data-chart-pointer');
    const from = c.active;
    const lying = c.type === 'bar' || c.type === 'funnel';
    const forward = c.rtl ? -1 : 1;
    let next = undefined;
    // A pie is one ring of slices: down and right are clockwise, up and left back.
    if (c.pie && /^Arrow/.test(e.key)) {
        next = !from ? firstPoint(c) : along(c, from, e.key === 'ArrowRight' || e.key === 'ArrowDown' ? 1 : -1);
        e.preventDefault();
        if (next) activate(c, next, true);
        return;
    }
    switch (e.key) {
        case 'ArrowRight':
            next = !from ? firstPoint(c) : lying ? across(c, from, forward) : along(c, from, forward);
            break;
        case 'ArrowLeft':
            next = !from ? firstPoint(c) : lying ? across(c, from, -forward) : along(c, from, -forward);
            break;
        case 'ArrowDown':
            next = !from ? firstPoint(c) : lying ? along(c, from, 1) : across(c, from, -1);
            break;
        case 'ArrowUp':
            next = !from ? firstPoint(c) : lying ? along(c, from, -1) : across(c, from, 1);
            break;
        case 'Home':
            next = ends(c, from, false);
            break;
        case 'End':
            next = ends(c, from, true);
            break;
        case 'Enter': case ' ': case 'Spacebar':
            if (!from) next = firstPoint(c);
            else { choose(c, from); e.preventDefault(); return; }
            break;
        case 'Escape':
            if (!from) return;
            activate(c, null);
            e.preventDefault();
            return;
        default:
            return;
    }
    e.preventDefault();
    if (next) activate(c, next, true);
}

/* A point chosen — by Enter, Space or a click. The app decides what that means. */
function choose(c, p) {
    const f = fields(c, p);
    const cell = c.data.series[p.s] && c.data.series[p.s].values[p.i];
    c.el.dispatchEvent(new CustomEvent('sedna-chart-select', {
        bubbles: true,
        detail: {
            chart: c.el.id || '',
            series: f.series,
            category: f.category,
            value: cell && cell.v !== null ? cell.v : null,
            text: f.value,
            index: p.i,
            seriesIndex: p.s,
        },
    }));
    announce(c, p, 'select');
}

/* ── 60-chart.js ──────────────────────────────────────────────── */
/* ── A chart ──────────────────────────────────────────────────────────────────
   `attach` starts one on the app's element: an `<svg>` inside its `.chart-plot`, sized
   to it, drawn from its data. From there what changes a chart is watched, never polled:

     * its data — the table inside it, or its `data-chart-json`, changed by a render:
       read again and drawn again, the point the reader was on kept where it still exists;
     * its options — `data-chart`, `data-chart-stack`, `data-chart-min`,
       `data-chart-max`, `data-chart-format`, `data-chart-x-label`, `data-chart-y-label`,
       `data-chart-patterns`, `data-chart-time` — and its direction and language;
     * its size — a ResizeObserver on the plot, so the chart follows its container;
     * a series switched off or on by a legend button (`data-chart-toggle`, in the
       front door) — redrawn without it, the axis fitted to what is left.

   A change of theme needs nothing: the marks are coloured by their `.series-*`
   classes, and the browser repaints them itself. Only the patterns a reader's contrast
   setting turns on (30-svg.js) are drawn again for it.

   The first drawing fades in, once, unless the reader asked for less motion — the
   stylesheet decides, from `data-chart-enter` on the svg. Nothing after it moves.

   `sweep` lets go of every chart whose element has left the document.
   ─────────────────────────────────────────────────────────────────────────── */
const charts = new Set();
const OPTIONS = ['data-chart', 'data-chart-json', 'data-chart-stack', 'data-chart-min', 'data-chart-max', 'data-chart-format',
    'data-chart-x-label', 'data-chart-y-label', 'data-chart-patterns', 'data-chart-time', 'dir', 'lang'];

function plotOf(el) {
    const plot = el.querySelector('.chart-plot');
    if (plot) return plot;
    warnOnce('plot', 'a [data-chart] has no .chart-plot to draw into; it draws into the element itself.');
    return el;
}

function hasValues(data) {
    return data.categories.length > 0 && data.series.some(s => s.values.some(v => v.v !== null));
}

/* Whether anything has a place on the axes: a scatter's points stand at their category's number,
   and a value past a fixed end stands nowhere. What is drawn from one value to another is cut at
   the end instead: a bar from the baseline, a line to the next value, an area by both. */
function hasPlace(c) {
    if (c.type === 'pie' || c.type === 'donut' || c.type === 'waterfall') return true;
    if (c.type === 'funnel') return firstShown(c).s.values.some(p => p.v !== null && p.v >= 0);
    if (c.el.hasAttribute('data-chart-stack') && !c.time) return true;
    const scatter = c.type === 'scatter';
    const min = attrNumber(c.el, 'data-chart-min') ?? -Infinity, max = attrNumber(c.el, 'data-chart-max') ?? Infinity;
    if (c.time && c.data.categories.every(cat => cat.x === null)) return false;
    if (scatter && c.data.categories.every(cat => cat.x === null)) {
        warnOnce('scatter', 'a scatter places its points by number, and no category here is one. Write the number as the row heading, or as its data-value.');
        return false;
    }
    const bars = c.type === 'column' || c.type === 'bar';
    const base = baseline(min, max);
    const crosses = (a, b) => Math.min(a, b) < max && Math.max(a, b) > min;
    const placed = c.data.series.some(s => s.values.some((p, j) => {
        if (p.v === null) return false;
        if (c.time && c.data.categories[j].x === null) return false;
        if (p.v >= min && p.v <= max) return !scatter || c.data.categories[j].x !== null;
        if (scatter) return false;
        if (bars) return crosses(base, p.v);
        const next = s.values[j + 1] ? s.values[j + 1].v : null;
        return next !== null && (crosses(p.v, next) || (c.type === 'area' && crosses(base, p.v)));
    }));
    if (!placed) warnOnce('range', 'no value lies between data-chart-min and data-chart-max, so there is nothing to draw.');
    return placed;
}

function render(c) {
    c.queued = false;
    c.type = typeOf(c.el);
    c.format = formatter(c.el);
    c.data = readData(c);
    readTimes(c);
    readSteps(c);
    c.rtl = getComputedStyle(c.el).direction === 'rtl';
    const drawable = hasValues(c.data) && hasPlace(c);
    c.el.setAttribute('data-chart-state', drawable ? 'ready' : 'empty');
    // The drawing's patterns by tone, or null when it has none.
    c.patterns = patterned(c) ? new Map() : null;
    c.frame.toggleAttribute('data-chart-patterned', !!c.patterns);

    // In the chart's own pixels, so a CSS zoom — a wall screen's — enlarges the words with the marks.
    const box = c.plot.getBoundingClientRect(), z = window.sednaUi._.zoomOf(c.plot);
    c.size = { w: Math.round(box.width / z), h: Math.round(box.height / z) };
    const svg = c.svg;
    if (c.drawn) svg.removeAttribute('data-chart-enter');
    svg.replaceChildren();
    c.points = [];
    c.pie = null;
    c.layout = null;
    svg.setAttribute('viewBox', `0 0 ${Math.max(1, c.size.w)} ${Math.max(1, c.size.h)}`);
    if (c.size.w < 16 || c.size.h < 16 || !drawable) {
        c.focusLayer = c.underLayer = null;
        setActive(c, null);
        return;
    }
    c.measure = measure(svg);
    c.underLayer = node('g', { class: 'chart-under' }, svg);
    const body = node('g', null, svg);
    if (c.type === 'pie' || c.type === 'donut') drawPie(c, body);
    else if (c.type === 'funnel') drawFunnel(c, body);
    else drawCartesian(c, body);
    // The guide and the band go over the axes and under the marks.
    const marks = body.querySelector('.chart-marks');
    if (marks) body.insertBefore(c.underLayer, marks);
    c.focusLayer = node('g', { class: 'chart-focus' }, svg);
    c.drawn = true;
    // The point the reader was on, if it is still drawn.
    const was = c.active;
    c.active = null;
    if (was) setActive(c, c.points.find(p => samePoint(p, was)) || null, c.keyed, true);
}

function schedule(c) {
    if (c.queued) return;
    c.queued = true;
    // A timer, never an animation frame: a tab that is not painted gets no frames.
    setTimeout(() => { if (c.queued && charts.has(c)) render(c); }, 0);
}

/* Makes `p` the active point: ringed, its tooltip shown. `quiet` skips the announcement. */
function setActive(c, p, keyed, quiet) {
    const same = samePoint(c.active, p);
    c.active = p || null;
    c.keyed = !!(p && keyed);
    drawActive(c);
    if (!p) { hideTip(c); return; }
    showTip(c, p);
    if (keyed && !quiet && !same) announce(c, p, 'focus');
}

function activate(c, p, keyed) { setActive(c, p, keyed, false); }

function pointerAt(c, e) {
    const r = c.svg.getBoundingClientRect();
    const z = window.sednaUi._.zoomOf(c.el);
    return pick(c, (e.clientX - r.left) / z, (e.clientY - r.top) / z);
}

const sizes = new ResizeObserver(entries => {
    for (const e of entries) {
        const c = e.target.__sednaChartOf;
        if (!c) continue;
        const box = e.contentRect;
        if (c.size && Math.round(box.width) === c.size.w && Math.round(box.height) === c.size.h) continue;
        render(c);
    }
});

let watchingRoot = false;
function watchTheRoot() {
    if (watchingRoot) return;
    watchingRoot = true;
    // The page's direction and language change the axes; nothing else on the root does.
    new MutationObserver(() => { for (const c of charts) schedule(c); })
        .observe(document.documentElement, { attributes: true, attributeFilter: ['dir', 'lang'] });
    window.sednaUi._.onTheme(now => {
        for (const c of charts) if (patterned(c) !== !!c.patterns) { if (now) render(c); else schedule(c); }
    });
}

/** Starts the chart on an element the app wrote. Resolves its handle. */
function attach(el) {
    if (el.__sednaChart) return el.__sednaChart.handle;
    watchTheRoot();
    const plot = plotOf(el);
    const svg = node('svg', { class: 'chart-svg', 'aria-hidden': 'true', focusable: 'false', 'data-chart-enter': '' });
    plot.appendChild(svg);
    const c = {
        el, plot, svg,
        type: 'line', data: nothing(), given: null, time: null, steps: null,
        hidden: new Set(), points: [], active: null, keyed: false,
        size: null, drawn: false, queued: false, saying: 0, patterns: null,
        // Where the legend is as well: its swatches wear the drawing's patterns.
        frame: el.closest('[data-chart-frame]') || el,
    };
    // A key the app wrote as switched off: its series starts hidden.
    for (const key of document.querySelectorAll('[data-chart-toggle][aria-pressed="false"]')) {
        if (window.sednaUi._.chartOf(key) === el) c.hidden.add(key.getAttribute('data-chart-toggle'));
    }
    el.__sednaChart = c;
    plot.__sednaChartOf = c;
    charts.add(c);

    // The data, wherever the app re-renders it: the element's own attributes and
    // children, and everything inside the table — but never the svg, the tooltip or the
    // live region, which this module writes itself.
    c.watch = new MutationObserver(records => {
        for (const r of records) {
            const t = r.target.nodeType === 1 ? r.target : r.target.parentElement;
            if (!t) continue;
            if (t === el) { if (r.type === 'attributes' || Array.from(r.addedNodes).concat(Array.from(r.removedNodes)).some(n => n !== svg)) { schedule(c); return; } continue; }
            if (t.closest('table[data-chart-data]')) { schedule(c); return; }
        }
    });
    c.watch.observe(el, { attributes: true, attributeFilter: OPTIONS, childList: true, subtree: true, characterData: true });

    c.listeners = {
        move: e => {
            if (e.pointerType === 'touch' && e.type === 'pointermove' && !c.active) return;
            const p = pointerAt(c, e);
            if (!samePoint(p, c.active)) setActive(c, p, false);
        },
        leave: e => { if (e.pointerType !== 'touch' && !c.keyed) setActive(c, null); },
        down: e => {
            el.setAttribute('data-chart-pointer', '');
            const p = pointerAt(c, e);
            if (p && !samePoint(p, c.active)) setActive(c, p, false);
        },
        click: e => {
            const p = pointerAt(c, e);
            if (p) choose(c, p);
        },
        key: e => onKey(c, e),
        focus: () => {
            if (el.hasAttribute('data-chart-pointer') || c.active) return;
            const first = firstPoint(c);
            if (first) activate(c, first, true);
        },
        blur: () => {
            el.removeAttribute('data-chart-pointer');
            setActive(c, null);
        },
    };
    svg.addEventListener('pointermove', c.listeners.move);
    svg.addEventListener('pointerdown', c.listeners.down);
    svg.addEventListener('pointerleave', c.listeners.leave);
    svg.addEventListener('click', c.listeners.click);
    el.addEventListener('keydown', c.listeners.key);
    el.addEventListener('focus', c.listeners.focus);
    el.addEventListener('blur', c.listeners.blur);

    c.handle = {
        element: el,
        get type() { return c.type; },
        /** The data drawn, as plain data: categories and series with their numbers. */
        get data() {
            return {
                categories: c.data.categories.map(cat => cat.label),
                series: c.data.series.map(s => ({ name: s.name, tone: s.tone, hidden: c.hidden.has(s.name), values: s.values.map(v => v.v) })),
                limits: c.data.limits.map(l => ({ name: l.name, tone: l.tone, value: l.v })),
            };
        },
        /** Draws this data instead of the markup's, until `reset()`. */
        set(data) { c.given = data || null; render(c); return c.handle; },
        /** Back to the data in the markup. */
        reset() { c.given = null; render(c); return c.handle; },
        /** Hides or shows a series by its name — a slice by its category in a pie. */
        toggle(name, shown) {
            const key = String(name);
            const on = shown === undefined ? c.hidden.has(key) : !!shown;
            if (on) c.hidden.delete(key); else c.hidden.add(key);
            render(c);
            return on;
        },
        /** Draws again now. */
        redraw() { render(c); return c.handle; },
    };

    render(c);
    sizes.observe(plot);
    return c.handle;
}

/** Lets go of every chart whose element is no longer in the document. */
function sweep() {
    for (const c of charts) {
        if (c.el.isConnected) continue;
        // The library's own hint is not in the chart, and stays on the page without this.
        if (c.active) hideTip(c);
        charts.delete(c);
        sizes.unobserve(c.plot);
        c.watch.disconnect();
        clearTimeout(c.saying);
        c.svg.removeEventListener('pointermove', c.listeners.move);
        c.svg.removeEventListener('pointerdown', c.listeners.down);
        c.svg.removeEventListener('pointerleave', c.listeners.leave);
        c.svg.removeEventListener('click', c.listeners.click);
        c.el.removeEventListener('keydown', c.listeners.key);
        c.el.removeEventListener('focus', c.listeners.focus);
        c.el.removeEventListener('blur', c.listeners.blur);
        c.svg.remove();
        c.frame.removeAttribute('data-chart-patterned');
        delete c.plot.__sednaChartOf;
        delete c.el.__sednaChart;
    }
}

/* ── 99-exports.js ──────────────────────────────────────────────── */
/* ── The module's surface ─────────────────────────────────────────────────────
   Only the front door in Sedna.UI.js imports this module, and it calls these two. A
   script reaches a chart through `sednaUi.chart.get()`, never through an import of
   this file, whose URL is the package's business.
   ─────────────────────────────────────────────────────────────────────────── */
export { attach, sweep };

