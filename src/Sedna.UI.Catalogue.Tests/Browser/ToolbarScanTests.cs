using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Every <c>role="toolbar"</c> on every page is one tab stop whose arrow keys move between its
/// controls — the keyboard half of the role, which 22-toolbar.js gives and a toolbar written
/// later gets with no work of its own. A rich-text editor's toolbar keeps its own keys and is
/// left out.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class ToolbarScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Scan = """
        async () => {
          const out = [];
          const name = el => el.tagName.toLowerCase() + (el.className ? '.' + String(el.className).split(/\s+/).filter(Boolean).join('.') : '');
          const bars = [...document.querySelectorAll('[role="toolbar"]')].filter(b => !b.closest('[data-editor]') && b.getClientRects().length);
          for (const bar of bars) {
            const own = '.menu, [role="menu"], [popover], dialog, [role="toolbar"]';
            const stops = [...bar.querySelectorAll('button, [href], input:not([type="hidden"]), select, textarea, summary, [role="button"], [tabindex]')]
              .filter(c => !c.disabled && c.getClientRects().length && ![...(function* () { for (let p = c.parentElement; p && p !== bar; p = p.parentElement) yield p; })()].some(p => p.matches(own)));
            if (stops.length < 2) continue;
            const tabbable = stops.filter(c => c.tabIndex >= 0);
            if (tabbable.length !== 1) { out.push(name(bar) + ': ' + tabbable.length + ' tab stops among ' + stops.length + ' controls'); continue; }
            // The keys are only proved on a control that is not a field, which keeps its own arrows.
            const first = stops.find(c => !c.matches('input:not([type="checkbox"], [type="radio"], [type="button"]), select, textarea, [contenteditable]'));
            if (!first) continue;
            first.focus();
            if (document.activeElement !== first) continue;
            const key = bar.getAttribute('aria-orientation') === 'vertical' ? 'ArrowDown' : (getComputedStyle(bar).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight');
            first.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
            if (document.activeElement === first) out.push(name(bar) + ': ' + key + ' did not move the focus');
          }
          return out;
        }
        """;

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Every_toolbar_is_one_tab_stop_with_arrow_keys(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            var problems = await page.EvaluateAsync<string[]>(Scan);
            Assert.True(problems.Length == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, problems.Distinct())}");
        }
        finally { await context.CloseAsync(); }
    }
}
