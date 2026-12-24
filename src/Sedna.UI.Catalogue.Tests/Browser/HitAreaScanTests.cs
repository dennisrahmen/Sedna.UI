using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// On a touch screen every control on every page has a target of at least 24 by 24 pixels, what
/// <c>69-touch.css</c> grows round it included (WCAG 2.5.8).
/// </summary>
/// <remarks>
/// A link and a word with a popover are found by their words: they pass as well with 24 pixels of free room round
/// their centre, and in a line of text. A calendar block passes, whose height is the time it takes.
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class HitAreaScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Scan = """
        () => {
          const controls = 'a[href], button, input:not([type="hidden"]), select, textarea, summary, [role="button"], [role="checkbox"], [role="switch"], [role="slider"], [role="tab"], [role="menuitem"], [role="option"]';
          const px = v => parseFloat(v) || 0;
          const join = (a, b) => ({ l: Math.min(a.l, b.l), t: Math.min(a.t, b.t), r: Math.max(a.r, b.r), b: Math.max(a.b, b.b) });
          // The box, and what a pseudo-element placed on it adds.
          const area = el => {
            const r = el.getBoundingClientRect(), own = getComputedStyle(el);
            let box = { l: r.left, t: r.top, r: r.right, b: r.bottom };
            for (const part of ['::before', '::after']) {
              const s = getComputedStyle(el, part);
              if (s.content === 'none' || s.position !== 'absolute' || s.pointerEvents === 'none' || own.position === 'static') continue;
              const l = r.left + px(own.borderLeftWidth) + px(s.left), t = r.top + px(own.borderTopWidth) + px(s.top);
              if (px(s.width) && px(s.height)) box = join(box, { l, t, r: l + px(s.width), b: t + px(s.height) });
            }
            return box;
          };
          const reached = el => {
            if (!el.getClientRects().length || el.offsetWidth <= 1 || el.matches(':disabled') || el.closest('[inert], [aria-hidden="true"], .visually-hidden')) return false;
            if (el.tabIndex < 0 && !el.matches('[role="option"], [role="menuitem"]')) return false;
            const s = getComputedStyle(el);
            return s.visibility !== 'hidden' && s.pointerEvents !== 'none';
          };
          const all = [...document.querySelectorAll(controls)].filter(reached).map(el => {
            let box = area(el);
            for (const label of el.labels ?? []) if (label.contains(el)) box = join(box, area(label));
            return { el, box };
          });
          const out = new Set();
          for (const { el, box } of all) {
            const w = box.r - box.l, h = box.b - box.t;
            if (w >= 23.5 && h >= 23.5 || el.matches('.cal-block')) continue;
            if (el.matches('a, span')) {
              if (getComputedStyle(el).display === 'inline') continue;
              const x = (box.l + box.r) / 2, y = (box.t + box.b) / 2;
              if (!all.some(o => o.el !== el && !o.el.contains(el) && !el.contains(o.el)
                  && o.box.l < x + 12 && o.box.r > x - 12 && o.box.t < y + 12 && o.box.b > y - 12)) continue;
            }
            const name = e => e.tagName.toLowerCase() + [...e.classList].map(c => '.' + c).join('');
            out.add(`${name(el)} in ${name(el.parentElement)}: ${w.toFixed(0)} by ${h.toFixed(0)}`);
          }
          return [...out];
        }
        """;

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Every_control_is_a_target_for_a_finger(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var context = await app.Browser!.NewContextAsync(new()
        {
            ViewportSize = new() { Width = 820, Height = 1100 }, HasTouch = true, IsMobile = true,
        });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            Assert.True(await page.EvaluateAsync<bool>("() => matchMedia('(pointer: coarse)').matches"), "The context has no coarse pointer.");
            await Js.Settle(page);
            var small = await page.EvaluateAsync<string[]>(Scan);
            Assert.True(small.Length == 0,
                $"{route}: these are under 24 by 24 pixels on a touch screen. Add each to 69-touch.css:{Environment.NewLine}{string.Join(Environment.NewLine, small)}");
        }
        finally { await context.CloseAsync(); }
    }
}
