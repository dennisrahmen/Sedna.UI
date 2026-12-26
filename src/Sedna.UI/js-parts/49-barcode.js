/* ── The barcode's front door (data-barcode) ──────────────────────────────────
   Every page loads this; few of them show a barcode. So this part is small and holds no
   encoder: it finds the app's `[data-barcode]` elements and imports the barcode module —
   Sedna.UI.barcode.js, beside this file — the first time one of them is about to be seen.

     <span class="barcode" data-barcode="PK-2026-004711" aria-label="Barcode of parcel PK-2026-004711"></span>

   Finding them, starting one near the viewport (or at once with `data-barcode-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js). This part gives a barcode its role the moment
   it is found, so the app's `aria-label` names an image even before the bars arrive.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'barcode',
        selector: '[data-barcode]',
        module: 'Sedna.UI.barcode.js',
        eager: 'data-barcode-eager',
        found: function (el) {
            if (!el.hasAttribute('role')) el.setAttribute('role', 'img');
        }
    });

})(window.sednaUi);
