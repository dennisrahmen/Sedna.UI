# Sedna.UI — conventions

Shared UI layer for Blazor apps. A UI fix is made here once, not re-copied into each app.

Stack: **.NET 10 / Blazor / server-side Razor**. `net10.0`, `LangVersion latest`, `Nullable enable`,
`ImplicitUsings enable`, `TreatWarningsAsErrors true`, xUnit.

## Three tiers

Every piece of UI belongs to exactly one tier, and one question decides which: **who writes the markup
on screen?**

**Tier 1 — the frame.** Shell, sidebar and nav, header, bottom bar, user widget, drawer, modal shell.
Each part is a component of its own: the app writes the parts it needs and combines them as it likes.
The catalogue's Shell page shows finished combinations to start from.

**Tier 2 — the paint.** Tables, forms, cards, badges, buttons, panels, alerts. The app writes plain HTML
and applies the classes.

**Tier 3 — the surfaces.** What the library draws or drives itself, because there is nothing for the
app to write: a toast, the hover-hint bubble, a graph's canvas, the document inside a rich-text editor.
The app writes everything around a surface — its toolbar, legend, filters, menu, panel, empty state — as
tier 2 markup, and hands the surface its data.

**Tiers 1 and 2 are CSS classes, and nothing else.** Do not add a `<DataTable>`, a `<Card>` or an
`<AppShell>` — the frame is markup on the catalogue's Shell page, copied like everything else.
Adding UI means adding classes and a catalogue page.

**Tier 3 has a contract instead of exceptions.** The surfaces, how each reaches a page, and the rules
every one meets are in `docs/surfaces.md` — the registry the tests read. A surface is admitted by the
owner and by passing that contract; nothing in this file changes when one is added. See **Tier 3 —
surfaces** below.

## Exact in every state, combined in any way

Every component is exact in every state it supports, at every size it offers and in every theme, and it
stays exact beside and inside any other component. An app builds its own UI from the parts; nothing in
the library assumes one layout, one app or one combination.

What only one app needs is reached in this order:

1. **A token** — the component's own value, redefined in the app's `brand.css` or set inline.
2. **A variant** — a modifier class the library ships.
3. **A class of the app's own**, prefixed with the app's name, on the element. The library never
   declares that name, so it survives every upgrade.

An app never writes a rule for a class name the library owns. A need that recurs across apps becomes a
token or a variant here, and a component that lacks a state, a size or a token its family has is a
defect, not a missing feature.

## Markup belongs to the app

**The library never stands in for markup the app would otherwise write.** A component hides the CSS,
the HTML and the JS behind a tag, and an agent cannot read or edit what it cannot see — so the markup
stops being greppable, copyable and reviewable. That is the whole objection, and it decides every case
below.

**The test: after this ships, does the app still author the markup it renders?**

Three kinds of code pass it, and they are the only kinds that may exist beside the stylesheet — apart
from a tier 3 surface, which answers to its own contract:

- **Infrastructure components** emit no UI. `SednaBrandStyle` writes a `<style>` of brand tokens into
  `<head>`; `SednaStateArt` writes the state illustrations' `<symbol>` sprite into `<body>`, and `SednaMochi` Mochi's. Removing
  one leaves a reader able to see every line their page renders — they would only write plumbing by
  hand.
- **Presenters** show, hide and await markup the app wrote. `ISednaUi.ShowModalAsync(id)` opens the
  app's `<dialog>` — a modal, a drawer or a sheet — and completes with its `returnValue` when it
  closes. `ISednaOverlays.ShowAsync<TComponent, TResult>` renders an app component through
  `SednaOverlayHost`, opens the `<dialog>` that component wrote, and completes with the result it
  closed with. `ISednaUi.PresentToastAsync` clones a toast the app wrote in a `<template>` into the
  library's toast stack, and its handle's `ResultAsync` completes with the value of the control the
  reader pressed; `ISednaUi.OpenMenuAtAsync` opens the app's `.menu` at a point. **A presenter never
  adds an element the app did not write.** Presenters are for overlays opened by app logic; a popover or
  a menu opened by its trigger's own attribute needs none.
- **State helpers** compute what markup cannot express. `ActiveLink` answers which link is the current
  page, as `aria-current`; `SednaSort` renders `aria-sort`, `SednaPager` picks the page numbers to show,
  `SednaTabs` renders a managed tablist's attributes, `SednaPanels` settles a panel grid's arrangement, `SednaQrPayload` writes the standard QR payload strings. Pure functions, no interop, nothing held.

**Tier 3 is where the library draws, and nowhere else.** A surface draws only what has no author —
the app's data or the app's one line — and the rule above still holds around it: every element and
every word beside a surface is the app's. A confirmation dialog, the command palette and the header
search's results were all once drawn by the script and were moved to app markup, because each had
something to author; that is the test a proposed surface fails or passes.

**A list the script fills comes from the app's `<template>`.** Where the script renders rows from data —
the palette's commands, the header search's results — the app writes the container and a `<template>`
per row shape, and the script clones it and fills `data-*` slots. Every element and every word on
screen is then the app's, in the app's language.

## The interop boundary

**The script never goes looking for .NET.** Parts change the DOM and dispatch events that Blazor's
bindings pick up. A part may do two more things, and only these:

- **Complete a call the app is awaiting.** `ShowModalAsync` completing when the dialog closes is one
  call finishing, not the library calling in.
- **Invoke a reference the app handed it and owns.** `ISednaSettings` passes a `DotNetObjectReference`
  to `watchSettings`, and creates and disposes it; the script invokes that one object and nothing else.
  The script never creates, finds or keeps a reference of its own.

**The test: who owns and disposes the reference?** If it is the app, the call is allowed. If the script
would have to hold one to make a feature work, the feature is designed wrong.

**A function does not cross the boundary; a handle does.** Where a JavaScript member takes or returns a
function, the C# member takes or returns data naming the same thing — an id, a boolean — and the script
keeps the function in a table keyed by it, as `watchSettings` does.

**A call that waits on the reader passes a `CancellationToken`.** Blazor applies a one-minute timeout
to every interop call that does not, so a dialog left open for a minute would throw into the app.

The package is the stylesheet, the script, the icons, the token export, the engines of the tier 3
surfaces that ship one, and the C# surface above: `ActiveLink`, `SednaSort`, `SednaPager`, `SednaTabs`, `SednaPanels`, `SednaQrPayload`, `ISednaUi`, `ISednaSettings`,
`ISednaOverlays`, `ISednaGraphs`, `ISednaEditors`, `SednaContract` and `AddSednaUi()` — plus the app's
tooling: the class check the app's build imports, the rename maps and `rename-classes.py`, the Stylelint
config and the agent skill. The class check is MSBuild and a task the package carries under `tasks/`, never a
second package or an analyzer. Most of this library is CSS.

## The stylesheet and the script are generated

Edit `src/Sedna.UI/css-parts/*.css`, `js-parts/*.js` or a surface's `<name>-parts/*.js`, then run
`build/bundle-css.sh` / `build/bundle-js.sh`. Never edit `wwwroot/css/Sedna.UI.css`,
`wwwroot/js/Sedna.UI.js` or a surface's module under `wwwroot/js/` — `Sedna.UI.graph.js`,
`Sedna.UI.editor.js`, `Sedna.UI.orb.js`, `Sedna.UI.chart.js`, `Sedna.UI.qr.js`,
`Sedna.UI.signature.js`, `Sedna.UI.crop.js`, `Sedna.UI.barcode.js`, `Sedna.UI.json-view.js`, `Sedna.UI.gantt.js` — nor anything under `readable/`. All are generated, and a test fails if a
bundle and its parts disagree.

Each bundler writes two copies: `src/Sedna.UI/readable/<name>`, every comment kept, which ships in the
package for reading and is never served; and `wwwroot/…`, the same text with its comments taken out
by `build/strip-comments.py`, which is what a browser downloads. Nothing else is done to the served
copy — no renaming, no collapsing — so DevTools still shows readable code.

Parts are **discovered**, not listed: the generator reads the directory, so adding a file is the whole
job and nothing can be left out. Order is the byte-ordinal filename order, which is why every part
carries an `NN-` prefix and the build fails without one. Conventions for writing a part are in a
`CLAUDE.md` inside each parts directory.

One file of each ships. The parts sit outside `wwwroot` so they are not static web assets: an app has
exactly one stylesheet path and one script path. Do not add a runtime loader for the parts — JS-injected
CSS leaves content unstyled until scripts run, and `@import` serialises the requests.

**A shipped surface's module is the one kind of script an app never references.** Each one
named above is an ES module that `Sedna.UI.js` imports, relative to itself, the first time a page shows
its element, such as a `[data-graph]` or a `[data-editor]` — so a page without one never downloads it or the engine
it imports, and the host page stays exactly as `docs/getting-started.md` writes it. Each is generated
from its `<name>-parts/` like the main script, and one loader, `js-parts/42-surfaces.js`, finds, holds,
starts and disposes them all. Nothing but a tier 3 surface is loaded this way: a behaviour every page may
need belongs in `Sedna.UI.js`.

`Sedna.UI.boot.js` stays standalone. It runs in `<head>` before first paint; bundling it into the
main script would defeat its purpose.

## No hard-coded colours

Every colour, tint and shadow in `wwwroot/css/Sedna.UI.css` resolves through a token declared in one
of the `:root` blocks. No hex, no `rgb()`, no colour keyword anywhere else in the file.

**One scoped exception: the colour picker's spectrum.** `css-parts/45-colour-picker.css` declares the
hue rainbow, the area's white and black and the pure hue as `--spectrum-*` properties on
`.form-color-picker`, with literal values, because a spectrum is the same in every theme. A literal is
allowed on a `--spectrum-*` declaration in that part and nowhere else; no token block declares or remaps
one. `ColourTests` names the part and the prefix, and fails on a literal anywhere else — in another part,
or in that part outside a `--spectrum-*` declaration. Do not add a second exception.

The guards in `src/Sedna.UI.Tests/Css/` also enforce that:

- every `var(--x)` used is declared;
- token blocks declare only custom properties;
- the light and colour-blind blocks only remap tokens and never override a selector, which is what keeps
  CSS load order irrelevant;
- `font-family` rides `var(--font-sans)` / `var(--font-mono)`;
- nothing in the file names a real ticket, host, address or company — see **No real names** below.

Adding a token is a minor version. Renaming or removing one is major.

## Out of scope

App-specific business UI stays in the app that owns it: its own workflow panels, its own overlays and
guided tours, styling for a particular integration's output, page-specific grids. If a class knows
what the app is *for*, it belongs to the app.

**A tier 3 surface is the one way the library draws for the app or dresses another engine's output** —
the graph ships cytoscape.js, the rich-text editor Quill. The registry in
`docs/surfaces.md` names them, so the rule above does not remove them, and "one engine per job" keeps
a second from being added beside one.

Permanently out of scope:

- MudBlazor, Syncfusion, Radzen, Tailwind.
- Wrapping tables, forms or page content in components.
- Wrapping the frame in components. The frame is markup, not a component tree; do not introduce one.

  This bans components that **hide markup**. It does not ban components outright — see **Markup
  belongs to the app** above for the three kinds that are allowed.
- Library-drawn UI outside tier 3: a confirmation, a prompt, an alert box built by the script. The app
  writes it as a modal and a presenter shows it.
- **The package** loading anything from a remote URL at runtime. Everything it needs ships inside it,
  so no host outage can affect a customer site. The catalogue application is a web server, and that
  rule is about the package.
- **Any third-party package reference in the library.** `Microsoft.AspNetCore.Components.Web` is the
  only dependency and is unavoidable — `NavigationManager`, `NavLinkMatch` and `IJSRuntime` live there.
  A third-party package is the same exposure moved to build time: a supply-chain risk, a licence to
  audit, and a transitive version conflict in every consuming app. A test fails on one, and
  `build/verify-package.sh` asserts the packed dependency list is exactly that one name. Vendored
  browser code is not a package reference and is held to its own rules instead: Remix Icon under
  **Icons**, a surface's engine under **Tier 3 — surfaces** — pinned, checksummed, licence-checked,
  committed, and loaded by nothing but the library's own code.
- A second engine for a job a surface already does, and any vendored code under a copyleft licence.
  cytoscape-svg is the plugin this rules out today: it is GPL-3.0, and the graph's SVG export is
  Sedna.UI's own instead.
- A second icon set. Remix Icon is bundled and is the only one. The state illustrations in
  `StateArt/Sedna.UI.states.svg` are not one: an icon set is a vocabulary a page draws from,
  and that file is fixed pictures of fixed states, embedded in the assembly and
  written into the page by `SednaStateArt` — never a static web asset, because WebKit renders an
  external `<use>` without the page's colours. Adding a state is a minor version;
  adding a drawing an app picks between is the thing this bans.

## No real names

This repository is public and the catalogue is a public website. **Nothing in either may name a real
organisation, customer, employer, internal application, internal host, internal ticket or real
person.** Not in an example, not in page prose, not in a class name, not in a test fixture, not in a
comment, not in a commit message, and not in a pull request.

The reason is that the boundary is invisible from inside. A hostname or a product name lifted from a
real system reads as ordinary demo content to whoever wrote it and as a disclosure to everybody else,
and it is being published the moment it lands on `main` — a later edit removes it from the working
tree and not from the history or from anyone's clone. So the rule is that it never gets committed,
rather than that it gets cleaned up.

What to write instead:

- **People** — the demo identity is Alex Fischer, `alex.fischer@example.com`. Other fictional names
  already in the examples may be reused; do not invent one that could belong to a colleague.
- **Domains and e-mail** — `example.com`, `example.org`, `example.net`, `example.gov` (RFC 2606).
- **Addresses** — the documentation ranges, `192.0.2.0/24`, `198.51.100.0/24`, `203.0.113.0/24`
  (RFC 5737). Never a private or link-local address: a real-looking internal address in a
  copy-pasteable field reads as a real system's.
- **Hosts and systems** — a generic role plus a number, `orders-console-01`, `src-db-14`,
  `build-runner-04`. No site code, no company prefix.
- **Companies** — `Northwind Retail`, the well-known fictional sample, or nothing at all.
- **Third-party technology is not covered by this.** Naming Remix Icon, Railway, nuget.org or
  Chromium is describing a dependency, and the notices file has to.
- **An attribution is not covered by this either.** A photographer credited beside their own
  photograph is the opposite of a disclosure — it is the credit the licence asks for, and leaving it
  off to satisfy this rule would be the actual wrong. Credit them where the work is; do not use a
  real person's name for anything else.

**The tests match shapes, never names, and there must be no deny-list**: a list of forbidden names is itself a
published list of those names. The example guard and the two in `ScriptContractTests` match the form of a real
thing — a ticket number, a public body or a company's legal form, an internal DNS label, a private address
range — in the examples, and in the script and the stylesheet **with their comments**, which ship in
`readable/`. A name that fits no shape is caught by review and nothing else.

## The catalogue

`src/Sedna.UI.Catalogue/` — a Blazor Web App with interactive server rendering, deployed to
<https://www.sedna-ui.com/>. One page per class family, with copy-pasteable markup. Add
catalogue pages as classes are added; a class with no page is a class nobody can find.

- **Single source of CSS.** The app serves the library's own static web assets from `_content/Sedna.UI/…`,
  never a copy.
- **The catalogue does not ship in the package.**
- The site is built from `main` and can be ahead of any release, so every class, token and example carries
  `since`. Keep that data working.
- **Write each example once, as a file under `Examples/`**: a `.razor` file of plain HTML with no Razor syntax,
  which the page renders and prints. `Examples/Interop/` is the one exception.
- Adding a page: the `.razor` file, its line in `CataloguePages`, its entry in the design guide.
- `catalogue.css` styles only `.cat-*` and `.ex-*`, and the app's own JavaScript never writes to the DOM.

`src/Sedna.UI.Catalogue/CLAUDE.md` has the rest.

### The design guide

`docs/design-guide/` is the design guide's one home: `principles.md`, and per catalogue group a
`components/<group>.json` of entries — what each page is for, what it is combined with, what it is
not for, which user goals it answers — and a `goals/<group>.json` of the goals whose primary answer
is in that group. The `/design-guide` page, the "Goes well with" section at every page's foot, the topbar search
and the MCP server's `search`, `get_guide` and `get_page` read them. Each entry is stamped against
its page, its examples and the parts behind the classes it teaches, so **changing a component fails
`GuideStampTests` until its entry has been reviewed** — read the entry, correct it, then run the
`build/guide-stamp.sh <route>` the failure names. Adding a page means adding its entry. The schema,
the rules and the workflow are in `docs/design-guide/README.md`.

### The MCP server

`/mcp` on the same app: public, unauthenticated and read-only. **There must never be a tool that writes**: a
client honouring the read-only hint calls these without prompting. Its rules are in
`src/Sedna.UI.Catalogue/CLAUDE.md`, its contract and limits in `docs/architecture.md`.

## Structure

`docs/development.md`, **Layout**, lists every directory and script. What it means while editing:

- The projects live under `src/`, with tests beside the project they test. `dotnet test src/Sedna.UI.Tests`
  passes with the catalogue project deleted.
- **One package ships from this repo.** The catalogue is a second project and never a second package
  (`IsPackable=false`, asserted by `PackageConfigTests` and `build/verify-package.sh`).
- **Do not state a count of anything in prose**: files, classes, tokens. Where a number matters, a script
  calculates it — `build/css-inventory.sh`, `build/api-inventory.sh`, `build/release-inventory.sh`.
- `class-history.json`, which `since` is read from, is generated by `build/class-history.sh` and **never
  committed**. Run it after cloning and after fetching a tag.
- **A directory's own `CLAUDE.md` holds the rules that apply only inside it.** Read it before adding a file
  there: `css-parts/`, `js-parts/`, `graph-parts/`, `editor-parts/`, `chart-parts/`, `orb-parts/`, `qr-parts/`,
  `signature-parts/`, `crop-parts/`, `barcode-parts/`, `json-view-parts/`, `gantt-parts/` and `src/Sedna.UI.Catalogue/`.

Keep `README.md` short — hero, badges, the three-tier summary, versioning, licence, links into `docs/`.
Detail belongs in `docs/`.

Documentation is written as documentation: state what to do and what the rules are. Do not narrate design
rationale or explain why a choice was made unless the reason changes what a reader should do.

### README.md is also the nuget.org readme

No raw HTML, and every image and link absolute: both look right on GitHub and fail on the package page.

## Brand assets

`assets/brand/README.md` says which file to reach for and holds the palette; the manual is
`docs/BRANDING.md`. While editing:

- Pick a PNG by size: the ladder switches between the mark's three drawings by itself. Where the background
  is unknown, use `sedna-ui-tile-*`.
- **For anything web-facing use the PNG wordmarks and lockups, never the SVGs**: those set live text in a font
  a machine may not have, and nothing errors.
- Three names are pinned by tests because they fail quietly when renamed: `sedna-ui-tile-128.png` (the package
  icon), `sedna-ui-social-preview.png` (the README hero), and the catalogue's own copies `favicon.ico` and
  `logo.png`, which have to be updated with their source.
- The font in `assets/brand/font/` is a brand asset only: never in `wwwroot`, never a `@font-face`.

## Icons

Remix Icon is bundled at `wwwroot/lib/remixicon/` and is the only icon set. Change it with
`build/vendor-remixicon.sh` alone, then update the version in `THIRD-PARTY-NOTICES.md` and the docs
(`docs/development.md`, **Updating the icon font**). Its own licence applies, not this repo's: never offer the
icons as an icon pack, and never use one as a logo or an app icon.

## Tier 3 — surfaces

`docs/surfaces.md` is the registry and the contract; read it before touching a surface or proposing
one. What it means while editing:

- **A surface without a row does not exist.** `SurfaceRegistryTests` reads the table and checks every
  file a row names; `SurfacePageTests` checks the catalogue pages and their tier 3 badge. A script part
  that puts an element a reader sees on the page, and is not a surface's, fails the registry test.
- **The frame around a surface is tier 2.** A tooltip, a menu, a side panel, a legend, an
  announcement: app markup the script fills with `textContent` and places. No `innerHTML` in a
  surface's script, and a test says so.
- **Colour through tokens, resolved in the browser**, never a literal handed to an engine — the same
  test reads every surface's script for one.
- **Vendored engines** live under `wwwroot/lib/<engine>/`, written by a `build/vendor-*.sh` script
  through the shared `build/vendor-npm.py`:
  each package pinned to a version and to the sha512 of its registry tarball, checked before anything
  is written, its licence copied beside it, and upstream's text shipped unchanged under a provenance
  header — an ES module as it is, a UMD or CommonJS build wrapped in a module scope. A `VENDORED.txt`
  lists what is there, the output is committed so the build needs no network, and `--check` compares
  the committed files with a fresh vendor. After changing a version, update `THIRD-PARTY-NOTICES.md`; a
  test holds it against `VENDORED.txt`. Every package must be MIT, BSD-3-Clause or Apache-2.0, and its
  licence file must say so — the script stops on anything else, including a copyleft licence.
- **Only the library imports an engine**, by relative path from its own module. An app reaches one
  through a handle, documented as unversioned — the graph's `cy`, the editor's `quill` — and never by
  importing a file under `lib/`.
- **One loader.** `js-parts/42-surfaces.js` finds a shipped surface's elements, holds them on a
  prerendered Blazor page, starts each as it comes near the viewport and disposes each whose element has
  gone. A new shipped surface registers with it; it does not write a second one.

Each surface has a reference in `docs/` — `graph.md`, `charts.md`, `editor.md`, `orb.md`, `qr.md`,
`signature.md`, `crop.md`, `barcode.md`, `json-view.md`, `gantt.md` — and a guide in its `<name>-parts/CLAUDE.md`. In all of them **the keyboard is not
optional**: a change that leaves something unreachable without a pointer is a regression.

## Naming

- CSS classes: semantic, lowercase-kebab, no app or vendor prefix. Library-owned utilities that need a
  namespace use `sedna-` (`.sedna-scroll`, `.sedna-tip`); everything else is plain (`.card`, `.btn--go.btn--solid`).
- **A plain name is a claim on the shared namespace.** An app that already styles that class silently
  gets the library's rules merged with its own on upgrade — no error, just a changed appearance. Prefer a
  modifier on an existing block, or a name that fits its family, over a bare generic word (`.list`,
  `.menu`, `.row`, `.tag`, `.pager`). Every release lists the class names it adds; that list is how a
  consuming app greps its own CSS for a collision before bumping.
- Modifiers: `--` suffix on the block (`.btn--sm`, `.table--sticky`).
- Semantic families across buttons, badges and alerts: `go` (sends outward), `warn` (control changes),
  `danger`, `info`, `secret`, plus `cyan` / `orange` / `teal` as categorical hues with no meaning.
- Assets are named after the package. `Packaging/ShippedPathTests` pins the paths; consuming apps hard-code them.
- The JS global is `sednaUi`.

## JavaScript

`Sedna.UI.js` holds generic UI behaviour only; app-specific interop stays in the app's own script. The
rules are in `js-parts/CLAUDE.md`, the member table in `docs/architecture.md`, and the rules for crossing into
.NET are **The interop boundary** above.

- **`sednaUi` is a contract.** Removing or renaming a member, or changing a signature, is major.
- **One matcher**, `ui._.score`, for the palette, the header search and every filter. Do not write a second.
- **One place for rows the server renders**, `23-rows.js`: the keyboard, the active row and the focus over a
  list marked `data-search-source="server"` or `data-palette-source="server"`.
- **Drag and drop moves no node.** It writes attributes and dispatches an event, and the app moves the item: the
  app's render is the truth.
- Settings are stored under the `sedna.` prefix. `data-prefix` and `storagePrefix` must match; a test holds the
  two defaults together.

## Z-order

topbar 60 < user widget 200 < drawer panel 490 < full-window layer 500 < spotlight 510 < popover and
dropdown 550 < toast 600 < hover hints and reconnect banner 1000. Use one of these values for a new overlay;
-1, 0, 1, 2 and 3 are for local stacking inside a component and are not part of the scale. A test fails on
any value not on the scale, so a new layer is added to the table in `docs/architecture.md` first, which also
says what sits on each rung and what leaves the scale for the top layer.

- **The browser floor is the current release of two engines: Chromium (Chrome, Edge) and WebKit as Safari on
  iOS and iPadOS.** Every browser test runs in both.
- Use CSS anchor positioning where the alternative is measuring in JavaScript, not as a default.
- **An anchored panel does not survive a scroll**, so `.menu` and `.popover` close on one (`22-anchored.js`).
- `.topbar` and `.user-widget` create stacking contexts: a panel nested in either cannot be lifted above the
  full-window layer by z-index. Use the top layer.

## Cascade layers

The shipped stylesheet is entirely inside `@layer sedna.tokens, sedna.base, sedna.frame, sedna.paint,
sedna.utilities, sedna.overrides`. A part's layer is derived from its `NN-` prefix by the generator, so it
cannot drift from the source order and no part declares its own — the table is in
`css-parts/CLAUDE.md`.

**A consuming app's stylesheet is unlayered, so it beats every rule here whatever the specificity.**
Never try to out-specify an app; if an app has to be overridden, that is a design problem.

Two guards hold the model up: one fails if any rule escapes a layer (it would outrank the whole library
*and* be unreachable from the app), and one fails if a layer is used without being in the ordering
statement, since an undeclared layer sorts after every declared one.

Moving a part between layers, or reordering the layers, is **major** — see `docs/releasing.md`.

## No !important

The library uses none, and a test enforces it. Inside a cascade layer an `!important`
declaration becomes *harder* for an app to override rather than easier, because layer order inverts for
important declarations — so `!important` here would defeat the override model. Raise specificity instead
(see `.nav-link .nav-link-ext`).

## Outside requests

Issues, feature requests, pull requests and suggestions from anyone other than the owner are judged,
built, answered and closed by `docs/issues.md`. Read it before replying to, implementing or closing
one: it says what an agent decides alone and what it asks the owner. Security reports follow
`SECURITY.md`.

## Releasing

The git tag is the version — `v1.2.3` publishes `1.2.3`. No file in the repo records it.

**There is no `CHANGELOG.md` and one must not be added.** Release notes come from the annotated tag
message; the GitHub Releases page is the changelog. A test asserts no changelog file exists.

One package ships, from `release.yml` on a `v*` tag. `docs/releasing.md` has the procedure, what each
workflow runs, and trusted publishing. Renaming `release.yml` breaks publishing until the nuget.org policy is
updated.

**Before 1.0.0 a breaking change ships as the next minor** (`0.2.0` → `0.3.0`), listed at the top of the notes.
Do not soften one with a fallback, and do not ship the same idea under two names.

### When asked to release

A published nuget.org version cannot be replaced, reused or withdrawn. **Do not tag without confirming the
version and the notes first.**

1. Run `build/outdated.sh`. Then `git describe --tags --abbrev=0` for the last released version.
2. Read `git log <last-tag>..HEAD` **and the diff**. A commit subject can hide a contract change.
3. Classify against the rules in `docs/releasing.md`, taking the highest applicable level.
4. State the proposed version, its level, and the reason, then wait for confirmation — e.g.
   "0.2.0 (minor): adds `--brand-glow` and `.badge--teal`, nothing renamed or removed."
5. Draft the notes outside the repo and confirm them too. **List every CSS class the release adds, and every one
   it removes**, from `build/release-inventory.sh`. A release that renames or removes a name an app writes also
   commits `docs/renames/<version>.json`, in the format of `docs/renames/README.md`.
6. Tag `main`; there is no release PR:

   ```bash
   git tag -a v0.2.0 -F notes.md --cleanup=verbatim
   git push origin v0.2.0
   ```

   `--cleanup=verbatim` is required: git's default cleanup deletes every line starting with `#`.

**A red tag has published nothing**, so the version is still free: delete the tag, merge the fix, and tag the
same version again.

### Version rules

Judged by what a consuming app sees, not by the size of the diff; the full list is in `docs/releasing.md`.

- **Major** — an app breaks or changes appearance without editing anything: a renamed or removed name, a changed
  frame markup, moved layout or colour, an app override that stops or starts working.
- **Minor** — additive: a new token, class, variant, component, page, optional parameter or JS function.
- **Patch** — no contract change: a corrected value, docs, tests, CI.

When a change is arguable, use the higher level and say so. Note the implied level while making an ordinary
change, so step 3 does not become archaeology.
