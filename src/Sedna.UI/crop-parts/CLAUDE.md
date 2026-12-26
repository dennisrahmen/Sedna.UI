# `crop-parts/` — how the picture crop module is authored

This directory **is** `wwwroot/js/Sedna.UI.crop.js`, the ES module the picture crop's front door
(`js-parts/49-crop.js`) imports the first time a page shows a `[data-crop]`. The module is generated
from it and must never be edited by hand.

```bash
build/bundle-js.sh            # regenerates Sedna.UI.js and every surface module
build/bundle-js.sh --check    # fail if any is out of date (CI runs this)
```

The reference for what the surface does — the markup, the value, the keys, the states — is `docs/crop.md`;
keep it in step. The parts are concatenated into **one** module and share its top-level scope: no IIFE, no
`window.sednaUi`, and only `99-exports.js` exports.

| Range | What lives there |
|---|---|
| `1x` | the area — reading, writing, keeping its shape and its place in the picture. Numbers only, no DOM |
| `50` | a crop: the picture, the pointer, the keys, the buttons, the field, disposing |
| `99` | the exports |

## Rules

- **The field is the value**, in the picture's own pixels, never in the screen's. Never read a pixel of the
  picture and never write one: the app cuts it.
- **Everything a pointer can do, the keyboard and a button can do.** A new gesture comes with both.
- **No word of text.** The frame's name, the buttons and the announcement are the app's.
- **No colour.** The shade, the frame and the handles are painted by `css-parts/47-form-crop.css`.
