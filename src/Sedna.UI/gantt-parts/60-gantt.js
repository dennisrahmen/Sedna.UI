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
