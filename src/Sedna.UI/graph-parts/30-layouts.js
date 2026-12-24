/* ── Layouts ──────────────────────────────────────────────────────────────────
   `data-graph-layout` names one:

     force        springs — cytoscape's cose, tuned so a crowd keeps room per head
     islands      one island per `data-group`, each shaped by its own springs, packed
                  in rows as wide as the frame, a `data-cluster`'s islands side by side
                  (31-islands.js). Falls back to force when nothing has a group.
     rings        hops from the root (`data-root`) or the focus, then springs
     concentric   busiest in the middle
     tree         breadth-first from the roots, in `data-graph-direction`
     dagre        a layered hierarchy — org charts, flows, dependency trees (plugin)
     fcose        fast springs that also lay out nested groups (plugin)
     grid, circle
     preset       where `data-x` / `data-y` put each record

   Any other name is run as a cytoscape layout of that name, if one is registered —
   an extension an app added through the handle's `cy` (`cytoscape.use` on the engine it
   exposes) — with its own defaults. An unknown name draws `force`, and says so once.

   Every run is deterministic — ordered by degree and id, never by chance — so the
   drawing a reader learned yesterday is the one that comes back today.

   A plugin is imported the first time a layout needs it, from beside the engine, and
   registered once per page.
   ─────────────────────────────────────────────────────────────────────────── */

const PLUGINS = {
    dagre: 'cytoscape-dagre.js',
    fcose: 'cytoscape-fcose.js',
    edgehandles: 'cytoscape-edgehandles.js',
    expandCollapse: 'cytoscape-expand-collapse.js',
    layers: 'cytoscape-layers.js',
    bubblesets: 'cytoscape-bubblesets.js',
};
const pluginLoads = new Map();
const pluginLosses = new Map();

function plugin(name) {
    if (!pluginLoads.has(name)) {
        const url = new URL('../lib/cytoscape/' + PLUGINS[name], import.meta.url);
        const lost = pluginLosses.get(name) || 0;
        // Another address for another try, as the engine's (00-imports.js).
        if (lost) url.searchParams.set('retry', String(lost));
        pluginLoads.set(name, import(url.href).then(m => {
            cytoscape.use(m.default);
            return m;
        }).catch(e => {
            pluginLoads.delete(name);
            pluginLosses.set(name, lost + 1);
            throw e;
        }));
    }
    return pluginLoads.get(name);
}

const LAYOUT_NAMES = ['force', 'islands', 'rings', 'concentric', 'tree', 'dagre', 'fcose', 'grid', 'circle', 'preset'];

// A layout name this graph can draw: one of ours, or one registered with the engine.
function knownLayout(name) {
    if (LAYOUT_NAMES.includes(name)) return true;
    try { return !!cytoscape('layout', name); } catch (e) { return false; }
}
const DIRECTIONS = { TB: 'TB', LR: 'LR', BT: 'BT', RL: 'RL', down: 'TB', right: 'LR', up: 'BT', left: 'RL' };
const SPACING = { compact: 0.7, normal: 1, loose: 1.45 };
// A direction or a spacing as written — a name, an alias or a number — in the form a layout takes.
const directionOf = value => own(DIRECTIONS, value) || 'TB';
const spacingOf = value => own(SPACING, value) ?? (Number(value) || 1);

const golden = Math.PI * (3 - Math.sqrt(5));
// The largest of a value over many: a loop, since spreading a large graph's records into
// Math.max's arguments overflows the stack.
const most = (items, value, floor = -Infinity) => {
    let m = floor;
    const take = item => { m = Math.max(m, value(item)); };
    if (typeof items.forEach === 'function') items.forEach(take);
    else for (const item of items) take(item);
    return m;
};
const byId = (a, b) => (a.id() < b.id() ? -1 : a.id() > b.id() ? 1 : 0);

/* Records held still for a layout: those not locked already, so what is let go afterwards
   is only what this locked — never a record the app locked through the handle. */
const holding = nodes => {
    const free = nodes.filter(n => !n.locked());
    free.lock();
    return free;
};

/* A layout run to its end. Without animation a layout finishes before run() returns,
   but that is its to decide. */
const settled = layout => new Promise(resolve => {
    if (layout.cy().destroyed()) return resolve();
    layout.one('layoutstop', resolve);
    layout.run();
});

/* Springs for one neighbourhood: what is filed under a group is held close to it, a
   typed link a little looser. Every round in one go — cose otherwise runs a few rounds
   per animation frame even when it is not animating, and a tab that is not painted
   never gets a frame, so a graph opened in a background tab never drew. */
const springs = (eles, count, spacing, overrides = {}) => eles.layout({
    name: 'cose',
    randomize: false,
    animate: false,
    fit: false,
    nodeRepulsion: n => (count > 120 ? 40000 : 6000) * spacing + 600 * (n.data('degree') || 0),
    nodeOverlap: 16,
    idealEdgeLength: e => spacing * (count > 120 ? 1.6 : 1) * (e.data('across') ? 90 : e.data('weight') > 1 ? 56 : 70),
    edgeElasticity: () => 100,
    componentSpacing: 48 * spacing,
    gravity: count > 120 ? 0.25 : 0.6,
    numIter: count > 600 ? 700 : count > 250 ? 1000 : 1500,
    refresh: 1e6,
    nodeDimensionsIncludeLabels: false,
    ...overrides,
});

/* Hop rings first, then springs — every run starts from the same place, so the force
   pass only pushes overlaps apart instead of finding a shape from noise. */
async function rings(visible, options, spacing, box) {
    const names = options.labels === 'all' && options.nodes !== 'box';
    const nodes = visible.nodes().filter(n => !n.isParent());
    const maxDegree = most(nodes, n => n.data('degree') || 0, 1);
    const centre = visible.nodes('.focus').nonempty() ? visible.nodes('.focus') : visible.nodes('[?root]');
    const hops = new Map();
    if (centre.nonempty()) {
        visible.bfs({ roots: centre, visit: (node, edge, previous, index, depth) => { hops.set(node.id(), depth); } });
    }
    visible.layout({
        name: 'concentric',
        fit: false,
        animate: false,
        avoidOverlap: true,
        nodeDimensionsIncludeLabels: names,
        minNodeSpacing: 30 * spacing,
        boundingBox: box,
        concentric: n => (centre.nonempty() ? 10 - (hops.get(n.id()) ?? 9) : Math.round(6 * (n.data('degree') || 0) / maxDegree)),
        levelWidth: () => 1,
    }).run();
    // A gentle pass that only pushes overlaps apart, with the centre held where it is: a
    // full spring run from here would reshape the rings into a blob.
    const held = holding(centre);
    try {
        await settled(springs(visible, nodes.length, spacing, { initialTemp: 30, numIter: 160, gravity: 0.1, nodeDimensionsIncludeLabels: names }));
    } finally {
        held.unlock();
    }
}

/* What the layout runs over: everything shown, parents included for the layouts that
   understand them. */
async function arrangeWith(cy, name, options, frame) {
    const visible = cy.elements().not('.hidden').not('.eh-ghost, .eh-preview, .eh-handle');
    if (visible.nodes().length === 0) return;
    // A record a filter has just shown again keeps the style it was hidden with until its
    // style is next asked for, and a layout reads its size without asking — as a point one
    // pixel wide, which it then packs on top of its neighbours. Asked for here.
    visible.nodes().forEach(n => { n.pstyle('display'); });
    const spacing = spacingOf(options.spacing);
    const direction = directionOf(options.direction);
    const box = options.nodes === 'box' || visible.nodes('[display = "box"]').nonempty();
    const count = visible.nodes().length;
    const aspect = aspectOf(frame);
    // Every name written, always: the layouts that can make room for names make it.
    const names = options.labels === 'all' && !box;
    // The box a layout that fills one is given: the frame's, since the first drawing is made
    // before the engine has a canvas to measure — scaled up with the crowd, so a large graph
    // is not packed into the pixels of the frame.
    const scale = Math.max(1, Math.sqrt(count / 30));
    const fw = (frame && frame.clientWidth) || 900, fh = (frame && frame.clientHeight) || 500;
    const frameBox = { x1: 0, y1: 0, w: fw * scale * spacing, h: fh * scale * spacing };

    switch (name) {
        case 'preset': {
            const placed = visible.nodes().filter(n => n.data('x') !== null && n.data('x') !== undefined);
            cy.batch(() => placed.forEach(n => n.position({ x: n.data('x'), y: n.data('y') })));
            const loose = visible.nodes().not(placed).filter(n => !n.isParent());
            if (loose.nonempty()) {
                // The placed records stay where the app put them; the springs place the rest.
                const held = holding(placed);
                try {
                    await settled(springs(visible, count, spacing, { randomize: false, nodeDimensionsIncludeLabels: names }));
                } finally {
                    held.unlock();
                }
            }
            return;
        }
        case 'grid':
        case 'circle':
            visible.layout({
                name,
                fit: false,
                animate: false,
                avoidOverlap: true,
                nodeDimensionsIncludeLabels: names,
                boundingBox: frameBox,
                spacingFactor: spacing * (box ? 1.1 : 1.25),
                sort: (a, b) => (b.data('degree') || 0) - (a.data('degree') || 0) || byId(a, b),
                ...(name === 'grid' ? { condense: true } : {}),
            }).run();
            return;
        case 'concentric':
            visible.layout({
                name: 'concentric',
                fit: false,
                animate: false,
                avoidOverlap: true,
                nodeDimensionsIncludeLabels: names,
                boundingBox: frameBox,
                minNodeSpacing: (box ? 24 : 18) * spacing,
                concentric: n => n.data('root') ? 1e6 : (n.data('degree') || 0),
                levelWidth: nodes => Math.max(1, nodes.maxDegree() / 4),
            }).run();
            return;
        case 'tree': {
            // breadthfirst spreads each level across its box and the levels down it, so the
            // box decides the drawing. It is sized from the tree — how many levels, how many
            // records in the widest — and from what a record needs beside and after it, which
            // depends on which way the tree runs: a name is wide and one line tall.
            const roots = visible.nodes('[?root]');
            const run = bb => visible.layout({
                name: 'breadthfirst',
                fit: false,
                animate: false,
                boundingBox: bb,
                directed: true,
                roots: roots.nonempty() ? roots : undefined,
                spacingFactor: 1,
                avoidOverlap: true,
                grid: false,
                circle: false,
            }).run();
            run(frameBox);
            const leaves = visible.nodes().filter(n => !n.isParent());
            const levels = new Map();
            leaves.forEach(n => {
                const y = Math.round(n.position('y'));
                levels.set(y, (levels.get(y) || 0) + 1);
            });
            const widest = most(levels.values(), v => v, 1);
            const sideways = direction === 'LR' || direction === 'RL';
            const k = options.textScale || 1;
            const boxW = box ? most(leaves, n => n.data('boxW') || 120 * k) : 0;
            const boxH = box ? most(leaves, n => n.data('boxH') || 36 * k) : 0;
            // A sideways tree writes its names beside its dots (labelSide), so a record needs
            // a line's height beside it and a name's width after it.
            const beside = (box ? (sideways ? boxH + 20 * k : boxW + 28 * k) : (sideways ? 30 : 112) * k) * (1 + (spacing - 1) * 0.5);
            const after = (box ? (sideways ? boxW + 72 * k : boxH + 64 * k) : (sideways ? 190 : 92) * k) * spacing;
            const across = widest * beside;
            // The levels are spread as far as the frame's shape allows, so the drawing fills it
            // rather than sitting in a band across its middle.
            const shape = sideways ? 1 / aspect : aspect;
            const down = Math.max(Math.max(1, levels.size) * after, Math.min(across / shape, Math.max(1, levels.size) * after * 2.2));
            run({ x1: 0, y1: 0, w: across, h: down });
            orient(visible, direction);
            return;
        }
        case 'dagre':
            await plugin('dagre');
            if (cy.destroyed()) return;
            // A link whose name is showing is as long as the name: beside it where the ranks run
            // sideways, two lines of it where they run down.
            const ts = options.textScale || 1;
            const named = options.edgeLabels === 'always' ? visible.edges('[?label]') : cy.collection();
            const sideways = direction === 'LR' || direction === 'RL';
            const font = getComputedStyle(frame || document.body).fontFamily;
            const nameRoom = named.empty() ? 0
                : sideways ? most(named, e => textWidth(e.data('label'), 400, (box ? 11 : 10) * ts, font), 0) + 32 * ts
                    : 2 * 15 * ts + 32 * ts;
            await settled(visible.layout({
                name: 'dagre',
                fit: false,
                animate: false,
                rankDir: direction,
                nodeSep: (box ? 28 : 36) * spacing,
                rankSep: Math.max((box ? 56 : 72) * spacing, nameRoom),
                edgeSep: 12 * spacing,
                ranker: 'network-simplex',
                // How hard a link holds its ends in line: a light one — a dotted-line report,
                // a see-also — gives way to the links the hierarchy is made of.
                edgeWeight: e => e.data('weight') || 1,
                nodeDimensionsIncludeLabels: !box,
                // Each link's route through the ranks, kept for the stylesheet to draw.
                useDagreEdgeControlPoints: true,
            }));
            if (cy.destroyed()) return;
            visible.edges().updateStyle();
            return;
        case 'fcose':
            await nestedSprings(visible, count, spacing, box);
            return;
        case 'rings':
            await rings(visible, options, spacing, frameBox);
            stretch(visible, aspect);
            return;
        case 'islands':
            cy.startBatch();
            try {
                if (await islands(cy, visible, aspect, spacing, frameBox)) return;
            } finally {
                cy.endBatch();
            }
            await rings(visible, options, spacing, frameBox);
            stretch(visible, aspect);
            return;
        case 'force':
        default:
            if (!LAYOUT_NAMES.includes(name) && knownLayout(name)) {
                await settled(visible.layout({ name, fit: false, animate: false }));
                return;
            }
            // Groups drawn around their records (data-parent) are fcose's to lay out: cose
            // leaves a record outside a group lying across the group's edge.
            if (visible.nodes(':parent').nonempty()) {
                await nestedSprings(visible, count, spacing, box);
                stretch(visible, aspect);
                return;
            }
            if (visible.nodes('.focus').nonempty() || visible.nodes('[?root]').nonempty()) {
                await rings(visible, options, spacing, frameBox);
            } else {
                await settled(visible.layout({
                    name: 'concentric', fit: false, animate: false, avoidOverlap: true, minNodeSpacing: 24 * spacing,
                    boundingBox: frameBox, concentric: n => n.data('degree') || 0, levelWidth: () => 2,
                }));
                await settled(springs(visible, count, spacing, { nodeDimensionsIncludeLabels: names }));
            }
            stretch(visible, aspect);
            return;
    }
}

/* fcose: springs that understand groups inside groups. Seeded, so the same graph comes out
   the same way on every load. Names are not measured here: a group is drawn around its
   records' names, which are held at their screen size, so how much room they take depends
   on the zoom the drawing ends up at — groups are pushed apart for that afterwards
   (untangle, from atScale in 70-graph.js). */
async function nestedSprings(visible, count, spacing, box) {
    await plugin('fcose');
    // One fcose layout at a time: the seed is the page's own Math.random, so two graphs
    // laying out at once would draw from one sequence and put back each other's.
    const turn = springsQueue.then(() => nestedSpringsNow(visible, count, spacing, box));
    springsQueue = turn.catch(() => {});
    return turn;
}
let springsQueue = Promise.resolve();

async function nestedSpringsNow(visible, count, spacing, box) {
    if (visible.cy().destroyed()) return;
    seeded();
    try {
        await settled(visible.layout({
            name: 'fcose',
            quality: count > 800 ? 'draft' : 'default',
            randomize: true,
            animate: false,
            fit: false,
            nodeRepulsion: () => 6500 * spacing,
            idealEdgeLength: () => (box ? 90 : 70) * spacing,
            nodeSeparation: 75 * spacing,
            packComponents: true,
            tile: true,
            nestingFactor: 0.1,
            gravity: 0.25,
            numIter: 2500,
            nodeDimensionsIncludeLabels: box,
        }));
    } finally {
        restoreRandom();
    }
    if (box) untangle(visible);
}

/* fcose keeps groups apart most of the time, not every time: two sibling groups — or a
   group and a record beside it — can come out over each other. What overlaps is pushed
   apart along the shorter way out, level by level from the innermost, so a group that
   grew by making room inside it is then made room for among its own siblings. */
function untangle(visible) {
    const parents = visible.nodes(':parent');
    if (parents.empty()) return;
    const margin = 14;
    const depthOf = n => n.ancestors().length;
    const levels = new Map();
    visible.nodes().forEach(n => {
        const key = n.parent().nonempty() ? n.parent().id() : '';
        if (!levels.has(key)) levels.set(key, { depth: n.parent().nonempty() ? depthOf(n.parent()) + 1 : 0, items: [] });
        levels.get(key).items.push(n);
    });
    const order = [...levels.values()].filter(l => l.items.length > 1 && l.items.some(n => n.isParent()))
        .sort((a, b) => b.depth - a.depth);
    const move = (n, dx, dy) => (n.isParent() ? n.descendants().filter(d => !d.isParent()) : n).shift({ x: dx, y: dy });
    // Not batched: a group's box is worked out from its records, and inside a batch it would
    // still be the box from before they moved. Each level's boxes are read once, when the
    // level below has finished, and followed by hand from there.
    {
        for (const level of order) {
            const items = level.items.slice().sort(byId);
            const boxes = items.map(n => n.boundingBox({ includeLabels: true, includeOverlays: false }));
            for (let round = 0; round < 60; round++) {
                let moved = false;
                for (let i = 0; i < items.length; i++) {
                    for (let j = i + 1; j < items.length; j++) {
                        if (!items[i].isParent() && !items[j].isParent()) continue;
                        const a = boxes[i], b = boxes[j];
                        const ox = Math.min(a.x2, b.x2) - Math.max(a.x1, b.x1) + margin;
                        const oy = Math.min(a.y2, b.y2) - Math.max(a.y1, b.y1) + margin;
                        if (ox <= 0 || oy <= 0) continue;
                        // Out along the shorter way, half each, away from each other.
                        const ax = (a.x1 + a.x2) / 2, bx = (b.x1 + b.x2) / 2, ay = (a.y1 + a.y2) / 2, by = (b.y1 + b.y2) / 2;
                        const [dx, dy] = ox < oy ? [(ax <= bx ? -1 : 1) * ox / 2, 0] : [0, (ay <= by ? -1 : 1) * oy / 2];
                        move(items[i], dx, dy);
                        move(items[j], -dx, -dy);
                        for (const [k, s] of [[i, 1], [j, -1]]) {
                            boxes[k] = { x1: boxes[k].x1 + s * dx, x2: boxes[k].x2 + s * dx, y1: boxes[k].y1 + s * dy, y2: boxes[k].y2 + s * dy };
                        }
                        moved = true;
                    }
                }
                if (!moved) break;
            }
        }
    }
}

/* cose settles into something round whatever the frame is, and frames are wide.
   Labels run horizontally, so the width that would go unused is the room they need. */
function stretch(visible, aspect) {
    // Every caller has waited for a layout, and the graph may have gone meanwhile.
    if (visible.cy().destroyed()) return;
    const box = visible.nodes().boundingBox({ includeLabels: false });
    const factor = Math.min(Math.max(aspect / (box.w / Math.max(box.h, 1)), 1), 1.8);
    if (factor > 1.05 && box.w > 0) {
        const centre = box.x1 + box.w / 2;
        visible.cy().batch(() => visible.nodes().filter(n => !n.isParent())
            .forEach(n => n.position('x', centre + (n.position('x') - centre) * factor)));
    }
}

// breadthfirst lays out top-down; the other three directions are that, turned.
function orient(visible, direction) {
    if (direction === 'TB') return;
    visible.cy().batch(() => visible.nodes().filter(n => !n.isParent()).forEach(n => {
        const { x, y } = n.position();
        if (direction === 'BT') n.position({ x, y: -y });
        else if (direction === 'LR') n.position({ x: y, y: x });
        else n.position({ x: -y, y: x });
    }));
}

/* How wide the frame is for its height, from the element rather than from cytoscape,
   which has not measured it yet when the first drawing is made. */
const aspectOf = frame => (frame && frame.clientWidth > 0 && frame.clientHeight > 0 ? frame.clientWidth / frame.clientHeight : 1.8);

/* fcose randomises its start. A fixed seed makes its drawing the same on every load;
   the page's own Math.random is put back the moment the layout has run. */
let savedRandom = null;
function seeded() {
    savedRandom = Math.random;
    let s = 0x2f6b4a;
    Math.random = () => {
        s = (s * 1664525 + 1013904223) >>> 0;
        return s / 4294967296;
    };
}
function restoreRandom() {
    if (savedRandom) {
        Math.random = savedRandom;
        savedRandom = null;
    }
}
