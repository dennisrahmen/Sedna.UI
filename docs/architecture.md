# Architecture

## Three tiers

One question decides a tier: **who writes the markup on screen?**

**Tier 1 — the frame.** Shell, sidebar and nav, header, bottom bar, user widget, drawer, modal shell.
Each part is a component of its own, and the app writes and combines the parts it needs; shipped as CSS
classes.

**Tier 2 — the paint.** Tables, forms, cards, badges, buttons, alerts. Shipped as semantic CSS classes.
Pages write plain HTML and apply the classes.

**Tier 3 — the surfaces.** What the library draws or drives because the app has nothing to write for
it: a toast, the hover-hint bubble, a graph's canvas, the document inside a rich-text editor.
Everything around a surface is tier 2 markup the app writes. The registry and the contract every
surface meets are in [surfaces.md](surfaces.md).

Content UI is always a class, never a component. There is no `<DataTable>` and there will not be one.

## Markup belongs to the app

The test for anything beside the stylesheet: **after it ships, does the app still author the markup it
renders?** Three kinds of code pass.

| Kind | What it does | In the package |
|---|---|---|
| Infrastructure component | Emits no UI | `SednaBrandStyle`, the palette CSS (see [Branding](#branding)); `SednaStateArt`, the [state illustrations](#state-illustrations) as a hidden sprite; `SednaMochi`, [Mochi](#mochi) the same way |
| Presenter | Shows, hides and awaits markup the app wrote, adding no element of its own | `ShowModalAsync`, `ISednaOverlays` with `SednaOverlayHost`, `FollowSpotlightAsync` |
| State helper | Computes what markup cannot express; pure, no interop | `ActiveLink`, `SednaSort`, `SednaPager`, `SednaTabs`, `SednaPanels`, `SednaQrPayload` |

**Tier 3 is where the library draws, and nowhere else.** A surface draws only what has no author —
the app's data or the app's one line — and every toolbar, legend, tooltip, menu and panel around it is
the app's markup, filled by the script. Where the script renders rows from data, it clones the app's
`<template>`, so every element and word on screen is the app's.

Presenters are for overlays opened by app logic. A popover or a menu opened by its trigger's own
attribute needs none.

## The interop boundary

**The script never goes looking for .NET.** It may complete a call the app is awaiting, and it may
invoke a reference the app handed it and owns — `watchSettings` is the one that exists. The test is who
owns and disposes the reference: if it is the app, the call is allowed.

A function does not cross the boundary; a handle does. Where a JavaScript member takes or returns a
function, the C# member takes or returns data naming the same thing, and the script keeps the function
in a table keyed by it.

**A call that waits for a person or for work of any length takes a `CancellationToken`; every other call
takes none.** Blazor stops an interop call after a minute, except one that is given a token, so a dialog,
a file picker, a large graph's layout or an export takes one and waits as long as it has to, and a call that
only changes something on the page takes none and cannot hang. `PublicSurfaceTests` names each call that
takes one.

## The frame

The frame is CSS classes: `.layout > .content > .page`, `aside.sidebar` with `.brand`, `nav.nav >
.nav-scroll` and `.nav-tools`, `header.topbar` with its `.topbar-spacer`, `.user-widget`. The markup is
on the catalogue's *Shell* page, and the catalogue application writes exactly that markup by hand
— so a regression in the frame shows up on the documentation site first.

`.page` is the only scroll container; do not wrap it in another. `.collapsed` on `.sidebar` gives the
56px rail and changes nothing else, because the rail is pure CSS. The one exception is opt-in and
phone-only: `.layout--flow` hands the scrolling to the document below 35rem (560px at the default text size), because Safari collapses
its toolbar only while the document scrolls; the topbar, a sidebar and a bottom bar then stick.

`.full-layout` stands in place of `.page` for content that owns the area below the header. With
`.full-layout--panes` it holds a workspace: `.layout-panes` with two or three `.card.card--fill`, each as
tall as the window leaves and scrolling on its own, their widths in `--pane-first`, `--pane-second` and
`--pane-third`. Below 56.25rem of its own width the panes stand under each other and the layout is the one
scroller, or the document under `.layout--flow`.

A nav that has outgrown one list has other arrangements, all on the catalogue's *Nav
layouts* page: accordion `.nav-group`s, the same with a `.nav-filter` above them, `.sidebar--areas`
(a `.nav-areas` rail beside one `.nav` panel per area), and `.topbar-nav` (the areas as links across
the header, with the sidebar holding only the current one). They share the nav's classes, so moving
between them changes the container and not the links.

On a phone, `.bottombar` is the last child of `.content`: in the flow, so `.page` ends where it
begins. Its treatments are the default line, `--tint`, `--card` and `--icons`, over one markup, and
`.layout--bottombar` shows it below 35rem while hiding the sidebar there. It needs no z-index.

### The C# surface

What the package ships that markup cannot express:

| Member | Purpose |
|---|---|
| `ActiveLink.IsActive` / `AriaCurrent` | Which navigation link is the current page |
| `SednaSort` | Which column a table is sorted by: `AriaSort(column)`, `Toggle(column)`, `ToQuery()` / `FromQuery()` |
| `SednaPager.Window(current, total, edge, around)` | Which page numbers and gaps a `.pagination` shows, with a constant slot count |
| `SednaTabs.Tab` / `Panel` | A managed tablist's `role`, ids, `aria-selected`, `tabindex` and `hidden` |
| `SednaTabs.AfterClosing` | Which tab is selected once one has been closed |
| `SednaPanels.Arrange(panels, columns, moved)`, `SednaPanel` | Where a `.panel-grid`'s panels settle once one is moved, resized or added: the panel in the way goes down, every panel floats up, in reading order. The same function as `sednaUi.panels.arrange` |
| `SednaQrPayload`, `SednaWiFiSecurity` | The text of the standard QR payloads, escaped as a phone reads them: `Url`, `WiFi`, `Email`, `Phone`, `Sms`, `MeCard`, `VCard`, `Geo`, `Event`. Pure functions that return the string for `data-qr`; see [qr.md](qr.md) |
| `ISednaUi` | Typed access to `sednaUi` — toasts, toasts the app wrote, the dialog presenter, a menu at a point, the spotlight, clipboard, settings, palette, search, the Markdown editor (`InitMarkdownAsync`, `InsertMarkdownAsync`, `OpenMarkdownFileAsync`) |
| `ISednaSettings` | The applied appearance settings as state, with a `Changed` event |
| `ISednaOverlays`, `SednaOverlay`, `SednaOverlayHost` | Presents an app component as a modal, drawer or sheet and returns the result it closed with |
| `ISednaGraphs`, `SednaGraphData`, `SednaGraphNode`, `SednaGraphEdge`, `SednaGraphFilter`, `SednaGraphStats`, `SednaGraphTone`, `SednaGraphLayout` | Typed access to the graphs on a page by their element's id: records, filters, search, focus, layout, export — see [graph.md](graph.md) |
| `ISednaEditors`, `SednaEditorState` | Typed access to the rich-text editors on a page by their element's id, for what a binding to the textarea cannot do: the document's state, replacing it, typing at the caret, inserting an image or a video, filling the mention list, focus, and switching editing off |
| `SednaContract` | Every class and token the stylesheet declares, with the release that first shipped it — for an app's own tests. Read from the class history embedded at build time. |
| `AddSednaUi()` | Registers the above, scoped to the circuit |
| `EventHandlers`, `SednaDropEventArgs`, `SednaDragEventArgs`, `SednaGraphEventArgs`, `SednaGraphNodeEventArgs`, `SednaGraphContextEventArgs`, `SednaGraphConnectEventArgs`, `SednaGraphEdgeEventArgs`, `SednaEditorEventArgs`, `SednaEditorMediaEventArgs`, `SednaEditorMentionEventArgs`, `SednaEditorFileEventArgs`, `SednaMention`, `SednaMarkdownFileEventArgs`, `SednaFollowEventArgs`, `SednaResizeEventArgs`, `SednaTreeEventArgs`, `SednaTreeSelectEventArgs`, `SednaListboxEventArgs`, `SednaTransferEventArgs`, `SednaCountdownEventArgs`, `SednaSelectionEventArgs`, `SednaChartEventArgs`, `SednaPopoverEventArgs`, `SednaQrDownloadEventArgs`, `SednaQrErrorEventArgs` | Makes `@onsedna-drop`, `@onsedna-dragstart`, `@onsedna-dragend`, the `@onsedna-graph-*` and the `@onsedna-editor-*` events, `@onsedna-md-file`, `@onsedna-chart-select`, `@onsedna-follow`, `@onsedna-resize`, the `@onsedna-tree-*` events, `@onsedna-listbox-select`, `@onsedna-transfer`, `@onsedna-countdown-end`, `@onsedna-selection`, `@onsedna-popover-fill`, `@onsedna-qr-download` and `@onsedna-qr-error` bindable with their data, in every hosting model — a Blazor Web App, a standalone Server app and a standalone WebAssembly app. The Razor compiler finds an event only through a class named exactly `EventHandlers`, in a namespace the component imports |

`ActiveLink` drops the query string and the fragment, treats a trailing slash as insignificant, and
requires a prefix match to end on a path segment, so `/queue` does not light up on `/queue-archive`. The
link to the app root needs `NavLinkMatch.All`. The helpers are pure and do not subscribe to
`LocationChanged`: a page re-rendered by navigation picks up the new state for free, and navigation
markup that survives navigation subscribes itself — **in the component that renders the links**, not in
the layout around it. Blazor only hands new parameters to a child whose parameters differ, so a
subscription one level too high re-renders the layout and leaves the links reading the previous address.

The events need a browser half as well: `wwwroot/Sedna.UI.lib.module.js` is a Blazor JavaScript
initializer, found and loaded by Blazor from its name, which registers every `sedna-*` event so its
`detail` becomes the event arguments. No app references it. It calls nothing in .NET; the events are
ordinary bubbling DOM events a page without Blazor listens to directly.

`ISednaUi` is `IJSRuntime` calls, so none of it can run during prerendering. Two members of the
JavaScript surface hand over a function, which does not cross the boundary, so their C# members hand
over data instead: `ToastAsync` returns a `SednaToast` handle holding the toast's id, and
`SetTipsEnabledAsync(bool)` is the boolean form of `tips.gate`.

`ShowModalAsync` completes when the dialog closes, with its `returnValue`, and settles from the dialog's
`open` attribute rather than its `close` event, which a background tab never dispatches.
A `.drawer`, a `.sheet` or a `.modal--floating` that carries `data-modeless` is opened with `show()` instead of `showModal()`: no
backdrop, no focus trap and nothing behind it made inert, so the page stays usable beside it. The call,
its `CancellationToken` and its result are unchanged, and Escape with the focus inside it closes it
through `requestClose()`, so `data-close-guard` still asks. The option is the dialog's attribute, so
`ISednaOverlays.ShowAsync` honours it the same way. A `.drawer--dock` that is a direct child of `.layout`
is a column of the frame from 56.25rem wide: open, the content beside it narrows instead of being covered.
A control carrying `aria-controls` that names a dialog and an `aria-expanded` has its `aria-expanded`
set from the dialog's `open` whenever that changes, however the dialog opened or closed.
`ISednaOverlays.ShowAsync<TComponent, TResult>` builds on it: `SednaOverlayHost` renders the component,
which writes its own `<dialog id="@Overlay.Id">`; the dialog is opened once the component has rendered,
awaited, and removed only after `modal.idle()` reports its closing transition has finished. Nothing in
it holds a `DotNetObjectReference`.

The only package dependency is `Microsoft.AspNetCore.Components.Web`, which is where
`NavigationManager`, `NavLinkMatch` and `IJSRuntime` live. It is a `PackageReference` rather than a
`FrameworkReference` because the shared framework is not available to a Blazor WebAssembly consumer. A
test fails on any third-party package reference, and `build/verify-package.sh` asserts the packed
dependency list is exactly that one name.

## Responsive frame

`.layout--responsive` on `.layout` turns the sidebar into the icon rail below 56.25rem and trims the user
widget's text at 56.25rem and 35rem. `.layout--compact-at-sm` moves the rail's width to 35rem and
`.layout--compact-at-lg` to 75rem. **Opt-in**: applying it automatically would change how every
released app looks on a narrow screen with no app edit.

The responsive rail is written once for its three widths, in `19-frame-responsive.css`, inside
`@container style(--sedna-rail: forced)`. A media rule per width sets `--sedna-rail: forced` on the layout and the
property inherits, so a fourth width would be one more line.

Two rules hold for any layout media query added later:

- **Geometry only**, or a value that comes entirely from a token. A colour set inside a breakpoint is
  invisible to both a rebrand and a theme remap, and reappears at one window size.
  `Layout_media_queries_only_change_geometry` enforces it.
- It repeats the declarations of `12-frame-collapsed-rail.css`, the rail the reader chooses, because CSS cannot
  alias a selector. A change to one goes into both: `The_responsive_frame_mirrors_the_collapsed_rail` fails when the two drift.

## Cascade layers

The shipped stylesheet is entirely inside cascade layers, declared up front:

```css
@layer sedna.tokens, sedna.base, sedna.frame, sedna.paint, sedna.utilities, sedna.overrides;
```

**Your stylesheet is unlayered, so it beats all of them, whatever the specificity.** That is the point:
overriding the library never needs a longer selector than the library's, and there is nothing to
out-specify.

| Layer | Parts | Holds |
|---|---|---|
| `sedna.tokens` | `00`–`04` | tokens and the theme remap blocks |
| `sedna.base` | `05`–`09` | bare element styles |
| `sedna.frame` | `10`–`29` | tier 1 |
| `sedna.paint` | `30`–`79` | tier 2, then RTL, forced colours, print |
| `sedna.utilities` | `80`–`89` | single-purpose classes |
| `sedna.overrides` | `90`–`99` | density, reduced motion |

Each part's layer comes from its numeric prefix, so it cannot drift away from the source order. Two
tests hold the model up: one fails if any rule escapes a layer — an unlayered library rule would
outrank the whole library *and* be unreachable from your stylesheet — and one fails if a layer is used
without being in the ordering statement, since an undeclared layer sorts after every declared one.

### Four things it means for your own stylesheet

**A token you set at bare `:root` beats the library's `[data-variant="light"]` value for it.** Set both
blocks, each with the subtree form, as the rebrand recipe shows.

**An unconditional rule of yours beats a library rule at any specificity.** The case to check is
compact density: an app carrying its own `.table th, .table td { padding: 8px 12px }` or
`.card-body { padding: … }` wins over the padding compact density remaps, so those tables and cards
stop tightening. Delete the copied rule, and any `:root[data-density="compact"] .card-body` rule.

**A bare element selector reaches the library's controls**, button colours included:
[getting started](getting-started.md#your-own-css) has the case.

**`!important` is actively harmful here, not merely unnecessary.** Layer order *inverts* for important
declarations, so an `!important` inside `sedna.paint` is harder for you to override than an ordinary
declaration. The library uses none, and a test enforces it.

## Focus rings

Every focus ring in the library is one `outline`, `--focus-ring-width` wide in `--focus-ring`. It stands
`--focus-ring-offset` off the control, or `--focus-ring-inset` inside one whose box is clipped. A field
that is typed or picked into rings on its own edge in `--field-ring`. Forced colours paint an outline, so
nothing is restated for them.

Two rules in `06-base-elements.css` decide when a ring appears at all:

- `:focus:not(:focus-visible)` drops the outline for pointer focus and for focus restored on reload.
- `[tabindex="-1"]:not(a, area, button, input, select, textarea, summary, [contenteditable], [role])`
  drops it for `:focus-visible` too. `tabindex="-1"` takes an element out of the tab order, so nothing
  carrying it is reachable by Tab and nothing carrying it needs a ring to say where the keyboard is.

The second rule exists for `FocusOnNavigate`, the Blazor Web App template's own component: it puts
`tabindex="-1"` on the page's `<h1>` and focuses it after every route change, and Chromium's
`:focus-visible` heuristic reads that as keyboard focus, so the heading arrives wearing the UA outline.
Keep `FocusOnNavigate` — it is what announces a client-side navigation to a screen reader.

A **roving-tabindex** widget is the exception the exclusions carve out: a `.tab`, a menu item or a
listbox option sits at `tabindex="-1"` and *is* reached, by arrow key. Every one of those is a control,
so an interactive tag or any ARIA role keeps its ring.

A **skip-link target** — `<main class="page" id="main" tabindex="-1">` — loses its ring, deliberately: it is a
viewport-sized box that says nothing, `<main>` is not keyboard-operable, and the skip link itself keeps
its ring while it is the focused control. To put it back, write `main:focus-visible { outline: … }` in
your own stylesheet; it is unlayered and beats the library.

## Interaction states

A state is styled through the platform's own pseudo-class or through the ARIA attribute that already
says it to assistive technology — never through a state class. Write the attribute and the look
follows; there is no `.is-active` or `.selected` to keep in step with it. Where the library's script
or a C# helper drives a widget, it writes the attribute itself; everywhere else the app writes it.

| State | Selector the library styles | Written by |
|---|---|---|
| Hover | `:hover` | The browser. Not gated behind `@media (hover: hover)`: a touch browser applies it on tap and drops it on the next tap elsewhere, so a hover style never carries what is not also shown another way |
| Keyboard focus | `:focus-visible`, as a ring — see [Focus rings](#focus-rings) | The browser. `:focus:not(:focus-visible)` drops the ring for pointer focus |
| Focus inside | `:focus-within`, on a field's or composer's frame | The browser |
| Pressed (a toggle) | `[aria-pressed="true"]` — toggle buttons, segmented choices, swatches | The app; the script for a `data-reveal` and a `data-fullscreen` button |
| Selected | `[aria-selected="true"]` — tabs, listbox options, the palette's and the search's rows, grid and tree rows | The script for `data-tabs`, the combo field, the palette, the header search, the grid, the tree and drag selection; the app elsewhere |
| Current | `[aria-current]` with `page`, `true`, `step`, `date` or `location` — nav links, tabs and chips that are links, pager, deck dots, calendar, contents | `ActiveLink` and `SednaPager` in C#; the script for scroll-spy contents (`location`); the app elsewhere |
| Expanded | `[aria-expanded="true"]` — a menu's, popover's, combo's or area rail's trigger, a tree item, a fold | The script for every panel it opens; the app for one it opens itself |
| Checked | `:checked`; `[aria-checked="true"]` and `"mixed"` on a tree's checkboxes | The browser; the script for the tree |
| Invalid | `[aria-invalid="true"]` — fields, code and numeric inputs, table cells | The app, from its validation; the script for an e-mail combo (`data-combo-validate="email"`) holding an address that is not one |
| Disabled | `:disabled`, `[aria-disabled="true"]` | The app |
| Read-only | `[readonly]`, `[aria-readonly="true"]` | The app |
| Busy | `[aria-busy="true"]` — a button, a form, a card, a table, a grid row, a tree item loading its children, the command palette | The app; the script for a lazy grid row or tree item while its handler runs |
| Open | `[open]` on `<details>` and `<dialog>`, `:popover-open` | The browser, through the app's or the presenter's call |
| Dragging | `[data-dragging="pointer"]` and `"keyboard"`, `[data-drop-over]`, `[data-drop-edge="before"]` and `"after"`, `[data-drop-state="valid"]` and `"invalid"`, `[data-drag-copy]` | The script, during a drag |
| Status | `[data-state]` — `running`, `waiting`, `done`, `failed`, `skipped`, `next` and the rest each component's page lists — on steps, workflow nodes, agent and voice parts | The app |

The script never writes a state the app also renders: where a framework renders `aria-expanded` or
`aria-selected` from its own state, the app leaves the matching `data-*` switch off and the script
leaves the attribute alone.

## Moving between regions

F6 moves focus to the next region of the frame and Shift+F6 to the previous, wrapping at both ends —
`23-nav.js`, and `sednaUi.nav.moveRegion(step)` does the same from code. A region is:

- a landmark: `header`, `nav`, `main`, `aside`, `footer`, or an element with the role `banner`,
  `navigation`, `main`, `complementary`, `contentinfo`, `search` or `region` — a `header` or `footer`
  inside an `article`, `aside`, `main`, `nav` or `section` is not one;
- a `.topbar`, `.sidebar` or `.bottombar`, whatever element carries it;
- an open `<dialog>` that is not modal: a `data-modeless` drawer, sheet or floating modal.

Only the outermost counts, so the `nav` inside a `.sidebar` and an example frame inside `main` are not
stops of their own; a region inside an open modeless dialog is part of the dialog. Regions are visited
in document order, skipping one that is not rendered, is invisible, sits under `inert` or
`aria-hidden="true"`, or lies wholly beside the viewport, as an off-canvas drawer does.

Focus goes to the region's first element Tab would reach. A region with none takes the focus itself,
with a `tabindex="-1"` the script writes only while the region holds the focus and only when it had no
`tabindex` of its own. Such a region shows no ring, by the rule in [Focus rings](#focus-rings).

**While a modal dialog is open, F6 is left to the browser.** The dialog is the only region there is
and everything behind it is inert, so the script does nothing and does not cancel the key.

## The token contract

- Tokens are declared in the library's `:root`, plus the light and colour-blind blocks.
- Every class references tokens. The library CSS contains no colour literals outside the token
  declarations.
- An app redefines tokens in its own stylesheet, loaded after the library. Normally the main colours: `--brand`,
  `--accent`, `--info`, `--go`, `--warn`, `--danger`, `--secret` and `--base`.
- Some tokens are derived from others rather than restated. `--brand-tint`, `--brand-tint-strong`,
  `--brand-tint-active` and `--brand-glow` are `color-mix()` of `--brand-solid`, which
  follows `--brand`, so redefining `--brand` carries all four. An app may still pin any of them to change the alpha.
  A derived token serialises through `getComputedStyle` as `color(srgb …)` rather than `rgba(…)`; the
  painted result is unchanged, but a tool that compares computed-style *strings* will report a difference
  where there is none.
- The status, severity, badge and inline-code tints are `color-mix()` of a ramp step at an alpha —
  `--info-bg` is `--sky-400` at 12% — never an `rgba()` literal, so a theme that moves a ramp carries its
  tints with it. A theme with no blue sets `--info` and `--accent`: `--info-*` and `--sev-4-*` follow
  `--info` through the `sky` ramp. `--badge-cyan-*` reads the `cyan` ramp and `--code-bg` the `indigo` one,
  so those two stay.
- Where one component needs to differ from the shared role it paints with, it has a role of its own
  that points at the shared one until an app redefines it:

  | Token | Default | Used by |
  |---|---|---|
  | `--field-border` | `--slate-500` | the edge of `.form-input`, `.form-select`, `.form-value-display`, `.input-group`, `.form-combo-box`, `.form-color`, `.editor`, `.search-input`, `.nav-filter-input` |
  | `--field-border-focus` | `--brand-soft` | the same boxes focused or open, and the prompt composer |
  | `--placeholder` | `--muted` | `::placeholder` and an empty editor's prompt — a text role, held to 4.5:1 |
  | `--selected` | `--brand-soft` | the mark on the one chosen: a selected row's or list row's bar, a chosen card or file tile, the transcript's current line, a pressed reaction, a pressed workflow step, the spotlight ring, the graph's selected record |
  | `--tab-indicator` | `--selected` | the line under `.tab[aria-selected]`, the current `.topbar-nav-link` and the current bottom-bar item |
  | `--topbar-bg`, `--topbar-fg`, `--topbar-muted`, `--topbar-hover` | `--bg-elevated`, `--fg`, `--muted`, `--bg-hover` | `.topbar` and what is drawn straight on it — its icon buttons, area links, version tag and the user widget's trigger and sign-out; not the panels that open from it |
  | `--topbar-border` | `--border` | the header's dividers: its lower edge, and the line before a section, an icon button or the user widget |
  | `--topbar-panel-gap` | `--space-2` | the gap between the header and a panel opened from it — the user menu, the app switcher — and, at the trailing end, between that panel and the window's edge |
  | `--brand-edge` | `--brand-soft` (dark), `--brand-solid` (light) | `.btn--brand.btn--solid`'s border, so its boundary clears 3:1 on a dark card |
  | `--focus-ring` | `--brand-soft` | the 2px ring every control draws on `:focus-visible` |
  | `--control-border` | `--field-border` | the edge of a checkbox, a radio and a switch's track — held to 3:1 |
  | `--control-on` | `--brand-soft` | a checked checkbox and radio, an on switch, a slider's filled track and thumb |
  | `--rating-on`, `--rating-off` | `--field-border-warn`, `--control-border` | a `.rating`'s lit stars and the outline of the rest — both held to 3:1 |
  | `--topbar-height` | `2.75rem` (44px) | `.topbar`, its `.topbar-btn` squares, and the sidebar's `.brand` and `.nav-area-title`, which line up with it |
  | `--modal-head-bg`, `--modal-foot-bg`, `--card-head-bg` | `transparent` | `.modal-header`, `.modal-footer` and `.card-head` as bars of their own |
  | `--disabled-fg`, `--disabled-bg`, `--disabled-border` | `--muted`, `--surface-soft`, `--border` | every disabled control with a label: `.btn`, `.btn-bare`, `.tab`, `.menu-item`, `button.list-row`, `.page-link`, a segmented option, a disabled field and a check's or switch's label. The label is held to 4.5:1 |
  | `--disabled-opacity` | `0.4` | the graphics of a disabled control that carry no text: the check mark, the radio dot, the switch, the colour swatch, the range, a disabled editor's toolbar |

  A text role moved this way still has to clear 4.5:1 on `--bg` and `--card-bg`, and an edge 3:1;
  `PlaceholderContrastTests` and `ButtonEdgeContrastTests` hold the defaults to that.
- Apps must not declare new token names. Request the token instead — see
  [CONTRIBUTING.md](../CONTRIBUTING.md) — and use an app-prefixed variable (`--myapp-…`) in the meantime.
  A bare new name risks colliding with a future library token.

Theme differences are expressed only as token values, so the light and colour-blind blocks contain no
selector overrides and CSS load order does not affect them.

The full token list is on the [Tokens](https://www.sedna-ui.com/tokens) catalogue
page, which reads its values from the live stylesheet.

Every token also ships as JSON, for a design tool that needs the values without parsing CSS:

| Where | Path |
|---|---|
| In a running app | `_content/Sedna.UI/tokens/Sedna.UI.tokens.json` |
| In the repo, and in the restored package | `wwwroot/tokens/Sedna.UI.tokens.json` |
| Hosted | <https://www.sedna-ui.com/_content/Sedna.UI/tokens/Sedna.UI.tokens.json> |

`blocks` is an **ordered** array of `{ media, selector, tokens }` — merge them in order, applying a block
when its media condition matches and its selector matches the document root. It is not a map keyed by
theme: `:root` is the selector of more than one block (base and forced colours), so a map would silently
lose one, and the media condition is part of the contract.

Generated by `build/export-tokens.sh` from the same parts as the stylesheet;
`The_token_export_matches_the_stylesheet` fails on drift, and `verify-package.sh` asserts the path ships.

### Design Tokens format

The same tokens ship in the [Design Tokens Community Group format](https://www.designtokens.org/),
2025.10, beside the blocks export: `Sedna.UI.tokens.dtcg.json` and one
`Sedna.UI.tokens.dtcg.<condition>.json` per other block, under the same `tokens/` directory.

- **One file per block.** `Sedna.UI.tokens.dtcg.json` is the default `:root` — the dark variant. Each
  other file holds one block, named by its condition: `variant-light`, `cvd-1`, `contrast-more`,
  `variant-light.cvd-1`, `prefers-contrast-more`, `forced-colors-active`, `density-compact` and the rest.
- **The manifest.** `$extensions["com.sedna-ui"].modes` in the default file lists every other file in
  load order, each with its `selector`, its `media` and `load`: the files that go before it.
- **Loading a mode.** Load `load`, then the file. For Style Dictionary 4, list the paths in that order
  as `source`. For Tokens Studio, add each file as a token set and enable the same sets, in the same
  order, in a theme. A combination no single file covers — light, colour-blind and high contrast at
  once — loads every file whose condition it meets, in the manifest's order.
- **Names.** A token's group is the first word of its name and its name is the custom property without
  its dashes: `--brand-tint` is `brand.brand-tint`, and a reference to it is `{brand.brand-tint}`.
- **Values.** Each value is its type's 2025.10 form: a colour is an sRGB object with `hex`, a dimension
  and a duration carry `unit`, a font family is an array, a shadow is a shadow object or an array of
  them. A token that is `var(--x)` in CSS is an alias to `x`.
- **Computed values.** A token CSS computes — `color-mix()`, `calc()` of lengths — is resolved for its
  file's condition, keeps the CSS it came from in `$extensions["com.sedna-ui"].css`, and is written
  again in each later file where it resolves differently. To keep a derivation live in your own build,
  emit that `css` rather than the resolved value.
- **What no type holds.** A system colour, `env()`, a keyword or a percentage is not a token. Each file
  lists its own under `$extensions["com.sedna-ui"].cssOnly`, by name, with the CSS value. The
  `forced-colors-active` file is therefore only `cssOnly`: the operating system chooses those colours.

`build/export-tokens.sh --check` covers these files too. `DtcgTokenExportTests` holds each file to its
block of the blocks export, every token to a type and its shape, and every alias to a token of the same
type in the files loaded with it.

### One control height

`--control-height-sm`, `--control-height` and `--control-height-lg` (1.75, 2.25 and 2.75rem: 28, 36 and 44px at the default text size) are the height of
everything that can sit in a row with another control: `.btn`, `.btn--icon` (which is also its width),
`.form-input`, `.form-select`, `.form-value-display`, `.input-group`, `.stepper`, `.search-input` and
`.chip`. Each has an `-sm` and an `-lg` variant taking the matching token. A badge does not: it is a
label rather than a target, so it has its own type scale in `31-badges.css`.

One token per tier, not a number per control. `ControlRowTests` measures the whole set in a browser at
all three tiers, because whether a `min-height` *binds* is a question about padding and line boxes that
no source scan can answer.

Two consequences for a rule that sets a control's height:

- Keep the control's own natural height **under** the token, or the token stops deciding anything and
  the control silently grows past it.
- If a wrapper draws the border — `.input-group` does — the wrapper takes the height and the children
  give theirs up, or the wrapper ends up two border-pixels taller than a bare control.

## Theming

`data-theme`, `data-variant`, `data-cvd="1"`, `data-contrast="more"` or `"off"`, `data-density="compact"` or `"touch"` and `dir` are set on `<html>`.

- `Sedna.UI.boot.js` applies them from `localStorage` before first paint.
- `sednaUi.settings.save('variant', 'light')` (or `'theme'`, `'cvd'`, `'contrast'`, `'density'`) updates them at
  runtime.
- **Contrast has three values.** `"more"` is the high-contrast palette, `"off"` is the normal one whatever the
  system's `prefers-contrast` says, and `"system"` — no attribute — follows it. The stylesheet repeats the
  attribute's token blocks under `@media (prefers-contrast: more)` while the attribute is absent, so the
  system's setting works without script. A theme's roles stand aside in `"more"` and under the system's
  setting unless the attribute is `"off"`.
- **What the host page says for itself stands while nothing is stored**: `dir`, `data-contrast`, `data-density`,
  `data-cvd` and the app's own `data-app-*` on `<html>`. A stored choice is written over it, and taking the
  choice back — `sednaUi.settings.save('dir', null)`, here or in another tab — brings the page's own back.
- **An app's own preferences ride along.** The boot tag's `data-app-attrs="mochi"` names them;
  `boot.js` writes `<prefix>mochi` to `<html data-app-mochi>` before first paint, and
  `settings.apply()` keeps the attribute in step with storage.
  Names are validated to `^[a-z][a-z0-9-]*$`; the value is only ever an attribute value.
- **`ISednaSettings` is the C# view of the same state** — `Current`, setters, and a `Changed` event.
  `StartAsync()` in `OnAfterRenderAsync(firstRender)` reads the browser and subscribes; the service
  never writes the attributes itself, so `sednaUi.settings.apply()` stays the only writer. The case
  it exists for: a stored preference of `"system"` follows the OS while the page is open, and an app
  that only called `LoadSettingsAsync` once never hears about it.

The **base** — canvas, chrome, cards, borders, muted text — is the `slate` ramp, worked out from the
`--base` colour. `SednaRamp.Surface(base)` works all fourteen surface steps out of it, because `FromMain`'s
steps are indexed by luminance and lose chroma towards white. `SednaTheme.Graphite` is the shipped example.
The named surface roles (`--surface-app`, `--surface-chrome`, `--surface-content`) and the elevation ladder
(`--surface-raised-1/-2/-3`, applied automatically to a card inside a card) resolve through that
ramp, so they follow a themed base with no rule changed.

`boot.js` also writes two **cookies**, both opt-in and neither read by the library — they exist so a
server-rendered app can get right on its first render what only the browser knows.
`data-lang-cookie="true"` writes the stored language to `<prefix>lang`; `data-tz-cookie="<name>"`
writes `Intl.DateTimeFormat().resolvedOptions().timeZone` to the cookie named, and only when it
differs from the one already there. Both are written before first paint. The first request of a session
carries neither, so an app needs a configured fallback and must **not** reload to obtain one: the next
navigation already carries it.

The language is a language tag — a two- or three-letter language and up to six subtags of letters and
digits, 35 characters at most — or it is not used: `settings.save('lang', …)` ignores any other value, and
`boot.js` and `settings.load()` ignore a stored one that is not a tag. A cookie the scripts write is for
the whole site, a year and `SameSite=Lax`, and carries `Secure` where the page is served over HTTPS.

**`ISednaUi.GetTimeZoneAsync()` is the same zone from a circuit**, read from `Intl` at call time and
stored nowhere. The cookie answers the first *server render*; this answers the first *session*, where
there is no cookie yet and a Blazor Server navigation is not an HTTP request that could collect one.
An app rendering UTC instants on the reader's clock wants both, and keeps its configured fallback for
the render before either answers.

`dir` and `lang` are the two that are written **only from a stored choice**. Both are attributes the host
page declares about itself, so with nothing stored they are left exactly as the document wrote them — the
library never infers a document's direction or language from the browser's. Never derive `lang` from
`navigator.language`: it relabels an English page as German for anybody visiting with a German browser.

**`data-theme` and `data-variant` are two orthogonal attributes**, both always present, never absent:

- **`data-theme`** — *which* theme, by name; with nothing stored, the default theme.
- **`data-variant`** — `dark` or `light` — *which variant* of it, what a reader toggles.

The theme name with nothing stored is `SednaUiOptions.Default` — the theme `SednaUiBrand.ToCss`
emits at bare `:root`. It reaches the browser twice, because the boot script runs before any interop
can: `data-theme-default` on the boot script tag, and `themeDefault` from `ISednaUi.ConfigureAsync()`.
Both fall back to `sedna`.

Consuming apps select on `:root[data-variant="light"], :root [data-variant="light"]` to brand the light
palette — the page, and a subtree that names the light variant — so that selector has to match whenever
the light palette is in use. The dark values of tokens that differ by variant go in
`:root, :root :where([data-variant="dark"])`.

`prefers-color-scheme` resolves into `data-variant` inside `boot.js`, never as a `@media` block —
a media block would make the light palette reachable without the attribute, and every consuming app's
light-theme branding would silently stop applying. `sedna.variant` in `localStorage` can hold a stored
`"system"`, which is a real, user-selectable third mode rather than a value collapsed to `dark`/`light`
on read: with it stored, the variant follows a live `matchMedia('(prefers-color-scheme: light)')`
listener, and a stored `dark`/`light` still wins outright over both the listener and the boot script
tag's own `data-variant-default`. With nothing stored, the main script reads `data-variant-default` and
`data-theme-default` off the boot script's tag as well: `settings.load()` reports the default the page
was drawn in and `settings.apply()`, which runs whenever any other setting changes, resolves it again —
a `"system"` default keeps following the machine — and neither default is ever written to storage.

**`data-variant` on any element scopes the variant to that subtree.** The attribute is the library's: an element that carries it for another purpose of the app's own is a subtree now, so name that attribute something else. `<section data-variant="dark">` on a
light page reads as a dark page inside — text, controls, badges, native form controls and scrollbars — and
`"light"` does the same on a dark one. The token blocks that remap by variant, colour-blind palette,
contrast or forced colours each carry a second selector for the subtree, listed with the page's own form
(`:root :where([data-variant])`, `:root [data-variant="light"]`), at the same specificity, so the cascade
between them is the same inside the subtree as on the page. Only the **variant-sensitive tokens** are
redeclared there — what those blocks remap, and every token that reads one, because a derived token resolves
where it is declared. The rest of `:root` — spacing, type, motion, a family that is the same in both
variants — is declared once and inherited, which is why a subtree keeps the page's density and an app's own
override of such a token. `01-tokens.css` holds the two blocks and `ScopedVariantTests` keeps every token in
the right one. The subtree sets `color` and `color-scheme` and paints no background. A theme's own roles
(`SednaTheme.DarkRoles`, `LightRoles`) reach the subtree through the same selector lists. An app's own
override of a token that differs by variant names the subtree in its selector, as
[getting started](getting-started.md#your-own-css) shows.

The colour-blind palette (`data-cvd="1"`) remaps the `go` family to blue, so go and danger read as blue
against red. Danger is darkened to stand clear of the brand, and the first two severity steps move with it:
step 1 darkens and step 2 turns violet. Amber and the brand colour are unchanged.

`data-density="compact"` and `data-density="touch"` are token remaps of spacing and control heights,
on `<html>` for the page or on any element for the part inside it, as `data-variant` is; `data-density="comfortable"`
on an element gives a part of a compact page the default back.
Neither touches the type, which the reader sizes with the browser's zoom. Compact tightens and keeps the
small control tier at 24px; touch loosens and puts the default control at 44px. Both move the page's
rhythm and padding (`--page-rhythm`, `--page-pad`) and the three control heights
(`--control-height-sm`, `--control-height`, `--control-height-lg`). Each tightens table cells through `--cell-pad-y` /
`--cell-pad-x` — and the rows of a check-answers list, `.kv` rows beside a `.kv-action`, through `--cell-pad-y` too — and every card part — `.card-head`, `.card-body`, `.card-foot` — through `--card-pad-block` / `--card-pad-inline`, and every `.list-row` — in a card or not — through `--list-pad-block` / `--list-pad-inline`, with `--list-gap` between the cards of a `.list--cards`. An app's own component tightens with them by reading
the same tokens; page-specific components with other spacing are the app's to tighten.

On a coarse pointer every text field — `input` of a typed kind, `select`, `textarea`, the library's and
an app's own — is set at `max(16px, 1rem)`, whatever the density, because Safari on iOS and iPadOS zooms the page
when a smaller field takes focus: it is never under 16 CSS pixels and grows with a larger root size.

### Units

Every size takes the unit that suits what it holds; the table is in `css-parts/CLAUDE.md`. Type sizes
(`--text-1` to `--text-11`), widths that hold text, the control heights and the minimum heights of
anything that holds text are `rem`, so an app that sets `html { font-size }` — or a reader who sets the
browser's — changes all of the text, and everything that holds it, together. Spacing, corners, borders,
shadows and drawn graphics stay in pixels. Layout breakpoints that depend on how much text fits are `rem`
too; in a media query a `rem` is the browser's default size, so an app's own `html` size moves the
container queries and every width but not the media queries. `font-size-adjust` keeps inline code at the
x-height of the text around it. A sans part inside monospace text takes `--font-sans`, not an ancestor's
`font-family`.

## Branding

A theme is data, not a stylesheet: a name and a `SednaColours`, the eight main colours (`Base`, `Brand`,
`Accent`, `Info`, `Go`, `Warn`, `Danger`, `Secret`) and a ninth categorical hue, `Indigo`. The stylesheet
works every ramp step and role out of them, in both variants, so a theme names no step and both variants
exist by construction. A role a ramp cannot express goes in `DarkRoles` and `LightRoles`. `SednaTheme.Sedna` is `SednaColours.Sedna`; `SednaThemeTests` asserts it matches
the literals in `00-palette.css`.

`SednaPalette(colours)` works the same ramps out in C#, for reading what a theme resolves to — in a test,
a contrast tool, the theme builder. Each `SednaRamp` comes from one colour:

```csharp
var ramp = SednaRamp.FromMain("#2f6fed");
```

`FromMain` follows `docs/BRANDING.md` §2: step N has the same relative luminance for every hue, a main
colour is kept wherever it already reads, and the algorithm is the stylesheet's own, held equal to it by
`ColourFormulaTests` in both engines. It is implemented over a direct sRGB ⇄ OKLCH conversion, not a
package: the library takes no third-party dependency (see [the C# surface](#the-c-surface)).
`SednaRamp.Surface(base)` is the neutral spine. Neither pins a step: a colour the design mandates is the
main colour itself, and is used as it is.

How an app registers themes is in [getting started](getting-started.md#the-branding-service).

`SednaBrandStyle` reads the registered themes from DI and renders one `<style>`: `:root { … }`
for `Default`'s main colours, then `:root[data-theme="<name>"] { … }` for every other registered theme —
the main colours only, never a ramp step or the semantic tier, which already ship in the stylesheet and are
worked out from them. It renders as part of the server-rendered document rather than being
injected by JavaScript, so no page flashes the wrong colours before the theme applies.
`SednaUiBrand.ToCss(SednaUiOptions)` is the static method behind it, for an app that wants to
emit the CSS itself — per-request multi-tenant branding, for instance.

## Semantic families

Used consistently across buttons, badges and alerts:

| Family | Meaning |
|---|---|
| `go` | Sends something outward — approve, apply, send |
| `warn` | Changes who is in control — take over |
| `danger` | Destructive or failed |
| `info` | Informational |
| `secret` | Sensitive values |
| `cyan`, `orange`, `teal` | Categorical only, no meaning |

A panel's primary action is a filled button in its semantic colour.

## Z-order

| Layer | z-index | What sits there |
|---|---|---|
| Local stacking inside a component | -1, 0, 1, 2, 3 | **not the overlay scale** — see the note below |
| Topbar | 60 | `.topbar`, `.fab`, `.back-to-top`, a stuck `.page-head--collapse` |
| User widget | 200 | `.user-widget` |
| Drawer panel | 490 | `.drawer`, `.modal--floating` |
| Full-window layer | 500 | a `dialog.modal` while it closes, `.dropzone--page`, a full-screen `.md-editor` |
| Spotlight | 510 | `.spotlight-hole`, `.spotlight-tip` |
| Popover, dropdown menu | 550 | `.menu`, `.search-panel`, `.popover`, `.form-combo-panel`, the user widget's own panel, an opened `.page-toc--rail` |
| Toast | 600 | `.toast-stack` |
| Hover hints, reconnect banner | 1000 | `.sedna-tip`, `#components-reconnect-modal`, `.skip-link`, `.progress--route` |

A new overlay uses one of these values. `Every_z_index_comes_from_the_documented_scale` fails on any
other, so adding a layer means adding it to this table first.

**The graph uses the local values too**, inside its own frame: `0` for the canvas — a stacking context,
so whatever z-index the engine and its plugins give their own layers stays inside it — `1` for the wait
and the empty state that cover it, `2` for its toolbar and minimap, and `3` for the tooltip, the context
menu and the keyboard's focus ring above everything else in the frame.

**A banner under the topbar uses `3`**, so the shadow it draws for the header falls over the page's own positioned rows and a table's sticky header and stays under the header at 60.

**A sticky toolbar uses `3`**, as `.form-actions--sticky` does at the foot: `.toolbar--sticky` stays above a sticky table header and the pinned cells that scroll up to it, and under the topbar at 60.

**A workflow uses them inside its own diagram**, which isolates its stacking: `1` for the wires, so a
fork's bracket peels off a straight wire rather than notching it, and `2` for what sits on a line —
a decision's diamond and a loop's count.

**Every grip is `3`, the top of its holder's local stacking, and the holder isolates it.** The
grips are `.card-resize` and its `--inline` and `--corner` forms, a table's `.col-resize`, the
`.split-resize` between a split's two sides, a calendar block's `.cal-resize` and `.drag-handle`.
Whatever holds one — the card or the app's own panel, the header cell, the `.sedna-split`, the
calendar block, the row or head the handle sits in — is a stacking context (`isolation: isolate`, or
the `z-index` it has already), so:

- anything an app positions inside the holder at `2` or below lies under the grip — a layer that
  covers a panel while a `.panel-grid` is arranged, a positioned tile, a cell's own badge;
- the grip never reaches past its holder, so it does not paint over a pinned column, a sticky
  header or a toolbar that the holder scrolls under.

An app layer that must cover the grips as well takes a `z-index` above `3` and owns that choice.
A dropdown inside a holder is ordered within it; the library's menus are raised into the top layer
when they open, so they are not.

**The local values are a scale of their own, and a sticky table uses three of them.** They order
cells inside one table and never anything else: `1` is a pinned column's body cells, above the static
cells they slide across; `2` is `.table--sticky`'s header row and `.table--sticky-foot`'s footer row,
above those; `3` is the corner cell of a
pinned column, which is sticky on both axes and has to beat the other header cells as well — it is
first in DOM order, so at an equal z-index every one of them paints over it. That is the whole reason
the band is three wide rather than two.

**The pinned column starts at `1` and not at `0`.** `0` is not
above `auto`: a positioned child of an ordinary cell — a `.segmented-option`, a `.switch`, a
`.menu-anchor` — paints in the same step of the stacking order as a `z-index: 0` stacking context, and
the tie is broken by tree order, so such a control in a column to the right would slide over the pinned
cell as the table scrolls. `0` stays on the scale for a component that wants a floor of its own.

What the flat list does not say:

- **`.topbar` (60) and `.user-widget` (200) create stacking contexts.** A panel nested inside either is
  ordered *within* that context, so its z-index is local and cannot lift it above the rest of the page. A
  dropdown that must escape belongs in the top layer instead.
- **The top layer ignores z-index entirely.** An element promoted by `popover` or `dialog.showModal()`
  paints above every non-top-layer element regardless of this scale, and among top-layer elements the
  order is promotion order, not z-index. Once a family moves to the top layer, its row here describes
  the fallback path only. `.popover` and the command palette are both already there.
- **A spotlight over an open modal `<dialog>` leaves the scale too.** `sednaUi.spotlight` raises
  `.spotlight-hole` and `.spotlight-tip` into the top layer after the dialog, as manual popovers, and
  moves the bubble into the dialog — everything outside an open modal dialog is inert, and inertness
  follows the DOM rather than the paint order, so raising alone leaves the bubble visible and dead.
  Rung 510 is what applies to every other step.
- **The library's toast stack leaves the scale too.** `sednaUi.toast` makes its `.toast-stack` a
  manual popover and re-shows it for every toast, so it is promoted above any dialog opened since.
  While a modal `<dialog>` is open the stack is moved into the one on top — for the spotlight's reason:
  outside it the toasts would be inert, unclickable and never announced — and back to `<body>` when
  that dialog closes or is removed. Rung 600 is the fallback, and what orders a stack an app renders.
- **An item carried by a pointer leaves the scale too.** `sednaUi.drag` raises it into the top layer as
  a manual popover for the length of the drag, so no `overflow` around it clips it and nothing paints
  over it; the slot it left is held open on a neighbour, so the list does not close up under the pointer.
  Keyboard dragging raises nothing. `z-index: 3` on `[data-dragging="pointer"]` is only the fallback.
- **`.menu-anchor > .menu` is fixed and anchor-positioned, for the same reason.** An absolutely
  positioned panel is laid out inside the nearest scroll container and counts towards its scrollable
  overflow, so a menu opened from a toolbar, from a `.sedna-scroll-x` around a table or from any app
  container with an `overflow` of its own both grew that container a scrollbar and was clipped at its
  edge. It stays on rung 550, and `position-visibility`, at its initial value, hides it when its trigger
  scrolls out — a fixed panel does not travel with its anchor's scroller. `.user-widget > .menu` keeps
  its own `position: absolute` anchoring: the widget is not a scroll container. `data-menu-toggle` opens
  both, and `22-menu.js` leaves the user widget's panel out of the top layer.
- **An open dropdown and submenu are raised into the top layer.** Fixed still follows its containing
  block: an ancestor with a `transform`, `filter` or `contain` becomes the containing block of
  everything fixed inside it, and its `overflow` then clips the panel. `22-menu.js` gives an open `.menu-anchor > .menu` and its
  `.menu-sub` `popover="manual"` and `data-menu-raised`, and shows them, so nothing they sit in can
  clip or move them; 58-menu.css undoes the platform's popover styles for `[data-menu-raised]` and the
  panel keeps its anchor positioning. A panel drawn in the flow — the phone's sheet submenu — is not
  raised. A menu at a point is `.menu[popover]` without the marker.

## JavaScript

`Sedna.UI.js` exposes the global `sednaUi`:

| Member | Purpose |
|---|---|
| `configure(options)` | Storage prefix, notification icon, language cookie, default theme name, and the toast stack's close label (`toastDismissLabel`), pile (`toastPile`) and limit (`toastLimit`) |
| `settings` | `load()`, `save(key, value)` — null takes the reader's choice back, so the default applies —, `apply()`, `onChange(fn)` → unsubscribe. Keys: `theme`, `variant`, `cvd`, `contrast`, `density`, `dir`, `lang` |
| `tips` | Hover-hint engine. Set `tips.gate = el => bool` to suppress hints conditionally; `tips.setEnabled(bool)` switches them all, `tips.enabled` says which, and is what `ISednaUi.SetTipsEnabledAsync` calls. The bubble is hoverable, describes its trigger with `aria-describedby` while it shows, is inert and empty once hidden, shows on keyboard focus only (`:focus-visible`) and takes `data-tip-pos` of `top`, `bottom`, `left`, `right`, `inline-start` or `inline-end` (a rail link's default). `tips.at(rect, text, pos, of)` shows the same bubble beside a rectangle that is no element — a record on the graph's canvas; a press or the focus inside `of`, the element it belongs to, leaves it standing — and `tips.hide()` takes it down |
| `toast(message, options)` | Creates and reuses its own `.toast-stack[data-sedna-toasts]`, and leaves any stack the app wrote alone. The stack is a manual `popover` in the top layer, moved into the topmost open modal `<dialog>` while one is open. Returns its own remover, whose `id` names the toast; `timeout: 0` stays until dismissed; `dismissLabel` — or `configure({ toastDismissLabel })` — names the close button. `toast.show(message, options)` returns the id, `toast.dismiss(id)` removes it early, `toast.replace(id, message, options)` changes it in place or shows a new one when it has gone. `toast.present(template, data, options)` is a toast the app wrote: it clones the `<template>` (an element or an id) into the same stack, fills its `data-*` slots with text and puts `href` on its `[data-href]` link, and returns the id — 0 for no such template; `options.replace` puts it in the place of the toast it names, keeping the id. A control in it with `data-toast-value` ends it with that value and a `.toast-close` with null, and `toast.result(id)` is a promise of how a toast ended — answered at once for one already gone. With `configure({ toastPile: true })` the stack is `.toast-stack--pile`, opened by the CSS under the pointer or the focus, and every toast in an open pile holds its timer; `configure({ toastLimit: n })` shows the newest n and marks the older ones `data-toast-queued`, held until they show. A toast with a `.toast-close` can be swiped toward the inline end: the script writes `--toast-swipe`, `--toast-swipe-progress` and `data-toast-swiping`, and dismisses it as its close button would past a distance or a speed. `ISednaUi.PresentToastAsync`, `SednaToast.ResultAsync` and `ReplaceFromTemplateAsync` from C# |
| `modal` | The presenter for an app's own `<dialog>` — `.modal`, `.drawer`, `.sheet`, `.lightbox`. `show(id)` → `showModal()`, or `show()` for a dialog with `data-modeless`, returning a promise of its `returnValue` once it closes, or `null` for a close without one; a second `show` on an open dialog joins the first wait. `close(id, value)` → `close(value)`. `idle(id)` resolves once a closed dialog's transition has finished. An id that is not a `<dialog>` warns in the console and resolves `null` — an exception crossing the interop boundary from a Blazor handler tears down the circuit. `data-close-guard` on a `<dialog>` refuses its `cancel`, so no close request — Escape, a sheet swipe, a `request-close` command — closes it, and the app's `@oncancel` decides. The script refuses it because Razor renders `@oncancel:preventDefault` as a literal attribute. On an open modal it also turns Escape into `requestClose()`, whose `cancel` is always cancelable — Chromium otherwise stops honouring the refusal after a few presses without a click between. Escape another handler cancelled, or meant for an open popover, is left alone. A click on the backdrop closes a modal `.modal`, `.drawer` or `.sheet` as Escape does — the default, with nothing to write: a close request with no `returnValue`, so `show()` resolves `null` for both, and on a guarded dialog it raises `cancel` and the app decides. A press and a release both have to land on the backdrop, so a drag from a field out to it closes nothing. `closedby="closerequest"` opts a dialog out — Escape still closes it — and `closedby="none"` gives up Escape too; the script reads the platform's attribute so the default is the same in every engine, and an explicit `any` is left to the platform. A dialog opened without a modal (`data-modeless`) has no backdrop and closes on a click on the page beside it only with `closedby="any"`. A `.lightbox` fills the screen and has no backdrop, so with `closedby="any"` a click whose press and release both land on its `.lightbox-stage` or its own ground beside the picture is the same close request (`requestClose()`). A closing `.drawer` or `.sheet` slides out over the duration it slid in, from where it rests, and its backdrop fades with it; in an engine without `overlay` the script holds the closed dialog displayed, slides it out and dims the page with a fading shadow, from the transform transition's own timing, and reduced motion removes both. While any element carries both `data-close-guard` and `data-dirty` — a `<form>` holding unsaved work — `beforeunload` is refused, so the browser asks before a reload, a closed tab or a link out of the app. `data-dirty` is the app's, written and removed as the work is changed and saved; nothing tracks it. A Blazor navigation does not unload the page and is `NavigationLock`'s to ask about |
| `checks` | A field of checkboxes, keyed by the `name` its items post among the checkboxes of the same `<fieldset>` (else `<form>`, else page). A `[data-check-all="<name>"]` checkbox ticks or clears every item of that name and follows them — ticked when every changeable item is, `indeterminate` when some are; a `[data-check-count="<name>"]` element shows its `data-check-format` with `{n}` ticked and `{m}` in all, written into the text node already there; a `[data-check-exclusive]` item clears the others of its name when ticked, and is cleared when one of them is. A checkbox with an `aria-checked` the app rendered gets `indeterminate` to match it — set while it is `mixed` — so its native state never disagrees with it. A box it changes gets a bubbling `change`; a disabled or `aria-readonly` one is never changed. Followed on every `change`, `reset` and render that adds markup. `refresh()` |
| `range` | What the stylesheet cannot read off a range input: on a `.form-range-box` the ends of the fill (`--range-start`, `--range-end`) and on each `.form-range-bubble` the thumb's place (`--range-at`), as ratios of the track. Of two inputs in a box, one moved past the other is put level with it before a binding hears the `input`. An element with `data-range-value` in a bubble, or in an `<output class="form-range-value">` whose `for` names the range, shows the value, and the whole readout is copied into the range's `aria-valuetext`. Followed on every `input`, `reset` and render. `refresh()` for a page that set a value from code |
| — | `23-composer.js` adds no member. In the textarea of a `.chat-composer[data-enter-submit]` Enter presses the submit button, after a `change`, and Shift+Enter starts a line; nothing is sent while the button is disabled or busy, or while the composer offers Stop |
| — | `21-dependent.js` adds no member. It sets `inert` on a `.choice-dependent--dim` while its option is off — on, for `.choice-dependent--off` — where the stylesheet's `interactivity: inert` has no effect, marking what it set with `data-sedna-inert` so an `inert` the app wrote is never taken away. A `.form-error` or `.form-warning` between the option and the block keeps the pair, and a section's body pairs with a `.form-check` or `.switch` in the section's legend — a checkable `.form-section--box`. |
| `groups` | Folds a grouped list's group: a `[data-group-toggle]` inside a `.sticky-group-head` flips its `aria-expanded` on a click (not with `data-group-toggle="managed"`), and the rows up to the next head carry `data-group-hidden` while it is false — re-applied after every render, so a rendered `aria-expanded` and a row added to a folded group are followed. `toggle(button)`, `refresh()` |
| `menu` | Delegated dropdowns. `closeAll()`, for after a navigation. An open dropdown or submenu is put in the top layer (`popover="manual"`, marked `data-menu-raised`), so no panel it sits in can clip it. In every open menu ↑ ↓ Home End move between items, Page Up and Page Down go to the ends, and → ← enter and leave a `.menu-sub` opened by a `[data-menu-sub]` item, whose `aria-expanded` says whether it is shown; Escape in a submenu closes that level only. ↓ ↑ on the button that opens a menu open it and enter it at its first or last item, and the focus returns to the button after a choice. The pointer holds a submenu open through `data-hover` on its anchor, written from the pointer's own events, because `:hover` and `:focus-within` do not reach the anchor from inside a submenu in the top layer in Chromium. A submenu is held (`data-closing`) while the pointer is inside the polygon of its position when it left the row and the submenu's four corners, and a neighbouring row's submenu waits meanwhile (`data-sub-waiting` on the menu). The hold ends when the pointer leaves the polygon or rests for `--menu-sub-close-delay` (default 50 ms, a registered `<time>`) without coming nearer, and the row the pointer is on then opens its own submenu at once; returning to the row or reaching the submenu ends it too. A `.menu[popover]` opened at a point carries `data-menu-at-point`, and one opened by its `popovertarget` button is placed against the button. A menu opened while a pointer is down opens when it lifts, and a finger held on a `[data-menu-context]` element for `ui._.hold` asks for it (iOS sends no `contextmenu`). `--menu-sub-close-delay` is read in ms or s. `data-menu-context="<id>"` opens a `.menu[popover]` at the pointer on a right-click, or under the element for ContextMenu and Shift+F10, through an invisible `.menu-point` anchor; `openAt(panel, x, y, on)` does the same from script, with elements or ids, and returns whether a menu opened (`ISednaUi.OpenMenuAtAsync` from C#). A letter typed on an item moves to the next item whose label (`data-label`, else its text) starts with it, through the same typeahead as the tree. An `<input data-menu-filter>` inside a `.menu` filters its items with `ui._.score` as the reader types: a miss is `hidden`, as is a `.menu-label` with nothing left under it and every `.menu-sep`, the panel carries `data-menu-empty` while nothing matches, which shows the app's `.menu-empty` row, and the menu opens with the filter cleared and focused; Down leaves it for the first item, Up from that item returns, and Enter chooses the first item. The Tab or Shift+Tab that takes the focus out of an open menu — a dropdown, one at a point, a `.menu[popover]` a `popovertarget` button opened — closes it, and the focus goes on where the key sent it. Below 768px a dropdown and a menu at the pointer are a bottom sheet in the stylesheet; a press on the dimmed page above a dropdown's sheet lands on the panel's own `::before` and closes it like any press outside |
| `popover` | A `.popover` opened from something that cannot be a `popovertarget` button. `data-popover="<id>"` on any element opens and closes that popover by click, Enter or Space and anchors it there through `showPopover({ source })`, and writes `aria-expanded` and `aria-controls` on a trigger that is a button, a link or `role="button"` (a row or a hover-only trigger gets neither); a trigger nested in the trigger the card is open at leaves the card where it is; the click is taken, so a trigger inside a link does not follow it. `show(panel, trigger)`, `hide(panel)`, `toggle(panel, trigger)`, `triggerOf(panel)`. With `data-popover-hover` it is a hover card: it opens after `--hover-delay` under a resting pointer or on focus, stays while the pointer is on the card, and a click pins it until a second click on the trigger closes it. `data-popover-hover="only"` opens it on hover and focus alone: a click neither opens nor pins it, is left to the trigger's own action, and closes the card. A finger has no hover: a touch held on a hover card's trigger for 500ms opens the card pinned, the click that follows the press is taken so neither a link nor an `"only"` trigger's own action fires, and the platform's long-press menu is refused; a card opened that way reopens when the release light-dismisses it, until the next press or key. Any number of triggers may name one panel: open at one and opened at another, it closes and opens again there, and a trigger inside another open popover opens it as that popover's child (`showPopover({ source })`). A panel with `data-popover-for` is filled per trigger: before it opens, a bubbling `sedna-popover-fill` is dispatched on the trigger with `trigger` (its id) and `popover` (the panel's id); the panel opens when its `data-popover-for` reads the trigger's id, which the app writes in the render that fills it — at once when it already does — and a request the reader has left, or a newer one replaced, opens nothing. A trigger with no id opens the panel as it is, with a console warning. A hover card does not open on hover or focus while another `auto` popover is open that it would close — a menu, a picker, a pinned card — unless the trigger or the card is inside it; an unpinned hover card gives way. A pinned card stays at the trigger it was pinned at |
| — | `22-anchored.js` adds no member. It closes an open `.menu`, `.popover` or `.form-combo-panel` when a scroll moves its trigger — for a menu opened at a point, the element it is about, or any scroll outside it when it is about none — because an anchored `position: fixed` panel's offset is computed at reveal and never recomputed while the anchor scrolls — see the anchor-positioning note above |
| — | `22-scroll-edge.js` adds no member. It marks every `.sedna-scroll-x` with `data-scroll-start` / `data-scroll-end` as it scrolls, which is what a pinned table column's edge shadow reads in an engine without `scroll-state()` container queries — WebKit — and agrees with the query where it exists |
| — | `21-reveal.js` adds no member. A `[data-reveal]` button shows the password in the field its `aria-controls` names — else the password field in its own parent — as text, and hides it again. The field's `type` and the button's `aria-pressed` follow; the button's label is the app's and is never rewritten. When `aria-controls` names an element that is not a field — a `.secret-value` — the button marks it `data-sedna-revealed`, which the stylesheet unmasks, and `aria-pressed` follows the same way |
| — | `23-colour.js` adds no member. It keeps a `[data-color-picker]` on one colour: a pointer drag or the arrow keys on its `[data-color-area]` (`role="slider"`; left and right saturation, up and down brightness, Shift for steps of ten, Home End Page Up Page Down to the edges, physical in either direction) and the `input` of its native `[data-color-hue]` and `[data-color-alpha]` ranges write the app's `[data-color-value]` fields — lower-case hex, eight digits below full opacity, `rgb()` with `data-color-format="rgb"`, six digits in an `input type="color"` — and its `[data-color-channel]` number inputs, dispatching `input` on each, and `change` at a drag's end, on each key and on a slider's `change`. Typing a colour that parses in a field moves the rest; on `change` the field is rewritten in its format, or back to the last colour, before a binding reads it. It writes `--picker-hue`, `--picker-x`, `--picker-y`, `--picker-color` and `--picker-opaque` on the picker, and the area's `aria-valuenow` (the saturation) and `aria-valuetext` from the app's `data-color-valuetext`, with `{h}` `{s}` `{v}` `{a}` `{hex}` filled in, else the hex value |
| — | `22-tree.js` adds no member. It is the keyboard and the state behind a `.tree` (`role="tree"`): one tab stop with a roving `tabindex` it writes itself; ↓ ↑ over the visible items, → ← opening, entering, closing and leaving a branch — mirrored in RTL —, Home, End, `*` and typeahead (`ui._.typeahead`, shared); Space and a click pick an item with `aria-selected` (toggling it under `aria-multiselectable="true"`, where Shift+↓ ↑ and Ctrl+A also pick) or tick one with `aria-checked`, propagating the tick down to the children and up to the parents as `true`, `false` or `mixed`; Enter follows the row's link, else picks, else opens or closes. Each change is a bubbling event on the item naming it by `data-value` (else `data-label`, else its label): `sedna-tree-select` and `sedna-tree-check` with `item`, `selected` and `items`, `sedna-tree-expand` and `sedna-tree-collapse` with `item` and `lazy`. A branch with `data-tree-lazy` is marked `aria-busy="true"` when it opens until the app renders its children or drops the attribute. An item with `data-drag-item` and no handle gives Space and Enter to `drag`, and the keys are the drag's while one is under way. In a combo field's panel `combo` drives the tree instead |
| `combo` | The keyboard, open state and filtering behind a `data-combo` field: `open(el)`, `close(el)`. The page owns the selection — the script clicks the active option on Enter, clicks the last chip's `.chip-dismiss` on a second Backspace, clicks the `.form-combo-more` after the list once the list is scrolled to its end, stops the arrow keys on a `.form-combo-group-action` and, for one with `data-combo-toggle-group`, clicks each row of its group that has to change, and for `data-combo="free"` sends one `change` per committed entry, replacing the platform's own `change` on blur so an entry is never sent twice. It writes only attributes an app never renders (`aria-expanded`, `aria-activedescendant`, `hidden` on a filtered row, `data-active`, `data-armed`, `data-all-selected` on a group heading) and paints matches through the CSS Custom Highlight API, so a Blazor render never reverts it. `data-combo-managed` makes it keep the selection itself, for a page with no app behind it. A `.tree` (`role="tree"`) in the panel in place of the list makes a tree select: ↓ ↑ walk its visible items, → ← open and close a branch while nothing is typed, Enter clicks the item's row so the tree picks or ticks it, and a query hides every branch without a match and opens those with one; a managed field shows the picked item's label, or one chip per pick with a fully ticked branch as one chip |
| — | `22-toolbar.js` adds no member. Every `role="toolbar"` outside a rich-text editor is one tab stop with a roving `tabindex` it writes itself, on the control last used: ← → (↑ ↓ with `aria-orientation="vertical"`, mirrored right to left) move to the next and previous control and wrap, Home and End go to the ends, Alt, Ctrl and Meta with a key are left alone, a field keeps its own arrows, and a disabled control, one not shown and one inside a menu, popover or dialog the toolbar holds are not stops. `22-selection.js` takes its arrows from here |
| `tabs` | Delegated tabs with the arrow/Home/End keyboard contract. `select(tabOrPanelId)`. `data-tabs="managed"` hands the selection to the app: the keys move focus and click the tab, and the script writes no `aria-selected`, `tabindex` or `hidden`. The arrows follow the tablist's `aria-orientation` and leave Alt, Ctrl and Meta alone; a disabled or `aria-disabled` tab is passed over and cannot be selected; the selected tab is scrolled into view; and the panels a tab hides are `hidden="until-found"`, so find-in-page searches them and a match selects its tab (`beforematch`; a click in a managed list) — `SednaTabs.Panel` renders it, and an engine without the value hides them as `hidden` does. Delete or Backspace on a tab in a `.tab-item` presses its `.tab-close`; the app removes the tab, and the script then moves the lost focus to the selected tab, or to the button after an empty strip. A `data-tab-close` button in the panel closes the same way |
| `grid` | A `table[role="grid"]` is one tab stop: the cell that holds it has `tabindex="0"`, every other cell `-1`, and the controls inside cells `-1` too. ← → ↑ ↓ move between cells (mirrored right to left), Home/End to the row's ends, Ctrl/⌘+Home/End to the grid's, Page Up/Down by the rows its scroller shows, never under a pinned column or a sticky header; Enter or F2 on a cell moves into its control and Escape back. With `aria-multiselectable="true"`, Shift with a move or a click selects a rectangle as `aria-selected` on each cell, cleared by a plain move or Escape. A cell holding a `.cell-editor` edits in place on Enter, F2 or a double-click: the script writes `data-editing` on the cell and focuses the editor; Enter commits, Tab commits and edits the next cell, Escape restores the value it began with and fires `input`, and committing is the editor's own `change` on blur. A `<tr data-editing>` the app renders is a row in edit mode: its controls stay in the tab order, focus moves to its first editor, and Enter and Escape in an editor click its `[data-row-save]` and `[data-row-cancel]`. After any render the cell at the same row and column takes the tab stop, and the focus if it fell to the page. A sticky `<tfoot>` (`.table--sticky-foot`) is kept clear like a sticky header. A `table[role="treegrid"]` is the same grid over body rows carrying `aria-level` and, on a branch, `aria-expanded`: on the row's tree cell — the one holding `.tree-toggle`, else the first — → opens a closed branch and ← closes an open one or goes to the parent row's tree cell (mirrored right to left), Enter on a tree cell with nothing to edit or press and a click on the toggle open and close; the script owns `hidden` on the body rows, showing a row while every branch above it is open, and dispatches `sedna-tree-expand` / `sedna-tree-collapse` on the row with `item` (`data-value`, else the tree cell's text) and `lazy`, marking a `data-tree-lazy` row `aria-busy="true"` until the app renders rows under it or drops the attribute. `range(grid)` → `{ top, left, bottom, right }` (rows as `table.rows` counts them, columns counting spans) or null; `expanded(grid)` → the open branches' values in document order; `refresh(grid?)`. A header cell that is a `data-drag-item` is picked up with Space while Enter still moves into its controls, and every key is the drag's while one is under way; a `.col-resize` grip keeps the arrows along its axis and Home. Sort, filter and page are the app's own state; the script holds none of them |
| `nav` | The nav filter, the area rail, the bottom bar and region keys. `filter(input, query?)` narrows the `.nav` behind a `data-nav-filter` input to the links whose label or `data-keywords` contain every word typed, and returns how many match; Enter follows the first, Escape clears, and following a link clears. It writes `data-filtering` and `data-nav-miss` and the CSS does the rest, so a closed `.nav-group` shows its matches without its `open` changing. `showArea(itemOrPanelId)` shows the panel a `data-nav-area` rail item controls and hides the rest. A `.bottombar` with `data-hide-on-scroll` gets `data-away` while the scroller it shares a container with moves down, loses it on the way up, and loses it when focus enters the bar. F6 and Shift+F6 move focus between the frame's regions, and `moveRegion(step)` does the same from code, answering the region or null — see [Moving between regions](#moving-between-regions). The filter tests containment rather than calling the palette's ranker, because a filter shows every hit at equal weight and has no bottom for a weak one to sink to |
| `listbox` | The keyboard and the choice behind a `.listbox` (`role="listbox"` of `role="option"` rows), delegated from `document`: `values(listbox)` → the `data-value`s (else the text) of the rows chosen, in document order. One tab stop with `aria-activedescendant` and `data-active` on the row the keyboard is on; arrows, Home, End, typeahead, Space, Shift and Ctrl/⌘ + A. The script writes `aria-selected` and sends a bubbling `change` and `sedna-listbox-select` `{ values }` after each change. A listbox posts nothing |
| `transfer` | Names the rows chosen in a `.transfer`'s first list for its second: `add(host)`, `remove(host)`, each returning how many rows were named. Delegated from `[data-transfer-add]` / `[data-transfer-remove]` and from a double-click on a row. The script moves nothing: it dispatches a bubbling, cancelable `sedna-transfer` with `{ direction, values }` on the `[data-transfer]` container and the app moves the rows. `data-transfer-managed` on the container is for static markup with no framework: the script moves the rows itself after the event, unless it was cancelled (alphabetically only where the destination was already sorted), sends `change` on both lists, and a delegated `formdata` listener posts the destination whole under a select's `name` or a listbox's `data-transfer-name`. Selection is the platform's and nothing stays chosen after a move. The nearest `[data-transfer-live]` is filled with the app's sentence (`data-transfer-added`, `-removed`, `-none`; `{count}`, `{items}`, `{from}`, `{to}`) |
| — | `23-days.js` adds no member. A `.cal-month`, `.cal-months` or `.cal-years` whose days, months or years are `button.cal-day` / `button.cal-pick` keeps one tab stop — the button with `aria-pressed="true"`, else `aria-current`, else the first enabled — written as `tabindex`, and moves it with the arrow keys (mirrored in a right-to-left page), Home and End; a disabled button is passed over. Up and Down go to the nearest button in the row above or below. A month of events, whose days are not buttons, is left alone |
| `select` | `refresh(root?)` → how many it fixed. Fills in the `<selectedcontent>` clone a customizable `<select>` should have made and Blazor's render prevents, leaving the closed box blank. Runs on load and after any render that adds nodes; an app calls it only for a select it moved into place some other way |
| `selection` | A selection toolbar. Text the reader selects inside an element with `data-selection-toolbar="<id>"` opens the app's toolbar of that id — a `.selection-toolbar`, a manual `popover` — once the selection is made, placed in JavaScript above the selection's rectangle, below it where there is no room above, clamped into the viewport, with `data-side` saying which; a selection is no element, so it cannot be an anchor. It closes when the selection collapses or leaves the element, on Escape, a scroll, and when focus leaves it, and is placed again on a resize. Alt+F10 moves focus into it, ← → Home End move inside it (mirrored right to left) and Escape gives focus back. A press on a `[data-selection-action]` control in it closes it and dispatches a bubbling `sedna-selection` on the toolbar with `action`, `text`, `item` — the `data-selection-item` of the element the whole selection sits in, or null — and `source`, the host's id or null. A selection in a field inside the host is the field's. `current()` → `{ text, item, source }` or null, `close()` |
| `ghost` | Ghost text: a `textarea[data-suggestion]` inside a `.ghost-field` shows the rest of the app's suggestion after the caret, in the field's `.ghost-text` mirror, while it has the focus, the caret is at the end and what is typed starts the suggestion, ignoring case. The script writes the reader's text and the rest as the mirror's `data-ghost-typed` and `data-ghost-rest`, which the stylesheet draws, copies the textarea's font, spacing, padding and border widths onto it and lays it over the textarea's box. Tab writes the rest into the value and dispatches a bubbling `input`; Escape, or typing something the suggestion does not start with, dismisses it until the app writes a different one. The field's `[data-ghost-live]` element is the app's live region: the script writes its `data-ghost-said` sentence (`{suggestion}` filled in), or the suggestion, once when a suggestion appears — in an empty field too — and empties it when the suggestion goes. Textarea only; accepting is not undoable by the browser. `refresh(textarea)`, `accept(textarea)` → whether there was one, `dismiss(textarea)` |
| `mention` | Mentions: "@" in a `textarea[data-mention]` (or an input) opens the app's `.menu` whose id it names, filtered with the palette's matcher against each item's `data-label` or text and its `data-mention-value`. The focus stays in the field, which points at the `data-active` item with `aria-activedescendant`; Up and Down move, Page Up and Page Down go to the ends, Enter or Tab writes `@value ` in place of what was typed and dispatches `input` — taking the key from every other handler while open — and Escape closes until the next "@". `close()` closes an open list. Placed by `.mention-field` in CSS; nothing measures the caret |
| `palette` | Command palette over the app's own `<dialog class="palette" data-palette>`, opened by Ctrl/⌘-K once commands exist and a palette is in the page — unless what has the focus handled the key first, as the rich-text editor does for its link form: `register(list)`, `open()` → false with no palette, `close()`, `back()` → false on the root, `rank(query, page?)`. Rows are cloned from the dialog's `<template data-palette-item>`, `-group`, `-empty`, `-separator`, `-loading` and `-crumb`, with `data-label`, `data-note`, `data-icon`, `data-group` and `data-query` slots; the script adds the combobox/listbox roles and the selection state. A command with `opens` opens the page of commands whose `page` names it (its `run`, if any, is called as the page opens); Backspace in an empty input, Escape and a `data-palette-back` button go back one page, and Escape on the root closes. The script removes `hidden` from `data-palette-path` on a page and fills `data-palette-trail` with a crumb per page opened. While the dialog has `aria-busy="true"` the list ends with the loading row and the empty row is held back. A `pinned` command is never ranked and follows the matches. Separators and groups show only while nothing is typed; the arrow keys wrap. With `data-palette-source="server"` the app renders the rows and the script keeps the keyboard, the active row and the focus over them; a pick closes the dialog unless the row has `data-palette-keep`. What was found is said through the app's `[data-palette-live]` region, from `data-say-results`, `data-say-empty` and `data-say-loading` (`{count}`, `{query}`) |
| `search` | Header search behind a `data-search` input: `register(items)`, `rank(query)`, `close()`. The results panel is the app's `[data-search-panel]` — named by `data-search="<id>"`, else the one in the box, else the first in the page — filled from its `<template data-search-item>`, `-empty` and `-more` (`data-title`, `data-code`, `data-meta`, `data-tag`, `data-query`, `data-count`). Placed under the box unless it carries `.search-panel--anchored`. With `data-search-source="server"` on the input the app renders the rows and the script keeps the rest. `[data-search-live]` says what was found, as the palette's region does |
| `drag` | Drag and drop of the app's own items between `data-drag-zone`s: mouse and pen after a few pixels, a finger after `ui._.hold` (on a `data-drag-handle`, at once), and Space / arrows / Space or Escape from the keyboard, announced through the app's `[data-drag-live]` region in its own sentences. It moves no node: it writes `data-dragging`, `data-drop-state`, `data-drop-over` and `data-drop-edge`, raises a pointer-carried item into the top layer as a manual `popover` with its box in `--drag-*` custom properties, holds its slot open on a neighbour with `data-drag-slot`, clears all of it, then dispatches `sedna-dragstart` (cancelable), `sedna-drop` on the zone landed in (`item`, `items`, `type`, `from`, `to`, `index`, `fromIndex`, `keyboard`, `fromSlot`, `effect`; only when the item moved or was copied) and `sedna-dragend`, each with `effect`. `index` counts the destination without the item. An item lifted while selected — `aria-selected="true"`, or a checked `input[data-drag-select]` inside it — carries its zone's whole selection: `items` lists every id carried in document order (`[item]` when alone), `index` counts the destination without any of them, a zone is valid only if it takes all of them, the others are marked `data-drag-carried` and the lifted item `data-drag-count`, and `{items}` gives the count to an announcement. `data-drag-effect="copy"` on the zone a drag starts from, or on the item, makes it a copy: `effect` is `"copy"` in all three events, the original and what it carries stay where they are marked `data-drag-copy` — under a pointer it is raised but pinned over its own place, following it when anything scrolls, and its `::before` carries its name from `--drag-name` — the zone it came from does not take it, and `sedna-dragend` names the original's own place; `data-drag-effect="move"` on an item overrides its zone. A zone carrying its own `data-drag-pickup`, `data-drag-move`, `data-drag-drop` or `data-drag-cancel` is announced in that sentence rather than the live region's for that zone. Space or Enter on an item that is held in place says the region's `data-drag-locked`, with `{item}`, where the app wrote it. Page Up and Page Down from a zone the item cannot land in go to the nearest zone that takes it before or after it in the document. Zones sharing `data-drag-group` trade items, `data-drag-accept` restricts them by `data-drag-type`, and no item is offered a zone inside itself. Scrolls any scroller the pointer is held against. Focus returns to the item once the app has re-rendered it. `data-drag-handle="pointer"` is a handle for the pointer alone — a header cell's sort button drags the column and still sorts — and the keyboard picks up the item itself. A zone with `data-drag-axis="slot"` is a place an item is put — a calendar's day or half hour — rather than a list it joins: a slot under an item that refuses the drop still takes it, `sedna-drop` adds `fromSlot` (the slot the drag started over: under the pointer, or under the item's start from the keyboard; null for any other drop), a drop back on it sends nothing, and the keyboard starts on it and moves to the nearest slot in the arrow's direction on screen. A zone with `data-drag-axis="cells"` is a `.panel-grid`: it takes only its own panels, one at a time, and only while it carries `data-arrange` and is not stacked; a panel lifts into the top layer as any item does, the cell its corner is nearest is the target, the others make room through `panels` (below) and the grid marks the cell; the arrows move it a column across — mirrored right to left — or to the next row where it lands elsewhere; `{column}` and `{row}` fill an announcement; `sedna-drop` adds `x`, `y` and `panels`, the whole arrangement, `index` is the panel's place in its reading order, and a drop that changes no panel sends nothing. A table's header row with `data-drag-axis="x"` reorders its header cells: a cell is carried along its row and never raised, and a press on a `[data-resize]` grip inside an item resizes instead. A pick-up key another part has already handled (`defaultPrevented`) picks nothing up. `cancel()`, `active()` → the dragged item's id or null, `move(item, to, index)` → whether the item moved: it sends `sedna-dragstart`, `sedna-drop` and `sedna-dragend` with `keyboard` false and moves no node, for a button the app writes where dragging is not the only way; it works for a list, a slot (a calendar's day or hour; `index` is ignored) and a panel grid (`index` is the cell in reading order, row * columns + column). An item given by its id is the first with that id inside `to` when a zone is given, else the first in the document. A refused move is silent. Only the pointer that lifted an item carries it, a touch drag arms nothing to swallow a click, and the scroll at an edge follows the time a frame took and ignores the app's `scroll-behavior`. The handle that picked an item up from the keyboard carries `aria-pressed="true"`, a drop or a cancel is announced under a pointer too, and the touch listener that stops the page scrolling sits on each zone. |
| `resize` | A handle the app writes, `[data-resize="--property"]` with `role="separator"`, resizes its parent — or the element `data-resize-on` names — by writing that custom property in pixels: by drag, snapped to `data-resize-step` (8), bounded by `aria-valuemin`/`aria-valuemax`, else by the handle's registered `--resize-min`/`--resize-max` lengths (a `.col-resize` grip takes its column's `--col-min`/`--col-max`); by the arrow keys, a step or four with Shift; Home or a double-click removes it, and `aria-valuenow` is then the size drawn. Escape during a drag puts the size back and sends nothing. `aria-orientation` picks the axis, `data-resize-measure` the child whose size it starts from. The app writes the starting `aria-valuenow`, which a focusable separator needs; the script keeps it current and dispatches a bubbling `sedna-resize` with `property`, `value` (null once reset), `folded` and `key` — the handle's `data-resize-key`, a table column's name, or null. Alt+Shift with an arrow on the element a grip is the direct child of — a header cell — moves it a step, and Alt+Shift+Home resets it; in a keyboard grid the grip keeps the arrows along its axis and Home. `data-resize-fold="<px>"` folds instead of resizing when a drag ends below it, or an arrow key asks for less at the minimum: the size goes back to what it was, `folded` is true, and the app folds it — a card takes `.card--folded`; `data-resize-folding` is on the handle while a drag is below it. A card's handle may write `--card-max-height` instead of `--card-height`, making the height a ceiling. `data-resize` naming two properties — inline size, then block size — is a corner: both axes at once, each with the bounds, step and `aria-valuenow` of the handle on the same element that writes that property alone, one `sedna-resize` per property changed, no fold. A handle on a `.panel-grid` panel writing `--panel-w` or `--panel-h` counts in cells and hands the size to `panels`: `aria-valuemin`/`aria-valuemax` are cells, `data-panel-ratio` on the panel keeps its shape to the nearest row, `sedna-resize` carries `value` in cells, `key` as the panel's id and `panels`, the app's property and the handle's `aria-valuenow` are left for the app to render, Home resets nothing, and outside arrange mode it does nothing. `reset(handle)` `step(handle, n)` grows the target by `n` steps of `data-resize-step` — cells on a panel grid — or shrinks it for a negative `n`, and sends the `sedna-resize` a drag that ended there does, for a button the app writes where dragging is not the only way. Only the pointer that pressed moves and ends a resize. `data-resize-step` and `data-resize-fold` may be written in `rem` (`1.5rem`), which the script resolves against the root font size, a bound in rem goes in `--resize-min` or `--resize-max`, an `aria-value*` is always a number, and `sedna-resize` carries the step's size in pixels as `step`, so an app that sizes in hours or lines divides `value` by it and never needs the pixels of a rem (`SednaResizeEventArgs.Step`) |
| `move` | A `dialog.modal[data-movable]` the reader moves: a press on its `.modal-header`, except on a control in it, drags it; a `[data-move-handle]` button in the header takes the arrow keys, a step or four with Shift, and Home puts it back; Escape during a drag puts it back where the drag began and closes nothing. It writes `--move-x` and `--move-y` on the dialog, in pixels, and keeps them when it closes; the header never leaves the window, checked again when the dialog opens and the window resizes. An open `.modal--floating` also gets `--float-index`, the lowest number no other open one has, which offsets it. `by(dialog, x, y)` moves it by pixels within the same bounds and `reset(dialog)` puts it back, each taking the element or its id and returning whether it moved, for a button the app writes where dragging is not the only way |
| `panels` | The layout of a `.panel-grid`. `arrange(panels, columns, moved)` → new `{ id, x, y, w, h }` in reading order: `moved` (its id, and any of x, y, w, h) is put first, a panel in its way goes down below it, then every panel floats up until it rests on the top or a panel above it; the moved one wins a tie on its row unless it moved down. Pure; `SednaPanels.Arrange` is the same in C#, held to the same cases. `drag` and `resize` preview through it: they write `--panel-preview-x/y/w/h` on every panel and `--panel-drop-x/y/w/h` on the grid, never the app's `--panel-*`, and once a drop or resize is reported hold the preview until the app writes a panel's `style`, adds or removes a panel, or three seconds pass, then clear it |
| `dropzone` | Delegated drag-and-drop for a `data-dropzone` zone: maintains `.dropzone--over`, hands a dropped file to the zone's own `input[type=file]` as a `change` event. `data-dropzone="page"` on the app's overlay makes the whole window the target: it carries `.dropzone--over` while files are dragged over the window, until they leave it, drop, the drag ends or Escape, and a drop outside an ordinary zone goes to the input `data-dropzone-input` names, else the overlay's own. `reset()` clears the highlight |
| `output` | Follow-tail for a `data-follow` output pane or `.chat` thread: sticks to the newest line, also while text grows inside it or the pane changes size, releases when the reader scrolls up, re-attaches when they scroll back down. `data-follow` is the app's switch — removing it stops following, adding it again jumps to the newest line. While the reader is scrolled away the pane carries `data-follow-paused`, which shows a `.output-jump` or `.chat-jump` button, and a bubbling `sedna-follow` event with `detail.following` fires on each change. Opening a row's `<details>` past the bottom releases following, and an open menu in the pane holds it still. A `data-follow-resume` button follows the pane its `aria-controls` names, or the one in its `.output-panel`, `.chat-pane` or `.chat-flyover`. `follow(pane)`, `isFollowing(pane)` — whether it has `data-follow` and the reader has not scrolled away |
| `workflow` | Keeps the step at work in view in a `.workflow` with `data-follow`: the last step marked `running`, else the last `waiting`, else the first `next`. When states change it scrolls the diagram — never the page — until that step's node is in the middle, smoothly unless the reader asked for reduced motion, and lands a smooth scroll at once where the tab is not painted. A scroll that follows the reader's own input and takes the step out of view releases following: the diagram carries `data-follow-paused` and a bubbling `sedna-follow` fires with `detail.following`, as for an output pane; scrolling the step back into view follows again. A scroll the reader did not start never releases it. `data-follow` is the app's switch, and adding it again goes to the step at work. A `data-follow-resume` button follows the diagram its `aria-controls` names, or the nearest following diagram around it. It also marks each part of every `.workflow` — a step, a fork, a loop — more than half a view out of sight `data-workflow-away`, swept on a scroll, a resize or a change inside a diagram and never per frame; the stylesheet lets the browser skip rendering such a part, at the size it had, and a part in view is never contained. `follow(canvas)`, `isFollowing(canvas)` — as for a pane: whether it has `data-follow` and the reader has not scrolled away |
| `fullscreen` | A button with `data-fullscreen` puts the element its `aria-controls` names — else the whole page — into full screen, and takes it out again; its `aria-pressed` follows, however the reader leaves. Full screen needs the reader's press, so it cannot start from a timer or on load. Make the element a surface: it is shown alone on a black backdrop. `toggle(element?)` resolves whether the element is in full screen afterwards; `isOn(element?)` |
| `codeBlock` | `toggle(block, expanded?)` — expands or collapses a `.code-block--clamped`. Delegated from `[data-code-expand]` |
| `clamp` | Show more for a clamped block. A `[data-clamp-toggle]` button opens and closes the `.text-clamp-2` / `.text-clamp-3` block its `aria-controls` names — else the element just before it — by flipping its own `aria-expanded` and writing `data-clamp-open` on the block, which lifts the clamp. The labels are the app's, `.text-clamp-more` and `.text-clamp-less`, shown by `aria-expanded`. While the block is closed and its text fits, the button carries `data-clamp-fits` and is hidden; that is measured on load, when content arrives and when the block changes size. `toggle(button, open?)` returns whether it is open afterwards; `refresh(root?)` measures again and returns how many toggles there are |
| `carousel` | The behaviour behind a `.carousel` with `data-carousel`. `data-carousel-prev` / `data-carousel-next` move one slide, `data-carousel-to="n"` goes to slide n counted from 1 — smoothly, at once under reduced motion. The slide in view (the track's element child whose inline start is nearest the track's) and its dot carry `aria-current="true"`, and the previous or next button with nowhere to go `aria-disabled="true"`, staying focusable. On the focused `.carousel-track` ← → move a slide, mirrored right to left, and Home / End go to the ends. Once the track comes to rest on another slide, the app's `[data-carousel-live]` region gets its `data-carousel-say` sentence with `{position}`, `{count}` and `{label}` filled in, else the slide's `aria-label`; nothing is said on load. It never moves on a timer. `go(el, index)`, `next(el)`, `prev(el)` return the index gone to, `current(el)` the one in view, counted from 0, or -1. A press before the track arrives goes on from the slide it is heading for; with several slides to a view the last is the one in view at the end |
| — | `29-fragment.js` adds no member. A click on a link written as a bare fragment (`href="#main"`) whose target is on the page is cancelled, and the target is scrolled to and focused — under `<base href="/">` the link would otherwise open the start page, and Blazor's own same-page jump never moves focus. `#top`, where no element has that id, scrolls the scroller the link is in — `.page`, a `.sedna-scroll` or the document — back to its start and focuses it. A modified click, a click another handler already cancelled, and a fragment naming no element are left alone. The address does not change |
| — | `29-spy.js` adds no member. A nav carrying `data-spy` lists the page's sections as bare fragment links, and the link to the section the reader is in carries `aria-current="location"`: the one whose heading most recently came into the top two fifths of what scrolls it — the frame's `.page`, a `.sedna-scroll` or the document — as an `IntersectionObserver` reports, the first link before any heading has arrived and the last once the scroller is at its end. A click on one of the links makes it current until the reader scrolls again. Where the nav scrolls on its own — a `.page-toc` held beside the page, or its rail opened — the current link is kept in view inside it, never by moving the page. Lists and headings a render adds or replaces are picked up as they land |
| — | `Sedna.UI.lib.module.js`, the Blazor initializer, wires `data-status-action` — `resume`, `retry`, `reload` or `dismiss` — in the reconnect and error bars with one delegated click handler: `resume` and `retry` call `resumeCircuit()` and `reconnect()` on the object the framework handed the initializer and reload when they fail, `dismiss` hides the `#blazor-error-ui` it is in. It works while the circuit is down and under a Content Security Policy without `'unsafe-inline'` |
| — | `29-sticky.js` adds no member. It measures the sticky parts and writes each size, as a `-measured` property that the stylesheet's own height token is made of (`--table-head-height` is `--table-head-measured`), so a height an app sets itself is not replaced, on the element whose contents the part covers: a `.toolbar--sticky`'s height as `--toolbar-sticky-measured` on its parent (which `--toolbar-sticky-height`, `--toolbar-sticky-reach`, and so a `.table--sticky` head in that parent, read), a form actions row's as `--form-actions-measured`, a `.table--sticky` head, filter row, group row and foot as `--table-head-measured`, `--table-filter-measured`, `--table-group-measured` and `--table-foot-measured` on the table, the foot of the lowest `.sticky-group-head` as `--group-head-measured`, and `.cal-agenda-head`, `.cal-week-head` and `.chat-day` heights. A table's pinned columns get their width as `--table-pin-start-measured` and `--table-pin-end-measured`. Each part states how far it reaches as `--sticky-reach-start` / `--sticky-reach-end`, which every focusable element and every `[id]` inside takes as `scroll-margin-block`, so focus and a link to a heading stop short of the part; `--sticky-reach-inline-start` / `--sticky-reach-inline-end` do the same sideways. It also writes `data-table-wide` on a card, or a card's body, whose table is wider than it, and the stylesheet lets that one scroll. It measures again when a part changes size, when content lands, and when a render puts a host's `style` back, and takes a value off a host whose part has gone. Without it the stylesheet assumes one line of each |
| — | `29-time.js` adds no member. It keeps every `<time datetime>` with `data-relative` (time since) or `data-countdown` (time left) current from one timer, which sleeps until the soonest element changes — the next whole unit, or the next unit taking over — and not at all while the page is hidden. The words are the app's: a format per unit — `data-seconds`, `data-minutes`, `data-hours`, `data-days`, `data-weeks`, `data-months`, `data-years` — with `{n}` where the number goes, and optionally one per plural category of the nearest `lang`, `data-minutes-one` and `-two`, `-few`, `-many`, `-zero`. The script picks the unit, formats the number with `Intl.NumberFormat` and writes the result into the element's own text node; a unit with no format is counted in the next smaller one that has one, and an element with no formats is left alone. Counts are whole units rounded down; a countdown never shows zero before it is zero, and at zero dispatches a bubbling `sedna-countdown-end` with `detail.until` once per element and `datetime`. Elements a render adds, and a `datetime`, format or `lang` it changes, are picked up as they land |
| `spotlight` | Tour geometry and the input model, not the sequence. `at(hole, target, { pad, include, scroll })` positions `.spotlight-hole` over an element, a list of them or a selector — correctly inside a CSS-zoomed frame — and returns the rectangle; `scroll: 'nearest'` or `'center'` brings the target into view first, once per step under `follow` — `null` when nothing visible is left; `tipAt(tip, rect, { placement, gap, margin, boundary })` places the bubble on any of the four sides, flips it when the side does not fit, clamps it into the viewport — or into `boundary` — and reports the side used; `follow(hole, target, opts)` keeps both attached across scroll, resize, re-render and a dialog opening or closing, `focus: true` moves the keyboard focus into the bubble and back at `stop()`; returning `{ update, stop, side }`; `lock(opts)` / `unlock()` make the rest of the page inert and gate hover hints. A step whose target is inside an open modal `<dialog>` raises the hole and the bubble into the top layer after it and moves the bubble inside, and puts both back when the step leaves or the dialog closes. The steps, the copy and the order stay the app's |
| `graph` | The graph's front door. It finds every `[data-graph]`, starts each as it comes within a screen of the viewport — importing `Sedna.UI.graph.js` and the engine, relative to itself, the first time — delegates the `data-graph-*` controls from `document`, and takes a graph down when its element leaves the document. `get(elOrId)` resolves the graph's handle, `init(root)` starts every graph in `root` at once, `invoke(id, method, args)` is the bridge `ISednaGraphs` calls. The handle, the controls and the events are in [graph.md](graph.md) |
| `editor` | The rich-text editor's front door: `get(el or id)` resolves the editor's handle — `state()`, `html()`, `set(html)`, `insert(text)`, `insertImage(url, alt, width, height)`, `insertVideo(url, label, width, height)`, `mentions(list)`, `focus()`, `enable(on)`, `quill`, `destroy()` — starting it if need be; `init(root?)` starts every editor in `root` at once; `invoke(id, method, args)` is the `ISednaEditors` bridge. See `docs/editor.md` |
| `chart` | The chart's front door. It registers `[data-chart]` with the surface loader, which imports `Sedna.UI.chart.js` the first time a page shows one, gives each chart `role="application"` and a tab stop the moment it is found, and delegates the legend's `data-chart-toggle` buttons from `document`. `get(elOrId)` resolves the chart's handle — `element`, `type`, `data`, `set(data)`, `reset()`, `toggle(name, shown)`, `redraw()` — starting it if need be; `init(root)` starts every chart in `root` at once. The markup, the keyboard and the event are in [charts.md](charts.md) |
| — | `45-orb.js` adds no member. It is the orb's front door: it registers `[data-orb]` with the surface loader, which imports `Sedna.UI.orb.js` the first time a page shows one, and gives each orb `role="img"` the moment it is found. The app's `aria-label` names it, and its attributes drive it — see [orb.md](orb.md) |
| — | `47-signature.js` adds no member. It is the signature pad's front door: it registers `[data-signature]` with the surface loader, which imports `Sedna.UI.signature.js` the first time a page shows one, and gives the pad's `[data-signature-pad]` `role="img"` the moment it is found. The app's field, `[data-signature-value]`, holds the value — see [signature.md](signature.md) |
| — | `49-crop.js` adds no member. It is the picture crop's front door: it registers `[data-crop]` with the surface loader, which imports `Sedna.UI.crop.js` the first time a page shows one. The app's field, `[data-crop-value]`, holds the area — see [crop.md](crop.md) |
| — | `49-barcode.js` adds no member. It is the barcode's front door: it registers `[data-barcode]` with the surface loader, which imports `Sedna.UI.barcode.js` the first time a page shows one, and gives each barcode `role="img"` the moment it is found. The app's `aria-label` names it — see [barcode.md](barcode.md) |
| — | `49-json-view.js` adds no member. It is the JSON viewer's front door: it registers `[data-json-view]` with the surface loader, which imports `Sedna.UI.json-view.js` the first time a page shows one. The keyboard is the tree's — see [json-view.md](json-view.md) |
| — | `49-gantt.js` adds no member. It is the Gantt chart's front door: it registers `[data-gantt]` with the surface loader, which imports `Sedna.UI.gantt.js` the first time a page shows one. `sedna-gantt-change`, `sedna-gantt-link` and `sedna-gantt-select` say what the reader did — see [gantt.md](gantt.md) |
| `qr` | The QR code's front door. It registers `[data-qr]` with the surface loader, which imports `Sedna.UI.qr.js` the first time a page shows one, and gives each code `role="img"` the moment it is found. The app's `aria-label` names it, and its attributes drive it — see [qr.md](qr.md). `get(el or id)` → a promise of the code's handle (`version`, `level`, `mask`, `modules`, `mode`, `redraw()`, `toSvg(options)`, `toBlob(options)`, `download(options)`); `download(target, { format: 'svg' \| 'png', size, name })` → a promise of what was saved, which rejects with the reason; `init(root)` → a promise of how many codes it started. Every `[data-qr-download]` control the app wrote is delegated from `document`, and a save says how it went with the bubbling events `sedna-qr-download` and `sedna-qr-error` |
| — | `46-mochi.js` adds no member. It watches every `.mochi` and marks one more than a little way out of the viewport `data-mochi-away`, which holds all its loops and skips rendering the drawing until it comes back — a drawing nobody can see costs nothing. Mochi needs no script; without this one, its loops simply run |
| `surfaces` | The loader every shipped surface's front door registers with — `ui._.surface(spec)` — in `42-surfaces.js`. `release()`, called by `Sedna.UI.lib.module.js` once Blazor has started, ends the wait on a prerendered page, where surfaces are held so that each starts once, in the markup the interactive render leaves. The loader finds the surface's elements, imports the surface's module relative to this script as one comes within a screen of the viewport, tries again when it did not arrive, disposes one whose element has gone, starts one again that came back, gives each the light variant while the page prints, and tells a surface that paints when its colours may have changed (`ui._.onTheme(fn)`). See [surfaces.md](surfaces.md) |
| `md` | Markdown editor, in three parts: `30-markdown.js` wires it, `31-markdown-render.js` is the renderer and `32-markdown-edit.js` holds the commands and keys. `init(root?)` wires every `.md-editor` in `root` (the document by default) and is idempotent per editor; it sets `data-md-view` (`write`, `preview` or `split`) from the Write/Preview/Split radios, keeps the preview — drawn only while the view shows it, and settled one top-level block at a time so the blocks a keystroke leaves alone stay the same nodes, a playing video among them — and every `[data-md-count="words|characters|lines"]` in the editor or in the `.form-field` round it current, and runs full-screen (`data-md-fullscreen` on the root, the page behind it `inert`, Escape leaves). `apply(textarea, cmd)` runs a command on the selection and returns whether `cmd` is one: `bold` `italic` `strike` `code` `codeblock` `h1`–`h6` `ul` `ol` `task` `quote` `hr` `table` `link` `image` `video` `indent` `outdent` `undo` `redo`; `data-md-cmd` on an element of the editor calls it, and `fullscreen` is the one command that is not the textarea's. `insert(textarea, text)` replaces the selection with the app's own text — a link from its picker — and leaves the caret after it. Every edit is typed with `document.execCommand('insertText')`, so the browser's undo steps back over it one command at a time, and reaches the textarea as one bubbling `input` event, which `@bind:event="oninput"` picks up; focus returns to the textarea. A textarea keeps its selection while focus is elsewhere, so `insert` called after a dialog from the toolbar closes lands where the caret was. On the textarea: Ctrl/Cmd+B, I, K, E, Shift+X, Shift+7/8/9, Alt+1–6 and Alt+C run commands; Enter goes on with a list, task or quote and an empty item ends it; Tab and Shift+Tab indent and outdent list items and move through a table's cells, only where they can, and otherwise leave the field; an address pasted over a selection makes it a link; `data-md-keys="off"` on the root turns all of it off. A file pasted (with no text) or dropped sends `sedna-md-file`, bubbling and cancelable, with `{ files: [{ id, name, type, size }], index }`; `file(textarea, id)` is the `File`, kept for the last twenty; a file nobody takes shows `[data-md-file-notice]`. `render(src)` — CommonMark and the GitHub extensions; see below |
| `copyText` (the Clipboard API on a secure context, false elsewhere), `openTab` (http, https, relative — resolved against the document's base — and `blob:` addresses; false for any other and for an empty one, which `ISednaUi.OpenTabAsync` returns as a bool), `viewportWidth`, `scrollPageTop`, `timeZone` | Interop helpers. `scrollPageTop` resets `.page`, which is the only scroll container the frame has and therefore the one navigation leaves where it was; after Back or Forward it puts the page where the reader left that entry instead, and keeps it there while the page renders, until the reader acts or something scrolls the page up — `scrollTo`, the app's own scroll. A browser without the Navigation API starts at the top. `timeZone()` reads the browser's IANA zone from `Intl` at call time — an id, never an offset, and null where the browser refuses |
| `scrollTo(target, scrollPage)` | Scrolls an element, or the one with an id, to the upper third of the nearest ancestor that scrolls, and moves no focus. The page and every scroller further out move only with `scrollPage`. Sticky heads, `scroll-padding`, `scroll-margin` and a CSS zoom are reckoned with, one already standing there is left, and it jumps rather than glides under reduced motion. False when there is nothing to show. `ISednaUi.ScrollToAsync` |
| `getItem`, `setItem` | `localStorage` access; `setItem(key, null)` removes the key |
| `watchSettings`, `unwatchSettings` | The Blazor bridge for `settings.onChange`: takes a `DotNetObjectReference` and returns `{ id, settings }`: the id to unwatch with, and the settings as they are now. A call .NET does not answer, because the connection is down, is made again with the settings of that moment. `ISednaSettings` is the C# side; nothing else should call these |
| `requestNotify`, `notify`, `ping` | Desktop notifications and an audio ping |

`ui._` also exists and is **private** — shared closure state the parts need. It may change in a patch.

Several behaviours are delegated from `document`, so content rendered after load is covered without
re-wiring: hover hints, `data-menu-toggle`, `data-combo`, `role="tree"`, `data-tabs`, `data-search`, `data-drag-zone`, `data-dropzone`,
`data-sheet`, `data-close-guard`, `data-reveal`, `data-color-picker`, `data-spy`, `data-clamp-toggle`, `data-carousel`, same-page fragment links, and `data-copy` / `data-copy-target`. The last two have no
member on the global — the attribute is the whole API. The outcome is `data-copied="ok"` or
`"failed"` on the button for 1.4 seconds; the app's markup marks what shows at rest with
`data-copied-hide` and what replaces it with `data-copied-show="ok"` / `"failed"`, and the stylesheet
does the rest. The script never rewrites the button.

`data-sheet` on a `<dialog class="sheet">` opts into dragging it down to dismiss: the sheet follows
the pointer from the handle or the header, and closes past a quarter of its height or on a flick —
through `requestClose()`, so a sheet with `data-close-guard` springs back instead.
It is `<dialog>`-only, because the `div` form's open state is a class the app owns. The handle stays
unfocusable, so the drag is deliberately not a keyboard path — the close button is what makes a
sheet dismissible.
`data-sheet-snap="50%"` beside it lists heights the sheet also rests at, each the share of the sheet
that shows; its full height is always one. It opens at the first one listed, a drag lets go at the
nearest — a flick goes on to the next in its direction — and a drag down past the lowest closes it. The
script writes the rest as `--sheet-rest`, a translate in percent of the sheet's own height, and the share
as `data-sheet-at`; the stylesheet makes a snapping sheet its full 85dvh. A control inside it with
`data-sheet-expand` — the handle written as a `<button>` — is the keyboard path: it steps to the next
height up, from the full one back to the first, and carries `aria-expanded` while the sheet is full.
The collapsed rail's labels are the hover hints: a rail link's `data-tip` is placed on the inline end of the icon, on hover, keyboard focus and a long press.

`palette` and `search` rank with the same function, `ui._.rank`: the whole query first, then every word of
it in any order, and a hit in a secondary field — a keyword, a note — after one in the name. Two copies
would drift, and the drift would be found by someone seeing one query ordered two ways on one page.

A member that takes an element takes its id as well, and does nothing for one the page does not have.

`search`'s index lives in the browser, which is what makes it suitable for a fixed, known set — an
app's pages, reports and settings screens — and unsuitable for a database. An app that needs a query
per keystroke owns that itself: the debounce length, cancelling a superseded keystroke and the busy
state are all decisions about *its* backend. It renders the rows with the same classes and writes
`data-search-source="server"` beside `data-search`; the palette takes `data-palette-source="server"`. The
script then keeps the keyboard, the active row, the focus and the announcements over rows it did not
write (`js-parts/23-rows.js`), and never touches the rows themselves.

`sednaUi.md.render()` never writes markup the source supplied. Every `<` is text; each element, attribute, class and value in the output is written from a fixed list, text and attribute values go through one escape function, and an address goes through `ui._.safeHref()` — links keep `http:`, `https:`, `mailto:`, `tel:` and relative addresses, images and videos `http:`, `https:` and relative ones. `MarkdownRenderTests` holds this: it renders a matrix of constructs against exact HTML, and parses what comes out for a list of hostile sources and fails on any element, attribute or scheme outside the set. It reads blocks (paragraphs, ATX and setext headings, quotes, nested tight and loose lists, task lists, fenced and indented code, rules, tables with alignment) and inline syntax (emphasis, strong, strikethrough, code spans, links with titles, autolinks, bare addresses, references, images, videos, hard and soft breaks, escapes and character references). Left out: raw HTML, footnotes, definition lists, math, emoji codes, heading ids, front matter, and reference definitions over more than one line. Blockquote and list nesting is cut off at 24 levels, a reference label is read up to 999 characters, a link's destination and title are read within one work budget that grows with the source, and the time is linear in the length of the source. The output is bounded too, for the whole document: the empty cells that pad short table rows are held to a budget of one per source character, and the text that references add to twice the source in escaped characters, each with a floor that no ordinary document reaches (`MarkdownBoundsTests`). Every link carries `target="_blank"` and `rel="noopener noreferrer"`, every image and video `referrerpolicy="no-referrer"`, and a code block's `<pre>` is a tab stop (`tabindex="0"`) so a keyboard reader can scroll it. Sanitise untrusted input server-side as well.

**Trusted Types.** The editor's preview is the one place the script turns a string into markup, and it does so through a Trusted Types policy named `sedna-ui-markdown` whose `createHTML` is `sednaUi.md.render`; the name is `sednaUi.md.policyName` and a contract: it changes only in a major version. The policy is created the first time a preview is drawn, so a page without an editor never creates it, and the script creates no other. It matters where Trusted Types are checked: a page served without Blazor that enforces `require-trusted-types-for 'script'` lists the name in `trusted-types` and the editor works, and a Blazor Web App page, which cannot enforce them because `blazor.web.js` assigns `innerHTML` with strings, can run the policy in report-only mode and see that the library reports no sink. The rich-text editor's and the graph's engines are not covered by the policy.

## Icons

[Remix Icon](https://remixicon.com) 4.9.1 is bundled at `_content/Sedna.UI/lib/remixicon/`. It is the
only icon set; the library styles `i` elements (`.btn i`, `.nav-link i`) and the icon classes come from
this font.

The stylesheet is upstream's with three changes, each stated in its header and made by
`build/vendor-remixicon.sh`: `woff2` only in `src`, `font-display: block`, and an empty alternative
text on every glyph's `content`, which keeps the private-use character out of an accessible name.
`build/vendor-remixicon.sh --check` vendors the pinned version into a temporary folder and fails when the
committed files differ.

Only `woff2` is shipped. Upstream also carries eot, woff, ttf and svg for IE and iOS 4, which no browser
running Blazor Server needs.

The icons remain under the Remix Icon License v1.0, not Apache-2.0. See
[THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## State illustrations

`SednaStateArt`, placed once at the top of `<body>`, writes the drawings into the page as `<symbol>`s,
one per state: `nothing-yet`, `no-results`, `filtered-out`, `no-access`, `failed`, `waiting`,
`not-found`, `server-error`, `session-expired`, `maintenance`, `all-done`, `first-run`, `offline`. A
page references one by id:

```html
<svg class="state-art state-art--lg" aria-hidden="true">
    <use href="#sedna-state-no-access" />
</svg>
```

The sprite is embedded in the assembly and is not a static web asset, because WebKit renders an external
`<use href="file.svg#id">` as a document of its own: no inherited `color`, no custom properties, so every
drawing would be black on iOS. A same-document reference inherits both in every engine, needs no second
request and is in the first server-rendered paint.

The sprite carries no style: every part is one of the `.sedna-art-*` classes in `42-state-art.css`
(line, soft, dash, accent, accent-fill, tint, knockout), which is what lets an app add a `<symbol>` of
its own in a hidden `<svg class="sedna-sprite">` and get the same sizing, colour and motion. The accent
is `--state-accent`, re-pointed by `.empty-state--failed` and by `.state-art--go/--warn/--danger/--info`.
Some drawings have a moving part, a `.sedna-art-bob/-sweep/-nudge/-blink/-tick/-twinkle` class whose
`animation-play-state` reads `--state-motion`: `paused` at `:root`, `running` from `.state-art--live`
and `.empty-state--pending`; `prefers-reduced-motion` removes the animations outright. Every
animation's first frame is the resting pose.

Three sizes — `--sm` 56px, the bare class 96px, `--lg` 152px. There is no smaller step: below 56px the
3-unit stroke fills in.

This is not a second icon set. An icon set is a vocabulary a page draws from; this is a fixed drawing
per fixed state, and adding one an app chooses between is what the rule in `CLAUDE.md` bans.

The file writes no colour. Line work is `currentColor`, which `.state-art` points at `--muted`; the one
accent per drawing is `var(--state-accent)`, which the containing block re-points — `.empty-state--failed`
moves it into the danger ramp. Inherited custom properties cross into a `<use>` shadow tree, which is
what lets one file follow four themes.

`.state-icon` puts a Remix Icon glyph in the drawing's place, for an empty state where the thing that is
missing has a glyph of its own:

```html
<i class="ri-file-list-3-line state-icon"></i>
```

The same three steps, as font sizes — `--sm` at `--text-10`, the bare class at `--text-11`, `--lg` at
1.6 × `--text-11`. It is `--border-strong`, and `.empty-state--failed` turns it to `--danger-fg`.

`StateSpriteTests` guards it: well-formed XML, no `--` in a comment (which breaks the whole file, not one
drawing), no literal colour, one shared `viewBox`, and the id list in `42-state-art.css` matching the
symbols.

## Mochi

`SednaMochi`, placed once at the top of `<body>` in an app that shows Mochi, writes one `<symbol>` into
the page: the agent's character, rigged. A page draws it with a same-document `<use>`:

```html
<span class="mochi" data-action="wave" data-mood="happy" role="img" aria-label="Ops agent, waving">
    <svg viewBox="0 0 160 160" aria-hidden="true"><use href="#sedna-mochi" /></svg>
</span>
```

It is delivered as the state illustrations are and for the same reasons — in the page, because an
external `<use>` inherits nothing in WebKit, and embedded in the assembly rather than a static web
asset. It is one fixed character the library owns, not a set an app picks between, so it is not a
second icon set either.

**A rig, not a set of pictures.** The drawing has joints — arms that turn at the shoulder and reach,
legs that bend at the knee or step at the hip, a body that leans, a face of separate parts — and every
joint is a group the stylesheet moves through a custom property. `data-action`, `data-mood`,
`data-tone` and `data-perch` on the host set those properties, they inherit into the `<use>` tree, and
each part reads its own, so a change eases the joints into the new pose instead of swapping a drawing.
A class rule reaches a cloned part as it reaches the original; an ancestor selector cannot, which is
why every rule on a sprite part names that part's own class.

**Arms keep to a side.** An arm's angle eases the short way round, so each arm has a range its angles
stay in — left 90°–280°, right −100°–90°, the front hands their own — and an eased change never swings
through the body. `MochiRigTests` reads every angle the stylesheet sets and holds it to its range.

**Perches.** Mochi and the element it perches on share a `.mochi-host`. Each perch puts one fixed line
of the 160-unit drawing on one edge — the seat on the top edge (`sit`), the peeking edge on it (`peek`,
`look`), the feet on the bottom edge (`stand`), the grip under it (`hang`), the side edge (`side`) —
so placing is a fraction of `--size` and meets the edge exactly at every size. What is behind the
element is clipped with an `inset()` on the drawing's own view box, the same line the perch places.
A host is any element. `.mochi-host--inline` shrinks one to a button and centres Mochi on it; a
divider's host takes the divider's margin, so its edges are the line, and on `.divider-labelled` the
perches that meet a line meet the one through the label's middle.
`point` stands beside the element the app names with `position-anchor`, its fingertip on that element's
edge — CSS anchor positioning, no script.

**Colour.** The sprite writes no colour and no style. Mochi's own colours are tier 2 tokens holding
literals rather than palette steps: a theme replaces the palette, and Mochi is not the brand — it stays
pink in Forest.

**Motion.** Pose changes ride `--motion-slow`, and the face and the legs cross-fade on
`--motion-fast` — a slow cross-fade shows two faces at once.

**Holding still.** `.mochi--still` keeps a Mochi on the page without moving. It sets `--loops`, which
every looping part reads as its iteration count, to `0`, so each part rests on its pose and every prop
shows whole; pose, face and prop changes are transitions and still ease in. It is a property of its own
rather than `--play`, the one `46-mochi.js` holds while a Mochi is out of view, so coming back into view
cannot start a still Mochi moving. An app never sets `--play` or `--loops` itself.

**What a frame costs.** Every loop repaints the clay drawing, so a loop runs only while it shows:
every loop's name is a custom property that only a `.mochi` sets, which keeps the sprite's own copy —
in every page, seen by nobody — and every hidden prop still. At rest a Mochi runs two loops, a blink
and a breath, and the breath is sampled a few times a second rather than eased every frame, because it
moves the drawing by under two percent. Out of view, `46-mochi.js` holds them all and the drawing is not rendered, because a page pays every frame for every clay part of every drawing it holds, seen or not. `MochiTests` counts
the loops in each case. The loops are the drawing's own, with
their durations in longhands, as the state illustrations' are. Every loop and every eased change has a
counterpart in the reduced-motion block: Mochi still changes pose, face and props, at once, and nothing
loops. In a right-to-left page the drawing turns to face the inline end, in `70-rtl.css`.

`MochiSpriteTests` guards the file as `StateSpriteTests` guards the illustrations — well-formed XML,
no `--` in a comment, no colour, no style — and holds its parts and the rules in `68-mochi.css` to each
other in both directions. `MochiRigTests` holds the documented vocabulary, the arm ranges and the perch
lines. `MochiTests` measures each perch against a real card, a divider and a button in the browser, reads a pose change and a
mood change mid-transition, holds a still Mochi still in and out of view, and walks every combination of perch, action and mood under reduced motion
against the rig's invariants: one face, one mouth, hands on the edge they hold, nothing in front of a
card that should be behind it.

## The MCP server

`/mcp` on the catalogue application: Streamable HTTP, stateless, **public, unauthenticated and
read-only**. The tools below, and the resources `sednaui://stylesheet`, `sednaui://tokens`,
`sednaui://version` and `sednaui://docs/{name}`. There must never be a tool that writes: a client
honouring the read-only hint calls these without prompting.

| Tool | Returns |
| --- | --- |
| `search` | References only, never markup, across the design guide's goals, pages, examples, classes and tokens, and the icons when asked for. A query that is, or says, what the user should be able to do ranks its goal first. The words nobody writes in the catalogue — other libraries' names, German, and the subjects the library has no part for — are in `Data/search-words.txt`; `SearchQueryTests` holds the ranking to `Mcp/search-queries.txt`. A name an older release had comes back under `renamed`, with the hits for what replaced it. |
| `get_example` | The bytes the site renders for an example, valid in a `.razor` page and an `.html` file alike. |
| `describe_class` | What the shipped stylesheet declares for a class, the page that is about it (`ClassPages`), its layer, its parts, its family and variants, the attribute selectors and pseudo-classes written on it (`states`, from `build/class-states.sh`), and the examples using it. A class a release renamed comes back under `renamed`, with the classes that replace it. |
| `get_page` | Every example on one catalogue page and its design-guide entry, or the list of pages. |
| `get_guide` | The design guide in `docs/design-guide/`: a goal's primary page, its parts, how they combine and what to avoid; a page's entry — use it for, combine with, not for, its goals; the list of principles, or one section; or the list of goals. |
| `get_tokens` | The tokens of `:root` and the names of the other blocks, or with a filter every block that sets a token of that name. The whole export is `sednaui://tokens`. |
| `get_integration_guide` | This repository's own documentation, verbatim, one section per question and one per surface, and `upgrade`, every class each release renamed, from `docs/renames/`. A document longer than an answer comes in parts by its headings. |
| `check_markup` | For markup an agent wrote: every class, icon and token the library does not have, with the nearest; every class, token, attribute, id or member a release renamed or removed, judged against the installed version; a class completed at run time that may be old; every class newer than it; and what no example does — a variant without its base, a part outside its block, a class on the wrong element, a control without a name, an element left open, an id written twice. Those rules are derived from the examples on the first call, never listed, so a new component brings its own; `CheckMarkupTests` holds every example to them. |
| `get_changes` | What an upgrade asks of an app: the releases between the two, those with a breaking change marked; every name renamed or removed, with what to write now, from `docs/renames/`; how many classes, tokens and C# members were added, and which of them the app already uses. `build/class-history.sh` records the releases and what each added and removed. |
| `describe_api` | A C# type or member's signatures, XML documentation, release and the examples using it, read by reflection and from the documentation file the library's build writes; a `sednaUi` member's row of the table under **JavaScript** above. |

Nothing in the index is hand-listed. Examples come from the same embedded resources the pages render,
classes from the stylesheet the app serves, docs from `docs/`, and the guide from `docs/design-guide/`,
which the site's own design guide page and every page's guide panel render too.

### No output schema

A tool's payload is the JSON text of its response, read from `content[0].text`. **No tool declares an
`outputSchema`**, and a test fails on any schema a tool publishes that uses a boolean subschema.

The tools return anonymous objects, which the SDK describes only with the placeholder
`{"type":"object","properties":{"result":true}}`. That is legal JSON Schema, and the Zod validator in the MCP
TypeScript SDK rejects it: a client that validates the list drops every tool, while the server stays connected
and nothing reports an error.

### The version envelope

Every response carries `meta`: the branch, the latest release, and — when the caller passed one — its
`installedVersion` and a `warning` naming everything that version does not have. The commit and the
build time are in `sednaui://version`. Every class, token and example also carries `since`, which is `build/class-history.sh` data and
never a hand-kept list. `since` is the literal `"unreleased"` rather than a missing key, so
"in no release yet" cannot be read as "not reported".

Two copies of that data answer at runtime. The embedded one is generated when the image is built, so
a tag made after the last deploy still reads `null` there for everything the release shipped. The latest release's own copy — `release.yml` computes it at the tag and attaches it to the
GitHub release — is fetched at startup and every five minutes (`ReleasedHistory`) and asked only where the embedded
copy says `null`. It can therefore move an entry from "unreleased" to the release that shipped it and
nothing else; an entry merged after the tag is absent from it and stays unreleased, and a fetch that
fails leaves the embedded copy in charge. `ReleasedHistory:Url` empty turns the fetch off, which the
tests do.

An example's `since` is the newest release among everything its content needs: the CSS classes it is
about, and the public C# members it writes. A live example applies every class it is about; a code-only
snippet also names classes in prose, so those count too when the stylesheet declares them — a JS snippet
whose API is what puts the class on the page would otherwise be dated by the buttons in its markup.

An example with neither — a configuration snippet, a JavaScript one touching no class — falls back to
the release it has looked *exactly* like since, which `class-history.sh` derives by comparing each tag's
copy of the file byte for byte. It is deliberately not "when the file first appeared": an example
rewritten to demonstrate a new API keeps the path it has always had.

It is not `latestRelease` either: that would tell an agent on the previous version that a snippet it can use
is too new for it.

The C# history has two implementations on purpose. `build/api-inventory.sh` parses source, because
reflecting over an old tag's surface would mean building that tag once per CI run for ever; the
catalogue reflects over the assembly it actually references, which is exact but only for HEAD. Neither
alone is trustworthy, so `McpApiHistoryTests` holds the two against each other. There is still no
version history for the *script's* own surface; a JavaScript snippet is dated by its classes and its
file, and that is the gap.

The commit is baked at image build time from `-p:SourceRevisionId`, and falls back to `SOURCE_COMMIT`
or `RAILWAY_GIT_COMMIT_SHA` in the environment. Never a runtime `git` call — `.git` is excluded from the
Docker context. Both build arguments are declared in the Dockerfile, because a builder only passes a
variable it already holds to an `ARG` the Dockerfile names. An empty value counts as absent at every
step: a Railway variable set to `${{RAILWAY_GIT_COMMIT_SHA}}` renders empty where the platform has no
git variable to resolve, and an empty commit reads as a field nobody populated rather than one that
could not be. `"unknown"` is what it says when there is genuinely nothing to report.

### Errors name the limit or the values

**Every rejection is an `McpException`**, whose message the SDK propagates to the caller. Any other
exception type arrives as the bare `An error occurred invoking 'x'.`, which tells a model nothing and
leaves it retrying the same call. So a rejection states the limit it broke, lists the values the
argument accepts or names the nearest ones: an unknown `kind`, an unknown guide section, an unknown doc name, too many ids, and an
`installedVersion` that is not a version are errors rather than empty results.

An `installedVersion` this cannot parse is rejected rather than ignored, because it would otherwise
compare as `0.0.0` and produce a confident warning built from nonsense.

### Rate limiting

On `/mcp` alone: counting Blazor's SignalR upgrades and every static asset too would let one person
browsing the site trip a limit sized for MCP calls.

A **concurrency limiter** is the actual control — one partition for every caller, so there is nothing to
spoof your way around. It is ASP.NET Core's global limiter, which hands a limit only to an endpoint
carrying the MCP policy and none to any other. Not a second policy on the endpoint: an endpoint
carries one, and a second `RequireRateLimiting` replaces the first. One caller holds at most a share of
the places, so calls it keeps open leave room for the others. The per-caller **token bucket** is fairness only: behind a proxy whose address range we do not
control, per-IP limiting is not a security measure. A bucket rather than a fixed window because agent
traffic is bursty, and a fixed window punishes exactly that. Kestrel's request-body limit closes the
"POST a gigabyte at it" hole, and the stateless transport means a flood of `initialize` calls cannot
grow the heap.

## Decisions with a measurement behind them

Recorded so they are not re-opened from intuition.

**A large surface is loaded on demand, not with the script.** The graph's engine alone is larger than
`Sedna.UI.js`, and most pages show no graph. The main script and the stylesheet hold only the front door; a page
that shows a graph fetches its script and the engine once, and each plugin when a graph first uses it. The editor,
the chart, the QR code, the signature pad, the picture crop, the barcode, the JSON viewer, the Gantt chart and the orb are loaded in the same way.

**Comments stripped, nothing else.** The served stylesheet and scripts are the bundles with their
comments taken out by `build/strip-comments.py`, and nothing renamed, reordered or collapsed, so
DevTools still shows readable rules and code. The commented bundles ship in the package under
`readable/` and are never static web assets. Compressed, the comments are the larger part of a bundle. Both bundlers write both copies, `--check` compares both,
and `GeneratedArtefactTests` holds the served copy to the readable one.

**`MapStaticAssets`, not `UseStaticFiles`.** The publish writes a `.br` and a `.gz` beside every
compressible asset, and only `MapStaticAssets` sends them. The stylesheet's brotli copy is about a ninth of the
file, and smaller than what a proxy makes of it on the fly. It also sets a freshness lifetime, where
`UseStaticFiles` sends only an ETag.

An asset has two addresses. The fingerprinted one, through `@Assets["…"]`, is cached for a year because a deploy
changes the address. The plain one serves the same bytes; the catalogue sends it with
`Cache-Control: public, max-age=60, must-revalidate`, because a deploy changes what is behind it, and the ETag
answers the rest with a bodyless 304 (`Http/SiteHeaders.cs`). The catalogue references the library as a project and
links the fingerprinted addresses. For a file of a **package** the framework writes no compressed copy under that
address, so an app links the library's files by their plain ones, as
[getting started](getting-started.md#host-page) says.
`StaticAssetDeliveryTests` pins `MapStaticAssets` at the source, because the compressed variants exist
only after a publish and an in-process test would assert nothing.

**No `PublishReadyToRun`.** Measured on the catalogue, it does not shorten the cold start and makes the image about
half as large again: almost all of the start is framework code, which the shared runtime ships precompiled. The
cold start is paid once per deploy by the health check, not by a reader, because `overlapSeconds` keeps the previous
container serving until `/health` answers.

**No pixel baselines for visual regression.** Baselines rendered on one system do not match the CI runner: font
rasterisation and scrollbar metrics differ, so the suite either fails constantly or gets a tolerance wide enough
to miss real changes. The usual regression here is in the cascade: a class loses a property to a more specific rule
and silently does nothing. `getComputedStyle` finds those, so the browser tests assert computed values, and measure
painted pixels only where nothing else shows the fault.

**CSS anchor positioning, deliberately.** The floor is current Chromium and current Safari on iOS, so
`anchor-name`, `anchor-scope`, `position-area` and `align-self: anchor-center` are all available, and
`.popover`, `.menu`, `.form-combo-panel` and a `.form-select`'s own
`::picker(select)` depend on them.

**A scroll container clips both axes** — there is no combination of `overflow` values that scrolls
vertically and lets a child out sideways — so a panel inside one is either clipped or the container cannot
scroll. `position: fixed` takes the viewport as its containing block and escapes the clip; anchor
positioning is then what tells it where to go without measuring anything in JavaScript.

`.menu` needs it for the same reason ([Z-order](#z-order)). `.menu-anchor` still
carries `position: relative`, which is what the panel's own `--start` variant and the fallback rung
resolve against. Use anchor positioning where the alternative is a measurement, not as a default.

**A `::picker(select)` needs `position-try-fallbacks: none`.** The panel is anchored by the UA to its
own select, and the UA also declares a fallback list whose first entry is *above* it — which is why a
select past the middle of the viewport opened upwards over itself with the space below it empty.
Declaring `position-area` does not remove that list; only `none` does. `flip-block`, which is what
`.menu` and `.popover` use, is not a substitute: on a picker it flips unconditionally, measured with
314px free below a panel 80px tall at every `max-height` from 100px through `none`. Nothing is clipped
without a fallback, because the UA's `max-height: stretch` caps the panel to the room below and it
scrolls inside itself.

**It does not survive a scroll.** Chromium computes an anchored `position: fixed` panel's offset when
the panel becomes visible and does not recompute it while the anchor scrolls: the panel stays pinned to
the viewport, the trigger travels out from under it, and the gap grows by exactly the scroll distance.
Measured on `/menu` — 4px under the trigger at rest, 154px after a 150px scroll, and −146px after
scrolling back, with the panel's own viewport `top` never changing. Hiding and re-showing it puts it
right, which is what identifies the cause as a snapshot at reveal rather than a positioning error.

So `22-anchored.js` closes an open `.menu` or `.popover` when a scroll moves its trigger. A dropdown
whose trigger has scrolled away is stale rather than misplaced, and closing it is what a platform menu
does — which is why this is the fix rather than repositioning in JavaScript. The handler measures
nothing and writes no coordinate; it reads `[data-menu-toggle][aria-expanded="true"]` and
`.popover:popover-open`, ignores a scroll that came from inside the panel, and ignores one that did not
move the trigger at all. It listens in the **capture** phase, because `scroll` does not bubble and the
frame's own `.page` is a scroll container.

`AnchoredPanelTests` pins the menu and popover behaviour, including the two cases
that must NOT close.

**Scroll-driven animations are declared without a feature query**, because both engines ship
`animation-timeline`. `ReducedMotionTests` reads their rules like any others, so each still needs its
off switch.

## Out of scope

- App-specific business UI — approval panels, SLA badges, tour overlays, page-specific grids.
- MudBlazor, Syncfusion, Radzen, Tailwind.
- Wrapping tables, forms or page content in components.
- Library-drawn UI beyond the tier 3 surfaces in [surfaces.md](surfaces.md). A confirmation is an
  app-owned modal.
- A second graph or chart engine, and vendored code under a copyleft licence.
- Loading anything from a remote URL at runtime. Everything the package needs, including the icon font,
  ships inside it.
