/* ── The Gantt chart's front door (data-gantt) ────────────────────────────────
   Every page loads this; few of them show a plan. So this part is small and draws nothing:
   it finds the app's `[data-gantt]` elements and imports the chart's module —
   Sedna.UI.gantt.js, beside this file — the first time one of them is about to be seen.

     <div class="gantt" data-gantt data-gantt-label="Warehouse move">
       <table class="table">…one <tr data-gantt-task="…" data-gantt-start="…" data-gantt-end="…"> per task…</table>
     </div>

   Finding them, starting one near the viewport (or at once with `data-gantt-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js). Until then, and without it, the table shows.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'gantt',
        selector: '[data-gantt]',
        module: 'Sedna.UI.gantt.js',
        eager: 'data-gantt-eager'
    });

})(window.sednaUi);
