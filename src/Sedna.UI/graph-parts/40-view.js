/* ── The view: fitting, zoom, and where names go ──────────────────────────────
   Fitting a drawing never blows it up: three records filling a whole frame are a worse
   drawing than three records at their size.

   A name is read on the screen, so in a map of dots it is sized on the screen: the same
   few pixels at every zoom, a hub's a little larger. Zooming in is asking for room, not
   for bigger letters, and zooming out is asking for the shape — so how many names are
   shown is decided by the room there is for them. They are placed the way a map places
   them: the most important first, and one that would run into a name already placed is
   left out rather than drawn over it.

   `data-graph-labels`: auto (that), all (every name, always), none (a name only on the
   record being pointed at, selected, matched or focused).

   `data-graph-scale` draws the same drawing bigger, for a screen read from across a room:
   the view works in the drawing's own zoom — the engine's divided by the scale — and every
   length on screen it reasons about, a name's room, a record's gap, the fit's ceiling, is
   the scale times its length without one.
   ─────────────────────────────────────────────────────────────────────────── */

function fitView(g, eles, animate) {
    const cy = g.cy;
    const nodes = (eles || cy.elements().not('.hidden')).nodes();
    if (nodes.length === 0) return;
    cy.resize();
    const { zoom, pan } = fitOf(g, nodes);
    cy.stop();
    // Not waited for: an animation runs on animation frames, which a tab that is not
    // painted never gets. The names are placed again when the zoom comes to rest.
    if (animate && glides(g)) {
        cy.animate({ zoom, pan }, { duration: 260, easing: 'ease-out-cubic', complete: () => settle(g) });
    } else {
        cy.viewport({ zoom, pan });
        settle(g);
    }
}

/* The drawing's own zoom: the engine's, divided by `data-graph-scale`. */
const ownZoom = g => g.cy.zoom() / g.options.scale;

/* The lowest zoom a name is held at: the floor, or all the way down when the app holds it. */
const holdFloor = g => (g.options.hold ? MIN_ZOOM : HOLD_FLOOR);

/* The zoom and pan that show these records whole, with room for their names. */
function fitOf(g, nodes) {
    const cy = g.cy;
    const s = g.options.scale;
    const box = nodes.boundingBox({ includeLabels: g.options.nodes === 'box', includeOverlays: false });
    // Room for the names, which are held at a screen size and so are not in the drawing's
    // box: beneath a record, half a name either side and a line below it; beside one, a
    // name's width on that side — never more than a fraction of a narrow frame, where the
    // drawing would otherwise shrink to a speck.
    const side = g.options.nodes === 'box' ? null : labelSide(g.options);
    const sideRoom = side && side !== 'bottom' ? Math.min((labelMaxPx(g.options.textScale) * 0.8 + 16) * s, cy.width() * 0.3) : 0;
    const labelRoom = g.options.nodes === 'box' ? Math.min(48 * s, cy.width() * 0.2)
        : sideRoom || Math.min((labelMaxPx(g.options.textScale) + 32) * s, cy.width() * 0.2);
    const room = {
        w: Math.max(cy.width() - labelRoom, cy.width() / 2),
        h: Math.max(cy.height() - Math.min((g.options.nodes === 'box' ? 48 : sideRoom ? 32 : 88) * s, cy.height() * 0.2), cy.height() / 2),
    };
    const zoom = Math.max(cy.minZoom(), Math.min(room.w / Math.max(box.w, 1), room.h / Math.max(box.h, 1), fitCeiling(g)));
    // Names on one side: the drawing moves over by half their room, so they have all of it.
    const shift = side === 'right' ? -sideRoom / 2 : side === 'left' ? sideRoom / 2 : 0;
    const pan = { x: cy.width() / 2 + shift - zoom * (box.x1 + box.w / 2), y: cy.height() / 2 - zoom * (box.y1 + box.h / 2) };
    return { zoom, pan };
}

/* How far a fit may zoom in: a little past full size, so a few records are not blown up
   to fill the frame. `data-graph-fit-max` raises it for a frame seen from across a room —
   a wall screen showing a handful of records — and never past the engine's own limit.
   Either is the drawing's own zoom, so `data-graph-scale` multiplies it. */
function fitCeiling(g) {
    const asked = g.options.fitMax;
    const ceiling = asked > 0 ? asked : g.options.nodes === 'box' ? 1.1 : 1.25;
    return Math.min(ceiling * g.options.scale, g.cy.maxZoom());
}

/* How many device pixels one CSS pixel of the frame covers: the screen's ratio times the
   zoom the page set on the frame or above it. An app that scales a wall screen with CSS
   `zoom` would otherwise get a canvas drawn at the screen's ratio and stretched. Held to 3,
   or the screen's own ratio where that is higher — never below what the screen asks for. */
function pixelRatioOf(el) {
    const screen = window.devicePixelRatio || 1;
    return Math.min(screen * cssZoomOf(el), Math.max(screen, 3));
}

/* The CSS zoom in effect on an element. */
function cssZoomOf(el) {
    return el ? window.sednaUi._.zoomOf(el) : 1;
}

/* The whole drawing, from a button or a call. While the records are still travelling to
   a new layout, the fit waits for them to land: fitting now would fit where they were. */
function fitAll(g) {
    g.touched = false;
    if (g.travelling || g.laying) g.refit = true;
    else fitView(g, null, true);
}

const stepOf = zoom => Math.exp(Math.round(Math.log(zoom) / 0.07) * 0.07);

/* The part of the drawing kept current: the view, and as much again on every side, so a
   short pan finds its names already placed. What lies further out is brought up to date
   when the view comes near it. */
function nearView(cy) {
    const e = cy.extent();
    return { x1: e.x1 - e.w, x2: e.x2 + e.w, y1: e.y1 - e.h, y2: e.y2 + e.h };
}
const inBox = (p, b) => p.x >= b.x1 && p.x <= b.x2 && p.y >= b.y1 && p.y <= b.y2;

/* The zoom handed to the elements as data. An element takes it only where it changes
   something. Below a zoom of 1 nothing is held but names — a record's and a link's — so
   there only what shows a name takes it: a record whose name the declutter placed, one
   that is lit, and a link whose label is showing; a name the declutter hid catches up
   when it is shown (`named`). Above 1 sizes are held too, and everything takes it.
   Restyling is the most expensive thing this module does, so only what is near the view
   is restyled unless `all` asks for the whole drawing — an export, which draws what is
   off screen too. What is hidden takes it when it is shown, as a filter lays it out. */
function rezoom(g, all) {
    const cy = g.cy;
    const box = all ? null : nearView(cy);
    widen(g, box);
    if (g.options.nodes === 'box') return;
    const step = g.step;
    const labelled = g.options.edgeLabels === 'always';
    const stale = [];
    cy.nodes().forEach(n => {
        const z = n.data('zoom');
        if (z === stepFor(g, n) || n.hasClass('hidden') || (box && !inBox(n.position(), box))) return;
        if (step <= 1 && (z ?? 1) <= 1 && n.hasClass('unlabelled') && !n.hasClass('lit')) return;
        // A box is drawn at the zoom like a diagram: nothing in it is held.
        if (!n.isParent() && n.data('display') === 'box') return;
        stale.push(n);
    });
    cy.edges().forEach(e => {
        const z = e.data('zoom');
        if (z === step || e.hasClass('hidden') || !(step > 1 || z > 1 || labelled || e.hasClass('lit'))) return;
        if (!box || inBox(e.source().position(), box) || inBox(e.target().position(), box)) stale.push(e);
    });
    if (stale.length) cy.batch(() => stale.forEach(ele => ele.data('zoom', stepFor(g, ele))));
}

/* The zoom one element is styled at: the step, except for a hub seen from so far out that its
   name would fall under the size a name is drawn at. Not where names are measured into the
   layout, which would make room for a larger name by seeing the drawing from further out. */
function stepFor(g, ele) {
    if (!ele.isNode() || !ele.data('hub') || ele.isParent() || measuresNames(g)) return g.step;
    return Math.max(MIN_ZOOM, Math.min(g.step, stepOf(hubStep(ele, g.options.textScale, ownZoom(g)))));
}

/* Links whose line would be under MIN_LINE on screen, widened for the zoom: in steps of a
   third, so a view that zooms restyles them a few times and not at every step. */
function widen(g, box) {
    const cy = g.cy;
    const zoom = ownZoom(g);
    const thin = zoom >= MIN_LINE ? 1 : Math.pow(0.75, Math.ceil(Math.log(zoom) / Math.log(0.75)));
    const stale = cy.edges().filter(e => (e.data('thin') ?? 1) !== thin && !e.hasClass('hidden')
        && (!box || inBox(e.source().position(), box) || inBox(e.target().position(), box)));
    if (stale.nonempty()) cy.batch(() => stale.data('thin', thin));
}

/* Names shown again, with the zoom they were let off while hidden — in the batch that
   shows them, so each is restyled once. */
function named(g, nodes) {
    nodes.forEach(n => {
        const step = stepFor(g, n);
        if (n.data('zoom') !== step) n.data('zoom', step);
    });
    nodes.removeClass('unlabelled');
}

/* After anything that moves records or the view: the zoom handed to the elements, then
   the names placed for it. */
function settle(g) {
    const cy = g.cy;
    // A layout is running: it fits and settles the view itself when it has finished.
    if (g.laying) return;
    if (g.options.nodes !== 'box') g.step = stepOf(Math.max(ownZoom(g), holdFloor(g)));
    rezoom(g, false);
    declutter(g);
    const pan = cy.pan();
    g.settledAt = { zoom: cy.zoom(), x: pan.x, y: pan.y };
    g.minimap?.draw();
}

const insists = n => n.data('root') || n.hasClass('focus') || n.hasClass('match') || n.hasClass('keyed')
    || n.hasClass('lit') || n.selected();

/* Which name wins where two would collide: the one somebody is looking at, then the
   groups' own records, then the busiest. Quieter records give way to everything else. */
const labelPriority = n => (insists(n) ? 1e6 : 0)
    + (n.data('hub') ? 2000 : 0)
    + (n.data('marked') ? 800 : 0)
    + (n.isParent() ? 1500 : 0)
    + (n.data('degree') || 0)
    - (n.data('muted') ? 100 : 0);

function declutter(g, all) {
    placeNames(g, all);
    // A name that has just been given room is hushed if the veil is over it.
    if (g.veil && (g.veil.up || (g.hushed && g.hushed.nonempty()))) hush(g);
}

function placeNames(g, all) {
    const cy = g.cy;
    // Only what is near the view: a name far off screen is placed when the view reaches it.
    const box = cy.container() && !all ? nearView(cy) : null;
    const nodes = cy.nodes().filter(n => !n.hasClass('hidden') && (n.data('display') || g.options.nodes) !== 'box'
        && !n.isParent() && (!box || inBox(n.position(), box)));
    if (nodes.empty()) return;
    if (g.options.labels === 'all') {
        cy.batch(() => named(g, nodes.filter('.unlabelled')));
        return;
    }
    if (g.options.labels === 'none') {
        cy.batch(() => {
            named(g, nodes.filter(n => insists(n) && n.hasClass('unlabelled')));
            nodes.filter(n => !insists(n) && !n.hasClass('unlabelled')).addClass('unlabelled');
        });
        return;
    }
    const s = g.options.scale;
    const cell = 80 * s;
    const grid = new Map();
    const cells = (b, fn) => {
        for (let gx = Math.floor(b.x1 / cell); gx <= Math.floor(b.x2 / cell); gx++) {
            for (let gy = Math.floor(b.y1 / cell); gy <= Math.floor(b.y2 / cell); gy++) {
                if (fn(gx * 65536 + gy)) return true;
            }
        }
        return false;
    };
    const collides = b => cells(b, key => (grid.get(key) ?? []).some(o => b.x1 < o.x2 && o.x1 < b.x2 && b.y1 < o.y2 && o.y1 < b.y2));
    const place = b => cells(b, key => {
        if (!grid.has(key)) grid.set(key, []);
        grid.get(key).push(b);
        return false;
    });
    // Measured from the model, not asked of the renderer: this runs over every record
    // whenever the view settles, and a label's box follows from its length and size.
    const zoom = cy.zoom();
    const pan = cy.pan();
    const side = labelSide(g.options);
    const font = g.colours.font();
    const show = [];
    const hide = [];
    /* Screen pixels per held pixel: a name is styled at its size over the step of the zoom
       (22-style.js), so on screen it is that size times the zoom over the step — the scale
       at a zoom on a step, a few percent either side of it between steps, and less below
       the floor, where a name shrinks with the drawing. Its room is measured at the size it
       is drawn: measured at the scale alone, a name drawn up to 3.6% larger than its room
       wrote its outline over the next one whenever the view rested just above a step. */
    const ranked = nodes.toArray().map(n => ({ n, rank: labelPriority(n) })).sort((a, b) => b.rank - a.rank);
    for (const { n, rank } of ranked) {
        const at = n.position();
        const x = at.x * zoom + pan.x;
        const y = at.y * zoom + pan.y;
        const r = ((n.data('size') || 20) * held(n) * zoom) / 2;
        const drawn = zoom / (stepFor(g, n) || 1);
        const px = labelPx(n, g.options.textScale) * drawn;
        // Too small to be drawn: it takes no room from one that is.
        if (px < minNamePx(g.options.textScale) * s) {
            place({ x1: x - r, x2: x + r, y1: y - r, y2: y + r });
            continue;
        }
        const bold = n.data('hub') || n.data('root') || n.hasClass('focus');
        const w = Math.min(textWidth(n.data('label') || '', bold ? 600 : 400, px, font), labelMaxPx(g.options.textScale) * drawn) + 8 * s;
        const box = side === 'right' ? { x1: x + r + 3 * s, x2: x + r + 3 * s + w, y1: y - px * 0.85, y2: y + px * 0.85 }
            : side === 'left' ? { x1: x - r - 3 * s - w, x2: x - r - 3 * s, y1: y - px * 0.85, y2: y + px * 0.85 }
                : { x1: x - w / 2, x2: x + w / 2, y1: y + r + 2 * s, y2: y + r + 2 * s + px * 1.7 };
        // A name written across a record hides it — but only a record that outranks it
        // is kept clear: in a crowd a hub's name over a leaf is the map, and a leaf's
        // name over a hub is the hairball.
        place({ x1: x - r, x2: x + r, y1: y - r, y2: y + r });
        const labelled = rank >= 1e6 || !collides(box);
        if (labelled) place(box);
        // Only what changes is touched: a class set on a node is a restyle of it.
        if (labelled === n.hasClass('unlabelled')) (labelled ? show : hide).push(n);
    }
    if (show.length || hide.length) {
        cy.batch(() => {
            named(g, cy.collection(show));
            cy.collection(hide).addClass('unlabelled');
        });
    }
}
