# Rich-text editor

A document a reader writes with formatting — a note, a description, a message — edited in place and
posted as HTML. The editor is a tier 3 surface (see [surfaces.md](surfaces.md)): the app writes the
frame, the toolbar, the link and media forms and a `<textarea>` that holds the value; the library ships the
engine, [Quill](https://quilljs.com/) 2, and loads it the first time a page shows an editor.

## An editor

```html
<label for="note-value">Handover note</label>
<div class="editor" data-editor id="note">
  <div class="editor-toolbar" role="toolbar" aria-label="Formatting">
    <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="bold" aria-label="Bold"><i class="ri-bold"></i></button>
    <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="italic" aria-label="Italic"><i class="ri-italic"></i></button>
    <span class="editor-sep" role="separator"></span>
    <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="list" value="bullet" aria-label="Bulleted list"><i class="ri-list-unordered"></i></button>
  </div>
  <div class="editor-body prose" data-editor-body></div>
  <textarea id="note-value" name="note" data-editor-value hidden placeholder="What the next shift needs to know"></textarea>
</div>
```

- **`[data-editor]`** on the `.editor` frame. `data-editor-eager` starts it at once rather than when it
  scrolls within a screen of the viewport.
- **`[data-editor-body]`** — or the `.editor-body` — is where the document is edited. Put `.prose` on it
  so what is typed looks like what is later shown.
- **`textarea[data-editor-value]`** is the field. It holds the document as HTML: the editor loads from
  it, writes every change back to it, and a form posts it. Keep it `hidden`; without the script it shows
  in the frame instead, so the page still works. A change to a document longer than a few thousand
  characters is written once after a short pause in the typing, not at every key; the textarea holds the
  current document whenever anything reads it: when the focus leaves the editor, when a pointer or a click
  lands inside it, when a key with a modifier, or Enter, is pressed inside it, when its form is submitted or
  its `FormData` is built, when the page is hidden or left, when the handle's `state()` or `html()` is
  called, and when a script reads the textarea's `value`. `input` and `change` are sent after the write, as
  before. A timer or an autosave that reads the document reads it through the handle (`state()`, `html()`)
  or through the textarea's `value`, never from a copy kept beside it; a bound `@bind` value in C# is
  current after the `input` event has been sent, which a pause of up to 200 ms can delay.
- **`data-editor-state`** on the element says where it is: `loading`, `ready`, or `error` when the
  markup lacks a textarea or a body.

The editable element takes the textarea's label — its `aria-labelledby`, a `<label for>` pointing at
it, or its `aria-label` — and its `aria-describedby`, `placeholder`, `required`, `disabled` and
`readonly`, and follows them when they change.

## The toolbar

Any element inside the editor with `data-editor-format` or `data-editor-action` is a control. A
toolbar with `role="toolbar"` is one tab stop: the arrow keys, Home and End move between its buttons.

| Control | Does |
|---|---|
| `data-editor-format="bold"`, `italic`, `underline`, `strike`, `code` | Toggles the format on the selection; `aria-pressed` follows the text under the caret. |
| `data-editor-format="script" value="sub"` or `"super"` | Subscript, superscript. |
| `data-editor-format="header" value="2"` | A heading level, 1–6. On a `<select>`, the option chosen — `""` is a paragraph. |
| `data-editor-format="list" value="bullet"`, `"ordered"`, `"check"` | A list. Tab and Shift+Tab indent an item. |
| `data-editor-format="blockquote"`, `"code-block"` | A quote, a code block. |
| `data-editor-format="align" value="center"`, `"right"`, `"justify"` | Alignment; no value is the start edge. |
| `data-editor-format="link"` | Opens the link form. |
| `data-editor-format="image"`, `"video"` | Sends `sedna-editor-media`, then opens the media form. |
| `data-editor-action="undo"`, `"redo"` | Undo, redo — `disabled` while there is nothing to undo or redo. |
| `data-editor-action="indent"`, `"outdent"` | One level in or out. |
| `data-editor-action="clean"` | Removes the formatting from the selection. |
| `<input type="color" data-editor-format="color">`, `"background"` | The text colour, the highlight. Opt-in: a stored colour is kept only where the editor offers it. The value is the app's choice, and so is its legibility in both variants. |
| `data-editor-format="direction" value="rtl"` | Sets the block right to left; `aria-pressed` follows it. |
| `data-editor-action="rule"` | A horizontal rule at the caret, an `<hr>` in a line of its own, the caret on the line after it. An editor holds rules only when the toolbar offers this action, or `data-editor-formats` names `divider`. |
| `data-fullscreen` with `aria-controls` naming the editor | Full screen. Inside the toolbar it is one of its stops — the arrows reach it — though the editor does nothing for it; `.editor:fullscreen` gives the document the height the toolbar leaves. |
| `data-editor-action="table-insert"` | A two-by-two table at the caret; `disabled` inside a table. Any table action makes the editor take tables, and a stored table is kept. |
| `data-editor-action="table-row-above"`, `"table-row-below"`, `"table-column-before"`, `"table-column-after"`, `"table-row-delete"`, `"table-column-delete"`, `"table-delete"` | Changes the table the caret is in; `disabled` outside one. |

**The formats the editor accepts are the ones its toolbar offers.** What is pasted in is cut down to
them, so the document never holds what the reader could not have written. `data-editor-formats="bold
italic link"` on the editor names them instead, for keyboard shortcuts without a button.

A button pressed with the pointer leaves the focus and the selection in the document.

## The link form

The app's own form, written once inside the editor and opened at the text it is for:

```html
<div class="editor-link" data-editor-link hidden>
  <input class="form-input" type="url" data-editor-link-url aria-label="Address" placeholder="https://" />
  <button class="btn btn--sm" type="button" data-editor-link-save>Save</button>
  <button class="btn btn--ghost btn--sm" type="button" data-editor-link-remove>Remove</button>
</div>
```

It is filled with the address of the link under the caret, and **Remove** shows only then.
`data-editor-link-cancel` closes it. Enter saves, Escape closes, and a press outside it closes it.
With no text selected, the address is written as the link's text. Only `http`, `https`, `mailto`,
`tel` and `sms` addresses are kept; anything else is written as `about:blank`.

## The slash menu

The app's own `.menu`, written once inside the editor, which "/" opens at the caret — typed at the start
of a line or after a space — to turn the line into another block:

```html
<div class="menu editor-slash" data-editor-slash hidden aria-label="Turn the line into">
  <div class="menu-label">Turn into</div>
  <button class="menu-item" type="button" tabindex="-1" data-editor-block="paragraph"><i class="ri-text"></i><span>Text</span></button>
  <button class="menu-item" type="button" tabindex="-1" data-editor-block="header" value="2"><i class="ri-h-2"></i><span>Heading</span></button>
  <button class="menu-item" type="button" tabindex="-1" data-editor-block="list" value="bullet"><i class="ri-list-unordered"></i><span>Bulleted list</span></button>
  <button class="menu-item" type="button" tabindex="-1" data-editor-block="blockquote"><i class="ri-double-quotes-l"></i><span>Quote</span></button>
</div>
```

- **`data-editor-block`** names a block format and `value` its value, as a toolbar control does:
  `header` 1–6, `list` `bullet`, `ordered` or `check`, `blockquote`, `code-block`, `align`.
  `paragraph` takes every block format off the line.
- **The menu offers only what the editor accepts.** An item whose format the toolbar does not offer, and
  `data-editor-formats` does not name, is never shown.
- What follows the "/" filters the items, against an item's `data-label` or its text. A non-matching item
  is `hidden`, and every `.menu-label` and `.menu-sep` is hidden while anything is typed. Nothing
  matching, a space after the "/", the caret leaving the word, or the focus leaving the document closes it.
- The focus stays in the document, which points at the item marked `data-active` with
  `aria-activedescendant`. Up and Down move it; Enter or Tab removes the "/" and what was typed after it
  and turns the line into the item; Escape closes the menu until another "/" is typed. A press on an item
  does the same as Enter.
- It opens under the "/" and above it where the window has no room below, placed with a transform.
  Give the items `tabindex="-1"`: the menu is never a Tab stop.

A handle on a block's side, to drag it or open a menu of what to do with it, is not offered.

## Images and videos

An image sits in its line as `<img src alt>`; a video is a block of its own, `<video controls src>`,
which never plays by itself. Both are formats like any other: an editor holds them only when its
toolbar offers `data-editor-format="image"` or `"video"`, or `data-editor-formats` names them, and what
is pasted into one that does not is cut down without them. `width` and `height` are kept on both,
`alt` on an image, and `poster` and `aria-label` on a video; a video written with a `<source src>`
inside it is written back with `src`. A size is a whole number of pixels above zero, at most six
digits; any other size is dropped. A code block keeps its language (`data-language` on the `<pre>`) only as a name — letters, digits and
`+ # . _ -`, up to 32 — and is `plain` otherwise, and a table cell keeps its row (`data-row`) only as the
editor writes it.

**Only `http`, `https` and relative addresses are kept.** An image or a video from any other — a
`data:` image, a `javascript:` anything — is dropped from what is loaded or pasted. A file pasted or
dropped into the document is not inlined either: **uploading is the app's.** It puts the file where
it can be fetched and hands the editor the address, through its own form or a call.

### Pictures kept inline

A form with nowhere to upload to — a feedback dialog whose whole HTML goes out in one request — opts in
to keeping pictures in the document itself:

```html
<div class="editor" data-editor data-editor-inline-images data-editor-inline-max="2000000">…</div>
```

- A pasted or dropped picture is offered to the app first, as `sedna-editor-file`. One the app does not
  take is written into the document as a `data:` address, where the caret was.
- **Only PNG, JPEG, GIF and WebP**, never SVG. An `<img>` with a raster `data:` address is kept in the
  HTML the editor loads and in what is pasted; an SVG one is dropped.
- `data-editor-inline-max` is the cap per picture, in bytes, 2000000 if it is not given. A larger
  picture, or a file of another type, shows `[data-editor-file-notice]`.
- `insertImage` and the media form take a raster `data:` address too, under the same cap.
- The editor must take images (`data-editor-format="image"`, or `image` in `data-editor-formats`).
  Without the attribute, a `data:` address is dropped as before.
- A page with a Content Security Policy that names `img-src` adds `data:` to it, or the pictures do not
  show.
- **The pictures travel inside the value.** A Blazor Server app receives the textarea's value through
  its SignalR connection, which refuses a message over `HubOptions.MaximumReceiveMessageSize`, 32 KB
  unless the app sets it. A document with an inline picture over that size is not delivered to a bound
  field: raise the limit to hold the largest document and every picture's base64 (a third larger than the
  file), lower `data-editor-inline-max`, or upload the pictures and keep their addresses.

### The media form

The app's own form, written once inside the editor, which an image or video control opens at the caret:

```html
<div class="editor-media" data-editor-media hidden>
  <input class="form-input" type="url" data-editor-media-url aria-label="Address" placeholder="https://" />
  <input class="form-input" type="text" data-editor-media-alt data-editor-media-for="image" aria-label="What the image shows" />
  <input class="form-input" type="text" data-editor-media-alt data-editor-media-for="video" aria-label="What the video is about" />
  <input class="form-input" type="number" min="1" inputmode="numeric" data-editor-media-width aria-label="Width in pixels" placeholder="Width" />
  <input class="form-input" type="number" min="1" inputmode="numeric" data-editor-media-height aria-label="Height in pixels" placeholder="Height" />
  <button class="btn btn--sm" type="button" data-editor-media-save>Insert</button>
  <button class="btn btn--ghost btn--sm" type="button" data-editor-media-cancel>Cancel</button>
</div>
```

- `[data-editor-media-url]` takes the address, `[data-editor-media-alt]` the description — an image's
  `alt`, a video's `aria-label`.
- `data-editor-media-kind` on the form says which it is open for, `image` or `video`. An element inside
  it with `data-editor-media-for="image"` or `"video"` shows only for that kind, and a field marked so is
  the field for that kind.
- `[data-editor-media-width]` and `[data-editor-media-height]` take the size in pixels, as the `width`
  and `height` attributes of an image or a video. Both are optional and work like the other fields: one
  marked `data-editor-media-for` is the field for that kind. **Empty removes the attribute**, so the browser
  keeps the aspect ratio from the one that is left, or from the file. A value that is not a whole number
  above zero — `0`, `-5`, `12.5`, `50%` — marks its field `aria-invalid`, leaves the form open and takes the
  focus; typing in the field clears the mark.
- **A click on an image or a video in the document chooses it.** The editor selects it as one unit
  and sets `data-editor-selected` on it — drawn as an outline in `--focus-ring` — so the image or
  video control opens the form filled with it, size included, and Insert replaces that media rather
  than adding a second. A video's own controls keep their clicks, so click its frame; Shift+Arrow from
  the end of the line before a video, or the start of the line after it, chooses it from the keyboard,
  as the same keys select an image. Typing, a click elsewhere or moving the caret lets it go, and with
  nothing chosen the control opens an empty form for a new one. The attribute is on the document's
  element only: it is never part of the HTML the editor writes.
- A form with no size fields leaves the size of the media it replaces as it was.
- Enter inserts, Escape closes, and a press outside it closes it. An address the editor would not keep
  marks the address field `aria-invalid` and leaves the form open; an empty one closes it.

An upload belongs in the app's own markup: a file field or a dropzone in the form that, once the file
is stored, writes its address into `[data-editor-media-url]`.

### The bar on a chosen media

The app's own controls, written once inside the editor, which the editor shows above the image or video a
click chose and hides when it is let go:

```html
<div class="editor-media-bar" data-editor-media-bar role="toolbar" aria-label="Picture and video" hidden>
  <button class="btn btn--ghost btn--sm" type="button" data-editor-media-size="240">Small</button>
  <button class="btn btn--ghost btn--sm" type="button" data-editor-media-size="">Original</button>
  <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-media-align="start" aria-label="Float to the start"><i class="ri-align-left"></i></button>
  <button class="btn btn--ghost btn--sm" type="button" data-editor-media-edit>Edit</button>
  <button class="btn btn--ghost btn--sm" type="button" data-editor-media-remove>Remove</button>
</div>
```

| Control | Does |
|---|---|
| `data-editor-media-size="240"` | The width in pixels, the height cleared so the aspect ratio holds. `""` is the natural size: both cleared. |
| `data-editor-media-align="start"`, `"center"`, `"end"`, `""` | Sets `data-align` on the media; `""` removes it. |
| `data-editor-media-edit` | Opens the media form, filled with it. |
| `data-editor-media-remove` | Deletes it. |

- Size and align controls carry `aria-pressed` for what the media is now. An element marked
  `data-editor-media-for="image"` or `"video"` shows only for that kind.
- The bar is placed with a transform above the media — below it where the frame has no room above —
  follows a scroll of the document, and is on the dropdown rung of the z-index scale.
- Alt+F10 in the document goes to the bar while a media is chosen; the arrows, Home and End move between
  its controls and Escape comes back to the document with the media still chosen. A press with the pointer
  leaves the focus in the document. An editor without a bar chooses media all the same.

### How a picture sits

**`data-align` on the `<img>` or `<video>`**: `start`, `end` or `center`. An attribute rather than a class,
so the HTML stays plain and the editor's own; it is kept through paste and load, and any other value is
dropped. `.prose` styles it wherever the HTML is shown:

- `start` and `end` float a picture to that edge with the text beside it; the edges are logical, so a
  right-to-left document mirrors. Below 35rem the float stacks instead. A `.prose` that holds a float
  contains it.
- `center` makes an image or a video a centred block; on a video `start` and `end` keep it to that edge.

The classes the editor writes for alignment, direction and a paragraph's indent — `ql-align-*`,
`ql-direction-rtl`, `ql-indent-1` to `8` — are styled by `.prose` too.

### A file that is not taken

A file pasted or dropped into the document sends `sedna-editor-file`, and **the app takes it by
cancelling the event** — `@onsedna-editor-file:preventDefault` beside the handler, or `preventDefault()`
in a listener. So that a picture pasted into a field that takes none does not vanish without a word, write
the words once inside the editor:

```html
<p class="editor-notice form-warning" role="alert" data-editor-file-notice hidden>
  <i class="ri-image-line" aria-hidden="true"></i>
  <span>Pictures cannot be pasted here. Attach them to the order instead.</span>
</p>
```

- **`[data-editor-file-notice]`** is shown when a pasted or dropped file is not taken: the event was not
  cancelled, or the file is not an image or a video the editor knows — which sends no event at all. It
  hides again at the next change to the document, or when a later file is taken.
- `.editor-notice` makes it a strip at the foot of the frame; `.form-warning` gives it its colour and its
  icon. `role="alert"` has it read out when it shows.
- An editor without the notice behaves as before. The notice is the app's markup: the app may show or hide
  it itself — after an upload that failed, say.

### Your own dialog

Before the form opens, the editor sends `sedna-editor-media`, cancelable, with
`{ kind, src, alt, width, height }` — the image or video under the caret, its size in pixels or `null` for none,
or empty strings and nulls. An app that would rather open its own dialog
cancels it — the form stays shut, and an editor with no form needs nothing else — and answers with the
handle's `insertImage(url, alt, width, height)` or `insertVideo(url, label, width, height)`, or
`ISednaEditors.InsertImageAsync` and `InsertVideoAsync`. Each puts the media where the caret was, or in place
of the media it is on, and answers null, inserting nothing, when the address is not one the editor keeps, a size
is not a whole number of pixels above zero, or the editor does not take that kind.

The size is optional. **Left out — `undefined` in script, the overload without a size in C# — it is the
size of the media being replaced**, so an app that picks a new file for an image keeps the size it had.
Given as `null` or empty it is none: the attribute is removed.

```razor
<div class="editor" data-editor id="report" @onsedna-editor-media="PickImage" @onsedna-editor-media:preventDefault>
  …the toolbar, with data-editor-format="image"…
</div>

@code {
    private async Task PickImage(SednaEditorMediaEventArgs e)
    {
        var url = await UploadDialog.ShowAsync();   // the app's own
        if (url is not null) await Editors.InsertImageAsync("report", url, "The damaged pallet");
    }
}
```

## Markdown shortcuts

What a reader who knows Markdown types, turned into the format it names — for the formats the editor
accepts, and no others:

| Typed | Makes |
|---|---|
| `#` to `######` and a space, at the start of a line | A heading of that level |
| `>` and a space | A quote |
| `---` and Enter | A horizontal rule |
| ` ``` ` and Enter | A code block |
| `**x**`, `*x*`, `` `x` ``, `~~x~~` | Bold, italic, code, strike — when the closing mark is typed |

A list starts as Quill starts one: `- `, `1. ` or `[ ] `. Each shortcut is its own step in the history, so
Ctrl+Z puts back what was typed, and nothing happens inside a code block or a line of code. What follows the
shortcut is plain text.

## Mentions

"@" at the start of a line or after a space opens the app's own list of who can be named. The list is a
`.menu` written once inside the editor, named with `data-editor-mention`, with one `.menu-item` per person:

```html
<div class="menu editor-mention" data-editor-mention hidden aria-label="People">
  <button class="menu-item" type="button" tabindex="-1" data-mention-value="alex.fischer" data-label="Alex Fischer">
    <span class="avatar avatar--sm">AF</span><span>Alex Fischer</span>
  </button>
  <template data-editor-mention-item>
    <button class="menu-item" type="button" tabindex="-1"><span data-label></span><span data-note></span></button>
  </template>
</div>
```

- What follows the "@" filters the items with the palette's matcher against `data-label` or the text, and
  against `data-mention-value`. The focus stays in the document; Up and Down move `data-active`, Enter or
  Tab writes the mention, Escape closes the list until another "@" is typed, and a press on an item does
  the same as Enter. An address such as `alex@example.com` opens nothing.
- **A mention is written as `<data value="alex.fischer">@Alex Fischer</data>`**, followed by a space. `<data>`
  is the element HTML has for a machine-readable value; nothing else in an editor's document uses it, so it
  cannot be taken for another format. The value is the id the server resolves; `.prose data[value]` colours
  it. An editor holds mentions only when it has the list. It is kept through paste and load.
- **From a search of the app's own:** each time the word changes the editor sends `sedna-editor-mention`,
  cancelable, with `{ query }`. Cancel it — `@onsedna-editor-mention:preventDefault` — and answer with the
  handle's `mentions([{ value, label, note, icon }])`, or `ISednaEditors.SetMentionsAsync(id, mentions)`:
  one row per entry is cloned from the `<template data-editor-mention-item>`, its `data-label`, `data-note` and
  `data-icon` slots filled with text. The editor then shows every row it was given, in that order, and does
  not filter them.

## The length limit

`maxlength` on the textarea. The editor counts the characters of the document's text — `state().length`, not
the HTML — and cuts what is typed or pasted beyond it, marking the frame `aria-invalid="true"` until the next
change. A document the app sets with `set` or a bound value is its own: only what the reader types is held to
the limit. The counter is the app's markup, written from `sedna-editor-change`'s `length`.

## Not offered

- Drag handles on an image, and a bar the library draws: the bar and its size presets are the app's markup,
  written inside the editor (`docs/surfaces.md`, contract 2).
- Find and replace: the browser's own.

## The keyboard

| Keys | In the document |
|---|---|
| Ctrl+B, Ctrl+I, Ctrl+U | Bold, italic, underline — where the editor accepts them. |
| Ctrl+K | The link form. |
| Ctrl+Z, Ctrl+Y / Ctrl+Shift+Z | Undo, redo. |
| Tab, Shift+Tab | In a list or a code block, indent and outdent; elsewhere, leave the document as from a textarea. |
| Alt+F10 | To the toolbar — to the bar, while an image or a video is chosen. Escape there comes back. |
| Click on an image or a video; Shift+Arrow towards a video | Chooses it: the image or video control, and the bar, then change that media. |
| Shortcuts such as `# `, `---` + Enter, `**x**` | Markdown while typing; Ctrl+Z takes one back. |
| @ | After a space or at the start of a line, the mention list, if the editor has one. |
| / | At the start of a line or after a space, the slash menu, if the editor has one. Up, Down, Enter, Tab and Escape then belong to it. |

Cmd replaces Ctrl on macOS.

## The value

The textarea is the field, so everything that reads a field reads the editor:

- **A form posts it** under the textarea's `name` — with or without the script.
- **Blazor binds it** with `@bind`, like any textarea: the editor sends the textarea's `input` at each
  change and `change` when it loses the focus after one, so `@bind` and `@bind:event="oninput"` both
  work. A value the app writes — a bound field changed in C# — is loaded into the editor.
- **A form reset** puts the document back.
- **`required`** is held by the editor: an empty one stops the submit, is marked `aria-invalid` and takes
  the focus. Like the browser's own check it is skipped for a `novalidate` form, a `formnovalidate`
  button, and a disabled or read-only field.

The HTML written is the editor's own: lists as `<ul>` and `<ol>`, headings, paragraphs, links — written with
`target="_blank"` and `rel="noopener noreferrer"` — images, videos, rules, mentions, and only
the formats the editor accepts. A value loaded from the textarea is cut down the same way.

### What the server must still do

The editor's cleaning runs in the browser, and a request does not have to come from the editor. **Clean the
HTML on the server before it is stored or shown**, with a maintained sanitiser and a list of what is
allowed:

- elements: `p`, `br`, `h1`–`h6`, `ul`, `ol`, `li`, `blockquote`, `pre`, `strong`, `em`, `u`, `s`, `code`,
  `sub`, `sup`, `a`, `span`, `img`, `video`, `hr`, `table`, `tbody`, `tr`, `td`, `data` — fewer when the
  toolbar offers fewer;
- addresses: `http`, `https` and relative ones in `href`, `src` and `poster`; `data:image/png`, `jpeg`,
  `gif` and `webp` in an `img` only with `data-editor-inline-images`;
- no attribute that starts with `on`, and no `style` beyond `color`, `background-color` and `text-align`.

Show it with `(MarkupString)` only after that, and send a Content-Security-Policy without
`'unsafe-inline'` for scripts.

**CVE-2025-15056.** Scanners report the Quill the library carries, 2.0.3, for cross-site scripting in its
HTML export: Quill writes the text of a formula and the address of a framed video into the HTML unescaped.
No fixed version is published. The editor does not take that path: it accepts no formula, whatever
`data-editor-formats` names, and its video is a format of its own, which the browser writes out escaped.
The tests load, paste and read back documents written for it. An app that registers formats of its own
with Quill has to escape what they write.

## Events

Bubbling from the `[data-editor]` element, with plain data in `detail`:

| Event | Detail |
|---|---|
| `sedna-editor-ready` | `{ html, text, length, isEmpty }`, once the document has loaded. |
| `sedna-editor-change` | The same, after each change. |
| `sedna-editor-media` | `{ kind, src, alt, width, height }`, cancelable, before the media form opens. `width` and `height` are numbers, or `null` for none and for a value that is not a number of pixels. |
| `sedna-editor-mention` | `{ query }`, cancelable, while the mention list is open and its word changes. Cancel it and answer with `mentions([...])`. |
| `sedna-editor-file` | `{ files: [{ id, name, type, size }], index }`, cancelable, when an image or a video is pasted or dropped. Nothing is inserted: read each file by its `id`, upload it, and answer with `insertImage` or `insertVideo`. Cancel it to say the app took them; otherwise `[data-editor-file-notice]` shows. |

From Razor, with `@using Sedna.UI`: `@onsedna-editor-ready` and `@onsedna-editor-change`, each a
`SednaEditorEventArgs`; `@onsedna-editor-media`, a `SednaEditorMediaEventArgs` —
`@onsedna-editor-media:preventDefault` cancels it; `@onsedna-editor-mention`, a `SednaEditorMentionEventArgs` — `@onsedna-editor-mention:preventDefault` says the app fills the list; and `@onsedna-editor-file`, a
`SednaEditorFileEventArgs` — `@onsedna-editor-file:preventDefault` says the app took the files.

## Script

`sednaUi.editor.get(el or id)` resolves the handle, starting the editor if need be.

| Member | |
|---|---|
| `state()` | `{ html, text, length, isEmpty }`. |
| `html()` | The document as HTML. |
| `set(html)` | Replaces the document, as a paste would; the textarea follows with its events. |
| `insert(text)` | Types text at the caret, or at the end. |
| `insertImage(url, alt, width, height)` | An image at the caret, or in place of the one it is on; `width` and `height` in pixels, `null` for none, left out to keep the replaced image's. Null when it is not kept. |
| `insertVideo(url, label, width, height)` | A video, the same way. |
| `mentions(list)` | The mention list's rows — `[{ value, label, note, icon }]` — cloned from its template; how many were made. |
| `file(id)` | A pasted or dropped file, as a `File`, by the id its `sedna-editor-file` named; null once the editor has let it go — it keeps the last few. |
| `focus()` | Puts the focus in the document. |
| `enable(on)` | Lets the reader edit, or stops them — by the textarea's `disabled`. |
| `quill` | The engine. Quill's own API, not versioned by Sedna.UI. |
| `destroy()` | Takes the editor down; the textarea is left as it is. |

`sednaUi.editor.init(root)` starts every editor in `root` at once.

## C#

`ISednaEditors`, registered by `AddSednaUi()`, by the editor element's id:

| Method | |
|---|---|
| `GetStateAsync(id)` | A `SednaEditorState` — `Html`, `Text`, `Length`, `IsEmpty` — or null when there is no such editor. |
| `SetHtmlAsync(id, html)` | Replaces the document. |
| `InsertTextAsync(id, text)` | Types text at the caret. |
| `InsertImageAsync(id, url, alt)` | An image at the caret, keeping the size of the one it replaces; null when it is not kept. |
| `InsertImageAsync(id, url, alt, width, height)` | The same with a size in pixels, an `int?` each — `null` for none. |
| `InsertVideoAsync(id, url, label)` | A video at the caret; null when it is not kept. |
| `InsertVideoAsync(id, url, label, width, height)` | The same with a size. |
| `SetMentionsAsync(id, mentions)` | The mention list's rows, from `SednaMention(Value, Label, Note, Icon)` entries: how many were made — 0 for an editor with no list or template — or null when there is no such editor. |
| `OpenFileAsync(id, fileId)` | A pasted or dropped file as an `IJSStreamReference` — `OpenReadStream(maxAllowedSize)` reads it — or null. |
| `FocusAsync(id)` | Puts the focus in the document. |
| `SetEnabledAsync(id, enabled)` | Lets the reader edit, or stops them. |

The value itself needs none of these: bind the textarea.

```razor
<div class="editor" data-editor id="note">
  …the toolbar…
  <div class="editor-body prose" data-editor-body></div>
  <textarea data-editor-value hidden aria-label="Note" @bind="Note"></textarea>
</div>
```

## Engine

Quill 2.0.3, vendored into `wwwroot/lib/quill/` by `build/vendor-quill.sh` with the licences of what
its build bundles; see `THIRD-PARTY-NOTICES.md`. Quill's own toolbar, themes and stylesheet are not
used: the toolbar is the app's, and `44-rich-text.css` dresses the document Quill writes.
