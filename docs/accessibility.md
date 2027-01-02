# Accessibility

What the library guarantees, and what it cannot do for you.

The short version: **the CSS supplies appearance, the platform supplies behaviour, and the ARIA is
yours.** A class cannot know that three buttons are a tablist. Wherever the markup has to carry
something, it is listed below and repeated in the class's own comment.

## What the library guarantees

- **Nothing requires JavaScript.** Every class applies with scripting blocked or broken, including the
  whole frame. The collapsed rail keeps each link's name for a screen reader; its hints need the script.
  The user menu's state is C#. A surface the
  script draws — a graph, a chart, an editor, a QR code — stands on markup the app writes, which shows when
  scripting is off; [surfaces](surfaces.md) has each one's reference.
- **No colour-only signals.** Every state that matters carries a second channel — a leading rule, a
  filled-versus-outlined marker, an arrow, an icon. Deltas are the clearest case: `--good` / `--bad`
  set the colour, and the arrow you put inside carries the direction.
- **The focus never falls off the page.** A dialog, a menu and a drawer give it back to what opened them.
  Around your own actions it is yours to keep: see
  [when an action takes its own button away](#when-an-action-takes-its-own-button-away).
- **F6 moves between the frame's regions.** F6 and Shift+F6 cycle focus through the landmarks, the
  topbar, sidebar and bottom bar and an open modeless drawer, skipping hidden ones; inside a modal
  dialog the key is left to the browser. The rules are in
  [architecture](architecture.md#moving-between-regions).
- **States are ARIA attributes, not classes.** The library styles `aria-pressed`, `aria-selected`,
  `aria-current`, `aria-expanded`, `aria-invalid`, `aria-busy` and the platform's pseudo-classes, so
  the look and what a screen reader hears cannot disagree. The full list is in
  [architecture](architecture.md#interaction-states).
- **The colour-blind palette is a token remap**, so it composes with either theme and changes no
  layout. A browser test asserts that flipping it moves no geometry.
- **The keyboard's focus is always visible.** Every interactive class has a `:focus-visible` ring. A
  focus that follows a press draws none until a key is pressed, except in a field that is typed into; a
  box that is no control draws none. The rules are in [architecture](architecture.md#focus-rings).
- **Forced colours works.** Every focus ring is an `outline`, which the mode paints.
  Selected and current states are restated as outlines there: they are
  backgrounds, and backgrounds are flattened away, and a selected item the keyboard stands on is rung
  like any other.
  - **A solid fill and its label stay a pair.** The mode keeps the system colour a label names and takes
    the fill for Canvas, so every rule that sets the label of a solid opts out
    (`forced-color-adjust: none`) and paints its tokens: the brand a Highlight with HighlightText on it,
    every other solid a CanvasText with Canvas on it (`--go-on-solid`, `--warn-on-solid`,
    `--danger-on-solid`, `--info-on-solid`). Over a picture the ink is `--on-media` on a Canvas scrim.
    A coloured top bar of your own needs no rule: the browser sets its words in the reader's CanvasText
    on Canvas.
  - **Every colour role is the reader's palette.** The mapping is complete: a test resolves every
    colour token under forced colours, in both variants, the colour-blind palette and high contrast, and
    fails on one that still ends at a colour of the library's. Data colours — a series, the colour
    picker's spectrum, an agent's hues — are the named exception.
  - **The main colours of your own `brand.css` are plain at `:root`** (`--brand`, `--accent`, …): forced
    colours never read them, and the high-contrast roles are worked out from them. **A colour role you set by
    hand goes inside the two `@media (forced-colors: none) and …` blocks**: outside them it is unlayered and
    replaces the reader's palette, or the library's measured high-contrast role. A radius or a font stays
    outside, so a Windows contrast theme does not change it.
  - **`ForcedColorsScanTests` measures every example** in a dark and a light forced palette, from
    screenshots: text that was legible and no longer is, and a mark that vanishes. `FocusRingScanTests`
    focuses every control and checks that something rings in forced colours and that no ring is cut by the
    strip, row or scroller it fills.
- **High contrast has three states.** `data-contrast="more"` is the palette, `data-contrast="off"` is the
  normal one whatever the system says, and with no attribute the system's `prefers-contrast: more` gives
  the same tokens: the stylesheet repeats the attribute's blocks under the media query, and a test holds the
  two equal. A theme's own roles stand aside in high contrast, so the measured pairs hold. A field's edge
  is the strongest edge there, and a word that changed inside a diff gets an edge of its own.
- **A link in running text is underlined.** The accent against body text is under 3:1 in the dark variant,
  so colour alone does not tell a link from its words. A link with no class is underlined; a link that is a
  control, a row, a tile or a tab names its family and keeps its frame.
- **The scrollbar is a token on every scroller.** `--scrollbar` (the thumb, 3:1 against the page, a card
  and a raised surface in every palette), `--scrollbar-track` and `--scrollbar-width` (`auto`, or `thin`
  for an app that wants it) are read by every element that scrolls. The standard properties are all it
  uses; the prefixed pseudo-elements are not styled.
- **A field's ring is the focus ring.** `--field-ring` is `--focus-ring` and is read by every field
  family, so a field's ring is as strong as a button's.
- **A chosen tile carries a tick**, a combo's match is underlined, and a chosen thing is never only a colour.
- **Reduced motion is honoured in one place.** `95-reduced-motion.css` switches off every animation and
  transition in the library, and `ReducedMotionTests` fails on any that has no off switch. Nothing there
  removes information: the spinner still reads as busy while static, and the indeterminate progress bar
  is filled rather than blanked.
- **RTL mirrors from `dir="rtl"`** with almost no rules, because every directional property is a
  logical one. A test fails on a physical one without a written justification.
- **`.visually-hidden` keeps text in the accessibility tree.** It is not `display: none` and not a
  zero-size box — both remove the element from the tree as well, which is the opposite of the point.
- **A key that confirms an input-method composition is not a command.** Every library handler of a
  key a text field can send (Enter, Escape, Tab, an arrow) returns while `ui._.composing(event)` is
  true: `isComposing`, or `keyCode` 229 where Safari reports the confirming Enter with `isComposing`
  already false. An app's own keydown handler on a field does the same.

## When an action takes its own button away

Delete removes the row with its button, Save hides the save bar, Next switches itself off on the last page.
The browser then has nothing focused: the next Tab starts at the top of the page, and a screen reader is
told nothing. The library cannot know where the reader should go on, so the app does one of these:

- **Move the focus before the button goes**, with `ElementReference.FocusAsync()`, to what shows the result:
  the heading of the form that was saved, the list the row was in. A heading or a panel needs `tabindex="-1"`
  for that. Prefer a heading to a text field, which opens the keyboard of a phone.
- **Switch the button off with `aria-disabled="true"`** and return early in its handler. It looks the same as
  `disabled`, stays focused, and is still announced. `disabled` drops the focus of the button that was pressed.
- **Keep one button for two states**, such as Send and Stop, and change its words. Two buttons in an `@if` are two
  elements, and the pressed one is removed.

An `EditForm` renders its whole content anew when its `EditContext` changes, so the element that takes the focus
after a save stands outside it. [Validation with EditForm](https://www.sedna-ui.com/form-validation#validation-with-editform)
and [Selecting rows to act on](https://www.sedna-ui.com/table#selecting-rows-to-act-on) show both.

## What your markup has to supply

| Class | You must add |
|---|---|
| `.tabs` / `.tab` / `.tab-panel` | `role="tablist"` / `role="tab"` + `aria-selected` + `aria-controls` / `role="tabpanel"`, **and arrow-key movement with a roving tabindex**. `data-tabs` does the keyboard part for you. |
| `.menu` | `aria-expanded` on the trigger. Nothing else — see below on why there is no `role="menu"`. |
| A field when rejected | `aria-invalid="true"` on the control — on the input inside an `.input-group` or a combo box, not on the frame; the styling keys off it, not off a class — and `aria-describedby` pointing at the `.form-error` |
| A field when unusual | `data-state="warn"` on the control, and `aria-describedby` pointing at the `.form-warning`. No ARIA attribute says "unusual", so the message is what a screen reader hears. |
| `.form-label--required` | `required` on the control. The `*` is decoration. |
| A validation summary (an `.alert` linking to the fields) | `tabindex="-1"`, and the app moves focus to it after a failed submit — or to the first rejected field. A live region that is rendered with the page, rather than changed, is not announced reliably; focus is |
| `.choice-hint` in a `.choice-text` | `aria-labelledby` on the control naming the label's own text (and `.choice-meta`), and `aria-describedby` naming the hint: inside a `<label>` the hint would otherwise be part of the control's name |
| A control that is not in a form of the page's own | `type="button"` on every `<button>` that is not meant to submit: pasted into a form, an untyped one submits it |
| `.form-actions--save-bar` | the reason in words in `.form-actions-status` with `role="status"` — the warning icon is decoration — and `data-dirty` taken off as soon as the work is saved, so the bar and the leave prompt go with it. While the form is clean the bar is clipped away and its status stays rendered with its content hidden, so the sentence appears inside a status region that already exists |
| A session timeout warning | `role="alertdialog"` with `aria-labelledby` and `aria-describedby` on the app's `<dialog class="modal">`, opened at least two minutes before the end (WCAG 2.2.1), a button that extends the session, and the countdown as a `<time data-countdown>` that is not a live region |
| `.segmented` | one `name` shared by every radio, and a group name via `<fieldset>` or `aria-labelledby` |
| `.form-range-value`, `.form-range-bubble` | `aria-live="off"` on the `output` and the number in a `data-range-value` element: the script copies the readout, unit included, into the range's `aria-valuetext`, and an `output` left live is read beside the slider's own value |
| `.cal-month`, `.cal-week`, `.cal-timeline`, `.cal-year`, `.cal-agenda` | `role="group"` and a name that says what it shows ("September 2026"): a view of events is a group of links and buttons, and its name is what tells two of them apart |
| `.datepicker` | `role="dialog"` and a name on the popover; the button that opens it named by the field's label and its value together (`aria-labelledby`), because a date alone does not say which date it is. The grid of days is one tab stop and the arrow keys move between days — the library does it |
| `.rating` | shown: `role="img"` and an `aria-label` that says the score in words. Taken: `role="radiogroup"` with a name, one `name` shared by every radio, and an `aria-label` on each radio that says its score |
| `.form-code` | a `span.form-code` around one `input.form-code-input`, which has a name (`<label>` or `aria-labelledby`), `autocomplete="one-time-code"`, `maxlength` equal to `--code-length`, and `pattern` and `required`; a rejected code is `aria-invalid` on that input |
| `.text-code` | the visible groups `aria-hidden="true"` and a `.visually-hidden` sibling that spells the digits one by one ("4 8 2 9 1 3") |
| `.input-reveal` | `aria-label="Show password"`, unchanged when pressed, and `aria-pressed="false"` to start; `aria-controls` naming the field |
| `.avatar` | the person's name in text, an `alt`, or a `.visually-hidden` span. Initials are not a name. |
| `.chip-dismiss` | `aria-label="Remove <the value>"`. `×` alone is announced as "times". |
| `.pagination` | `<nav aria-label="Pagination">`, `aria-current="page"`, and a real `href` per page |
| `.breadcrumb` | `<nav aria-label="Breadcrumb">` around an `<ol class="breadcrumb">` of `<li class="breadcrumb-item">`, a link in each but the last; `aria-current="page"` on the last item, which stays text. The separator carries empty alternative text, so it is not part of a link's name. A long trail never scrolls: the ancestors shrink with an ellipsis and the current page stays whole. |
| A `<ul>` or `<ol>` without markers (`.list`, `.timeline`, `.steps`, `.output`, `.file-list`, `.workflow` and the rest) | `role="list"` on the element: Safari with VoiceOver drops the list semantics of a list whose `list-style` is `none`, so "list, 5 items" and each item's place are never announced. A list that keeps its bullets or numbers needs none; one with a role of its own (`tree`, `menu`) keeps that |
| A scrolling block a keyboard reader has to reach (`.sedna-scroll`, `.carousel-track`) | `tabindex="0"`, `role="group"` and a name: an `aria-label` is allowed only on an element whose role takes a name, and a `<div>` has none |
| An `aria-label` or `aria-labelledby` on a `<div>`, `<span>` or `<p>` | a `role` that takes a name — `group` for a block of controls or a scroller, `img`, `dialog`. A generic element is not named, so the label is dropped. A `<dialog>` is named too: `aria-labelledby` pointing at its heading |
| `.switch` | `role="switch"` on the checkbox, so a screen reader says "on" and "off" rather than "checked" and "unchecked" |
| `.steps`, `.agent-steps`, `.agent-plan`, a `.timeline` with states | a state drawn as a filled marker or an icon is also text: a `.visually-hidden` "Completed: ", "Failed: " or "Skipped: " in the item. The current item of `.steps`, `.agent-plan` and `.timeline` is `aria-current="step"` and nothing else — there is no `data-state="current"`; `data-state` holds `done`, `warn`, `failed` and `skipped` only |
| An `<aside>` beside the content | an `aria-label` or `aria-labelledby` that says what it holds: the sidebar is an `<aside>` too, and two complementary landmarks without a name cannot be told apart. A column that holds nothing but a named `<nav>`, such as a page's contents, is a `<div>`: the `<nav>` is the landmark. |
| A `<th>` | `scope="col"` or `scope="row"` (`colgroup` and `rowgroup` for a header that spans), so a reader announces the header of the cell it is in |
| A card's title | a heading one level below the page's `<h1>`: `<h2>` in `.card-head`, which is sized the same as an `<h3>` |
| `.table` sorting | `aria-sort` on the `<th>` — the arrow is drawn from it, so they cannot disagree |
| `.table` selection | `aria-selected` on the `<tr>` |
| `.table[role="grid"]` | an `aria-label`; `aria-multiselectable="true"` only where a range of cells may be selected; an `aria-label` on every `.cell-editor` naming the column and the row; `aria-invalid="true"` on a rejected cell **and** its editor; and the meaning of `data-dirty` and of a rejection in words, in the cell — the corner mark is colour and shape only. The script writes the roving `tabindex`, the cells' `aria-selected` and `data-editing`. Use a grid only where the reader works in the cells: a screen reader stops reading it as a table. |
| `[role="grid"][data-row-select]` | an `aria-label`; `aria-multiselectable="true"` where several rows may be picked; `data-value` and `aria-selected` on every row, and `aria-rowindex` with `aria-rowcount` on the grid when not every row is rendered; on a `.file-grid`, `role="row"` on the tile and `role="gridcell"` inside it. Say the number picked in a `role="status"`. |
| `.name-edit` | an `aria-label` on the field; for a name that is refused, `aria-invalid="true"` and `aria-describedby` naming the `.form-error` under it. |
| `.breadcrumb-more` | an `aria-label` on the button, and the same levels in the menu as in the trail. |
| `.task-tray` | a title that says how far the work has got in words, and a name on its `.progress`. |
| `.table[role="treegrid"]` | everything a grid needs; `aria-level` on every body row and `aria-expanded` on every branch, rendered by the app; a `.tree-toggle` in the tree column of every row, a leaf's included; `aria-posinset` and `aria-setsize` on a row whose siblings are not all rendered. The script writes `aria-expanded` as the reader opens and closes, `aria-busy` on a `data-tree-lazy` row, and `hidden` on the rows under a closed branch. |
| `.table` with `<Virtualize>` | `aria-rowindex` on every row — the header is row 1 — and `aria-rowcount` on the table, so a screen reader announces a row's place in the whole table, not in the rows rendered. |
| `.stat-delta` | an arrow icon. The colour is not the direction. |
| `.skip-link` | `href="#main"`, and `tabindex="-1"` on `<main class="page" id="main">` so the jump moves focus rather than only scrolling. Under `<base href="/">` the jump needs `Sedna.UI.js` — see [getting started](getting-started.md#base-href) |
| any icon-only button | `aria-label`, plus `data-tip` when the purpose is not obvious — and `.btn--icon`, which squares it to the shared control height instead of leaving a wide box around one glyph |
| `data-drag-zone`, `[data-resize]` | Dragging is never the only way. A person who cannot drag — a tap, a switch, a voice command — needs the same change another way, and most apps already have one (an edit button, a menu). An app whose only way to reorder, move or resize something is to drag it writes a second way: a button or a menu item that calls `sednaUi.drag.move(item, zone, index)` or `sednaUi.resize.step(handle, steps)`, in C# `ISednaUi.MoveDragItemAsync` and `ResizeByStepsAsync`, which send the events a drag does. The library builds no handle or move control into a component. The same holds for a graph whose links are drawn by dragging from one record to another: the app also offers a form or a menu that adds a link ([graph](graph.md)). |
| `data-drag-zone` | `tabindex="0"` on a whole item, or a real `<button>` as its `data-drag-handle`, with an `aria-label` naming what it moves; a `[data-drag-live]` region carrying the sentences a keyboard drag is announced in, and on a zone that takes one thing — a slot, a button — sentences of its own without `{position}`; and `aria-disabled="true"` on an item that cannot move. |
| `.graph` | an `aria-label` naming what the graph shows; the `.graph-data` list written as sentences a screen reader reads out ("Orders API reads the orders database"), with `data-label` for the short word the canvas writes; a `[data-graph-live]` polite region carrying the sentences a keyboard move is announced in; `aria-label` and `data-tip` on every icon-only tool; and colour never the only carrier — a kind gets a shape, a link a line style and a label. `aria-roledescription="graph"` is yours to add in your own language. See **The graph** below. |
| `.col-resize` | `role="separator"`, `aria-orientation="vertical"`, an `aria-label` naming the column, the starting `aria-valuenow`, and `tabindex="0"` — a keyboard grid takes it out of the tab order and Alt+Shift with ← or → on the header cell resizes instead. A reordered header row needs a `[data-drag-live]` region and a header cell the keyboard reaches: `tabindex="0"`, or a keyboard grid's own tab stop. |
| `role="toolbar"` | an `aria-label`, and controls that are buttons, links or fields; the script makes it one tab stop with the arrow keys (← → Home End, ↑ ↓ with `aria-orientation="vertical"`), mirrored right to left, so a toolbar written later behaves the same with no work of its own. A rich-text editor's toolbar is the editor's. A row of buttons that is not a toolbar is a `role="group"` and keeps every button in the tab order. |
| `.carousel` | `aria-roledescription="carousel"` and a name on the `.carousel`; `role="group"`, `aria-roledescription="slide"` and an `aria-label` giving its position ("2 of 5") on every slide; `tabindex="0"`, `role="group"` and a name on the `.carousel-track`; an `aria-label` on the previous, next and dot buttons; and a `.visually-hidden` `aria-live="polite"` `[data-carousel-live]` region, left empty, for the position the script says. Nothing may move on a timer. |
| `.sedna-scroll`, `.sedna-scroll-x`, `.sedna-scroll-fit` | `tabindex="0"`, `role="group"` and an `aria-label` on a box that scrolls and holds nothing the keyboard reaches: Safari does not make a scroller a tab stop, so without it a reader without a pointer cannot read past its edge. A `.sedna-scroll-fit` is one only while its content overflows. |
| `.split-resize` between panes | `role="separator"`, `aria-orientation="vertical"`, an `aria-label` naming the pane it sizes, `aria-valuenow`, `aria-valuemin`, `aria-valuemax` and `tabindex="0"`. |
| `.layout-panes` | `tabindex="0"`, `role="group"` and a name — `aria-labelledby` pointing at the card's heading — on the `.card-body` of every pane that scrolls, for the same reason |
| `.progress` | `role="progressbar"`, a name, `aria-valuemin`, `aria-valuemax` and `aria-valuenow` on the bar; no `aria-valuenow` on an indeterminate one. A bar beside the number it draws may be `aria-hidden="true"`. |
| `.toolbar--sticky`, `.table--sticky`, `.form-actions--sticky`, `.page-head--collapse`, `.sticky-group-head` | Nothing. Each part that sticks states how far it reaches (`--sticky-reach-start`, `--sticky-reach-end`) and what the keyboard reaches inside its parent, and what a link to a heading names, is kept clear of it: focus never rests under a bar (WCAG 2.4.11). A sticky part of your own sets the two on its parent, in the page's pixels from the scroller's edge. CSS cannot know an app's own scroller (a plain `overflow: auto` box beside a sticky toolbar inherits the reach, so its links stand clear of a part that is not over them): give it `--sticky-reach-start: 0px; --sticky-reach-end: 0px` on itself, as `style="--sticky-reach-start: 0px; --sticky-reach-end: 0px"` or one rule of your own. The library's scrollers (`.sedna-scroll` and the rest) already do. |
| `data-clamp-toggle` | `aria-controls` naming the clamped block, `aria-expanded="false"` to start, and both labels as `.text-clamp-more` and `.text-clamp-less` |
| `.rule-group` | `role="group"` and a name on every group; an `aria-label` on each field of a `.rule-group-row` ("Field", "Operator", "Value"); an `aria-label` on each remove button naming the condition or the group it removes; and the group's AND/OR `.segmented` as `role="radiogroup"` with a name and one `name` shared by its two radios |
| `.dropzone` | a real `<input type="file">` inside it. Drag and drop alone is unreachable by keyboard; `data-dropzone` adds the drag handling on top of the input, never instead of it. |
| `.dropzone--page` | `aria-hidden="true"`, and a visible picker on the page — the input `data-dropzone-input` names — which is the way in without a pointer. The overlay only shows during a drag. A drop on a `data-dropzone-target` needs its other way too: a picker in that folder, or a choice of folder beside the picker. |

## The graph

A canvas is a picture to assistive technology, so the graph carries its content twice and its
interaction once more:

- **The records are text.** `.graph-data` is the graph's list, visually hidden and read in order; with
  scripting off it is what the page shows. A side panel (`data-graph-detail`) lists the selected
  record's neighbours as buttons, which is the graph's structure in a form a keyboard and a screen
  reader both reach.
- **The graph is one tab stop.** Inside it the arrow keys move a ring to the nearest record in that
  direction, Page Down and Page Up walk the links, Home goes to the root, Space selects, Enter opens,
  the context-menu key opens the app's menu, and + − 0 zoom and fit. It gets `tabindex="0"` and
  `role="application"` unless the markup has its own — `application`, because a screen reader in browse
  mode would otherwise take the arrow keys for itself.
- **Every move is said in the app's words**, through the app's `[data-graph-live]` region and its
  `data-graph-announce` template. The library writes no word of it.
- **The ring is drawn in the focus ring's colour, inside the frame**, so a card that clips its content
  does not clip it; in forced colours it is an outline, like every other ring.
- **The canvas follows the theme and forced colours.** Every colour is a token read through the browser,
  repainted when the variant, the colour-vision setting, the contrast setting or forced colours change.
- **Motion is decoration.** Layout transitions and view animations are skipped under
  `prefers-reduced-motion`, and the result is the same drawing.

## Deliberate omissions

**No `role="menu"`.** The script moves focus between a `.menu`'s items with the arrow keys, Home and
End, jumps to an item by its first letters and opens a submenu with the arrow towards it — but the
items stay ordinary links and buttons, each its own Tab stop, with no roving tabindex, and a menu may
hold a filter field. The Tab that takes the focus out of an open menu closes it, as the menu pattern
does, and the focus goes on where the key sent it. `role="menu"` promises a single tab stop and children that are all `menuitem`s,
and a screen reader stops announcing a link as a link inside it. The disclosure pattern —
`aria-expanded` on the trigger, no role on the panel — is correct and complete.

**The palette is a combobox over a listbox.** The script writes `role="combobox"` and
`aria-activedescendant` on the input and `role="listbox"` on the list, so focus stays in the input while
the arrows move the active option. Do not add these roles in the markup; the script owns them.

## The tree

`.tree` is a full ARIA tree, `role="tree"` with `role="treeitem"` items and `role="group"` children,
and the script implements the whole keyboard contract: one tab stop with a roving `tabindex`, the arrow
keys mirrored in a right-to-left page, Home and End, `*`, typeahead, Space and Enter, and Shift+arrows
and Ctrl+A in a multiselectable tree. Every state is the ARIA attribute a screen reader announces —
`aria-expanded`, `aria-selected`, `aria-checked` with `mixed`, `aria-busy`, `aria-disabled` — and the
stylesheet paints from those attributes alone. An item's level comes from the nesting, so no
`aria-level` is written. A row that navigates is a link with `tabindex="-1"`, so the tree stays one tab
stop.

In a tree select the tree is the combobox's popup: `aria-haspopup="tree"` on the input, and
`aria-activedescendant` naming the item the keyboard is on, since focus stays in the input.

## Where the platform does the work

These are built on native elements, so the behaviour is not hand-rolled:

| Built on | What comes free |
|---|---|
| `<dialog>.showModal()` — `.modal`, `.drawer` and `.sheet` via `ShowModalAsync`, `.palette` | top layer, focus trap, Escape, inert content behind |
| `<details>`/`<summary>` — `.accordion`, `.nav-group` | open state, keyboard operation, announcement; `name` makes an accordion exclusive with no JS |
| `<input type="radio">` — `.segmented`, `.rating` | arrow keys, group semantics, chosen state |
| `<label>` wrapping the input — `.form-check`, `.switch`, `.form-file` | the whole label is the target, and Enter works |

A hand-rolled focus trap is a lot of code that is usually subtly wrong. If you need a modal surface,
use a `<dialog>`: `.modal` and `.drawer` are drawn for one.

## Known gaps

- **Contrast is held for the library's own pairs.** `ColourFormulaTests` measures every pair in `ColourPairs`, for any
  main colours, in dark, light, colour-blind and high contrast. A role an app sets by hand, and text an app puts
  on a surface of its own, are the app's to measure; the [theme builder](https://www.sedna-ui.com/theme-builder) does it
  for a theme.
- **`.table--stack` throws away column alignment** by design, so comparing one value across rows stops
  being possible below 40rem. It is opt-in for that reason.

## Browser floor

**The current release of Chromium (Chrome, Edge) and of Safari on iOS and iPadOS.** Every browser test
runs in both engines.

As versions, the floor is what the tests run on, and moves with each release that updates them:

| Engine | Tested on | Which means |
|---|---|---|
| Chromium | 156 | Chrome and Edge 156 |
| WebKit | 27.2 | Safari 27.2, iOS and iPadOS 27.2 |

An older version is not tested and not supported. It is not refused either, and much of the library works
there; what fails first is what arrived last in Safari — anchor positioning with `anchor-scope`, container
style queries and `closedby`. A device that cannot update to the version above is the
one to check by hand.

Consequences visible in the CSS:

- **CSS anchor positioning is used, and load-bearing.** `.popover`,
  `.menu` and `.form-combo-panel` depend on it, and both engines ship it. In an engine without it they
  do not degrade — the panel lands at its static position and the popover centres itself in the
  viewport.
- **The select is a customizable select.** `.form-select` sets `appearance: base-select`, so the
  drop-down is a panel in the page rather than a platform widget, and an `<option>` may hold markup. The
  accessible name, the keyboard and typeahead are the browser's, because it is the same `<select>`.
- **Scroll-driven animations are declared without a feature query**, because both engines ship them.
  Under reduced motion the head does not fold and the button comes in without a fade.
