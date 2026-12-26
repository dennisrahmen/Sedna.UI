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
