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
