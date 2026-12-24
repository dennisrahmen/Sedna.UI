/* ═══════════════════════════════════════════════════════════════════════════
   GENERATED FILE — DO NOT EDIT.

   Built by build/bundle-js.sh from src/Sedna.UI/graph-parts/. Edit the part
   that owns the behaviour and re-run that script; a guard test fails the build
   if this file and the parts disagree. Adding a part needs no change here —
   the directory is the source of truth.

   Contents, in load order:
     00-imports.js
     10-model.js
     20-tokens.js
     21-icons.js
     22-style.js
     30-layouts.js
     31-islands.js
     40-view.js
     41-light.js
     42-filter.js
     43-run.js
     50-minimap.js
     51-tip.js
     52-keyboard.js
     53-menu.js
     54-detail.js
     55-controls.js
     56-edge-tools.js
     60-export.js
     61-plugins.js
     70-graph.js
     99-exports.js
   ═══════════════════════════════════════════════════════════════════════════ */

/* ── 00-imports.js ──────────────────────────────────────────────── */
/* Sedna.UI — the graph.
   ───────────────────────────────────────────────────────────────────────────
   An ES module, imported by Sedna.UI.js the first time a page shows a `[data-graph]`
   element. No app references this file: a page without a graph never downloads it,
   or the engine below it.

   cytoscape.js draws the canvas and runs the layouts. Everything a reader sees AROUND
   the canvas — the toolbar, the legend, the filters, the panel beside it, the tooltip,
   the empty state, the minimap's frame — is the app's own markup with the library's
   classes. What this module adds is the part markup cannot be:

     * the records, read from the app's markup, a URL or a call, into one model;
     * every colour on the canvas taken from a Sedna.UI token, repainted whenever the
       theme, the variant, the colour-vision setting or forced colours change;
     * layouts that read a real graph well — islands per group, rings around a record,
       hierarchies, compound groups — and names placed the way a map places them;
     * filters, search, focus, selection and the controls that drive them;
     * a keyboard and screen-reader model for a surface that is otherwise a picture;
     * the minimap, the SVG and PNG export, and the plugins, loaded when first used.

   The parts in graph-parts/ are this one module cut into files. They share its
   top-level scope: only 00 imports and only 99 exports. See graph-parts/CLAUDE.md.
   ─────────────────────────────────────────────────────────────────────────── */
// At the address this module itself came from, query included: a browser may answer a second import
// of an address that failed from memory, so the loader asks for a module that did not arrive at
// another one, and its engine has to follow.
const { default: cytoscape } = await import(new URL('../lib/cytoscape/cytoscape.js' + new URL(import.meta.url).search, import.meta.url).href);

/* ── 10-model.js ──────────────────────────────────────────────── */
/* ── The model ────────────────────────────────────────────────────────────────
   A graph's records arrive three ways and all three end as the same plain model:

     1. markup    `li[data-node]` and `li[data-edge]` inside the graph's
                  `[data-graph-data]` list — or the list `data-graph-data="#id"` names.
                  Read once, and again whenever the list changes, so a Blazor render
                  that adds a record adds it to the drawing.
     2. a URL     `data-graph-src="/api/graph"`, fetched as JSON { nodes, edges }. The
                  records never cross a Blazor circuit.
     3. a call    graph.set({ nodes, edges }) from script; ISednaGraph.SetDataAsync.

   A node:  { id, label, kind, tone, tones, shape, icon, group, cluster, parent,
              weight, muted, root, hub, href, meta, tags, x, y, display, state, placeholder,
              fields }
   An edge: { id, source, target, label, kind, tone, line, weight, arrow, muted, state, fields }

   In markup each is the attribute of the same name — `data-tone="3"`, `data-muted` —
   and the element's text is its label unless `data-label` says otherwise, so the list
   reads as sentences to a screen reader ("Orders API reads the orders database") while
   the canvas writes the short form ("reads"). Every other `data-*` attribute is kept
   in `fields`, which is what a filter or a tooltip slot can name.
   ─────────────────────────────────────────────────────────────────────────── */

/* A tone is one of the series the stylesheet's .series-* classes paint — so a legend
   swatch and the canvas are one colour by construction — or a token name. Never a
   literal colour: nothing on the canvas bypasses the theme. */
const TONE_TOKENS = {
    '1': '--viz-1', '2': '--viz-2', '3': '--viz-3', '4': '--viz-4', '5': '--viz-5', '6': '--viz-6',
    go: '--go-mark', warn: '--warn-mark', danger: '--danger-mark', info: '--info-mark',
    muted: '--muted', brand: '--brand-soft', secret: '--secret-mark', accent: '--accent-text',
};

/* Friendly names first, then cytoscape's own, which are accepted as they are. The
   rounded variants are the default drawing of a polygon: a hard corner reads as a
   different shape at 14 pixels. */
const SHAPES = {
    circle: 'ellipse', dot: 'ellipse', ellipse: 'ellipse',
    square: 'rectangle', rectangle: 'rectangle', rounded: 'round-rectangle', box: 'round-rectangle',
    diamond: 'round-diamond', hexagon: 'round-hexagon', octagon: 'round-octagon',
    pentagon: 'round-pentagon', heptagon: 'round-heptagon', triangle: 'round-triangle', tag: 'round-tag',
    star: 'star', barrel: 'barrel', rhomboid: 'rhomboid', vee: 'vee', pill: 'round-rectangle',
    'round-rectangle': 'round-rectangle', 'round-diamond': 'round-diamond', 'round-hexagon': 'round-hexagon',
    'round-octagon': 'round-octagon', 'round-pentagon': 'round-pentagon', 'round-heptagon': 'round-heptagon',
    'round-triangle': 'round-triangle', 'round-tag': 'round-tag', 'cut-rectangle': 'cut-rectangle',
    'bottom-round-rectangle': 'bottom-round-rectangle', 'concave-hexagon': 'concave-hexagon',
};

const LINES = new Set(['solid', 'dashed', 'dotted']);
// A lookup that answers only for its own keys: `data-tone="constructor"` is not a tone.
const own = (table, key) => (Object.hasOwn(table, key) ? table[key] : undefined);

// The app's own fields of a record: the ones in `fields` and every plain value the record
// carries that the model does not read itself.
function fieldsOf(raw, kept) {
    const fields = Object.create(null);
    for (const [k, v] of Object.entries(raw.fields || {})) fields[k] = v;
    for (const [k, v] of Object.entries(raw)) {
        if (!kept.has(k) && (typeof v !== 'object' || v === null)) fields[k] = v;
    }
    return fields;
}
const ARROWS = new Set(['none', 'target', 'source', 'both']);
const WEIGHTS = { light: 0.6, thin: 0.6, normal: 1, heavy: 2, strong: 2, bold: 2.6 };
// Where a run has got to (43-run.js). A record with none is a step the run has not reached.
const STATES = new Set(['next', 'running', 'waiting', 'done', 'failed', 'skipped']);

let warned = new Set();
function warnOnce(key, message) {
    if (warned.has(key)) return;
    warned.add(key);
    console.warn('Sedna.UI graph: ' + message);
}

function toneOf(value) {
    if (value === undefined || value === null || value === '') return null;
    const t = String(value).trim();
    if (own(TONE_TOKENS, t)) return t;
    if (/^series-/.test(t) && own(TONE_TOKENS, t.slice(7))) return t.slice(7);
    if (/^--[a-z0-9-]+$/i.test(t)) return t;
    warnOnce('tone:' + t, `"${t}" is not a tone. Use 1–6, go, warn, danger, info, muted, brand, secret, accent, or a token name.`);
    return null;
}

const tokenOfTone = tone => (tone ? (own(TONE_TOKENS, tone) || tone) : null);

function stateOf(value) {
    const s = text(value);
    if (!s) return null;
    if (STATES.has(s)) return s;
    warnOnce('state:' + s, `"${s}" is not a run state. Use next, running, waiting, done, failed or skipped.`);
    return null;
}

function flag(value) {
    if (value === true || value === false) return value;
    if (value === undefined || value === null) return false;
    const s = String(value).trim().toLowerCase();
    return s === '' || s === 'true' || s === '1' || s === 'yes';
}

function number(value) {
    if (value === undefined || value === null || value === '') return null;
    const n = Number(value);
    return Number.isFinite(n) ? n : null;
}

function text(value) {
    if (value === undefined || value === null) return null;
    const s = String(value).trim();
    return s.length ? s : null;
}

const camel = s => String(s).replace(/-([a-z0-9])/g, (_, c) => c.toUpperCase());

function listOf(value) {
    if (value === undefined || value === null || value === '') return [];
    if (Array.isArray(value)) return value.map(String).filter(Boolean);
    return String(value).split(/[\s,]+/).filter(Boolean);
}

const NODE_KEYS = new Set(['id', 'node', 'label', 'kind', 'tone', 'tones', 'shape', 'icon', 'group', 'cluster',
    'parent', 'weight', 'muted', 'root', 'hub', 'href', 'meta', 'tags', 'x', 'y', 'display', 'state', 'placeholder', 'fields']);
const EDGE_KEYS = new Set(['id', 'edge', 'source', 'target', 'label', 'kind', 'tone', 'line', 'weight', 'arrow',
    'muted', 'state', 'fields']);

function node(raw) {
    const id = text(raw.id ?? raw.node);
    if (!id) return null;
    const tones = Object.create(null);
    for (const [k, v] of Object.entries(raw.tones || {})) {
        const t = toneOf(v);
        if (t) tones[camel(k)] = t;
    }
    const fields = fieldsOf(raw, NODE_KEYS);
    const shape = text(raw.shape);
    if (shape && !own(SHAPES, shape)) warnOnce('shape:' + shape, `"${shape}" is not a shape; drawing a circle.`);
    const display = text(raw.display);
    // A place a record can go: its "+" unless the app chose another icon.
    const placeholder = flag(raw.placeholder);
    return {
        id,
        label: text(raw.label) ?? id,
        kind: text(raw.kind),
        tone: toneOf(raw.tone),
        tones,
        shape: shape ? (own(SHAPES, shape) || null) : null,
        icon: text(raw.icon) ?? (placeholder ? 'ri-add-line' : null),
        group: text(raw.group),
        cluster: text(raw.cluster),
        parent: text(raw.parent),
        weight: number(raw.weight),
        muted: flag(raw.muted),
        root: flag(raw.root),
        hub: flag(raw.hub),
        href: text(raw.href),
        meta: text(raw.meta),
        tags: listOf(raw.tags),
        x: number(raw.x),
        y: number(raw.y),
        display: display === 'box' || display === 'dot' ? display : null,
        state: stateOf(raw.state),
        placeholder,
        fields,
    };
}

function edge(raw, seen) {
    const source = text(raw.source), target = text(raw.target);
    if (!source || !target) return null;
    let id = text(raw.id ?? raw.edge);
    if (!id) {
        // A stable id for an edge the app did not name, so a re-read keeps the same one
        // for the same line: its ends, and how many lines between them came before it.
        const base = source + '→' + target;
        const n = (seen.get(base) || 0) + 1;
        seen.set(base, n);
        id = n === 1 ? base : base + '#' + n;
    }
    const fields = fieldsOf(raw, EDGE_KEYS);
    const line = text(raw.line);
    const arrow = text(raw.arrow);
    const w = raw.weight;
    return {
        id,
        source,
        target,
        label: text(raw.label),
        kind: text(raw.kind),
        tone: toneOf(raw.tone),
        line: line && LINES.has(line) ? line : 'solid',
        weight: typeof w === 'string' && own(WEIGHTS, w) ? WEIGHTS[w] : (number(w) ?? 1),
        arrow: arrow && ARROWS.has(arrow) ? arrow : null,
        muted: flag(raw.muted),
        state: stateOf(raw.state),
        fields,
    };
}

/* Checks what the app handed over and drops what cannot be drawn, saying so once:
   a duplicate id, an edge whose end is not a record, a parent that does not exist. */
function normalise(data) {
    const nodes = [];
    const byId = new Map();
    for (const raw of (data && data.nodes) || []) {
        const n = node(raw || {});
        if (!n) continue;
        if (byId.has(n.id)) {
            warnOnce('dup:' + n.id, `two records share the id "${n.id}"; the second is ignored.`);
            continue;
        }
        byId.set(n.id, n);
        nodes.push(n);
    }
    for (const n of nodes) {
        if (n.parent && (!byId.has(n.parent) || n.parent === n.id)) {
            warnOnce('parent:' + n.parent, `"${n.id}" names the parent "${n.parent}", which is not a record.`);
            n.parent = null;
        }
    }
    // A cycle of parents cannot be drawn: break it at the record that closes it.
    for (const n of nodes) {
        const chain = new Set([n.id]);
        let p = n.parent ? byId.get(n.parent) : null;
        while (p) {
            if (chain.has(p.id)) {
                warnOnce('cycle:' + n.id, `the parents of "${n.id}" form a cycle; it is drawn without one.`);
                n.parent = null;
                break;
            }
            chain.add(p.id);
            p = p.parent ? byId.get(p.parent) : null;
        }
    }
    const edges = [];
    const seen = new Map();
    const edgeIds = new Set();
    let dropped = 0;
    for (const raw of (data && data.edges) || []) {
        const e = edge(raw || {}, seen);
        if (!e) continue;
        if (!byId.has(e.source) || !byId.has(e.target)) {
            dropped++;
            continue;
        }
        if (edgeIds.has(e.id) || byId.has(e.id)) {
            warnOnce('edup:' + e.id, `the id "${e.id}" is used twice; the second link is ignored.`);
            continue;
        }
        edgeIds.add(e.id);
        edges.push(e);
    }
    if (dropped) warnOnce('dangling:' + dropped, `${dropped} link(s) name a record that is not in the graph and are not drawn.`);
    return { nodes, edges };
}

/* ── Reading the app's markup ──────────────────────────────────────────────── */

function readList(el) {
    const named = el.getAttribute('data-graph-data');
    const lists = named && named.charAt(0) === '#'
        ? [document.getElementById(named.slice(1))].filter(Boolean)
        : Array.from(el.querySelectorAll('[data-graph-data]'));
    return lists;
}

function fromElement(li, isEdge) {
    const raw = Object.create(null);
    for (const [k, v] of Object.entries(li.dataset)) {
        // data-tone-<name> is a colouring; data-toner is a field of the app's own.
        if (/^tone[A-Z]/.test(k)) {
            raw.tones = raw.tones || Object.create(null);
            raw.tones[k.charAt(4).toLowerCase() + k.slice(5)] = v;
            continue;
        }
        raw[k] = v;
    }
    if (raw.label === undefined) raw.label = li.textContent.replace(/\s+/g, ' ').trim();
    if (isEdge) raw.id = raw.edge || undefined;
    else raw.id = raw.node;
    delete raw.node;
    delete raw.edge;
    return raw;
}

function readMarkup(el) {
    const lists = readList(el);
    if (!lists.length) return null;
    const nodes = [], edges = [];
    for (const list of lists) {
        for (const li of list.querySelectorAll('[data-node]')) nodes.push(fromElement(li, false));
        for (const li of list.querySelectorAll('[data-edge]')) edges.push(fromElement(li, true));
    }
    return { nodes, edges };
}

/* Whether a node or an edge matches a filter's field: the named property, else the
   field of that name, else its camelCase form — `data-team-lead` is `teamLead`. */
function valueOf(item, field) {
    if (field !== 'fields' && Object.hasOwn(item, field)) return item[field];
    const f = item.fields || {};
    if (Object.hasOwn(f, field)) return f[field];
    const c = camel(field);
    return Object.hasOwn(f, c) ? f[c] : undefined;
}

/* ── 20-tokens.js ──────────────────────────────────────────────── */
/* ── Colour, from the tokens ──────────────────────────────────────────────────
   A canvas cannot paint `var(--viz-2)`. A probe element can resolve it: the browser
   works the token out through every layer of the theme — variant, colour vision,
   contrast, forced colours, an app's own brand file — and a one-pixel canvas turns
   whatever it serialises as (`rgb()`, `color(srgb …)` for a color-mix() token) into the
   rgba() cytoscape parses. Cached per token until the theme changes.

   The background a label is outlined against is not a token at all: it is whatever
   the graph actually sits on, read from the nearest ancestor that paints one. A graph
   in a card outlines its labels in the card's colour, one on the page in the page's.
   ─────────────────────────────────────────────────────────────────────────── */

function colourReader(host) {
    // Outside forced colours, which would answer every token with the page's own text colour.
    const probe = document.createElement('span');
    probe.setAttribute('aria-hidden', 'true');
    probe.style.cssText = 'position:absolute;width:0;height:0;overflow:hidden;visibility:hidden;pointer-events:none;forced-color-adjust:none';
    host.appendChild(probe);
    const pixel = document.createElement('canvas');
    pixel.width = pixel.height = 1;
    const ctx = pixel.getContext('2d', { willReadFrequently: true });
    const cache = new Map();
    const forced = matchMedia('(forced-colors: active)');

    /* A series keeps its hue in forced colours and takes the reader's own ink with it, so it is
       seen on their ground whichever way round that is — as a chart's marks and the legend's
       swatches do (71-forced-colors.css). Every other token is a system colour there already. */
    const inkOf = name => forced.matches && /^--viz-\d$/.test(name)
        ? `color-mix(in oklab, var(${name}) 55%, CanvasText)`
        : `var(${name})`;

    // Whatever the browser serialised, as rgba() — by painting it and reading it back.
    function rgba(value, fallback) {
        if (!value || value === 'transparent') return fallback;
        if (/^rgba?\(/.test(value) && !/\//.test(value)) return value;
        // A value the canvas cannot parse would leave the previous fill in place; it is
        // painted as transparent instead, which reads back as the fallback.
        ctx.clearRect(0, 0, 1, 1);
        ctx.fillStyle = CSS.supports('color', value) ? value : 'transparent';
        ctx.fillRect(0, 0, 1, 1);
        const [r, g, b, a] = ctx.getImageData(0, 0, 1, 1).data;
        if (a === 0) return fallback;
        return a === 255 ? `rgb(${r}, ${g}, ${b})` : `rgba(${r}, ${g}, ${b}, ${(a / 255).toFixed(3)})`;
    }

    return {
        token(name, fallback) {
            if (!name) return fallback;
            if (!cache.has(name)) {
                probe.style.color = '';
                probe.style.color = inkOf(name);
                cache.set(name, rgba(getComputedStyle(probe).color, null));
            }
            return cache.get(name) ?? fallback;
        },
        // The colour behind the graph: the first ancestor that paints a background.
        ground(fallback) {
            if (!cache.has('@ground')) {
                let value = null;
                for (let el = host; el && el.nodeType === 1; el = el.parentElement) {
                    const bg = getComputedStyle(el).backgroundColor;
                    if (bg && bg !== 'transparent' && !/rgba\(\s*0,\s*0,\s*0,\s*0\s*\)/.test(bg)) {
                        value = rgba(bg, null);
                        if (value) break;
                    }
                }
                cache.set('@ground', value ?? this.token('--surface-content', null) ?? this.token('--bg', null));
            }
            return cache.get('@ground') ?? fallback;
        },
        font() {
            if (!cache.has('@font')) cache.set('@font', getComputedStyle(host).fontFamily || 'system-ui, sans-serif');
            return cache.get('@font');
        },
        clear: () => cache.clear(),
        /* Every colour read so far, read again: whether any of them changed. The page's
           <html> changes attributes for many reasons besides the theme — a dialog locking
           the scroll, a class an app toggles — and repainting a large graph for nothing
           restyles every element in it. */
        refresh() {
            const before = new Map(cache);
            cache.clear();
            let moved = false;
            for (const [key, value] of before) {
                const now = key === '@ground' ? this.ground(null) : key === '@font' ? this.font() : this.token(key, null);
                if ((now ?? null) !== (value ?? null)) moved = true;
            }
            return moved;
        },
        remove: () => probe.remove(),
        probe,
    };
}

/* The neutral colours every drawing uses, resolved once per paint. Tokens only, and no
   literal behind them: a token the page does not declare leaves the probe's colour to
   inherit, so it reads as the text around the graph rather than failing. */
function palette(colours) {
    const c = (token, fallback) => colours.token(token, fallback);
    const fg = c('--fg');
    return {
        fg,
        soft: c('--fg-soft', fg),
        muted: c('--muted', fg),
        line: c('--border-strong', fg),
        // A link, which has to be seen against the ground by itself.
        link: c('--graph-line', c('--border-strong', fg)),
        border: c('--border', fg),
        brand: c('--brand-soft', fg),
        // The mark on the one chosen — the selected record and link, the root and the record in focus.
        selected: c('--selected', c('--brand-soft', fg)),
        accent: c('--accent-text', fg),
        ring: c('--focus-ring', fg),
        raised: c('--surface-raised-2', c('--card-bg')),
        tint: c('--brand-tint', c('--card-bg')),
        ground: colours.ground(c('--card-bg')),
        font: colours.font(),
    };
}

// A colour with its alpha replaced — for a group's fill, drawn at a whisper of its tone.
function withAlpha(colour, alpha) {
    const m = /rgba?\(\s*(\d+),\s*(\d+),\s*(\d+)/.exec(colour || '');
    return m ? `rgba(${m[1]}, ${m[2]}, ${m[3]}, ${alpha})` : colour;
}

/* ── 21-icons.js ──────────────────────────────────────────────── */
/* ── Icons on the canvas ──────────────────────────────────────────────────────
   `data-icon="ri-server-line"` puts the Remix Icon glyph inside a record. The canvas
   cannot use the icon font's classes, so the glyph is read from the class's own
   `::before` content, drawn once onto a small canvas in the colour it needs, and handed
   to cytoscape as an image. The font is the one the stylesheet already loads; a glyph
   asked for before it has arrived is drawn again once it has.

   Nothing is fetched: an icon the font does not have draws nothing, and says so once.
   ─────────────────────────────────────────────────────────────────────────── */

function iconPainter(host) {
    const probe = document.createElement('i');
    probe.setAttribute('aria-hidden', 'true');
    probe.style.cssText = 'position:absolute;width:0;height:0;overflow:hidden;visibility:hidden;pointer-events:none';
    host.appendChild(probe);
    const glyphs = new Map();
    const images = new Map();
    let fontReady = null;

    function glyph(cls) {
        // A probe out of the document has no style to read — its graph was taken down — and
        // would call every class unknown.
        if (!probe.isConnected) return null;
        if (!glyphs.has(cls)) {
            probe.className = cls;
            const style = getComputedStyle(probe, '::before');
            // The icon's own string only: the stylesheet writes `content: "\eb1c" / ""`, an empty
            // alternative text after the slash, and the computed value keeps both.
            const first = /^\s*(["'])((?:\\.|(?!\1)[^\\])*)\1/.exec(style.content || '');
            const ch = first ? first[2].replace(/\\(.)/g, '$1') : '';
            glyphs.set(cls, ch ? { ch, family: style.fontFamily } : null);
            if (!ch) warnOnce('icon:' + cls, `"${cls}" is not a Remix Icon class; the record is drawn without it.`);
        }
        return glyphs.get(cls);
    }

    return {
        /* Resolves once the icon font can draw — so the first paint has its icons.
           Settles either way: a page that blocks the font still gets its graph. */
        ready() {
            if (!fontReady) {
                fontReady = (document.fonts && document.fonts.load
                    ? document.fonts.load('32px remixicon').catch(() => null)
                    : Promise.resolve()).then(() => { glyphs.clear(); images.clear(); });
            }
            return fontReady;
        },
        // A data: URL of the glyph in `colour`, square, `px` CSS pixels at device resolution.
        image(cls, colour, px = 32) {
            if (!cls) return null;
            // Drawn at the frame's own resolution, CSS zoom included, and twice that again
            // for a record the reader zooms into.
            const scale = Math.min(Math.max(pixelRatioOf(host), 1), 3) * 2;
            const key = cls + '|' + colour + '|' + px + '|' + scale;
            if (images.has(key)) return images.get(key);
            const g = glyph(cls);
            if (!g) {
                images.set(key, null);
                return null;
            }
            const size = Math.round(px * scale);
            const canvas = document.createElement('canvas');
            canvas.width = canvas.height = size;
            const ctx = canvas.getContext('2d');
            ctx.fillStyle = colour;
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.font = `${Math.round(size * 0.86)}px ${g.family}`;
            ctx.fillText(g.ch, size / 2, size / 2 + size * 0.02);
            const url = canvas.toDataURL('image/png');
            images.set(key, url);
            return url;
        },
        clear: () => images.clear(),
        remove: () => probe.remove(),
    };
}

/* ── 22-style.js ──────────────────────────────────────────────── */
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

/* ── 30-layouts.js ──────────────────────────────────────────────── */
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

/* ── 31-islands.js ──────────────────────────────────────────────── */
/* ── Islands ──────────────────────────────────────────────────────────────────
   A large graph is read by its groups — a project and what is filed under it, a team
   and its services, a rack and its hosts — so it is laid out as islands: each
   `data-group` with its members, drawn by its own springs, and the islands packed in
   rows as wide as the frame, a `data-cluster`'s islands side by side.

   Springs alone never find that shape. A record works across groups, a link joins two
   of them, and cose pulls with the square of the distance — so the few long bridges
   pull harder than everything inside a group and the clusters melt into one ball.

   The record whose id IS a group's name is that group's heart: it is placed first, at
   the centre of its island. What joins several islands — a person in three teams, a
   shared library — is put between them, where its neighbours are.
   ─────────────────────────────────────────────────────────────────────────── */

/* The records of each connected part of the drawing, parents left out — by joining the ends
   of every link, which a large graph does in one pass rather than a search per part. */
function componentsOf(visible) {
    const up = new Map();
    const root = id => {
        let r = id;
        while (up.get(r) !== r) r = up.get(r);
        for (let x = id; up.get(x) !== r;) { const next = up.get(x); up.set(x, r); x = next; }
        return r;
    };
    visible.nodes().forEach(n => { up.set(n.id(), n.id()); });
    visible.edges().forEach(e => {
        const a = e.data('source'), b = e.data('target');
        if (!up.has(a) || !up.has(b)) return;
        const ra = root(a), rb = root(b);
        if (ra !== rb) up.set(ra, rb);
    });
    const parts = new Map();
    visible.nodes().forEach(n => {
        if (n.isParent()) return;
        const r = root(n.id());
        if (!parts.has(r)) parts.set(r, []);
        parts.get(r).push(n);
    });
    return parts.values();
}

/* Everything an island's shape is made from: its records in the order they are seeded, how
   large and how linked each is, its own links and their weights, and the spacing. */
function shapeKey(group, own, spacing) {
    const parts = [spacing];
    for (const n of group) {
        const d = n.data();
        parts.push(d.id, d.size, d.degree, d.display === 'box' ? d.boxW + 'x' + d.boxH : '');
    }
    own.forEach(e => {
        const d = e.data();
        parts.push(d.id, d.source, d.target, d.weight, d.across ? 1 : 0);
    });
    return parts.join('\u0001');
}

async function islands(cy, visible, aspect, spacing, box) {
    const nodes = visible.nodes().filter(n => !n.isParent());
    const gap = 36 * spacing;

    // Which island a record is on: its group's — or, for one in no group, the one island
    // all its neighbours are on, asked twice so a record reached only through another
    // ungrouped record finds it too.
    const home = new Map();
    nodes.forEach(n => {
        if (n.data('group')) home.set(n.id(), n.data('group'));
    });
    if (home.size === 0) return false;
    for (let pass = 0; pass < 2; pass++) {
        nodes.filter(n => !home.has(n.id())).forEach(n => {
            const theirs = new Set(n.neighborhood().nodes().not('.hidden').map(o => home.get(o.id())).filter(Boolean));
            if (theirs.size === 1) home.set(n.id(), [...theirs][0]);
        });
    }

    const members = new Map();
    nodes.forEach(n => {
        const island = home.get(n.id());
        if (island) {
            if (!members.has(island)) members.set(island, []);
            members.get(island).push(n);
        }
    });

    // An island's shape depends on nothing but its own records and links, so one that has
    // not changed since the last run comes out exactly as it did then — and is put back as
    // it was rather than sprung again. A filter that hides one group, or new data in one
    // island, re-lays out that island and packs the rest.
    const g = cy.scratch('_sedna');
    const shapes = g ? (g.islandShapes = g.islandShapes || new Map()) : new Map();
    const seen = new Set();

    // Each island on its own: seeded on a sunflower spiral, its heart at the centre,
    // then its own springs with the bridges left out. One run an island rather than one
    // over everything: cose weighs every record against every other in its run, so
    // twenty islands of thirty cost a twentieth of one run over six hundred.
    const shape = async (key, group) => {
        const eles = cy.collection(group);
        const own = eles.edgesWith(eles).not('.hidden');
        const sign = shapeKey(group, own, spacing);
        const kept = shapes.get(key) || [];
        const known = kept.find(k => k.sign === sign);
        seen.add(key);
        if (known) {
            cy.batch(() => group.forEach(n => n.position(known.at.get(n.id()))));
            return eles;
        }
        group.forEach((n, i) => {
            const r = gap * Math.sqrt(i);
            n.position({ x: r * Math.cos(i * golden), y: r * Math.sin(i * golden) });
        });
        if (group.length > 2 && own.nonempty()) await settled(springs(eles.union(own), group.length, spacing, { numIter: 400 }));
        // cose packs whatever is not connected on its own terms, so a record with no link
        // inside its island would be sent away from it. It is put back, round the shore.
        const tied = eles.filter(n => n.connectedEdges().intersection(own).nonempty());
        const loose = eles.not(tied);
        if (loose.nonempty()) {
            const core = tied.nonempty() ? tied.boundingBox({ includeLabels: false }) : { x1: 0, y1: 0, w: 0, h: 0 };
            const cx = core.x1 + core.w / 2;
            const cy0 = core.y1 + core.h / 2;
            const shore = Math.max(core.w, core.h) / 2;
            loose.forEach((n, j) => {
                const r = shore + gap * Math.sqrt(j + 1);
                n.position({ x: cx + r * Math.cos(j * golden), y: cy0 + r * Math.sin(j * golden) });
            });
        }
        // The last two shapes: a chip turned off and on again finds the island it had.
        shapes.set(key, [{ sign, at: new Map(group.map(n => [n.id(), Object.assign({}, n.position())])) }, ...kept].slice(0, 2));
        return eles;
    };

    const list = [];
    for (const [id, group] of members) {
        group.sort((a, b) => (a.id() === id ? -1 : b.id() === id ? 1 : (b.data('degree') || 0) - (a.data('degree') || 0) || byId(a, b)));
        const eles = await shape('group:' + id, group);
        const heart = cy.getElementById(id);
        const cluster = group[0].data('cluster') ?? (heart.nonempty() ? heart.data('cluster') : null) ?? '';
        list.push({ id, eles, cluster });
    }

    // A cluster no group reaches — records linked only among themselves — is an island of
    // its own, rather than waiting for neighbours that will never be placed.
    const orphans = new Set();
    for (const parted of componentsOf(visible)) {
        if (parted.length > 1 && parted.every(n => !home.has(n.id()))) {
            const group = parted.sort((a, b) => (b.data('degree') || 0) - (a.data('degree') || 0) || byId(a, b));
            group.forEach(n => orphans.add(n.id()));
            const eles = await shape('part:' + group[0].id(), group);
            list.push({ id: group[0].id(), eles, cluster: '' });
        }
    }
    // What is no island any more is forgotten.
    for (const key of [...shapes.keys()]) if (!seen.has(key)) shapes.delete(key);
    list.forEach(i => { i.box = i.eles.boundingBox({ includeLabels: false }); });

    // Packed in rows: a cluster's islands together, the biggest cluster first, rows as
    // wide as the frame is for its height — tried, not guessed, since islands differ.
    const weight = new Map();
    list.forEach(i => weight.set(i.cluster, (weight.get(i.cluster) ?? 0) + i.eles.length));
    list.sort((a, b) => weight.get(b.cluster) - weight.get(a.cluster)
        || (a.cluster < b.cluster ? -1 : a.cluster > b.cluster ? 1 : 0)
        || b.eles.length - a.eles.length || (a.id < b.id ? -1 : 1));
    const pack = (rowWidth, move) => {
        let x = 0, y = 0, rowHeight = 0, width = 0;
        const put = (eles, box) => {
            if (x > 0 && x + box.w > rowWidth) {
                x = 0;
                y += rowHeight + gap * 2;
                rowHeight = 0;
            }
            if (move) {
                const dx = x - box.x1;
                const dy = y - box.y1;
                eles.forEach(n => n.position({ x: n.position('x') + dx, y: n.position('y') + dy }));
            }
            width = Math.max(width, x + box.w);
            x += box.w + gap * 2;
            rowHeight = Math.max(rowHeight, box.h);
        };
        list.forEach(i => put(i.eles, i.box));
        return { put, scale: Math.min(aspect / Math.max(width, 1), 1 / Math.max(y + rowHeight, 1)) };
    };
    const widest = most(list, i => i.box.w, 1);
    const total = list.reduce((sum, i) => sum + i.box.w + gap * 2, 0);
    let rowWidth = widest;
    for (let k = 0, best = 0; k <= 48; k++) {
        const candidate = widest + (total - widest) * k / 48;
        const { scale } = pack(candidate, false);
        if (scale > best * 1.001) {
            best = scale;
            rowWidth = candidate;
        }
    }
    const { put } = pack(rowWidth, true);

    // The bridges, between the islands they join: at their neighbours' middle, pushed
    // out of any island that middle falls inside, to its shore. A pass at a time, so a
    // cluster's heart finds its islands and then its people find it.
    const shores = list.map(i => {
        const b = i.eles.boundingBox({ includeLabels: false });
        return { x: b.x1 + b.w / 2, y: b.y1 + b.h / 2, r: Math.max(b.w, b.h) / 2 + gap / 2 };
    });
    const placed = new Set([...home.keys(), ...orphans]);
    // A bridge is kept a record's breadth from everything already placed — an island's
    // members and the bridges before it — or two records land on top of each other.
    // A grid of what is placed, so the check stays local in a large graph.
    const cellSize = 64;
    const occupied = new Map();
    const occupy = (x, y, r) => {
        const key = Math.floor(x / cellSize) * 65536 + Math.floor(y / cellSize);
        if (!occupied.has(key)) occupied.set(key, []);
        occupied.get(key).push({ x, y, r });
    };
    const clear = (px, py, r) => {
        const cx = Math.floor(px / cellSize), cy1 = Math.floor(py / cellSize);
        for (let gx = cx - 1; gx <= cx + 1; gx++) {
            for (let gy = cy1 - 1; gy <= cy1 + 1; gy++) {
                for (const b of occupied.get(gx * 65536 + gy) ?? []) {
                    if (Math.hypot(px - b.x, py - b.y) < r + b.r) return false;
                }
            }
        }
        return true;
    };
    nodes.filter(n => placed.has(n.id())).forEach(n => occupy(n.position('x'), n.position('y'), Math.max(n.data('size') || 20, 20) * 0.75));
    let waiting = nodes.filter(n => !placed.has(n.id())).toArray().sort((a, b) => (b.data('degree') || 0) - (a.data('degree') || 0) || byId(a, b));
    for (let pass = 0; pass < 3 && waiting.length > 0; pass++) {
        const still = [];
        waiting.forEach((n, i) => {
            const near = n.neighborhood().nodes().not('.hidden').filter(o => placed.has(o.id()));
            if (near.empty()) {
                still.push(n);
                return;
            }
            const mx = near.reduce((s, o) => s + o.position('x'), 0) / near.length;
            const my = near.reduce((s, o) => s + o.position('y'), 0) / near.length;
            const r = Math.max(n.data('size') || 20, 20) * 0.75 + 6;
            let px = mx + gap * Math.cos(i * golden), py = my + gap * Math.sin(i * golden);
            for (let k = 1; k < 32 && !clear(px, py, r); k++) {
                const a = (i + k) * golden, d = gap * (1 + k * 0.35);
                px = mx + d * Math.cos(a);
                py = my + d * Math.sin(a);
            }
            for (const shore of shores) {
                const d = Math.hypot(px - shore.x, py - shore.y);
                if (d < shore.r) {
                    const a = d > 0 ? Math.atan2(py - shore.y, px - shore.x) : i * golden;
                    px = shore.x + shore.r * Math.cos(a);
                    py = shore.y + shore.r * Math.sin(a);
                }
            }
            n.position({ x: px, y: py });
            occupy(px, py, r);
            placed.add(n.id());
        });
        waiting = still;
    }

    // What touches nothing on the map is one more island, last.
    if (waiting.length > 0) {
        waiting.forEach((n, i) => {
            const r = gap * Math.sqrt(i);
            n.position({ x: r * Math.cos(i * golden), y: r * Math.sin(i * golden) });
        });
        const eles = cy.collection(waiting);
        put(eles, eles.boundingBox({ includeLabels: false }));
    }
    return true;
}

/* ── 40-view.js ──────────────────────────────────────────────── */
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

/* ── 41-light.js ──────────────────────────────────────────────── */
/* ── Lighting a neighbourhood ─────────────────────────────────────────────────
   Pointing at a record, selecting it or reaching it by keyboard lights it and what it
   touches, and dims the rest.

   The rest is dimmed by a veil, not by restyling it. A class set on an element is a
   restyle of it, and dimming by class restyled every element in the graph each time the
   pointer found a record or left one — seconds at a few thousand records, frame after
   frame while the dimming faded in. The veil is one canvas of the engine's own, laid
   over its drawing and under the layer it drags records on: the colour the graph sits
   on at nine tenths, which is exactly what an element drawn at a tenth of its opacity
   looked like, with the lit neighbourhood drawn again on top of it through the engine's
   own element cache. Lighting costs what the neighbourhood costs, and the fade is one
   CSS transition however large the graph is.

   Only the neighbourhood takes a class — `lit`, which names it and thickens its links —
   and only the difference is restyled: from one neighbourhood to the next, what leaves
   it and what joins it.

   The WebGL renderer draws no element into a canvas of ours, so a graph drawn with it
   dims by class, with what is lit raised above the rest.

   `data-graph-hover="none"` keeps the drawing still under the pointer; selection and
   the keyboard still light.
   ─────────────────────────────────────────────────────────────────────────── */

const VEIL = 0.9;

function light(g, node) {
    const cy = g.cy;
    let near = node && node.nonempty() ? node.closedNeighborhood() : cy.collection();
    if (node && node.nonempty() && node.isParent()) {
        const inside = node.descendants();
        near = near.union(inside).union(inside.edgesWith(inside));
    }
    near = near.not('.hidden');
    const lit = g.lit || cy.collection();
    const veil = veilOf(g);
    // What stays bright: the neighbourhood, and the groups it is drawn inside.
    const keep = near.union(near.ancestors());
    cy.batch(() => {
        lit.not(near).removeClass('lit');
        near.not(lit).addClass('lit');
        if (!veil) {
            const kept = g.kept || cy.collection();
            if (near.empty()) cy.elements('.dim').removeClass('dim');
            else if (kept.empty()) cy.elements().not(keep).addClass('dim');
            else {
                kept.not(keep).addClass('dim');
                keep.not(kept).removeClass('dim');
            }
        }
        // What is lit shows its name, which is sized on the screen: it takes the zoom a
        // name that is showing has — a link's, and a record's the declutter had hidden.
        if (g.options.nodes !== 'box') near.forEach(e => { const step = stepFor(g, e); if (e.data('zoom') !== step) e.data('zoom', step); });
    });
    g.lit = near;
    g.kept = near.empty() ? cy.collection() : keep;
    if (veil) {
        if (near.empty()) veil.hide();
        else veil.show(keep);
        hush(g);
        return;
    }
    // The outlines around groups step back with everything else that is not lit.
    const hullLayer = g.bb && g.bb.layer && g.bb.layer.node;
    if (hullLayer) {
        hullLayer.style.transition = reducedMotion() ? '' : 'opacity 160ms';
        hullLayer.style.opacity = near.empty() ? '' : '0.35';
    }
}

/* A name under the veil would still show, faintly, where dimming by class hid it. So
   while the veil is up the names that are showing near the view, outside what is lit,
   are hushed — as many as the declutter found room for, never the whole graph — and a
   link's only where every link is named. */
function hush(g) {
    const cy = g.cy;
    const want = [];
    if (g.veil && g.veil.up) {
        const box = nearView(cy);
        const kept = g.kept || cy.collection();
        const zoom = cy.zoom();
        cy.nodes().forEach(n => {
            if (n.hasClass('hidden') || kept.has(n) || !inBox(n.position(), box)) return;
            const dot = !n.isParent() && (n.data('display') || g.options.nodes) !== 'box';
            // A dot's name too small to be drawn needs no hushing: far out, that is nearly all of them.
            if (dot && (n.hasClass('unlabelled') && !insists(n) || labelSize(n, g.options.textScale) * zoom < minNamePx(g.options.textScale) * g.options.scale)) return;
            want.push(n);
        });
        if (g.options.edgeLabels === 'always') {
            cy.edges().forEach(e => {
                if (e.hasClass('hidden') || kept.has(e) || !e.data('label')) return;
                if (inBox(e.source().position(), box) || inBox(e.target().position(), box)) want.push(e);
            });
        }
    }
    const had = g.hushed || cy.collection();
    const next = cy.collection(want);
    if (had.empty() && next.empty()) return;
    cy.batch(() => {
        had.not(next).removeClass('hushed');
        next.not(had).addClass('hushed');
    });
    g.hushed = next;
}

/* The veil: made when the graph is mounted, or null where the engine cannot draw an
   element into it. */
function veilOf(g) {
    if (g.veil !== undefined) return g.veil;
    const cy = g.cy;
    const container = cy.container();
    // Not mounted yet: asked again once it is.
    if (!container) return null;
    let r = null;
    try { r = cy.renderer(); } catch (e) { r = null; }
    const nodeLayer = () => container.querySelector('canvas[data-id$="-node"]');
    if (g.options.renderer === 'webgl' || !r || typeof r.drawCachedElement !== 'function'
        || typeof r.getPixelRatio !== 'function' || !nodeLayer()) {
        // Dimmed by class, then, with what is lit raised above what is not.
        g.veil = null;
        g.options.veil = false;
        restyle(g);
        return null;
    }

    const canvas = document.createElement('canvas');
    canvas.setAttribute('data-graph-veil', '');
    canvas.setAttribute('aria-hidden', 'true');
    canvas.style.cssText = 'position:absolute;left:0;top:0;width:100%;height:100%;pointer-events:none;opacity:0';
    const ctx = canvas.getContext('2d');
    let shown = null, up = false, fading = 0;

    // Straight above the engine's drawing and below the layer it drags on — kept there,
    // since the outlines' plugin reorders the engine's canvases when it arrives.
    const place = () => {
        const layer = nodeLayer();
        if (!layer) return;
        if (canvas.previousElementSibling !== layer) layer.after(canvas);
        canvas.style.zIndex = layer.style.zIndex;
    };

    const draw = () => {
        if (!shown || cy.destroyed()) return;
        const pr = r.getPixelRatio();
        const w = Math.max(1, Math.round(cy.width() * pr)), h = Math.max(1, Math.round(cy.height() * pr));
        if (canvas.width !== w || canvas.height !== h) {
            canvas.width = w;
            canvas.height = h;
        }
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.clearRect(0, 0, w, h);
        ctx.globalAlpha = VEIL;
        ctx.fillStyle = palette(g.colours).ground;
        ctx.fillRect(0, 0, w, h);
        ctx.globalAlpha = 1;
        const zoom = cy.zoom(), pan = cy.pan();
        ctx.setTransform(zoom * pr, 0, 0, zoom * pr, pan.x * pr, pan.y * pr);
        const extent = cy.extent();
        for (const ele of shown) {
            if (!ele.removed()) r.drawCachedElement(ctx, ele, pr, extent);
        }
    };
    // The engine emits `render` after every frame it draws — a record moved, restyled,
    // or the view changed — so the lit records are drawn again over the same frame.
    cy.on('render', draw);

    // In the order the engine stacks them: groups outermost first, then links, then
    // records, and the one the reader is on last, so its name is on top.
    const ordered = eles => {
        const depth = n => n.ancestors().length;
        const groups = eles.nodes().filter(n => n.isParent()).toArray().sort((a, b) => depth(a) - depth(b));
        const top = n => n.hasClass('keyed') || n.selected() || n.hasClass('focus');
        const records = eles.nodes().filter(n => !n.isParent());
        return groups.concat(eles.edges().toArray(), records.filter(n => !top(n)).toArray(), records.filter(top).toArray());
    };

    g.veil = {
        canvas,
        show(eles) {
            clearTimeout(fading);
            shown = ordered(eles);
            place();
            draw();
            if (!up) {
                up = true;
                canvas.style.transition = reducedMotion() ? '' : 'opacity 160ms';
                canvas.style.opacity = '1';
            }
        },
        hide() {
            if (!up) return;
            up = false;
            canvas.style.transition = reducedMotion() ? '' : 'opacity 160ms';
            canvas.style.opacity = '0';
            // Still drawn while it fades, so a view that moves meanwhile moves it too.
            clearTimeout(fading);
            fading = setTimeout(() => { if (!up) shown = null; }, 200);
        },
        get up() { return up; },
        destroy() {
            clearTimeout(fading);
            if (!cy.destroyed()) cy.off('render', draw);
            canvas.remove();
        },
    };
    return g.veil;
}

/* What should be lit when nothing is being pointed at: the keyboard's record, else the
   selection, else nothing. */
const resting = g => (g.keyed && g.keyed.nonempty() ? g.keyed : g.selected && g.selected.nonempty() ? g.selected : null);

/* ── 42-filter.js ──────────────────────────────────────────────── */
/* ── Filters, search and focus ────────────────────────────────────────────────
   Filters narrow a drawing that is already on screen; they never ask for new data.

     {
       nodes:       { kind: ['service', 'db'] },   only records with one of these values
       except:      { group: ['payments'] },       not records with one of these values
       edges:       { kind: ['calls'] },            only links …
       edgesExcept: { kind: ['mentions'] },         not links …
       hide:        ['legacy-api'],                 ids, records or links
       muted:       true,     show records marked data-muted (default: shown)
       isolated:    true,     show records with no visible link (default: shown)
       focus:       'orders-api', depth: 2          one record's neighbourhood
     }

   The two are different questions. `nodes` is a choice — "this customer" — so a record
   without the field is not what was chosen, and goes. `except` is a switch — a legend
   chip turned off — so it hides what it names and nothing else: a record in no group
   stays when a group's chip goes off. That is why chips (checkboxes, toggle buttons)
   fill `except` and a select or radios fill `nodes`.

   A field names a property (kind, group, cluster, tone, tags, …) or any other data-*
   attribute; a record matches when one of its values is listed, so `tags` matches on
   any tag. Order matters: records by their fields, then links by theirs and by whether
   both ends survived, then — if asked — the records nothing visible touches, then the
   focus.

   Search marks rather than hides: where a record sits among the others is the thing a
   graph is for. Every word typed has to appear in the record's name, id, `data-meta`,
   kind or tags.
   ─────────────────────────────────────────────────────────────────────────── */

function filterOf(spec) {
    const s = spec || {};
    const fields = o => {
        const out = Object.create(null);
        for (const [k, v] of Object.entries(o || {})) {
            if (v === undefined || v === null) continue;
            out[k] = new Set((Array.isArray(v) ? v : [v]).map(String));
        }
        return out;
    };
    return {
        nodes: fields(s.nodes),
        except: fields(s.except),
        edges: fields(s.edges),
        edgesExcept: fields(s.edgesExcept),
        hide: new Set((s.hide || []).map(String)),
        muted: s.muted !== false,
        isolated: s.isolated !== false,
        focus: s.focus ? String(s.focus) : null,
        depth: Math.max(1, Math.min(Number(s.depth) || 1, 6)),
    };
}

function valuesOf(data, field) {
    const v = valueOf(data, field);
    return Array.isArray(v) ? v : v === undefined || v === null || v === '' ? [] : [v];
}

// Allowed by every "only these", and named by no "not these".
function passes(ele, only, not) {
    const data = ele.data();
    for (const [field, allowed] of Object.entries(only)) {
        if (!valuesOf(data, field).some(x => allowed.has(String(x)))) return false;
    }
    for (const [field, refused] of Object.entries(not || {})) {
        if (valuesOf(data, field).some(x => refused.has(String(x)))) return false;
    }
    return true;
}

function applyFilter(g, spec) {
    const cy = g.cy;
    const f = filterOf(spec);
    g.filter = spec || {};
    // The focus is what the reader is looking at, so a filter never takes it away. A root
    // is kept only from being hidden as unlinked — a chip that is off hides it like any record.
    const pinned = n => n.id() === f.focus;
    // Worked out in a set first, and only what changes is restyled: a chip that hides a
    // tenth of a large graph touches that tenth, not every element twice.
    const hidden = new Set();
    const shown = ele => !hidden.has(ele);
    const nodes = cy.nodes();
    nodes.forEach(n => {
        if (!pinned(n) && (f.hide.has(n.id()) || !passes(n, f.nodes, f.except) || (!f.muted && n.data('muted')))) hidden.add(n);
    });
    // A group hidden takes its members with it; a member that survived keeps its group.
    nodes.forEach(n => { if (hidden.has(n) && n.isParent()) n.descendants().forEach(d => hidden.add(d)); });
    nodes.forEach(n => { if (!hidden.has(n) && n.isChild()) n.ancestors().forEach(a => hidden.delete(a)); });
    cy.edges().forEach(e => {
        if (f.hide.has(e.id()) || !passes(e, f.edges, f.edgesExcept) || hidden.has(e.source()[0]) || hidden.has(e.target()[0])) hidden.add(e);
    });
    if (!f.isolated) {
        nodes.forEach(n => {
            if (shown(n) && !n.isParent() && !pinned(n) && !n.data('root') && !n.connectedEdges().some(shown)) hidden.add(n);
        });
        nodes.forEach(p => { if (shown(p) && p.isParent() && !p.descendants().some(shown)) hidden.add(p); });
    }
    const focus = f.focus ? cy.getElementById(f.focus) : null;
    const focused = focus && focus.nonempty() && shown(focus[0]) ? focus : cy.collection();
    if (focused.nonempty()) {
        let reach = focused;
        for (let i = 0; i < f.depth; i++) reach = reach.union(reach.neighborhood().filter(shown));
        const keep = reach.union(reach.nodes().edgesWith(reach.nodes()).filter(shown)).union(reach.ancestors());
        cy.elements().forEach(e => { if (!keep.has(e)) hidden.add(e); });
    }
    cy.batch(() => {
        cy.elements().filter(e => hidden.has(e) !== e.hasClass('hidden')).toggleClass('hidden');
        cy.nodes('.focus').not(focused).removeClass('focus');
        focused.not('.focus').addClass('focus');
    });
    if (g.selected && g.selected.hasClass('hidden')) select(g, null);
    if (g.keyed && g.keyed.hasClass('hidden')) g.keyed = null;
    if (g.tip?.showing && (g.tip.showing.removed() || g.tip.showing.hasClass('hidden'))) g.tip.hide();
}

function searchText(n) {
    const d = n.data();
    return [d.label, d.id, d.meta, d.kind, ...(d.tags || [])].filter(Boolean).join(' ').toLowerCase();
}

function search(g, text, fit = true) {
    const cy = g.cy;
    const words = String(text ?? '').trim().toLowerCase().split(/\s+/).filter(Boolean);
    g.query = words.join(' ');
    // Only what starts or stops matching is restyled: a query refined a letter at a time
    // over a large graph otherwise marks every match again on every letter.
    const matches = words.length
        ? cy.nodes().filter(n => {
            if (n.hasClass('hidden')) return false;
            const hay = searchText(n);
            return words.every(w => hay.includes(w));
        })
        : cy.collection();
    cy.batch(() => {
        cy.nodes('.match').not(matches).removeClass('match');
        matches.not('.match').addClass('match');
    });
    if (fit && matches.nonempty()) fitView(g, matches.closedNeighborhood().not('.hidden'), true);
    else declutter(g);
    return matches;
}

function stats(g) {
    const cy = g.cy;
    const shownNodes = cy.nodes().not('.hidden').filter(n => !n.hasClass('eh-ghost') && !n.hasClass('eh-handle'));
    return {
        nodes: shownNodes.length,
        edges: cy.edges().not('.hidden').filter(e => !e.hasClass('eh-preview') && !e.hasClass('eh-ghost-edge')).length,
        matches: cy.nodes('.match').length,
        totalNodes: g.model.nodes.length,
        totalEdges: g.model.edges.length,
        selected: g.selected && g.selected.nonempty() ? g.selected.id() : null,
    };
}

/* ── 43-run.js ──────────────────────────────────────────────── */
/* ── A run ────────────────────────────────────────────────────────────────────
   A workflow run, shown live on any graph. `data-state` on a record says where the run
   has got to — next, running, waiting, done, failed or skipped — and a record with none
   has not been reached yet. A link takes its target's state, so an app sets state on its
   records and the links follow; a link's own `data-state` wins. The state a link is drawn
   in is its `run` (toElements, 70-graph.js).

   The state is drawn on the border, a ring outside it and a halo (22-style.js), never on
   the fill, so a record keeps its tone. Two things move, and both are decoration: the halo
   of a running record breathes, and the dashes on a running link march from its source to
   its target. One timer per graph moves them and restyles only what is running, so a run
   on a large graph costs what is running rather than the size of the drawing. It stands
   still under prefers-reduced-motion, in a tab nobody is looking at, and when the theme
   sets its durations to 0s; the pace is the theme's own — `--progress-duration` for a dash
   to travel its length and its gap, `--pulse-duration` for one breath.
   ─────────────────────────────────────────────────────────────────────────── */

const FLOW_TICK = 50;
const FLOW_DASH = [6, 4];
const FLOW_PERIOD = FLOW_DASH[0] + FLOW_DASH[1];

// A duration token as the theme sets it — `1.1s`, `300ms` — in milliseconds; 0 if it says nothing.
function durationOf(g, token) {
    const m = /^(\d*\.?\d+)(ms|s)$/.exec(getComputedStyle(g.el).getPropertyValue(token).trim());
    return m ? Number(m[1]) * (m[2] === 's' ? 1000 : 1) : 0;
}

// What a run moves: the records running now, and the links data is flowing along.
const runningOf = g => g.cy.elements('node[state = "running"], edge[run = "running"]');

// Back at rest: the dashes where they started, the halo half lit. Only what moved is
// touched. Removing data does not always restyle what the removed data was read by, so
// the link could stand still mid-dash; what rested is restyled outright.
function rest(g, eles) {
    const moved = eles.filter(e => !e.removed() && (e.data('dash') !== undefined || e.data('breath') !== undefined));
    if (moved.empty()) return;
    g.cy.batch(() => moved.removeData('dash breath'));
    moved.updateStyle();
}

/* Starts, keeps or stops a run's motion: after new data, and when the tab, the reader's
   motion setting or the theme changes. */
function flow(g) {
    const cy = g.cy;
    if (!cy || g.disposed || cy.destroyed()) return;
    const now = runningOf(g);
    rest(g, (g.running || cy.collection()).not(now));
    g.running = now;
    const pace = { dash: durationOf(g, '--progress-duration'), breath: durationOf(g, '--pulse-duration') };
    const still = now.empty() || reducedMotion() || document.visibilityState !== 'visible' || !cy.container()
        || (pace.dash <= 0 && pace.breath <= 0);
    if (still) {
        clearTimeout(g.flowing);
        g.flowing = 0;
        rest(g, now);
        return;
    }
    g.pace = pace;
    if (g.flowing) return;
    const begun = Date.now();
    const tick = () => {
        g.flowing = 0;
        if (g.disposed || cy.destroyed()) return;
        const t = Date.now() - begun;
        const { dash, breath } = g.pace;
        // What a filter hides waits until it is shown again.
        const shown = g.running.filter(e => !e.removed() && !e.hasClass('hidden'));
        const links = shown.edges(), records = shown.nodes();
        cy.batch(() => {
            // A dash pattern runs from the source; a falling offset moves it towards the target.
            if (dash > 0 && links.nonempty()) links.data('dash', -(((t / dash) * FLOW_PERIOD) % FLOW_PERIOD));
            if (breath > 0 && records.nonempty()) records.data('breath', (1 - Math.cos((2 * Math.PI * t) / breath)) / 2);
        });
        g.flowing = setTimeout(tick, FLOW_TICK);
    };
    tick();
}

/* ── 50-minimap.js ──────────────────────────────────────────────── */
/* ── The minimap ──────────────────────────────────────────────────────────────
   The whole drawing in miniature, with the part on screen framed — for a graph larger
   than its frame, where zooming in loses the reader's sense of where they are.

     <canvas class="graph-minimap" data-graph-minimap aria-hidden="true"></canvas>

   The app writes the canvas, inside the graph, and the stylesheet places it
   (`.graph-minimap--start`, `--top`); this draws into it. Pressing on it moves the view
   there, dragging pans, and the wheel zooms about the point under the pointer. It is a
   pointer convenience: the keyboard already has the arrows, + and −, and 0 to fit, so
   it is hidden from the accessibility tree.

   The records are painted once into a buffer whenever they move or change; a view that
   pans only redraws the frame over it. Colours are the canvas's own, so the minimap is
   the drawing, smaller — never a second palette.
   ─────────────────────────────────────────────────────────────────────────── */

function minimap(g, canvas) {
    const cy = g.cy;
    const buffer = document.createElement('canvas');
    let scale = 1, ox = 0, oy = 0, dirty = true, timer = 0, dragging = false;

    function measure() {
        const dpr = Math.min(pixelRatioOf(canvas), 3);
        const w = Math.max(1, Math.round(canvas.clientWidth * dpr));
        const h = Math.max(1, Math.round(canvas.clientHeight * dpr));
        if (canvas.width !== w || canvas.height !== h) {
            canvas.width = buffer.width = w;
            canvas.height = buffer.height = h;
            dirty = true;
        }
        return dpr;
    }

    function paintRecords(dpr) {
        const ctx = buffer.getContext('2d');
        ctx.clearRect(0, 0, buffer.width, buffer.height);
        const nodes = cy.nodes().not('.hidden').filter(n => !n.isParent() && !n.hasClass('eh-ghost') && !n.hasClass('eh-handle'));
        if (nodes.empty()) return;
        // The drawing's bounds from where its records are and how wide the model says they
        // are: asking the engine for a box would work out every record's style first.
        const bb = { x1: Infinity, y1: Infinity, x2: -Infinity, y2: -Infinity };
        nodes.forEach(n => {
            const { x, y } = n.position();
            const d = n.data();
            const box = (d.display || g.options.nodes) === 'box';
            const hw = (box ? d.boxW || 120 * g.options.textScale : (d.size || 20) * held(n)) / 2;
            const hh = box ? (d.boxH || 36 * g.options.textScale) / 2 : hw;
            if (x - hw < bb.x1) bb.x1 = x - hw;
            if (x + hw > bb.x2) bb.x2 = x + hw;
            if (y - hh < bb.y1) bb.y1 = y - hh;
            if (y + hh > bb.y2) bb.y2 = y + hh;
        });
        bb.w = bb.x2 - bb.x1;
        bb.h = bb.y2 - bb.y1;
        const pad = 8 * dpr;
        scale = Math.min((buffer.width - pad * 2) / Math.max(bb.w, 1), (buffer.height - pad * 2) / Math.max(bb.h, 1));
        ox = pad + (buffer.width - pad * 2 - bb.w * scale) / 2 - bb.x1 * scale;
        oy = pad + (buffer.height - pad * 2 - bb.h * scale) / 2 - bb.y1 * scale;
        const p = palette(g.colours);

        const edges = cy.edges().not('.hidden');
        if (edges.length < 6000) {
            ctx.strokeStyle = p.link;
            ctx.globalAlpha = 0.6 * linkStrength(edges.length);
            ctx.lineWidth = Math.max(0.5, dpr * 0.6);
            ctx.beginPath();
            edges.forEach(e => {
                const s = e.source().position(), t = e.target().position();
                ctx.moveTo(ox + s.x * scale, oy + s.y * scale);
                ctx.lineTo(ox + t.x * scale, oy + t.y * scale);
            });
            ctx.stroke();
        }
        ctx.globalAlpha = 1;
        // A record's colour is its tone's, which is what the canvas painted it — read from
        // the model rather than asked of the engine's style, record by record — unless the
        // app's own rules may have painted it something else.
        const own = g.extraStyle && g.extraStyle.length;
        const toneOf = n => (own
            ? n.style(n.isParent() || (n.data('display') || g.options.nodes) === 'box' ? 'border-color' : 'background-color')
            : g.colours.token(nodeTone(n, g.options), p.line));
        cy.nodes(':parent').not('.hidden').forEach(parent => {
            const b = parent.boundingBox({ includeLabels: false });
            ctx.fillStyle = withAlpha(toneOf(parent), 0.12);
            ctx.fillRect(ox + b.x1 * scale, oy + b.y1 * scale, b.w * scale, b.h * scale);
        });
        // One path per colour and strength, rather than a fill per record.
        const runs = new Map();
        nodes.forEach(n => {
            const pos = n.position();
            const box = (n.data('display') || g.options.nodes) === 'box';
            const width = box ? (n.data('boxW') || 120 * g.options.textScale) : (n.data('size') || 20) * held(n);
            const r = Math.max(1.5 * dpr, Math.min(width * scale / 2, 6 * dpr));
            const alpha = n.hasClass('dim') ? 0.25 : n.data('muted') ? 0.5 : 1;
            const colour = toneOf(n);
            const key = colour + '|' + alpha;
            let run = runs.get(key);
            if (!run) runs.set(key, (run = { colour, alpha, path: new Path2D() }));
            const x = ox + pos.x * scale, y = oy + pos.y * scale;
            run.path.moveTo(x + r, y);
            run.path.arc(x, y, r, 0, Math.PI * 2);
        });
        for (const run of runs.values()) {
            ctx.globalAlpha = run.alpha;
            ctx.fillStyle = run.colour;
            ctx.fill(run.path);
        }
        ctx.globalAlpha = 1;
    }

    function draw() {
        clearTimeout(timer);
        timer = 0;
        if (!canvas.isConnected || canvas.clientWidth === 0) return;
        const dpr = measure();
        if (dirty) {
            paintRecords(dpr);
            dirty = false;
        }
        const ctx = canvas.getContext('2d');
        ctx.clearRect(0, 0, canvas.width, canvas.height);
        ctx.drawImage(buffer, 0, 0);
        const p = palette(g.colours);
        const ext = cy.extent();
        const x = ox + ext.x1 * scale, y = oy + ext.y1 * scale, w = ext.w * scale, h = ext.h * scale;
        // What is off screen is veiled; the part in view is left clear and framed. When
        // everything is in view there is nothing to veil and the frame sits on the edge.
        ctx.save();
        ctx.beginPath();
        ctx.rect(0, 0, canvas.width, canvas.height);
        ctx.rect(x, y, w, h);
        ctx.fillStyle = withAlpha(p.ground, 0.55);
        ctx.fill('evenodd');
        ctx.restore();
        const lw = 1.5 * dpr;
        const fx = Math.max(x, lw / 2), fy = Math.max(y, lw / 2);
        const fw = Math.min(x + w, canvas.width - lw / 2) - fx, fh = Math.min(y + h, canvas.height - lw / 2) - fy;
        if (fw > 0 && fh > 0) {
            ctx.strokeStyle = p.brand;
            ctx.lineWidth = lw;
            ctx.strokeRect(fx, fy, fw, fh);
        }
    }

    // A timer, not an animation frame: a frame never comes for a tab that is not painted.
    const soon = (records) => {
        if (records) dirty = true;
        if (!timer) timer = setTimeout(draw, 32);
    };

    // From the pointer to the drawing, through the canvas's content box — its border is not
    // part of what was drawn, and a pixel there is a pixel of error, magnified by the zoom.
    const toModel = e => {
        const r = canvas.getBoundingClientRect();
        const dpr = canvas.width / Math.max(canvas.clientWidth, 1);
        const z = cssZoomOf(canvas);
        const px = ((e.clientX - r.left) / z - canvas.clientLeft) * dpr;
        const py = ((e.clientY - r.top) / z - canvas.clientTop) * dpr;
        return { x: (px - ox) / scale, y: (py - oy) / scale };
    };
    const centreOn = e => {
        const m = toModel(e);
        cy.stop();
        cy.pan({ x: cy.width() / 2 - m.x * cy.zoom(), y: cy.height() / 2 - m.y * cy.zoom() });
    };

    const onDown = e => {
        if (e.button !== 0 || !e.isPrimary) return;
        dirty = true;
        draw();
        // The pointer that pressed is the only one that moves the view.
        dragging = e.pointerId;
        canvas.setPointerCapture(e.pointerId);
        g.touched = true;
        centreOn(e);
        e.preventDefault();
    };
    const onMove = e => { if (dragging !== false && e.pointerId === dragging) centreOn(e); };
    const onUp = e => {
        if (dragging === false || e.pointerId !== dragging) return;
        dragging = false;
        canvas.releasePointerCapture(e.pointerId);
        settle(g);
    };
    const onWheel = e => {
        // A sideways wheel is no zoom.
        if (!e.deltaY) return;
        e.preventDefault();
        g.touched = true;
        const m = toModel(e);
        const level = Math.max(cy.minZoom(), Math.min(cy.maxZoom(), cy.zoom() * (e.deltaY < 0 ? 1.2 : 1 / 1.2)));
        cy.zoom({ level, position: m });
    };
    canvas.addEventListener('pointerdown', onDown);
    canvas.addEventListener('pointermove', onMove);
    canvas.addEventListener('pointerup', onUp);
    canvas.addEventListener('pointercancel', onUp);
    canvas.addEventListener('wheel', onWheel, { passive: false });

    const onViewport = () => soon(false);
    const onRecords = () => soon(true);
    cy.on('viewport', onViewport);
    cy.on('position add remove', onRecords);
    // In device pixels, so a CSS zoom or a move to another screen draws it again too.
    const size = new ResizeObserver(() => soon(true));
    try { size.observe(canvas, { box: 'device-pixel-content-box' }); } catch (e) { size.observe(canvas); }

    return {
        draw: () => soon(true),
        now: () => { dirty = true; draw(); },
        destroy() {
            clearTimeout(timer);
            size.disconnect();
            cy.off('viewport', onViewport);
            cy.off('position add remove', onRecords);
            canvas.removeEventListener('pointerdown', onDown);
            canvas.removeEventListener('pointermove', onMove);
            canvas.removeEventListener('pointerup', onUp);
            canvas.removeEventListener('pointercancel', onUp);
            canvas.removeEventListener('wheel', onWheel);
        },
    };
}

/* ── 51-tip.js ──────────────────────────────────────────────── */
/* ── Tooltips ─────────────────────────────────────────────────────────────────
   Pointing at a record, or reaching it by keyboard, says what it is.

   With nothing else written, that is the library's own hover-hint bubble — the same
   `.sedna-tip` every `data-tip` on the page uses — holding the record's name and its
   `data-meta`. A link says its label.

   A richer tooltip is the app's markup, written once inside the graph and filled per
   record:

     <div class="graph-tip" data-graph-tip hidden>
       <span class="graph-tip-title" data-graph-field="label"></span>
       <span class="graph-tip-meta" data-graph-field="meta"></span>
       <span class="graph-tip-meta" data-graph-field="owner"></span>
     </div>

   Every `[data-graph-field]` gets the record's value of that field as text — never as
   markup — and a field the record does not have is hidden, so one tooltip serves
   records with different fields. `[data-graph-icon]` takes the record's icon class.
   `data-graph-tip="edge"` is the one for links. The script only fills and places it; the
   words, the order and the look are the app's.

   Either follows its record while it shows — the view moved, a layout, a record that took
   another size — and goes when the record leaves the frame.
   ─────────────────────────────────────────────────────────────────────────── */

function tips(g) {
    const stage = g.el;
    const forNodes = stage.querySelector('[data-graph-tip]:not([data-graph-tip="edge"])');
    const forEdges = stage.querySelector('[data-graph-tip="edge"]');
    let showing = null, timer = 0;
    // What is on screen for `showing`: the app's tooltip or the bubble's words, and where the element was when it was placed.
    let up = null;

    function fill(tip, ele) {
        const data = ele.data();
        fillSlots(tip, data);
        tip.setAttribute('data-graph-tone', data.tone || '');
    }

    // Where an element is on the viewport, from where it is on the canvas.
    function rectOf(ele) {
        const host = g.host.getBoundingClientRect();
        const bb = ele.isNode()
            ? ele.renderedBoundingBox({ includeLabels: false, includeOverlays: false })
            : ele.renderedBoundingBox({ includeLabels: false });
        // The engine reckons in the canvas's own pixels, which a CSS zoom draws larger.
        const z = cssZoomOf(g.host);
        return {
            left: host.left + bb.x1 * z, top: host.top + bb.y1 * z, right: host.left + bb.x2 * z, bottom: host.top + bb.y2 * z,
            width: bb.w * z, height: bb.h * z,
        };
    }

    function place(tip, r) {
        const stageBox = stage.getBoundingClientRect();
        tip.hidden = false;
        tip.style.transform = 'translate(0px, 0px)';
        const t = tip.getBoundingClientRect();
        let x = r.right - stageBox.left + 10;
        let y = r.bottom - stageBox.top + 6;
        if (x + t.width > stageBox.width - 8) x = r.left - stageBox.left - t.width - 10;
        if (y + t.height > stageBox.height - 8) y = r.top - stageBox.top - t.height - 6;
        x = Math.max(8, Math.min(x, stageBox.width - t.width - 8));
        y = Math.max(8, Math.min(y, stageBox.height - t.height - 8));
        const z = cssZoomOf(tip);
        tip.style.transform = `translate(${Math.round(x / z)}px, ${Math.round(y / z)}px)`;
    }

    const whereOf = r => [r.left, r.top, r.right, r.bottom, stage.clientWidth, stage.clientHeight].map(Math.round).join(' ');

    function put(r) {
        up.at = whereOf(r);
        if (up.tip) place(up.tip, r);
        // Above the record: its name is written beneath it, and a bubble below would cover it.
        else window.sednaUi.tips.at(r, up.words, 'top', g.el);
    }

    // The page has one bubble: Escape, a scroll or another hint takes it, and it is not taken back.
    const holdsBubble = () => {
        const bubble = document.getElementById('sedna-tip');
        return !!bubble && bubble.classList.contains('sedna-tip--visible') && bubble.textContent === up.words;
    };

    // After every frame the engine draws, which is when an element's new size and place are worked out.
    function follow() {
        if (!up || g.disposed) return;
        if (!up.tip && !holdsBubble()) {
            up = null;
            return;
        }
        if (showing.removed()) return hide();
        const r = rectOf(showing);
        if (whereOf(r) === up.at) return;
        const host = g.host.getBoundingClientRect();
        if (r.right < host.left || r.left > host.right || r.bottom < host.top || r.top > host.bottom) return hide();
        put(r);
    }
    g.cy.on('render', follow);

    function show(ele, now) {
        if (!ele || ele.empty() || ele.removed()) return hide();
        clearTimeout(timer);
        // What is up for another element stays where it is until this one's replaces it.
        if (showing !== ele) up = null;
        showing = ele;
        const go = () => {
            if (showing !== ele || !ele.inside() || ele.hasClass('hidden')) return;
            const tip = ele.isNode() ? forNodes : forEdges;
            if (tip) {
                fill(tip, ele);
                up = { tip };
                put(rectOf(ele));
                (ele.isNode() ? forEdges : forNodes)?.setAttribute('hidden', '');
                return;
            }
            const d = ele.data();
            const words = ele.isNode() ? [d.label, d.meta].filter(Boolean).join(' — ') : d.label;
            if (!words) return;
            up = { words };
            put(rectOf(ele));
        };
        if (now) go();
        else timer = setTimeout(go, 120);
    }

    function hide() {
        clearTimeout(timer);
        if (!showing) return;
        showing = up = null;
        forNodes?.setAttribute('hidden', '');
        forEdges?.setAttribute('hidden', '');
        window.sednaUi.tips.hide();
    }

    return { show, hide, get showing() { return showing; } };
}

/* ── 52-keyboard.js ──────────────────────────────────────────────── */
/* ── The keyboard, and what a screen reader hears ─────────────────────────────
   A canvas is a picture to assistive technology. The graph is made a single stop in
   the tab order, and inside it the keys move a ring from record to record:

     ← ↑ → ↓            the nearest record in that direction
     Page Down / Up     the next / previous record linked to this one — walking the links
     Home               the root, else the most connected record
     Space              select, or clear the selection
     Enter              open it — `sedna-graph-open`, then its data-href — or fold or
                        unfold it, when it is a group that folds
     Shift + arrows     move the view
     + / −   0          zoom in / out, fit everything
     Escape             clear the selection, then the ring

   Every move is said through the app's live region, in the app's words:

     <p class="visually-hidden" data-graph-live aria-live="polite"
        data-graph-announce="{label}, {kind}. {links} links."
        data-graph-announce-select="{label} selected."></p>

   `{name}` is any field of the record — label, kind, meta, group, or a data-* of its
   own — plus `{links}`, how many links on screen touch it. With no live region the ring
   still moves, and the tooltip still says the record's name.

   The graph's element gets `tabindex="0"` and `role="application"` unless the app wrote
   its own. Its accessible name — and `aria-roledescription`, if the app wants the word
   "graph" said — are the app's to write, like every other word on the page.
   ─────────────────────────────────────────────────────────────────────────── */

function fillAnnouncement(template, ele) {
    const data = ele.data();
    const links = ele.connectedEdges().not('.hidden').length;
    return template.replace(/\{([a-zA-Z0-9_-]+)\}/g, (_, name) => {
        if (name === 'links') return String(links);
        const v = valueOf(data, name);
        return Array.isArray(v) ? v.join(', ') : v === undefined || v === null ? '' : String(v);
    }).replace(/\s+([,.;:])/g, '$1').replace(/([,.;:])(?=[,.;:])/g, '').trim();
}

function keyboard(g) {
    const el = g.el;
    const cy = g.cy;
    if (!el.hasAttribute('tabindex')) el.setAttribute('tabindex', '0');
    if (!el.hasAttribute('role')) el.setAttribute('role', 'application');

    const live = () => scoped(g, '[data-graph-live]')[0] || null;

    function announce(ele, which) {
        const region = live();
        if (!region || !ele) return;
        const template = region.getAttribute(which === 'select' ? 'data-graph-announce-select' : 'data-graph-announce')
            || (which === 'select' ? '' : '{label}');
        if (!template) return;
        // Cleared first, so saying the same record twice is still a change.
        region.textContent = '';
        setTimeout(() => { region.textContent = fillAnnouncement(template, ele); }, 30);
    }

    const shown = () => cy.nodes().not('.hidden').filter(n => !n.hasClass('eh-ghost') && !n.hasClass('eh-handle'));

    function start() {
        const nodes = shown();
        if (nodes.empty()) return null;
        if (g.selected && g.selected.nonempty() && !g.selected.hasClass('hidden')) return g.selected;
        const root = nodes.filter('[?root], .focus');
        if (root.nonempty()) return root.first();
        return nodes.toArray().sort((a, b) => (b.data('degree') || 0) - (a.data('degree') || 0) || byId(a, b))[0];
    }

    function key(n, say = true) {
        if (g.keyed && g.keyed.nonempty()) g.keyed.removeClass('keyed');
        g.keyed = n && n.nonempty() ? n : null;
        if (!g.keyed) {
            g.tip.hide();
            light(g, resting(g));
            declutter(g);
            return;
        }
        g.keyed.addClass('keyed');
        light(g, g.keyed);
        declutter(g);
        // Keep the ring on screen: a record at the edge is brought in, not the whole view moved.
        const ext = cy.extent();
        const p = g.keyed.position();
        const mx = ext.w * 0.12, my = ext.h * 0.12;
        if (p.x < ext.x1 + mx || p.x > ext.x2 - mx || p.y < ext.y1 + my || p.y > ext.y2 - my) {
            cy.stop();
            if (!glides(g)) cy.center(g.keyed);
            else cy.animate({ center: { eles: g.keyed } }, { duration: 180, complete: () => { if (g.keyed) g.tip.show(g.keyed, true); } });
        }
        g.tip.show(g.keyed, true);
        if (say) announce(g.keyed, 'focus');
        g.emit('sedna-graph-hover', nodeDetail(g.keyed, { keyboard: true }));
    }

    function towards(dx, dy) {
        const from = g.keyed;
        if (!from) return start();
        const a = from.position();
        let best = null, bestScore = Infinity;
        shown().forEach(n => {
            if (n.same(from) || n.isParent()) return;
            const b = n.position();
            const vx = b.x - a.x, vy = b.y - a.y;
            const dist = Math.hypot(vx, vy);
            if (dist < 1) return;
            const cos = (vx * dx + vy * dy) / dist;
            if (cos < 0.5) return;            // within 60° of the arrow
            const score = dist * (2 - cos);   // straight ahead beats a little closer
            if (score < bestScore) { bestScore = score; best = n; }
        });
        return best;
    }

    function along(step) {
        const from = g.keyed || start();
        if (!from) return null;
        const around = from.neighborhood().nodes().not('.hidden').toArray()
            .sort((a, b) => {
                const pa = a.position(), pb = b.position(), c = from.position();
                return Math.atan2(pa.y - c.y, pa.x - c.x) - Math.atan2(pb.y - c.y, pb.x - c.x);
            });
        if (!around.length) return null;
        g.walk = g.walk && g.walk.from === from.id() ? g.walk : { from: from.id(), at: -1 };
        g.walk.at = g.walk.at < 0
            ? (step > 0 ? 0 : around.length - 1)
            : (g.walk.at + step + around.length) % around.length;
        const next = around[g.walk.at];
        g.walk = { from: next.id(), at: -1 };
        return next;
    }

    function onKey(e) {
        if (e.target !== el || e.altKey || e.ctrlKey || e.metaKey) return;
        const pan = 60;
        let handled = true;
        switch (e.key) {
            case 'ArrowLeft': case 'ArrowRight': case 'ArrowUp': case 'ArrowDown': {
                const dx = e.key === 'ArrowLeft' ? -1 : e.key === 'ArrowRight' ? 1 : 0;
                const dy = e.key === 'ArrowUp' ? -1 : e.key === 'ArrowDown' ? 1 : 0;
                if (e.shiftKey) {
                    g.touched = true;
                    cy.panBy({ x: -dx * pan, y: -dy * pan });
                    break;
                }
                const next = towards(dx, dy);
                if (next) key(next);
                break;
            }
            case 'PageDown': case 'PageUp': {
                const next = along(e.key === 'PageDown' ? 1 : -1);
                if (next) key(next);
                break;
            }
            case 'Home': {
                const first = start();
                if (first) key(first);
                break;
            }
            case ' ': case 'Spacebar':
                if (!g.keyed) key(start());
                else if (g.selected && g.selected.same(g.keyed)) select(g, null);
                else {
                    select(g, g.keyed);
                    announce(g.keyed, 'select');
                }
                break;
            case 'Enter':
                if (g.keyed && !toggleFold(g, g.keyed)) open(g, g.keyed, true);
                break;
            case '+': case '=':
                zoomBy(g, 1.25);
                break;
            case '-': case '_':
                zoomBy(g, 1 / 1.25);
                break;
            case '0':
                g.touched = false;
                fitView(g, null, true);
                break;
            case 'Escape':
                if (g.selected && g.selected.nonempty()) select(g, null);
                else if (g.keyed) key(null);
                else handled = false;
                break;
            case 'ContextMenu':
                if (g.keyed) context(g, g.keyed, null);
                break;
            case 'F10':
                if (e.shiftKey && g.keyed) context(g, g.keyed, null);
                else handled = false;
                break;
            default:
                handled = false;
        }
        if (handled) e.preventDefault();
    }

    function onFocus() {
        // Only for the keyboard: a click that focuses the graph has already chosen a record.
        if (!g.keyed && !g.pressing && el.matches(':focus-visible')) key(start());
    }
    function onBlur(e) {
        if (e.relatedTarget && el.contains(e.relatedTarget)) return;
        if (g.keyed) key(null);
    }

    el.addEventListener('keydown', onKey);
    el.addEventListener('focus', onFocus);
    el.addEventListener('blur', onBlur);

    return {
        key,
        announce,
        destroy() {
            el.removeEventListener('keydown', onKey);
            el.removeEventListener('focus', onFocus);
            el.removeEventListener('blur', onBlur);
        },
    };
}

function zoomBy(g, factor) {
    const cy = g.cy;
    g.touched = true;
    const level = Math.max(cy.minZoom(), Math.min(cy.maxZoom(), cy.zoom() * factor));
    const centre = g.keyed && g.keyed.nonempty() ? g.keyed.renderedPosition() : { x: cy.width() / 2, y: cy.height() / 2 };
    cy.stop();
    if (!glides(g)) {
        cy.zoom({ level, renderedPosition: centre });
        settle(g);
    } else {
        cy.animate({ zoom: { level, renderedPosition: centre } }, { duration: 160, complete: () => settle(g) });
    }
}

/* ── 53-menu.js ──────────────────────────────────────────────── */
/* ── The context menu ─────────────────────────────────────────────────────────
   A right click, a long press, or the context-menu key on the keyboard's record
   dispatches `sedna-graph-context` { id, x, y } on the graph — cancelable, for an app
   that opens something of its own. If it is not cancelled and the app wrote a menu
   inside the graph, that menu opens where the pointer is:

     <div class="menu graph-menu" data-graph-menu role="menu" hidden>
       <span class="menu-label" data-graph-field="label"></span>
       <button class="menu-item" role="menuitem" type="button" data-graph-action="open">
         <i class="ri-external-link-line"></i> Open</button>
       <button class="menu-item" role="menuitem" type="button" data-graph-action="focus">
         <i class="ri-focus-3-line"></i> Show its neighbourhood</button>
     </div>

   It is the library's `.menu`, with the app's items and words. An item with a
   `data-graph-action` acts on the record the menu was opened on; any other item is the
   app's own, and the event told it which record that was. Escape, a click elsewhere,
   a scroll or picking an item closes it, and focus goes back to the graph.
   ─────────────────────────────────────────────────────────────────────────── */

function menus(g) {
    const menu = g.el.querySelector('[data-graph-menu]');
    let target = null;

    function items() {
        return Array.from(menu.querySelectorAll('.menu-item, [role="menuitem"]'))
            .filter(i => !i.hidden && !i.disabled && i.getAttribute('aria-disabled') !== 'true');
    }

    function open(ele, at, keyboard) {
        if (!menu) return;
        g.tip.hide();
        target = ele;
        menu.setAttribute('data-graph-target', ele ? ele.id() : '');
        fillSlots(menu, ele ? ele.data() : {});
        // An item that needs a record, or a group, hides itself where there is none.
        menu.querySelectorAll('[data-graph-action]').forEach(item => {
            const a = item.getAttribute('data-graph-action');
            const needs = ['open', 'focus', 'select', 'hide', 'expand', 'collapse'].includes(a);
            const group = a === 'expand' ? ele && g.ec && g.ec.isExpandable(ele)
                : a === 'collapse' ? ele && g.ec && g.ec.isCollapsible(ele) : true;
            item.hidden = (needs && !ele) || !group || (a === 'open' && ele && !ele.data('href') && !item.hasAttribute('data-graph-always'));
        });
        tidy();
        menu.hidden = false;
        const stage = g.el.getBoundingClientRect();
        const m = menu.getBoundingClientRect();
        // `at` is in the graph's own pixels, the boxes in the viewport's: a CSS zoom sets them apart.
        const z = cssZoomOf(g.el), w = m.width / z, h = m.height / z;
        let x = at.x, y = at.y;
        if (x + w > stage.width / z - 6) x = Math.max(6, at.x - w);
        if (y + h > stage.height / z - 6) y = Math.max(6, at.y - h);
        menu.style.transform = `translate(${Math.round(x)}px, ${Math.round(y)}px)`;
        if (keyboard) items()[0]?.focus();
    }

    // A separator only between two things that are showing: none first, none last, never two
    // in a row — the items around one hide by record, so which of them is left changes.
    function tidy() {
        const isSep = el => el.matches('.menu-sep, hr, [role="separator"]');
        let before = false, pending = null;
        for (const el of menu.children) {
            if (isSep(el)) {
                el.hidden = true;
                if (before) pending = el;
                before = false;
                continue;
            }
            if (el.hidden || el.tagName === 'TEMPLATE') continue;
            if (pending) pending.hidden = false;
            pending = null;
            before = true;
        }
    }

    function close(refocus) {
        if (!menu) return;
        if (!menu.hidden) {
            menu.hidden = true;
            target = null;
        }
        if (refocus) g.el.focus({ preventScroll: true });
    }

    function onKey(e) {
        // A chord with Alt, Ctrl or Meta is the browser's, as in every list of this library.
        if (menu.hidden || e.altKey || e.ctrlKey || e.metaKey) return;
        const list = items();
        const at = list.indexOf(document.activeElement);
        if (e.key === 'Escape') { close(true); e.preventDefault(); e.stopPropagation(); }
        else if (e.key === 'ArrowDown') { list[(at + 1) % list.length]?.focus(); e.preventDefault(); }
        else if (e.key === 'ArrowUp') { list[(at - 1 + list.length) % list.length]?.focus(); e.preventDefault(); }
        else if (e.key === 'Home') { list[0]?.focus(); e.preventDefault(); }
        else if (e.key === 'End') { list[list.length - 1]?.focus(); e.preventDefault(); }
        else if (e.key === 'Tab') close(false);
    }
    const onOutside = e => { if (!menu.hidden && !menu.contains(e.target)) close(false); };
    // Opened by the pointer, the menu has no focus, so Escape is heard on the document.
    const onEscape = e => {
        if (menu.hidden || e.key !== 'Escape' || menu.contains(e.target)) return;
        close(g.el.contains(document.activeElement) || document.activeElement === document.body);
        e.preventDefault();
    };
    // A scroll or a move of the view takes the record from under the menu.
    const onScroll = e => { if (!menu.hidden && !menu.contains(e.target)) close(false); };
    const onViewport = () => { if (!menu.hidden && !picking) close(false); };
    // After the item's own action has read the menu's record, not before.
    let picking = false;
    const onPick = e => {
        const item = e.target.closest('.menu-item, [role="menuitem"]');
        if (!item || !menu.contains(item)) return;
        picking = true;
        setTimeout(() => {
            picking = false;
            close(true);
        }, 0);
    };

    if (menu) {
        menu.addEventListener('keydown', onKey);
        menu.addEventListener('click', onPick);
        document.addEventListener('pointerdown', onOutside, true);
        document.addEventListener('keydown', onEscape);
        window.addEventListener('scroll', onScroll, true);
        g.cy.on('pan zoom', onViewport);
    }

    return {
        present: !!menu,
        open,
        close,
        get target() { return target; },
        destroy() {
            if (!menu) return;
            menu.removeEventListener('keydown', onKey);
            menu.removeEventListener('click', onPick);
            document.removeEventListener('pointerdown', onOutside, true);
            document.removeEventListener('keydown', onEscape);
            window.removeEventListener('scroll', onScroll, true);
            g.cy.off('pan zoom', onViewport);
        },
    };
}

/* `sedna-graph-context` first; the app's menu only if nobody cancelled it. `at` is a
   point in the graph's own pixels; from the keyboard it is the record's centre. */
function context(g, ele, at) {
    const point = at || (ele ? ele.renderedPosition() : { x: g.cy.width() / 2, y: g.cy.height() / 2 });
    const detail = Object.assign(ele ? nodeDetail(ele) : { id: null }, { x: Math.round(point.x), y: Math.round(point.y) });
    const go = g.emit('sedna-graph-context', detail, true);
    if (go && g.menu.present) g.menu.open(ele, point, !at);
}

/* ── 54-detail.js ──────────────────────────────────────────────── */
/* ── The selected record, beside the graph ────────────────────────────────────
   What the canvas cannot be: text. A panel the app wrote — usually a `.card` in a
   `.sedna-split-aside` — shows the selected record and every record it touches, as
   controls a keyboard and a screen reader reach:

     <aside class="card" data-graph-detail data-graph-for="deps" hidden>
       <div class="card-head"><strong data-graph-field="label"></strong></div>
       <div class="card-body"><span data-graph-field="meta"></span></div>
       <ul class="list" data-graph-neighbours>
         <template data-graph-neighbour>
           <li><button class="list-row" type="button" data-graph-action="select">
             <span class="list-title" data-graph-field="label"></span>
             <span class="list-sub" data-graph-link></span>
           </button></li>
         </template>
       </ul>
     </aside>

   The panel is shown while a record is selected and hidden while none is. Its
   `[data-graph-field]` slots take the record's fields; each row cloned from
   `<template data-graph-neighbour>` takes a neighbour's, `[data-graph-link]` takes the
   link's label, and the row carries `data-graph-direction` — `out`, `in` or `both` —
   for the stylesheet or the app to draw an arrow from. A `data-graph-action` in a row
   acts on that neighbour.

   A Blazor app renders its own panel from `sedna-graph-select` instead, and leaves
   `data-graph-detail` off: this is for a page with no app behind it.
   ─────────────────────────────────────────────────────────────────────────── */

const detailPanels = g => scoped(g, '[data-graph-detail]');

/* A record's fields into the app's slots — the tooltip's, the menu's and the panel's.
   Text only, never markup. A field the record does not have hides its slot, and what
   belongs to the slot with it: the `<dt>` before a `<dd>` slot, and any element with
   `data-graph-if="field"`, which is how a label written beside a value leaves with it. */
const textOf = v => (Array.isArray(v) ? v.join(', ') : v === undefined || v === null ? '' : String(v));

function fillSlots(root, data) {
    const own = el => !el.closest('template');
    root.querySelectorAll('[data-graph-field]').forEach(slot => {
        if (!own(slot)) return;
        const s = textOf(valueOf(data, slot.getAttribute('data-graph-field')));
        slot.textContent = s;
        slot.hidden = s === '';
        const term = slot.tagName === 'DD' ? slot.previousElementSibling : null;
        if (term && term.tagName === 'DT') term.hidden = s === '';
    });
    root.querySelectorAll('[data-graph-if]').forEach(el => {
        if (own(el)) el.hidden = textOf(valueOf(data, el.getAttribute('data-graph-if'))) === '';
    });
    root.querySelectorAll('[data-graph-icon]').forEach(i => {
        if (!own(i)) return;
        if (i.__base === undefined) i.__base = i.className;
        i.className = (i.__base + ' ' + (data.icon || '')).trim();
        i.hidden = !data.icon;
    });
}

// The first element of a template, cloned — from .content when the parser filled it, or
// from the element itself when Blazor did (its renderer appends into the template).
function cloneTemplate(template) {
    const first = (template.content && template.content.firstElementChild) || template.firstElementChild;
    return first ? first.cloneNode(true) : null;
}

function showDetail(g) {
    const panels = detailPanels(g);
    if (!panels.length) return;
    const node = g.selected && g.selected.nonempty() ? g.selected : null;
    for (const panel of panels) {
        panel.hidden = !node;
        if (!node) continue;
        const data = node.data();
        fillSlots(panel, data);
        panel.setAttribute('data-graph-tone', data.tone || '');
        const list = panel.querySelector('[data-graph-neighbours]');
        const template = list?.querySelector('template[data-graph-neighbour]') || panel.querySelector('template[data-graph-neighbour]');
        if (!list || !template) continue;
        list.querySelectorAll('[data-graph-row]').forEach(r => r.remove());
        const rows = new Map();
        node.connectedEdges().not('.hidden').forEach(e => {
            const out = e.source().same(node);
            const other = out ? e.target() : e.source();
            if (other.same(node)) return;
            const seen = rows.get(other.id());
            if (seen) {
                if (seen.out !== out) seen.direction = 'both';
                seen.links.push(e.data('label'));
                return;
            }
            rows.set(other.id(), { other, out, direction: out ? 'out' : 'in', links: [e.data('label')] });
        });
        const ordered = [...rows.values()].sort((a, b) =>
            String(a.other.data('label')).localeCompare(String(b.other.data('label'))));
        for (const r of ordered) {
            const row = cloneTemplate(template);
            if (!row) break;
            row.setAttribute('data-graph-row', '');
            row.setAttribute('data-graph-direction', r.direction);
            fillSlots(row, r.other.data());
            const link = [...new Set(r.links.filter(Boolean))].join(', ');
            row.querySelectorAll('[data-graph-link]').forEach(s => {
                s.textContent = link;
                s.hidden = !link;
            });
            const acts = row.matches('[data-graph-action]') ? [row] : [];
            row.querySelectorAll('[data-graph-action]').forEach(a => acts.push(a));
            acts.forEach(a => {
                if (!a.getAttribute('value')) a.setAttribute('value', r.other.id());
            });
            list.insertBefore(row, template);
        }
        list.setAttribute('data-graph-count', String(ordered.length));
    }
}

/* ── 55-controls.js ──────────────────────────────────────────────── */
/* ── Controls ─────────────────────────────────────────────────────────────────
   Ordinary form controls and buttons, written by the app with the library's classes,
   that drive a graph with no script of the app's own:

     data-graph-action="…"     a button: zoom-in, zoom-out, fit, arrange, fullscreen,
                               export-png, export-svg, reset, select, focus, unfocus,
                               open, clear, hide, show-all, expand, collapse,
                               expand-all, collapse-all, connect, hulls, reload. An action on
                               one record takes its `value`, else the selection.
     data-graph-filter="kind"  a chip — a checkbox, or a toggle button with aria-pressed
                               — hides its `value` while it is off; a select or radios
                               choose one value, and "" chooses all. `edge.kind`
                               filters links.
     data-graph-show="muted"   a checkbox or toggle button: show muted records, or
                     "isolated"  records with no visible link.
     data-graph-search         a text field: marks matching records as it is typed in.
     data-graph-option="layout" a select or radios: layout, direction, spacing, labels,
                               edge-labels, colour, depth, nodes.
     data-graph-option="zoom"  a range, a select or radios: the zoom in percent of the
                               drawing's own size, both ways — choosing one zooms, and
                               a zoom by wheel, pinch, key or button moves it.
     data-graph-stats="{nodes} records · {edges} links"
                               text the script keeps current, in the app's words.

   A toggle button is flipped by the script (`aria-pressed`), so its state is the
   script's; a checkbox, a radio, a select and a text field keep their native state,
   which a Blazor binding can own. Reset puts every one back as it was first drawn.
   ─────────────────────────────────────────────────────────────────────────── */

const CONTROL_SELECTOR = '[data-graph-action],[data-graph-filter],[data-graph-show],[data-graph-search],[data-graph-option]';

/* The app's elements of one kind that belong to a graph — its controls, its stats, its
   panel, its live region. One belongs to the graph that the nearest `data-graph-for`
   around it names, else to the graph it is inside, else to the first graph in its
   `[data-graph-frame]`; and everything inside an element that names the graph with
   `data-graph-for` is the graph's, wherever that element is on the page. */
function scoped(g, selector) {
    const found = new Set();
    const mine = c => {
        const named = c.closest('[data-graph-for]');
        if (named && named.getAttribute('data-graph-for')) return named.getAttribute('data-graph-for') === g.el.id;
        const inside = c.closest('[data-graph]');
        if (inside) return inside === g.el;
        const frame = c.closest('[data-graph-frame]');
        return !!frame && frame.querySelector('[data-graph]') === g.el;
    };
    const frame = g.el.closest('[data-graph-frame]');
    (frame || g.el).querySelectorAll(selector).forEach(c => { if (mine(c)) found.add(c); });
    if (g.el.id) {
        document.querySelectorAll(`[data-graph-for="${CSS.escape(g.el.id)}"]`).forEach(scope => {
            if (scope.matches(selector)) found.add(scope);
            scope.querySelectorAll(selector).forEach(c => { if (mine(c)) found.add(c); });
        });
    }
    return [...found].filter(c => !c.closest('template'));
}

function controlsOf(g) {
    return scoped(g, CONTROL_SELECTOR).filter(c => !c.closest('[data-graph-row]'));
}

const isToggle = c => c.tagName === 'BUTTON' && (c.hasAttribute('data-graph-filter') || c.hasAttribute('data-graph-show')
    || ['connect', 'hulls', 'fullscreen'].includes(c.getAttribute('data-graph-action')));
const isOn = c => (c.type === 'checkbox' || c.type === 'radio' ? c.checked : c.getAttribute('aria-pressed') === 'true');

/* What was on screen at the start, so Reset can put it back. */
function rememberControls(g) {
    for (const c of controlsOf(g)) {
        if (c.__graphStart !== undefined) continue;
        if (c.type === 'checkbox' || c.type === 'radio') c.__graphStart = c.checked;
        else if (c.tagName === 'SELECT') c.__graphStart = Array.from(c.options).map(o => o.selected);
        else if (isToggle(c)) c.__graphStart = c.getAttribute('aria-pressed') === 'true';
        else if (c.hasAttribute('data-graph-search')) c.__graphStart = c.value;
        else c.__graphStart = null;
    }
}

function restoreControls(g) {
    for (const c of controlsOf(g)) {
        if (c.__graphStart === undefined || c.__graphStart === null) continue;
        if (c.type === 'checkbox' || c.type === 'radio') c.checked = c.__graphStart;
        else if (c.tagName === 'SELECT') Array.from(c.options).forEach((o, i) => { o.selected = !!c.__graphStart[i]; });
        else if (isToggle(c)) c.setAttribute('aria-pressed', c.__graphStart ? 'true' : 'false');
        else if (c.hasAttribute('data-graph-search')) c.value = c.__graphStart;
    }
}

/* The filter the controls add up to, over the one the app set by call. A chip — a
   checkbox or a toggle button — that is off hides its value (`except`); a select or a
   radio group chooses (`nodes`), and its empty value chooses everything. A field no
   control mentions is left as the call set it. */
function filterFromControls(g) {
    const spec = JSON.parse(JSON.stringify(g.baseFilter || {}));
    for (const k of ['nodes', 'except', 'edges', 'edgesExcept']) spec[k] = Object.assign(Object.create(null), spec[k]);
    const chosen = new Map();
    const off = new Map();
    const split = v => String(v ?? '').split(/\s+/).filter(Boolean);
    let touched = false;
    for (const c of controlsOf(g)) {
        if (c.hasAttribute('data-graph-filter')) {
            touched = true;
            const field = c.getAttribute('data-graph-filter');
            if (c.tagName === 'SELECT') {
                const values = Array.from(c.selectedOptions).map(o => o.value);
                chosen.set(field, values.includes('') || !values.length ? null : new Set(values));
            } else if (c.type === 'radio') {
                if (c.checked) chosen.set(field, c.value === '' ? null : new Set(split(c.value)));
            } else {
                if (!off.has(field)) off.set(field, new Set());
                if (!isOn(c)) split(c.value ?? c.getAttribute('value')).forEach(v => off.get(field).add(v));
            }
        } else if (c.hasAttribute('data-graph-show')) {
            touched = true;
            spec[c.getAttribute('data-graph-show')] = isOn(c);
        }
    }
    const place = (field, values, nodeKey, edgeKey) => {
        const edgeField = field.startsWith('edge.');
        const name = edgeField ? field.slice(5) : field;
        const into = spec[edgeField ? edgeKey : nodeKey];
        if (!values || values.size === 0) delete into[name];
        else into[name] = [...values];
    };
    for (const [field, values] of chosen) place(field, values, 'nodes', 'edges');
    for (const [field, values] of off) place(field, values, 'except', 'edgesExcept');
    spec.focus = g.focusId || null;
    spec.depth = g.depth;
    spec.hide = [...new Set([...(spec.hide || []), ...g.hiddenIds])];
    return { spec, touched };
}

function writeStats(g, s) {
    for (const el of scoped(g, '[data-graph-stats]')) {
        const template = el.getAttribute('data-graph-stats');
        if (!template) continue;
        // `data-graph-stats-match` replaces the sentence while a search is marking records.
        const which = s.matches && g.query && el.getAttribute('data-graph-stats-match') ? el.getAttribute('data-graph-stats-match') : template;
        el.textContent = which.replace(/\{(\w+)\}/g, (_, k) => (k in s && s[k] !== null ? String(s[k]) : ''));
    }
}

async function control(g, c, type) {
    if (c.hasAttribute('data-graph-search')) {
        // Marked as it is typed, but the view settles on the matches once the typing
        // pauses: a view that flies to each keystroke's matches is impossible to read.
        clearTimeout(g.typing);
        const value = c.value;
        g.typing = setTimeout(() => {
            if (g.disposed) return;
            search(g, value, true);
            changed(g);
        }, 140);
        return;
    }
    if (c.hasAttribute('data-graph-option')) {
        const name = c.getAttribute('data-graph-option');
        if ((c.type === 'radio' || c.type === 'checkbox') && !c.checked) return;
        return option(g, name, c.value);
    }
    if (isToggle(c) && type === 'click') {
        c.setAttribute('aria-pressed', c.getAttribute('aria-pressed') === 'true' ? 'false' : 'true');
    }
    if (c.hasAttribute('data-graph-filter') || c.hasAttribute('data-graph-show')) {
        if (c.tagName === 'BUTTON' && type !== 'click') return;
        return refilter(g, true);
    }
    const action = c.getAttribute('data-graph-action');
    if (!action || (type !== 'click' && c.tagName === 'BUTTON')) return;
    const value = c.getAttribute('value') || c.value || null;
    return act(g, action, value, c);
}

async function refilter(g, animate) {
    const { spec } = filterFromControls(g);
    applyFilter(g, spec);
    if (g.query) search(g, g.query, false);
    await arrange(g, animate);
    changed(g);
}

function target(g, value) {
    const cy = g.cy;
    if (value) {
        const e = cy.getElementById(value);
        return e.nonempty() ? e : null;
    }
    if (g.menu?.target) return g.menu.target;
    return g.selected && g.selected.nonempty() ? g.selected : g.keyed || null;
}

async function act(g, action, value, c) {
    const ele = ['select', 'focus', 'open', 'hide', 'expand', 'collapse'].includes(action) ? target(g, value) : null;
    switch (action) {
        case 'zoom-in': return zoomBy(g, 1.3);
        case 'zoom-out': return zoomBy(g, 1 / 1.3);
        case 'fit': return fitAll(g);
        case 'arrange': return arrange(g, true);
        case 'fullscreen': return fullscreen(g, c);
        case 'export-png': return download(g, 'png', c?.getAttribute('data-graph-filename'));
        case 'export-svg': return download(g, 'svg', c?.getAttribute('data-graph-filename'));
        case 'reset': return reset(g);
        case 'select':
            if (ele) {
                select(g, ele);
                centreOn(g, ele);
            }
            return;
        case 'clear': return select(g, null);
        case 'focus': return focusOn(g, ele ? ele.id() : null);
        case 'unfocus': return focusOn(g, null);
        case 'open': return ele ? open(g, ele, false) : undefined;
        case 'hide':
            if (ele) {
                g.hiddenIds.add(ele.id());
                await refilter(g, true);
            }
            return;
        case 'show-all':
            g.hiddenIds.clear();
            return refilter(g, true);
        case 'expand': return ele ? collapseGroups(g, 'expand', ele) : undefined;
        case 'collapse': return ele ? collapseGroups(g, 'collapse', ele) : undefined;
        case 'expand-all': return collapseGroups(g, 'expand', null);
        case 'collapse-all': return collapseGroups(g, 'collapse', null);
        case 'connect': return connect(g, c ? c.getAttribute('aria-pressed') === 'true' : !g.drawing);
        case 'hulls': return hulls(g, c ? c.getAttribute('aria-pressed') === 'true' : !g.hullsOn);
        case 'reload': return g.api.reload();
        default:
            warnOnce('action:' + action, `"${action}" is not a graph action.`);
    }
}

async function option(g, name, value) {
    const o = g.options;
    switch (name) {
        case 'layout':
            if (!knownLayout(value)) return warnOnce('layout:' + value, `"${value}" is not a layout.`);
            o.layout = value;
            g.touched = false;
            restyle(g);
            await arrange(g, true);
            break;
        case 'direction': o.direction = directionOf(value); g.touched = false; restyle(g); await arrange(g, true); break;
        case 'spacing': o.spacing = value; g.touched = false; await arrange(g, true); break;
        case 'nodes':
            o.nodes = value === 'box' ? 'box' : 'dot';
            followEdgeLabels(o);
            measureBoxes(g);
            restyle(g);
            g.touched = false;
            await arrange(g, true);
            break;
        case 'labels': o.labels = value; restyle(g); declutter(g); break;
        case 'edge-labels':
            o.edgeLabels = value;
            o.edgeLabelsChosen = true;
            // Names written on every link are held at their size from now on, so the links
            // take the zoom they have been skipping.
            g.cy.batch(() => g.cy.edges().data('zoom', g.step));
            restyle(g);
            break;
        case 'colour': case 'color': o.colourBy = value || 'tone'; restyle(g); break;
        // Chosen by the reader, so drawn even over the route a layered layout found.
        case 'curve': o.curve = value || 'bezier'; o.curveChosen = !!value; restyle(g); break;
        case 'arrows': o.arrows = value; restyle(g); break;
        // The zoom is the view, not the drawing: nothing changes that a change event reports.
        case 'zoom': return zoomTo(g, value);
        case 'depth':
            g.depth = Math.max(1, Math.min(Number(value) || 1, 6));
            if (g.focusId) await refilter(g, true);
            break;
        default:
            return warnOnce('option:' + name, `"${name}" is not a graph option.`);
    }
    changed(g);
}

/* The zoom a control shows: the drawing's own, the engine's divided by
   `data-graph-scale`, in percent. */
const percentOf = g => Math.round(ownZoom(g) * 100);

/* A zoom chosen on a control, about the middle of the frame. Not animated, so a slider
   being dragged is followed as it moves; the names are placed when the view rests. */
function zoomTo(g, percent) {
    const cy = g.cy;
    const asked = Number(percent);
    if (!(asked > 0)) return;
    g.touched = true;
    const level = Math.max(cy.minZoom(), Math.min(cy.maxZoom(), (asked / 100) * g.options.scale));
    cy.stop();
    cy.zoom({ level, renderedPosition: { x: cy.width() / 2, y: cy.height() / 2 } });
}

/* Every zoom control shows the zoom as it is, however it got there. A range or a number
   field the app gave no `min` or `max` takes the graph's zoom range. A select shows the
   option of that percentage, else its option with an empty value — "a zoom no option
   names" — else none; radios the same. Only when the zoom changed, unless `all`. */
function showZoom(g, all) {
    if (g.disposed || !g.cy) return;
    const percent = percentOf(g);
    if (!all && g.shownZoom === percent) return;
    g.shownZoom = percent;
    for (const c of controlsOf(g)) {
        if (c.getAttribute('data-graph-option') !== 'zoom') continue;
        if (c.tagName === 'SELECT') {
            const options = Array.from(c.options);
            const at = options.findIndex(o => o.value !== '' && Math.round(Number(o.value)) === percent);
            const index = at >= 0 ? at : options.findIndex(o => o.value === '');
            if (c.selectedIndex !== index) c.selectedIndex = index;
        } else if (c.type === 'radio') {
            const on = Math.round(Number(c.value)) === percent;
            if (c.checked !== on) c.checked = on;
        } else if (c.tagName === 'INPUT') {
            const range = percentRange(g);
            if (!c.hasAttribute('min')) c.min = String(range.min);
            if (!c.hasAttribute('max')) c.max = String(range.max);
            if (c.value !== String(percent)) c.value = String(percent);
        }
    }
}
const percentRange = g => ({
    min: Math.round((g.cy.minZoom() / g.options.scale) * 100),
    max: Math.round((g.cy.maxZoom() / g.options.scale) * 100),
});

/* Everything back as it was first drawn: the controls, and what they changed — the
   filter, the focus, the search, the view options, the outlines, drawing mode and the
   folds the data started with. */
async function reset(g) {
    restoreControls(g);
    g.hiddenIds.clear();
    g.focusId = g.options.focus || null;
    g.depth = g.startDepth || g.options.depth;
    g.query = '';
    select(g, null);
    const start = g.startView || {};
    const boxesChanged = start.nodes !== g.options.nodes;
    Object.assign(g.options, start);
    if (boxesChanged) measureBoxes(g);
    restyle(g);
    if (!!g.hullsOn !== !!g.options.hulls) await hulls(g, g.options.hulls);
    if (!!g.drawing !== !!g.options.connect) await connect(g, g.options.connect);
    if (g.disposed) return;
    if (g.ec) {
        const cy = g.cy;
        g.quietFolds = true;
        try {
            g.ec.expandAll({ animate: false, fisheye: false });
            const folded = cy.nodes(':parent').filter(n => flag(n.data('fields')?.collapsed));
            if (folded.nonempty()) g.ec.collapse(folded, { animate: false, fisheye: false });
        } finally {
            g.quietFolds = false;
        }
    }
    g.touched = false;
    await refilter(g, true);
    if (g.disposed) return;
    search(g, '', false);
    changed(g);
    showZoom(g, true);
}

async function focusOn(g, id) {
    g.focusId = id;
    await refilter(g, true);
}

function centreOn(g, ele) {
    const cy = g.cy;
    cy.stop();
    if (!glides(g)) cy.center(ele);
    else cy.animate({ center: { eles: ele } }, { duration: 220, easing: 'ease-out-cubic', complete: () => settle(g) });
}

/* The browser's own full screen, on the frame around the graph — `[data-graph-frame]`
   when the app wrote one, so its toolbar and panel come along — else the graph. */
function fullscreen(g, button) {
    const frame = g.el.closest('[data-graph-frame]') || g.el;
    // Out of full screen when this graph has it; into it otherwise, even from another
    // element's — the browser hands full screen over.
    if (document.fullscreenElement === frame) document.exitFullscreen?.();
    else frame.requestFullscreen?.().catch(() => button?.setAttribute('aria-pressed', 'false'));
}

/* ── 56-edge-tools.js ──────────────────────────────────────────────── */
/* ── A button on a link ───────────────────────────────────────────────────────
   A control at the middle of each link — remove it, put a step into it — for a
   diagram the reader edits: a flow, a pipeline, a state machine. The control is the
   app's markup, written once inside the graph as a template:

     <template data-graph-edge-tool>
       <span class="graph-edge-tool">
         <button class="btn btn--sm btn--icon" type="button" value="remove">
           <i class="ri-close-line" aria-hidden="true"></i>
           <span class="visually-hidden">Remove the link <span data-graph-field="label"></span></span>
         </button>
       </span>
     </template>

   One copy per link on screen, beside the template, with `data-graph-edge-id` naming its
   link and every `[data-graph-field]` slot filled with the link's field as text. Each sits
   on its link's midpoint — the engine's own, read from the drawing, so nothing is
   measured — and follows the view, a record dragged and a layout as they move; one whose
   midpoint is outside the frame is hidden. `data-graph-edge-tool="calls reads"` gives
   the control only to links of those kinds, and a template for each kind can give each
   its own.

   Pressing a button in a copy dispatches `sedna-graph-edge` on the graph — the link, and
   the button's `value` — cancelable. The app changes its own data, as it does for a link
   the reader drew. `data-graph-managed`, for a page with no app behind it, removes the
   link for `value="remove"` unless the event was cancelled.

   For a diagram the reader edits, not a large map: every copy is placed again whenever
   the view moves.
   ─────────────────────────────────────────────────────────────────────────── */

function edgeTools(g) {
    const templates = [...g.el.querySelectorAll('template[data-graph-edge-tool]')].filter(t => t.closest('[data-graph]') === g.el);
    if (!templates.length) return null;
    const cy = g.cy;
    const copies = new Map();
    let queued = false;

    const kindsOf = t => (t.getAttribute('data-graph-edge-tool') || '').split(/\s+/).filter(Boolean);
    const templateFor = e => templates.find(t => {
        const kinds = kindsOf(t);
        return !kinds.length || kinds.includes(e.data('kind') || '');
    });
    // A link of the app's: on screen, and neither a line being drawn nor a folded group's stand-in.
    const eligible = e => !e.hasClass('hidden') && !e.hasClass('eh-preview') && !e.hasClass('eh-ghost-edge')
        && !e.hasClass('cy-expand-collapse-meta-edge') && !e.source().hasClass('hidden') && !e.target().hasClass('hidden');

    /* The copies the links on screen ask for: made, filled, and taken away again. */
    function sync() {
        if (g.disposed) return;
        const want = new Map();
        cy.edges().forEach(e => {
            if (!eligible(e)) return;
            const t = templateFor(e);
            if (t) want.set(e.id(), { e, t });
        });
        for (const [id, copy] of copies) {
            if (want.get(id)?.t === copy.__graphTemplate) continue;
            copy.remove();
            copies.delete(id);
        }
        for (const [id, { e, t }] of want) {
            let copy = copies.get(id);
            if (!copy) {
                copy = cloneTemplate(t);
                if (!copy) continue;
                copy.__graphTemplate = t;
                copy.setAttribute('data-graph-edge-id', id);
                copy.hidden = true;
                t.parentNode.insertBefore(copy, t);
                copies.set(id, copy);
            }
            fillSlots(copy, e.data());
            copy.setAttribute('data-graph-tone', e.data('tone') || '');
        }
        place();
    }

    /* Each copy on its link's midpoint, in the frame's own pixels: the canvas fills the
       frame, so the drawing's point times the zoom plus the pan is where it is. */
    function place() {
        queued = false;
        if (g.disposed || !copies.size) return;
        const zoom = cy.zoom(), pan = cy.pan(), w = cy.width(), h = cy.height();
        for (const [id, copy] of copies) {
            const e = cy.getElementById(id);
            let m = null;
            try {
                m = e.nonempty() ? e.midpoint() : null;
            } catch (x) { /* not drawn yet */ }
            const x = m ? m.x * zoom + pan.x : NaN, y = m ? m.y * zoom + pan.y : NaN;
            const off = !Number.isFinite(x) || !Number.isFinite(y) || x < 0 || y < 0 || x > w || y > h;
            if (copy.hidden !== off) copy.hidden = off;
            if (!off) copy.style.transform = `translate(${Math.round(x)}px, ${Math.round(y)}px)`;
        }
    }

    // Placed once for everything that moved in one turn — a layout moves every record — and after every frame the engine draws:
    // a record that changed size has its link's midpoint worked out when it is drawn, which can be a frame after the change.
    const soon = () => {
        if (!queued) {
            queued = true;
            queueMicrotask(place);
        }
    };

    function onClick(ev) {
        const copy = ev.target.closest?.('[data-graph-edge-id]');
        if (!copy || !copies.has(copy.getAttribute('data-graph-edge-id'))) return;
        const button = ev.target.closest('button, [role="button"]');
        if (!button || !copy.contains(button)) return;
        const e = cy.getElementById(copy.getAttribute('data-graph-edge-id'));
        if (e.empty()) return;
        const detail = edgeDetail(e, button.getAttribute('value') || null);
        if (!g.emit('sedna-graph-edge', detail, true)) return;
        if (g.options.managed && detail.value === 'remove') {
            g.set({ nodes: g.model.nodes, edges: g.model.edges.filter(x => x.id !== detail.id) }, { quiet: true }).catch(report);
        }
    }

    cy.on('viewport resize', soon);
    cy.on('render', place);
    cy.on('position', 'node', soon);
    g.el.addEventListener('click', onClick);

    return {
        sync,
        destroy() {
            cy.off('viewport resize', soon);
            cy.off('render', place);
            cy.off('position', 'node', soon);
            g.el.removeEventListener('click', onClick);
            for (const copy of copies.values()) copy.remove();
            copies.clear();
        },
    };
}

/* A link as the events carry it: plain data, every field a string or null. */
function edgeDetail(e, value) {
    const d = e.data();
    const fields = Object.create(null);
    for (const [k, v] of Object.entries(d.fields || {})) fields[k] = v === null || v === undefined ? null : String(v);
    return {
        id: d.id,
        source: d.source,
        target: d.target,
        label: d.label ?? null,
        kind: d.kind ?? null,
        tone: d.tone ?? null,
        state: d.state ?? null,
        fields,
        value: value ?? null,
    };
}

/* ── 60-export.js ──────────────────────────────────────────────── */
/* ── Export ───────────────────────────────────────────────────────────────────
   The whole drawing — every record on screen, not only the part in view — as a picture:

     data-graph-action="export-png"   cytoscape's own renderer, at twice the resolution
     data-graph-action="export-svg"   written here, from the drawing's geometry

   The SVG is Sedna.UI's own rather than the cytoscape-svg plugin, which is GPL-3.0 and
   cannot ship in an Apache-2.0 package. It is also the better file: each record is a
   group with a <title>, the text is text, and every colour is the colour the canvas
   resolved from the tokens at the moment of export — so a dark-theme export is dark.

   `data-graph-filename` on the button names the file; otherwise it is the graph's id.
   From script, graph.export('svg' | 'png') resolves a Blob.
   ─────────────────────────────────────────────────────────────────────────── */

const SVG_NS = 'http://www.w3.org/2000/svg';

async function exportImage(g, format) {
    const ground = palette(g.colours).ground;
    // The whole drawing, so what is off screen is brought up to the zoom and the names of
    // what is on it, which the view keeps current only near itself.
    rezoom(g, true);
    declutter(g, true);
    if (format === 'png') {
        return g.cy.png({ output: 'blob-promise', bg: ground, full: true, scale: 2, maxWidth: 8000, maxHeight: 8000 });
    }
    return new Blob([svgOf(g, ground)], { type: 'image/svg+xml' });
}

async function download(g, format, filename) {
    const blob = await exportImage(g, format === 'png' ? 'png' : 'svg');
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = (filename || g.el.id || 'graph').replace(/\.(svg|png)$/i, '') + '.' + format;
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 10000);
}

// An element as it rests: the dimming around a lit neighbourhood is the reader's pointer,
// not the drawing.
const opacityOf = ele => (ele.hasClass('dim') ? 1 : ele.numericStyle('opacity'));

const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
const num = n => (Math.round(n * 100) / 100).toString();

// A regular polygon with `sides`, point up, fitted to the square [-1, 1].
function ngon(sides, rotation = 0) {
    const pts = [];
    for (let i = 0; i < sides; i++) {
        const a = rotation - Math.PI / 2 + (i * 2 * Math.PI) / sides;
        pts.push([Math.cos(a), Math.sin(a)]);
    }
    const xs = pts.map(p => p[0]), ys = pts.map(p => p[1]);
    const minX = Math.min(...xs), maxX = Math.max(...xs), minY = Math.min(...ys), maxY = Math.max(...ys);
    return pts.map(([x, y]) => [((x - minX) / (maxX - minX)) * 2 - 1, ((y - minY) / (maxY - minY)) * 2 - 1]);
}

function star() {
    const pts = [];
    for (let i = 0; i < 10; i++) {
        const r = i % 2 === 0 ? 1 : 0.4;
        const a = -Math.PI / 2 + (i * Math.PI) / 5;
        pts.push([Math.cos(a) * r, Math.sin(a) * r]);
    }
    return pts;
}

const POLYGONS = {
    triangle: [[0, -1], [1, 1], [-1, 1]],
    diamond: [[0, -1], [1, 0], [0, 1], [-1, 0]],
    tag: [[-1, -1], [0.25, -1], [1, 0], [0.25, 1], [-1, 1]],
    vee: [[-1, -1], [0, -0.333], [1, -1], [0, 1]],
    rhomboid: [[-1, -1], [0.333, -1], [1, 1], [-0.333, 1]],
    pentagon: ngon(5),
    hexagon: ngon(6),
    heptagon: ngon(7),
    octagon: ngon(8, Math.PI / 8),
    star: star(),
};

function shapeSvg(shape, x, y, w, h, attrs) {
    const base = shape.replace(/^round-/, '');
    const rounded = shape.startsWith('round-');
    if (base === 'ellipse') return `<ellipse cx="${num(x)}" cy="${num(y)}" rx="${num(w / 2)}" ry="${num(h / 2)}" ${attrs}/>`;
    if (POLYGONS[base]) {
        const pts = POLYGONS[base].map(([px, py]) => `${num(x + (px * w) / 2)},${num(y + (py * h) / 2)}`).join(' ');
        return `<polygon points="${pts}" stroke-linejoin="${rounded ? 'round' : 'miter'}" ${attrs}/>`;
    }
    // rectangle, round-rectangle, cut-rectangle, barrel, bottom-round-rectangle and the rest.
    const r = base === 'rectangle' && !rounded ? 0 : Math.min(w / 4, h / 4, 8);
    return `<rect x="${num(x - w / 2)}" y="${num(y - h / 2)}" width="${num(w)}" height="${num(h)}" rx="${num(r)}" ${attrs}/>`;
}

let measureCtx = null;
function wrapLines(text, maxWidth, font) {
    measureCtx = measureCtx || document.createElement('canvas').getContext('2d');
    measureCtx.font = font;
    const out = [];
    for (const para of String(text).split('\n')) {
        const words = para.split(/\s+/).filter(Boolean);
        let line = '';
        for (const w of words) {
            const next = line ? line + ' ' + w : w;
            if (line && measureCtx.measureText(next).width > maxWidth) {
                out.push(line);
                line = w;
            } else {
                line = next;
            }
        }
        out.push(line);
    }
    return out;
}

function edgePath(e) {
    const s = e.sourceEndpoint(), t = e.targetEndpoint();
    const curve = e.style('curve-style');
    let d = `M ${num(s.x)} ${num(s.y)}`;
    let before = s;
    if (/taxi|segments/.test(curve)) {
        const pts = e.segmentPoints() || [];
        pts.forEach(p => { d += ` L ${num(p.x)} ${num(p.y)}`; });
        if (pts.length) before = pts[pts.length - 1];
        d += ` L ${num(t.x)} ${num(t.y)}`;
    } else if (/bezier/.test(curve)) {
        const cps = e.controlPoints() || [];
        if (cps.length === 0) {
            d += ` L ${num(t.x)} ${num(t.y)}`;
        } else {
            for (let i = 0; i < cps.length; i++) {
                const cp = cps[i];
                const end = i < cps.length - 1 ? { x: (cp.x + cps[i + 1].x) / 2, y: (cp.y + cps[i + 1].y) / 2 } : t;
                d += ` Q ${num(cp.x)} ${num(cp.y)} ${num(end.x)} ${num(end.y)}`;
            }
            before = cps[cps.length - 1];
        }
    } else {
        d += ` L ${num(t.x)} ${num(t.y)}`;
    }
    return { d, s, t, before, after: (/bezier/.test(curve) && (e.controlPoints() || []).length) ? e.controlPoints()[0] : ((e.segmentPoints() || [])[0] || t) };
}

function arrowSvg(tip, from, size, colour) {
    const a = Math.atan2(tip.y - from.y, tip.x - from.x);
    const l = size, w = size * 0.6;
    const bx = tip.x - Math.cos(a) * l, by = tip.y - Math.sin(a) * l;
    const p1 = [bx + Math.cos(a + Math.PI / 2) * w / 2, by + Math.sin(a + Math.PI / 2) * w / 2];
    const p2 = [bx + Math.cos(a - Math.PI / 2) * w / 2, by + Math.sin(a - Math.PI / 2) * w / 2];
    return `<polygon points="${num(tip.x)},${num(tip.y)} ${num(p1[0])},${num(p1[1])} ${num(p2[0])},${num(p2[1])}" fill="${colour}"/>`;
}

function svgOf(g, ground) {
    const cy = g.cy;
    const visible = cy.elements().not('.hidden').not('.eh-ghost, .eh-ghost-edge, .eh-preview, .eh-handle');
    const bb = visible.boundingBox({ includeLabels: true, includeOverlays: false });
    const pad = 24;
    const x0 = bb.x1 - pad, y0 = bb.y1 - pad, w = bb.w + pad * 2, h = bb.h + pad * 2;
    const font = palette(g.colours).font;
    const boxed = boxIcon(g.options.textScale || 1);
    const out = [];
    const title = g.el.getAttribute('aria-label');
    out.push(`<svg xmlns="${SVG_NS}" viewBox="${num(x0)} ${num(y0)} ${num(w)} ${num(h)}" width="${Math.round(w)}" height="${Math.round(h)}" role="img"${title ? ` aria-label="${esc(title)}"` : ''} font-family="${esc(font)}">`);
    if (title) out.push(`<title>${esc(title)}</title>`);
    out.push(`<rect x="${num(x0)}" y="${num(y0)}" width="${num(w)}" height="${num(h)}" fill="${ground}"/>`);

    // The outlines around groups, underneath everything: their paths are already in the
    // drawing's own coordinates.
    if (g.hullsOn && g.bb) {
        for (const path of g.bb.getPaths()) {
            const d = path.node.getAttribute('d');
            if (!d) continue;
            const st = path.node.style;
            out.push(`<path class="graph-outline" d="${esc(d)}" fill="${st.fill || 'none'}" stroke="${st.stroke || 'none'}" stroke-width="${st.strokeWidth || 1}"/>`);
        }
    }

    // Groups underneath, outermost first.
    const parents = visible.nodes(':parent').toArray().sort((a, b) => a.ancestors().length - b.ancestors().length);
    for (const p of parents) {
        const b = p.boundingBox({ includeLabels: false });
        const fill = p.style('background-color'), stroke = p.style('border-color');
        out.push(`<g class="graph-group"><title>${esc(p.data('label') || p.id())}</title>`
            + `<rect x="${num(b.x1)}" y="${num(b.y1)}" width="${num(b.w)}" height="${num(b.h)}" rx="8" fill="${fill}" fill-opacity="${p.numericStyle('background-opacity')}" stroke="${stroke}" stroke-dasharray="6 4" stroke-width="${p.numericStyle('border-width')}"/>`
            + (p.style('label') ? `<text x="${num(b.x1 + b.w / 2)}" y="${num(b.y1 - 6)}" text-anchor="middle" font-size="${num(p.numericStyle('font-size'))}" font-weight="600" fill="${p.style('color')}">${esc(p.style('label'))}</text>` : '')
            + '</g>');
    }

    for (const e of visible.edges().toArray()) {
        const colour = e.style('line-color');
        const width = e.numericStyle('width');
        const opacity = opacityOf(e) * e.numericStyle('line-opacity');
        const dash = e.style('line-style') === 'dashed' ? ' stroke-dasharray="6 4"' : e.style('line-style') === 'dotted' ? ' stroke-dasharray="1.5 3.5" stroke-linecap="round"' : '';
        const geo = edgePath(e);
        const size = (5 + width * 2.5) * e.numericStyle('arrow-scale');
        let arrows = '';
        if (e.style('target-arrow-shape') !== 'none') arrows += arrowSvg(geo.t, geo.before, size, colour);
        if (e.style('source-arrow-shape') !== 'none') arrows += arrowSvg(geo.s, geo.after, size, colour);
        const label = e.style('label');
        const mid = e.midpoint();
        out.push(`<g class="graph-link" opacity="${num(opacity)}"><title>${esc(e.data('label') || `${e.source().data('label')} → ${e.target().data('label')}`)}</title>`
            + `<path d="${geo.d}" fill="none" stroke="${colour}" stroke-width="${num(width)}"${dash}/>${arrows}`
            + (label ? `<text x="${num(mid.x)}" y="${num(mid.y)}" text-anchor="middle" dominant-baseline="middle" font-size="${num(e.numericStyle('font-size'))}" fill="${e.style('color')}" stroke="${ground}" stroke-width="3" paint-order="stroke">${esc(label)}</text>` : '')
            + '</g>');
    }

    for (const n of visible.nodes().not(':parent').toArray()) {
        const p = n.position();
        const nw = n.width(), nh = n.height();
        const box = (n.data('display') || g.options.nodes) === 'box';
        const fill = n.style('background-color');
        const stroke = n.style('border-color');
        const bw = n.numericStyle('border-width');
        const dashed = n.style('border-style') === 'dashed' ? ' stroke-dasharray="5 3"' : '';
        const attrs = `fill="${fill}" fill-opacity="${num(n.numericStyle('background-opacity'))}" stroke="${stroke}" stroke-opacity="${num(n.numericStyle('border-opacity'))}" stroke-width="${num(bw)}"${dashed}`;
        const parts = [`<g class="graph-record" opacity="${num(opacityOf(n))}"><title>${esc([n.data('label'), n.data('meta')].filter(Boolean).join(' — '))}</title>`];
        parts.push(shapeSvg(n.style('shape'), p.x, p.y, nw, nh, attrs));
        // A run's ring, outside the record (43-run.js) — but not the keyboard's, which is the reader's place.
        const ring = n.hasClass('keyed') ? 0 : n.numericStyle('outline-width');
        if (ring > 0 && n.numericStyle('outline-opacity') > 0) {
            const grow = bw + ring + n.numericStyle('outline-offset');
            const ringDash = n.style('outline-style') === 'dashed' ? ' stroke-dasharray="4 2"' : '';
            parts.push(shapeSvg(n.style('shape'), p.x, p.y, nw + grow, nh + grow,
                `class="graph-ring" fill="none" stroke="${n.style('outline-color')}" stroke-width="${num(ring)}"${ringDash}`));
        }
        const icon = n.data('icon') ? g.icons.image(n.data('icon'), box ? stroke : ground, 32) : null;
        if (icon) {
            // A box's icon sits in from its left edge, as on the canvas; a dot's is centred.
            const size = box ? boxed.size : Math.min(nw, nh) * 0.56;
            const ix = box ? p.x - nw / 2 + boxed.at : p.x - size / 2;
            parts.push(`<image href="${icon}" x="${num(ix)}" y="${num(p.y - size / 2)}" width="${num(size)}" height="${num(size)}"/>`);
        }
        const label = n.style('label');
        if (label) {
            const size = n.numericStyle('font-size');
            const weight = n.style('font-weight');
            const colour = n.style('color');
            if (box) {
                const maxW = n.numericStyle('text-max-width');
                const lines = wrapLines(label, maxW, `${weight} ${size}px ${font}`);
                const lh = size * 1.35;
                const top = p.y - ((lines.length - 1) * lh) / 2;
                const tx = p.x + (n.data('icon') ? boxed.shift : 0);
                parts.push(`<text x="${num(tx)}" y="${num(top)}" text-anchor="middle" dominant-baseline="middle" font-size="${num(size)}" font-weight="${weight}" fill="${colour}">`
                    + lines.map((l, i) => `<tspan x="${num(tx)}" y="${num(top + i * lh)}">${esc(l)}</tspan>`).join('') + '</text>');
            } else {
                // Beneath the record, or beside it where the stylesheet put it there.
                const halign = n.style('text-halign');
                const beside = n.style('text-valign') === 'center' && (halign === 'right' || halign === 'left');
                const tx = beside ? p.x + (halign === 'right' ? 1 : -1) * nw / 2 + n.numericStyle('text-margin-x') : p.x;
                const ty = beside ? p.y : p.y + nh / 2 + n.numericStyle('text-margin-y') + size;
                const anchor = beside ? (halign === 'right' ? 'start' : 'end') : 'middle';
                parts.push(`<text x="${num(tx)}" y="${num(ty)}" text-anchor="${anchor}"${beside ? ' dominant-baseline="middle"' : ''} font-size="${num(size)}" font-weight="${weight}" fill="${colour}" stroke="${ground}" stroke-width="${num(size * 0.22 * 2)}" stroke-linejoin="round" paint-order="stroke">${esc(label)}</text>`);
            }
        }
        parts.push('</g>');
        out.push(parts.join(''));
    }
    out.push('</svg>');
    return out.filter(Boolean).join('\n');
}

/* ── 61-plugins.js ──────────────────────────────────────────────── */
/* ── Plugins: drawing links, folding groups, outlining groups ─────────────────
   Each is loaded the first time a graph asks for it, from beside the engine.

   Drawing a link — cytoscape-edgehandles. `data-graph-connect` starts a graph in
   drawing mode; `data-graph-action="connect"` on a toggle button switches it. In it,
   dragging from one record to another draws a link, and the graph dispatches
   `sedna-graph-connect` { source, target }. The line drawn is removed again: the app
   adds the link to its own data and the graph shows it, as a drop in a drag-and-drop
   list is the app's to make. `data-graph-managed` keeps it instead, for a page with no
   app behind it.

   Folding groups — cytoscape-expand-collapse. Records with a `data-parent` are drawn
   inside it; `data-graph-collapse` gives every group a fold cue, drawn with the
   library's own icons in the token colours. `data-collapsed` on a group starts it
   folded. Folding and unfolding dispatch `sedna-graph-collapse` / `sedna-graph-expand`.

   Outlining groups — cytoscape-bubblesets. `data-graph-hulls`, or the `hulls` toggle,
   draws a soft outline in its tone around every `data-group` of two or more records,
   routed around the records that are not in it. It follows the records as they move.
   ─────────────────────────────────────────────────────────────────────────── */

async function connect(g, on) {
    g.drawing = !!on;
    if (!on) {
        g.eh?.disableDrawMode();
        g.el.removeAttribute('data-graph-drawing');
        return;
    }
    await plugin('edgehandles');
    // Turned off again, or taken down, while it loaded.
    if (g.disposed || !g.drawing) return;
    if (!g.eh) {
        g.eh = g.cy.edgehandles({
            canConnect: (source, target) => !source.same(target) && !source.isParent() && !target.isParent()
                && !target.hasClass('hidden'),
            edgeParams: (source, target) => ({ data: { source: source.id(), target: target.id(), drawn: true } }),
            hoverDelay: 120,
            snap: true,
            snapThreshold: 36,
            snapFrequency: 15,
            noEdgeEventsInDraw: true,
            disableBrowserGestures: true,
        });
        g.cy.on('ehcomplete', (event, source, target, added) => {
            const detail = { source: source.id(), target: target.id() };
            added.remove();
            if (g.options.managed) {
                const next = { nodes: g.model.nodes, edges: g.model.edges.concat([{ source: detail.source, target: detail.target, kind: 'drawn' }]) };
                g.set(next, { quiet: true });
            }
            g.emit('sedna-graph-connect', detail);
        });
    }
    g.eh.enableDrawMode();
    g.el.setAttribute('data-graph-drawing', '');
}

// The folding plugin of a graph, made once; null when the graph went while it loaded.
async function collapsible(g) {
    if (g.ec) return g.ec;
    await plugin('expandCollapse');
    if (g.disposed) return null;
    // Another call that waited for the same load has made it.
    if (g.ec) return g.ec;
    const p = palette(g.colours);
    g.ec = g.cy.expandCollapse({
        layoutBy: null,
        fisheye: false,
        animate: !reducedMotion(),
        animationDuration: 240,
        undoable: false,
        cueEnabled: true,
        expandCollapseCuePosition: 'top-left',
        expandCollapseCueSize: 14,
        expandCollapseCueLineSize: 9,
        expandCueImage: g.icons.image('ri-add-box-line', p.fg, 28) || undefined,
        collapseCueImage: g.icons.image('ri-checkbox-indeterminate-line', p.fg, 28) || undefined,
        expandCollapseCueSensitivity: 1,
        zIndex: 2,
    });
    // The fold cue is drawn on the plugin's own canvas when a group is selected, and that
    // canvas is cleared whenever the engine resizes — which it does on its own when any
    // ancestor's attributes change. So the cue is drawn again once the resize has settled.
    let cue = 0;
    g.cy.on('resize', () => {
        clearTimeout(cue);
        cue = setTimeout(() => {
            if (g.disposed) return;
            const chosen = g.cy.nodes(':selected');
            if (chosen.length === 1 && isGroup(chosen)) chosen.emit('select');
        }, 320);
    });
    g.listeners.push(() => clearTimeout(cue));
    g.cy.on('expandcollapse.aftercollapse', 'node', e => {
        if (!g.quietFolds) g.emit('sedna-graph-collapse', { id: e.target.id(), label: e.target.data('label') });
        afterStructure(g);
    });
    g.cy.on('expandcollapse.afterexpand', 'node', e => {
        // Folded records were out of the drawing while the view options and the zoom
        // changed; they come back drawn as the rest are.
        measureBoxes(g);
        if (g.options.nodes !== 'box') g.cy.batch(() => e.target.union(e.target.descendants()).union(e.target.descendants().connectedEdges()).data('zoom', g.step));
        if (g.quietFolds) {
            afterStructure(g);
            return;
        }
        g.emit('sedna-graph-expand', { id: e.target.id(), label: e.target.data('label') });
        afterStructure(g);
        // Unfolded where it was folded from, over whatever the drawing put there since: the
        // drawing is arranged again around it, once, however many groups opened at once —
        // after the plugin's own unfolding has finished moving them, or it moves them back.
        clearTimeout(g.unfolding);
        g.unfolding = setTimeout(() => { if (!g.disposed) arrange(g, true).catch(report); }, reducedMotion() ? 0 : 300);
    });
    return g.ec;
}

async function collapseGroups(g, mode, ele) {
    const ec = await collapsible(g);
    if (!ec) return;
    if (ele) {
        if (mode === 'expand' && ec.isExpandable(ele)) ec.expand(ele);
        else if (mode === 'collapse' && ec.isCollapsible(ele)) ec.collapse(ele);
    } else if (mode === 'expand') {
        ec.expandAll();
    } else {
        ec.collapseAll();
    }
}

// A group that can fold or unfold: one drawn around its records, or one folded away.
const isGroup = n => n.isParent() || n.hasClass('cy-expand-collapse-collapsed-node');

// Folds an open group and unfolds a folded one.
function toggleFold(g, n) {
    if (!g.ec || !isGroup(n)) return false;
    if (g.ec.isExpandable(n)) g.ec.expand(n);
    else if (g.ec.isCollapsible(n)) g.ec.collapse(n);
    else return false;
    return true;
}

// The ids of the groups folded now, and every record hidden inside them.
function foldedIds(g) {
    if (!g.ec) return [];
    return g.cy.nodes('.cy-expand-collapse-collapsed-node').map(n => n.id());
}

function afterStructure(g) {
    if (g.hullsOn) drawHulls(g);
    g.minimap?.draw();
    declutter(g);
    changed(g);
}

async function hulls(g, on) {
    g.hullsOn = !!on;
    if (!on) {
        clearHulls(g);
        return;
    }
    await plugin('layers');
    await plugin('bubblesets');
    // Turned off again, or taken down, while they loaded.
    if (g.disposed || !g.hullsOn) return;
    if (!g.bb) g.bb = g.cy.bubbleSets({ interactive: false, throttle: 60 });
    drawHulls(g);
}

/* Every outline taken away. bubblesets leaves an empty object in each element's scratch as
   it removes a path, and reads that as a cached measurement the next time a path covers
   the element, which throws — so the scratch goes with the paths. Deleted from the scratch
   itself: the engine's removeScratch restyles every element it is called on, and this runs
   whenever the outlines are drawn again. */
function clearHulls(g) {
    if (!g.bb) return;
    g.bb.getPaths().slice().forEach(p => g.bb.removePath(p));
    if (g.cy.destroyed()) return;
    g.cy.elements().forEach(e => {
        const scratch = e.scratch();
        if (scratch && 'bubbleSets' in scratch) delete scratch.bubbleSets;
    });
}

function drawHulls(g) {
    if (!g.bb) return;
    const cy = g.cy;
    clearHulls(g);
    const shown = cy.nodes().not('.hidden').filter(n => !n.isParent() && n.data('group'));
    const groups = new Map();
    shown.forEach(n => {
        const k = n.data('group');
        if (!groups.has(k)) groups.set(k, []);
        groups.get(k).push(n);
    });
    const all = cy.nodes().not('.hidden').filter(n => !n.isParent());
    for (const [key, members] of groups) {
        if (members.length < 2) continue;
        const nodes = cy.collection(members);
        const heart = cy.getElementById(key);
        // The group's own tone: its heart's, else what most of its members wear.
        let tone = heart.nonempty() ? nodeTone(heart, g.options) : null;
        if (!tone) {
            const count = new Map();
            members.forEach(m => { const t = nodeTone(m, g.options); count.set(t, (count.get(t) || 0) + 1); });
            tone = [...count.entries()].sort((a, b) => b[1] - a[1])[0][0];
        }
        const colour = g.colours.token(tone, palette(g.colours).line);
        // Routed through lines of its own between members that no link joins, so a group
        // spread across the drawing is still one outline, not none.
        g.bb.addPath(nodes, nodes.edgesWith(nodes).not('.hidden'), all.not(nodes), {
            virtualEdges: true,
            style: { fill: withAlpha(colour, 0.12), stroke: withAlpha(colour, 0.55), strokeWidth: '1.5' },
        });
    }
    // Drawn again once the renderer has caught up with the positions it was just given.
    setTimeout(() => { if (!g.disposed && g.bb) g.bb.update(true); }, 0);
}

/* ── 70-graph.js ──────────────────────────────────────────────── */
/* ── A graph ──────────────────────────────────────────────────────────────────
   One `[data-graph]` element, from its markup to a drawing:

     1. its options, from its attributes (and from a call's, which win);
     2. its records, from its list, its URL or the call;
     3. an engine made without its canvas — cytoscape prepares every element it is
        handed for drawing, and most of a first filter's work is hiding elements, so
        the canvas is given only what is left, once the first layout has run;
     4. the controls read, the filter applied, the layout run, the canvas mounted and
        the view fitted — so the first drawing is already the one the reader asked for;
     5. `data-graph-state` on the element: loading, ready, empty, filtered or error.
        The stylesheet shows the app's `.graph-wait` and `.graph-empty` from it. A graph
        with `data-graph-deferred` stays loading until its records arrive by call.

   Events, bubbling from the element, each with plain data in `detail`:

     sedna-graph-ready     { nodes, edges, matches, totalNodes, totalEdges, selected }
     sedna-graph-change    the same, after a filter, a search, new data or a fold
     sedna-graph-select    the record selected, or { id: null }
     sedna-graph-open      the record opened — cancelable; else its data-href is followed
     sedna-graph-hover     the record pointed at or reached by keyboard
     sedna-graph-context   { id, x, y } — cancelable; else the app's [data-graph-menu] opens
     sedna-graph-connect   { source, target } — a link the reader drew
     sedna-graph-expand, sedna-graph-collapse   { id }

   A record's detail is { id, label, kind, group, cluster, parent, meta, href, tone,
   state, tags, fields, keyboard }.
   ─────────────────────────────────────────────────────────────────────────── */

const graphs = new Map();

/* A record added live, with data-graph-arrive="pop": one halo in its own colour swells
   out from it and fades, so a record that appears across the room is seen arriving.
   Still under reduced motion, in a hidden tab and for a crowd of arrivals. The live region's
   data-graph-announce-arrive, if the app wrote one, says each arrival in the app's words,
   motion or not. */
function arrive(g, nodes) {
    const region = scoped(g, '[data-graph-live]')[0];
    const template = region?.getAttribute('data-graph-announce-arrive');
    if (template) {
        region.textContent = '';
        const words = nodes.not('.hidden').map(n => fillAnnouncement(template, n)).join(' ');
        setTimeout(() => { if (!g.disposed) region.textContent = words; }, 30);
    }
    if (g.options.arrive !== 'pop' || reducedMotion() || document.visibilityState !== 'visible' || nodes.length > 24) return;
    nodes.not('.hidden').forEach(n => {
        const colour = n.style('border-color');
        n.style({ 'overlay-color': colour, 'overlay-opacity': 0.4, 'overlay-padding': 2 });
        n.animation({ style: { 'overlay-opacity': 0, 'overlay-padding': 18 }, duration: 700, easing: 'ease-out' })
            .play().promise('completed')
            .then(() => { if (!g.disposed && n.inside()) n.removeStyle('overlay-color overlay-opacity overlay-padding'); });
    });
}

function readOptions(el, given) {
    const d = el.dataset;
    const has = name => el.hasAttribute('data-graph-' + name) && el.getAttribute('data-graph-' + name) !== 'false';
    const o = {
        layout: d.graphLayout || 'force',
        direction: d.graphDirection || 'TB',
        spacing: d.graphSpacing || 'normal',
        nodes: d.graphNodes === 'box' ? 'box' : 'dot',
        labels: d.graphLabels || 'auto',
        edgeLabels: d.graphEdgeLabels || null,
        curve: d.graphCurve || null,
        arrows: d.graphArrows || 'none',
        colourBy: d.graphColour || d.graphColor || 'tone',
        open: d.graphOpen || 'dbltap',
        wheel: d.graphWheel || 'focus',
        hover: d.graphHover || 'light',
        select: d.graphSelect || 'single',
        drag: d.graphDrag !== 'false',
        renderer: d.graphRenderer === 'webgl' ? 'webgl' : 'canvas',
        src: d.graphSrc || null,
        focus: d.graphFocus || null,
        depth: Number(d.graphFocusDepth) || 1,
        fitMax: fitMaxOf(d.graphFitMax),
        scale: scaleOf(d.graphScale),
        hold: has('hold'),
        managed: has('managed'),
        deferred: has('deferred'),
        connect: has('connect'),
        collapse: has('collapse'),
        hulls: has('hulls'),
        arrive: d.graphArrive === 'pop' ? 'pop' : null,
    };
    Object.assign(o, given || {});
    if (!knownLayout(o.layout)) {
        warnOnce('layout:' + o.layout, `"${o.layout}" is not a layout; using force.`);
        o.layout = 'force';
    }
    o.direction = directionOf(o.direction);
    // Chosen, or following the drawing: boxes write their links' labels, dots only when lit.
    o.edgeLabelsChosen = !!o.edgeLabels;
    followEdgeLabels(o);
    o.curveChosen = !!o.curve;
    o.curve = o.curve || 'bezier';
    return o;
}

/* `data-graph-fit-max`: a zoom above 0, or nothing — the drawing's own ceiling. */
function fitMaxOf(value) {
    if (value === undefined || value === '') return null;
    const n = Number(value);
    if (Number.isFinite(n) && n > 0) return n;
    warnOnce('fit-max:' + value, `data-graph-fit-max "${value}" is not a zoom above 0; the fit keeps its own ceiling.`);
    return null;
}

/* `data-graph-scale`: how many times its size the drawing is drawn, above 0 — or 1. */
function scaleOf(value) {
    if (value === undefined || value === '') return 1;
    const n = Number(value);
    if (Number.isFinite(n) && n > 0) return n;
    warnOnce('scale:' + value, `data-graph-scale "${value}" is not a number above 0; the graph is drawn at its own size.`);
    return 1;
}

/* The options a reader can change, as they were when the graph was first drawn — what
   Reset puts back. */
const VIEW_OPTIONS = ['layout', 'direction', 'spacing', 'nodes', 'labels', 'edgeLabels', 'edgeLabelsChosen', 'colourBy', 'curve', 'curveChosen', 'arrows'];
const viewOf = o => Object.fromEntries(VIEW_OPTIONS.map(k => [k, o[k]]));

function followEdgeLabels(o) {
    if (!o.edgeLabelsChosen) o.edgeLabels = o.nodes === 'box' ? 'always' : 'hover';
}

// The view options a control that is already on at the start asks for — a checked
// layout radio wins over nothing, never over the element's own attribute.
function optionsFromControls(g) {
    for (const c of controlsOf(g)) {
        if (!c.hasAttribute('data-graph-option')) continue;
        const name = c.getAttribute('data-graph-option');
        const on = c.tagName === 'SELECT' ? true : (c.type === 'radio' || c.type === 'checkbox') ? c.checked : false;
        if (!on) continue;
        const key = { layout: 'layout', direction: 'direction', spacing: 'spacing', labels: 'labels', colour: 'colourBy',
            color: 'colourBy', 'edge-labels': 'edgeLabels', curve: 'curve', nodes: 'nodes', arrows: 'arrows' }[name];
        const attr = 'data-graph-' + (name === 'colour' || name === 'color' ? 'colour' : name);
        if (key && !g.el.hasAttribute(attr) && !(key in (g.given || {}))) {
            g.options[key] = key === 'nodes' ? (c.value === 'box' ? 'box' : 'dot') : key === 'direction' ? directionOf(c.value) : c.value;
            if (key === 'edgeLabels') g.options.edgeLabelsChosen = true;
            // A curve the reader chose is drawn, even over the route a layered layout found;
            // an empty choice is the layout's own.
            if (key === 'curve') {
                g.options.curveChosen = !!c.value;
                g.options.curve = c.value || 'bezier';
            }
        }
        if (name === 'depth') g.depth = Math.max(1, Math.min(Number(c.value) || 1, 6));
    }
    followEdgeLabels(g.options);
}

let boxCtx = null;
function boxMetrics(node, font, k) {
    boxCtx = boxCtx || document.createElement('canvas').getContext('2d');
    const label = node.meta ? node.label + '\n' + node.meta : node.label;
    // At the text size of 16 a record's text is 12.5px, a line 17px and the padding 14 and 28; at any
    // other the same, times the page's own scale.
    const iconRoom = node.icon ? 24 * k : 0;
    const maxText = 200 * k;
    let widest = 0, lines = 0;
    for (const [i, line] of label.split('\n').entries()) {
        boxCtx.font = `${i === 0 && (node.hub || node.root) ? 600 : 400} ${12.5 * k}px ${font}`;
        const w = boxCtx.measureText(line).width;
        widest = Math.max(widest, Math.min(w, maxText));
        lines += Math.max(1, Math.ceil(w / maxText));
    }
    return {
        boxLabel: label,
        boxW: Math.round(Math.min(Math.max(widest + 28 * k + iconRoom, 72 * k), maxText + 28 * k + iconRoom)),
        boxH: Math.round(14 * k + lines * 17 * k),
    };
}

/* The model as cytoscape elements, with what is worked out from the whole graph: each
   record's degree, its size, whether it heads a group, a box's measurements, whether a
   link crosses between islands, and the state of a run it is drawn in — its own, else
   skipped when it leaves a step that was skipped, else its target's. */
function toElements(g) {
    const { nodes, edges } = g.model;
    const degree = new Map();
    edges.forEach(e => {
        degree.set(e.source, (degree.get(e.source) || 0) + 1);
        degree.set(e.target, (degree.get(e.target) || 0) + 1);
    });
    const groupNames = new Set(nodes.map(n => n.group).filter(Boolean));
    const groupSize = new Map();
    nodes.forEach(n => { if (n.group) groupSize.set(n.group, (groupSize.get(n.group) || 0) + 1); });
    const parents = new Set(nodes.map(n => n.parent).filter(Boolean));
    const byId = new Map(nodes.map(n => [n.id, n]));
    const font = g.colours ? g.colours.font() : 'system-ui, sans-serif';
    const out = [];
    for (const n of nodes) {
        const d = degree.get(n.id) || 0;
        const display = n.display || g.options.nodes;
        const data = Object.assign({}, n, {
            parent: n.parent || undefined,
            degree: d,
            // A group's own record also weighs what is filed under it, so it is its island's largest.
            size: sizeOf(n.weight ?? d + (groupSize.get(n.id) || 0) / 2),
            hub: n.hub || n.root || groupNames.has(n.id) || parents.has(n.id),
            // The app's own data-hub, which outranks a record that is a hub by heading a group.
            marked: !!n.hub,
            display,
            zoom: g.step || 1,
        }, display === 'box' ? boxMetrics(n, font, g.options.textScale) : { boxLabel: n.label, boxW: null, boxH: null });
        if (!data.parent) delete data.parent;
        const el = { group: 'nodes', data };
        if (n.x !== null && n.y !== null) el.position = { x: n.x, y: n.y };
        out.push(el);
    }
    for (const e of edges) {
        const s = byId.get(e.source), t = byId.get(e.target);
        out.push({
            group: 'edges',
            data: Object.assign({}, e, {
                across: !!(s.group && t.group && s.group !== t.group),
                run: e.state || (s.state === 'skipped' ? 'skipped' : t.state) || null,
                zoom: g.step || 1,
            }),
        });
    }
    return out;
}

function measureBoxes(g) {
    const font = g.colours.font();
    const byId = new Map(g.model.nodes.map(m => [m.id, m]));
    g.cy.batch(() => g.cy.nodes().forEach(n => {
        const model = byId.get(n.id());
        if (!model) return;
        const mode = model.display || g.options.nodes;
        const next = Object.assign({ display: mode }, mode === 'box' ? boxMetrics(model, font, g.options.textScale) : { boxLabel: model.label });
        // Only what changed: this runs on every unfolding, and data set is a restyle.
        if (!sameData(n.data(), next)) n.data(next);
    }));
}

function nodeDetail(ele, extra) {
    const d = ele.data();
    const fields = Object.create(null);
    for (const [k, v] of Object.entries(d.fields || {})) fields[k] = v === null || v === undefined ? null : String(v);
    return Object.assign({
        id: d.id,
        label: d.label ?? null,
        kind: d.kind ?? null,
        group: d.group ?? null,
        cluster: d.cluster ?? null,
        parent: d.parent ?? null,
        meta: d.meta ?? null,
        href: d.href ?? null,
        tone: d.tone ?? null,
        state: d.state ?? null,
        placeholder: !!d.placeholder,
        tags: d.tags || [],
        fields,
        keyboard: false,
    }, extra || {});
}

/* The engine's stylesheet built again — a restyle of every element, so only when something
   it is built from has changed: one of the options it reads, the app's own rules, or a
   colour (`force`, from a repaint). Laying the drawing out again, or changing an option the
   stylesheet does not read, restyles nothing. */
const STYLE_OPTIONS = ['nodes', 'layout', 'direction', 'curve', 'curveChosen', 'edgeLabels', 'arrows', 'colourBy', 'veil', 'links'];
/* How many links, as far as the stylesheet cares: every count it draws at full strength is one. */
const linksOf = g => (linkStrength(g.model.edges.length) === 1 ? 0 : Math.round(g.model.edges.length / 200) * 200);
const styleKeyOf = o => STYLE_OPTIONS.map(k => String(o[k])).join('|');

function restyle(g, force) {
    if (g.model) g.options.links = linksOf(g);
    const key = styleKeyOf(g.options);
    if (force || key !== g.styleKey) {
        g.styleKey = key;
        g.cy.style(styleFor(g.colours, g.icons, g.options, g.extraStyle));
    }
    colouring(g);
}

// The colouring on show, for the stylesheet: an app's legend for each colouring can
// follow it with CSS alone — `[data-graph-colouring="status"]`.
function colouring(g) {
    g.el.setAttribute('data-graph-colouring', g.options.colourBy || 'tone');
}

function changed(g) {
    // Taken down while what changed it was still under way: there is no one to tell.
    if (g.disposed) return null;
    restyle(g);
    const s = stats(g);
    const empty = g.model.nodes.length === 0;
    // Still waiting for the records a call will bring: the wait stays up, not "empty".
    // Data that could not be read is the error state until it can.
    if (g.failed) g.el.setAttribute('data-graph-state', 'error');
    else if (!g.awaiting) g.el.setAttribute('data-graph-state', empty ? 'empty' : s.nodes === 0 ? 'filtered' : 'ready');
    writeStats(g, s);
    g.edgeTools?.sync();
    showZoom(g, true);
    g.emit('sedna-graph-change', s);
    return s;
}

function select(g, ele) {
    const cy = g.cy;
    const next = ele && ele.nonempty() && !ele.hasClass('hidden') && g.options.select !== 'none' ? ele : null;
    const same = (!next && !g.selected) || (next && g.selected && g.selected.same(next));
    cy.batch(() => {
        cy.elements(':selected').unselect();
        if (next) next.select();
    });
    g.selected = next;
    light(g, resting(g));
    declutter(g);
    showDetail(g);
    if (!same) g.emit('sedna-graph-select', next ? nodeDetail(next) : { id: null });
    writeStats(g, stats(g));
}

/* `sedna-graph-open` first; the record's data-href only if nobody cancelled it — by
   clicking a real anchor, so Blazor's router and every other client-side router routes
   it instead of reloading the page. */
function open(g, ele, keyboard) {
    const detail = nodeDetail(ele, { keyboard: !!keyboard });
    // The same address rule as every href the main script writes (ui._.safeHref).
    const href = window.sednaUi._.safeHref(detail.href);
    if (!g.emit('sedna-graph-open', detail, true) || !href) return;
    const a = document.createElement('a');
    a.href = href;
    document.body.appendChild(a);
    a.click();
    a.remove();
}

/* Lays the drawing out again and, the first time, gives it its canvas. With `animate`,
   the records travel from where they were — except in a crowd, where a hundred moving
   dots read as noise and cost frames the reader wanted for something else. */
async function arrange(g, animate) {
    if (g.disposed) return;
    const cy = g.cy;
    const run = (g.arranging = (g.arranging || 0) + 1);
    const moving = cy.nodes().not('.hidden').filter(n => !n.isParent());
    const before = animate && cy.container() && moving.length <= 600 && !reducedMotion() && document.visibilityState === 'visible'
        ? new Map(moving.map(n => [n.id(), Object.assign({}, n.position())])) : null;
    unzoomed(g);
    // Mounted before the first layout, not after: cytoscape's springs and rings size their
    // box from the container, and a drawing made headless could never be arranged back to.
    // The filter has already hidden what will not be shown, so only that is prepared, and
    // the app's .graph-wait covers the canvas until the state leaves loading.
    mount(g);
    // A layout that makes room for names measures every name, not just the ones the
    // declutter is showing now: which those are depends on where the records were, and a
    // drawing measured with half its names would grow into itself once they came back.
    // Any other layout measures no name, and is not made to restyle the hidden ones twice.
    const measuring = measuresNames(g);
    const quiet = measuring ? cy.nodes('.unlabelled') : cy.collection();
    if (quiet.nonempty()) cy.batch(() => quiet.removeClass('unlabelled'));
    // A name's box is worked out when the canvas next draws it, so one that has just changed
    // — shown again, or resized for a new zoom — is measured stale until its style is updated.
    if (measuring) cy.nodes().updateStyle();
    // While a layout runs the view holds still: a resize that fitted and settled it now would
    // hide names the layout is measuring and change the zoom it measures them at.
    g.laying = (g.laying || 0) + 1;
    try {
        await arrangeWith(cy, g.options.layout, g.options, g.el);
        if (!g.disposed) await atScale(g, run);
    } finally {
        g.laying--;
        if (quiet.nonempty() && !cy.destroyed()) cy.batch(() => quiet.filter(n => n.inside()).addClass('unlabelled'));
    }
    if (run !== g.arranging || g.disposed) return;
    if (before) {
        const after = new Map(moving.map(n => [n.id(), Object.assign({}, n.position())]));
        if (!g.touched) fitView(g, null, true);
        cy.batch(() => moving.forEach(n => { if (before.has(n.id())) n.position(before.get(n.id())); }));
        moving.forEach(n => n.animate({ position: after.get(n.id()) }, { duration: 380, easing: 'ease-in-out-cubic' }));
        // While the records travel, a frame that changes size only resizes; it fits once
        // they have landed, to where they landed.
        g.travelling = true;
        setTimeout(() => {
            g.travelling = false;
            if (g.disposed) return;
            if (g.refit && !g.touched) fitView(g, null, false);
            g.refit = false;
            settle(g);
            g.minimap?.now();
            if (g.hullsOn) drawHulls(g);
        }, 420);
    } else {
        if (!g.touched) fitView(g, null, false);
        else settle(g);
        g.minimap?.now();
        if (g.hullsOn) drawHulls(g);
    }
}

/* A name around dots is held at its screen size, so a drawing seen zoomed out has larger
   names in it than the one the layout measured — and where the layout made room for names,
   in a group's box or a layered hierarchy, they grow into their neighbours. So there the
   layout runs again at the zoom the drawing will be seen at. */
// Whether a layout of this graph makes room for its names: a layered one or one showing
// every name lays them out, and groups are drawn around them.
const measuresNames = g => g.options.nodes !== 'box'
    && (g.options.layout === 'dagre' || g.options.labels === 'all' || g.cy.nodes(':parent').not('.hidden').nonempty());

async function atScale(g, run) {
    const cy = g.cy;
    if (g.touched || !measuresNames(g)) return;
    // The first drawing is made the moment the canvas is mounted, before the engine has
    // measured its container.
    cy.resize();
    const visible = () => cy.elements().not('.hidden').not('.eh-ghost, .eh-preview, .eh-handle');
    // With groups, the layout stands and only the groups move: each is pushed clear of its
    // neighbours, its records' names measured at the zoom it will be seen at.
    const grouped = g.options.layout !== 'dagre' && g.options.labels !== 'all';
    if (grouped) untangle(visible());
    // Only ever smaller: a drawing seen at the zoom it was measured at, or closer, has names
    // no larger than were made room for — so each pass either settles it or measures again
    // for a smaller zoom, and it cannot swing back and forth.
    for (let pass = 0; pass < 6; pass++) {
        const shown = cy.nodes().not('.hidden');
        if (shown.empty()) return;
        const seen = stepOf(Math.min(1, Math.max(holdFloor(g), fitOf(g, shown).zoom / g.options.scale)));
        if (seen >= g.step) return;
        g.step = seen;
        cy.batch(() => cy.elements().data('zoom', seen));
        cy.nodes().updateStyle();
        if (grouped) {
            untangle(visible());
        } else {
            await arrangeWith(cy, g.options.layout, g.options, g.el);
            if (run !== g.arranging || g.disposed) return;
        }
    }
}

/* A dot is held at a readable screen size by shrinking it in the drawing as the zoom grows,
   and a layout measures records — so it is handed their own size first, and the view puts
   the zoom back when it settles. Otherwise arranging zoomed in is a different drawing. */
function unzoomed(g) {
    g.step = 1;
    // Records only — a link's width is nothing a layout measures, and the view gives links
    // their zoom back when it settles. Below a zoom of 1 only a name's size differs, so a
    // record is reset there only for a layout that measures names. Not only when the step
    // was elsewhere: what was off screen may still hold an older zoom.
    const names = measuresNames(g);
    const stale = g.cy.nodes().filter(n => (names ? n.data('zoom') !== 1 : n.data('zoom') > 1));
    if (stale.nonempty()) g.cy.batch(() => stale.data('zoom', 1));
}

function mount(g) {
    const cy = g.cy;
    if (cy.container()) return;
    // Which renderer is decided here, once the records are known — a deferred graph has
    // none when it is made. cytoscape reads its renderer hints from the options it was
    // made with when it mounts, so the hint is set on them; the vendored version is pinned.
    // WebGL is cytoscape's newer renderer: faster on a real GPU for many thousands of
    // elements, and still marked experimental upstream — so it is the app's choice,
    // `data-graph-renderer="webgl"`, never switched on by a count.
    const count = cy.elements().length;
    const webgl = g.options.renderer === 'webgl';
    try {
        cy._private.options.webgl = webgl;
        cy._private.options.textureOnViewport = !webgl && count > 1500;
        cy._private.options.hideEdgesOnViewport = !webgl && count > 5000;
        cy._private.options.pixelRatio = pixelRatioOf(g.host);
    } catch (e) { /* an engine that moved its options: the canvas renderer, as made */ }
    cy.mount(g.host);
    // Where cytoscape registers an instance made with a container, which mounting does
    // not: devtools, and the browser tests, find the graph there.
    g.host._cyreg = Object.assign({}, g.host._cyreg, { cy });
    // How lighting will dim, decided before the first drawing rather than at the first hover.
    veilOf(g);
    const canvas = g.el.querySelector('[data-graph-minimap]');
    if (canvas) g.minimap = minimap(g, canvas);
}

async function fetchData(url) {
    const response = await fetch(url, { credentials: 'same-origin', headers: { Accept: 'application/json' } });
    if (!response.ok) throw new Error(`data-graph-src "${url}" answered ${response.status}.`);
    return response.json();
}

/* Whether an element's data already says everything `next` does. */
function sameData(had, next) {
    for (const k in next) {
        const a = had[k], b = next[k];
        if (a === b) continue;
        if (a && b && typeof a === 'object' && typeof b === 'object') {
            if (JSON.stringify(a) !== JSON.stringify(b)) return false;
            continue;
        }
        // An absent value and a null one draw the same.
        if ((a ?? null) !== (b ?? null)) return false;
    }
    return true;
}

/* Where records that have just arrived are put: beside what they link to that is already
   drawn, else in a column beside the drawing. Worked out for all of them at once — one
   pass over the links, one measurement of the drawing — rather than a pass per record. */
function positionsNear(g, ids) {
    const cy = g.cy;
    const fresh = new Set(ids);
    const next = new Map();
    for (const e of g.model.edges) {
        if (fresh.has(e.source)) (next.get(e.source) || next.set(e.source, []).get(e.source)).push(e.target);
        if (fresh.has(e.target)) (next.get(e.target) || next.set(e.target, []).get(e.target)).push(e.source);
    }
    let bb = null;
    let loose = 0;
    return ids.map((id, i) => {
        const placed = (next.get(id) || []).map(o => cy.getElementById(o)).filter(o => o.nonempty() && o.inside());
        if (placed.length) {
            const x = placed.reduce((s, o) => s + o.position('x'), 0) / placed.length;
            const y = placed.reduce((s, o) => s + o.position('y'), 0) / placed.length;
            return { x: x + 40 * Math.cos((i + 1) * golden), y: y + 40 * Math.sin((i + 1) * golden) };
        }
        bb = bb || cy.nodes().not('.hidden').boundingBox({ includeLabels: false });
        return { x: (Number.isFinite(bb.x2) ? bb.x2 : 0) + 60, y: (Number.isFinite(bb.y1) ? bb.y1 : 0) + 40 * loose++ };
    });
}

/* New data for a drawing that stands. What stayed keeps its place; what changed is
   restyled in place; what left goes; what arrived is put beside what it links to and
   the springs make room for it — so a link written while the page is open appears
   where the reader is looking, rather than the whole map rearranging under the pointer.
   A layout whose shape is the point — a hierarchy, a grid — runs again instead. */
async function setData(g, data, opts = {}) {
    await g.started;
    if (g.disposed) return;
    // Records that arrived: whatever could not be read before is answered.
    g.failed = false;
    const cy = g.cy;
    const first = g.awaiting;
    if (first) {
        // The first records of a deferred graph: a first drawing, laid out whole, and
        // not animated — there is no earlier drawing for the records to travel from.
        g.awaiting = false;
        opts = Object.assign({}, opts, { relayout: true });
    }
    const folded = foldedIds(g);
    g.quietFolds = true;
    if (g.ec && folded.length) g.ec.expandAll({ animate: false, fisheye: false });
    g.model = normalise(data);
    const els = toElements(g);
    const wanted = new Map(els.map(e => [e.data.id, e]));
    const plugin = e => e.hasClass('eh-ghost') || e.hasClass('eh-handle') || e.hasClass('eh-preview') || e.hasClass('eh-ghost-edge');
    const removed = cy.elements().filter(e => !wanted.has(e.id()) && !plugin(e));
    const fresh = els.filter(e => cy.getElementById(e.data.id).empty());
    // Removing a group removes what is inside it, so a record that stays is taken out of a
    // group that goes before it does; the moves below put it where it now belongs.
    const leaving = removed.nodes().filter(n => n.isParent());
    if (leaving.nonempty()) {
        leaving.children().filter(c => wanted.has(c.id()) && !leaving.contains(c)).forEach(c => c.move({ parent: null }));
    }
    removed.remove();
    // New records first, placed beside what they link to — so an existing record can be
    // moved into a group that has only just arrived, and a new link has both its ends.
    const freshNodes = fresh.filter(e => e.group === 'nodes');
    const near = positionsNear(g, freshNodes.filter(e => !e.position).map(e => e.data.id));
    let i = 0;
    const addedNodes = cy.add(freshNodes.map(e => Object.assign(e, { position: e.position || near[i++] })));
    cy.batch(() => {
        els.forEach(e => {
            const ex = cy.getElementById(e.data.id);
            if (ex.empty() || addedNodes.contains(ex)) return;
            // id, source, target and parent are immutable as data: an end or a group that
            // changed is a move.
            // A move replaces the element, so the data goes on what it returns.
            const d = Object.assign({}, e.data);
            let target = ex;
            if (e.group === 'nodes') {
                if ((ex.data('parent') || null) !== (d.parent || null)) target = ex.move({ parent: d.parent || null });
                delete d.parent;
            } else {
                if (ex.data('source') !== d.source || ex.data('target') !== d.target) target = ex.move({ source: d.source, target: d.target });
                delete d.source;
                delete d.target;
            }
            delete d.id;
            // The zoom is the view's to keep, not the data's.
            delete d.zoom;
            // Setting data restyles the element, so only an element whose data changed is
            // given it: new data for a large graph restyles what changed, not all of it.
            if (target !== ex || !sameData(ex.data(), d)) target.data(d);
        });
    });
    const added = addedNodes.union(cy.add(fresh.filter(e => e.group === 'edges')));
    // A few arrivals fade in where the reader is looking. A first drawing, or a crowd, just
    // appears: fading every element is a restyle of each one on every frame of the fade.
    if (!reducedMotion() && !first && added.length <= 240) {
        added.addClass('entering');
        setTimeout(() => { if (!g.disposed) added.removeClass('entering'); }, 30);
    }
    applyFilter(g, filterFromControls(g).spec);
    if (g.query) search(g, g.query, false);
    const shapeMatters = ['dagre', 'tree', 'grid', 'circle', 'concentric', 'fcose'].includes(g.options.layout);
    const many = addedNodes.length > Math.max(3, 0.25 * cy.nodes().length);
    if (opts.relayout || (!opts.quiet && (many || (shapeMatters && (addedNodes.nonempty() || removed.nodes().nonempty()))))) {
        await arrange(g, !first);
    } else if (addedNodes.nonempty() && g.options.layout !== 'preset') {
        // A record in a group cannot be laid out without its group, so a compound drawing
        // is laid out whole; the springs make room around new records everywhere else.
        const compound = addedNodes.some(n => n.isChild() || n.isParent());
        if (compound) {
            await arrange(g, true);
        } else {
            unzoomed(g);
            // Only what arrived and what it links to are sprung; the rest is not in the run,
            // so it stays where it is without being locked — locking restyles every record it
            // touches, and unlocking afterwards would free what the app itself had locked.
            const around = addedNodes.union(addedNodes.neighborhood()).not('.hidden');
            try {
                await settled(springs(around.union(around.edgesWith(around)), around.nodes().length, spacingOf(g.options.spacing), { numIter: 300 }));
            } catch (e) {
                report(e);
                await arrange(g, true);
            }
            if (g.disposed) return;
            settle(g);
            g.minimap?.now();
        }
    } else {
        settle(g);
        g.minimap?.now();
    }
    if (g.disposed) return;
    const arriving = addedNodes.filter(n => n.isParent() && flag(n.data('fields')?.collapsed));
    if (arriving.nonempty() && !g.ec) await collapsible(g).catch(report);
    if (g.disposed) return;
    if (g.ec) {
        const again = cy.collection(folded.map(id => cy.getElementById(id)).filter(n => n.nonempty())).union(arriving);
        if (again.nonempty()) g.ec.collapse(again, { animate: false, fisheye: false });
    }
    g.quietFolds = false;
    if (g.hullsOn) drawHulls(g);
    if (g.selected && (g.selected.removed() || g.selected.hasClass('hidden'))) select(g, null);
    else showDetail(g);
    flow(g);
    if (!first && addedNodes.nonempty()) arrive(g, addedNodes);
    const s = changed(g);
    if (first) g.emit('sedna-graph-ready', s);
}

/* The page's text size changed — the root font size set from script or by a rule: every size the
   drawing holds text at is worked out again, so dots' names, boxes and links' names stay of one size.
   Boxes are measured again, the stylesheet built again and the drawing laid out again, which the
   larger boxes need. */
function rescale(g) {
    if (g.disposed || !g.cy) return;
    const before = g.options.textScale, next = rootScale();
    if (next === before) return;
    g.options.textScale = next;
    // The reader's arrangement stays: every record keeps its place relative to the others, the whole
    // drawing growing or shrinking about its centre with the text, and the boxes are measured again.
    const cy = g.cy, ratio = next / before;
    // Records only: a group has no position of its own, it is as big as the records in it, and moving
    // it moves them again.
    const records = cy.nodes().filter(n => !n.isParent());
    const box = records.boundingBox({ includeLabels: false });
    const cx = (box.x1 + box.x2) / 2, cyy = (box.y1 + box.y2) / 2;
    cy.batch(() => records.forEach(n => {
        const p = n.position();
        n.position({ x: cx + (p.x - cx) * ratio, y: cyy + (p.y - cyy) * ratio });
    }));
    measureBoxes(g);
    restyle(g, true);
    if (!g.touched) fitView(g, null, false);
    declutter(g);
}

function repaint(g) {
    if (g.disposed || !g.cy) return;
    rescale(g);
    // Nothing the drawing is painted with changed: nothing to restyle.
    if (!g.colours.refresh()) return;
    g.icons.clear();
    restyle(g, true);
    // A theme may set the durations a run moves at.
    flow(g);
    if (g.hullsOn) drawHulls(g);
    if (g.ec) {
        const p = palette(g.colours);
        g.ec.setOption('expandCueImage', g.icons.image('ri-add-box-line', p.fg, 28) || undefined);
        g.ec.setOption('collapseCueImage', g.icons.image('ri-checkbox-indeterminate-line', p.fg, 28) || undefined);
    }
    g.minimap?.now();
}

/* The canvas painted at once rather than at the engine's next frame, which does not come
   before the browser takes the page for paper. */
function paintNow(g) {
    const r = g.cy.container() ? g.cy.renderer() : null;
    if (!r?.data?.canvasNeedsRedraw) return;
    r.data.canvasNeedsRedraw.fill(true);
    r.render({});
}

function wire(g) {
    const cy = g.cy;
    const el = g.el;
    const on = (target, type, fn, opts) => {
        target.addEventListener(type, fn, opts);
        g.listeners.push(() => target.removeEventListener(type, fn, opts));
    };

    // Names are placed again once the view rests, not while it moves: restyling records
    // mid-gesture is what made zooming stutter. A pan settles too, since what is kept
    // current is what is near the view. A timer rather than an animation frame: a frame
    // never comes for a tab that is not being painted.
    let pending = 0;
    cy.on('viewport', () => {
        // A zoom control follows the zoom as it moves, not once it rests.
        showZoom(g, false);
        clearTimeout(pending);
        pending = setTimeout(() => {
            pending = 0;
            if (g.disposed) return;
            // Settled already where it came to rest — by a fit, a zoom button or a key.
            const at = g.settledAt, pan = cy.pan();
            if (at && at.zoom === cy.zoom() && at.x === pan.x && at.y === pan.y) return;
            settle(g);
        }, 140);
    });
    g.listeners.push(() => clearTimeout(pending));

    let dragging = false, leaving = 0;
    cy.on('grab', 'node', () => { dragging = true; });
    cy.on('free', 'node', () => {
        dragging = false;
        declutter(g);
        if (g.hullsOn) g.bb?.update(true);
    });

    cy.on('mouseover', 'node', event => {
        if (dragging || g.drawing) return;
        const node = event.target;
        if (node.hasClass('eh-handle') || node.hasClass('eh-ghost')) return;
        clearTimeout(leaving);
        if (g.options.hover !== 'none') light(g, node);
        g.tip.show(node);
        g.host.style.cursor = 'pointer';
        g.emit('sedna-graph-hover', nodeDetail(node));
    });
    cy.on('mouseout', 'node', () => {
        g.tip.hide();
        g.host.style.cursor = '';
        clearTimeout(leaving);
        leaving = setTimeout(() => { if (!g.disposed) light(g, resting(g)); }, 90);
    });
    cy.on('mouseover', 'edge', event => {
        if (dragging || !event.target.data('label')) return;
        g.tip.show(event.target);
    });
    cy.on('mouseout', 'edge', () => g.tip.hide());
    // A pointer that leaves the canvas in one jump never passes a record's edge on the way
    // out, so the canvas's own edge ends the pointing too: the tooltip and the lighting.
    on(g.host, 'pointerleave', () => {
        g.tip.hide();
        g.host.style.cursor = '';
        clearTimeout(leaving);
        if (!dragging && !g.disposed) light(g, resting(g));
    });
    g.listeners.push(() => clearTimeout(leaving));

    cy.on('tap', 'node', event => {
        const node = event.target;
        if (node.hasClass('eh-handle') || node.hasClass('eh-ghost') || g.drawing) return;
        g.menu.close(false);
        // A placeholder is an affordance, not a record to read: one click opens it.
        if (g.options.open === 'tap' || (node.data('placeholder') && g.options.open !== 'none')) {
            open(g, node, false);
            return;
        }
        if (g.keyed) { g.keyed.removeClass('keyed'); g.keyed = null; }
        select(g, node);
    });
    cy.on('dbltap', 'node', event => {
        if (g.drawing) return;
        // A group that folds is folded or unfolded by a double click; any other record opens.
        if (toggleFold(g, event.target)) return;
        // A placeholder opened at the first click of the two.
        if (g.options.open !== 'none' && !event.target.isParent() && !event.target.data('placeholder')) open(g, event.target, false);
    });
    cy.on('tap', event => {
        if (event.target !== cy) return;
        g.menu.close(false);
        if (g.selected) select(g, null);
    });
    cy.on('cxttap', event => {
        const ele = event.target === cy || !event.target.isNode() ? null : event.target;
        context(g, ele, event.renderedPosition);
    });
    cy.on('taphold', 'node', event => {
        if (event.originalEvent && event.originalEvent.pointerType === 'mouse') return;
        context(g, event.target, event.renderedPosition);
    });

    // A graph inside a page that scrolls must not swallow the scroll: with "focus", the
    // wheel zooms once the reader has pressed on the canvas, until the pointer leaves it.
    if (g.options.wheel === 'focus') {
        on(g.host, 'pointerdown', () => cy.userZoomingEnabled(true));
        on(g.host, 'pointerleave', () => cy.userZoomingEnabled(false));
    }
    // Until the reader has moved the view themselves — dragged it, scrolled or pinched
    // it — the view follows the frame. A click on a record is not moving the view.
    cy.on('dragpan scrollzoom pinchzoom', () => { g.touched = true; });
    // A click on the canvas puts focus on the graph, so the keys carry on from there —
    // without the focus ring, which is for the keyboard. On the way up, not down: the
    // engine blurs whatever is focused when a press starts on its canvas. The engine takes
    // the press for itself, so the browser never learns a pointer chose this focus and
    // rings it as a keyboard's — after a finger's tap on a touch screen too. So the focus
    // is marked as the pointer's, `data-graph-pointer`, and the stylesheet leaves the ring
    // off until a key is pressed or the focus leaves.
    const pointed = yes => {
        if (yes !== el.hasAttribute('data-graph-pointer')) el.toggleAttribute('data-graph-pointer', yes);
    };
    // Pressing from the press to its release, however long it is held: the focus the
    // release gives is the pointer's. Cleared on the window, which hears every release last.
    on(g.host, 'pointerdown', () => { g.pressing = true; });
    on(g.host, 'pointerup', () => {
        if (document.activeElement !== el) el.focus({ preventScroll: true });
        pointed(document.activeElement === el);
    });
    on(window, 'pointerup', () => { g.pressing = false; });
    on(window, 'pointercancel', () => { g.pressing = false; });
    on(el, 'keydown', e => { if (!['Shift', 'Control', 'Alt', 'Meta'].includes(e.key)) pointed(false); });
    on(el, 'focusout', e => { if (!el.contains(e.relatedTarget)) pointed(false); });

    // A frame that changes size — a panel opening beside it, a window resized — keeps the
    // point the reader was looking at in the middle, rather than pinned to the top left.
    let was = null;
    const size = new ResizeObserver(() => {
        if (!cy.container() || g.disposed) return;
        const before = was || { w: cy.width(), h: cy.height() };
        cy.resize();
        was = { w: cy.width(), h: cy.height() };
        if (g.travelling || g.laying) g.refit = true;
        else if (!g.touched) fitView(g, null, false);
        else {
            cy.panBy({ x: (was.w - before.w) / 2, y: (was.h - before.h) / 2 });
            settle(g);
        }
    });
    size.observe(g.host);
    g.observers.push(size);

    // A rem as wide as the page's text: what changes when the root font size does, whatever changed it.
    const unit = document.createElement('span');
    unit.setAttribute('aria-hidden', 'true');
    unit.style.cssText = 'position:absolute;inline-size:1rem;block-size:0;visibility:hidden;pointer-events:none';
    g.el.appendChild(unit);
    const unitWatch = new ResizeObserver(() => rescale(g));
    unitWatch.observe(unit);
    g.observers.push(unitWatch);
    g.listeners.push(() => unit.remove());

    // The canvas is drawn at as many pixels as the frame covers on the screen: the screen's
    // ratio times any CSS zoom above it. Either changes with nothing resized — a window moved
    // to another screen, an app scaling its frame — and both change the frame's size in
    // device pixels, which is what this watches. The engine reads the screen's ratio alone.
    const sharp = new ResizeObserver(() => {
        if (!cy.container() || g.disposed) return;
        const r = cy.renderer();
        const ratio = pixelRatioOf(g.host);
        if (!r || r.forcedPixelRatio === ratio) return;
        r.forcedPixelRatio = ratio;
        cy.resize();
        // An icon is a picture drawn at a resolution: drawn again at the new one.
        if (g.model?.nodes.some(n => n.icon)) {
            g.icons.clear();
            restyle(g, true);
        }
    });
    try { sharp.observe(g.host, { box: 'device-pixel-content-box' }); } catch (e) { sharp.observe(g.host); }
    g.observers.push(sharp);

    // The theme is the library's to change at any moment — variant, colour vision,
    // contrast — and the canvas is the one surface CSS cannot reach.
    let paint = 0;
    const soon = () => { clearTimeout(paint); paint = setTimeout(() => repaint(g), 16); };
    // `now` before the page is printed: the paper is drawn from what is on the canvas then.
    g.listeners.push(window.sednaUi._.onTheme(now => { if (now) { repaint(g); paintNow(g); } else soon(); }));
    g.listeners.push(() => clearTimeout(paint));

    // A run's motion (43-run.js) stops in a tab nobody is looking at and for a reader who
    // asked for less, and starts again when either changes back.
    on(document, 'visibilitychange', () => flow(g));
    const calm = window.matchMedia('(prefers-reduced-motion: reduce)');
    const moved = () => flow(g);
    calm.addEventListener('change', moved);
    g.listeners.push(() => calm.removeEventListener('change', moved));
    g.listeners.push(() => clearTimeout(g.flowing));

    let wasFull = false;
    on(document, 'fullscreenchange', () => {
        const frame = el.closest('[data-graph-frame]') || el;
        const full = document.fullscreenElement === frame;
        // Another element — a video, another graph — entering or leaving full screen is
        // not this graph's business, and must not throw away the view the reader made.
        if (!full && !wasFull) return;
        wasFull = full;
        controlsOf(g).filter(c => c.getAttribute('data-graph-action') === 'fullscreen')
            .forEach(c => c.setAttribute('aria-pressed', full ? 'true' : 'false'));
        setTimeout(() => {
            if (g.disposed) return;
            cy.resize();
            g.touched = false;
            fitView(g, null, false);
        }, 60);
    });

    // The markup is the data: a render that changes the list changes the drawing, and so does
    // one that puts another list in its place or brings the first. A list taken away leaves the
    // drawing as it is — the records may come by call from then on.
    if (!g.given.data && !g.options.src) {
        let queued = 0;
        let lists = [];
        const later = () => {
            clearTimeout(queued);
            queued = setTimeout(() => {
                const data = g.disposed ? null : readMarkup(el);
                if (data) setData(g, data).catch(report);
            }, 40);
        };
        const reread = new MutationObserver(later);
        const follow = () => {
            const now = readList(el);
            if (now.length === lists.length && now.every((list, i) => list === lists[i])) return false;
            lists = now;
            reread.disconnect();
            lists.forEach(list => reread.observe(list, { childList: true, subtree: true, attributes: true, characterData: true }));
            return lists.length > 0;
        };
        follow();
        const found = new MutationObserver(() => { if (follow()) later(); });
        // A list named by id is anywhere in the page.
        found.observe(el.getAttribute('data-graph-data') ? document.documentElement : el, { childList: true, subtree: true });
        g.observers.push(reread, found);
        g.listeners.push(() => clearTimeout(queued));
    }
}

function report(e) {
    console.error('Sedna.UI graph:', e);
}

async function start(g) {
    const el = g.el;
    const host = el.querySelector('[data-graph-canvas]') || el.querySelector('.graph-canvas');
    if (!host) {
        el.setAttribute('data-graph-state', 'error');
        throw new Error('a [data-graph] element needs a <div class="graph-canvas"> inside it to draw into.');
    }
    g.host = host;
    el.setAttribute('data-graph-state', 'loading');
    g.colours = colourReader(el);
    g.icons = iconPainter(el);
    optionsFromControls(g);
    g.startView = viewOf(g.options);
    colouring(g);
    g.focusId = g.options.focus;
    g.depth = g.depth || g.options.depth;
    g.startDepth = g.depth;

    // `data-graph-deferred`: the records arrive by call — graph.set, ISednaGraph.SetDataAsync —
    // and the wait stays up until they do, rather than an empty state flashing first.
    g.awaiting = g.options.deferred && !g.given.data;
    let raw = g.given.data || readMarkup(el);
    if (!raw && g.options.src) {
        try {
            raw = await fetchData(g.options.src);
        } catch (e) {
            g.failed = true;
            warnOnce('src:' + g.options.src, e.message);
        }
    }
    raw = raw || { nodes: [], edges: [] };
    g.model = normalise(raw);
    if (g.model.nodes.some(n => n.icon)) await Promise.race([g.icons.ready(), new Promise(r => setTimeout(r, 1500))]);
    if (g.disposed) return;

    const count = g.model.nodes.length + g.model.edges.length;
    g.options.links = linksOf(g);
    declareEngineStyle();
    g.cy = cytoscape({
        headless: true,
        styleEnabled: true,
        elements: toElements(g),
        style: styleFor(g.colours, g.icons, g.options, g.extraStyle),
        // The same range of the drawing's own zoom at any scale.
        minZoom: MIN_ZOOM * g.options.scale,
        maxZoom: (g.options.nodes === 'box' ? 4 : 8) * g.options.scale,
        boxSelectionEnabled: false,
        selectionType: 'single',
        autoungrabify: !g.options.drag,
        autounselectify: g.options.select === 'none',
        userZoomingEnabled: g.options.wheel === 'always',
        // A large graph: while the view moves, move a picture of it rather than drawing
        // every line again each frame, and leave the edges out entirely past that.
        textureOnViewport: count > 1500,
        hideEdgesOnViewport: count > 5000,
    });
    g.cy.scratch('_sedna', g);
    g.styleKey = styleKeyOf(g.options);

    g.tip = tips(g);
    g.menu = menus(g);
    g.edgeTools = edgeTools(g);
    wire(g);
    g.keys = keyboard(g);
    rememberControls(g);
    applyFilter(g, filterFromControls(g).spec);
    const typed = controlsOf(g).find(c => c.hasAttribute('data-graph-search'));
    if (typed && typed.value) g.query = typed.value;

    await arrange(g, false);
    if (g.disposed) return;
    if (g.query) search(g, g.query, false);
    // The drawing is shown now; what a plugin adds arrives a moment later, rather than
    // holding the whole graph behind its wait while a plugin downloads.
    showDetail(g);
    flow(g);
    changed(g);
    await plugins(g);
    if (g.disposed) return;
    if (!g.awaiting) g.emit('sedna-graph-ready', stats(g));
}

async function plugins(g) {
    const pressed = (action, on) => controlsOf(g).filter(c => c.getAttribute('data-graph-action') === action)
        .forEach(c => c.setAttribute('aria-pressed', on ? 'true' : 'false'));
    const jobs = [];
    if (g.options.collapse || g.model.nodes.some(n => n.fields.collapsed !== undefined)) {
        jobs.push(collapsible(g).then(ec => {
            if (!ec) return;
            const folded = g.cy.nodes(':parent').filter(n => flag(n.data('fields')?.collapsed));
            g.quietFolds = true;
            try {
                if (folded.nonempty()) ec.collapse(folded, { animate: false, fisheye: false });
            } finally {
                g.quietFolds = false;
            }
        }));
    }
    if (g.options.hulls) jobs.push(hulls(g, true).then(() => pressed('hulls', !!g.hullsOn)));
    if (g.options.connect) jobs.push(connect(g, true).then(() => pressed('connect', !!g.drawing)));
    const results = await Promise.allSettled(jobs);
    if (g.disposed) return;
    results.filter(r => r.status === 'rejected').forEach(r => report(r.reason));
    if (jobs.length) changed(g);
}

function dispose(g) {
    if (g.disposed) return;
    g.disposed = true;
    graphs.delete(g.el);
    clearTimeout(g.typing);
    clearTimeout(g.unfolding);
    g.listeners.splice(0).forEach(off => { try { off(); } catch (e) { /* ignore */ } });
    g.observers.splice(0).forEach(o => o.disconnect());
    g.keys?.destroy();
    g.menu?.destroy();
    g.edgeTools?.destroy();
    g.minimap?.destroy();
    g.tip?.hide();
    try { g.eh?.destroy(); } catch (e) { /* ignore */ }
    try { g.bb?.destroy(); } catch (e) { /* ignore */ }
    try { g.veil?.destroy(); } catch (e) { /* ignore */ }
    try { g.cy?.destroy(); } catch (e) { /* ignore */ }
    g.colours?.remove();
    g.icons?.remove();
    g.el.removeAttribute('data-graph-state');
    g.el.removeAttribute('data-graph-colouring');
}

async function invoke(g, method, args) {
    const a = args || [];
    const api = g.api;
    switch (method) {
        case 'set': return api.set(a[0], a[1] || {});
        case 'filter': return api.filter(a[0]);
        case 'search': return api.search(a[0]);
        case 'select': api.select(a[0] || null); return stats(g);
        case 'focus': return api.focus(a[0] || null, a[1]);
        case 'layout': await api.layout(a[0], a[1] || {}); return stats(g);
        case 'fit': api.fit(); return null;
        case 'zoom': api.zoom(Number(a[0]) || 1); return null;
        case 'option': await api.option(a[0], a[1]); return stats(g);
        case 'export': {
            // Bytes, not a data: URL: .NET reads them as a stream, which no message-size
            // limit applies to — a PNG of a few records is already past a circuit's default.
            const blob = await api.export(a[0] === 'png' ? 'png' : 'svg');
            return new Uint8Array(await blob.arrayBuffer());
        }
        case 'download': await api.download(a[0] === 'png' ? 'png' : 'svg', a[1] || null); return null;
        case 'collapse': await api.collapse(a[0] || null); return stats(g);
        case 'expand': await api.expand(a[0] || null); return stats(g);
        case 'connect': await api.connect(a[0] !== false); return null;
        case 'hulls': await api.hulls(a[0] !== false); return null;
        case 'stats': return stats(g);
        case 'reload': return api.reload();
        default:
            warnOnce('invoke:' + method, `"${method}" is not a graph method.`);
            return null;
    }
}

function makeApi(g) {
    return {
        get element() { return g.el; },
        /* The engine itself. Its API is cytoscape's and is not versioned by Sedna.UI:
           reach for it for what this module does not offer, and expect to revisit it
           when the vendored cytoscape.js changes. */
        get cy() { return g.cy; },
        ready: () => g.started.then(() => stats(g)),
        set: (data, opts) => setData(g, data, opts).then(() => stats(g)),
        filter: async spec => {
            g.baseFilter = Object.assign({}, spec || {});
            g.hiddenIds.clear();
            // The focus is its own question: a filter that does not name one keeps it.
            if (spec && 'focus' in spec) g.focusId = spec.focus ? String(spec.focus) : null;
            if (spec && spec.depth) g.depth = Number(spec.depth) || g.depth;
            delete g.baseFilter.focus;
            delete g.baseFilter.depth;
            await refilter(g, true);
            return stats(g);
        },
        search: text => {
            search(g, text, true);
            changed(g);
            return stats(g);
        },
        select: id => {
            const e = id ? g.cy.getElementById(String(id)) : null;
            select(g, e && e.nonempty() ? e : null);
            if (e && e.nonempty() && !e.hasClass('hidden')) centreOn(g, e);
        },
        focus: async (id, depth) => {
            if (depth) g.depth = Math.max(1, Math.min(Number(depth) || 1, 6));
            await focusOn(g, id ? String(id) : null);
            return stats(g);
        },
        layout: async (name, opts) => {
            if (name) {
                if (!knownLayout(name)) return warnOnce('layout:' + name, `"${name}" is not a layout.`);
                g.options.layout = name;
            }
            for (const k of ['direction', 'spacing']) if (opts && opts[k]) g.options[k] = k === 'direction' ? directionOf(opts[k]) : opts[k];
            g.touched = false;
            restyle(g);
            await arrange(g, true);
            changed(g);
        },
        fit: () => fitAll(g),
        zoom: factor => zoomBy(g, factor),
        option: (name, value) => option(g, name, value),
        /* The app's own engine rules, on top of the library's and kept across every
           repaint: [{ selector, style }], a colour written as 'var(--token)'. Replaces
           what an earlier call set. */
        style: rules => {
            g.extraStyle = Array.isArray(rules) ? rules : [];
            restyle(g, true);
        },
        /* Fetches data-graph-src again and shows what changed. */
        reload: async () => {
            if (!g.options.src) return stats(g);
            let data;
            try {
                data = await fetchData(g.options.src);
            } catch (e) {
                g.failed = true;
                console.warn('Sedna.UI graph: ' + e.message);
                changed(g);
                return stats(g);
            }
            const recovering = g.failed;
            g.failed = false;
            await setData(g, data, { relayout: recovering });
            return stats(g);
        },
        export: format => exportImage(g, format === 'png' ? 'png' : 'svg'),
        download: (format, filename) => download(g, format === 'png' ? 'png' : 'svg', filename),
        collapse: id => collapseGroups(g, 'collapse', id ? g.cy.getElementById(String(id)) : null),
        expand: id => collapseGroups(g, 'expand', id ? g.cy.getElementById(String(id)) : null),
        connect: on => connect(g, on !== false),
        hulls: on => hulls(g, on !== false),
        stats: () => stats(g),
        control: (c, type) => control(g, c, type),
        invoke: (method, args) => invoke(g, method, args),
        destroy: () => dispose(g),
    };
}

/* The graph behind an element, made the first time it is asked for. A second call while
   the first is still starting gets the same one. */
function attach(el, given) {
    let g = graphs.get(el);
    if (!g) {
        g = {
            el,
            given: given || {},
            options: null,
            model: { nodes: [], edges: [] },
            step: 1,
            lit: null,
            selected: null,
            keyed: null,
            hiddenIds: new Set(),
            focusId: null,
            depth: 0,
            query: '',
            baseFilter: {},
            filter: {},
            touched: false,
            disposed: false,
            listeners: [],
            observers: [],
        };
        g.options = readOptions(el, g.given.options);
        g.options.textScale = rootScale();
        g.emit = (name, detail, cancelable) =>
            el.dispatchEvent(new CustomEvent(name, { bubbles: true, cancelable: !!cancelable, detail }));
        g.set = (data, opts) => setData(g, data, opts);
        g.api = makeApi(g);
        graphs.set(el, g);
        g.started = start(g).catch(e => {
            el.setAttribute('data-graph-state', 'error');
            report(e);
            throw e;
        });
    }
    return g.started.then(() => g.api);
}

/* Takes down every graph whose element has left the document. */
function sweep() {
    for (const g of [...graphs.values()]) if (!g.el.isConnected) dispose(g);
}

/* ── 99-exports.js ──────────────────────────────────────────────── */
/* ── The module's surface ─────────────────────────────────────────────────────
   Only the front door in Sedna.UI.js imports this module, and it calls these three.
   A script reaches a graph through `sednaUi.graph.get(el)`, which returns the handle
   `attach` resolves — never through an import of this file, whose URL is the package's
   business.
   ─────────────────────────────────────────────────────────────────────────── */
export { attach, sweep, normalise };

