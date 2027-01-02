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
`.layout--bottombar` shows it below 35rem while hiding the sidebar there. It sits at the local `3`, over the page's own positioned rows, so the
shadow it draws falls on them.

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
| `EventHandlers`, `SednaDropEventArgs`, `SednaDragEventArgs`, `SednaRowSelectEventArgs`, `SednaRowEventArgs`, `SednaRowFindEventArgs`, `SednaTileColumnsEventArgs`, `SednaNameEventArgs`, `SednaDropzoneEventArgs`, `SednaGraphEventArgs`, `SednaGraphNodeEventArgs`, `SednaGraphContextEventArgs`, `SednaGraphConnectEventArgs`, `SednaGraphEdgeEventArgs`, `SednaEditorEventArgs`, `SednaEditorMediaEventArgs`, `SednaEditorMentionEventArgs`, `SednaEditorFileEventArgs`, `SednaMention`, `SednaMarkdownFileEventArgs`, `SednaFollowEventArgs`, `SednaResizeEventArgs`, `SednaTreeEventArgs`, `SednaTreeSelectEventArgs`, `SednaListboxEventArgs`, `SednaTransferEventArgs`, `SednaCountdownEventArgs`, `SednaSelectionEventArgs`, `SednaChartEventArgs`, `SednaPopoverEventArgs`, `SednaQrDownloadEventArgs`, `SednaQrErrorEventArgs` | Makes `@onsedna-drop`, `@onsedna-dragstart`, `@onsedna-dragend`, the `@onsedna-graph-*` and the `@onsedna-editor-*` events, `@onsedna-md-file`, `@onsedna-chart-select`, `@onsedna-follow`, `@onsedna-resize`, the `@onsedna-tree-*` events, `@onsedna-listbox-select`, `@onsedna-transfer`, `@onsedna-countdown-end`, `@onsedna-selection`, `@onsedna-popover-fill`, `@onsedna-qr-download` and `@onsedna-qr-error` bindable with their data, in every hosting model — a Blazor Web App, a standalone Server app and a standalone WebAssembly app. The Razor compiler finds an event only through a class named exactly `EventHandlers`, in a namespace the component imports |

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

The ring says where the keyboard is, so these rules in `06-base-elements.css` decide when it appears at all:

- `:focus:not(:focus-visible)` drops the outline for pointer focus and for focus restored on reload.
- `[tabindex="-1"]:not(a, area, button, input, select, textarea, summary, [contenteditable], [role])`
  drops it for `:focus-visible` too. `tabindex="-1"` takes an element out of the tab order, so nothing
  carrying it is reachable by Tab and nothing carrying it needs a ring to say where the keyboard is.
- A box with a role that is no control — an alert, a region, a tab panel — is treated the same, and so is a
  `<dialog>` or a popover that takes the focus itself, such as a drawer with `autofocus` on the `<dialog>`.
- `:root[data-input="pointer"]` drops it for whatever is focused after a press, until a key is pressed. Browsers
  count a focus that a script or a closing dialog moves after a tap as the keyboard's. The script writes the
  attribute (`00-pointer.js`); an app never does. A field that is typed into keeps its ring.

The rule for `tabindex="-1"` exists for `FocusOnNavigate`, the Blazor Web App template's own component: it puts
`tabindex="-1"` on the page's `<h1>` and focuses it after every route change, and Chromium's
`:focus-visible` heuristic reads that as keyboard focus, so the heading arrives wearing the UA outline.
Keep `FocusOnNavigate` — it is what announces a client-side navigation to a screen reader.

A **roving-tabindex** widget is the exception the exclusions carve out: a `.tab`, a menu item or a
listbox option sits at `tabindex="-1"` and *is* reached, by arrow key. Every one of those is a control,
so an interactive tag or a control's ARIA role keeps its ring.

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
| Keyboard focus | `:focus-visible`, as a ring — see [Focus rings](#focus-rings) | The browser. `:focus:not(:focus-visible)` and `<html data-input="pointer">` drop the ring for pointer focus |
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
  | `--topbar-height` | `2.75rem` (44px), or `--control-height` and `--space-2` where that is taller | `.topbar`, its `.topbar-btn` squares, and the sidebar's `.brand` and `.nav-area-title`, which line up with it |
  | `--topbar-item-gap` | `--space-6`, and `--space-2` on a phone | the margin on each side of a `.btn` in `.topbar`; set on `.topbar` |
  | `--bare-brand-max` | `none`, and `45vw` on a phone | the widest the app's name gets in the header of `.bare-layout` before it takes a second line; set on `.bare-brand` |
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

`data-touch="large"`, on `<html>` or on any element for what is inside it, puts every control at 44px on a
coarse pointer and changes nothing with a mouse. It remaps `--touch-target`, the three control heights,
`--row-height` and `--touch-row`, and no spacing, so it composes with every density. What is drawn smaller grows its
hit area to `--touch-target` (`69-touch.css`), and rows of text under each other, such as nav links, are as tall as
`--touch-row`. A control in a line of text keeps 24px, and a calendar's or a Gantt chart's bar the height of its lane.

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
| Topbar | 60 | `.topbar`, `.fab`, `.back-to-top`, a stuck `.page-head--collapse`, `.task-tray` |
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

**A banner under the topbar uses `3`**, so the shadow it draws for the header falls over the page's own positioned rows and a table's sticky header and stays under the header at 60. `.bottombar` uses `3` for the same reason. The shadow at the edge of a scrolling page, modal or
drawer is at `1`: over what scrolls, under what sticks at an edge.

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

`Sedna.UI.js` exposes the global `sednaUi`. Its members, with what each does and the attributes it reads, are in
[javascript.md](javascript.md).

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

`/mcp` on the catalogue application, public and read-only. Its tools, its contract and its limits are in
[mcp-server.md](mcp-server.md).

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
