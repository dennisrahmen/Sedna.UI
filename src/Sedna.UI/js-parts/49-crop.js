/* ── The picture crop's front door (data-crop) ────────────────────────────────
   Every page loads this; few of them crop a picture. So this part is small and draws
   nothing: it finds the app's `[data-crop]` elements and imports the crop module —
   Sedna.UI.crop.js, beside this file — the first time one of them is about to be seen.

     <div class="form-crop" data-crop data-crop-ratio="1">
       <div class="form-crop-stage" data-crop-stage>
         <img src="…" alt="The picture you chose">
         <div class="form-crop-frame" data-crop-frame aria-label="Part of the picture that is kept"></div>
       </div>
       <input type="hidden" name="area" data-crop-value>
     </div>

   Finding them, starting one near the viewport (or at once with `data-crop-eager`),
   waiting on a prerendered Blazor page and disposing one whose element has gone are the
   shared surface loader's (42-surfaces.js).
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    ui._.surface({
        name: 'crop',
        selector: '[data-crop]',
        module: 'Sedna.UI.crop.js',
        eager: 'data-crop-eager'
    });

})(window.sednaUi);
