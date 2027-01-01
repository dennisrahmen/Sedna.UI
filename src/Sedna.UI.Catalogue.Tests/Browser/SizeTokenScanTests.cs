using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Every page at a much rounder set of corners and with taller controls than the default: what sits in a rounded box
/// follows its corner, and no box is lower than what it holds.
/// </summary>
/// <remarks>
/// <para>
/// A part near a corner of the box around it either leaves the curve, when its own corner is too square, or has a corner that
/// stays as it is at the default and no longer runs beside the box's. Both are invisible at the default radii, where a fixed
/// 3px and the worked-out value are a pixel apart. The distance is measured from the centre of the box's corner, so the check
/// needs no list of components. Dialogs, popovers, menus and combo lists are opened in place first.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class SizeTokenScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Round = "--radius-control:12px; --radius-surface:18px; --radius-panel:24px; --radius-small:6px; --nav-radius:12px";
    private const string Tall = "--control-height-sm:2.5rem; --control-height:3.25rem; --control-height-lg:4rem; --row-height:3rem";

    /// <summary>What keeps a corner of its own beside a rounded box, and why.</summary>
    private static readonly string[] OwnCorner =
    [
        ".chat-composer .btn",   // a button keeps --radius-control wherever it stands
        ".file-tile-open",       // the tile draws its hover and its ring
        ".form-combo-list",      // transparent; its rows carry the corner
        ".graph-swatch",         // a shape that means something
        ".editor-mention",       // floats at the caret; it is only in the editor's corner when a test opens it there
    ];

    private const string Open = """
        () => {
          const still = new CSSStyleSheet();
          still.replaceSync('*, ::before, ::after { transition: none !important; animation: none !important; }');
          document.adoptedStyleSheets = [...document.adoptedStyleSheets, still];
          const flow = 'position:static;margin:0;inset:auto;opacity:1;transform:none;translate:none;scale:none;visibility:visible';
          const put = (el, more) => { for (const d of (flow + ';' + more).split(';')) { const [k, v] = d.split(':'); if (k) el.style.setProperty(k, v); } };
          document.querySelectorAll('main dialog').forEach(d => { d.setAttribute('open', ''); put(d, ''); });
          document.querySelectorAll('main [popover]').forEach(d => { d.removeAttribute('popover'); put(d, 'display:block'); });
          document.querySelectorAll('main :is(.form-combo-panel, .menu)').forEach(d => put(d, 'display:block'));
          document.querySelectorAll('main details').forEach(d => { d.open = true; });
        }
        """;

    private const string Name = """
        const name = e => { const c = [...e.classList].join('.'); return e.tagName.toLowerCase() + (c ? '.' + c : ''); };
        const where = e => { const x = e.parentElement?.closest('[id]'); return name(e) + (x ? ' in #' + x.id : ''); };
        const shown = e => { const r = e.getBoundingClientRect(); return r.width > 1 && r.height > 1 && !e.closest('[inert]') && getComputedStyle(e).visibility !== 'hidden'; };
        const ink = c => sednaColour.rgba(c)[3] > 0;
        const line = (s, side) => parseFloat(s['border' + side + 'Width']) > 0 && ink(s['border' + side + 'Color']);
        const fill = s => ink(s.backgroundColor) || s.backgroundImage !== 'none';
        const painted = s => fill(s) || ['Top', 'Right', 'Bottom', 'Left'].some(n => line(s, n));
        const all = [...document.querySelectorAll('body *')].filter(e => !(e instanceof SVGElement) && shown(e));
        """;

    private const string Corners = "own => {" + Name + """
          const radius = (s, r, c) => { const v = s['border' + c + 'Radius'].split(' ')[0], n = parseFloat(v) || 0;
            return Math.min(v.endsWith('%') ? n / 100 * Math.min(r.width, r.height) : n, r.width / 2, r.height / 2); };
          const out = new Set();
          for (const e of all) {
            const s = getComputedStyle(e);
            // What only paints when it is pointed at counts as painted.
            const acts = e.matches('button, a, summary, [role="option"], [role="menuitem"]');
            if (!(painted(s) || acts) || /fixed|absolute/.test(s.position) || e.matches(own)) continue;
            const r = e.getBoundingClientRect();
            for (let a = e.parentElement, n = 0; a && a !== document.body && n < 6; a = a.parentElement, n++) {
              const t = getComputedStyle(a);
              if (t.overflowX !== 'visible' || t.overflowY !== 'visible') break;
              if (!painted(t)) continue;
              const q = a.getBoundingClientRect();
              for (const c of ['TopLeft', 'TopRight', 'BottomLeft', 'BottomRight']) {
                const left = c.endsWith('Left'), top = c.startsWith('Top'), R = radius(t, q, c), k = radius(s, r, c);
                const dx = left ? r.left - q.left : q.right - r.right, dy = top ? r.top - q.top : q.bottom - r.bottom;
                if (R < 2 || dx < -.5 || dy < -.5) continue;
                if (!(acts || fill(s) || line(s, top ? 'Top' : 'Bottom') || line(s, left ? 'Left' : 'Right'))) continue;
                const far = Math.hypot(Math.max(0, R - dx - k), Math.max(0, R - dy - k)) + k;
                const leaves = dx + k < R || dy + k < R ? far > R + .8 : false;
                const flat = Math.max(dx, dy) <= 12 && k < R - Math.max(dx, dy) - 2;
                if (leaves || flat) out.add(`${where(e)}: ${k.toFixed(1)}px, ${dx.toFixed(1)} and ${dy.toFixed(1)}px inside ${name(a)}'s ${R.toFixed(1)}px corner`);
              }
              break;
            }
          }
          return [...out];
        }
        """;

    /// <summary>Each element the keyboard reaches, focused in turn, where its ring meets a box that cuts to its corners.</summary>
    private const string Rings = "() => {" + Name + """
          const out = new Set(), sides = ['TopLeft', 'TopRight', 'BottomLeft', 'BottomRight'];
          for (const e of document.querySelectorAll('main :is(a[href], button, input, select, textarea, summary, [tabindex="0"]), .sidebar a[href]')) {
            if (!shown(e) || e.matches(':disabled, .cal-event, .cal-resize')) continue; // a calendar entry keeps its small corner
            e.focus({ preventScroll: true });
            if (document.activeElement !== e || !e.matches(':focus-visible')) continue;
            const s = getComputedStyle(e);
            if (s.outlineStyle !== 'solid' || !ink(s.outlineColor) || s.opacity === '0') continue;
            const o = parseFloat(s.outlineOffset) + parseFloat(s.outlineWidth), r = e.getBoundingClientRect();
            let a = e.parentElement;
            while (a && a !== document.body && getComputedStyle(a).overflowX === 'visible') a = a.parentElement;
            if (!a || a === document.body || a.matches('.ex-demo')) continue; // the page's own frame round an example
            const t = getComputedStyle(a), q = a.getBoundingClientRect();
            for (const c of sides) {
              const left = c.endsWith('Left'), top = c.startsWith('Top');
              const R = Math.min(parseFloat(t['border' + c + 'Radius']) || 0, q.width / 2, q.height / 2);
              const own = Math.min(parseFloat(s['border' + c + 'Radius']) || 0, r.width / 2, r.height / 2), k = own > 0 ? Math.max(0, own + o) : 0;
              const dx = (left ? r.left - q.left : q.right - r.right) - o, dy = (top ? r.top - q.top : q.bottom - r.bottom) - o;
              if (R < 2 || dx < -.5 || dy < -.5 || (dx + k >= R && dy + k >= R)) continue;
              if (Math.hypot(Math.max(0, R - dx - k), Math.max(0, R - dy - k)) + k > R + .8) out.add(`${where(e)}: ${c} in ${name(a)}, ${own}px at ${dx.toFixed(1)} and ${dy.toFixed(1)}px in a ${R.toFixed(1)}px corner`);
            }
          }
          return [...out];
        }
        """;

    private const string Low = "() => {" + Name + """
          return all.filter(e => { const s = getComputedStyle(e); return !e.matches('.output-line:has(> .output-actions)') && s.overflowY === 'visible' && s.display !== 'inline' && e.clientHeight > 0 && painted(s) && e.scrollHeight > e.clientHeight + 3; }).map(where);
        }
        """;

    [BrowserTheory]
    [MemberData(nameof(Pages))]
    public async Task Corners_and_heights_follow_their_tokens(string route)
    {
        if (route.Length == 0) return;
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            await Js.Run(page, Open);
            var before = await page.EvaluateAsync<string[]>(Low);

            await Js.Run(page, Set, Round);
            var corners = await page.EvaluateAsync<string[]>(Corners, string.Join(", ", OwnCorner));
            Assert.True(corners.Length == 0, $"{route}, with larger radius tokens:{Environment.NewLine}{string.Join(Environment.NewLine, corners)}");

            await page.Keyboard.PressAsync(Keys.Tab);
            var rings = await page.EvaluateAsync<string[]>(Rings);
            Assert.True(rings.Length == 0, $"{route}, with larger radius tokens, cuts a focus ring at a corner:{Environment.NewLine}{string.Join(Environment.NewLine, rings)}");

            await Js.Run(page, Set, Tall);
            var low = (await page.EvaluateAsync<string[]>(Low)).Except(before).ToList();
            Assert.True(low.Count == 0, $"{route}, with taller controls, is lower than what it holds:{Environment.NewLine}{string.Join(Environment.NewLine, low)}");
        }
        finally { await context.CloseAsync(); }
    }

    private const string Set = """
        css => { for (const d of css.split(';')) { const [k, v] = d.split(':'); document.documentElement.style.setProperty(k.trim(), v); } }
        """;
}
