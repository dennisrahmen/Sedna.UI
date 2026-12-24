# Getting started

## Install

```bash
dotnet add package Sedna.UI
```

Pin the version. Do not use a floating version range.

Upgrading from `DR.Simple_UI`? See [Migrating from DR.Simple_UI](migrating-to-sedna-ui.md) instead
of this page.

## Host page

Copy this block into `App.razor` (or `_Host.cshtml`). Your override file must come **after** the
library stylesheet, and the `<base>` must come before all of them.

```html
<head>
    <meta name="viewport" content="width=device-width, initial-scale=1.0, viewport-fit=cover" />
    <meta name="color-scheme" content="dark light" />

    <base href="/" />

    <script src="_content/Sedna.UI/js/Sedna.UI.boot.js"></script>

    <link rel="stylesheet" href="_content/Sedna.UI/lib/remixicon/remixicon.css" />
    <link rel="stylesheet" href="_content/Sedna.UI/css/Sedna.UI.css" />
    <link rel="stylesheet" href="css/brand.css" />
</head>
<body>
    <SednaStateArt />
    <!-- … -->
    <script src="_content/Sedna.UI/js/Sedna.UI.js"></script>
</body>
```

`SednaStateArt` writes the state illustrations into the page once, so a
`<svg class="state-art"><use href="#sedna-state-no-access" /></svg>` anywhere in the app is a same-document
reference — the only kind every engine colours from the page. See
[State art](https://www.sedna-ui.com/state-art).

An app that shows [Mochi](https://www.sedna-ui.com/mochi), the agent's character, adds
`<SednaMochi />` beside `<SednaStateArt />` for the same reason: its sprite is in the page once, and a
`.mochi` anywhere in the app references it.

`Sedna.UI.boot.js` applies the stored theme name and variant before first paint. Load it in
`<head>`.

The `color-scheme` meta tells the browser which schemes the page has before its stylesheet has arrived,
so the canvas, the scrollbars and a form control are not drawn light for a frame first. The first value
is the one it paints with: `dark light` for an app whose default variant is dark, `light dark` for one
whose default is light. The stylesheet sets the property itself from the variant once it loads.

### `<base href="/">`

Required, and it must come before the asset lines — a `<base>` applies only to URLs after it.

The five asset paths are relative. Without a `<base>`, a browser resolves them against the current
path instead of the root, so a **direct hit on a sub-route** — a pasted link, a bookmark, a refresh —
asks for them under that route and gets a 404 for each. The page renders unstyled and never becomes
interactive, no error is logged, and it only happens on the direct hit: the same page reached by
clicking a link inside the app looks correct, because the router never re-resolved the assets.

An app served from a sub-path uses that path instead, with both slashes — `<base href="/admin/" />`.

A bare fragment resolves against the base too: `href="#main"` on `/orders` means `/#main`, the start
page, and Blazor's router goes there. `Sedna.UI.js` handles a click on a link written as a bare
fragment whose target is on the page: it scrolls to the target and focuses it, without navigating.
Write a same-page jump — the skip link, a validation summary's links — as a bare fragment and keep
the script loaded. The address does not change, so a link meant to be copied carries the page's path
(`orders#totals`) and is the router's to handle; that jump scrolls but does not move focus. The one
exception is a link inside a table of contents with `data-spy`: it writes its section into the address
without adding a history entry, so the address of what is being read can be copied.

The page column (`.page`) scrolls, not the window, so the browser cannot bring a reader back to their
place on Back or Forward. `Sedna.UI.js` does: it keeps the position of each history entry and restores
it once the page is rendered tall enough, until the reader scrolls or presses a key. A new page starts
at the top. A layout that calls `ScrollPageTopAsync()` on every navigation keeps working: after Back or
Forward the call restores the position instead.

### `viewport-fit=cover`

Required. Without it a browser lays the page out inside the display's safe area and
`env(safe-area-inset-*)` reports `0px` on every device, so the library's safe-area handling never
runs and a phone's home indicator crosses the bottom of a sheet, a toast and the reconnect bar.

With it, the viewport reaches the physical edges of the display and the library holds the content
clear: the shell pads the top and the two sides, and each element pinned to the bottom edge pads
itself so its own surface fills the strip.

**Migrating an app that already has the old meta tag**, in order:

1. Add `viewport-fit=cover` to the viewport meta. Nothing changes on a desktop, a tablet without a
   notch, or any Android device without a gesture bar — all four insets stay `0px` there.
2. Find every element of your own that is `position: fixed` or `sticky` against a viewport edge — a
   bottom action bar, a footer, a cookie banner, a bottom nav — and add `.sedna-safe-bottom`,
   `.sedna-safe-top` or `.sedna-safe-inline`. Put the class on the element that carries the
   background, not on a wrapper: the classes add **padding**, so the element's own colour fills the
   inset instead of leaving a transparent band.
3. Anything of your own that uses `100vh` against the bottom edge wants `100dvh`.

The four tokens are readable directly where a utility does not fit — `--safe-block-start`,
`--safe-block-end`, `--safe-inline-start` and `--safe-inline-end`. Use these rather than `env()`:
the inline pair is mirrored for `dir="rtl"`, which `env()` cannot do on its own.

### The status bar

Blazor Server injects its own reconnect UI — unstyled, with inline styles — unless the host page
supplies one. Add both blocks from the catalogue's
[Status bar](https://www.sedna-ui.com/status-bar) page inside `<body>`, before the component that
carries the render mode:

- **`#components-reconnect-modal`**, holding one `.status-bar` row per state. Supply
  `.status-bar--reconnecting`, `.status-bar--failed` and `.status-bar--expired`; `.status-bar--paused`
  is optional and falls back to the reconnecting row, and `.status-bar--resume-failed` falls back to
  the failed row. Each action button carries `data-status-action` — `resume`, `retry` or `reload` — which
  the library's Blazor initializer wires, so it works with the circuit down and under a policy without
  `'unsafe-inline'`. `resume` and `retry` call `Blazor.resumeCircuit()` and `Blazor.reconnect()`, which keep
  the reader's state, and reload only when those fail. Blazor puts its state classes on the id and the
  stylesheet shows one row at a time — omit a required row and that state renders as an empty strip.
- **`#blazor-error-ui`**, the unhandled-error bar: `.status-bar--error` on a strip *inside* the id.
  Blazor reveals the id with an inline `display: block`, which beats every rule, so a bar on the id
  itself lays out as inline text. Its buttons are `data-status-action="reload"` and `"dismiss"`.

In both, the bar is a child of the id, never the id itself.

No configuration is required. `sednaUi.configure()` is only needed for the options below.

### `configure()` options

| Option | Default | Purpose |
|---|---|---|
| `notifyIcon` | `null` | Icon for desktop notifications. |
| `langCookie` | `false` | Mirror the language into a cookie for server-side prerendering. |
| `storagePrefix` | `sedna.` | See below. Rarely needed. |
| `themeDefault` | `sedna` | Which theme name applies with nothing stored. See [The default theme](#the-default-theme). |
| `toastDismissLabel` | `Dismiss` | The accessible name of a toast's close button, the one word the library writes. |
| `toastPile` | `false` | Pile the toasts, newest in front, opened under the pointer or the focus. |
| `toastLimit` | `0` | How many toasts show at once; the older ones wait. `0` shows every one. |

`ISednaUi.ConfigureAsync()` pushes these from `SednaUiOptions`, so an app registering the services
does not call `configure()` by hand.

### Storage keys

Settings are stored under `sedna.theme`, `sedna.variant`, `sedna.cvd`, `sedna.density`, `sedna.contrast`,
`sedna.dir` and `sedna.lang`. `localStorage` is scoped per origin, so apps on different domains never share state
and the default prefix is fine.

`sedna.theme` and `sedna.variant` are two orthogonal choices, both always applied:

- **`sedna.theme`** — *which* theme, by name; the default theme with nothing stored.
- **`sedna.variant`** — `dark`, `light`, or `system` to follow `prefers-color-scheme` live. `<html>`
  always carries the *resolved* `data-variant="dark"` or `data-variant="light"`; `system` only ever
  appears in the stored preference, for a settings UI that wants to show it as selected.

`data-variant-default` on the boot script tag controls what a visitor who has never chosen sees —
`dark` (the default), `light`, or `system`:

```html
<script src="_content/Sedna.UI/js/Sedna.UI.boot.js" data-variant-default="system"></script>
```

A stored choice always wins over this default; it only ever governs a first-time visitor.

`sedna.dir` and `sedna.lang` are the two that are only applied **once stored**. Both are attributes the
host page declares about itself, so with nothing stored `<html dir>` and `<html lang>` are left exactly
as written — the library never infers a document's direction or language from the browser's.

Override the prefix only when **two apps share one origin** — for example `example.com/app-a` and
`example.com/app-b` behind one reverse proxy, which is a single origin and therefore one `localStorage`.
It also matters for `langCookie`, since cookies are not origin-scoped the way `localStorage` is.

If you override it, set the same value in both places or the theme is not found on reload:

```html
<script src="_content/Sedna.UI/js/Sedna.UI.boot.js" data-prefix="app-a."></script>
<script>sednaUi.configure({ storagePrefix: 'app-a.' });</script>
```

### The default theme

An app that registers a theme of its own as `Default` sets the same name on the boot script, and
renders it from the options rather than retyping it:

```razor
@inject SednaUiOptions SednaOptions

<script src="_content/Sedna.UI/js/Sedna.UI.boot.js"
        data-theme-default="@SednaOptions.Default"></script>
```

`SednaUiBrand.ToCss` emits `Default`'s palette at bare `:root` and every other registered theme at
`:root[data-theme="<name>"]`, so the name the browser stamps decides which palette a first visit gets.
Left at `sedna` while the app's default is its own theme, a visitor with nothing stored is stamped
`data-theme="sedna"` — which selects the built-in palette if Sedna is also registered, and otherwise
names a theme no block answers to.

`ISednaUi.ConfigureAsync()` pushes the same value to `Sedna.UI.js`, so the two agree once the circuit
is up. An app calling neither keeps today's behaviour: `sedna` in both scripts.

### An app's own preference

`data-app-attrs` lists preferences of the app's own that the boot script applies before first paint,
as whitespace-separated names. For each name, a value stored under `<prefix><name>` — `sedna.mochi`
by default — is written to `<html data-app-<name>="<value>">`:

```html
<script src="_content/Sedna.UI/js/Sedna.UI.boot.js" data-app-attrs="mochi"></script>
```

```css
/* the app's own stylesheet, on the app's own element */
:root[data-app-mochi="off"] .app-companion { display: none; }
```

It is for a page no circuit reaches — a statically rendered error page behind `UseExceptionHandler`, say —
which would otherwise paint the app's default and never correct it.

- **Nothing stored, no attribute.** Style the default without the attribute and the stored choice
  with it.
- **A name is a lowercase token**, `^[a-z][a-z0-9-]*$`. Any other name is ignored. The value is
  written as an attribute value and nothing else.
- **Store it through the library**: `sednaUi.settings.save('mochi', 'off')` or
  `Ui.SaveSettingAsync("mochi", "off")`. Both write `<prefix>mochi` and apply it, and `apply()` keeps
  every listed attribute in step with storage — it removes the attribute when the key is gone. An app
  writing the key some other way sets the attribute itself.
- The prefix is `data-prefix`, the same as for the library's own settings.

### The browser's time zone

`data-tz-cookie` names a cookie, and the boot script writes the browser's IANA zone to it before first
paint — `path=/`, `SameSite=Lax`, a year's `max-age`, and only when the value differs from the cookie
already there:

```html
<script src="_content/Sedna.UI/js/Sedna.UI.boot.js" data-tz-cookie="tz"></script>
```

For an app that stores instants as UTC and renders them on the reader's clock. Only the browser knows
the zone, and in Blazor Server with prerendering off `App.razor` is the last component with an
`HttpContext` to read a cookie from — so without this an app ships an inline script of its own.

The library does nothing else with it: no reload and no event. **The first request of a session
carries no cookie yet**, so configure a fallback zone for that one render and let it stand. Do not
reload the page to get the cookie; the next navigation already carries it.

From a circuit, ask for the zone directly:

```csharp
var zone = await Ui.GetTimeZoneAsync();          // "Europe/Lisbon", or null
if (zone is not null && TimeZoneInfo.TryFindSystemTimeZoneById(zone, out var tz)) _zone = tz;
```

Call it from `OnAfterRenderAsync(firstRender: true)` — it is interop, so it cannot run while
prerendering. The cookie is what the first server render reads; this is what the first session reads,
and it is an IANA id rather than an offset, which is only true until that zone's next transition.

## Text size

Every size that holds text is in `rem`: the type scale, the widths of fields, menus, popovers, dialogs
(`--modal-width`, `--drawer-width`), columns (`--grid-min`) and the heights of controls. A page that sets
its own root size gets all of the library's text at that size, and every box that holds it with it.
Set it as a percentage, `html { font-size: 112.5%; }`, which scales the size the reader chose; a size in
pixels, `html { font-size: 18px; }`, replaces it, and the reader's own setting no longer reaches the page.
Leave `html` alone to keep the reader's size.

A media query's `rem` is the browser's default size, not the page's: the layout's breakpoints move with
the reader's browser setting and stay put when an app sets its own `html` size, while the container
queries, the widths and the heights follow the page's size. Touch targets and the 16px floor of a text
field on a coarse pointer keep pixel floors, and spacing, corners, borders and shadows stay in pixels.
Code beside running text is drawn with `font-size-adjust`, so it can be a few percent smaller than its
own font's size on Apple platforms. A badge, button, chip or avatar set inside monospace text takes
`--font-sans`, not the font family of an ancestor, so an app sets its typeface through `--font-sans`.

## Branding

Create `wwwroot/css/brand.css` and redefine the brand tokens:

```css
/* Not colours — a radius, a width, a font, a duration — hold in every mode. */
:root {
    --radius-control: 10px;
}

/* The main colours. Every shade, hover, text colour, tint and ring follows them, in both variants and in
   high contrast; forced colours ignore them. */
:root {
    --brand:  #d62828;
    --accent: #ff7a70;
}
```

The main colours are the colours. Set `--brand`, `--accent`, `--info`, `--go`, `--warn`, `--danger`,
`--secret` and `--base` (the dark canvas), and every shade, hover and active step, text colour, edge, tint,
ring and label follows, readable and with contrast, in both variants, the colour-blind palette and high
contrast: each is worked out from its main colour in the stylesheet, and a main colour is used as it is
wherever it already reads. Leave a family out and it keeps Sedna's. `--brand` is the colour your brand is
seen in; the filled step buttons take, `--brand-solid`, is that colour darkened only as far as its label
needs, and the label (`--on-solid`) is white or black, whichever reads on it.

A role you set yourself still wins over the one worked out: set `--brand-text` or `--go-fg` by hand. A role is a
colour the library has measured in high contrast and in the reader's own palette, so it stands aside for both: it goes
inside `@media (forced-colors: none) and (not (prefers-contrast: more))` (the first block below), and again inside
`@media (forced-colors: none) and (prefers-contrast: more)` with `[data-contrast="off"]` in place of
`:not([data-contrast="more"])`, which applies only when the app has set `data-contrast="off"`. A subtree that carries
its own `data-variant` redeclares the roles that differ by variant, so the selector names it:

```css
@media (forced-colors: none) and (not (prefers-contrast: more)) {
    :root:not([data-contrast="more"]),
    :root:not([data-contrast="more"]) :where([data-variant="dark"]) {
        --brand-text: #ff9b93;
        --go-fg:      #7ee2a8;
    }

    :root[data-variant="light"]:not([data-contrast="more"]),
    :root:not([data-contrast="more"]) [data-variant="light"] {
        --brand-text: #b81f1f;
        --go-fg:      #0b6b3a;
    }
}
```

The main colours themselves are the same in both variants and need only `:root`.

The main colours are written plain, at `:root`: forced colours map every colour role to the reader's own
palette and never read them, and in high contrast the library's roles are worked out from them and stay
readable. A radius, a width or a font goes outside any wrapper. The theme builder writes exactly this. Set the main
colours on `:root` (or `<html>`), not on a descendant: the ramps are worked out at `:root`.

Redefine only tokens the library already declares. **Never declare a new `--` name the library does not
define** — a future version may introduce that name with a different meaning and your app breaks on
upgrade.

If a value is missing, [request it](../CONTRIBUTING.md). Until it ships, use an app-prefixed variable
(`--myapp-…`) in your own stylesheet rather than a bare name in the shared namespace. Do not override
library classes to work around it. See [architecture](architecture.md#the-token-contract).

The full token list is on the [Tokens](https://www.sedna-ui.com/tokens) catalogue
page.

### Your own CSS

**A rule of your own outside the cascade layers beats every library rule, button colours included.** The
library's stylesheet is entirely inside layers and yours is not, so a bare `a { color: inherit }` beats
the white text of `a.btn.btn--solid` in the light variant, and `a { text-decoration: underline }`
underlines every `.btn` link, whatever the specificity. Write a rule for the elements it is for —
`.prose a`, `.site-footer a` — never for a bare element, and when a library control looks wrong, look for
an unlayered rule of your own before looking in the library.

**A band that stays dark on a light page** — text and buttons over a photograph, a footer — is
`data-variant="dark"` on its element; `"light"` is the other way round. `brand.css` names the attribute
in the selector of every token that differs by variant, as the block above does, or the band gets the
library's value.

### The branding service

The recipe above overrides a handful of semantic tokens by hand. For a rebrand that also wants
its own palette — or an app that registers more than one selectable theme — register themes
instead:

```csharp
// Program.cs
builder.Services.AddSednaUi(o =>
{
    o.Themes  = [SednaTheme.Sedna, myTheme];
    o.Default = "sedna";
});
```

```razor
<head>
    <SednaBrandStyle />
</head>
```

`SednaBrandStyle` reads the registered themes from DI and writes the main colours into `<head>` —
`:root { … }` for `Default`, `:root[data-theme="<name>"] { … }` for every other registered theme.
`SednaTheme.Sedna` is the built-in; a new theme is a name and its colours, and both variants follow from
them:

```csharp
var forest = new SednaTheme("forest", new SednaColours { Base = "#101b0d", Brand = "#16a34a", Go = "#0a8c8c" });
```

A colour left out keeps Sedna's. A role the main colours cannot express goes in `DarkRoles` and
`LightRoles`. See [architecture](architecture.md#branding) for what `SednaUiBrand.ToCss` emits.

The catalogue's own `App.razor` registers `SednaTheme.Sedna`, `.Forest`, `.Cobalt` and `.Graphite`
exactly this way, so the [Theme builder](https://www.sedna-ui.com/theme-builder) page's live switch has
several palettes to move between.

To change the **background** rather than the brand, set `Base` to the colour the canvas should be: the
chrome, the cards, the borders, the grey text and all three elevation levels follow, and so does the light
variant — see [branding §4.5](BRANDING.md#45-changing-the-base).

## Icons

[Remix Icon](https://remixicon.com) 4.9.1 is bundled in the package — no CDN and nothing extra to
install. Add the stylesheet:

```html
<link rel="stylesheet" href="_content/Sedna.UI/lib/remixicon/remixicon.css" />
```

Then use the classes on an `<i>`:

```html
<button class="btn btn--go btn--solid" type="button"><i class="ri-check-line"></i> <span>Approve</span></button>
<button class="btn" type="button" aria-label="Refresh"><i class="ri-refresh-line"></i></button>
```

Browse the full set at <https://remixicon.com>. Every catalogue example uses these class names.

An icon is a private-use character drawn by the font, and the bundled stylesheet gives each one an empty
alternative text, so it adds nothing to the accessible name of the button or link that holds it. A
control that shows only an icon still needs a name of its own — `aria-label`, as above. The font is
declared with `font-display: block`: the icon stays invisible for a moment instead of showing a
fallback box, and an app that wants it ready sooner preloads it:

```html
<link rel="preload" href="_content/Sedna.UI/lib/remixicon/remixicon.woff2" as="font" type="font/woff2" crossorigin />
```

The icons are licensed under the **Remix Icon License v1.0**, not this project's Apache-2.0. Displaying
them in an application requires nothing of you; see
[THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) for the restrictions that do carry through — chiefly
that you may not redistribute them as a standalone icon pack, or use one as a logo.

## The frame

The shell, sidebar, header and user widget are CSS classes, like everything else. There is no
`<AppShell>` and there will not be one — copy the markup from the catalogue's
[Shell and nav](https://www.sedna-ui.com/frame) page.

One thing markup cannot express is which navigation link is the current page. The package supplies it:

```razor
@using Sedna.UI

<a class="@Nav.CssClass("queue")" aria-current="@Nav.AriaCurrent("queue")" href="queue">
    <i class="ri-inbox-line"></i><span>Queue</span>
</a>
```

`CssClass` appends `active`; `AriaCurrent` returns `"page"` or null, which Blazor omits — the class
colours the item, `aria-current` is what is announced. Matching drops the query string and the fragment,
ignores a trailing slash, and requires a prefix match to end on a path segment, so `/queue` does not
light up on `/queue-archive`. **The link to the app root needs `NavLinkMatch.All`**, or it is active
everywhere.

These are pure functions and do not subscribe to `LocationChanged`. A page re-rendered by navigation
picks up the new state for free. A sidebar that survives navigation has to subscribe and call
`StateHasChanged`.

**Subscribe in the component that renders the links, not in the layout around it.** When a parent
re-renders, Blazor only hands new parameters to a child component whose parameters actually differ — so
a sidebar whose parameters are unchanged is skipped and goes on rendering the previous address. A
subscription one level too high looks right and does nothing: the active link then updates on the next
unrelated click rather than on navigation.

```csharp
// CatalogueSidebar.razor.cs — the component that reads the address subscribes to it.
protected override void OnInitialized() => Nav.LocationChanged += OnLocationChanged;
public void Dispose() => Nav.LocationChanged -= OnLocationChanged;
private void OnLocationChanged(object? sender, LocationChangedEventArgs e) => StateHasChanged();
```

## The C# surface

```csharp
// Program.cs
builder.Services.AddSednaUi();
```

That registers `ISednaUi`, a typed wrapper over the browser API — `ToastAsync`, `ShowModalAsync`,
`CopyTextAsync`, `SaveSettingAsync`, the command palette, and the rest of `sednaUi` — plus
`ISednaSettings`, `ISednaOverlays`, `ISednaGraphs` and `ISednaEditors`.

To present a modal, drawer or sheet that is its own component, place the host once in the layout,
inside the interactive render tree:

```razor
@* MainLayout.razor, after the .layout *@
<SednaOverlayHost />
```

Every member is a JavaScript call, so **none of them can run during prerendering**. Call them from an
event handler, or from `OnAfterRenderAsync(firstRender: true)`. They deliberately do not swallow the
exception prerendering raises: a call that silently did nothing would be far harder to find.

A function does not cross into C#, so where the script hands one over the C# member hands over data:
`ToastAsync` returns a `SednaToast` you can `DismissAsync` or `ReplaceAsync`, and
`SetTipsEnabledAsync(false)` is the C# form of `tips.gate`. An app not written in English sets
`SednaUiOptions.ToastDismissLabel`, the one word the library writes into the page itself.

To show something decided during prerendering — a toast from `OnInitializedAsync` — keep it as state
and show it from `OnAfterRenderAsync(firstRender: true)`; the catalogue's [Script and C#](https://www.sedna-ui.com/script) page has the recipe.

## Content Security Policy

The library needs nothing inline from a policy. Its stylesheet, its scripts, the engines its
surfaces import and the icon font are files under `_content/Sedna.UI/`, so `'self'` covers them; the
script sets styles through the CSSOM, which `style-src` does not govern, and evaluates no string.
The one inline element is `<SednaBrandStyle />`'s `<style>`, which takes the policy's nonce:

```razor
<SednaBrandStyle Nonce="@cspNonce" />
```

A policy for a Blazor Web App on Sedna.UI, with a fresh nonce per response:

```text
default-src 'self';
script-src 'self' 'nonce-{nonce}' 'wasm-unsafe-eval';
style-src 'self' 'nonce-{nonce}';
style-src-attr 'unsafe-inline';
img-src 'self' data: blob:;
font-src 'self';
connect-src 'self' wss:;
object-src 'self';
base-uri 'self';
frame-ancestors 'none'
```

- `'wasm-unsafe-eval'` is Blazor WebAssembly's, and only an app with WebAssembly components needs it.
- `style-src-attr 'unsafe-inline'` is for the app's own `style="…"` attributes — the knobs the
  catalogue sets inline, such as `style="--modal-width: 45rem"`. Drop it if the app writes none, or
  moves each into a class of its own.
- The policy blocks an inline event handler such as `onclick="…"`. A button that opens or closes a
  `<dialog>` is `command="show-modal" commandfor="id"` and `command="close" commandfor="id"` — the
  browser's own, with nothing to wire — and the reconnect and error bars use `data-status-action`. Any
  other call into `sednaUi` is made from the app's own script file or, in Blazor, from an `@onclick`.
- The catalogue serves exactly this policy, with a nonce of its own for each response and its one
  photograph host added to `img-src`, and a test fails on any violation of it on any page.
- `object-src 'self'` is for a PDF drawn in an `<object>`, as the PDF frame does. An app that shows none sets it to `'none'`.
- `wss:` is the interactive server circuit; name the host instead of the scheme where it is known.
- `img-src data: blob:` is for an image pasted into the rich-text editor before the app has stored it.
- Trusted Types cannot be enforced on a Blazor Web App page: `blazor.web.js` writes the rendered document
  into the page with `innerHTML` and a string, so with `require-trusted-types-for 'script'` the circuit fails
  on its first batch, whatever policy names are listed. What an app can use is report-only mode,
  `Content-Security-Policy-Report-Only: require-trusted-types-for 'script'; trusted-types sedna-ui-markdown`,
  which reports every sink on the page — Blazor's among them — and none of the library's: the Markdown
  editor's preview is drawn through the policy `sednaUi.md.policyName`, `sedna-ui-markdown`, and the
  catalogue tests this. A page the app serves without Blazor, which shows `sednaUi.md.render` output
  through the preview, can enforce with that one name listed.

## Writing pages

Copy markup from the catalogue at <https://www.sedna-ui.com/> rather than writing it from
scratch. Every page carries copy-pasteable HTML for its class family.

The site is built from `main` and can be ahead of the version you have installed. Each class, token and
example says which release first shipped it, so check that before copying something new.

## AI agents

The catalogue has an MCP server. Add one URL:

```json
{ "type": "http", "url": "https://www.sedna-ui.com/mcp" }
```

| Tool | What it answers |
|---|---|
| `search` | "What is there for a sortable table with status badges?" Returns references, never markup. |
| `get_guide` | Which part answers what the app's user has to do, and how to compose a page with it. |
| `get_example` | The exact markup for an example, byte-for-byte what the site renders. |
| `describe_class` | What a class does: its rules from the shipped stylesheet, its layer, its variants, and the attributes and pseudo-classes that put it in a state. |
| `get_page` | Everything on one page, or the list of pages. |
| `get_tokens` | The design tokens, for writing `brand.css`. |
| `check_markup` | Which classes in markup you wrote the stylesheet does not declare, and which names a release renamed or removed. |
| `describe_api` | A C# or `sednaUi` member: its signatures, its documentation and the examples that use it. |
| `get_changes` | What an upgrade asks of an app: the releases with a breaking change, the names renamed or removed, and what to write now. |
| `get_integration_guide` | This document, the branding recipe, the JavaScript surface, the rules, the graph's or the editor's reference, or — when upgrading — every class each release renamed. |

Pass `installedVersion` and the response names anything your version does not have.

Then copy the block in [`CLAUDE.consuming-app.md`](CLAUDE.consuming-app.md) into your app's `CLAUDE.md`.

## Upgrading and tooling

The package carries the tooling an app runs against its own files, matched to the installed version. In a
restored package they sit under `~/.nuget/packages/sedna.ui/<version>/`; the catalogue's
[Upgrading and tooling](https://www.sedna-ui.com/tooling) page has every snippet.

- **The class check** runs in the app's build with no setup. Each build reads the app's markup,
  stylesheets, C# and scripts for the names a release renamed or removed (classes, tokens, attributes,
  the ids of the state illustrations, C# and script members) and warns with the file and the line:
  `SEDNAUI001` with what to write now, `SEDNAUI002` with what to use instead, and `SEDNAUI003` for a place
  to look at, such as a class completed at run time.
  `<SednaUiClassCheck>false</SednaUiClassCheck>` turns it off, `<NoWarn>` silences one code,
  `SednaUiClassCheckExclude` leaves files out, and `SednaUiClassCheckFile` items replace the files it reads.
  The codes stay warnings under `TreatWarningsAsErrors`; a build with `-warnaserror` also takes
  `-warnnotaserror:SEDNAUI001;SEDNAUI002;SEDNAUI003` until the upgrade is done.
- **The rename script**, `tooling/rename-classes.py`, applies the renames between two versions to the
  app's files: `python3 -I <package>/tooling/rename-classes.py --from 0.27.0 --dry-run .` prints the diff,
  and the same line without `--dry-run` writes it. It changes a name only where it can tell that it is one,
  lists the places to do by hand, and never touches an id, an address or a sentence. A second run changes
  nothing.
- **The Stylelint config**, `tooling/stylelint/sedna-ui.stylelintrc.json`, reports a selector that names
  a class the library owns, a class or token a release renamed or removed, and a colour literal anywhere but
  as a token's value in `brand.css`. Copy it
  beside the app's own Stylelint config, extend it from there, and copy it again after each upgrade.
- **The agent skill**, `tooling/skills/sedna-ui/`, is the block in
  [`CLAUDE.consuming-app.md`](CLAUDE.consuming-app.md) as a skill. Copy the folder to
  `.claude/skills/sedna-ui/` in the app, or copy the block into the app's `CLAUDE.md`; one of the two,
  not both.
