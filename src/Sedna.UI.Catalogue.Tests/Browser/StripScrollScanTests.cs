using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Nothing on any page that scrolls sideways — a tab strip, a breadcrumb, a carousel's track,
/// a code block, a table's scroller — scrolls up and down as well, at a desktop width or a
/// phone's, unless its stylesheet says it should.
/// </summary>
/// <remarks>
/// <para>
/// <c>overflow-x: auto</c> with <c>overflow-y</c> left unsaid computes <c>overflow-y</c> to
/// <c>auto</c>, so the element scrolls on both axes. Anything that overhangs its padding box by
/// a pixel — a tab pulled over the strip's line, a bar drawn a border past its cell — is then
/// vertical overflow, and a trackpad gesture over the strip scrolls its contents against their
/// own line. <c>StripScrollTests</c> holds every such rule to stating its <c>overflow-y</c>;
/// this finds the element that scrolls anyway, wherever its rule came from.
/// </para>
/// <para>
/// Passed over: an element whose matching rule or inline style states <c>overflow-y</c>, longhand
/// or through the <c>overflow</c> shorthand — a scroller meant to go both ways says so — and a
/// <c>&lt;textarea&gt;</c>, which the browser's own stylesheet makes one.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class StripScrollScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Scan = """
        () => {
          const name = el => {
            const cls = [...el.classList].join('.');
            return el.tagName.toLowerCase() + (cls ? '.' + cls : '');
          };
          const where = el => {
            const ex = el.parentElement?.closest('[id]');
            return name(el) + (ex ? ' in #' + ex.id : '');
          };
          // Every rule that states overflow-y, longhand or shorthand, in every layer and every
          // media block that applies now.
          const rules = [];
          const walk = list => {
            for (const r of list) {
              if (r instanceof CSSMediaRule && !matchMedia(r.conditionText).matches) continue;
              if (r instanceof CSSStyleRule && r.style.getPropertyValue('overflow-y')) rules.push(r.selectorText);
              if (r.cssRules) walk(r.cssRules);
            }
          };
          for (const sheet of document.styleSheets) {
            try { walk(sheet.cssRules); } catch { /* a sheet from another origin */ }
          }
          const declared = el => el.style.getPropertyValue('overflow-y') !== '' ||
            rules.some(sel => { try { return el.matches(sel); } catch { return false; } });
          const out = [];
          for (const el of document.querySelectorAll('body *')) {
            const s = getComputedStyle(el);
            if (s.overflowX !== 'auto' && s.overflowX !== 'scroll') continue;
            if (s.overflowY !== 'auto' && s.overflowY !== 'scroll') continue;
            if (el.tagName === 'TEXTAREA' || el.getClientRects().length === 0) continue;
            const extra = el.scrollHeight - el.clientHeight;
            if (extra <= 0 || declared(el)) continue;
            out.push(where(el) + ': scrolls ' + extra + 'px vertically (scrollHeight ' + el.scrollHeight + ', clientHeight ' + el.clientHeight + ')');
          }
          return [...new Set(out)];
        }
        """;

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task No_sideways_scroller_scrolls_vertically(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var problems = new List<string>();
        foreach (var (width, height) in new[] { (1280, 900), (375, 812) })
        {
            var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } });
            try
            {
                var page = await context.NewPageAsync();
                await app.GotoInteractiveAsync(page, route);
                await Js.Settle(page);
                problems.AddRange((await page.EvaluateAsync<string[]>(Scan)).Select(p => $"{width}px: {p}"));
            }
            finally { await context.CloseAsync(); }
        }

        Assert.True(problems.Count == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, problems.Distinct())}");
    }
}
