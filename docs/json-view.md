# JSON viewer

A JSON document as a tree the reader opens and closes. A tier 3 surface — see [surfaces.md](surfaces.md) —
delivered **drawn**: the library reads the text and draws its rows, with no engine behind it. The app writes
the text, the frame, and the buttons. It shows JSON and does not edit it.

## Markup

```html
<div class="code-block">
  <div class="code-block-head">
    <span>order.json</span>
    <button class="code-block-copy" type="button" data-copy-target><span>Copy</span></button>
  </div>
  <div class="json-view" data-json-view data-json-view-label="Order ORD-4209">
    <pre>{ "number": "ORD-4209", "priority": 3, "lines": [{ "sku": "A-114", "count": 2 }] }</pre>
  </div>
</div>
```

The `<pre>` holds the document, escaped as any text in HTML is. It is what the copy button copies, and what
stays on the page without the script or when the text is not JSON. Change it and the tree is drawn again with
the reader's branches still open.

| Attribute | On | |
|---|---|---|
| `data-json-view-label` | the viewer | Required. The tree's name for a screen reader: what the document is |
| `data-json-view-open` | the viewer | How many levels start open: `1` by default, `all` for every one |
| `data-json-view-eager` | the viewer | Start at once rather than when it comes within a screen of the viewport |
| `data-json-view-action` | a button | `open` or `close`: opens or closes every branch of the viewer in the same `.code-block` |
| `data-json-view-frame` | a container | Where such a button finds its viewer when neither is in a `.code-block` |

The script writes `data-json-view-state` on the element: `ready`, `empty`, or `invalid` for a text that is not
JSON, which stays as it was written.

## What is shown

The text as it was written: a number with every digit, keys in their order, two equal keys both, a string with
its escapes. A closed or open branch says how many members it has, `{4}` for an object and `[12]` for an array.

Rows are drawn when their branch is first opened. A list of more than two hundred is drawn in ranges of a
hundred, and opening everything stops at two thousand rows and leaves the rest closed.

## The keyboard

One tab stop, and then the keys of every [`.tree`](https://www.sedna-ui.com/tree): the arrows move, open and
close, Home and End go to the ends, `*` opens the branches beside the row, and a letter goes to the next key
that starts with it. Opening and closing a branch sends the tree's own `sedna-tree-expand` and
`sedna-tree-collapse`, whose `item` is the branch's JSON Pointer, such as `/lines/0`.

## Look

| Token | |
|---|---|
| `--json-key`, `--json-string`, `--json-number`, `--json-boolean`, `--json-null` | The colours |
| `--json-view-height` | The most the tree is high before it scrolls inside; `none` by default |

It reads left to right in every language.
