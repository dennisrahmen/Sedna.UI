/* ── What the reader is using: a pointer or the keyboard ─────────────────────
   The focus ring says where the keyboard is. A browser decides by itself whether a focus
   is the keyboard's, and gets it wrong when a script or a closing dialog moves the focus
   after a tap: Safari gives a tapped button no focus, so whatever is focused next — the
   dialog, the button the focus goes back to — counts as the keyboard's and is ringed.

   So the root carries what was used last: `<html data-input="pointer">` from a press until
   a key is pressed. 06-base-elements.css and 69-pointer-focus.css draw no ring under it.
   A field that is typed into keeps its ring, because it says where the text goes.

     ui._.keyboardFocus(el)   whether `el` has the focus and the keyboard is what is used.
                              Ask this, never `:focus-visible` alone.

   A device whose only pointer is a finger starts as one: a page may move the focus while
   it loads, before anything was pressed. A key held with others (Shift, Control) is not
   the keyboard being used. Tab is heard on its release too: coming from the browser's own
   bars it is pressed outside the page.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var root = document.documentElement;

    function pointer(yes) {
        if (yes === (root.getAttribute('data-input') === 'pointer')) return;
        if (yes) root.setAttribute('data-input', 'pointer');
        else root.removeAttribute('data-input');
    }

    if (window.matchMedia('(hover: none) and (pointer: coarse)').matches) pointer(true);

    // Capture: a part that stops the event has still been pressed.
    document.addEventListener('pointerdown', function () { pointer(true); }, true);
    document.addEventListener('keydown', function (e) {
        if (!ui._.composing(e) && ['Shift', 'Control', 'Alt', 'Meta'].indexOf(e.key) < 0) pointer(false);
    }, true);
    document.addEventListener('keyup', function (e) { if (e.key === 'Tab') pointer(false); }, true);

    ui._.keyboardFocus = function (el) {
        return el.matches(':focus-visible') && root.getAttribute('data-input') !== 'pointer';
    };
})(window.sednaUi);
