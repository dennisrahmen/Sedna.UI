using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Everything on any page that ends its text in an ellipsis or a line clamp does it when the text is too long, in the place the
/// page puts it, and nothing is painted outside its box on the axis it clips.
/// </summary>
/// <remarks>
/// <para>
/// A label that ends in an ellipsis and sits in a flex or grid container is given far more text than its container holds, and the
/// container is held to a narrow width: the label must stay inside it. A flex or grid item sizes to its content unless its
/// minimum size is nothing, so a clip with no <c>min-width: 0</c> grows to the whole text and paints over its neighbours instead
/// of ending in the ellipsis. <c>overflow: hidden</c> made the minimum nothing by itself and <c>overflow-x: clip</c> does not.
/// </para>
/// <para>
/// An element clamped to lines computes its block overflow to something other than <c>visible</c>: the clamp only hides the
/// lines past it where the box clips them, and with the box open they are painted over what follows. Both are read from the
/// rendered element, wherever its rule came from.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class ClipScanTests(CatalogueAppFixture app)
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
          const long = ' Dispatch Console gjpqy for the distribution services team that goes on and on and on for a long while and then some more words to fill a few lines'.repeat(6);
          const shown = el => el.getClientRects().length > 0 && !el.closest('[inert], template');
          const out = [];
          const labels = [];
          for (const el of document.querySelectorAll('body *')) {
            if (!shown(el)) continue;
            const s = getComputedStyle(el);
            const clamp = s.getPropertyValue('-webkit-line-clamp');
            if (clamp && clamp !== 'none') {
              if (!/flex|grid|table|contents/.test(s.display) && s.overflowY === 'visible') out.push(where(el) + ': is clamped to ' + clamp + ' lines and its block overflow is visible');
              continue;
            }
            // An ellipsis that can be drawn: one line, clipped across.
            if (s.textOverflow !== 'ellipsis' || (s.overflowX !== 'clip' && s.overflowX !== 'hidden') || !/^(nowrap|pre)$/.test(s.whiteSpace)) continue;
            const parent = el.parentElement;
            if (!parent || !/flex|grid/.test(getComputedStyle(parent).display)) continue;
            // An item that says it never shrinks is not a label that gives way: the box around it clips it.
            if (/flex/.test(getComputedStyle(parent).display) && s.flexShrink === '0') continue;
            labels.push(el);
          }
          const before = new Map(labels.map(el => [el, el.getBoundingClientRect().width]));
          for (const el of labels) {
            el.parentElement.style.width = '120px';
            el.parentElement.style.maxWidth = '120px';
            el.append(document.createTextNode(long));
          }
          for (const el of labels) {
            if (!shown(el)) continue;
            const box = el.parentElement.getBoundingClientRect(), r = el.getBoundingClientRect();
            if (r.width > Math.max(box.width, before.get(el)) + 1) out.push(where(el) + ': in a container ' + Math.round(box.width) + 'px wide it is ' + Math.round(r.width) + 'px wide, with its text to the end');
          }
          return [...new Set(out)];
        }
        """;

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task An_ellipsis_or_a_clamp_holds_with_more_text_than_fits(string route)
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
