# `barcode-parts/` — how the barcode module is authored

This directory **is** `wwwroot/js/Sedna.UI.barcode.js`, the ES module the barcode's front door
(`js-parts/49-barcode.js`) imports the first time a page shows a `[data-barcode]`. The module is generated
from it and must never be edited by hand.

```bash
build/bundle-js.sh            # regenerates Sedna.UI.js and every surface module
build/bundle-js.sh --check    # fail if any is out of date (CI runs this)
```

The reference for what the surface does — the markup, the types, the sizes — is `docs/barcode.md`; keep it in
step. The parts are concatenated into **one** module and share its top-level scope: no IIFE, no
`window.sednaUi` for an app, and only `99-exports.js` exports.

| Range | What lives there |
|---|---|
| `1x`, `2x` | an encoder each: a text in, the widths of its bars and spaces out, or `null`. No DOM |
| `50` | a barcode on the page: the SVG, watching its attributes, whole pixels, disposing |
| `99` | the exports |

## Rules

- **The standard, as written.** `BarcodeTests` reads every character and every pair of digits back with ZXing
  from the pixels on the page. A new type comes with the same test.
- **A number that is wrong draws nothing.** Never correct a check digit the app wrote.
- **No colour and no word of text.** `css-parts/62-barcode.css` paints the bars; the name and the text under
  them are the app's.
