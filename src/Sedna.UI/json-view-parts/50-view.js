/* ── A JSON viewer ────────────────────────────────────────────────────────────
   `attach` starts one on the app's `[data-json-view]`: it reads the text of the `<pre>`
   inside and draws it as a `.tree`, with every branch but the first levels closed. The
   tree's keyboard, its caret and its tab stop are the library's own (js-parts/22-tree.js):
   a branch is `data-tree-lazy` until it is first opened, and its rows are drawn then.

   `data-json-view-open` is how many levels start open: 1 unless said, `all` for every one.
   A button with `data-json-view-action="open"` or `"close"` in the same `.code-block` or
   `[data-json-view-frame]` opens or closes all of it. Either opens at most `MOST` rows, from
   the top down, and leaves the rest closed.

   The `<pre>` is watched, so a render that changes it draws again with the branches the
   reader opened still open. `data-json-view-state` is `ready`; `empty` for no text; or
   `invalid` for a text that is not JSON, which stays as it was written.
   ─────────────────────────────────────────────────────────────────────────── */
const MOST = 2000;
const views = new Set();

function part(tag, name, content, into) {
    const el = document.createElement(tag);
    if (name) el.className = name;
    if (content) el.textContent = content;
    if (into) into.append(el);
    return el;
}

function sourceOf(el) {
    for (const child of el.children) if (child.localName === 'pre') return child;
    return null;
}

/* One row. `at` is its path from the top, as a JSON Pointer; an item is named by it in the tree's events. */
function rowFor(v, entry, at, parent) {
    const item = part('li'), row = part('span', 'tree-row', '', item);
    item.setAttribute('role', 'treeitem');
    item.setAttribute('tabindex', '-1');
    item.setAttribute('data-value', at);
    part('span', 'tree-toggle', '', row);
    const { node, range } = entry;
    if (range) part('span', 'tree-label json-view-range', range.join(' – '), row);
    else if (entry.key !== undefined) {
        const label = part('span', 'tree-label json-view-key', entry.key, row);
        if (parent === 'array') label.setAttribute('data-json-view-type', 'index');
    }
    const under = range ? entry.list : node.items ? ranged(node.items) : null;
    if (node) {
        const count = node.items ? node.items.length : 0;
        const value = part('span', 'json-view-value', node.items ? (node.type === 'array' ? `[${count}]` : `{${count}}`) : node.text, row);
        value.setAttribute('data-json-view-type', node.type);
    }
    if (under && under.length) {
        item.setAttribute('aria-expanded', 'false');
        item.setAttribute('data-tree-lazy', '');
        v.under.set(item, { list: under, at, type: range ? parent : node.type });
    }
    return item;
}

function rowsFor(v, { list, at, type }) {
    return list.map(entry => {
        const step = entry.range ? entry.range[0] + '-' + entry.range[1] : String(entry.key).replace(/~/g, '~0').replace(/\//g, '~1');
        // A range is no level of the data, so it is told apart from a key.
        return rowFor(v, entry, at + (entry.range ? '#' : '/') + step, type);
    });
}

/* Draws the rows of a branch the first time it opens. */
function fill(v, item) {
    const under = v.under.get(item);
    if (!under || !item.hasAttribute('data-tree-lazy')) return;
    const group = part('ul');
    group.setAttribute('role', 'group');
    group.append(...rowsFor(v, under));
    item.append(group);
    item.removeAttribute('data-tree-lazy');
}

/* Opens branches from the top down: those `wanted` says, until there are enough rows. */
function openWhere(v, wanted) {
    let rows = v.tree.childElementCount;
    let level = Array.from(v.tree.children);
    for (let depth = 1; level.length; depth++) {
        const next = [];
        for (const item of level) {
            const under = v.under.get(item);
            if (!under || !wanted(item, depth)) continue;
            if (item.hasAttribute('data-tree-lazy')) {
                if (rows + under.list.length > MOST) continue;
                fill(v, item);
                rows += under.list.length;
            }
            item.setAttribute('aria-expanded', 'true');
            next.push(...item.lastElementChild.children);
        }
        level = next;
    }
}

function levelsOf(el) {
    const open = el.getAttribute('data-json-view-open');
    if (open === 'all') return Infinity;
    const n = parseInt(open, 10);
    return n >= 0 ? n : 1;
}

function render(v) {
    const { el, tree } = v, source = sourceOf(el), text = source ? source.textContent.trim() : '';
    if (text === v.text) return;
    const before = v.text === null ? null : new Map(Array.from(tree.querySelectorAll('[aria-expanded]'), i => [i.getAttribute('data-value'), i.getAttribute('aria-expanded') === 'true']));
    const held = tree.contains(document.activeElement) ? document.activeElement.getAttribute('data-value') : null;
    v.text = text;
    v.under = new WeakMap();
    const top = text ? read(text) : null;
    tree.replaceChildren(...(!top ? [] : top.items && top.items.length ? rowsFor(v, { list: ranged(top.items), at: '', type: top.type }) : [rowFor(v, { node: top }, '', '')]));
    // The top's own members are the first level, open as they are drawn.
    const levels = levelsOf(el);
    openWhere(v, (item, depth) => (before && before.has(item.getAttribute('data-value')) ? before.get(item.getAttribute('data-value')) : depth < levels));
    el.setAttribute('data-json-view-state', top ? 'ready' : text ? 'invalid' : 'empty');
    if (held === null || !top) return;
    const again = Array.from(tree.querySelectorAll('[role="treeitem"]')).find(i => i.getAttribute('data-value') === held);
    if (again) again.focus({ preventScroll: true });
}

function closeAll(v) {
    const held = document.activeElement;
    for (const item of v.tree.querySelectorAll('[aria-expanded="true"]')) item.setAttribute('aria-expanded', 'false');
    // The keyboard is not left in a branch that has closed.
    if (v.tree.contains(held)) {
        let top = held;
        while (top.parentElement !== v.tree) top = top.parentElement;
        top.focus({ preventScroll: true });
    }
}

document.addEventListener('click', e => {
    const button = e.target instanceof Element ? e.target.closest('[data-json-view-action]') : null;
    if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return;
    const frame = button.closest('[data-json-view-frame], .code-block');
    const el = frame && frame.querySelector('[data-json-view]'), v = el && el.__sednaJsonView;
    if (!v) return;
    if (button.getAttribute('data-json-view-action') === 'open') openWhere(v, () => true);
    else closeAll(v);
});

/* Starts the viewer on an element the app wrote. */
function attach(el) {
    if (el.__sednaJsonView) return el.__sednaJsonView.handle;
    const tree = part('ul', 'tree json-view-tree');
    tree.setAttribute('role', 'tree');
    tree.setAttribute('aria-label', el.getAttribute('data-json-view-label') || 'JSON');
    const v = { el, tree, text: null, under: new WeakMap(), handle: { element: el } };
    tree.addEventListener('sedna-tree-expand', e => fill(v, e.target));
    el.append(tree);
    el.__sednaJsonView = v;
    views.add(v);
    render(v);
    v.watch = new MutationObserver(records => {
        for (const r of records) if (r.attributeName) tree.setAttribute('aria-label', el.getAttribute('data-json-view-label') || 'JSON');
        if (records.some(r => !tree.contains(r.target))) render(v);
    });
    v.watch.observe(el, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['data-json-view-label'] });
    return v.handle;
}

/* Disposes every viewer whose element is no longer in the document. */
function sweep() {
    for (const v of views) {
        if (v.el.isConnected) continue;
        views.delete(v);
        v.watch.disconnect();
        v.tree.remove();
        v.el.removeAttribute('data-json-view-state');
        delete v.el.__sednaJsonView;
    }
}
