using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Whatever sticks to an edge in an example, the keyboard never rests under it, and every part that
/// pins is opaque.
/// </summary>
/// <remarks>
/// <para>
/// On every page that shows a sticky part, Tab goes forward through the page and Shift+Tab back, at
/// three heights and on a phone, and each focused element must be visible: at least one point of it is
/// painted by it or by something inside it, not by a part that sticks or is fixed.
/// </para>
/// <para>
/// A cell pinned to an edge of its row is a column held in view, which the inline axis settles, and is not counted.
/// A part that pins is opaque: rows scroll under it, and a second pinned row at the same place shows
/// through the first. Each sticky element, and the cells of a sticky head or foot, has a background
/// colour with no transparency, except the few that are drawn over nothing on purpose. A part that is held
/// sideways only and is as wide as what scrolls has nothing beside it to slide under it.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class StickyReachScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Sticky = ".toolbar--sticky, .table--sticky, .form-actions--sticky, .form-actions--save-bar, .page-head--collapse, .sticky-group-head, .topbar--sticky, .layout--flow, .cal-agenda-head, .chat-day";

    private const string Visible = """
        () => {
          const el = document.activeElement;
          if (!el || el === document.body) return '';
          const r = el.getBoundingClientRect();
          if (r.width === 0 || r.height === 0 || !el.checkVisibility({ checkVisibilityCSS: true })) return '';
          const top = Math.max(0, r.top), bottom = Math.min(innerHeight, r.bottom);
          if (bottom - top < 1) return '';
          const over = e => { for (let p = e; p && p !== document.documentElement; p = p.parentElement) { const s = getComputedStyle(p).position; if (s === 'sticky' || s === 'fixed') return p; } return null; };
          const left = Math.max(0, r.left), right = Math.min(innerWidth, r.right);
          if (right - left < 1) return '';
          // Partly covered counts, so a reach that is too short is found; an element taller than half the room cannot clear both edges.
          if (r.height > innerHeight / 2) return '';
          const x = Math.min(Math.max(r.left, 0) + Math.min(r.width / 2, 8), innerWidth - 1);
          let coveredBy = null;
          // Two pixels in from each edge: a part that overlaps by a sub-pixel of a fractional layout is not a cover.
          for (const y of [top + 2, (top + bottom) / 2, bottom - 2]) {
            const hit = document.elementFromPoint(x, y);
            if (!hit || el === hit || el.contains(hit) || hit.contains(el)) continue;
            const cover = over(hit);
            if (cover && !cover.contains(el) && !cover.matches('th, td')) { coveredBy = cover; break; }
          }
          if (!coveredBy) return '';
          const name = e => e.tagName.toLowerCase() + ([...e.classList].filter(c => !/^(ri-|sedna-|ex-|cat-)/.test(c)).map(c => '.' + c).join(''));
          return name(el) + (el.id ? '#' + el.id : '') + ' is under ' + name(coveredBy);
        }
        """;

    private const string Opaque = """
        () => {
          const allowed = '.sedna-split-aside, .code-block-lip, .page-toc, [data-sedna-toasts]';
          const alpha = c => sednaColour.rgba(c)[3];
          const out = [];
          const name = e => e.tagName.toLowerCase() + ([...e.classList].filter(c => !/^(ri-|sedna-|ex-|cat-)/.test(c)).map(c => '.' + c).join(''));
          for (const e of document.querySelectorAll('.cat-main *')) {
            const c = getComputedStyle(e);
            if (c.position !== 'sticky' || e.matches(allowed) || !e.checkVisibility()) continue;
            if (c.top === 'auto' && c.bottom === 'auto' && e.parentElement.clientWidth <= e.offsetWidth + 1) continue;
            const cells = ['THEAD', 'TFOOT', 'TR'].includes(e.tagName) ? [...e.querySelectorAll('th, td')] : [e];
            for (const cell of cells) {
              if (!cell.checkVisibility()) continue;
              if (alpha(getComputedStyle(cell).backgroundColor) < 1) { out.push(name(cell) + ' in ' + name(e) + ' is not opaque'); break; }
            }
          }
          return [...new Set(out)];
        }
        """;

    [BrowserTheory]
    [MemberData(nameof(Pages))]
    public async Task Sticky_parts_never_cover_the_focused_element_and_are_opaque(string route)
    {
        if (route.Length == 0) return;
        var problems = new List<string>();
        foreach (var (width, height) in new[] { (1280, 420), (1280, 700), (1280, 1000), (390, 700) })
        {
            var context = await app.Browser!.NewContextAsync(new()
            {
                ViewportSize = new() { Width = width, Height = height },
                ReducedMotion = ReducedMotion.Reduce,
            });
            try
            {
                var page = await context.NewPageAsync();
                await app.GotoInteractiveAsync(page, route);
                await Js.Settle(page);
                if (!await page.EvaluateAsync<bool>($"() => !!document.querySelector('.cat-main').querySelector('{Sticky}')")) return;
                if (width == 1280 && height == 700)
                    problems.AddRange((await page.EvaluateAsync<string[]>(Opaque)).Select(p => $"{p}"));
                await page.EvaluateAsync<string>("() => { window.scrollTo(0, 0); document.querySelector('.cat-main').scrollIntoView(); return ''; }");
                await page.Keyboard.PressAsync("Shift");
                for (var i = 0; i < 90; i++)
                {
                    await page.Keyboard.PressAsync(Keys.Tab);
                    await Js.Frames(page, 2);
                    var c = await page.EvaluateAsync<string>(Visible);
                    if (c.Length > 0) problems.Add($"{width}x{height} Tab {i}: {c}");
                }
                for (var i = 0; i < 90; i++)
                {
                    await page.Keyboard.PressAsync(Keys.ShiftTab);
                    await Js.Frames(page, 2);
                    var c = await page.EvaluateAsync<string>(Visible);
                    if (c.Length > 0) problems.Add($"{width}x{height} Shift+Tab {i}: {c}");
                }
            }
            finally { await context.CloseAsync(); }
        }
        Assert.True(problems.Count == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, problems.Distinct())}");
    }
}
