/* ── Days and the time scale ──────────────────────────────────────────────────
   A plan is in whole days. A day is a number, the days since 1970, so moving a task is an
   addition and no clock change or time zone can shift it.
   ─────────────────────────────────────────────────────────────────────────── */
const DAY = 86400000;

/* '2026-03-09' as a day, or null for what is not a date. */
function dayOf(text) {
    const m = /^(\d{4})-(\d\d)-(\d\d)/.exec(text || '');
    if (!m) return null;
    const d = Date.UTC(+m[1], m[2] - 1, +m[3]) / DAY;
    return isoOf(d) === m[0] ? d : null;
}

function isoOf(day) { return new Date(day * DAY).toISOString().slice(0, 10); }

/* 0 is Sunday, as Date counts. 1970 began on a Thursday. */
function weekdayOf(day) { return ((day + 4) % 7 + 7) % 7; }

/* The first day of the month `add` months after the one `day` is in. */
function monthOf(day, add) {
    const d = new Date(day * DAY);
    return Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + add, 1) / DAY;
}
function yearOf(day, add) { return Date.UTC(new Date(day * DAY).getUTCFullYear() + add, 0, 1) / DAY; }
function weekOf(day, add) { return day - (weekdayOf(day) + 6) % 7 + add * 7; }

/* The two rows of the head: how each finds its next first day, and how it is written. */
const MONTH_YEAR = { first: monthOf, format: { month: 'long', year: 'numeric' } };
const SCALES = {
    day: { above: MONTH_YEAR, below: { first: (d, add) => d + add, format: 'day' } },
    week: { above: MONTH_YEAR, below: { first: weekOf, format: 'day' } },
    month: { above: { first: yearOf, format: { year: 'numeric' } }, below: { first: monthOf, format: { month: 'short' } } },
};

function languageOf(el) {
    const holder = el.closest('[lang]');
    return (holder && holder.getAttribute('lang')) || document.documentElement.lang || undefined;
}

/* Writes a day in the page's language. A language tag the browser refuses gives the reader's own. */
function writer(el, format) {
    if (format === 'day') return day => String(new Date(day * DAY).getUTCDate());
    const options = { ...format, timeZone: 'UTC' };
    let f;
    try { f = new Intl.DateTimeFormat(languageOf(el), options); } catch (e) { f = new Intl.DateTimeFormat(undefined, options); }
    return day => f.format(day * DAY);
}
