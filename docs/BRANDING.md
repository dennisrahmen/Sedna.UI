# Sedna.UI — brand and theming

Sedna.UI is a rebrand, not a redesign. Corner rounding, opacity, spacing, type scale, control
heights, motion durations and shadow geometry are carried over **unchanged**. What changes is hue:
the neutral ramp moves from warm grey to navy-tinted slate, and the brand moves from a generic blue
to Sedna Red.

This document is the brand *and* how the library implements it. An app sets eight main colours and
every shade, text colour, edge, tint and ring is worked out from them with the contrast it needs (§2).
Sedna's own colours are those main colours; the contrast floors are held by tests, not tabled here (§7.1).

---

## 1. Identity

### 1.1 Positioning

> A modern UI library for building beautiful digital experiences.

The identity draws on orbital motion and cosmic clarity: a deep navy field, one warm focal body, a
small cold satellite. That hierarchy — **dark field, hot focus, cool detail** — is the whole colour
strategy in miniature, and the interface reproduces it:

- **Deep navy field** → the neutral ramp, surfaces and chrome
- **Hot focal body** → Sedna Red, for the one action that matters on a screen
- **Cool satellite** → Orbit Blue, for links, information and quiet emphasis

### 1.2 The mark

An elliptical orbit resolving into an *S*, with a coral body at the focus and a small blue satellite
on the lower arc. All artwork sits on a 120-unit grid.

| Element | Value |
|---|---|
| Orbit and *S* form | `#17346E` on light, `#F8FAFC` on dark |
| Focal sphere | gradient `#FD7636` → `#F34238`; flattens to Sedna Red `#FF6B4A` |
| Satellite | `#59C3FF` |

**The mark is drawn three times, not scaled three ways.** The orbit is a hairline that fills in and
reads as noise when shrunk, so the stroke thickens and detail drops as the size falls:

| Tier | Stroke | Use at | Satellite |
|---|---|---|---|
| full | 2.5 | 96px and above | yes |
| compact | 5.5 | 32–64px | yes, larger |
| micro | 8 | 16px | **dropped** |

The PNG ladders in `assets/brand/` already switch tier by size, so picking by size gets the right
drawing. Two ladders exist because a transparent mark is invisible on the wrong surface:
`sedna-ui-icon-*` is navy for light backgrounds, `sedna-ui-icon-on-dark-*` is Ice White for dark.
Where the background is unknown, use `sedna-ui-tile-*`, which carries its own Deep Space field.

**Clear space** on all four sides equals the radius of the focal body. **Minimum sizes:** standalone
icon 20px, horizontal lockup 96px wide.

**Never** rotate, recolour or add effects. **Never** rebuild the wordmark in another face.

### 1.3 The wordmark needs its font

`sedna-ui-wordmark*.svg` and `sedna-ui-logo-*.svg` set live `<text>` in **Outfit**. Without Outfit
installed they fall back to a generic sans — which the rule above forbids, and nothing errors. The
wordmark is simply wrong.

- **Mark and tile SVGs** are pure geometry. Safe anywhere.
- **Wordmark and lockup SVGs** are design sources. For anything web-facing use the **PNG** versions,
  where the type is already rasterised in Outfit.

`assets/brand/font/` holds the variable font so the SVGs open correctly. It is a brand asset only —
the UI uses the system sans and mono stacks and never loads it. Licence in `THIRD-PARTY-NOTICES.md`.

### 1.4 Core palette

The fixed points. Everything in §2 derives from them.

| Name | Hex | OKLCH | Role |
|---|---|---|---|
| **Sedna Red** | `#FF6B4A` | L 0.707 · C 0.187 · H 34 | brand signal |
| **Orbit Blue** | `#59C3FF` | L 0.779 · C 0.130 · H 237 | accent, links, information |
| **Sedna Navy** | `#17346E` | L 0.339 · C 0.107 · H 262 | mark structure, illustration |
| **Deep Space** | `#0F172A` | L 0.208 · C 0.040 · H 266 | dark canvas |
| **Navy Slate** | `#1E293B` | L 0.279 · C 0.037 · H 260 | dark elevated surface |
| **Ice White** | `#F8FAFC` | L 0.984 · C 0.003 · H 248 | light canvas, dark-theme text |
| **Dust Gray** | `#94A3B8` | L 0.711 · C 0.035 · H 257 | muted text on dark |

Sedna Navy was sampled from the mark and added because the palette otherwise had no mid-dark blue,
leaving illustration and the mark itself with no documented value.

---

## 2. The ramps

### 2.1 How they are worked out

An app sets eight main colours and one categorical hue — `--base`, `--brand`, `--accent`, `--info`,
`--go`, `--warn`, `--danger`, `--secret`, `--indigo` — and every ramp is worked out from its main colour
in the stylesheet (`00-palette.css`), with relative colours. `SednaRamp.FromMain` is the same algorithm in
C#, and `ColourFormulaTests` holds the two equal in Chromium and WebKit.

**Steps are indexed by luminance, not by OKLCH lightness.** Two hues at one OKLCH lightness sit far
apart in WCAG relative luminance (§3.1), so a lightness curve cannot promise a contrast. Step N of
every family has the relative luminance below whatever the hue, and a role reads a step by what it has
to clear:

| Step | Relative luminance | What it carries |
|---|---|---|
| 50 | at least 0.93 | tints |
| 100 | at least 0.86 | tints |
| 200 | at least 0.70 | tints, a pale border |
| 300 | at least 0.56 | text on dark, a border |
| 400 | at least 0.46 | text on a dark surface and on a tint over one |
| 500 | at least 0.26 | an edge or a ring on a dark surface, 3:1 |
| 600 | at most 0.1783 | the filled step: white on it at 4.6:1 |
| 700 | at most 0.135 | hover |
| 800 | at most 0.105 | active; text on a light surface and on a tint over one |
| 900 | at most 0.062 | deep tints and borders |
| 950 | at most 0.03 | deepest |

Steps 50 to 500 lift the main colour towards white in linear light until it has the luminance, and leave
it alone when it is already lighter. Steps 600 to 950 darken it to the luminance, push its channels apart
by up to a quarter so it stays vivid, and darken again to hold the luminance; a colour already darker is
left alone. Darkening in linear light keeps the hue exactly, and the push does not, as soon as it empties a
channel; so the push fades out for a colour whose smallest channel has no room for it. A saturated red, green
or amber is only darkened, and keeps its hue. **A main colour is therefore used as it is wherever it already reads**, and moved only as far
as the text or edge on it needs. Contrast does not depend on the hue.

The label on a filled colour is worked out from the fill (`--on-solid`, `--go-on-solid`, …): white where
white reads on it at 4.5:1, black where it does not, so it holds for a fill an app sets by hand.

The categorical ramps — navy, cyan, orange, teal — have no main colour and are literals. `--indigo` is the
one an app moves, because a brand's hue can land on it (§3.3).

### 2.2 Slate — the neutral spine

Four of the seven core colours are steps on one navy-tinted neutral ramp. Core colours in **bold**.

| Step | Hex | On light `#F8FAFC` | On dark `#0F172A` |
|---|---|---|---|
| 50 | **`#F8FAFC`** | — | 17.06 |
| 100 | `#EEF4FB` | 1.06 | 16.13 |
| 200 | `#DDE7F3` | 1.19 | 14.28 |
| 300 | `#C8D5E5` | 1.42 | 11.99 |
| 400 | **`#94A3B8`** | 2.45 | 6.96 |
| 500 | `#707E93` | 3.94 | 4.33 |
| 600 | `#515E72` | 6.28 | 2.72 |
| 700 | `#354255` | 9.73 | 1.75 |
| 750 | `#2A3649` | 11.65 | 1.46 |
| 800 | **`#1E293B`** | 13.98 | 1.22 |
| 850 | `#162033` | 15.58 | 1.10 |
| 900 | **`#0F172A`** | 17.06 | — |
| 925 | `#0A1225` | 17.82 | 1.04 |
| 950 | `#04071B` | 19.09 | 1.12 |

Fourteen steps, not the eleven the coloured ramps use. The dark end is where surfaces live and the
standard spacing is too coarse there: 750 is the hover fill between 700 and 800, 850 the topbar
between 800 and 900, 925 a canvas below 900. `SednaRamp.SurfaceSteps` is that list, and
`SednaRamp.Surface(anchor)` generates all fourteen — see §4.5.

### 2.3 The coloured ramps

The coloured ramps are not tabled here: what a main colour works out to is on the catalogue's Theme builder
page, step by step, for any colours. For Sedna's own: the brand you see is `--brand`, Sedna Red
`#FF6B4A`, and `--coral-600` is the brand you click; Orbit Blue `#59C3FF` is `--accent`.

---

## 3. Three decisions that shaped the system

These are places where the palette could not be applied literally. Each is a constraint, not a
preference, and each is encoded as a **ramp relationship** rather than a hard-coded value — so it
holds for every theme, not just Sedna.

### 3.1 Sedna Red cannot be a button

The label on a filled control is white wherever white reads on the fill (`--on-solid`, worked out from the
fill; §2.1). White on Sedna Red `#FF6B4A`
measures **2.82:1** — far below the 4.5:1 AA requires for the 13px/500 label a `.btn` renders. Sedna
Red is a display colour, not an action colour.

Every family's filled step is step 600 for the same reason, so the rule is one rule for all of them.

**The relationship:** `--brand-solid` takes ramp step **600**, held to a relative luminance of at most
0.1783 so white reads on it at 4.6:1 for any hue. The darkening keeps the channels apart, which is why
it stays vivid where a naive darkening goes brick.

Sedna Red survives everywhere it can be seen at full strength: the mark, `--brand-soft` on dark,
tints, focus glows, the sidebar indicator. **The brand you see is the main colour, `--brand`; the brand
you click is step 600, `--brand-solid`.**

### 3.2 The accent goes to Orbit Blue

`--accent` is the main colour of the links and decorative icons (`--accent-text` is the link colour). Giving it Orbit Blue rather than a second coral keeps
links visually distinct from primary actions — a reader should never have to guess whether coral text
is a link or a button — and gives the second brand colour real work.

A side benefit: previously `--brand` and the `--info-*` family were both blue, so a primary button
and an info banner shared a hue. With the brand coral, information owns blue outright.

### 3.3 Danger cannot stay red

The only change that is forced rather than chosen. The old `--danger-solid` `#DC2626` sits at hue 27°
in OKLCH; the brand coral sits at 34°. Seven degrees apart at similar lightness, they are effectively
the same colour — "Delete" and "Save" would be indistinguishable at a glance.

Sedna's danger main colour is therefore **crimson** at hue 2°. Its filled step is step 600 at the same luminance as the
brand's, so the two separate by hue and chroma, not by lightness.

The Theme builder's hue check measures `--brand-solid` against each family's fill for any colours; for
Sedna, brand and danger sit well over 15° apart and the rejected `#DC2626` sat 7° from the brand.

**The rule this generalises to:** a theme whose brand hue lands within ~15° of a semantic family must
move that family. Green brands collide with `go`, blue brands with `info` and `accent`. Even with 32°
of separation, a filled primary and a filled destructive never sit adjacent — the destructive takes
the outline or ghost variant, and only a modal's confirm is filled.

---

## 4. How theming works

### 4.1 Two tiers

Colour lives in two layers, and the split is the whole point:

**Tier 1 — the palette.** The main colours (`--brand`, `--base`, …) and the ramps worked out from them,
as `--slate-500`, `--coral-600`, `--orbit-400` and so on. A palette token is a literal main colour or a
formula over other palette tokens, never a role. They are not remapped by variant, colour-vision or
contrast — a ramp step is a colour, not a decision.

**Tier 2 — the semantic tokens.** The roles the stylesheet actually uses, each pointing at a palette
step:

```css
--brand-solid:  var(--coral-600);   /* §3.1 — the one that carries white text */
--brand-soft:   var(--coral-500);   /* Sedna Red at full strength             */
--danger-solid: var(--crimson-600); /* §3.3 — forced off red                  */
--accent-text:  var(--orbit-400);   /* §3.2                                   */
--bg:           var(--slate-900);
```

A theme therefore sets **main colours**, not roles. An app that sets a role by hand keeps it.

**Breaks from earlier releases**, all of them:

- `--brand` is the main colour, and the filled step is `--brand-solid`; `--accent` is the main colour, and the link
  colour is `--accent-text`. `--info` has a ramp of its own, `--sky-*`, where it shared Orbit's. New main colours
  `--base`, `--go`, `--warn`, `--danger`, `--secret`, `--indigo`, and helper tokens (`--lum`, `--lift-*`, `--sink-*`, `--spare`,
  `--vivid-*`, `--ink`) the ramps are worked out with; every ramp has steps 50 to 950.
- The ramps are formulas, so Sedna's default shades moved slightly (the brand fill `#d73f1a` is now `#d24409`) while
  Sedna Red, Orbit Blue and Deep Space stay exact. The ramps are registered `<color>` properties.
- Main colours are set on `:root` (or `<html>`); a main set on a descendant moves nothing, because the ramps are worked
  out at `:root`. A registered theme is `:root[data-theme="…"]`, so a nested `[data-theme]` no longer works. A subtree
  that names its own `data-variant` follows the mains set on `:root`.
- Filled steps: go, warn, danger and info solids are step 600 (they were 700), with hover at 700 and active at 800;
  danger and info hover and active are steps, not mixes with the text colour.
- The mark roles — `--selected`, `--tab-indicator`, `--control-on`, `--sidebar-active`, `--viz-1`, `--state-accent`,
  and the brand's edges, outlines, rings and progress fill — read `--brand-soft`, held to 3:1 on the variant's
  surfaces, where they read the filled step. The tick on a control and the initials on the first series take
  `--on-control` and `--on-viz-1`, worked out from the fill.
- The family marks — a dot, a bar, a ring or a series of go, warn, danger, info and secret — read `--go-mark` and the
  others (new), held to 3:1 on the surfaces and on a progress track, where they read the filled step; the filled step is
  drawn only under its label. A main colour outside the sRGB gamut is clamped into it first (`--brand-in` and the
  others, new). The labels `--on-solid` and its kin are registered colours.
- `--on-solid` and the family labels are worked out from their fills, no longer white; `--switch-knob-off` and
  `--on-media` are `--white`.
- Light variant: `--secret-fg` is step 800 (was 700), `--viz-4` is teal 800, `--viz-5` violet 900, `--viz-6` indigo 700 in
  Cobalt and 600 elsewhere; dark `--viz-3` is orange 300. The heat scale is mixes of one colour over the card. The pressed
  tints of go, warn, danger, info and secret, and `--brand-tint-strong`, are weaker in light. Colour-blind go is navy, not
  Orbit, so an app's accent cannot turn it red beside danger.
- The Theme builder's output is the main colours, written plain at `:root`; roles an app sets by hand keep the two
  forced-colours / high-contrast wrappers. The DTCG export holds colours, evaluated from the formulas, with the CSS in
  `$extensions`.
- C#: `SednaTheme(name, SednaColours)`; `SednaPalette` is derived and read-only and has `Sky`. Removed:
  `SednaRamp.FromAnchor`, `WithStep`, `exactAnchor`, `ContrastSolvedStep`, and the twelve-ramp `SednaPalette`
  constructor. Added: `SednaColours`, `SednaRamp.FromMain`, `SednaRamp.Surface(base)`.

### 4.2 Theme and variant

Two orthogonal attributes on `<html>`:

- **`data-theme`** — which theme. Any registered name.
- **`data-variant`** — `dark` or `light`. What a user toggles.

```html
<html data-theme="sedna" data-variant="dark">
```

**Every theme has both variants.** A theme is its main colours, and the stylesheet works both variants
out of them, so a user who switches to light never lands on a theme without one; a guard checks the
emitted CSS covers each theme × variant pair.

Dark is the default. `data-variant` is resolved **before first paint**, from a stored choice or from
`prefers-color-scheme`, and never from a `@media` block — a media block cannot be overridden by an
explicit user choice.

`data-cvd`, `data-contrast` and `data-density` compose on top, unchanged.

### 4.3 Defining a theme

A theme is data, not a stylesheet:

```csharp
builder.Services.AddSednaUi(o =>
{
    o.Themes  = [SednaTheme.Sedna, myTheme];
    o.Default = "sedna";
});
```

Its main colours are emitted into `<head>` by a component, so it is present before the first byte of body
renders:

```razor
<head>
    <SednaBrandStyle />
</head>
```

Additional themes are emitted alongside the default, so switching is an attribute flip with no round
trip and no flash. Nothing is injected by JavaScript: CSS that arrives after first paint shows the
wrong colours on every load.

### 4.4 Minimum viable rebrand

Set `--brand`. The filled step, hover, active, text, tint, ring, glow, sidebar mark, selection and first
series colour all follow it, in both variants, high contrast included. Do not pin them unless you mean
to break that relationship.

If a theme's brand hue lands near a semantic family, §3.3's rule applies — move the family
(`--danger`, `--go`, `--info`, `--accent`, `--secret`), and `--indigo` when the sixth series lands on it.

### 4.5 Changing the base

The base — canvas, chrome, cards, borders, muted text — is the `slate` ramp, worked out from `--base`, the
dark canvas (step 900):

```csharp
var graphite = new SednaTheme("graphite", new SednaColours { Base = "#18181b" });
```

`SednaTheme.Graphite` is exactly this — a neutral base under Sedna's own brand — and
`SednaTheme.Forest` moves its base and its brand together. Both are registered on the catalogue.

- **`Surface` is not `FromMain`.** `FromMain` indexes steps by luminance and loses chroma towards
  white, which would turn a tinted surface to plain grey. `Surface` uses Sedna's own slate lightness,
  chroma and hue drift, measured, and moves them to the main colour's hue while scaling chroma by its own.
  A grey main colour gives a grey ramp.
- **The canvas is held dark.** `--base` is darkened to a relative luminance of at most 0.012 first and is
  step 900 as it is when already that dark, so every text colour reads on it.
- **The light variant follows.** It is derived from the same ramp by `02-theme-light.css`.
- **The elevation ladder follows.** `--surface-raised-1/-2/-3` resolve through `--card-bg`,
  `--slate-750` and `--slate-700`, so a card inside a card inside a card is graphite under Graphite
  and Deep Space under Sedna, with no rule changed. `30-cards.css` lifts `--muted` to `--fg-soft` at the
  third level, and `SurfaceTokenTests` measures both variants on every build.

### Roles a ramp cannot express

A brand whose light variant has tinted surfaces — a pink card on a pink page — needs roles the
ramps do not give it. `DarkRoles` and `LightRoles` set them per variant, by token name, to a ramp
step or a hex colour:

```csharp
var pink = new SednaTheme("pink", SednaColours.Sedna)
{
    LightRoles = new Dictionary<string, string>
    {
        ["--card-bg"] = "#fff0f6",
        ["--sidebar-bg"] = "var(--coral-50)",
    },
};
```

They are written into `<SednaBrandStyle />`'s block for that theme and variant and outrank the
stylesheet's, except in high contrast, which keeps the library's measured roles. A name or a value of
any other shape is refused when the theme is built. Measure what you move: the library's contrast tests
hold its own roles, not these.

---

## 5. Design language, carried over unchanged

### 5.1 Corner rounding

Named by role, not size. Every `border-radius` in the library except a literal circle resolves
through one of these.

| Token | Value | Applies to |
|---|---|---|
| `--radius-control` | `5px` | buttons, inputs, input groups |
| `--radius-surface` | `6px` | cards, panels, tips, flyouts, toasts |
| `--radius-panel` | `8px` | the modal — the largest surface |
| `--radius-inner` | worked out | a part nested inside another's padding and border, see below |
| `--radius-small` | `3px` | inline code, the checkbox, a part outside any rounded parent |
| `--radius-pill` | `999px` | badges, count pills, progress track, switch |

#### Concentric corners

A fill or a row inside its parent's padding has the parent's radius less the room between the two,
never below zero, so both curves share one centre: `max(0px, outer − gap)`. The parent names its
parts and gives them two inputs, at no specificity, whatever wraps them; the part reads the result as
its radius:

```css
.panel      { border-radius: var(--radius-surface); padding: var(--space-3); }
@scope (.panel) {
  :where(.panel-item) {
    --outer-radius: var(--radius-surface);   /* the parent's own radius */
    --nest-gap: calc(var(--space-3) + 1px);  /* padding and border, the smaller side */
  }
}
.panel-item { border-radius: var(--radius-inner); }
```

The library's own parents write it that way. The part is named at no specificity, so a `<form>` or a
`<div>` between a modal and its head changes nothing, and a part's own declaration, an app's and a
nested parent's all outrank it. The `@scope` makes the nearer parent win where two name one element: a
choice row first in an input group inside a menu follows the group, not the menu. An app must not write
the pattern with a descendant `*` — `.panel *` or `.panel > *` — because an app's stylesheet is unlayered and
beats the library's named parts on specificity and on layer, and a bare `:where(*)` in a scope reaches every
element in it, the library's own parts included. Name the parts, or for a fixed list of children write
`@scope (.panel) { :scope > :where(*) { … } }`.
`--outer-radius` and `--nest-gap` do not inherit and are declared for named parts only, so a part used
outside its parent reads neither: its `--radius-inner` is `--radius-small`. A part that draws a corner
inside itself, such as a file input's button or a colour input's swatch, has a second pair,
`--inside-radius` and `--inside-gap`, and reads `--radius-inside`, so one element can be a part of its
parent and a parent of its own. `--radius-inner` and `--radius-inside` are worked out on every element
and are not tokens: they are not in the token export and an app does not set them. There is no token
for an item's radius either: to round the items of a menu more or less, change `--radius-surface`,
`--radius-panel` or `--radius-control`, whichever the parent is. A gap as wide as the radius or wider
leaves the corner square.

**Concentric applies to snug nests only.** A part reads `--radius-inner` when it is a fill or a row
inside its parent's padding: the items of a menu, a combo panel, a listbox or the palette, a
segmented control's option, an input group's ends, a modal's head and foot, a card bottom bar's
items, a card's corner grip. A component placed in content keeps its own radius token whatever it
sits in: a card, an alert, a callout or a code block in a card body is not made square by the card's
padding. A toolbar's buttons are standalone controls and keep `--radius-control`. A pill keeps its
shape, so a chip in a field stays a capsule. A test fails when a card, alert, callout, code block,
badge, chip, button or toolbar, or anything pill-shaped, reads `--radius-inner`.

The parts that nest a rounded child are listed in `NestedCorner` in the tests, one row each, and a
test measures every row's corner in both engines. A new snug nest is added there.

### 5.2 Opacity

The palette shifted; the transparency did not.

| Purpose | Dark | Light |
|---|---|---|
| Divider | 6% | 7% |
| Surface soft / strong | 3% / 5% | 3% / 5.5% |
| Badge background | 7% | 4% |
| Table head | 4% | 3% |
| Skeleton base / sheen | 6% / 11% | 6% / 11% |
| Progress track | 8% | 8% |
| Brand tint | 14% | 10% |
| Brand tint, strong | 24% | 16% |
| Focus ring — filled / neutral / checkbox | 50% / 40% / 35% | 50% / 40% / 35% |
| Input focus glow | 18% | 18% |
| Status tint, info and go — base / hover / active | 12% / 12% / 20%, the last two of the solid over the base | 8–10% / 11% / 14% |
| Status tint, warn — base / hover / active | 12% / 20% / 24% | 10% / 11% / 14% |
| Status tint, danger — base / hover / active | 15% / 25% / 35% | 8% / 11% / 14% |
| Modal backdrop | 65% | 35% |
| In-card overlay | 66% | 66% |
| Spotlight dim | 62% | 42% |
| Scroll edge fade | 30% | 16% |
| Disabled graphic — check, switch, range (`--disabled-opacity`) | 40% | 40% |

The status, severity, badge and inline-code tints are written as `color-mix()` of their ramp step
at these alphas, so a theme that replaces a ramp carries the tint with it.

### 5.3 Spacing, type, controls, motion

| Scale | Values |
|---|---|
| Spacing `--space-1…11` | 2, 4, 6, 8, 10, 12, 16, 20, 24, 32, 40px |
| Type `--text-1…11` | 10, 11, 12, 13, 14, 15, 16, 18, 22, 26, 40px at the default text size, in rem |
| Control heights | 28 / 36 / 44px at the default text size, in rem (44 = the WCAG AAA target, a floor in pixels) |
| Motion | 0.12s hover · 0.18s enter/leave · 0.25s value animating |
| Loops | spin 0.6s · progress 1.1s · skeleton 1.4s · pulse 1.6s |
| Cell padding | 8px vertical, 12px horizontal |
| Page cap | 1800px · code clamp 360px (both in rem) |

Body copy is `--text-4` (13px) for content, `--text-5` (14px) for page chrome. Sizes are **not** on
the spacing scale — a 28px close button is a dimension, not a gap.

**Typefaces** are the system sans stack for UI and the system mono stack for code and tabular values.
The wordmark's geometric sans is a brand asset for the mark only and is never loaded as a UI face.

---

## 6. Applying colour

**One focal point per screen.** A screen has one primary action, and it is the only filled brand
element on it. Everything else that needs emphasis uses weight, border or the neutral ramp. If two
coral buttons are visible at once, one is wrong. This is not conservatism — it is what makes the
mark's logic work. The orbit has one focus.

**Colour is never the only signal.** Every status carries an icon and a label as well as a hue.
Badges pair tint with text. Table rows use tint plus a left border.

**Buttons.** Primary is filled `--brand-solid`, edged in `--brand-edge`. Neutral is `--bg-elevated` with `--border`. Destructive is
outlined by default; only a modal's confirm may be filled. Never a filled primary beside a filled
destructive (§3.3).

**Links.** `--accent-text`. Underlined in prose, unstyled in navigation chrome where position carries the
affordance.

**Sidebar.** The active item takes a coral left indicator plus `--brand-tint` as a background. On the
navy field that is the mark's exact relationship.

**Focus.** Every focusable control shows a ring built from the `--brand-ring-*` family. Because those
are mixed from `--brand-solid`, the ring follows the main colour `--brand` automatically. Never remove it.

**Tables.** Header takes `--table-head-bg`. Numeric columns are mono and right-aligned. Status is a
badge, never a coloured cell background.

**Empty states and errors.** Say what happened and what to do. An error names the problem and the
fix; it does not apologise.

**The reconnect banner** is Blazor's own connection UI, restyled in library classes. It stays dark in
both variants by design — it appears when the circuit is gone, and a banner that changes colour with
the theme reads as part of the page rather than as something wrong with it. Six tokens, sitting one
family apart so "retrying" and "gave up" are not the same colour:

| State | Background | Border | Text |
|---|---|---|---|
| attempting | amber 900, 72% over slate 950 | amber 600 | amber 200 |
| failed | crimson 900, 72% over slate 950 | crimson 700 | crimson 400 |

The failed state deliberately lands on the danger family's own steps, a step darker than `--danger-solid` and the same as `--danger-fg`: a dead
circuit *is* danger-shaped, and borrowing the family rather than inventing one keeps a theme from
having to answer for it separately.

---

## 7. Accessibility

### 7.1 Conformance

Body and label pairs meet **WCAG 2.1 AA (4.5:1)**; icon-only and non-text tokens meet **3:1**. The
numbers are not tabled here, because they follow the main colours and would go stale: the Theme builder
measures every pair in both variants for any colours, and these tests hold the floors on every build:

- `ColourFormulaTests` drives random main colours through the stylesheet's formulas in both engines and
  holds every pair in `ColourPairs` — text, filled-label, tint, edge, ring and control-boundary pairs — to
  its floor in dark, light, colour-blind and high contrast.
- `TokenTierTests.A_near_floor_pair_still_clears_AA` re-measures the pairs closest to the floor.
- `TintedTextContrastTests` measures every badge's text on its own tint over `--bg`, `--card-bg` and a
  hovered row, and inline `code` on its tint, in every palette and built-in theme.
- `BrandTextContrastTests` measures every rule that paints in a brand colour against each surface the
  library paints, in both variants, for the built-in themes and generated ones.
- `PlaceholderContrastTests`, `ButtonEdgeContrastTests`, `ControlEdgeContrastTests` and
  `StateContrastTests` hold quiet text, a filled button's boundary and the control edges.

**Brand text takes `--brand-text`, and nothing else.** `--brand-soft` is the display strength — icon,
spinner arc, focus border, where 3:1 applies — and in the light variant it is the filled step, which says
nothing about reading it *as* text on the canvas. `--brand-text` is the role measured against the surface
it renders on: step 400 in dark and step 800 in light, whose luminance (§2.1) clears AA on the canvas and
on a brand tint over it for every hue.

**Quiet text is still text.** A placeholder, an empty editor's prompt, an unavailable stat's dash, a
muted series and a disabled drag handle take `--placeholder` or `--muted` — text roles — and never a
border step, which is only held to 3:1.

**A filled button's boundary is not its label.** `--brand-solid` carries white text and can sit under 3:1
against the dark card, so `.btn--brand.btn--solid` is edged in `--brand-edge`, the display strength;
`ButtonEdgeContrastTests` measures whichever of fill and edge stands out more, on every surface.

### 7.2 Colour-vision deficiency

`[data-cvd="1"]` swaps the **go** family to blue, so go-versus-danger reads as blue-versus-red.

The rebrand introduces a second collision the old palette did not have: under deuteranopia and
protanopia, **coral and crimson converge** — brand and danger both desaturate toward a similar warm
brown. The CVD block therefore also pushes danger colder and darker, so the pair separates on
lightness when hue is unavailable. Any theme whose brand and danger hues sit close together needs the
same treatment.

### 7.3 High contrast

`[data-contrast="more"]` and `prefers-contrast: more` remap borders to full strength, turn translucent
tints opaque, and lift muted text to body colour. Shadows are deliberately kept — once every surface
is the same lightness, they are the only remaining depth cue.

Brand text goes to ramp step 300 on dark and 900 on light — one step past each variant's own
`--brand-text` — and `--brand-tint` becomes opaque. A 14% tint over an unknown surface has an unknown
contrast, which is the one thing this mode cannot have.

### 7.4 Motion

`prefers-reduced-motion` is honoured. Setting the three `--motion-*` tokens to `0s` disables every
transition without touching a rule.

---

## 8. Verifying a theme

The catalogue's **Tokens** page reads values from the stylesheet the browser actually loaded, so it
is the fastest way to confirm a theme landed. The **Branding** page shows every theme × variant pair
side by side.

Three things worth checking on a new theme, in this order:

1. **`--on-solid` on `--brand-solid`** clears 4.5:1. It does for every main colour; it can fail only for a
   fill set by hand.
2. **`--brand-solid` against `--danger-solid`** are more than ~15° apart in OKLCH hue. If not, move danger.
3. **The near-floor pairs in §7.1** still pass. They hold for every main colour: `ColourFormulaTests`
   drives random colours through them in both engines.

The catalogue's **Theme builder** page takes the main colour of every family, shows what each works out to,
lets every other token an app may redefine be set for dark and light, and prints a `brand.css`
holding only what differs from the library. It measures the first two checks, and the text, label,
tint, edge and focus-ring pairs a change can break, in both variants.

---

## 9. Writing the words

The words on a screen follow these rules, in the library's examples and in an app built with it.

| Rule | Write | Not |
|---|---|---|
| Saving is **Save**. | Save | Update, Submit, OK |
| **Apply** is for a change that is not kept until something else confirms it — a filter, a preview. | Apply filters | Apply (for a saved setting) |
| A button label is a verb, or a verb and its object. | Delete order | Deletion, Yes |
| An empty state's headline says what to do. | Create your first order | No data |
| An error says what went wrong and how to fix it. | The file is over 10 MB. Choose a smaller file. | Invalid input |
| Status is never colour alone: pair it with an icon or a shape, and with text. | A green badge with a check and "Sent" | A green dot |
| Sentence case, everywhere — titles, buttons, labels, menu items. | Export all orders | Export All Orders |
| No "please", no apology. | Choose a date. | Please choose a date. Sorry, … |
| Numbers as digits. | 3 orders | three orders |
| Dates that cannot be read two ways: the month as a word, or ISO 8601. | 9 Nov 2026, 2026-11-09 | 09/11/26 |

- A confirmation's buttons repeat the action: **Delete order** and **Cancel**, never **Yes** and **No**.
- A label names the value, not the control: **Due date**, not **Select a due date**.
