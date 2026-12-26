# Rules for an app that uses Sedna.UI

Two parts. The short block goes into the app's `CLAUDE.md`, which an agent reads in every session. Everything
below the line is the skill the package carries: an agent loads it when it works on UI, and
`get_integration_guide` answers with it under `rules`.

Replace `<VERSION>` with the pinned package version and `<APP-PREFIX>` with a short CSS prefix of the app, such as
`myapp`.

```markdown
## UI: Sedna.UI

All shared UI comes from the NuGet package `Sedna.UI`, version `<VERSION>`. This app's own CSS prefix is `<APP-PREFIX>`.
MCP server: `{ "type": "http", "url": "https://www.sedna-ui.com/mcp" }`; pass `installedVersion: "<VERSION>"` to its tools.

- Copy markup from the server (`search`, then `get_example`). Never write a class name from memory: an unknown
  one does nothing, silently. Pass finished markup to `check_markup`.
- UI is CSS classes on plain HTML. No wrapper components, and no second UI, CSS, icon, chart, graph or editor library.
- Never write a CSS rule for a library class. Use a token, then a variant the library ships, then a class
  `.<APP-PREFIX>-…` on the element.
- `wwwroot/css/brand.css` is the only file that sets library tokens, and it sets only tokens the library declares.
- Dialogs are `<dialog>` elements opened through `ISednaUi` or `ISednaOverlays`.
- Before any UI work, load the skill `sedna-ui`, or call `get_integration_guide` with `section: "rules"`.
```

The skill is `tooling/skills/sedna-ui/` in the package: copy the folder to `.claude/skills/sedna-ui/` in the app, and
again after each upgrade. An agent without skills reads the rules from the server.

---

## Shared UI — Sedna.UI

This app uses `Sedna.UI` version `<VERSION>` for all shared UI. The catalogue is <https://www.sedna-ui.com/>, and its MCP
server is `{ "type": "http", "url": "https://www.sedna-ui.com/mcp" }`.

### Ask the server, in this order

| When | Tool |
|---|---|
| You know what the app's user has to do | `search` in plain words ("let the user upload a file"). A hit of kind `goal` names the page to start from. |
| You compose a page | `get_guide` with that goal's id, with a page's route, or with `"principles"` for spacing, colour, density and words. |
| You write markup | `get_example` for the exact markup, `get_page` for the list of a page's examples. |
| You choose between variants, or a class surprises you | `describe_class` |
| You call C# or `sednaUi` | `describe_api` for the signature and the examples. |
| You need a colour, a size or a gap | `get_tokens` |
| **You finished a page** | `check_markup` with the whole markup, and fix what it lists. |
| You upgrade the package | `get_changes` with the version you come from. |
| You need a manual | `get_integration_guide`: `host-page`, `branding`, `accessibility`, `charts`, `graph`, `editor`, `qr`, `barcode`, `json-view`, `gantt`, `signature`, `crop`, `orb`, `javascript`, `upgrade`. |

- **Pass `installedVersion: "<VERSION>"`.** The site can be ahead of the pinned version. Do not copy anything whose `since`
  is newer, or `"unreleased"`.
- **Do not write shared UI from memory, and do not invent a class.** A class the stylesheet does not have does nothing,
  with no error.

### Markup

- **Content and frame are CSS classes.** Tables, forms, cards, the sidebar, the header: plain HTML in the `.razor` file.
  Do not wrap them in components, and do not add MudBlazor, Syncfusion, Radzen, Bootstrap or Tailwind.
- **In a row, a label beside anything else is a `<span>` with no class**: `<i class="ri-check-line"></i> <span>Approve</span>`.
  The library centres a word on its capitals, and only an element can be centred. A label alone in a button needs none.
  To size or colour a label, put `.text-sm` or `.text-muted` on the row. Rows of your own are `.sedna-row`.
- **A control that shows only an icon has an `aria-label`.** The icon adds no name.
- **State is an attribute, and the stylesheet paints it**: `aria-current` for the current link, `aria-selected` for a tab,
  `aria-pressed` for a toggle, `aria-invalid` for a field, `data-state` for an outcome. There is no `.active`.
- **Hide with the `hidden` attribute**, whatever class the element has.
- **Icons are `ri-*` classes on an `<i>`**, from the bundled Remix Icon. No second set and no CDN.
- **Page sections need no margins.** Children of `.page` are spaced by `--page-gap`. Inside a card, use `.sedna-col` with a
  gap step, and `.card-section` for a part of the body, not a second `.card-body`.
- **A nested card needs nothing.** A surface of your own reads `--surface-app`, `--surface-chrome` or `--surface-content`.
- **On a viewport edge** (an action bar, a cookie banner) put `.sedna-safe-bottom`, `.sedna-safe-top` or
  `.sedna-safe-inline` on the element that has the background. Do not write `env()`: it is not mirrored for `dir="rtl"`.

### This app's own CSS

What only this app needs is reached in this order:

1. **A token on the element or in `brand.css`**: `style="--modal-width: 75rem"`. A number you want to change is usually
   a token, and `describe_class` lists the ones a class reads.
2. **A variant the library ships**, such as `--flush` for a panel inside a card.
3. **A class of this app's own**, `.<APP-PREFIX>-…`, on the element. It may set any property.

- **Never write a rule for a class the library owns.** This app's CSS is outside the cascade layers, so it always wins:
  the look forks from the library and no upgrade reports it. Delete copied library rules.
- **Never style a bare element** (`a`, `button`, `table`). `a { color: inherit }` beats the text colour of a solid button.
  Write `.<APP-PREFIX>-footer a`. When a library control looks wrong, look for such a rule first.
- **Never use `!important` against the library.** Layers invert it.
- **Units:** `rem` for text sizes, widths that hold text, minimum heights and breakpoints; pixels for borders, corners,
  shadows and spacing. No `px` font size, and no fixed `height` on something that holds text.
- **With Stylelint**, extend the package's `tooling/stylelint/sedna-ui.stylelintrc.json`, which reports all of this.

### `brand.css`

- **Only `wwwroot/css/brand.css` holds `:root { --… }`**, and only for tokens the library declares. Normally these are the
  main colours: `--brand`, `--accent`, `--info`, `--go`, `--warn`, `--danger`, `--secret`, `--base`. Every shade, tint, text
  colour and ring follows them.
- **To change the background, set `--base`** (`Base` in a registered theme). Do not override `--bg`, which moves one surface.
- **A role set by hand** (`--brand-text`, `--go-fg`, most colour roles) differs by variant. Write it only inside the two
  wrapped blocks of the `branding` guide: they keep high contrast and forced colours readable, and reach a subtree with a
  variant of its own. A radius, a width or a font is plain at `:root`.
- **Never declare a new `--` name without this app's prefix.** A later version may use the name. Write
  `--<APP-PREFIX>-…`, in another stylesheet.
- **A band that stays dark or light** is `data-variant="dark"` or `"light"` on its element.

### Dialogs

Choose by where the dialog's markup lives:

- **A few lines of a page** (a confirmation, one field): `<dialog class="modal" id="…">` in that page, awaited with
  `ISednaUi.ShowModalAsync(id)`. The same call opens a `.drawer` or a `.sheet`. It returns the `value` of the pressed button
  in a `<form method="dialog">`, and `null` for Escape or the backdrop. Do not put `@onsubmit` on that form.
- **A `.razor` file of its own**: `ISednaOverlays.ShowAsync<TComponent, TResult>`, with one `<SednaOverlayHost />` in an
  interactive layout. The component takes `[CascadingParameter] SednaOverlay Overlay`, puts `id="@Overlay.Id"` on its
  `<dialog>`, and closes with `Overlay.CloseAsync(result)` or `CancelAsync()`. Do not render it inline and open it by `@ref`.

Never a `<div>` behind an `@if`: it has no focus trap, no Escape and no inert page behind it.

- **A stray click must not lose work**: `closedby="closerequest"` on the dialog. To ask first, `data-close-guard` with
  `@oncancel="Dismiss"`; do not write `@oncancel:preventDefault`, which throws.
- **A form with unsaved work** has `data-close-guard` and `data-dirty="@_dirty"`, and a `<NavigationLock>` for links inside
  the app. Copy it from [Saving a form](https://www.sedna-ui.com/form-saving).
- **A session that ends** warns two minutes before, in a `role="alertdialog"` with a `<time data-countdown>`.

### Tables, search and state in C#

- **Filters**: a `.toolbar` above the table by default, a `.tr-filter` row to filter by column, a `.th-filter` popover where
  there is no room. Mark a set filter with `.col-filtered`, repeat it as a removable `.chip.chip--brand`, and show how many
  rows are left.
- **Never set a `width` on a table or its cells.** Resizable columns are `.table--fixed` with `--col-width` on each heading.
- **Helpers compute the state, the markup stays yours**: `SednaSort` (`aria-sort`), `SednaPager.Window` (page numbers),
  `SednaTabs` with `data-tabs="managed"` (tabs selected in C#), `SednaPanels.Arrange` (a dashboard the reader arranges),
  `ActiveLink` (the current link).
- **Header search and command palette** supply ranking and keyboard; the results panel and the `<dialog class="palette">` are
  markup in your layout. For results from a database set `data-search-source="server"` or `data-palette-source="server"`,
  and render the rows yourself. Write no key handler.
- **A toast** says that something happened. What the reader needs or must act on goes inline or into an `.alert`. For
  work that ends later, keep the `SednaToast` and `ReplaceAsync` it. In an app that is not in English, set
  `SednaUiOptions.ToastDismissLabel`.

### Charts, graphs, editors, codes and workflows

The library has each of these. **Do not add a package for one, and do not import anything under
`_content/Sedna.UI/lib/`.** Copy the example, then read the manual.

- **A chart** is a `[data-chart]` element around this app's own table (`charts`).
- **A graph of records and links** is `[data-graph]` (`graph`). From C#, `ISednaGraphs`; a large one loads from `data-graph-src`.
  A link the reader draws and a button on a link are events: change your data and render.
- **A rich-text editor** is `[data-editor]` around a `textarea[data-editor-value]`, bound with `@bind` (`editor`). Sanitise the
  value on the server.
- **A QR code** is `[data-qr]` (`qr`), **a barcode** `[data-barcode]` (`barcode`), **a signature** `[data-signature]` (`signature`), **the mark of an agent at work**
  `[data-orb]` (`orb`).
- **The part of a picture to keep** is `[data-crop]` (`crop`). Its field holds the area in the picture's own pixels; your
  server cuts the picture.
- **A JSON document** is a `<pre>` inside `[data-json-view]` (`json-view`), in a `.code-block` for its head and copy button.
- **A Gantt chart** is a table inside `[data-gantt]` (`gantt`), a `tr[data-gantt-task]` for each task. The app saves what `sedna-gantt-change` and `sedna-gantt-link` say and renders the rows.
- **A run through steps** is `ol.workflow`. `data-state` goes on each step, not on a wire, and the state is also said in words.
  See [Workflow](https://www.sedna-ui.com/workflow).
- **Colour a record or a series by tone** (`data-tone`, `.series-*`), never by a hex value.
- **The toolbar, the legend, the tooltip and the panel around one are this app's markup.**

### Words

Buttons are verbs, and saving is **Save**. An empty state says what to do. An error says what went wrong and how to fix
it. State is never colour alone. Sentence case, digits, no "please", and dates that cannot be read two ways. The table is
[Writing the words](https://www.sedna-ui.com/concepts#words).

### Tests

`SednaContract.Classes` and `SednaContract.Tokens` hold every name the installed package declares, so a test can hold this
app's markup to them:

```csharp
Assert.True(SednaContract.Classes.ContainsKey("card-head"), ".card-head is not a Sedna.UI class.");
```

### A change to the library

This app cannot release `Sedna.UI`. Use step 3 above now, and open an issue at
<https://github.com/dennisrahmen/Sedna.UI> that says what value or variant is missing and where it is needed.

### Upgrading

The version is pinned. A minor release of a version before 1.0 may break an app.

1. Call `get_changes` with `from: "<VERSION>"`, and read the breaking changes first. The notes of each release are at
   <https://github.com/dennisrahmen/Sedna.UI/releases>.
2. Search this app's stylesheets for each class the new version adds. Rename your own where the names meet.
3. Raise the version and restore. Run
   `python3 -I ~/.nuget/packages/sedna.ui/<new version>/tooling/rename-classes.py --from <VERSION> --dry-run .`, then without
   `--dry-run`. It lists the places it leaves to you.
4. Build, and work through `SEDNAUI001` (renamed), `SEDNAUI002` (removed) and `SEDNAUI003` (a place to look at). Do not
   silence one to finish.
5. Pass each page to `check_markup`, and look at the pages in light, dark, high contrast and forced colours.
6. Copy the skill and the Stylelint config from the new package, and change the version in this app's `CLAUDE.md`.
