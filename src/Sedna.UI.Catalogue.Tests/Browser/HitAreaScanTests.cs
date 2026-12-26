using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// On a touch screen every control on every page has a target of at least 24 by 24 pixels, what
/// <c>69-touch.css</c> grows round it included (WCAG 2.5.8), and what grows takes nothing from the control beside it.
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
        large => {
          const controls = 'a[href], button, input:not([type="hidden"]), select, textarea, summary, [role="button"], [role="checkbox"], [role="switch"], [role="slider"], [role="tab"], [role="menuitem"], [role="option"]';
          // In a line of text, or as tall as a lane of its calendar or chart.
          const keeps = 'a:not([class]), .citation, .chat-mention, .badge-ai, .cal-event, .cal-mark, .cal-more, .gantt-bar';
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
            // A press anywhere in a combo field's box goes to its input.
            const field = el.matches('.form-combo-input') && el.closest('.form-combo-box');
            if (field) box = join(box, area(field));
            for (const label of el.labels ?? []) if (label.contains(el)) box = join(box, area(label));
            const r = el.getBoundingClientRect();
            return { el, box, drawn: { l: r.left, t: r.top, r: r.right, b: r.bottom } };
          });
          const out = new Set();
          const name = e => e.tagName.toLowerCase() + [...e.classList].map(c => '.' + c).join('');
          // What grows round a control must not cover the next one as it is drawn, or a press on that one goes astray.
          const covers = (a, b) => Math.min(a.r, b.r) - Math.max(a.l, b.l) > 1.5 && Math.min(a.b, b.b) - Math.max(a.t, b.t) > 1.5;
          const seen = all.filter(o => o.el.checkVisibility());
          for (const a of seen) for (const b of seen) {
            if (a === b || a.el.contains(b.el) || b.el.contains(a.el) || a.el.closest('label')?.contains(b.el)) continue;
            if (!covers(a.box, b.drawn) || covers(a.drawn, b.drawn)) continue;
            // A control placed inside a field takes its own corner of it.
            if (b.el.matches('input, textarea') && b.el.parentElement.contains(a.el)) continue;
            // Only where a press really lands on the neighbour, in the middle of what both take: scrolled into view,
            // since a list that scrolls clips its links, and measured where the two stand now.
            b.el.scrollIntoView({ block: 'center', behavior: 'instant' });
            const at = (o, box) => {
              const r = o.el.getBoundingClientRect(), dx = r.left - o.drawn.l, dy = r.top - o.drawn.t;
              return { l: box.l + dx, t: box.t + dy, r: box.r + dx, b: box.b + dy };
            };
            const grown = at(a, a.box), other = at(b, b.drawn);
            if (!covers(grown, other) || covers(at(a, a.drawn), other)) continue;
            const x = (Math.max(grown.l, other.l) + Math.min(grown.r, other.r)) / 2, y = (Math.max(grown.t, other.t) + Math.min(grown.b, other.b)) / 2;
            const top = document.elementFromPoint(x, y);
            if (top && (a.el.contains(top) || [...a.el.labels ?? []].some(l => l.contains(top)))) {
              out.add(`${name(a.el)} covers ${name(b.el)} in ${name(b.el.parentElement)}: ${(Math.min(grown.b, other.b) - Math.max(grown.t, other.t)).toFixed(0)} high, "${b.el.closest('label, li, div')?.textContent.trim().slice(0, 40)}"`);
            }
          }
          for (const { el, box } of all) {
            const w = box.r - box.l, h = box.b - box.t;
            // Large targets are 44px high, a one-pixel border of the group or the bar they stand in counted;
            // the width is the 24px every target has.
            const least = large && !el.matches(keeps) ? 41.5 : 23.5;
            if (w >= 23.5 && h >= least || el.matches('.cal-block')) continue;
            if (el.matches('a, span')) {
              if (getComputedStyle(el).display === 'inline') continue;
              const x = (box.l + box.r) / 2, y = (box.t + box.b) / 2;
              if (!all.some(o => o.el !== el && !o.el.contains(el) && !el.contains(o.el)
                  && o.box.l < x + 12 && o.box.r > x - 12 && o.box.t < y + 12 && o.box.b > y - 12)) continue;
            }
            out.add(`${name(el)} in ${name(el.parentElement)}: ${w.toFixed(0)} by ${h.toFixed(0)}`);
          }
          return [...out];
        }
        """;

    [BrowserTheory]
    [MemberData(nameof(Pages))]
    public Task Every_control_is_a_target_for_a_finger(string route) => Measure(route, large: false);

    /// <summary>With <c>data-touch="large"</c> every control outside a line of text is 44 pixels high.</summary>
    [BrowserTheory]
    [MemberData(nameof(Pages))]
    public Task Every_control_is_a_large_target_where_the_page_asks_for_it(string route) => Measure(route, large: true);

    private async Task Measure(string route, bool large)
    {
        if (route.Length == 0) return;
        var context = await app.Browser!.NewContextAsync(new()
        {
            ViewportSize = new() { Width = 820, Height = 1100 }, HasTouch = true, IsMobile = true,
        });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            Assert.True(await page.EvaluateAsync<bool>("() => matchMedia('(pointer: coarse)').matches"), "The context has no coarse pointer.");
            if (large) await Js.Run(page, "() => { document.documentElement.dataset.touch = 'large'; }");
            // What is folded away is measured as well.
            await Js.Run(page, "() => { for (const fold of document.querySelectorAll('details')) fold.open = true; }");
            await Js.Settle(page);
            var small = await page.EvaluateAsync<string[]>(Scan, large);
            Assert.True(small.Length == 0,
                $"{route}: these are under {(large ? "24 by 44" : "24 by 24")} pixels on a touch screen, or grow over the control beside them. Set each in 69-touch.css:{Environment.NewLine}{string.Join(Environment.NewLine, small)}");
        }
        finally { await context.CloseAsync(); }
    }
}
