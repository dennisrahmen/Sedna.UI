# Getting started

From a new Blazor project to a branded page inside a shell. Do *Install*, *Host page*, *The frame* and
*Branding* in this order. The sections after them are for looking up.

## Install

A new app needs the .NET 10 SDK or later:

```bash
dotnet new blazor -f net10.0 --interactivity Server --all-interactive -o MyApp
cd MyApp
dotnet add package Sedna.UI
```

Pin the version. Do not use a floating version range.

**Remove the template's own look.** Its Bootstrap and CSS stand outside the cascade layers, so they beat
every rule of the library, and both use names such as `.btn`, `.card` and `.page`:

```bash
rm -rf wwwroot/lib wwwroot/app.css Components/Layout/*.css Components/Layout/*.js \
       Components/Layout/ReconnectModal.razor Components/Pages/Counter.razor Components/Pages/Weather.razor
```

The same holds for an app that exists already: take out its Bootstrap, and see
[Your own CSS](#your-own-css) for the rest.

**Import the namespace** at the end of `Components/_Imports.razor`:

```razor
@using Sedna.UI
```

Without it a component of the package compiles with the warning `RZ10012` and renders as an unknown element:
no state illustration is drawn and no overlay opens.

**Register the services** in `Program.cs`, before `builder.Build()`:

```csharp
builder.Services.AddSednaUi();
```

It needs `using Sedna.UI;`. Leave the template's `app.MapStaticAssets();` in place: it sends the compressed
copies a publish writes, about a ninth of the size. `app.UseStaticFiles()` sends the files as they are.

Upgrading from `DR.Simple_UI`? See [Migrating from DR.Simple_UI](migrating-to-sedna-ui.md).

## Host page

The whole `Components/App.razor`:

```razor
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0, viewport-fit=cover" />
    <meta name="color-scheme" content="dark light" />
    <base href="/" />

    <script src="_content/Sedna.UI/js/Sedna.UI.boot.js"></script>
    <link rel="stylesheet" href="_content/Sedna.UI/lib/remixicon/remixicon.css" />
    <link rel="stylesheet" href="_content/Sedna.UI/css/Sedna.UI.css" />
    <link rel="stylesheet" href="@Assets["css/brand.css"]" />

    <ImportMap />
    <link rel="icon" type="image/png" href="favicon.png" />
    <HeadOutlet @rendermode="InteractiveServer" />
</head>
<body>
    <SednaStateArt />

    <div id="components-reconnect-modal">
        <div class="status-bar status-bar--reconnecting">
            <i class="ri-wifi-off-line"></i>
            <span>
                Connection lost. Reconnecting…
                <span class="status-bar-attempt">
                    attempt <span id="components-reconnect-current-attempt">1</span>
                    of <span id="components-reconnect-max-retries">8</span>
                </span>
            </span>
        </div>
        <div class="status-bar status-bar--paused">
            <i class="ri-pause-circle-line"></i>
            <span>Paused. Your work is held on the server.</span>
            <button class="status-bar-action" type="button" data-status-action="resume">
                <i class="ri-play-circle-line"></i> <span>Resume</span>
            </button>
        </div>
        <div class="status-bar status-bar--failed">
            <i class="ri-close-circle-line"></i><span>Could not reconnect.</span>
            <button class="status-bar-action" type="button" data-status-action="retry">
                <i class="ri-refresh-line"></i> <span>Retry</span>
            </button>
        </div>
        <div class="status-bar status-bar--resume-failed">
            <i class="ri-close-circle-line"></i><span>Could not resume the session.</span>
            <button class="status-bar-action" type="button" data-status-action="resume">
                <i class="ri-play-circle-line"></i> <span>Resume</span>
            </button>
        </div>
        <div class="status-bar status-bar--expired">
            <i class="ri-error-warning-line"></i><span>This session has expired on the server.</span>
            <button class="status-bar-action" type="button" data-status-action="reload">
                <i class="ri-refresh-line"></i> <span>Reload</span>
            </button>
        </div>
    </div>

    <div id="blazor-error-ui">
        <div class="status-bar status-bar--error">
            <i class="ri-alert-line"></i>
            <span>Something went wrong. Reload the page to carry on.</span>
            <button class="status-bar-action" type="button" data-status-action="reload">
                <i class="ri-refresh-line"></i> <span>Reload</span>
            </button>
            <button class="status-bar-dismiss" type="button" aria-label="Dismiss this message"
                    data-status-action="dismiss">
                <i class="ri-close-line"></i>
            </button>
        </div>
    </div>

    <Routes @rendermode="InteractiveServer" />

    <script src="_content/Sedna.UI/js/Sedna.UI.js"></script>
    <script src="@Assets["_framework/blazor.web.js"]"></script>
</body>
</html>
```

- **The order matters.** `Sedna.UI.boot.js` applies the stored theme before first paint. `brand.css` comes after
  the library's stylesheet. `Sedna.UI.js` comes before `blazor.web.js`, so `window.sednaUi` is there
  when a component first calls it.
- **Create `wwwroot/css/brand.css`** now, empty or as [Branding](#branding) shows it.
- **Link the library's files by these plain addresses**, not through `@Assets["…"]`: the address `@Assets`
  makes for a file of a package is served without compression. For the app's own files `@Assets` is right.
  To check a deployed app: `curl -sI -H 'Accept-Encoding: br' https://example.com/_content/Sedna.UI/css/Sedna.UI.css`
  answers `Content-Encoding: br`.
- **`SednaStateArt`** writes the [state illustrations](https://www.sedna-ui.com/state-art) into the page once, so
  `<svg class="state-art"><use href="#sedna-state-no-access" /></svg>` works anywhere. An app that shows
  [Mochi](https://www.sedna-ui.com/mochi) adds `<SednaMochi />` beside it.
- **`color-scheme`** colours the canvas before the stylesheet arrives. The first word is the app's default
  variant: `light dark` for an app that starts light, together with `data-variant-default="light"` on the boot
  script ([Options of the host page](#options-of-the-host-page)).

### Render mode

`@rendermode` stands on `Routes` and on `HeadOutlet`, so the layout is interactive too. Set on single pages
instead, it leaves the layout static: its buttons do nothing, and `ISednaOverlays` reports that no
`SednaOverlayHost` is rendered although the layout has one.

### `<base href="/">`

Required, before the asset lines. The asset addresses are relative: without a `<base>`, opening `/orders/4209`
directly asks for them under `/orders/` and the page has no styles and no interactivity. An app under a
sub-path names it with both slashes, `<base href="/admin/" />`.

A bare fragment resolves against the base too: `href="#main"` on `/orders` means `/#main`. `Sedna.UI.js` handles
a click on a bare fragment whose target is on the page: it scrolls there and moves the focus, without
navigating. Write the skip link and a validation summary's links that way. The address does not change, except
in a table of contents with `data-spy`; a link meant to be copied carries the page's path (`orders#totals`).

### `viewport-fit=cover`

Required. Without it `env(safe-area-inset-*)` is `0px` on every device and a phone's home indicator lies over the
bottom of a sheet, a toast and the reconnect bar. With it the page reaches the display's edges, and the library
keeps its own parts clear of them.

An element of the app's own on a viewport edge (an action bar, a cookie banner) takes `.sedna-safe-bottom`,
`.sedna-safe-top` or `.sedna-safe-inline`, on the element that has the background, and `100dvh` where it had
`100vh`. The tokens `--safe-block-start`, `--safe-block-end`, `--safe-inline-start` and `--safe-inline-end` hold the
same values, mirrored for `dir="rtl"`, which `env()` is not.

### The status bar

The two blocks in `<body>` replace Blazor's own reconnect and error messages. Without them Blazor draws its
own, unstyled. Translate the words; keep the ids and the attributes.

- Blazor shows one row of `#components-reconnect-modal` at a time. `--reconnecting`, `--failed` and `--expired` are
  required: without one of them that state is an empty bar. `--paused` and `--resume-failed` may be left out.
- `data-status-action` is wired by the library and works with the circuit down. `resume` and `retry` keep the
  reader's state and reload only when that fails.
- The bar is a child of the id, never the id itself: Blazor reveals `#blazor-error-ui` with an inline
  `display: block`.

The states are on [Status bar](https://www.sedna-ui.com/status-bar).

## The frame

The shell, sidebar, header and user widget are CSS classes, and the markup is the app's. This is the start of
one: a sidebar that folds, a header with a button for light and dark, and the page column.

`Components/Layout/MainLayout.razor`:

```razor
@inherits LayoutComponentBase
@implements IDisposable
@inject ISednaUi Ui
@inject ISednaSettings Settings
@inject NavigationManager Nav

<a class="skip-link" href="#main">Skip to content</a>

<div class="layout layout--responsive">
    <aside class="sidebar @(_collapsed ? "collapsed" : null)">
        <NavMenu />
    </aside>

    <div class="content">
        <header class="topbar">
            <button class="topbar-btn topbar-btn--start topbar-btn--rail" type="button" aria-label="Collapse the sidebar"
                    aria-pressed="@(_collapsed ? "true" : "false")" @onclick="() => _collapsed = !_collapsed">
                <i class="ri-side-bar-line"></i>
            </button>
            <div class="topbar-spacer"></div>
            <button class="topbar-btn" type="button" aria-label="Light theme" data-tip="Light or dark"
                    aria-pressed="@(Light ? "true" : "false")"
                    @onclick="@(() => Settings.SetVariantAsync(Light ? "dark" : "light"))">
                <i class="@(Light ? "ri-sun-line" : "ri-moon-line")"></i>
            </button>
        </header>

        <main class="page" id="main" tabindex="-1">
            @Body
        </main>
    </div>
</div>

<SednaOverlayHost />

@code {
    private bool _collapsed;
    private bool Light => Settings.Current.Variant == "light";

    protected override void OnInitialized()
    {
        Settings.Changed += Refresh;
        Nav.LocationChanged += Navigated;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;
        await Ui.ConfigureAsync();      // the options given to AddSednaUi
        await Settings.StartAsync();    // what the browser has stored
    }

    private void Refresh(SednaUiSettings settings) => InvokeAsync(StateHasChanged);

    // .page is the scroller and stays across a navigation. After Back or Forward this restores the place.
    private void Navigated(object? sender, LocationChangedEventArgs e) => _ = Ui.ScrollPageTopAsync();

    public void Dispose()
    {
        Settings.Changed -= Refresh;
        Nav.LocationChanged -= Navigated;
    }
}
```

`Components/Layout/NavMenu.razor`:

```razor
<div class="brand">
    <div class="brand-logo" style="background: var(--brand-solid)"></div>
    <div class="brand-text"><strong>My app</strong></div>
</div>
<nav class="nav" aria-label="Main">
    <div class="nav-scroll">
        <NavLink class="nav-link" href="" Match="NavLinkMatch.All" data-tip="Overview">
            <i class="ri-home-4-line"></i><span>Overview</span>
        </NavLink>
        <NavLink class="nav-link" href="orders" data-tip="Orders">
            <i class="ri-shopping-bag-3-line"></i><span>Orders</span>
        </NavLink>
    </div>
</nav>
```

A page is the children of `.page`, one after the other. `Components/Pages/Home.razor`:

```razor
@page "/"
@inject ISednaUi Ui

<PageTitle>Orders today</PageTitle>

<div class="page-head">
    <div class="page-head-text">
        <h1>Orders today</h1>
        <p>What has to go out before the last pickup.</p>
    </div>
    <div class="page-head-actions">
        <button class="btn btn--brand btn--solid" type="button" @onclick="@(() => Ui.ToastAsync("Order created", ToastKind.Go))">
            <i class="ri-add-line"></i> <span>New order</span>
        </button>
    </div>
</div>

<section class="card">
    <div class="card-head">
        <h2>Next to go out</h2>
        <span class="badge badge--warn">1 on hold</span>
    </div>
    <table class="table" aria-label="Orders to send today">
        <thead>
            <tr><th scope="col">Order</th><th scope="col">State</th><th class="col-num" scope="col">Items</th></tr>
        </thead>
        <tbody>
            <tr><td>ORD-4209</td><td><span class="badge badge--go">Packed</span></td><td class="col-num">12</td></tr>
            <tr><td>ORD-4204</td><td><span class="badge badge--warn">On hold</span></td><td class="col-num">3</td></tr>
        </tbody>
    </table>
</section>
```

- **`NavLink` marks the current page**: it writes `aria-current`, which the stylesheet paints. The link to the root
  needs `NavLinkMatch.All`, or it is current everywhere. Where the markup is no plain link (an open group, an area),
  `ActiveLink` answers the same question: `Nav.IsActive("orders")`, `Nav.AriaCurrent("orders")`. It does not listen
  for navigation: the component that renders the links subscribes to `LocationChanged` itself, because Blazor
  skips a child whose parameters have not changed.
- **`.layout--responsive`** folds the sidebar to its icons on a narrow window, where each `data-tip` is the link's
  label. [Shell](https://www.sedna-ui.com/frame) and
  [Nav layouts](https://www.sedna-ui.com/nav-layouts) have the other arrangements, such as a bottom bar on a phone.
- **`SednaOverlayHost`** shows modals, drawers and sheets that are components of their own; see
  [The C# surface](#the-c-surface).
- The template's `NotFound.razor` and `Error.razor` are plain text in the frame. Replace them with those of
  [Common pages](https://www.sedna-ui.com/common-pages): copy
  [Not found](https://www.sedna-ui.com/common-pages#not-found) into `NotFound.razor`, without its sidebar and
  topbar, which your layout has. Give the page a `<PageTitle>`, and make its title an `<h1 class="empty-state-title">`:
  the template's page has neither, so the tab stays empty and `FocusOnNavigate` has nothing to focus.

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

**To change the background**, set `--base` to the colour the dark canvas should be. The chrome, the cards, the
borders, the grey text and the elevation levels follow, and so does the light variant
([branding §4.5](BRANDING.md#45-changing-the-base)). Do not override `--bg`, which moves one of them.

**To set one role by hand**, where the colour worked out is not the one you need, write it for each variant in these
two blocks. They leave high contrast and forced colours to the library, and name the subtree of an element with
its own `data-variant`:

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

An app that sets `data-contrast="off"` and wants its roles there too, under a system that asks for more contrast,
repeats both inside `@media (forced-colors: none) and (prefers-contrast: more)` with `[data-contrast="off"]` in place
of `:not([data-contrast="more"])`. The [theme builder](https://www.sedna-ui.com/theme-builder) writes all of this.

Everything else is plain at `:root`: the main colours, a radius, a width, a font. Set the main colours on `:root`
and not on a descendant, because the ramps are worked out there.

Redefine only tokens the library already declares. **Never declare a new `--` name the library does not
define** — a future version may introduce that name with a different meaning and your app breaks on
upgrade.

If a value is missing, [request it](../CONTRIBUTING.md). Until it ships, use an app-prefixed variable
(`--myapp-…`) in your own stylesheet rather than a bare name in the shared namespace. Do not override
library classes to work around it. See [architecture](architecture.md#the-token-contract). Every token is on
[Tokens](https://www.sedna-ui.com/tokens).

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

`brand.css` is enough for one brand. An app with several themes to choose from, or one that picks a brand per
customer, registers them:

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

`SednaTheme.Forest`, `.Cobalt` and `.Graphite` ship as examples. The boot script needs the name of a `Default` that is
not `sedna`: see [The default theme](#the-default-theme).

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

## Icons

[Remix Icon](https://remixicon.com) 4.9.1 is bundled in the package, and the host page links it. Use its classes on
an `<i>`:

```html
<button class="btn btn--go btn--solid" type="button"><i class="ri-check-line"></i> <span>Approve</span></button>
<button class="btn" type="button" aria-label="Refresh"><i class="ri-refresh-line"></i></button>
```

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

## The C# surface

`AddSednaUi()` registers `ISednaUi`, a typed wrapper over the browser API (`ToastAsync`, `ShowModalAsync`,
`CopyTextAsync`, `SaveSettingAsync`, the command palette and the rest of `sednaUi`), and `ISednaSettings`,
`ISednaOverlays`, `ISednaGraphs` and `ISednaEditors`.

A dialog of a few lines is a `<dialog class="modal" id="…">` in the page, opened with `ShowModalAsync(id)`. One that is
a component of its own is opened with `ISednaOverlays.ShowAsync<TComponent, TResult>` and shown by the
`<SednaOverlayHost />` in the layout, which has to be interactive ([Render mode](#render-mode)).

Every member is a JavaScript call, so **none of them can run during prerendering**. Call them from an
event handler, or from `OnAfterRenderAsync(firstRender: true)`. During
prerendering they throw.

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
Two inline elements take the policy's nonce: the framework's `<ImportMap />`, and `<SednaBrandStyle />` in an app
that registers a theme.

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

Send it from `Program.cs`, right after `builder.Build()`, with `policy` holding that text on one line:

```csharp
app.Use(async (context, next) =>
{
    var nonce = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
    context.Items["csp-nonce"] = nonce;
    context.Response.Headers.ContentSecurityPolicy = policy.Replace("{nonce}", nonce);
    await next();
});
```

and read it in `App.razor`, which is rendered on the server for each request:

```razor
<ImportMap nonce="@Nonce" />
<SednaBrandStyle Nonce="@Nonce" />

@code {
    [CascadingParameter] private HttpContext? Http { get; set; }
    private string? Nonce => Http?.Items["csp-nonce"] as string;
}
```

- `'wasm-unsafe-eval'` is Blazor WebAssembly's, and only an app with WebAssembly components needs it.
- `style-src-attr 'unsafe-inline'` is for the app's own `style="…"` attributes — the knobs the
  catalogue sets inline, such as `style="--modal-width: 45rem"`. Drop it if the app writes none, or
  moves each into a class of its own.
- The policy blocks an inline event handler such as `onclick="…"`. A button that opens or closes a
  `<dialog>` is `command="show-modal" commandfor="id"` and `command="close" commandfor="id"` — the
  browser's own, with nothing to wire — and the reconnect and error bars use `data-status-action`. Any
  other call into `sednaUi` is made from the app's own script file or, in Blazor, from an `@onclick`.
- The catalogue serves exactly this policy, with a nonce of its own for each response, and a test fails on
  any violation of it on any page.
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

## Options of the host page

None is required.

### `configure()` options

| Option | Default | Purpose |
|---|---|---|
| `notifyIcon` | `null` | Icon for desktop notifications. |
| `langCookie` | `false` | Mirror the language into a cookie for server-side prerendering. Set `data-lang-cookie="true"` on the boot script as well, so the cookie is there before the first paint. |
| `storagePrefix` | `sedna.` | See below. Rarely needed. |
| `themeDefault` | `sedna` | Which theme name applies with nothing stored. See [The default theme](#the-default-theme). |
| `toastDismissLabel` | `Dismiss` | The accessible name of a toast's close button, the one word the library writes. |
| `toastPile` | `false` | Pile the toasts, newest in front, opened under the pointer or the focus. |
| `toastLimit` | `0` | How many toasts show at once; the older ones wait. `0` shows every one. |

In C# they are set in `AddSednaUi(o => …)`, and the layout's `ISednaUi.ConfigureAsync()` pushes them to the script.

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
is up. An app that sets neither has `sedna` in both.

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

- **Nothing stored, nothing written.** Style the default without the attribute and the stored choice
  with it.
- **A name is a lowercase token**, `^[a-z][a-z0-9-]*$`. Any other name is ignored. The value is
  written as an attribute value and nothing else.
- **Store it through the library**: `sednaUi.settings.save('mochi', 'off')` or
  `Ui.SaveSettingAsync("mochi", "off")`. Both write `<prefix>mochi` and apply it, and `apply()` keeps
  every listed attribute in step with storage — when the key is gone, what the host page wrote for itself
  comes back, or no attribute. An app writing the key some other way sets the attribute itself.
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

## Writing pages

Copy markup from the catalogue at <https://www.sedna-ui.com/> rather than writing it from
scratch. [Page recipes](https://www.sedna-ui.com/page-recipes) are whole pages, and the
[design guide](https://www.sedna-ui.com/design-guide) says which part answers which job.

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
| `check_markup` | What is wrong with markup you wrote: unknown and renamed names, a part outside its block, a control without a name. |
| `describe_api` | A C# or `sednaUi` member: its signatures, its documentation and the examples that use it. |
| `get_changes` | What an upgrade asks of an app: the releases with a breaking change, the names renamed or removed, and what to write now. |
| `get_integration_guide` | This document and the others: the host page, branding, the script, the rules, accessibility, each surface, and the steps of an upgrade. |

Pass `installedVersion` and the response names anything your version does not have.

Then give the agent the rules, as [`CLAUDE.consuming-app.md`](CLAUDE.consuming-app.md) says: a short block for the app's
`CLAUDE.md`, and the skill for the rest.

## Upgrading and tooling

The package carries the tooling an app runs against its own files, matched to the installed version. In a
restored package they sit under `~/.nuget/packages/sedna.ui/<version>/`; the catalogue's
[Upgrade tools](https://www.sedna-ui.com/tooling) page has every snippet.

- **The class check** runs in the app's build with no setup. Each build reads the app's markup,
  stylesheets, C# and scripts for the names a release renamed or removed (classes, tokens, attributes,
  the ids of the state illustrations, C# and script members) and warns with the file and the line:
  `SEDNAUI001` with what to write now, `SEDNAUI002` with what to use instead, and `SEDNAUI003` for a place
  to look at, such as a class completed at run time.
  `<SednaUiClassCheck>false</SednaUiClassCheck>` turns it off, `<NoWarn>` silences one code,
  `SednaUiClassCheckExclude` leaves files out, and `SednaUiClassCheckFile` items replace the files it reads.
  The codes stay warnings under `TreatWarningsAsErrors`; a build with `-warnaserror` also takes
  `"-warnnotaserror:SEDNAUI001;SEDNAUI002;SEDNAUI003"` until the upgrade is done.
- **The rename script**, `tooling/rename-classes.py`, applies the renames between two versions to the
  app's files: `python3 -I <package>/tooling/rename-classes.py --from 0.27.0 --dry-run .` prints the diff,
  and the same line without `--dry-run` writes it. It changes a name only where it can tell that it is one,
  lists the places to do by hand, and never touches an id, an address or a sentence. A second run changes
  nothing.
- **The Stylelint config**, `tooling/stylelint/sedna-ui.stylelintrc.json`, reports a selector that names
  a class the library owns, a class or token a release renamed or removed, and a colour literal anywhere but
  as a token's value in `brand.css`. Copy it
  beside the app's own Stylelint config, extend it from there, and copy it again after each upgrade.
- **The agent skill**, `tooling/skills/sedna-ui/`, is the rules for an agent. Copy the folder to
  `.claude/skills/sedna-ui/` in the app, and again after each upgrade.
