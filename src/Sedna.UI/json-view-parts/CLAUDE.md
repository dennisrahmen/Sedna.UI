# `json-view-parts/` — how the JSON viewer's module is authored

This directory **is** `wwwroot/js/Sedna.UI.json-view.js`, the ES module the viewer's front door
(`js-parts/49-json-view.js`) imports the first time a page shows a `[data-json-view]`. The module is generated
from it and must never be edited by hand.

```bash
build/bundle-js.sh            # regenerates Sedna.UI.js and every surface module
build/bundle-js.sh --check    # fail if any is out of date (CI runs this)
```

The reference for what the surface does is `docs/json-view.md`; keep it in step. The parts are concatenated
into **one** module and share its top-level scope: no IIFE, no `window.sednaUi`, and only `99-exports.js`
exports.

| Range | What lives there |
|---|---|
| `10` | the text as nodes, and a long list in ranges. No DOM |
| `50` | a viewer on the page: its rows, opening and closing, watching the text, disposing |
| `99` | the exports |

## Rules

- **What is shown is what was written.** Never show a parsed value: numbers are rounded and keys move.
- **The keyboard is the tree's.** Rows are `.tree` markup and `js-parts/22-tree.js` drives them; nothing here
  listens for a key.
- **Rows are drawn when they are opened**, and a long list in ranges, so a large document costs what is seen of it.
- **No word of text** but the data's own, and `textContent` only.
