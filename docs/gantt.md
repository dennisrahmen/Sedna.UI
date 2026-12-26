# Gantt chart

A plan: tasks as bars over days, with what waits for what. A tier 3 surface — see [surfaces.md](surfaces.md) —
delivered **drawn**: the library reads the app's table and draws the chart beside it, with no engine behind it.
The app writes the table, the buttons and the words, and saves what the reader changes.

## Markup

```html
<div class="gantt" data-gantt data-gantt-label="Warehouse move" data-gantt-scale="week">
  <table class="table" aria-label="Warehouse move">
    <thead><tr><th scope="col">Task</th><th scope="col">Dates</th></tr></thead>
    <tbody>
      <tr data-gantt-task="racks" data-gantt-start="2026-03-06" data-gantt-end="2026-03-13"
          data-gantt-progress="45" data-gantt-after="count">
        <th scope="row">Set up the racks</th><td>6 to 13 March</td>
      </tr>
    </tbody>
  </table>
</div>
```

The table is the plan. It stays beside the chart, is what a screen reader reads, and shows alone without the
script. A bar's name is its row's text. A row that is hidden, or has no start, has no bar.

| On the row | |
|---|---|
| `data-gantt-task` | Required. The task's id, unique in the plan and without spaces |
| `data-gantt-start` | Required. The first day, as `2026-03-06` |
| `data-gantt-end` | The last day; the first day when it is missing |
| `data-gantt-progress` | How much is done, `0` to `100` |
| `data-gantt-after` | The tasks it waits for, apart by spaces. A link is drawn as late when this task starts before one of them has ended |
| `data-gantt-kind` | `milestone` for a single day, `group` for a stretch over other tasks, whose days the app works out |
| `data-gantt-tone` | `brand`, `go`, `warn`, `danger`, `info`, `secret`, `cyan`, `orange` or `teal` |
| `data-gantt-locked` | The reader cannot move, resize or progress this task. A group never can be |

| On the element | |
|---|---|
| `data-gantt-label` | Required. The plan's name for a screen reader |
| `data-gantt-scale` | `day`, `week` (the default) or `month` |
| `data-gantt-edit` | The reader may change the plan |
| `data-gantt-from`, `data-gantt-to` | Days the chart reaches at least; otherwise a week round the tasks |
| `data-gantt-today` | Today, where the app's day is not the browser's |
| `data-gantt-off` | The weekdays shaded as free, `0` for Sunday to `6` for Saturday: `6 0` by default, empty for none |
| `data-gantt-eager` | Start at once rather than when it comes within a screen of the viewport |

Days are whole days, with no time of day. The script writes `data-gantt-state` on the element: `ready`, `empty`
for a table without tasks, or `error` without a table.

## Editing

With `data-gantt-edit`, on the bar that has the focus — a finger chooses a bar by a tap first:

| | Pointer | Key |
|---|---|---|
| Another task | press it | Up, Down, Home, End |
| Other days | drag the bar | Left, Right |
| Longer or shorter | drag an end | Shift with Left or Right: the last day |
| How much is done | drag the handle under the bar | `+`, `-` |
| Link | drag the ring after the bar to the task that waits | `L`, then Up or Down to that task and Enter |
| Give up | | Escape |

Linking two tasks that are linked takes the link away. A link that would close a circle is refused. Moving a
task moves no other: that is the app's rule to have, and it renders the rows it moved.

A button with `data-gantt-action` inside the same `data-gantt-frame` does one step to the task last chosen:
`earlier`, `later`, `shorter`, `longer`, `more`, `less`, `link` or `today`. Write the ones the plan needs, so that
nobody has to drag.

## Events

They bubble from the element, and Blazor binds them with their data.

| Event | Arguments | |
|---|---|---|
| `sedna-gantt-change` | `SednaGanttChangeEventArgs` | `Task`, `Start`, `End`, `Progress`: all the task's values after the change |
| `sedna-gantt-link` | `SednaGanttLinkEventArgs` | `From`, `To`, and `Linked`, false when the link was taken away |
| `sedna-gantt-select` | `SednaGanttSelectEventArgs` | `Task`: a bar was pressed, or Enter on it |

The chart writes nothing to the table. It shows a change for three seconds, or until the app renders that row:
render the values to keep, which may be others. A change that is not rendered goes back.

An element with `data-gantt-announce` in the frame is filled after a change, for a reader who cannot see the
bar move: write the sentence with `{task}`, `{start}`, `{end}` and `{progress}`. `data-gantt-announce-link` and
`data-gantt-announce-unlink` take `{from}` and `{to}`. Give each `role="status"`.

## Look

| Token | |
|---|---|
| `--gantt-day` | How wide a day is. Each scale has its own; set inline, it holds for all |
| `--gantt-head` | How high the head is |
| `--gantt-bar`, `--gantt-bar-tint`, `--gantt-bar-edge` | A bar without a tone: what is done, what is left, and its edge |
| `--gantt-height` | The most the plan is high before it scrolls inside; `none` by default |

`.gantt--flush` takes the plan's own frame away, for one that fills a card.

On a page written from right to left the days run from right to left. Months are written in the page's language.
