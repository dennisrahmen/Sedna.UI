/* ── Password reveal ─────────────────────────────────────────────────────────
   A button with `data-reveal` shows the password in the field its `aria-controls`
   names — else the password field beside it in its `.input-group` — as text, and hides
   it again. The field's `type` follows, and so does the button's `aria-pressed`; the
   button's label is the app's and is never rewritten, because the pressed state is what
   a screen reader announces as the change:

     <div class="input-group">
       <input class="form-input" id="pw" type="password" autocomplete="current-password">
       <button class="input-reveal" type="button" data-reveal aria-controls="pw" aria-pressed="false" aria-label="Show password">
         <i class="ri-eye-line"></i><i class="ri-eye-off-line"></i>
       </button>
     </div>

   A button whose `aria-controls` names an element that is not a field — a
   `.secret-value` — reveals that element instead: it marks it `data-sedna-revealed`,
   which the stylesheet unmasks, and the button's `aria-pressed` follows the same way.

   A revealed field is a `type="text"` field, which a browser may keep as form history and a
   password manager may not offer to save, so every revealed field is made a password field
   again when its form is submitted and when the page is restored from the back-forward cache.
   Give the field `autocapitalize="none" spellcheck="false" autocorrect="off"`: while it is text,
   a phone would otherwise capitalise and correct what is typed into it.

   The button's own `click` still reaches the app. This part adds no member to `sednaUi`.
   ─────────────────────────────────────────────────────────────────────────── */
(function () {

    function fieldOf(button) {
        var id = button.getAttribute('aria-controls');
        if (id) {
            var named = document.getElementById(id.split(/\s+/)[0]);
            if (named instanceof HTMLInputElement) return named;
        }
        var group = button.parentElement;
        if (!group) return null;
        return group.querySelector('input[type="password"], input[data-sedna-revealed]');
    }

    function show(field, button, on) {
        if (on) {
            field.type = 'text';
            field.setAttribute('data-sedna-revealed', '');
        } else {
            field.type = 'password';
            field.removeAttribute('data-sedna-revealed');
        }
        if (button) button.setAttribute('aria-pressed', on ? 'true' : 'false');
    }

    // The button of a field, found as the button finds its field: by id, else beside it.
    function buttonOf(field) {
        var named = field.id ? document.querySelector('[data-reveal][aria-controls~="' + CSS.escape(field.id) + '"]') : null;
        if (named || !field.parentElement) return named;
        var beside = field.parentElement.querySelectorAll('[data-reveal]');
        for (var i = 0; i < beside.length; i++) if (fieldOf(beside[i]) === field) return beside[i];
        return null;
    }

    // Every revealed field back to a password field, and its button to not pressed.
    function mask(scope) {
        var fields = scope.querySelectorAll('input[data-sedna-revealed]');
        for (var i = 0; i < fields.length; i++) show(fields[i], buttonOf(fields[i]), false);
    }

    // Capturing, so the field is a password field again before anything the app does on submit.
    document.addEventListener('submit', function (e) {
        if (e.target instanceof HTMLFormElement) mask(e.target);
    }, true);
    window.addEventListener('pageshow', function (e) { if (e.persisted) mask(document); });

    document.addEventListener('click', function (e) {
        var t = e.target;
        var button = t instanceof Element ? t.closest('[data-reveal]') : null;
        if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return;

        // A value that is not a field: masked and unmasked by the stylesheet.
        var id = button.getAttribute('aria-controls');
        var target = id ? document.getElementById(id.split(/\s+/)[0]) : null;
        if (target && !(target instanceof HTMLInputElement)) {
            var on = !target.hasAttribute('data-sedna-revealed');
            if (on) target.setAttribute('data-sedna-revealed', '');
            else target.removeAttribute('data-sedna-revealed');
            button.setAttribute('aria-pressed', on ? 'true' : 'false');
            return;
        }

        var field = fieldOf(button);
        if (!field) return;
        show(field, button, field.type === 'password');
    });

})();
