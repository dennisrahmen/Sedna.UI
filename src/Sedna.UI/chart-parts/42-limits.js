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
