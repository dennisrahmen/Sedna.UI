/* ── The JSON viewer's front door (data-json-view) ────────────────────────────
   Every page loads this; few of them show JSON. So this part is small and reads nothing:
   it finds the app's `[data-json-view]` elements and imports the viewer's module —
   Sedna.UI.json-view.js, beside this file — the first time one of them is about to be seen.

     <div class="json-view" data-json-view data-json-view-label="Order ORD-4209">
       <pre>{ "number": "ORD-4209", "priority": 3 }</pre>
     </div>

   Finding them, starting one near the viewport (or at once with `data-json-view-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js). Until then, and without it, the `<pre>` shows.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'json-view',
        selector: '[data-json-view]',
        module: 'Sedna.UI.json-view.js',
        eager: 'data-json-view-eager'
    });

})(window.sednaUi);
