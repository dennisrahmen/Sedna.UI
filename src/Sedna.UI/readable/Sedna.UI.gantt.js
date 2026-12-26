/* ═══════════════════════════════════════════════════════════════════════════
   GENERATED FILE — DO NOT EDIT.

   Built by build/bundle-js.sh from src/Sedna.UI/gantt-parts/. Edit the part
   that owns the behaviour and re-run that script; a guard test fails the build
   if this file and the parts disagree. Adding a part needs no change here —
   the directory is the source of truth.

   Contents, in load order:
     10-days.js
     20-plan.js
     30-draw.js
     50-edit.js
     60-gantt.js
     99-exports.js
   ═══════════════════════════════════════════════════════════════════════════ */

/* ── 10-days.js ──────────────────────────────────────────────── */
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

/* ── 20-plan.js ──────────────────────────────────────────────── */
/* ── The plan, read from the app's table ──────────────────────────────────────
   A row with `data-gantt-task` is a task:

     data-gantt-start, data-gantt-end   its first and its last day, as 2026-03-09
     data-gantt-progress                how much is done, 0 to 100
     data-gantt-after                   the tasks it waits for, apart by spaces
     data-gantt-kind                    `milestone` for a day, `group` for a stretch over others
     data-gantt-tone                    the bar's tone
     data-gantt-locked                  the reader cannot move this one

   A change the reader made is held over the row's own values until the app has rendered it.
   ─────────────────────────────────────────────────────────────────────────── */

/* How long a change is shown while the app stores it. */
const HOLD = 3000;

function textOf(task) { return [task.start, task.end, task.progress].join('/'); }

function readTasks(g) {
    const tasks = new Map();
    for (const row of g.table.querySelectorAll('tr[data-gantt-task]')) {
        const id = row.getAttribute('data-gantt-task');
        const start = dayOf(row.getAttribute('data-gantt-start'));
        if (start === null || tasks.has(id) || !row.getClientRects().length) continue;
        const kind = row.getAttribute('data-gantt-kind');
        const progress = row.hasAttribute('data-gantt-progress') ? Number(row.getAttribute('data-gantt-progress')) : NaN;
        const task = {
            id, row, kind, start,
            end: kind === 'milestone' ? start : Math.max(start, dayOf(row.getAttribute('data-gantt-end')) ?? start),
            progress: kind === 'milestone' || !(progress >= 0) ? null : Math.min(100, progress),
            after: (row.getAttribute('data-gantt-after') || '').split(/\s+/).filter(Boolean),
            tone: row.getAttribute('data-gantt-tone'),
            locked: kind === 'group' || row.hasAttribute('data-gantt-locked'),
        };
        const held = g.held.get(id);
        if (held) {
            // The row still says an earlier change: the app is on its way to the last one.
            const now = textOf(task), last = held.said[held.said.length - 1];
            if (now !== last && held.said.includes(now)) Object.assign(task, held.values);
            else g.held.delete(id);
        }
        tasks.set(id, task);
    }
    return tasks;
}

/* Whether `id` waits for `other`, straight or through others. */
function waitsFor(tasks, id, other) {
    const open = [id], seen = new Set();
    while (open.length) {
        const at = open.pop();
        if (at === other) return true;
        if (seen.has(at)) continue;
        seen.add(at);
        const task = tasks.get(at);
        if (task) open.push(...task.after);
    }
    return false;
}

/* The days the chart runs over: what the app says, else the tasks with room on both sides. */
function rangeOf(g, tasks, scale) {
    let from = Infinity, to = -Infinity;
    for (const t of tasks.values()) { from = Math.min(from, t.start); to = Math.max(to, t.end); }
    from = Math.min(from, dayOf(g.el.getAttribute('data-gantt-from')) ?? from - 7);
    to = Math.max(to, dayOf(g.el.getAttribute('data-gantt-to')) ?? to + 7);
    const unit = scale === 'month' ? monthOf : weekOf;
    return [unit(from, 0), unit(to, 1) - 1];
}

/* ── 30-draw.js ──────────────────────────────────────────────── */
/* ── Drawing ──────────────────────────────────────────────────────────────────
   The chart stands beside the app's table in one scroller, each bar level with its row.
   A place along the time axis is `inset-inline-start` in pixels, so a page written from
   right to left runs from right to left; the links' drawing is mirrored by the stylesheet.
   ─────────────────────────────────────────────────────────────────────────── */
const SVG_NS = 'http://www.w3.org/2000/svg';
const TONES = ['gantt-bar--brand', 'gantt-bar--go', 'gantt-bar--warn', 'gantt-bar--danger', 'gantt-bar--info',
    'gantt-bar--secret', 'gantt-bar--cyan', 'gantt-bar--orange', 'gantt-bar--teal'];

function part(name, into, tag) {
    const el = document.createElement(tag || 'span');
    el.className = name;
    if (into) into.append(el);
    return el;
}

function along(el, start, size) {
    el.style.insetInlineStart = `${start}px`;
    if (size !== undefined) el.style.inlineSize = `${size}px`;
}

/* An element's box in the plan's own pixels, which its styles are written in. Under a CSS zoom,
   as in a kiosk frame, those are not the viewport's. */
function boxOf(g, el) {
    const r = el.getBoundingClientRect(), z = g.zoom;
    return { left: r.left / z, right: r.right / z, top: r.top / z, width: r.width / z, height: r.height / z };
}

function scaleOf(g) {
    const s = g.el.getAttribute('data-gantt-scale');
    return Object.hasOwn(SCALES, s) ? s : 'week';
}

function editable(g) { return g.el.hasAttribute('data-gantt-edit'); }

/* Where a task's bar starts and ends, in pixels. A milestone stands in the middle of its day. */
function placeOf(g, t) {
    const x = (t.start - g.from) * g.day;
    if (t.kind !== 'milestone') return [x, (t.end - t.start + 1) * g.day];
    const size = g.mark;
    return [x + (g.day - size) / 2, size];
}

function drawHead(g, scale) {
    const head = part('gantt-head');
    const { above, below } = SCALES[scale];
    [above, below].forEach((unit, i) => {
        const write = writer(g.el, unit.format), row = part(i ? 'gantt-units' : 'gantt-spans', head);
        for (let day = unit.first(g.from, 0); day <= g.to;) {
            const next = unit.first(day, 1), from = Math.max(day, g.from);
            const cell = part('gantt-unit', row);
            along(cell, (from - g.from) * g.day, (Math.min(next - 1, g.to) - from + 1) * g.day);
            part('gantt-unit-name', cell).textContent = write(day);
            day = next;
        }
    });
    return head;
}

function drawGrid(g, scale) {
    const grid = part('gantt-grid');
    const { below } = SCALES[scale];
    for (let day = below.first(g.from, 1); day <= g.to; day = below.first(day, 1)) along(part('gantt-line', grid), (day - g.from) * g.day);
    if (scale !== 'month') {
        const off = (g.el.getAttribute('data-gantt-off') ?? '6 0').split(/\s+/).filter(Boolean).map(Number);
        for (let day = g.from; day <= g.to; day++) {
            if (!off.includes(weekdayOf(day))) continue;
            const first = day;
            while (day < g.to && off.includes(weekdayOf(day + 1))) day++;
            along(part('gantt-off', grid), (first - g.from) * g.day, (day - first + 1) * g.day);
        }
    }
    const now = new Date();
    const today = dayOf(g.el.getAttribute('data-gantt-today')) ?? Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()) / DAY;
    g.today = today >= g.from && today <= g.to ? today : null;
    if (g.today !== null) along(part('gantt-today', grid), (today - g.from + 0.5) * g.day);
    return grid;
}

function newBar(g, id) {
    const line = part('gantt-row', null, 'div'), bar = part('gantt-bar', line, 'div');
    bar.setAttribute('role', 'button');
    bar.__sednaGanttTask = id;
    part('gantt-done', bar);
    for (const edge of ['start', 'end']) part('gantt-grip', bar).setAttribute('data-gantt-edge', edge);
    part('gantt-knob', bar);
    part('gantt-port', bar);
    return { line, bar };
}

/* Puts one bar where its task is: on every drawing, and on every step of a drag. */
function placeBar(g, t) {
    const { bar } = g.bars.get(t.id), [x, size] = placeOf(g, t);
    along(bar, x, size);
    bar.style.setProperty('--gantt-progress', `${t.progress || 0}%`);
    bar.toggleAttribute('data-gantt-small', size < 28);
}

/* The lines from each task to those that wait for it: out at its end, down between the rows, in at the start. */
function drawLinks(g) {
    g.links.replaceChildren();
    const drawn = (d, name, late) => {
        const path = document.createElementNS(SVG_NS, 'path');
        path.setAttribute('d', d);
        path.setAttribute('class', name);
        if (late) path.setAttribute('data-gantt-late', '');
        g.links.append(path);
    };
    for (const t of g.tasks.values()) {
        for (const id of t.after) {
            const from = g.tasks.get(id);
            if (!from) continue;
            const [ax, aw] = placeOf(g, from), [bx] = placeOf(g, t);
            const a = g.bars.get(id), b = g.bars.get(t.id);
            const x1 = ax + aw, y1 = a.middle, x2 = bx - 1, y2 = b.middle, gap = 10;
            const late = t.start < from.end || (t.start === from.end && t.kind !== 'milestone' && from.kind !== 'milestone');
            const turn = b.top > a.top ? b.top : b.bottom;
            drawn(x2 - x1 >= gap + 6
                ? `M${x1} ${y1}H${x1 + gap}V${y2}H${x2 - 5}`
                : `M${x1} ${y1}H${x1 + gap}V${turn}H${x2 - gap - 4}V${y2}H${x2 - 5}`, 'gantt-link', late);
            drawn(`M${x2} ${y2}l-7 -4v8z`, 'gantt-arrow', late);
        }
    }
}

/* The words of a row, as the bar's name. */
function nameOf(row) {
    return Array.from(row.cells, c => c.textContent.replace(/\s+/g, ' ').trim()).filter(Boolean).join(', ');
}

function draw(g) {
    const { el, chart, table } = g, scale = scaleOf(g);
    g.zoom = window.sednaUi._.zoomOf(el);
    const seen = g.day ? { day: g.from + Math.abs(el.scrollLeft) / g.day, scale: g.scale } : null;
    g.tasks = readTasks(g);
    el.setAttribute('data-gantt-state', g.tasks.size ? 'ready' : 'empty');
    if (!g.tasks.size) {
        g.bars.clear();
        chart.replaceChildren();
        return;
    }
    // The chart's name and what it is to a screen reader.
    chart.setAttribute('role', 'application');
    chart.setAttribute('aria-label', el.getAttribute('data-gantt-label') || nameOf(table.rows[0]));

    [g.from, g.to] = rangeOf(g, g.tasks, scale);
    // How wide a day is comes from the stylesheet, in whatever unit it is written.
    chart.style.inlineSize = 'calc(var(--gantt-day) * 100)';
    g.day = boxOf(g, chart).width / 100;
    g.scale = scale;
    const list = boxOf(g, table);
    el.style.setProperty('--gantt-list-size', `${list.width}px`);
    g.to = Math.max(g.to, g.from + Math.ceil((el.clientWidth - list.width) / g.day) - 1);
    chart.style.inlineSize = `${(g.to - g.from + 1) * g.day}px`;
    chart.style.blockSize = `${list.height}px`;
    chart.style.setProperty('--gantt-head-size', `${table.tHead ? boxOf(g, table.tHead).height : 0}px`);
    g.mark = parseFloat(getComputedStyle(chart).getPropertyValue('font-size')) || 16;

    const head = drawHead(g, scale), grid = drawGrid(g, scale);
    [head, grid, g.links].forEach(p => p.setAttribute('aria-hidden', 'true'));
    if (g.head) { g.head.replaceWith(head); g.grid.replaceWith(grid); } else chart.append(grid, g.links, head);
    [g.head, g.grid] = [head, grid];

    for (const [id, bar] of g.bars) if (!g.tasks.has(id)) { bar.line.remove(); g.bars.delete(id); }
    if (!g.tasks.has(g.current)) g.current = g.tasks.keys().next().value;
    const focused = chart.contains(document.activeElement) ? document.activeElement : null;
    let before = g.links;
    for (const t of g.tasks.values()) {
        let b = g.bars.get(t.id);
        if (!b) g.bars.set(t.id, b = newBar(g, t.id));
        // Moved only when it is out of its order, so the focus stays on it.
        if (before.nextElementSibling !== b.line) before.after(b.line);
        before = b.line;
        const box = boxOf(g, t.row);
        b.top = box.top - list.top;
        b.bottom = b.top + box.height;
        b.middle = Math.round(b.top + box.height / 2);
        b.line.style.insetBlockStart = `${b.top}px`;
        b.line.style.blockSize = `${box.height}px`;
        b.bar.className = 'gantt-bar' + (t.kind === 'milestone' ? ' gantt-bar--milestone' : t.kind === 'group' ? ' gantt-bar--group' : '')
            + (TONES.includes(`gantt-bar--${t.tone}`) ? ` gantt-bar--${t.tone}` : '');
        b.bar.toggleAttribute('data-gantt-fixed', !editable(g) || t.locked);
        b.bar.toggleAttribute('data-gantt-linkable', editable(g) && t.kind !== 'group');
        b.bar.toggleAttribute('data-gantt-measured', t.progress !== null);
        b.bar.setAttribute('aria-label', nameOf(t.row));
        b.bar.tabIndex = t.id === g.current ? 0 : -1;
        placeBar(g, t);
    }
    if (focused && focused.isConnected && document.activeElement !== focused) focused.focus({ preventScroll: true });
    drawLinks(g);

    // The same day stays at the edge when the days before it, or their width, change.
    if (!seen) showDay(g, g.today ?? Math.min(...Array.from(g.tasks.values(), t => t.start)), 'auto');
    else if (seen.scale !== scale) showDay(g, seen.day, 'auto', 0);
    else el.scrollLeft = sideOf(g) * (seen.day - g.from) * g.day;
}

/* 1 where the page runs from left to right, else -1: the sign of a scroll and of a pointer's way. */
function sideOf(g) { return getComputedStyle(g.el).direction === 'rtl' ? -1 : 1; }

/* Scrolls until a day is a quarter of the way in, or `at` of it. */
function showDay(g, day, behavior, at) {
    const room = g.el.clientWidth - boxOf(g, g.table).width;
    g.el.scrollTo({ left: sideOf(g) * Math.max(0, (day - g.from) * g.day - room * (at ?? 0.25)), behavior });
}

/* ── 50-edit.js ──────────────────────────────────────────────── */
/* ── Moving, resizing, progress and links ─────────────────────────────────────
   With `data-gantt-edit` a bar is dragged to other days, by an edge to other first and last
   days, by the knob under it to another progress; and the point after its end is drawn to the
   task that waits for it. The same is done from the keyboard and by the app's buttons.

   Nothing is stored here: `sedna-gantt-change` carries the task's days and progress and
   `sedna-gantt-link` the two tasks, and the app renders the row with them. Until it does, the
   change is held in the chart, for a while.
   ─────────────────────────────────────────────────────────────────────────── */
function send(g, type, detail) {
    g.el.dispatchEvent(new CustomEvent(type, { bubbles: true, detail }));
}

function frameOf(g) { return g.el.closest('[data-gantt-frame]') || g.el; }

/* The app's sentence for what was done, for a reader who cannot see the bar move. */
function say(g, name, words) {
    const live = frameOf(g).querySelector(`[${name}]`);
    if (live) live.textContent = live.getAttribute(name).replace(/\{([a-z]+)\}/g, (all, k) => (Object.hasOwn(words, k) ? words[k] : all));
}

function shortName(t) { return t.row.cells[0].textContent.replace(/\s+/g, ' ').trim(); }

/* The task with some of its values changed, kept inside what a task can be. */
function changed(t, by) {
    let { start, end, progress } = t;
    if (by.move) { start += by.move; end += by.move; }
    if (t.kind !== 'milestone') {
        if (by.start) start = Math.min(end, start + by.start);
        if (by.end) end = Math.max(start, end + by.end);
    }
    if (by.progress !== undefined && progress !== null) progress = Math.max(0, Math.min(100, by.progress));
    return { start, end, progress };
}

/* The change is done: it is held, said, and sent to the app. */
function commit(g, before, values) {
    const t = { ...before, ...values };
    if (textOf(t) === textOf(before)) return;
    const held = g.held.get(t.id) || { said: [textOf(before)] };
    held.said.push(textOf(t));
    held.values = values;
    clearTimeout(held.timer);
    held.timer = setTimeout(() => {
        if (g.held.get(t.id) !== held) return;
        g.held.delete(t.id);
        if (!g.disposed && !g.drag) draw(g);
    }, HOLD);
    g.held.set(t.id, held);
    draw(g);
    const write = writer(g.el, { day: 'numeric', month: 'long' });
    say(g, 'data-gantt-announce', { task: shortName(t), start: write(t.start), end: write(t.end), progress: t.progress ?? 0 });
    send(g, 'sedna-gantt-change', { task: t.id, start: isoOf(t.start), end: isoOf(t.end), progress: t.progress === null ? null : Math.round(t.progress) });
}

function canLink(g, from, to) {
    const a = g.tasks.get(from), b = g.tasks.get(to);
    if (!a || !b || from === to || a.kind === 'group' || b.kind === 'group') return false;
    // Drawing a link again takes it away; one that closes a circle is refused.
    return b.after.includes(from) || !waitsFor(g.tasks, from, to);
}

function link(g, from, to) {
    if (!canLink(g, from, to)) return;
    const a = g.tasks.get(from), b = g.tasks.get(to), linked = !b.after.includes(from);
    say(g, linked ? 'data-gantt-announce-link' : 'data-gantt-announce-unlink', { from: shortName(a), to: shortName(b) });
    send(g, 'sedna-gantt-link', { from, to, linked });
}

/* Choosing the task that waits for `from`, by key or by a press on its bar. */
function linking(g, from) {
    g.linkFrom = from;
    g.el.toggleAttribute('data-gantt-linking', from !== null);
    for (const [id, b] of g.bars) {
        b.bar.toggleAttribute('data-gantt-source', id === from);
        b.bar.toggleAttribute('data-gantt-refused', from !== null && id !== from && !canLink(g, from, id));
    }
}

function setCurrent(g, id, focus) {
    const old = g.bars.get(g.current), now = g.bars.get(id);
    if (!now) return;
    if (old) old.bar.tabIndex = -1;
    now.bar.tabIndex = 0;
    g.current = id;
    if (focus) now.bar.focus();
}

/* One step for a key or a button. Returns whether there was one to do. */
function act(g, name) {
    const t = g.tasks.get(g.current);
    if (name === 'today') { if (g.today !== null) showDay(g, g.today, 'auto'); return true; }
    if (!t || !editable(g)) return false;
    if (name === 'link') {
        if (t.kind === 'group') return false;
        if (g.linkFrom !== null) linking(g, null);
        else linking(g, t.id);
        return true;
    }
    if (t.locked) return false;
    const by = {
        earlier: { move: -1 }, later: { move: 1 }, longer: { end: 1 }, shorter: { end: -1 },
        more: { progress: (t.progress || 0) + 5 }, less: { progress: (t.progress || 0) - 5 },
    };
    if (!Object.hasOwn(by, name)) return false;
    commit(g, t, changed(t, by[name]));
    return true;
}

function key(g, e) {
    if (e.ctrlKey || e.metaKey || e.altKey || !e.target.closest('.gantt-bar')) return;
    const ids = Array.from(g.tasks.keys()), at = ids.indexOf(g.current);
    const go = { ArrowUp: at - 1, ArrowDown: at + 1, Home: 0, End: ids.length - 1 };
    if (e.key === 'Escape') {
        if (!g.drag && g.linkFrom === null) return;
        if (g.drag) cancel(g);
        else { const from = g.linkFrom; linking(g, null); setCurrent(g, from, true); }
    } else if (Object.hasOwn(go, e.key)) setCurrent(g, ids[Math.max(0, Math.min(ids.length - 1, go[e.key]))], true);
    else if (e.key === 'Enter' || e.key === ' ') press(g, g.current);
    else {
        const right = e.key === 'ArrowRight', way = right || e.key === 'ArrowLeft' ? right === (sideOf(g) > 0) : null;
        const name = way !== null ? (e.shiftKey ? (way ? 'longer' : 'shorter') : (way ? 'later' : 'earlier'))
            : e.key === '+' || e.key === '=' ? 'more' : e.key === '-' ? 'less' : e.key.toLowerCase() === 'l' ? 'link' : null;
        if (!name || !act(g, name)) return;
    }
    // A key used here is not also a dialog's Escape or the page's scroll.
    e.preventDefault();
    e.stopPropagation();
}

/* A bar was pressed: the end of a link being drawn, else the app's to open. */
function press(g, id) {
    if (g.linkFrom === null) { send(g, 'sedna-gantt-select', { task: id }); return; }
    if (id === g.linkFrom) { linking(g, null); return; }
    if (!canLink(g, g.linkFrom, id)) return;
    const from = g.linkFrom;
    linking(g, null);
    link(g, from, id);
}

/* ── The pointer ── */

function down(g, e) {
    const bar = e.target.closest('.gantt-bar');
    if (!bar || !bar.isConnected || g.drag || !e.isPrimary || e.button !== 0) return;
    const id = bar.__sednaGanttTask, t = g.tasks.get(id), focused = document.activeElement === bar;
    g.pressed = null;
    setCurrent(g, id, false);
    if (!t || !editable(g) || g.linkFrom !== null) return;
    // A finger scrolls the plan, and moves the bar it has chosen.
    if (e.pointerType === 'touch' && !focused) return;
    const at = e.target;
    const mode = at.classList.contains('gantt-port') ? 'link' : t.locked ? null
        : at.classList.contains('gantt-knob') ? 'progress'
        : at.classList.contains('gantt-grip') ? at.getAttribute('data-gantt-edge') : 'move';
    if (!mode) return;
    bar.focus({ preventScroll: true });
    e.preventDefault();
    g.zoom = window.sednaUi._.zoomOf(g.el);
    try { bar.setPointerCapture(e.pointerId); } catch (x) { /* followed without capture */ }
    g.drag = { id: e.pointerId, bar, mode, before: { ...t }, values: null, x: e.clientX / g.zoom, y: e.clientY / g.zoom, from: e.clientX / g.zoom, scroll: g.el.scrollLeft, moved: false, frame: 0, over: null };
}

function move(g, e) {
    const d = g.drag;
    if (!d || e.pointerId !== d.id) return;
    [d.x, d.y] = [e.clientX / g.zoom, e.clientY / g.zoom];
    if (!d.moved) {
        if (Math.abs(d.x - d.from) < 4 && d.mode !== 'link') return;
        d.moved = true;
        g.el.setAttribute('data-gantt-dragging', d.mode);
        d.bar.setAttribute('data-gantt-held', '');
        roll(g);
    }
    follow(g);
}

/* Shows what letting go here would do. */
function follow(g) {
    const d = g.drag, side = sideOf(g);
    if (d.mode === 'link') { aim(g); return; }
    const px = side * (d.x - d.from + g.el.scrollLeft - d.scroll);
    if (d.mode === 'progress') {
        const [x, size] = placeOf(g, d.before), box = boxOf(g, g.chart);
        const at = side > 0 ? d.x - box.left : box.right - d.x;
        d.values = changed(d.before, { progress: Math.round((at - x) / size * 20) * 5 });
    } else {
        let days = Math.round(px / g.day);
        // Not past the days that are drawn.
        if (d.mode !== 'end') days = Math.max(days, g.from - d.before.start);
        if (d.mode !== 'start') days = Math.min(days, g.to - d.before.end);
        d.values = changed(d.before, { [d.mode]: days });
    }
    const t = Object.assign(g.tasks.get(d.before.id), d.values);
    placeBar(g, t);
    drawLinks(g);
    if (!g.tip) g.tip = part('gantt-tip', g.chart);
    g.tip.setAttribute('aria-hidden', 'true');
    const write = writer(g.el, { day: 'numeric', month: 'short' });
    g.tip.textContent = d.mode === 'progress' ? new Intl.NumberFormat(undefined, { style: 'percent' }).format(t.progress / 100)
        : t.start === t.end ? write(t.start) : `${write(t.start)} – ${write(t.end)}`;
    along(g.tip, placeOf(g, t)[0]);
    g.tip.style.insetBlockStart = `${g.bars.get(t.id).bottom}px`;
}

/* A link on its way to the task under the pointer. */
function aim(g) {
    const d = g.drag, box = boxOf(g, g.chart), from = d.before;
    const [x, size] = placeOf(g, from), y = g.bars.get(from.id).middle;
    const at = sideOf(g) > 0 ? d.x - box.left : box.right - d.x;
    if (!d.line) {
        d.line = document.createElementNS(SVG_NS, 'path');
        d.line.setAttribute('class', 'gantt-link gantt-link--drawn');
        g.links.append(d.line);
    }
    d.line.setAttribute('d', `M${x + size} ${y}L${at} ${d.y - box.top}`);
    const under = document.elementFromPoint(d.x * g.zoom, d.y * g.zoom), row = under && under.closest('.gantt-row');
    const bar = row && g.chart.contains(row) ? row.querySelector('.gantt-bar') : null;
    const over = bar && canLink(g, from.id, bar.__sednaGanttTask) ? bar : null;
    if (over === d.over) return;
    if (d.over) d.over.removeAttribute('data-gantt-over');
    if (over) over.setAttribute('data-gantt-over', '');
    d.over = over;
}

/* Near an edge of what is seen, a drag scrolls the plan along. */
function roll(g) {
    const d = g.drag;
    if (!d) return;
    d.frame = requestAnimationFrame(() => roll(g));
    const box = boxOf(g, g.el), list = boxOf(g, g.table).width, ltr = sideOf(g) > 0;
    const left = box.left + (ltr ? list : 0), right = box.right - (ltr ? 0 : list), before = g.el.scrollLeft;
    if (d.x > right - 24) g.el.scrollLeft += 8;
    else if (d.x < left + 24) g.el.scrollLeft -= 8;
    if (g.el.scrollLeft !== before) follow(g);
}

function letGo(g) {
    const d = g.drag;
    g.drag = null;
    cancelAnimationFrame(d.frame);
    g.el.removeAttribute('data-gantt-dragging');
    d.bar.removeAttribute('data-gantt-held');
    if (d.over) d.over.removeAttribute('data-gantt-over');
    if (d.line) d.line.remove();
    if (g.tip) { g.tip.remove(); g.tip = null; }
    return d;
}

function cancel(g) {
    letGo(g);
    draw(g);
}

function up(g, e) {
    if (!g.drag || e.pointerId !== g.drag.id) return;
    const d = letGo(g);
    // The click that follows a drag is the end of it, not a press.
    g.pressed = d.moved ? d.bar : null;
    if (d.mode === 'link') { if (d.over) link(g, d.before.id, d.over.__sednaGanttTask); } else if (d.moved && d.values) {
        Object.assign(g.tasks.get(d.before.id), { start: d.before.start, end: d.before.end, progress: d.before.progress });
        commit(g, d.before, d.values);
    }
    if (g.stale) draw(g);
}

function click(g, e) {
    const bar = e.target.closest('.gantt-bar'), dragged = g.pressed;
    g.pressed = null;
    if (!bar || dragged || !g.tasks.has(bar.__sednaGanttTask)) return;
    setCurrent(g, bar.__sednaGanttTask, true);
    if (!e.target.classList.contains('gantt-port')) press(g, bar.__sednaGanttTask);
    else act(g, 'link');
}

/* ── 60-gantt.js ──────────────────────────────────────────────── */
/* ── A Gantt chart on the page ────────────────────────────────────────────────
   `attach` starts one on the app's `[data-gantt]`: it reads the table inside and draws the
   chart beside it. The table is watched, so a render that changes a row, or the attributes on
   the element, draws again; a drag in hand is finished first.
   ─────────────────────────────────────────────────────────────────────────── */
const charts = new Set();
const FOLLOWED = ['data-gantt-scale', 'data-gantt-edit', 'data-gantt-today', 'data-gantt-from', 'data-gantt-to', 'data-gantt-off', 'data-gantt-label', 'dir', 'lang'];

/* Draws once for all that changed since the last frame. */
function redraw(g) {
    if (g.queued) return;
    g.queued = requestAnimationFrame(() => {
        g.queued = 0;
        if (g.disposed) return;
        if (g.drag) { g.stale = true; return; }
        g.stale = false;
        draw(g);
    });
}

/* What the app has just rendered is drawn before the reader's next step, not a frame after it:
   a step is worked out from the plan as it is. */
function catchUp(g) {
    if (!g.queued || g.drag) return;
    cancelAnimationFrame(g.queued);
    g.queued = 0;
    g.stale = false;
    draw(g);
}

let delegated = false;
function delegate() {
    if (delegated) return;
    delegated = true;
    document.addEventListener('click', e => {
        const button = e.target instanceof Element ? e.target.closest('[data-gantt-action]') : null;
        const frame = button && button.closest('[data-gantt-frame]'), el = frame && frame.querySelector('[data-gantt]');
        const g = el && el.__sednaGantt;
        if (!g || button.disabled || button.getAttribute('aria-disabled') === 'true') return;
        catchUp(g);
        if (act(g, button.getAttribute('data-gantt-action')) && g.linkFrom !== null) setCurrent(g, g.current, true);
    });
}

/* Starts a chart on an element the app wrote. Returns its handle, or null when it holds no table. */
function attach(el) {
    if (el.__sednaGantt) return el.__sednaGantt.handle;
    const table = el.querySelector('table');
    if (!table) {
        el.setAttribute('data-gantt-state', 'error');
        console.warn('Sedna.UI gantt: a [data-gantt] needs a <table> with a tr[data-gantt-task] for each task.');
        return null;
    }
    delegate();
    const chart = part('gantt-chart', el, 'div'), links = document.createElementNS(SVG_NS, 'svg');
    links.setAttribute('class', 'gantt-links');
    const g = {
        el, table, chart, links, tasks: new Map(), bars: new Map(), held: new Map(), current: null, linkFrom: null,
        drag: null, day: 0, zoom: 1, cleanups: [], disposed: false,
        handle: {
            element: el,
            /** Scrolls to today, when the plan reaches it. */
            showToday() { act(g, 'today'); },
        },
    };
    el.__sednaGantt = g;
    charts.add(g);
    draw(g);

    const on = (target, type, fn) => target.addEventListener(type, e => fn(g, e));
    const step = fn => (c, e) => { catchUp(c); fn(c, e); };
    on(chart, 'pointerdown', step(down));
    on(chart, 'pointermove', move);
    on(chart, 'pointerup', up);
    on(chart, 'pointercancel', (c, e) => { if (c.drag && e.pointerId === c.drag.id) cancel(c); });
    on(chart, 'click', step(click));
    // A screen reader puts the focus on any bar, not only the one Tab reaches.
    on(chart, 'focusin', (c, e) => { const bar = e.target.closest('.gantt-bar'); if (bar) setCurrent(c, bar.__sednaGanttTask, false); });
    on(chart, 'keydown', step(key));

    const rows = new MutationObserver(() => redraw(g));
    rows.observe(table, { childList: true, subtree: true, characterData: true, attributes: true });
    rows.observe(el, { attributes: true, attributeFilter: FOLLOWED });
    const size = new ResizeObserver(() => redraw(g));
    size.observe(table);
    size.observe(el);
    g.cleanups.push(() => rows.disconnect(), () => size.disconnect());
    return g.handle;
}

/* Disposes every chart whose element is no longer in the document. */
function sweep() {
    for (const g of charts) {
        if (g.el.isConnected) continue;
        charts.delete(g);
        g.disposed = true;
        cancelAnimationFrame(g.queued);
        if (g.drag) letGo(g);
        for (const held of g.held.values()) clearTimeout(held.timer);
        g.cleanups.forEach(fn => fn());
        g.chart.remove();
        g.el.removeAttribute('data-gantt-state');
        delete g.el.__sednaGantt;
    }
}

/* ── 99-exports.js ──────────────────────────────────────────────── */
/* ── The module's surface ─────────────────────────────────────────────────────
   Only the front door in Sedna.UI.js imports this module, and it calls these two.
   ─────────────────────────────────────────────────────────────────────────── */
export { attach, sweep };

