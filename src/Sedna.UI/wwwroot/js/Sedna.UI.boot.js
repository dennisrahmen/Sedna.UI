/* Sedna.UI — pre-paint theme boot.
   ───────────────────────────────────────────────────────────────────────────
   Load this in <head>, BEFORE the first paint, so a light-variant or compact-
   density user never sees a dark flash:

     <script src="_content/Sedna.UI/js/Sedna.UI.boot.js"></script>

   All the attributes below are optional.

   Two orthogonal attributes carry the theme: data-theme is WHICH theme (any name;
   data-theme-default absent anything stored) and data-variant is dark or light —
   what a reader toggles. It also stamps data-cvd / data-contrast / data-density / dir / lang on
   <html> from localStorage. The main Sedna.UI.js (end of <body>) keeps them current
   afterwards, and both default to the same prefix and the same theme name, so
   neither needs configuring unless two apps share one origin or the app's own
   default theme is not the built-in one.

   dir and lang are stamped from a STORED choice only. Both are attributes the host
   page declares for itself, and deriving either from the browser would overwrite
   what the document says about itself.

   It ships as a file rather than a snippet to copy into every app on purpose:
   a copied snippet is drift waiting to happen.

   The system variant is resolved HERE, into the data-variant attribute — never as
   a `@media (prefers-color-scheme)` block in the stylesheet. A media block would
   match independently of data-variant, so every app that rebrands (all of them do:
   the light variant needs readable-on-white variants of the brand tokens) would
   find its own `[data-variant="light"]` block no longer applying while the
   library's media block did. One attribute, one source of truth, and the app's own
   light block keeps working unchanged.

   Precedence: a stored choice always wins. `prefers-color-scheme` decides only for
   somebody who has never chosen — a stored "system" counts as never having chosen
   a side, so it re-checks the OS every load — and choosing light on a machine set
   to dark must not be silently reverted on the next load.

   data-prefix         localStorage key prefix. Default "sedna.". Only needed when
                       two apps share an origin; must match storagePrefix.
   data-lang-cookie    "true" to also write a "<prefix>lang" cookie, so a
                       server-rendered app can prerender in the chosen language
                       instead of flashing the default one.
   data-tz-cookie      A cookie NAME. Writes the browser's IANA time zone to it
                       before first paint, so a server-rendered app can render UTC
                       instants on the reader's own clock. Only the browser knows
                       the zone, and in Blazor Server with prerendering off the last
                       component that can read a cookie is App.razor — so an app
                       without this ships an inline script of its own, which is the
                       one thing the consuming rules say it should not have.

                       It is a name rather than "true" because this cookie is read
                       by the app's own code, not by the library, and the app names
                       what it reads. Unlike the language cookie it takes no prefix
                       for the same reason.
   data-variant-default  "dark" (the default), "light", or "system" to follow
                       prefers-color-scheme until the user chooses. The main
                       script reads it off the same tag: with nothing stored,
                       settings.load() reports it and settings.apply() resolves it,
                       so changing another setting never turns it into dark.
   data-theme-default  Which theme name to stamp when nothing is stored. Default
                       "sedna". It must be SednaUiOptions.Default, which is the
                       theme SednaUiBrand.ToCss emits at bare :root — every other
                       registered theme gets a [data-theme="<name>"] block instead.
                       Leaving it at "sedna" while the app's default is its own
                       theme stamps a name that either selects a different
                       registered palette or names a theme nobody registered, and
                       it is the FIRST visit — the one with nothing stored — that
                       gets it. Render it from the options rather than retyping it:

                         @inject SednaUiOptions SednaOptions
                         <script src="…/Sedna.UI.boot.js"
                                 data-theme-default="@SednaOptions.Default"></script>

                       The main script reads this attribute off the same tag, and
                       ISednaUi.ConfigureAsync() pushes the same value to it, so the
                       two agree before the circuit is up and after.
   data-app-attrs      The app's OWN preferences to apply before first paint, as a
                       whitespace-separated list of names: data-app-attrs="mochi".
                       For each name, a value stored under "<prefix><name>" is
                       written to <html data-app-<name>="<value>">, so the app's
                       stylesheet can select on it — on a page no circuit ever
                       reaches, such as a statically rendered error page, as much
                       as on any other. Nothing stored writes no attribute. A name
                       must match ^[a-z][a-z0-9-]*$ and any other is ignored; a
                       value is only ever an attribute value.

                       The app stores the value with sednaUi.settings.save(name,
                       value) or ISednaUi.SaveSettingAsync, and the main script's
                       settings.apply() keeps the attribute in step from then on. */
(function () {
    var el = document.currentScript;
    var prefix = (el && el.dataset.prefix) || 'sedna.';
    var wantCookie = !!(el && el.dataset.langCookie === 'true');
    var tzCookie = (el && el.dataset.tzCookie) || '';
    var fallback = (el && el.dataset.variantDefault) || 'dark';
    var themeFallback = (el && el.dataset.themeDefault) || 'sedna';
    var appNames = ((el && el.dataset.appAttrs) || '').split(/\s+/);
    // The language is a tag or it is not used: it goes into a cookie and onto <html lang>. The main
    // script holds the same pattern (ui._.language); a test keeps the two equal.
    var language = /^[A-Za-z]{2,3}(?:-[A-Za-z0-9]{1,8}){0,6}$/;
    // A cookie the script writes is for the whole site and, where the page is served over HTTPS,
    // for HTTPS only.
    var cookieTail = ';path=/;max-age=31536000;SameSite=Lax' + (location.protocol === 'https:' ? ';Secure' : '');

    // What the host page says for itself in an attribute a stored choice overwrites, by attribute.
    // The main script puts it back when the reader takes the choice back.
    var root = document.documentElement;
    var own = root.sednaOwn = {};
    function choose(attr, value) {
        if (!(attr in own)) own[attr] = root.getAttribute(attr);
        if (value === null) root.removeAttribute(attr);
        else root.setAttribute(attr, value);
    }

    try {
        var get = function (k) { return localStorage.getItem(prefix + k); };

        root.setAttribute('data-theme', get('theme') || themeFallback);

        var storedVariant = get('variant');
        // A recognised stored MODE (including "system") always wins over the
        // script tag's own default — that default only ever governs someone who
        // has stored nothing at all.
        var mode = (storedVariant === 'dark' || storedVariant === 'light' || storedVariant === 'system')
            ? storedVariant : fallback;
        var variant;
        if (mode === 'system') {
            variant = window.matchMedia('(prefers-color-scheme: light)').matches ? 'light' : 'dark';
        } else {
            variant = mode === 'light' ? 'light' : 'dark';
        }
        root.setAttribute('data-variant', variant);
        // One rule for these four with sednaUi.settings: a choice is written, the choice that is no
        // attribute ("0", "system", "comfortable") removes it, and nothing stored leaves the host
        // page's own. With contrast on "system" the system's own media query decides.
        var cvd = get('cvd');
        if (cvd !== null) choose('data-cvd', cvd === '1' ? '1' : null);
        var contrast = get('contrast');
        if (contrast === 'more' || contrast === 'off') choose('data-contrast', contrast);
        else if (contrast === 'system') choose('data-contrast', null);
        var density = get('density');
        if (density === 'compact' || density === 'touch') choose('data-density', density);
        else if (density === 'comfortable') choose('data-density', null);

        // Before first paint or not at all: a document that paints left-to-right and
        // then mirrors is a worse flash than a theme change, because every box moves.
        var dir = get('dir');
        if (dir === 'rtl' || dir === 'ltr') choose('dir', dir);

        // A STORED choice only. With none, <html lang> keeps whatever the host page
        // declared, and that is the correct answer: navigator.language is the
        // language of the reader's browser UI, not the language this document is
        // written in. Deriving one from the other relabels an English page as German
        // for every screen reader, translation prompt and search crawler the moment
        // somebody visits with a German browser — and it did.
        var lang = get('lang');
        if (lang && language.test(lang) && lang.length <= 35) {
            root.lang = lang;
            if (wantCookie) {
                document.cookie = prefix + 'lang=' + lang + cookieTail;
            }
        }
    } catch (e) {
        /* storage blocked — first paint falls back to the dark default */
    }

    /* The app's own preferences, in their own try so a failure in the library's
       settings above cannot take them down with it. The name is validated before it
       is used in a key or an attribute name, and the stored value is only ever an
       attribute value — never markup, never code. */
    try {
        for (var i = 0; i < appNames.length; i++) {
            var name = appNames[i];
            if (!/^[a-z][a-z0-9-]*$/.test(name)) continue;
            var stored = localStorage.getItem(prefix + name);
            if (stored !== null) choose('data-app-' + name, stored);
        }
    } catch (e) {
        /* storage blocked — the app's stylesheet falls back to its own default */
    }

    /* The browser's time zone, in its own try so a blocked localStorage above does
       not take it down with it — the zone comes from Intl, not from storage.

       Written only when it differs from the cookie already there. A cookie write is
       cheap, but rewriting an unchanged value on every load puts a Set-Cookie-sized
       header on every request for no reason, and a value that changes on every load
       is one an app cannot cache a formatter against.

       No reload and no event: an app decides what to do with the value. Note that a
       FIRST request carries no cookie yet — the app needs a configured fallback zone
       for that one render, and must not reload to get the cookie, because the next
       navigation already carries it. Once a circuit is up, sednaUi.timeZone() (and
       ISednaUi.GetTimeZoneAsync) answers the same question without a cookie at all,
       which is what covers that first session. */
    if (tzCookie) {
        try {
            var zone = Intl.DateTimeFormat().resolvedOptions().timeZone;
            if (zone) {
                // The leading "; " anchors the name, so a cookie whose name merely
                // ends with this one's does not match. A cookie VALUE cannot contain
                // a semicolon, so nothing else can forge the probe either.
                var probe = '; ' + tzCookie + '=' + zone;
                if (('; ' + document.cookie).indexOf(probe) === -1) {
                    document.cookie = tzCookie + '=' + zone + cookieTail;
                }
            }
        } catch (e) {
            /* cookies blocked — the app's fallback zone stands */
        }
    }
})();
