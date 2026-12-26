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
