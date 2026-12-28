/* ── The light and dark switch ────────────────────────────────────────────────
   A button that switches between light and dark on a page with no code of its own, such as a
   statically rendered one:

     <button class="topbar-btn" type="button" data-variant-toggle aria-pressed="false" aria-label="Dark theme">
       <i class="ri-moon-line"></i>
     </button>

   Pressed is dark. A press saves the other of the two, as `settings.save('variant', …)` does, so
   it holds on the next page; `aria-pressed` follows the page's variant whatever changed it, and is
   right on a button a render adds. The name is the app's and stays the same in both states.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var root = document.documentElement;
    function dark() { return root.getAttribute('data-variant') !== 'light'; }

    function sync(scope) {
        var pressed = String(dark());
        var all = scope.querySelectorAll('[data-variant-toggle]');
        for (var i = 0; i < all.length; i++) {
            if (all[i].getAttribute('aria-pressed') !== pressed) all[i].setAttribute('aria-pressed', pressed);
        }
    }

    document.addEventListener('click', function (e) {
        var button = e.target instanceof Element ? e.target.closest('[data-variant-toggle]') : null;
        if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return;
        ui.settings.save('variant', dark() ? 'light' : 'dark');
    });

    function watch() {
        sync(document);
        new MutationObserver(function () { sync(document); })
            .observe(root, { attributes: true, attributeFilter: ['data-variant'] });
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                for (var j = 0; j < records[i].addedNodes.length; j++) {
                    var node = records[i].addedNodes[j];
                    if (node.nodeType === 1 && (node.matches('[data-variant-toggle]') || node.querySelector('[data-variant-toggle]'))) { sync(document); return; }
                }
            }
        }).observe(root, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', watch);
    else watch();

})(window.sednaUi);
