/*! Sedna.UI — generated, comments stripped. The commented copy ships in the package as readable/Sedna.UI.chart.js. */
const TYPES = ['line', 'area', 'column', 'bar', 'pie', 'donut', 'scatter', 'waterfall', 'funnel'];
const TONES = new Set(['1', '2', '3', '4', '5', '6', 'go', 'warn', 'danger', 'info', 'muted', 'brand', 'secret']);
const SHAPES = ['circle', 'square', 'diamond', 'triangle', 'triangle-down', 'cross'];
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
const toneAt = index => String((index % 6) + 1);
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
    const ticks = new Map();
    return {
        lang,
        value: v => full.format(v),
        percent: v => percent.format(v),
        ticksOf(axis) {
            let out = [];
            for (let extra = 0; extra <= 3; extra++) {
                out = axis.ticks.map(t => this.tick(t, axis, extra));
                if (new Set(out).size === out.length) break;
            }
            return out;
        },
        tick(v, axis, extra = 0) {
            const wanted = Math.max(0, decimalsOf(axis.step) - (options.style === 'percent' ? 2 : 0));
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
const clean = v => +v.toPrecision(14);
function decimalsOf(step) {
    const [mantissa, power] = clean(Math.abs(step)).toExponential().split('e');
    return Math.max(0, (mantissa.split('.')[1] || '').length - Number(power));
}
const MOST_TICKS = 200;
function niceStep(span, count) {
    const raw = span / Math.max(1, count);
    const mag = Math.pow(10, Math.floor(Math.log10(raw)));
    const f = raw / mag;
    return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10) * mag;
}
function niceAxis(lo, hi, count, fixed) {
    if (!Number.isFinite(lo) || !Number.isFinite(hi)) { lo = 0; hi = 1; }
    lo = Math.max(lo, -8e307);
    hi = Math.min(hi, 8e307);
    if (lo === hi) {
        if (lo === 0) hi = 1;
        else if (lo > 0) lo = fixed.min ?? 0;
        else hi = fixed.max ?? 0;
        if (lo === hi) { lo -= 1; hi += 1; }
    }
    const step = Math.max(niceStep(Math.abs(hi - lo), count), Math.max(Math.abs(lo), Math.abs(hi)) * 1e-14, 1e-300);
    const a = fixed.min ?? clean(Math.floor(lo / step + 1e-9) * step);
    const top = fixed.max ?? clean(Math.ceil(hi / step - 1e-9) * step);
    const b = top > a ? top : a + step;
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
const baseline = (lo, hi) => Math.max(lo, Math.min(0, hi));
function linear(lo, hi, from, to) {
    const span = hi - lo || 1;
    const f = v => from + ((v - lo) / span) * (to - from);
    f.lo = lo; f.hi = hi; f.from = from; f.to = to;
    return f;
}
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
function readTime(raw) {
    if (typeof raw === 'number') return Number.isFinite(raw) ? { clock: raw, offset: 0 } : null;
    const m = ISO.exec(text(raw));
    if (!m) return null;
    const clock = Date.UTC(+m[1], m[2] - 1, +(m[3] || 1), +(m[4] || 0), +(m[5] || 0), +(m[6] || 0), +((m[7] || '') + '000').slice(0, 3));
    if (new Date(clock).getUTCMonth() !== m[2] - 1) return null;
    let offset = null;
    if (m[8]) {
        const z = m[8].toUpperCase();
        const digits = z.replace(/\D/g, '').padEnd(4, '0');
        offset = z === 'Z' ? 0 : (z[0] === '-' ? -1 : 1) * (digits.slice(0, 2) * HOUR + digits.slice(2) * MINUTE);
    }
    return { clock, offset, timed: !!m[4] };
}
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
    return { ahead, moment: clock => clock - ahead(clock - ahead(clock)) };
}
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
        if (t < lo || (out.length && t <= out[out.length - 1].t)) continue;
        out.push({ t, clock });
    }
    return out;
}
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
    if (!placed.length) placed = place(TIME_STEPS[0], [{ t: lo, clock: lo + c.time.clock.ahead(lo) }]);
    for (let every = 2, all = placed; !clear(placed); every++) placed = all.filter((_, i) => i % every === 0);
    return { scale, axis: { ticks: placed.map(p => p.t) }, text: placed.map(p => p.said), at: placed.map(p => p.at) };
}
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
    mark.style.setProperty('--chart-fill', `url(#${id})`);
    return mark;
}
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
            return `M${round(x - r)} ${round(y)} a${round(r)} ${round(r)} 0 1 0 ${round(2 * r)} 0 a${round(r)} ${round(r)} 0 1 0 ${round(-2 * r)} 0 Z`;
        }
    }
}
let measurer = null;
function measure(svg) {
    if (!measurer) measurer = document.createElement('canvas').getContext('2d');
    const style = getComputedStyle(svg);
    measurer.font = `${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
    const size = parseFloat(style.fontSize) || 12;
    return { size, width: words => measurer.measureText(String(words).replace(/\d/g, '0')).width };
}
function fit(words, room, width) {
    if (width(words) <= room) return words;
    let lo = 0, hi = words.length;
    while (lo < hi) {
        const mid = (lo + hi + 1) >> 1;
        if (width(words.slice(0, mid) + '…') <= room) lo = mid; else hi = mid - 1;
    }
    return lo > 0 ? words.slice(0, lo).trimEnd() + '…' : '';
}
function shownSeries(c) {
    const out = [];
    c.data.series.forEach((s, i) => { if (!c.hidden.has(s.name)) out.push({ s, i }); });
    return out;
}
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
            if (first === last) { first -= DAY / 2; last += DAY / 2; }
            const sx = c.rtl ? linear(first, last, x1 - pad, x0 + pad) : linear(first, last, x0 + pad, x1 - pad);
            xAxis = timeAxis(c, sx, first, last);
            catAt = j => (cats[j].x === null ? null : sx(cats[j].x));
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
    if (!across) under(lineUp(c, values.axis.ticks.map((t, k) => ({ at: values(t), words: values.text[k] })), Math.max(0, values.axis.ticks.indexOf(0))), 'chart-tick');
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
const MARKERS_UP_TO = 60;
const WIDEST_BAR = 48;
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
        const mid = a0 + Math.PI;
        const outer = `M${pt(r, a0)} A${round(r)} ${round(r)} 0 1 1 ${pt(r, mid)} A${round(r)} ${round(r)} 0 1 1 ${pt(r, a0)} Z`;
        if (!r0) return outer;
        return outer + ` M${pt(r0, a0)} A${round(r0)} ${round(r0)} 0 1 0 ${pt(r0, mid)} A${round(r0)} ${round(r0)} 0 1 0 ${pt(r0, a0)} Z`;
    }
    const large = a1 - a0 > Math.PI ? 1 : 0;
    if (!r0) return `M${round(cx)} ${round(cy)} L${pt(r, a0)} A${round(r)} ${round(r)} 0 ${large} 1 ${pt(r, a1)} Z`;
    return `M${pt(r, a0)} A${round(r)} ${round(r)} 0 ${large} 1 ${pt(r, a1)} L${pt(r0, a1)} A${round(r0)} ${round(r0)} 0 ${large} 0 ${pt(r0, a0)} Z`;
}
function limitWords(limit) {
    return [limit.name, limit.text].filter(Boolean).join(' ');
}
function placeOver(c, values, limits) {
    const m = c.measure, ends = [];
    return limits.map(limit => {
        const words = fit(limitWords(limit), c.size.w, m.width);
        const width = m.width(words), at = values(limit.v);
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
    const edge = 6;
    cats.forEach((cat, j) => {
        const cell = series.s.values[j];
        if (cell && cell.v !== null && cell.v >= 0) stages.push({ j, cat, v: cell.v, text: cell.text || c.format.value(cell.v) });
    });
    const most = Math.max(...stages.map(s => s.v)), first = stages[0].v;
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
function barred(c) { return c.type === 'column' || c.type === 'bar' || c.type === 'waterfall' || c.type === 'funnel'; }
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
        node('rect', { x: round(band.x), y: round(band.y), width: round(band.width), height: round(band.height), class: 'chart-band' }, under);
    }
    if (p.box) {
        node('rect', { x: round(p.box.x - 2), y: round(p.box.y - 2), width: round(p.box.w + 4), height: round(p.box.h + 4), rx: 3, class: 'chart-ring' }, layer);
        return;
    }
    node('path', { d: markerPath(p.shape, p.x, p.y, 4.5), class: 'chart-mark chart-marker chart-marker--active ' + toneClass(p.tone) }, layer);
    node('circle', { cx: round(p.x), cy: round(p.y), r: 8.5, class: 'chart-ring' }, layer);
}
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
    const z = window.sednaUi._.zoomOf(c.el);
    const px = ox + p.x * z, py = oy + p.y * z;
    const gap = 12;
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
    region.textContent = '';
    clearTimeout(c.saying);
    c.saying = setTimeout(() => { region.textContent = words; }, 30);
}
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
    c.patterns = patterned(c) ? new Map() : null;
    c.frame.toggleAttribute('data-chart-patterned', !!c.patterns);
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
    const marks = body.querySelector('.chart-marks');
    if (marks) body.insertBefore(c.underLayer, marks);
    c.focusLayer = node('g', { class: 'chart-focus' }, svg);
    c.drawn = true;
    const was = c.active;
    c.active = null;
    if (was) setActive(c, c.points.find(p => samePoint(p, was)) || null, c.keyed, true);
}
function schedule(c) {
    if (c.queued) return;
    c.queued = true;
    setTimeout(() => { if (c.queued && charts.has(c)) render(c); }, 0);
}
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
    new MutationObserver(() => { for (const c of charts) schedule(c); })
        .observe(document.documentElement, { attributes: true, attributeFilter: ['dir', 'lang'] });
    window.sednaUi._.onTheme(now => {
        for (const c of charts) if (patterned(c) !== !!c.patterns) { if (now) render(c); else schedule(c); }
    });
}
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
        frame: el.closest('[data-chart-frame]') || el,
    };
    for (const key of document.querySelectorAll('[data-chart-toggle][aria-pressed="false"]')) {
        if (window.sednaUi._.chartOf(key) === el) c.hidden.add(key.getAttribute('data-chart-toggle'));
    }
    el.__sednaChart = c;
    plot.__sednaChartOf = c;
    charts.add(c);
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
        get data() {
            return {
                categories: c.data.categories.map(cat => cat.label),
                series: c.data.series.map(s => ({ name: s.name, tone: s.tone, hidden: c.hidden.has(s.name), values: s.values.map(v => v.v) })),
                limits: c.data.limits.map(l => ({ name: l.name, tone: l.tone, value: l.v })),
            };
        },
        set(data) { c.given = data || null; render(c); return c.handle; },
        reset() { c.given = null; render(c); return c.handle; },
        toggle(name, shown) {
            const key = String(name);
            const on = shown === undefined ? c.hidden.has(key) : !!shown;
            if (on) c.hidden.delete(key); else c.hidden.add(key);
            render(c);
            return on;
        },
        redraw() { render(c); return c.handle; },
    };
    render(c);
    sizes.observe(plot);
    return c.handle;
}
function sweep() {
    for (const c of charts) {
        if (c.el.isConnected) continue;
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
export { attach, sweep };
