/* ── A panel that stays ──────────────────────────────────────────────────────
   `popover="manual"` with `role="dialog"`, such as the chat flyover, stays open while the
   reader works on the page. The platform gives an `auto` popover's focus back to what opened
   it and closes it on Escape, and does neither for this one: this part does both. Escape
   closes it from inside, once nothing in it has a use for the key.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var openers = new WeakMap();
    function stays(el) { return el instanceof HTMLElement && el.matches('[popover="manual"][role="dialog"]'); }

    document.addEventListener('beforetoggle', function (e) {
        var panel = e.target;
        if (!stays(panel)) return;
        if (e.newState === 'open') {
            var from = e.source || document.activeElement;
            openers.set(panel, from && from !== document.body && !panel.contains(from) ? from : null);
            return;
        }
        if (!panel.contains(document.activeElement)) return;
        var to = openers.get(panel);
        // While the panel is still shown, so the focus never falls to <body> in between.
        if (to && to.isConnected) to.focus({ preventScroll: true });
    }, true);

    ui._.layer.onEscape(function (e) {
        var panel = e.target instanceof Element ? e.target.closest('[popover="manual"][role="dialog"]:popover-open') : null;
        if (!panel) return;
        // A popover or a dialog opened from inside it is on top, and the key is its own.
        var inner = e.target.closest(':popover-open, dialog[open]');
        if (inner !== panel || panel.querySelector(':popover-open, dialog:modal')) return;
        e.preventDefault();
        panel.hidePopover();
    });

})(window.sednaUi);
