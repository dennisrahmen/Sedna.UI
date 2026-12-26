/* ── Reading JSON as it was written ───────────────────────────────────────────
   The browser says whether the text is JSON; what is shown is read from the text itself.
   Parsed values are not what was written: a long number is rounded, keys that are numbers
   move to the front, and the first of two equal keys is gone.

   A node is { type, text } for a value, or { type, items: [[key, node], …] } for an object
   or an array. A string and a key are the text between the quotes, escapes included.
   ─────────────────────────────────────────────────────────────────────────── */
const TOKENS = /"(?:[^"\\]|\\.)*"|[{}[\]]|[^\s{}[\]",:]+/g;

/* The text's top node, or null for what is not JSON. */
function read(text) {
    try { JSON.parse(text); } catch (e) { return null; }
    const top = { type: 'array', items: [] }, open = [top];
    let key = null;
    for (const [token] of text.matchAll(TOKENS)) {
        const into = open[open.length - 1];
        if (token === '}' || token === ']') { open.pop(); continue; }
        // In an object every other string is a key.
        if (into.type === 'object' && key === null) { key = token.slice(1, -1); continue; }
        const node = token === '{' ? { type: 'object', items: [] }
            : token === '[' ? { type: 'array', items: [] }
            : token[0] === '"' ? { type: 'string', text: token }
            : { type: token === 'null' ? 'null' : token === 'true' || token === 'false' ? 'boolean' : 'number', text: token };
        into.items.push([into.type === 'object' ? key : String(into.items.length), node]);
        key = null;
        if (node.items) open.push(node);
    }
    return top.items[0][1];
}

/* A long list in hundreds, so that opening it does not put thousands of rows on the page at once.
   A range is a node of its own, whose items keep the keys they have. */
const RANGE = 100;

function ranged(items) {
    let list = items.map(([key, node]) => ({ key, node }));
    for (let size = RANGE; list.length > RANGE * 2; size *= RANGE) {
        const next = [];
        for (let i = 0; i < list.length; i += RANGE) {
            next.push({ range: [i * size / RANGE, Math.min(items.length, i * size / RANGE + size) - 1], list: list.slice(i, i + RANGE) });
        }
        list = next;
    }
    return list;
}
