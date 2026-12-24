/* ── Sending with Enter ──────────────────────────────────────────────────────
   Opt-in, on the composer, because the library does not know which an app wants — in a
   form whose field holds paragraphs, Enter starts a line:

     <form class="chat-composer" data-enter-submit>
       <div class="chat-composer-row">
         <textarea class="form-input" rows="1" enterkeyhint="send" aria-label="Message"></textarea>
         <button class="btn btn--brand btn--solid btn--icon" type="submit" aria-label="Send">…</button>
       </div>
     </form>

   In its textarea Enter presses the composer's submit button and Shift+Enter starts a line,
   which is the browser's own. It is a press and not a form submission, so the app hears what
   it hears from the pointer, in a `<form>` or without one. The field dispatches `change`
   first, as a browser does for Enter in a one-line field, so a binding that listens for
   `change` has the text before the click arrives.

   Enter does nothing more than not start a line while there is nothing to press: the button
   is disabled or busy (`aria-disabled`, `aria-busy`, on the button or the composer), or the
   composer offers Stop there: a `type="button"` in its place, or the one button of
   `.chat-composer-send` whose `data-state` is `submitted` or `streaming`. A held key sends once.

   Left alone: an Enter that ends an input method's word (ui._.composing), one with another
   modifier, one something has already cancelled, and one of a list open under the field — a
   `.mention-field`'s takes its keys before they come here (23-mention.js), and an app's own
   says so on the field with `aria-expanded` or `aria-activedescendant`. No member: the
   attribute is the whole API. */
(function (ui) {

    function busy(el) { return el.getAttribute('aria-busy') === 'true'; }

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter' || e.defaultPrevented || e.shiftKey || e.altKey || e.ctrlKey || e.metaKey) return;
        var field = e.target;
        if (!field || field.tagName !== 'TEXTAREA' || ui._.composing(e)) return;
        var composer = field.closest('.chat-composer[data-enter-submit]');
        if (!composer) return;
        if (field.getAttribute('aria-expanded') === 'true' || field.getAttribute('aria-activedescendant')) return;

        e.preventDefault();
        var send = composer.querySelector('button[type="submit"]');
        if (e.repeat || !send || send.matches(':disabled, [aria-disabled="true"]') || busy(send) || busy(composer)
            || send.closest('.chat-composer-send:is([data-state="submitted"], [data-state="streaming"])')) return;
        field.dispatchEvent(new Event('change', { bubbles: true }));
        send.click();
    });

})(window.sednaUi);
