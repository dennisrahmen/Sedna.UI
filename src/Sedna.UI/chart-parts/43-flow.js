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
