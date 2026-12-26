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
