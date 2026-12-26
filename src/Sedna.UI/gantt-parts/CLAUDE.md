# `gantt-parts/` — how the Gantt chart's module is authored

This directory **is** `wwwroot/js/Sedna.UI.gantt.js`, the ES module the chart's front door
(`js-parts/49-gantt.js`) imports the first time a page shows a `[data-gantt]`. The module is generated
from it and must never be edited by hand.

```bash
build/bundle-js.sh            # regenerates Sedna.UI.js and every surface module
build/bundle-js.sh --check    # fail if any is out of date (CI runs this)
```

The reference for what the surface does is `docs/gantt.md`; keep it in step. The parts are concatenated
into **one** module and share its top-level scope: no IIFE, no `window.sednaUi`, and only `99-exports.js`
exports.

| Range | What lives there |
|---|---|
| `10` | days as numbers, and the units of each scale |
| `20` | the tasks read from the table, and what the reader changed and the app has not rendered yet |
| `30` | the drawing: head, grid, bars, links |
| `50` | editing by pointer, key and button, and the events |
| `60` | a chart on the page: watching the table, disposing |
| `99` | the exports |

## Rules

- **The table is the plan.** Nothing is written to a row: a change is an event, and the app's render is the truth.
- **A date is a whole day**, a number since 1970. No local time but to find today.
- **What a pointer does, a key does and a button does**, through `act` and `press`.
- **A box is measured with `boxOf` and a pointer is divided by `g.zoom`**, so a plan under a CSS zoom is exact.
- **A place along the axis is `inset-inline-start`**, and a pointer's or a scroll's way goes through `sideOf`.
- **No word of text** but the table's own and dates written by `Intl`; `textContent` only.
