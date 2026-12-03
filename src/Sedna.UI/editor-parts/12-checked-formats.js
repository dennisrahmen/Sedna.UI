/* ── Formats whose value is a name ────────────────────────────────────────────
   Quill writes some format values into the HTML as it finds them. Each of those is held
   here to the shape a value of its own can take, so a stored or pasted document cannot
   carry anything else into the value the textarea posts:

     code block   the language, `data-language` on the `<pre>`: letters, digits and
                  `+ # . _ -`, up to 32, else `plain`. Both ends are held: the block, which
                  every way a language arrives passes through (a loaded value, a paste, a
                  format call), and the container that writes the `<pre>`, which escapes
                  the text and names the language itself.
     table cell   the row it belongs to, `data-row`: Quill's own `row-` and a few letters
                  or digits, or the number of the row a pasted table gives it; a fresh
                  id otherwise.

   An image's and a video's sizes are held in 50-media.js, beside the formats they belong to.
   ─────────────────────────────────────────────────────────────────────────── */

const LANGUAGE = /^[A-Za-z0-9][A-Za-z0-9+#._-]{0,31}$/;
const languageOf = value => (typeof value === 'string' && LANGUAGE.test(value) ? value : 'plain');
const escapeCode = text => String(text).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;').replace(/'/g, '&#39;');

(() => {
    const Container = Quill.import('formats/code-block-container');
    const Block = Quill.import('formats/code-block');

    class SednaCodeBlock extends Block {
        static create(value) { return super.create(typeof value === 'string' ? languageOf(value) : value); }
        static formats(node) { return languageOf(node.getAttribute('data-language')); }
        format(name, value) {
            super.format(name, name === this.statics.blotName && typeof value === 'string' ? languageOf(value) : value);
        }
    }

    class SednaCodeBlockContainer extends Container {
        html(index, length) {
            const [child] = this.children.find(index);
            return `<pre data-language="${child ? languageOf(child.domNode.getAttribute('data-language')) : 'plain'}">\n`
                + `${escapeCode(this.code(index, length))}\n</pre>`;
        }
    }

    SednaCodeBlock.requiredContainer = SednaCodeBlockContainer;
    SednaCodeBlockContainer.allowedChildren = [SednaCodeBlock];
    Quill.register({
        'formats/code-block': SednaCodeBlock,
        'formats/code-block-container': SednaCodeBlockContainer,
    }, true);
})();

const ROW = /^(?:row-[A-Za-z0-9]{1,16}|[0-9]{1,6})$/;
const rowId = () => 'row-' + Math.random().toString(36).slice(2, 6);
const rowOf = value => ((typeof value === 'string' || typeof value === 'number') && ROW.test(String(value)) ? String(value) : null);

(() => {
    const Cell = Quill.import('formats/table');
    if (!Cell) return;

    class SednaTableCell extends Cell {
        static create(value) { return super.create(rowOf(value) ?? undefined); }
        static formats(node) { return rowOf(node.getAttribute('data-row')) ?? undefined; }
        format(name, value) {
            super.format(name, name === this.statics.blotName && value ? (rowOf(value) ?? rowId()) : value);
        }
    }

    Quill.register({ 'formats/table': SednaTableCell }, true);
})();
