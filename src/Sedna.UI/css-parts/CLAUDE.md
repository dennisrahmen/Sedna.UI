# `css-parts/` — how the stylesheet is authored

This directory **is** the stylesheet. `wwwroot/css/Sedna.UI.css` is generated from it and must
never be edited by hand.

```bash
build/bundle-css.sh            # regenerate the shipped stylesheet
build/bundle-css.sh --check    # fail if it is out of date (CI-friendly)
```

`The_shipped_stylesheet_matches_its_parts` fails the build if the two disagree, so a forgotten
regeneration cannot ship.

## Adding a part

1. Create `NN-name.css` here. **The `NN-` prefix is the cascade order** — the generator discovers
   every `*.css` in this directory and concatenates them in byte-ordinal filename order. There is no
   manifest to update, and the build fails on a file without a prefix.
2. Run `build/bundle-css.sh`.
3. Add or extend a catalogue page under `src/Sedna.UI.Catalogue/Components/Pages/`, with its
   example markup as a file under `Examples/`. A class with no catalogue page is a class nobody can
   find, and a test fails on one.
4. `dotnet test`.

### Choosing the number

The prefix decides two things at once: the source order, and the **cascade layer**. The layer is
derived from the number by the generator, so it cannot drift away from the ordering convention and no
part declares its own.

| Range | Layer | What lives there |
|---|---|---|
| `00`–`04` | `sedna.tokens` | tokens and the theme remap blocks |
| `05`–`09` | `sedna.base` | bare element styles — `html`, `body`, `a`, `code`, headings |
| `10`–`29` | `sedna.frame` | the tier-1 frame — shell, sidebar, topbar, user widget, layouts |
| `30`–`79` | `sedna.paint` | tier-2 content classes, then RTL, forced colours and print |
| `80`–`89` | `sedna.utilities` | single-purpose classes |
| `90`–`99` | `sedna.overrides` | density and reduced motion — the last word |

Pick a free number inside the right range. **Renumbering an existing part can change its layer as well
as its order**, which is a behaviour change twice over — check the affected pages.

The `00`–`04` band is full, so it holds two parts numbered `00`: `00-header.css` then
`00-palette.css`. Ordering still works — the generator sorts by filename, and `h` precedes `p` — and
both land in `sedna.tokens`, which is what matters. Renumbering `01-tokens.css` to make room would
have pushed `04-theme-contrast.css` into `05`, i.e. into `sedna.base`.

The `30`–`69` components band is full as well, so a new component shares a number: `66` holds
`66-calendar.css`, `66-chat.css` and `66-status-indicator.css`, in that order. None depends on another,
and all three are in `sedna.paint`. `66-calendar-agenda.css` sorts before `66-calendar.css` (`-` precedes `.`)
and depends on nothing of it coming first: its rows take `.cal-event-dot` and the hue modifiers through
selectors that outweigh theirs. `64` holds `64-files.css`, `64-lightbox.css`, `64-media-player.css` and
`64-palette-spotlight.css` the same way, `45` holds `45-colour-picker.css` before `45-form-controls.css` — its range modifiers name `.form-range` twice to outweigh the plain track drawn later in `48-form-numeric.css` — `60` holds `60-lists.css` and `60-tree.css`, `62` holds `62-carousel.css` before `62-media-and-prose.css`, `62-pdf.css` and `62-qr.css`, `47` holds `47-form-file.css` before `47-form-signature.css`, and `44` holds `44-rich-text.css` after
`44-markdown.css`, whose `.editor` chrome it builds on. Chat reuses `.file-item` and `.audio-wave` from earlier parts
and adds only its bubble context, so it stays after them. The agent parts share `66`–`69` the same way:
`66-agent-*.css` and `66-orb.css` stand alone; `67-agent-chat.css` builds on `66-chat.css` and
`67-voice.css` on `.audio-wave`, so both come after them, `67-artifact.css` sits after `67-agent-chat.css`, whose
`.chat-versions` its head carries, and `67-ghost-text.css` fits a textarea into the composer's row; `65-selection-toolbar.css` sits after `65-popover.css`, the other floating panel; `68-mochi.css` beside `68-guard.css`, and `68-workflow.css` after them — it builds on `.orb`, `.confidence` and `.meter` and draws its running step's edge itself; `69-monospace-parts.css` names the parts it dresses and outweighs them by specificity, so its place in the order does not matter, and
`69-beam.css` after every component whose background it replaces — `.card`, `.form-input`, `.btn`, the
composer — which is why it is not numbered lower. `70`–`72` are RTL, forced colours and print, which must stay after
every component.

Two consequences to keep in mind while writing a rule:

- **A later layer beats an earlier one regardless of specificity.** That is why a utility at (0,1,0)
  wins against `.table td` at (0,1,1) despite the lower specificity.
- **An app's own stylesheet is unlayered, so it beats everything here.** A library rule can no longer
  out-specify an app. Do not try: if an app has to be overridden, that is a design problem, not a
  specificity one.

## Rules that apply to every part

- **No hard-coded colours.** Every colour, tint and shadow resolves through a token declared in
  `01-tokens.css` and remapped in `02-theme-light.css` / `03-theme-colour-blind.css`. `transparent`
  and `currentColor` are the only literals allowed; system colour keywords (`Canvas`, `CanvasText`, …)
  are allowed **only** as a `:root` remap inside `@media (forced-colors: active)`.
  **The one exception is the colour picker's spectrum** in `45-colour-picker.css`: the hue rainbow,
  the area's white and black and the pure hue are literal values, each declared once as a
  `--spectrum-*` property on `.form-color-picker`, and remapped by no theme. A literal is allowed on a
  `--spectrum-*` declaration in that part and nowhere else — `ColourTests` and `TokenTierTests` name
  both the part and the prefix. Do not add a second exception, and do not use a `--spectrum-*` value
  for anything that is not the spectrum or a thumb drawn on it.
- **The token layer has two tiers, and neither leaks into the other.** `00-palette.css` is tier 1: the
  ramps, holding literals, declared once at bare `:root` and never remapped by variant, colour-vision
  or contrast — a ramp step is a colour, not a decision. Everything in `01`–`04` is tier 2: roles, each
  pointing at a palette step. **A hex in tier 2 is a value no theme can reach**, which looks fine until
  someone switches theme and one surface does not move. `TokenTierTests` fails on either leak, and also
  re-measures the six near-floor contrast pairs `docs/BRANDING.md` §7.1 names — that file says "do not
  lighten any of them without re-measuring", and this is the re-measurement.
  If a colour genuinely is not on a ramp, add it to `00-palette.css`; `--white` and `--black` are there
  for exactly that reason, because the ramps stop short of both extremes on purpose.
- **No `!important`.** An app must always be able to win an override. Raise specificity instead — see
  `.nav-link .nav-link-ext` in `11-frame-sidebar.css`.
- **A token block is `:root` plus attribute filters and nothing else.** Do not put a non-custom-property
  declaration in one; `color-scheme` belongs on `html`, not `:root`, for exactly this reason. Do not
  use CSS nesting inside a `:root` block — the token parser is brace-naive and a test fails loudly if
  you do.
- **Appearance-conditional blocks only remap tokens.** A `prefers-color-scheme`, `prefers-contrast` or
  `forced-colors` block may contain `:root` token remaps and nothing else. Layout media queries
  (`min-width` / `max-width` / `print`) may move real selectors — that is what they are for.
- **What is drawn sits on its line, not just its box.** `AlignmentScanTests` measures every catalogue
  page, in every density and direction, from screenshots. The rules that make it hold are in
  `06-base-elements.css`, "The line a row is centred on":
  - an icon's box is its em square (`line-height: 1`, set for every icon there);
  - a label in a row is trimmed to its capitals and given its line back:
    `text-box: trim-both cap alphabetic; padding-block: var(--cap-gap)` — the base rule covers an
    unclassed `<span>`, a component's own label class adds the two declarations itself;
  - a box that holds only its text (`.x:not(:has(> *))`) is a block container, so its line can be
    trimmed: `align-content: center` where its height is set, `padding-block: calc(<its padding> +
    var(--cap-gap))` where its padding sets it;
  - a row that sets items against its first line gives `--row-line: 1lh`, and its icon takes
    `margin-block-start: calc((var(--row-line) - 1em) / 2)`;
  - a leaf component's line height is a whole, even number of pixels — `round(1.4em, 2px)`, never a
    bare multiplier — so a row centres on a pixel. A container that holds an app's own content keeps
    its multiplier, which the app's text inherits as a ratio.
- **A fill or a row inside its parent's padding takes its radius from the parent's, through the `*` rule
  at the end of `01-tokens.css`.** The parent names its parts and declares `--outer-radius` (its own
  radius) and `--nest-gap` (padding plus border, the smaller side) for them at no specificity, in a
  scope of its own — `@scope (.parent) { :where(.part, .other-part) { … } }` — and the part writes
  `border-radius: var(--radius-inner)`. A wrapper between them changes nothing, the nearer of two parents that name one part wins, and a
  part's own declaration outranks it. The inputs are registered `inherits: false`, so a part outside its parent
  reads neither and gets `--radius-small`. A corner an element draws inside itself — a pseudo-element —
  uses `--inside-radius` and `--inside-gap` and reads `--radius-inside`. Those rules set both
  derived properties on every element and nothing else may declare them; they are not tokens. A
  standalone component — a card, an alert, a button, a toolbar's control, a pill — never reads them.
  `NestedCorner` in `src/Sedna.UI.Tests/TestSupport/NestedCorners.cs` lists every reader, one fixture
  each, and `ConcentricCornerTests` measures them in both engines, with and without a wrapper; add the
  row in the same edit.
- **What every control shares is written once.** A new control joins the lists; it does not write its own.
  - *Focus.* One outline, `--focus-ring-width` at `--focus-ring-offset`, from the rule in `06-base-elements.css`.
    A control in a clipped or gapless place moves it inside with `outline-offset: var(--focus-ring-inset)`.
    Never a `box-shadow` ring: forced colours drop it (`FocusRingTests`).
  - *Hover, pressed, chosen, disabled.* The part says how the control looks at rest, under the pointer (`background-color`,
    not the shorthand, which would wipe the pressed wash) and chosen. Pressed, disabled and the fade come from
    `69-states.css`; buttons have theirs per tone in `69-tone.css`. Add the control to the lists there and to
    `ControlFamilies.cs`; `StateLayerTests` points at, presses, focuses and disables each one.
  - *A state is an attribute*: `aria-selected`, `aria-current`, `aria-pressed`, `disabled`, or `data-state` and a `data-`
    word where ARIA has none. Never a `--active` class (`StateIsAnAttributeTests`). Match
    `[aria-current]:not([aria-current="false"])`.
  - *Size.* A control's height is a `--control-height*` token, a row's `--row-height`, a mark's `--choice-size`,
    `--tick-size` or `--dot-size`, so density reaches it. `--sm` and `--lg` come together (`SizeScaleTests`,
    `ControlHeightEveryDensityTests`).
  - *Touch.* What is drawn smaller than `--touch-target` grows a hit area in `69-touch.css`; `HitAreaScanTests` measures
    every page and fails under 24 pixels.
  - *The caret* of a control that opens something is the shared one in `06-base-elements.css` (`CaretTests`).
  - *Motion.* A duration is a `--motion-*` token. `95-reduced-motion.css` stops every transition and animation with one
    rule; a part that must still move says so there.
- **No text is faded with `opacity`.** Quiet text has a colour that was measured; opacity is for graphics.
- **A selector says what it is about in its last part.** Engines sort rules by the class, attribute or tag of the last
  part, and keep for every `:has()` what to look at again when something under it changes. `SelectorCostTests` holds the
  whole stylesheet to this:
  - `:has()` belongs in the last part. Where the answer is needed further down, the element with the `:has()` sets a
    custom property and the target reads it in its own rule. Never `.x:has(…) td` or `.x:has(…) *`.
  - Nothing stands below a `:not(:has(…))`: in WebKit one such rule doubles the cost of moving a table's rows. The
    default is the state without the thing.
  - `:has(> *)`, never `:has(*)`, for a box that holds an element: the children answer it, not everything below.
  - No `:empty` inside `:has()`, and no `:has()` that can match `<html>`: `:where(:not(:root)):has(…)`.
  - A long list as the target is written out, one selector each, not put into `:is()` or `:where()`.
- **A token somebody declares is read by somebody** (`TokenDeclarationTests`).
- **`z-index` comes from the documented scale** in `docs/architecture.md`. A test fails on any other
  value.
- **Nothing is loaded or inlined.** No `url(`, no `data:` URI. Need a glyph? Use the bundled Remix Icon
  font on a pseudo-element. Need a mark? Draw it in CSS.
- **Tier 2 is classes, never components.** If you are reaching for a wrapper component, stop and read
  **Markup belongs to the app** in `CLAUDE.md` in the repo root.

## Units: the best one for each size

An app that sets its own root font size, or a reader who sets one in the browser, changes every size
that holds text. Each size takes the unit that makes it follow the text when it should and stay put
when it should. The unit is decided by what the size holds, never by habit.

| Kind of size | Unit | Why |
|---|---|---|
| A type size (`font-size`, the `--text-*` tokens) | `rem`; `em` for a size relative to its context | follows the root size; the app's own `font-size` on an ancestor still reaches an `em` |
| The 16px floor of a text field on a coarse pointer, and the floors of a touch target | `max(16px, 1rem)`, `max(44px, 2.75rem)` | Safari on iOS zooms the page under 16 CSS pixels, so the floor is absolute and the field never drops under it; above it the size follows the root |
| A width that holds text: a field, dialog, menu, popover, panel, column, tile, toast, tooltip | `rem`; `ch` where a count of characters is meant; `%`, `fr` and `min()`/`max()` with a viewport length where it must fit the screen | the box keeps the same number of letters at any text size |
| A viewport gutter inside `min()` or `calc()`, such as `100vw - 2rem` | `px` or `rem`; a margin that is only breathing room stays `px` | it is a margin, not text |
| A height that holds text | `min-height` / `min-block-size` in `rem`, so text that wraps or grows is never clipped | a fixed height is a clip the moment the text grows |
| A control height token (`--control-height*`, `--topbar-height`) | `rem` | one row of text; a sticky offset that adds it up stays exact because the text scales with the same root |
| A box that holds a glyph or letters (an icon button, an avatar with initials, a count badge, a step number) | `rem`, or `em` where the glyph's own size sets it | the glyph is rem, so its box is rem |
| A drawn graphic: a dot, a bar, a track, a swatch, a sparkline, a checkbox or switch, an image, an illustration, a hairline rule | `px` | its geometry is drawn in pixels and is not text; a fixed height here is allowed |
| Spacing (`--space-*`, padding, margin, gap), corners, borders, outlines, shadows | `px` | a rhythm and a stroke, not text; a part whose spacing must follow its text says so and uses `em` |
| Letter spacing, and the line height of a leaf component | `em`, `round(…em, 2px)` | proportional to the text it spaces |
| A full-screen height | `dvh`, never `vh` | the visible viewport, not the largest one |
| A media or container query decided by how much text fits (a column count, stacked or side by side, a label hidden) | `rem` | the layout collapses sooner when the text is larger |
| A media query decided by the device (a phone's width, a kiosk's pixel count) and a container query decided by a fixed graphic | `px`, with a comment saying which where it is not obvious | text size does not change the device |

A `rem` inside a **media query** is the browser's default font size, not the page's: an app that sets
its own `html { font-size }` moves every `rem` in a rule and in a container query, and leaves the media
queries where the reader's browser setting puts them. Both are right: the reader's setting is the one
a media query should follow.

`font-size-adjust` is set on code beside running text (`06-base-elements.css`), so a monospace span
keeps the x-height of the text around it.

`UnitsTests` fails on a `px` font size or type token, on a `px` line height, on a `px` media or container
query that is not on its list of device queries, and on a size of 12px or more in any property or custom
property (`--modal-width`, `--status-h`, `--timeline-lead`) that is not on its list of drawn graphics, with
the reason the list gives. A new size that holds text is `rem`; a new graphic is added to the list.
`TextSizeScanTests` opens every catalogue page, and each modal, popover, menu, combo panel and toast on
it, at root sizes of 16, 20, 24 and 32 pixels in a desktop window and a phone's, and fails on text that
is clipped, spills out of its button or card, or overlaps other text, and on an icon that is clipped.

## Naming

Semantic, lowercase-kebab, no app or vendor prefix. Library-owned utilities that need a namespace use
`sedna-`; everything else is plain. **A plain name is a claim on the shared namespace** — before adding a
generic one (`.list`, `.menu`, `.row`, `.tag`), check it against the apps known to consume this
library, because an app that already styles that class silently gets both rule sets merged on upgrade.

## Why one file ships

The parts are inlined rather than `@import`ed at runtime because a browser cannot discover an
`@import` until the parent sheet has parsed — that costs a round trip before any style applies, then
one render-blocking request per part. And the parts live **outside `wwwroot`** on purpose: they are not
static web assets, so a consuming app has exactly one stylesheet path to link and cannot load a part
and the bundle at once. To reuse a part on its own outside NuGet, take `01-tokens.css` plus that part
from the repo.

The .NET SDK cannot bundle this for us. Its only CSS bundling is scoped `.razor.css`, which rewrites
selectors to add a `b-{hash}` attribute — that would scope tier-2 classes to markup the library
renders, when the whole point is that the app writes the markup.
