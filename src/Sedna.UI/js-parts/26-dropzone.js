/* ── Dropzone, delegated ─────────────────────────────────────────────────────
   Opt-in wiring for .dropzone, because there is no CSS pseudo-class for "something
   is being dragged over me" and it is the same fifteen lines in every app:

     <label class="dropzone" data-dropzone>
       <i class="ri-upload-cloud-2-line"></i>
       <span>Drop files here, or click to choose</span>
       <input type="file" multiple hidden />
     </label>

   Two things here are easy to get wrong, so they are done once.

   First, `dragleave` fires when the pointer moves onto a CHILD of the zone, so an
   "add on enter, remove on leave" pair flickers and then sticks in the wrong state as
   soon as the zone has an icon and a label inside it. The fix is a depth counter, held
   on the element so two zones on a page cannot confuse each other.

   Second, `dragover` MUST have its default prevented or the browser refuses the
   drop and then navigates to the dropped file — losing the page, which is a
   spectacular failure for a form.

   On drop the files are put into the zone's own <input type="file"> and a bubbling
   `change` event is dispatched, so the app's existing handler — including Blazor's
   InputFile — sees a dropped file exactly as it sees a chosen one, and there is
   nothing extra to bind. Nothing here calls into .NET.

   A disabled input takes nothing, as when a file is dropped on it directly, and its zone does
   not light up; nor does a zone for a drag with no files in it. `accept` is not checked, which
   is the browser's own rule for a drop: the app gets the file and says why it refuses it.

   Delegated from document, so a zone rendered by a later render works unwired.

   ── Folders, and where a file landed ──
   The browser hands a folder over as one file of no bytes that cannot be read, so it is never delivered
   as one. With `data-dropzone-folders` on the zone the files in it, at any depth, are delivered in
   its place; without, it is left out. Before the `change`, on the zone, bubbling:

     sedna-dropzone   { target, paths, folders, taken }

   `paths` has the path of every file delivered, in the order of `input.files`, "week-38/labels.pdf" for
   one that came in a folder; `folders` the names of the folders dropped, and `taken` is false when they
   were left out, which is the app's to say. Then no `change` follows when nothing else was dropped.

   `target` is where in the page it landed: an element with `data-dropzone-target="week-38"`, a folder's
   row or a branch of a tree, names a place inside the page's own target. The one under the pointer
   carries `data-dropzone-over`, the event is sent on it, and `target` is its value, or null. Write the
   overlay as `.dropzone--frame` then, which leaves the page in sight.

   ── The whole page as the target ──
   `data-dropzone="page"` marks the app's own overlay, written once in the page:

     <div class="dropzone dropzone--page" data-dropzone="page" data-dropzone-input="attach" aria-hidden="true">
       <i class="ri-upload-cloud-2-line"></i>
       <span>Drop to attach to the order</span>
     </div>

   While files are dragged over the window the overlay carries `.dropzone--over`, which
   is what shows it; leaving the window, a drop, the end of the drag or Escape takes it
   away. Only a drag carrying files counts, so a row dragged inside the page never shows
   it. A drop anywhere is delivered as a zone delivers one — to the input whose id
   `data-dropzone-input` names, else the overlay's own `input[type=file]` — except a
   drop on an ordinary zone, which keeps its own. The overlay takes no pointer, so the
   zones under it keep their highlight. The first one in the document is the target.
   ─────────────────────────────────────────────────────────────────────────── */
(function (ui) {

    var DEPTH = '_drDropDepth';
    var OVER = 'dropzone--over';

    function zoneOf(target) {
        return target instanceof Element ? target.closest('.dropzone[data-dropzone]:not([data-dropzone="page"])') : null;
    }

    // The page's own target, and whether a drag carries files at all.
    function pageZone() { return document.querySelector('[data-dropzone="page"]'); }

    function carriesFiles(e) {
        var types = e.dataTransfer && e.dataTransfer.types;
        if (!types) return false;
        for (var i = 0; i < types.length; i++) if (types[i] === 'Files') return true;
        return false;
    }

    // Whether a drag could end in this input. A zone with none is the app's to handle.
    function takes(input) { return !input || !input.matches(':disabled'); }

    var pageDepth = 0;

    function setPage(on) {
        var page = pageZone();
        if (!on) { pageDepth = 0; setPlace(null); }
        if (page) page.classList.toggle(OVER, on);
    }

    // Files into an input, and the `change` the app already listens for.
    function deliver(input, list) {
        if (!input || !takes(input) || !list || !list.length) return;
        // Assigning a FileList is only possible through DataTransfer, so the list is rebuilt.
        var transfer = new DataTransfer();
        var many = input.multiple ? list.length : Math.min(1, list.length);
        for (var i = 0; i < many; i++) transfer.items.add(list[i]);
        input.files = transfer.files;

        // Bubbling, so a delegated handler and Blazor's InputFile both see it. The
        // app's change handler is the one place that knows what a file means here.
        input.dispatchEvent(new Event('change', { bubbles: true }));
    }

    function pageInput(page) {
        var id = page.getAttribute('data-dropzone-input');
        var named = id ? document.getElementById(id) : null;
        return named && named.matches('input[type="file"]') ? named : page.querySelector('input[type="file"]');
    }

    /* What was dropped: its files with their paths, and the folders among it. The entries are
       only there while the event is, so they are asked for at once; a folder is read after. */
    function dropped(transfer, folders) {
        var files = Array.from(transfer.files), paths = files.map(function (f) { return f.name; }), names = [];
        var entries = Array.from(transfer.items || []).filter(function (i) { return i.kind === 'file'; })
            .map(function (i) { return i.webkitGetAsEntry ? i.webkitGetAsEntry() : null; });
        if (!entries.some(function (e) { return e && e.isDirectory; }))
            return { now: true, files: files, paths: paths, folders: names };

        // One entry per file, in the same order.
        var parts = entries.map(function (entry, i) {
            if (!entry || !entry.isDirectory) return Promise.resolve(files[i] ? [{ file: files[i], path: files[i].name }] : []);
            names.push(entry.name);
            return folders ? read(entry, '') : Promise.resolve([]);
        });
        return {
            folders: names,
            then: function (done) {
                Promise.all(parts).then(function (lists) {
                    var all = [].concat.apply([], lists);
                    done(all.map(function (x) { return x.file; }), all.map(function (x) { return x.path; }));
                });
            }
        };
    }

    /* Every file under an entry. What the browser refuses to read is left out. */
    function read(entry, under) {
        var path = under + entry.name;
        if (entry.isFile) return new Promise(function (resolve) {
            entry.file(function (f) { resolve([{ file: f, path: path }]); }, function () { resolve([]); });
        });
        var reader = entry.createReader(), found = [];
        return new Promise(function (resolve) {
            // A hundred at a time, until it hands over none.
            (function more() {
                reader.readEntries(function (batch) {
                    if (batch.length) { found = found.concat(Array.from(batch)); more(); }
                    else resolve(found);
                }, function () { resolve(found); });
            })();
        }).then(function (list) {
            return Promise.all(list.map(function (e) { return read(e, path + '/'); }));
        }).then(function (lists) { return [].concat.apply([], lists); });
    }

    /* Says what was dropped, on the zone or the place in the page, and hands the files over. */
    function take(zone, place, input, transfer) {
        if (!transfer || (input && !takes(input))) return;
        var folders = zone.hasAttribute('data-dropzone-folders');
        var what = dropped(transfer, folders);
        function done(files, paths) {
            if (input && !input.multiple) { files = files.slice(0, 1); paths = paths.slice(0, 1); }
            (place && place.isConnected ? place : zone).dispatchEvent(new CustomEvent('sedna-dropzone', {
                bubbles: true, composed: true,
                detail: {
                    target: place ? place.getAttribute('data-dropzone-target') : null,
                    paths: paths, folders: what.folders, taken: folders || !what.folders.length
                }
            }));
            deliver(input, files);
        }
        if (what.now) done(what.files, what.paths);
        else what.then(done);
    }

    /* The place in the page under the pointer. */
    var place = null;
    function setPlace(el) {
        if (el === place) return;
        if (place) place.removeAttribute('data-dropzone-over');
        place = el;
        if (el) el.setAttribute('data-dropzone-over', '');
    }
    function placeOf(target) { return target instanceof Element ? target.closest('[data-dropzone-target]') : null; }

    function zoneInput(zone) { return zone.querySelector('input[type="file"]'); }

    // Cancelled whether the files are wanted or not: otherwise the browser opens the file,
    // replacing the page. `none` is the refusal the reader sees, and no drop follows it.
    function over(e, input) {
        e.preventDefault();
        if (e.dataTransfer) e.dataTransfer.dropEffect = takes(input) ? 'copy' : 'none';
    }

    function setOver(zone, on) {
        zone.classList.toggle(OVER, on);
        if (!on) zone[DEPTH] = 0;
    }

    ui.dropzone = {
        // Clears the highlight on every zone. An app calls this if it tears a zone
        // down mid-drag, when no dragleave or drop will ever arrive.
        reset: function () {
            var zones = document.querySelectorAll('.dropzone.' + OVER);
            for (var i = 0; i < zones.length; i++) setOver(zones[i], false);
            pageDepth = 0;
            setPlace(null);
        }
    };

    document.addEventListener('dragenter', function (e) {
        var zone = zoneOf(e.target);
        if (!zone || !carriesFiles(e)) return;
        e.preventDefault();
        if (!takes(zoneInput(zone))) return;
        zone[DEPTH] = (zone[DEPTH] || 0) + 1;
        zone.classList.add(OVER);
    });

    document.addEventListener('dragover', function (e) {
        var zone = zoneOf(e.target);
        if (zone && carriesFiles(e)) over(e, zoneInput(zone));
    });

    document.addEventListener('dragleave', function (e) {
        var zone = zoneOf(e.target);
        if (!zone || !carriesFiles(e)) return;
        zone[DEPTH] = (zone[DEPTH] || 1) - 1;
        if (zone[DEPTH] <= 0) setOver(zone, false);
    });

    document.addEventListener('drop', function (e) {
        var zone = zoneOf(e.target);
        if (!zone || !carriesFiles(e)) return;
        e.preventDefault();
        setOver(zone, false);
        take(zone, null, zoneInput(zone), e.dataTransfer);
    });

    /* ── The page ─────────────────────────────────────────────────────────────
       The same depth count, held for the document: entering a child fires before
       leaving its parent, so the count stays above zero while the pointer is anywhere
       in the window and reaches zero when it leaves or the drag is called off. */
    document.addEventListener('dragenter', function (e) {
        var page = pageZone();
        if (!page || !carriesFiles(e)) return;
        e.preventDefault();
        if (!takes(pageInput(page))) return;
        pageDepth++;
        setPage(true);
    });

    document.addEventListener('dragover', function (e) {
        var page = pageZone();
        if (!page || !carriesFiles(e)) return;
        if (zoneOf(e.target)) { setPlace(null); return; }
        var input = pageInput(page);
        over(e, input);
        if (takes(input)) { setPage(true); setPlace(placeOf(e.target)); }
    });

    document.addEventListener('dragleave', function (e) {
        if (!pageZone() || !carriesFiles(e)) return;
        pageDepth--;
        if (pageDepth <= 0) setPage(false);
    });

    document.addEventListener('drop', function (e) {
        var page = pageZone();
        if (!page || !carriesFiles(e)) return;
        var at = placeOf(e.target);
        setPage(false);
        if (zoneOf(e.target)) return;    // an ordinary zone took it
        e.preventDefault();
        take(page, at, pageInput(page), e.dataTransfer);
    });

    document.addEventListener('dragend', function () { if (pageDepth) setPage(false); });

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || ui._.composing(e)) return;
        var page = pageZone();
        if (page && page.classList.contains(OVER)) setPage(false);
    });

})(window.sednaUi);
