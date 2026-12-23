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
