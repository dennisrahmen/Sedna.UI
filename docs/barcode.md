# Barcode

A number or a short text as a barcode, for a scanner to read. A tier 3 surface — see
[surfaces.md](surfaces.md) — delivered **drawn**: Sedna.UI's own encoder draws the bars as an SVG, with no
engine behind it. The app writes the element, its name and the text under it. For an address, or for more
than about twenty characters, use a [QR code](qr.md).

## Markup

```html
<figure class="barcode-figure">
  <span class="barcode" data-barcode="PK-2026-004711" aria-label="Barcode of parcel PK-2026-004711"></span>
  <figcaption class="barcode-caption">PK-2026-004711</figcaption>
</figure>
```

| Attribute | Values |
|---|---|
| `data-barcode` | The text. Change it and the bars are drawn again |
| `data-barcode-type` | `code128` (the default) or `ean` |
| `data-barcode-eager` | Start at once rather than when the barcode comes within a screen of the viewport |
| `aria-label` | Required. The bars say nothing to a reader, so the name is the app's: say what the barcode is of |

The script writes `data-barcode-state` on the element: `ready`; `empty` when `data-barcode` is empty;
`invalid` when the type does not hold the text. An invalid barcode draws nothing and the console says so.
`role="img"` is added when the element has no role.

`.barcode-figure` stacks a barcode over its `.barcode-caption`, the text written out by the app. Always write
it: it is what is typed in when a scanner fails.

## The types

| Type | Holds |
|---|---|
| `code128` | Any ASCII text: a parcel, an order, a shelf, a serial number. The encoder picks the character sets that take the least room, so digits take half the room of letters |
| `ean` | The number of a product. Seven or eight digits are an EAN-8, twelve or thirteen an EAN-13; spaces and hyphens are ignored |

The last digit of an EAN checks the others. Leave it out and it is worked out; write it and it has to be
right, or the barcode is `invalid`. A UPC-A number is an EAN-13 with a `0` in front: write all thirteen digits.

## Size

| Class | Thinnest bar | Height |
|---|---|---|
| `.barcode--sm` | 1px | 2.5rem |
| `.barcode` | 2px | 4rem |
| `.barcode--lg` | 3px | 6rem |

`--barcode-module` sets the width of the thinnest bar and `--barcode-height` the height; the whole width
follows from the text. A barcode is never wider than its container: it gets narrower, down to where a scanner
no longer tells the bars apart, so give a long text room. For a label printer, set `--barcode-module` in
`mm` to what the scanner needs.

`--barcode-quiet` is the paper on either side in modules. A scanner needs it to find the ends, so do not
make it smaller.

## Colour

Dark bars on light paper in every theme, under forced colours and in print, because that is what a scanner
reads. `--barcode-ink` and `--barcode-paper` are the two colours. Keep the ink dark and the paper light, and
never use red bars: a laser scanner sees red as white.

## Lifecycle

`js-parts/49-barcode.js` registers `[data-barcode]` with the surface loader, which imports
`Sedna.UI.barcode.js` relative to the main script the first time a page shows one, and disposes one whose
element has gone. A page that never shows a barcode never downloads the encoder.

## Without the script

An empty light box. The caption under it is the alternative.
