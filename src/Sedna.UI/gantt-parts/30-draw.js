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
