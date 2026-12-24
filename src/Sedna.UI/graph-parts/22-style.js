/* ── The canvas's stylesheet ──────────────────────────────────────────────────
   Two ways to draw a record:

     dot   a shape sized by how connected it is, its name beneath — a map of many
           records, where the shape of the whole is the point. Names are held at a
           readable screen size whatever the zoom, and placed by the declutter
           (40-view.js) so they never write over each other.
     box   the name inside a box sized to fit it — a diagram of a few dozen, where each
           record is read: an org chart, a flow, a state machine, a dependency tree.

   `data-graph-nodes="box"` switches a whole graph; `data-display` one record.

   Every colour is a token (20-tokens.js), and colour is never the only thing that
   carries meaning: a kind has its shape, a link its line style and its label.
   ─────────────────────────────────────────────────────────────────────────── */

/* The engine puts one rule on the element it draws into, `position: relative`, in a <style> it adds
   to <head> the first time it draws — unless an element with its own id is already there. The rule
   is the library's own on `.graph-canvas` (54-graph.css), so a marker stands in for the <style> and
   the engine adds nothing to the page: a policy that allows no inline style then has nothing to
   allow. The marker is a <meta> in <head>: nothing to see, nothing to read. The id is the engine's. */
const ENGINE_STYLE_ID = '__________cytoscape_stylesheet';
function declareEngineStyle() {
    if (document.getElementById(ENGINE_STYLE_ID)) return;
    const marker = document.createElement('meta');
    marker.id = ENGINE_STYLE_ID;
    marker.name = 'sedna-ui-engine-style';
    document.head.append(marker);
}

const reducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/* Whether the view may glide to where it is going rather than go there. Not for a reader who
   asked for less motion, not in a tab nobody is looking at — and not in a drawing so large
   that the engine draws only a few frames of the glide: a view that stalls and then jumps is
   worse than one that jumps. */
const GLIDE_LIMIT = 12000;
const glides = g => !reducedMotion() && document.visibilityState === 'visible' && g.cy.elements().length <= GLIDE_LIMIT;

/* Sizes that are held on screen, whatever the zoom. cytoscape works a style out once
   per state of an element's data, so the zoom reaches the style as data — `zoom`, in
   steps of a few percent (40-view.js) — rather than as a call to cy.zoom(). It is the
   drawing's own zoom, the engine's divided by `data-graph-scale`: everything held on
   screen — a dot, a name, a line — is then the scale times its size without one. */
const zoomOf = ele => ele.data('zoom') ?? 1;
/* Names are held at their screen size down to this zoom, and shrink with the drawing below it,
   as the dots do: a drawing seen from that far out is being read for its shape. Held all the way
   down, names that do not fit the frame at any size grow the drawing that makes room for them,
   and the zoom it is seen at falls, without end — `data-graph-hold` asks for that anyway, for a
   graph small enough that it never happens. A name too small to read is not drawn. */
const HOLD_FLOOR = 0.4;
// The engine's zoom range, at a scale of 1.
const MIN_ZOOM = 0.05;
const held = ele => (zoomOf(ele) <= 1 ? 1 : 1 / Math.pow(zoomOf(ele), 0.8));
/* Every size a name is drawn at, and every measure of a box that holds one, is in pixels at the text
   size of 16 and follows the page's own: the root font size, as a chart's text follows it. Each graph
   keeps the scale it was last drawn at (`options.textScale`), so a page of several graphs rescales each
   from its own, and the root's size is read once for a restyle or a measure, never once for a record. */
const rootScale = () => (parseFloat(getComputedStyle(document.documentElement).fontSize) || 16) / 16;
const labelMaxPx = k => 180 * k;
// A dot's name smaller than this on screen is not drawn at all.
const minNamePx = k => 9 * k;
/* A hub's name is what a map seen from far out is read by, so it never shrinks below that size:
   the zoom handed to a hub follows the view where its name would. */
const hubStep = (n, k, zoom) => labelPx(n, k) * zoom / (minNamePx(k) * 1.05);
/* A link is never thinner on screen than this. Around dots a line's width is in the drawing, so
   seen from far out it falls under a pixel and the browser fades it away: `thin` is the zoom, in
   coarse steps, that such a link is widened for (40-view.js). */
const MIN_LINE = 0.75;
const lineWidth = (e, width) => Math.max(width, MIN_LINE / (e.data('thin') || 1));
/* How strong an ordinary link is drawn. A few hundred lines are each read; thousands are read
   as a texture, and at full strength they are a solid patch over the records. */
const linkStrength = count => (count <= 600 ? 1 : Math.max(0.35, Math.sqrt(600 / count)));
const labelPx = (n, k) => (10.5 + Math.min(n.data('degree') || 0, 14) * 0.2 + (n.data('hub') ? 1.5 : 0)) * k;
const labelSize = (n, k) => labelPx(n, k) / zoomOf(n);

/* How wide a line of text is at a size, measured by the browser once and remembered — the
   declutter asks for every name each time the view settles. A name is measured per weight
   at its size rounded to a whole pixel, and scaled the last fraction of a pixel. Not once at
   a large size and scaled down: Apple's system font switches between optical sizes, and at
   100px it is the narrow display cut, so every name on macOS and iOS came out narrower than
   it is drawn and the declutter wrote names over each other. */
let textCtx = null;
const textWidths = new Map();
function textWidth(text, weight, px, family) {
    const at = Math.max(1, Math.round(px));
    const key = weight + '\u0000' + at + family + '\u0000' + text;
    let w = textWidths.get(key);
    if (w === undefined) {
        textCtx = textCtx || document.createElement('canvas').getContext('2d');
        textCtx.font = `${weight} ${at}px ${family}`;
        w = textCtx.measureText(text).width;
        if (textWidths.size > 50000) textWidths.clear();
        textWidths.set(key, w);
    }
    return w * px / at;
}
/* A box's icon beside its name: its size, how far in it stands, and how far the name moves over
   for it. Shared with the exported picture (60-export.js). */
const boxIcon = k => ({ size: 16 * k, at: 12 * k, shift: 10 * k });
const sizeOf = weight => Math.min(14 + 5 * Math.sqrt(Math.max(weight, 0)), 46);

/* Where a dot's name goes. Beneath it, except in a hierarchy that runs sideways: there a
   level is a column, a name beneath its record would make every column as tall as its
   records and their names, and beside it — towards the next level — is where the room is. */
const labelSide = options => (options.nodes !== 'box' && (options.layout === 'tree' || options.layout === 'dagre')
    ? options.direction === 'LR' ? 'right' : options.direction === 'RL' ? 'left' : 'bottom'
    : 'bottom');

/* Which tone a record wears: the one for the colouring the reader chose
   (`data-graph-colour="team"` reads `data-tone-team`), else its own, else the brand. */
function nodeTone(n, options) {
    const key = options.colourBy;
    const alt = key && key !== 'tone' ? own(n.data('tones') || {}, camel(key)) : null;
    return tokenOfTone(alt ?? n.data('tone') ?? (n.data('muted') || n.data('placeholder') ? 'muted' : '1'));
}

/* An app's own rules on top of the library's — `graph.style([...])`. A value written
   `var(--token)` is resolved through the same probe as everything else, so an app's rule
   follows the theme too; any other value is handed to the engine as it is. */
function resolveRules(rules, colours) {
    const resolve = v => {
        if (typeof v !== 'string') return v;
        const m = /^var\((--[a-z0-9-]+)\)$/i.exec(v.trim());
        return m ? colours.token(m[1], v) : v;
    };
    return (rules || []).map(r => ({
        selector: r.selector,
        style: Object.fromEntries(Object.entries(r.style || {}).map(([k, v]) => [k, resolve(v)])),
    }));
}

function styleFor(colours, icons, options, extra) {
    const k = options.textScale || 1;
    const p = palette(colours);
    const c = (token, fallback) => colours.token(token, fallback);
    const toneColour = n => c(nodeTone(n, options), p.line);
    const box = n => (n.data('display') || options.nodes) === 'box';
    const nameOf = n => (box(n) ? n.data('boxLabel') : n.data('label')) || '';
    const edgeTone = e => c(tokenOfTone(e.data('tone')), p.link);
    const edgeWidth = e => lineWidth(e, (e.data('weight') || 1) * held(e) * (options.nodes === 'box' ? 1.25 : 1));
    const strength = linkStrength(options.links || 0);
    // The icon of a box, in the size of its text.
    const icon = boxIcon(k);
    // A run's colours (43-run.js): the agent's for what is running now, the semantic ones for the rest.
    const run = { agent: c('--agent-to', p.brand), go: c('--go-mark', p.line), warn: c('--warn-mark', p.line), danger: c('--danger-mark', p.line) };
    const lineIn = colour => ({ 'line-color': colour, 'target-arrow-color': colour, 'source-arrow-color': colour });
    const arrows = a => ({
        'target-arrow-shape': a === 'both' || a === 'target' ? 'triangle' : 'none',
        'source-arrow-shape': a === 'both' || a === 'source' ? 'triangle' : 'none',
    });
    // On a filled dot the glyph is the ground; in a box, and on a placeholder, which is not filled, its tone.
    const iconFor = n => icons.image(n.data('icon'), box(n) || n.data('placeholder') ? toneColour(n) : p.ground, 32) || 'none';
    const dots = options.nodes !== 'box';
    // A layered layout knows where each link has to go to pass the ranks between its ends;
    // its route is drawn unless the app chose a curve. Read from where the layout left it.
    const routed = options.layout === 'dagre' && !options.curveChosen;
    const route = routed ? {
        'curve-style': 'unbundled-bezier',
        'control-point-weights': e => e.scratch('controlPointWeights') || [0.5],
        'control-point-distances': e => e.scratch('controlPointDistances') || [0],
        'edge-distances': 'intersection',
    } : {};
    // A link's name, held at its screen size around dots like a record's.
    const edgeName = dots ? {
        'font-size': e => 10 * k / zoomOf(e),
        'text-background-padding': e => 2 / zoomOf(e),
    } : {};
    // What is lit is raised above the rest only where the rest is dimmed by class. Under the
    // veil the lit records are drawn again on top of it, and raising them would reorder the
    // engine's whole stack, which it then draws again from scratch.
    const raise = z => (options.veil === false ? { 'z-index': z } : {});
    const side = labelSide(options);
    const beside = side === 'bottom' ? {} : {
        'text-valign': 'center',
        'text-halign': side,
        'text-margin-y': 0,
        'text-margin-x': n => (side === 'right' ? 4 : -4) / zoomOf(n),
    };

    /* Every function below is called for every element it applies to, each time that element
       is restyled; a plain value is worked out once. So a value most elements share is plain,
       and a selector — `[?icon]`, `[line = "dashed"]` — gives the others theirs. A `data()`
       value only ever sits behind a selector that says the element has that field: the engine
       warns about one that meets an element without it. */
    return [
        {
            selector: 'node',
            style: {
                'shape': 'ellipse',
                'background-color': toneColour,
                'background-image': 'none',
                'background-fit': 'none',
                'background-image-containment': 'inside',
                'background-clip': 'none',
                'width': n => (n.data('size') || 20) * held(n),
                'height': n => (n.data('size') || 20) * held(n),
                'border-width': n => 1.5 * held(n),
                'border-color': p.ground,
                'label': nameOf,
                'color': p.soft,
                'font-size': n => labelSize(n, k),
                'font-family': p.font,
                'text-valign': 'bottom',
                'text-margin-y': n => 3 / zoomOf(n),
                'text-wrap': 'ellipsis',
                'text-max-width': n => labelMaxPx(k) / zoomOf(n),
                'min-zoomed-font-size': minNamePx(k) * options.scale,
                'text-outline-color': p.ground,
                'text-outline-width': n => 0.22 * labelSize(n, k),
                'text-outline-opacity': 0.95,
                'transition-property': 'opacity, background-opacity',
                'transition-duration': reducedMotion() ? 0 : 160,
                'outline-width': 0,
                'outline-color': p.ring,
                'outline-offset': 2,
                ...beside,
            },
        },
        { selector: 'node[?shape]', style: { 'shape': 'data(shape)' } },
        {
            selector: 'node[?icon]',
            style: {
                'background-image': iconFor,
                'background-width': n => (n.data('size') || 20) * held(n) * 0.56,
                'background-height': n => (n.data('size') || 20) * held(n) * 0.56,
            },
        },
        { selector: 'node[?hub]', style: { 'font-weight': 600, 'color': p.fg } },
        // Settled or less important records stay on the map, quieter: they explain how something got here.
        { selector: 'node[?muted]', style: { 'background-opacity': 0.45, 'color': p.muted } },
        {
            // A box: the name inside, sized to fit, an icon before it. Drawn at the zoom like a diagram is.
            selector: 'node[display = "box"]',
            style: {
                'shape': 'round-rectangle',
                'label': nameOf,
                'width': n => n.data('boxW') || 120 * k,
                'height': n => n.data('boxH') || 36 * k,
                'background-color': p.raised,
                'background-opacity': 1,
                'background-width': icon.size,
                'background-height': icon.size,
                'background-position-x': icon.at,
                'background-position-y': '50%',
                'border-width': 1.5,
                'border-color': toneColour,
                'color': p.fg,
                'font-size': 12.5 * k,
                'font-weight': n => (n.data('hub') || n.data('root') ? 600 : 400),
                'text-valign': 'center',
                'text-halign': 'center',
                'text-margin-y': 0,
                'text-margin-x': n => (n.data('icon') ? icon.shift : 0),
                'text-wrap': 'wrap',
                'text-max-width': n => (n.data('boxW') || 120 * k) - (n.data('icon') ? 44 : 20) * k,
                'line-height': 1.35,
                'text-outline-width': 0,
                'outline-offset': 3,
                'min-zoomed-font-size': 0,
            },
        },
        { selector: 'node[display = "box"][?shape]', style: { 'shape': 'data(shape)' } },
        { selector: 'node[display = "box"][?muted]', style: { 'background-opacity': 0.6, 'border-opacity': 0.6, 'color': p.muted } },
        /* A place a record can go — the "add a step" at the end of a flow: not filled, a dashed
           border and its "+" in its tone, the muted one unless it has its own. A click opens it. */
        {
            selector: 'node[?placeholder]',
            style: {
                'background-opacity': 0,
                'border-style': 'dashed',
                'border-dash-pattern': [5, 3],
                'border-color': toneColour,
                'border-opacity': 1,
                'border-width': n => (box(n) ? 1.5 : 1.5 * held(n)),
                'color': p.soft,
            },
        },
        // A group that holds records — a compound node. A whisper of its tone, its name at the top,
        // held at a screen size around dots like the names inside it.
        {
            selector: ':parent',
            style: {
                'shape': 'round-rectangle',
                'background-color': toneColour,
                'background-opacity': 0.07,
                'background-image': 'none',
                'border-width': 1.5,
                'border-style': 'dashed',
                'border-color': toneColour,
                'border-opacity': 0.7,
                'padding': 18,
                'text-valign': 'top',
                'text-halign': 'center',
                'text-margin-y': -6,
                'font-weight': 600,
                'color': p.fg,
                'font-size': 12 * k,
                'text-outline-width': 0,
                'text-background-color': p.ground,
                'text-background-opacity': 0.9,
                'text-background-padding': 3,
                'text-background-shape': 'round-rectangle',
                ...(options.nodes === 'box' ? {} : {
                    'font-size': n => 12 * k / zoomOf(n),
                    'text-margin-y': n => -6 / zoomOf(n),
                    'text-background-padding': n => 3 / zoomOf(n),
                }),
            },
        },
        // A group folded away (expand-collapse): its name inside, dashed, holding its count.
        {
            selector: 'node.cy-expand-collapse-collapsed-node',
            style: {
                'shape': 'round-rectangle',
                'width': n => Math.max(90 * k, (n.data('boxW') || 90 * k)),
                'height': 34,
                'background-color': toneColour,
                'background-opacity': 0.16,
                'border-width': 1.5,
                'border-style': 'dashed',
                'border-color': toneColour,
                'text-valign': 'center',
                'text-margin-y': 0,
                'color': p.fg,
                'font-weight': 600,
            },
        },
        // A name there was no room for. Declared before everything that insists on a name, which wins over it.
        { selector: 'node.unlabelled', style: { 'label': '' } },
        {
            selector: 'node[?root], node.focus',
            style: { 'border-width': n => (box(n) ? 2.5 : 3 * held(n)), 'border-color': p.selected, 'color': p.fg, 'font-weight': 600, 'label': nameOf },
        },
        /* A run (43-run.js): drawn on the border, a ring outside it and a halo — never the fill, so
           a record keeps its tone — and never by colour alone: what is running breathes, what is
           waiting, next or skipped is dashed, and what failed is heavier. */
        {
            selector: 'node[state = "next"]',
            style: {
                'border-style': 'dashed',
                'border-dash-pattern': [5, 3],
                'border-color': p.brand,
                'border-opacity': 0.6,
                'border-width': n => (box(n) ? 2 : 2 * held(n)),
            },
        },
        {
            // The branch not taken: quieter, as a muted record is, and dashed.
            selector: 'node[state = "skipped"]',
            style: {
                'border-style': 'dashed',
                'border-dash-pattern': [5, 3],
                'border-color': n => (box(n) ? toneColour(n) : p.line),
                'border-opacity': 0.6,
                'background-opacity': n => (box(n) ? 0.6 : 0.45),
                'color': p.muted,
            },
        },
        {
            selector: 'node[state = "running"], node[state = "waiting"], node[state = "done"], node[state = "failed"]',
            style: {
                'outline-width': n => (box(n) ? 2 : 2 * held(n)),
                'outline-offset': n => (box(n) ? 3 : 2 * held(n)),
                'outline-opacity': 1,
                'outline-style': 'solid',
            },
        },
        {
            selector: 'node[state = "running"]',
            style: {
                'outline-color': run.agent,
                'underlay-color': run.agent,
                // `breath` is the run's timer; without it — reduced motion, a hidden tab — the halo rests half lit.
                'underlay-opacity': n => 0.08 + 0.22 * (n.data('breath') ?? 0.5),
                'underlay-padding': n => (box(n) ? 9 : 9 * held(n)),
                'underlay-shape': n => (box(n) ? 'round-rectangle' : 'ellipse'),
            },
        },
        { selector: 'node[state = "waiting"]', style: { 'outline-color': run.warn, 'outline-style': 'dashed' } },
        { selector: 'node[state = "done"]', style: { 'outline-color': run.go } },
        { selector: 'node[state = "failed"]', style: { 'outline-color': run.danger, 'outline-width': n => (box(n) ? 3.5 : 3.5 * held(n)) } },
        {
            selector: 'edge',
            style: {
                'width': edgeWidth,
                'curve-style': options.curve,
                'taxi-direction': options.direction === 'LR' || options.direction === 'RL' ? 'horizontal' : 'vertical',
                'taxi-turn': '50%',
                'line-color': p.link,
                'line-style': 'solid',
                'line-dash-pattern': [6, 4],
                'target-arrow-color': p.link,
                'source-arrow-color': p.link,
                ...arrows(options.arrows),
                'arrow-scale': options.nodes === 'box' ? 0.9 : 0.7,
                // The line fades, not the label on it — arrowheads fade with the line.
                'line-opacity': strength,
                'label': '',
                'font-size': (dots ? 10 : 11) * k,
                'font-family': p.font,
                'color': p.soft,
                'text-background-color': p.ground,
                'text-background-opacity': 0.92,
                'text-background-padding': 2,
                'text-background-shape': 'round-rectangle',
                'text-rotation': options.nodes === 'box' ? 'none' : 'autorotate',
                'transition-property': 'opacity',
                'transition-duration': reducedMotion() ? 0 : 160,
                ...route,
            },
        },
        { selector: 'edge[?tone]', style: { 'line-color': edgeTone, 'target-arrow-color': edgeTone, 'source-arrow-color': edgeTone } },
        { selector: 'edge[line = "dashed"]', style: { 'line-style': 'dashed' } },
        { selector: 'edge[line = "dotted"]', style: { 'line-style': 'dotted', 'line-dash-pattern': [1.5, 3.5] } },
        ...['none', 'target', 'source', 'both'].map(a => ({ selector: `edge[arrow = "${a}"]`, style: arrows(a) })),
        ...(options.edgeLabels === 'always' ? [{ selector: 'edge[?label]', style: { 'label': 'data(label)', ...edgeName } }] : []),
        // The links of a folded group, redrawn to it: straight, so every link between the same
        // two ends is one line rather than a fan of parallel curves.
        { selector: 'edge.cy-expand-collapse-meta-edge', style: { 'curve-style': 'straight' } },
        { selector: 'edge[?muted]', style: { 'line-opacity': 0.6 * strength } },
        // A bridge between two islands is quieter than the links inside them until its record is pointed at.
        { selector: 'edge[?across]', style: { 'line-opacity': 0.85 * strength } },
        // A run's links: each in its target's state unless it has its own (43-run.js).
        { selector: 'edge[run = "next"]', style: { 'line-style': 'dashed', 'line-dash-pattern': [6, 4], ...lineIn(p.brand), 'line-opacity': 0.5 } },
        {
            selector: 'edge[run = "skipped"]',
            style: { 'line-style': 'dashed', 'line-dash-pattern': [6, 4], ...lineIn(p.link), 'line-opacity': 0.6 },
        },
        // The way the run went: data arrived where it waits as much as where it was done with.
        { selector: 'edge[run = "waiting"], edge[run = "done"]', style: { 'line-style': 'solid', ...lineIn(run.go), 'line-opacity': 1 } },
        { selector: 'edge[run = "failed"]', style: { 'line-style': 'solid', ...lineIn(run.danger), 'line-opacity': 1, 'width': e => 1.5 * edgeWidth(e) } },
        {
            // Data flowing now: dashes the run's timer moves from the source to the target.
            selector: 'edge[run = "running"]',
            style: {
                'line-style': 'dashed',
                'line-dash-pattern': FLOW_DASH,
                'line-dash-offset': e => e.data('dash') ?? 0,
                ...lineIn(run.agent),
                'line-opacity': 1,
                'width': e => 1.5 * edgeWidth(e),
            },
        },

        { selector: '.hidden', style: { 'display': 'none' } },
        { selector: '.dim', style: { 'opacity': 0.1, 'text-opacity': 0 } },
        // A name under the veil (41-light.js): hidden, as a dimmed one is.
        { selector: '.hushed', style: { 'text-opacity': 0 } },
        { selector: 'node.lit', style: { 'color': p.fg, 'label': nameOf, ...raise(10) } },
        {
            selector: 'edge.lit',
            style: { 'line-opacity': 1, 'width': e => lineWidth(e, Math.max(2, (e.data('weight') || 1) * 1.6) * held(e)), ...raise(10) },
        },
        ...(options.edgeLabels === 'none' ? [] : [{ selector: 'edge.lit[?label]', style: { 'label': 'data(label)', ...edgeName } }]),
        {
            // A match: a ring in the text colour, which stands out on every tone, inside a halo
            // in the accent, which stands out on the ground — so it reads whatever the tone.
            selector: 'node.match',
            style: {
                'border-width': n => (box(n) ? 2.5 : 2.5 * held(n)),
                'border-color': p.fg,
                'underlay-color': p.accent,
                'underlay-opacity': 0.55,
                'underlay-padding': n => (box(n) ? 5 : 6 * held(n)),
                'underlay-shape': n => (box(n) ? 'round-rectangle' : 'ellipse'),
                'color': p.fg,
                'label': nameOf,
            },
        },
        { selector: 'node:selected', style: { 'border-width': n => (box(n) ? 2.5 : 3 * held(n)), 'border-color': p.selected, 'color': p.fg, 'label': nameOf } },
        { selector: 'edge:selected', style: { 'line-opacity': 1, 'line-color': p.selected, 'target-arrow-color': p.selected, 'source-arrow-color': p.selected } },
        // The keyboard's place: a ring outside the record, in the focus ring's colour — over a run's ring.
        {
            selector: 'node.keyed',
            style: {
                'outline-width': n => (box(n) ? 3 : 3 * held(n)),
                'outline-color': p.ring,
                'outline-style': 'solid',
                'outline-opacity': 1,
                'label': nameOf,
                'color': p.fg,
                ...raise(20),
            },
        },
        { selector: '.entering', style: { 'opacity': 0 } },

        // Drawing a link (cytoscape-edgehandles): the line follows the pointer in the brand colour.
        { selector: '.eh-handle', style: { 'width': 10, 'height': 10, 'shape': 'ellipse', 'background-color': p.brand, 'border-width': 0, 'label': '', 'background-image': 'none' } },
        { selector: '.eh-source, .eh-target', style: { 'border-width': 3, 'border-color': p.brand } },
        { selector: '.eh-preview, .eh-ghost-edge', style: { 'line-color': p.brand, 'target-arrow-color': p.brand, 'target-arrow-shape': 'triangle', 'line-style': 'dashed', 'line-opacity': 1, 'width': 2 } },
        { selector: '.eh-ghost-edge.eh-preview-active', style: { 'opacity': 0 } },
        { selector: '.eh-ghost-node', style: { 'width': 1, 'height': 1, 'opacity': 0, 'label': '' } },
    ].concat(resolveRules(extra, colours));
}
