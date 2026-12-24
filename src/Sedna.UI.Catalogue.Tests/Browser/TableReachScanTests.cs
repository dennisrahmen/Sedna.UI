using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// On a phone every column of every table can be reached: a table never runs past a box that clips it
/// and cannot be scrolled, and no control in one is cut away.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class TableReachScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Scan = """
        () => {
          const out = [];
          for (const table of document.querySelectorAll('table')) {
            if (!table.getClientRects().length || table.closest('[inert], .chart-data, .visually-hidden')) continue;
            const r = table.getBoundingClientRect();
            for (let p = table.parentElement; p && p !== document.body; p = p.parentElement) {
              const s = getComputedStyle(p);
              if (s.overflowX === 'visible') continue;
              // The first box that clips decides: one that scrolls has every column in reach.
              if (/auto|scroll/.test(s.overflowX)) break;
              const b = p.getBoundingClientRect();
              if (r.right > b.right + 1.5 || r.left < b.left - 1.5) {
                out.push((table.getAttribute('aria-label') || table.className) + ' in ' + (p.className || p.tagName) + (p.closest('[id]') ? ' in #' + p.closest('[id]').id : '') + ': ' + Math.round(r.width) + 'px in ' + Math.round(b.width) + 'px');
                break;
              }
            }
          }
          return out;
        }
        """;

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Every_column_of_every_table_is_in_reach_on_a_phone(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 375, Height = 812 } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            var cut = await page.EvaluateAsync<string[]>(Scan);
            Assert.True(cut.Length == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, cut.Distinct())}");
        }
        finally { await context.CloseAsync(); }
    }
}
