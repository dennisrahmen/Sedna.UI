# Picture crop

Choosing the part of a picture that is kept: a frame over the picture, moved and resized with a mouse, a
finger, a pen, the keyboard or buttons, and posted as numbers. A tier 3 surface — see
[surfaces.md](surfaces.md) — delivered **drawn**: the library's own module draws the shade and the handles,
with no engine behind it. The app writes the picture, the frame and its name, the buttons and the field, and
**the app cuts the picture**: the library never reads a pixel of it.

## Markup

```html
<div class="form-crop form-crop--round" data-crop data-crop-ratio="1" data-crop-min="256">
  <div class="form-crop-stage" data-crop-stage>
    <img src="/uploads/portrait.jpg" alt="The picture you chose">
    <div class="form-crop-frame" data-crop-frame aria-label="Part of the picture that is kept" aria-describedby="crop-hint"></div>
  </div>
  <input type="hidden" name="area" data-crop-value>
  <div class="form-crop-actions" role="group" aria-label="Change the part that is kept">
    <button class="btn btn--icon btn--sm" type="button" data-crop-action="smaller" aria-label="Smaller"><i class="ri-subtract-line"></i></button>
    <button class="btn btn--icon btn--sm" type="button" data-crop-action="larger" aria-label="Larger"><i class="ri-add-line"></i></button>
    <button class="btn btn--sm" type="button" data-crop-action="reset">Start again</button>
  </div>
  <p class="form-hint" id="crop-hint">Arrow keys move the frame. Shift and an arrow key resize it.</p>
  <p class="visually-hidden" role="status" data-crop-announce="{width} by {height} pixels, {x} from the left, {y} from the top."></p>
</div>
```

| Attribute | On | Does |
|---|---|---|
| `data-crop` | the `.form-crop` | Starts a crop on it |
| `data-crop-ratio` | the same element | The shape, width to height: `1`, `16/9`, `4:3`. Without it any shape. Followed when it changes |
| `data-crop-min` | the same element | The smallest side, in the picture's pixels. Followed when it changes |
| `data-crop-eager` | the same element | Start at once rather than when it comes within a screen of the viewport |
| `data-crop-stage` | the `.form-crop-stage` | Holds the `<img>` and the frame, and nothing else |
| `data-crop-frame` | the `.form-crop-frame` | The frame. Given `role="application"` and a tab stop; its name is the app's |
| `data-crop-value` | an `<input>` or `<textarea>` | The field: the area, what the form posts |
| `data-crop-action` | a button | One step: `left`, `right`, `up`, `down`, `larger`, `smaller`, `wider`, `narrower`, `taller`, `shorter`, or `reset` |
| `data-crop-announce` | a `role="status"` element | The app's sentence, written into the element after each change. `{x}`, `{y}`, `{width}` and `{height}` are filled in |

`.form-crop--round` draws the frame as a circle, for a picture that is shown round. The area is still the
square around it. The script writes `data-crop-state` on the `.form-crop`: `ready` once the picture has
loaded, `error` when it could not be, or when the markup lacks a part.

## The value

**The field is the value**: `x,y,width,height` in whole pixels of the picture itself, from its top left
corner — `320,40,640,640` — so it is the same on every screen. It is written once the picture has loaded,
with the largest area of the shape, and then with `input` while a key is held and `input` and `change` when a
change is finished, so a form posts it and `@bind` reads it in Blazor. An area the app put in the field is
shown instead, brought inside the picture and to the shape. A value written from outside is shown, and a form
reset is followed. Another picture in the same `<img>` starts afresh, unless the field was given an area for it.

Cut the picture on the server, from the file the reader uploaded:

- **Check the numbers.** They come from a browser: read four integers and keep them inside the picture.
- **Turn the picture upright first.** The area is measured on the picture as it is shown, and a phone's photo
  is often stored on its side with a note (EXIF orientation) saying so.

## Keys and pointer

| Input | Does |
|---|---|
| Press on the frame and move | Moves it |
| Press on a handle and move | Resizes it; the corner or side across from it stays. A fixed shape has corner handles only |
| Arrow keys | Move the frame |
| Shift and an arrow key | Resize it from its top left corner. With a fixed shape both sides follow |
| <kbd>+</kbd> and <kbd>−</kbd> | Resize it about its middle |

**Write buttons too**: at least `larger`, `smaller` and the four directions where the reader may be unable to
drag or to use a keyboard, as with a screen reader on a phone or voice control. A finger outside the frame
scrolls the page.

## States

- **Disabled** and **read-only** are the field's own attributes. The area is shown and nothing can be
  changed; a disabled field is not posted.
- **Without the script**, and when the picture cannot be loaded, there is no frame and the field is as the app
  left it. Keep the whole picture when the field is empty.

## Tokens

| Token | Default | Is |
|---|---|---|
| `--crop-height` | `26rem` | The tallest the picture is shown |
| `--crop-shade` | `var(--media-scrim)` | What lies over the part that is not kept |
| `--crop-line` | `var(--on-media)` | The frame's line and its handles |
| `--crop-handle` | `1.5rem`, `2rem` under a finger | The area a handle is held by |

## Lifecycle

`js-parts/49-crop.js` registers `[data-crop]` with the surface loader, which imports `Sedna.UI.crop.js`
relative to the main script the first time a page shows one, starts each as it comes within a screen of the
viewport, and disposes one whose element has gone. On a prerendered Blazor page it waits for the interactive
render, as every surface does.
