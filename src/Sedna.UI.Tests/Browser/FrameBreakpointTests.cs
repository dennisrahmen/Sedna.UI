using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>.layout--responsive</c> forces the rail below 900px, and <c>.layout--compact-at-sm</c> and
/// <c>-lg</c> move that width to 560px and 1200px — the one rail block, reached at three widths.
/// </summary>
public class FrameBreakpointTests : ScriptTestBase
{
    private static string Shell(string modifier) => $"""
        <div class="layout layout--responsive {modifier}" style="height:400px">
          <aside class="sidebar"><div class="brand"><span class="brand-text">Orders console</span></div>
            <nav class="nav"><a class="nav-link" href="#"><i class="ri-home-line"></i><span>Overview</span></a></nav></aside>
          <div class="content"><main class="page">Page</main></div>
        </div>
        """;

    [Theory]
    [InlineData("", 1000, false)]
    [InlineData("", 800, true)]
    [InlineData("layout--compact-at-sm", 800, false)]
    [InlineData("layout--compact-at-sm", 500, true)]
    [InlineData("layout--compact-at-lg", 1100, true)]
    [InlineData("layout--compact-at-lg", 1300, false)]
    public async Task The_rail_is_forced_below_the_width_the_layout_names(string modifier, int width, bool rail)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Shell(modifier));
        await page.SetViewportSizeAsync(width, 700);
        await Js.Settle(page);

        var sidebar = await page.EvaluateAsync<double>("() => document.querySelector('.sidebar').getBoundingClientRect().width");
        var collapsed = await page.EvaluateAsync<double>("""
            () => {
              const lengthPx = v => { const p = document.createElement('span'); p.style.cssText = 'position:absolute;visibility:hidden;inline-size:' + v; document.body.appendChild(p); const w = p.getBoundingClientRect().width; p.remove(); return w; };
              return lengthPx(getComputedStyle(document.documentElement).getPropertyValue('--sidebar-width-collapsed'))
                  || lengthPx(getComputedStyle(document.querySelector('.sidebar')).getPropertyValue('--sidebar-width-collapsed'));
            }
            """);

        if (rail) Assert.True(Math.Abs(collapsed - sidebar) < 1, $"At {width}px the sidebar is {sidebar}px, not the {collapsed}px rail.");
        else Assert.True(sidebar > collapsed + 50, $"At {width}px the sidebar is {sidebar}px, the rail's width.");
        Assert.Empty(errors);
    }

    /// <summary>Every part a sidebar can hold, the folding groups in each of their states among them.</summary>
    private const string FullSidebar = """
        <div class="layout" id="layout" style="height:900px">
          <aside class="sidebar" id="sidebar">
            <a class="brand" href="#"><span class="brand-logo"></span><span class="brand-text"><strong>Orders console</strong></span></a>
            <nav class="nav">
              <div class="nav-filter"><i class="ri-filter-3-line"></i><input class="nav-filter-input" type="search" aria-label="Filter pages" data-nav-filter></div>
              <div class="nav-scroll">
                <a class="nav-link" href="#" data-tip="Overview"><i class="ri-home-line"></i><span>Overview</span><span class="nav-count">3</span></a>
                <a class="nav-link" href="#" aria-current="page" data-tip="Orders"><i class="ri-inbox-line"></i><span>Orders</span><i class="nav-link-ext ri-external-link-line"></i></a>
                <details class="nav-group" open>
                  <summary data-tip="Fulfilment"><i class="ri-building-line"></i><span>Fulfilment</span></summary>
                  <a class="nav-link" href="#" data-tip="On hold"><i class="ri-pause-line"></i><span>On hold</span></a>
                  <a class="nav-link" href="#" aria-current="page" data-tip="Returns"><i class="ri-reply-line"></i><span>Returns</span><span class="nav-count">12</span></a>
                </details>
                <details class="nav-group">
                  <summary data-tip="Stock"><i class="ri-archive-line"></i><span>Stock</span></summary>
                  <a class="nav-link" href="#" data-tip="Counts"><i class="ri-list-check"></i><span>Counts</span></a>
                </details>
                <div class="nav-section">
                  <span class="nav-section-label">Administration</span>
                  <a class="nav-link" href="#" data-tip="API keys"><i class="ri-key-2-line"></i><span>API keys</span></a>
                  <details class="nav-group" open>
                    <summary data-tip="Directory sync"><i class="ri-refresh-line"></i><span>Directory sync</span></summary>
                    <a class="nav-link" href="#" data-tip="Field mapping"><i class="ri-map-2-line"></i><span>Field mapping</span></a>
                  </details>
                </div>
                <p class="nav-filter-empty">No page matches.</p>
              </div>
              <div class="nav-tools">
                <div class="nav-tools-sep"></div>
                <a class="nav-status-card nav-status-card--ok" href="#"><span class="nav-status-dot"></span><span class="nav-status-label">Queue</span><span class="nav-status-state">Running</span></a>
                <p class="sidebar-wide">A note at the foot.</p>
              </div>
            </nav>
          </aside>
          <div class="content"><main class="page">Page</main></div>
        </div>
        """;

    /// <summary>
    /// The rail the width forces and the rail a toggle collapses to are one drawing: every part of the
    /// sidebar and what it draws before and after itself computes to the same values and takes the
    /// same box, whichever way the reader came to it.
    /// </summary>
    [Theory]
    [InlineData("", "ltr")]
    [InlineData("", "rtl")]
    [InlineData("sidebar--areas", "ltr")]
    public async Task The_forced_rail_is_the_toggled_rail_part_for_part(string sidebar, string dir)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(FullSidebar);
        await page.EmulateMediaAsync(new() { ReducedMotion = Microsoft.Playwright.ReducedMotion.Reduce });
        await page.SetViewportSizeAsync(800, 900);
        var read = """
            ([layout, aside, dir]) => {
              document.documentElement.dir = dir;
              document.getElementById('layout').className = layout;
              document.getElementById('sidebar').className = aside;
              const props = ['display', 'visibility', 'content-visibility', 'position', 'width', 'height', 'min-width', 'top', 'right', 'left',
                'padding-top', 'padding-right', 'padding-bottom', 'padding-left', 'margin-top', 'margin-right', 'margin-bottom', 'margin-left',
                'row-gap', 'column-gap', 'justify-content', 'align-items', 'overflow-x', 'overflow-y', 'clip-path', 'transform', 'content',
                'font-size', 'font-weight', 'line-height', 'color', 'opacity', 'background-color', 'background-image', 'box-shadow',
                'border-top-width', 'border-right-width', 'border-bottom-width', 'border-left-width', 'border-top-left-radius'];
              const out = {};
              const parts = [document.getElementById('sidebar'), ...document.querySelectorAll('#sidebar *')];
              parts.forEach((el, i) => {
                const name = i + ' ' + el.tagName.toLowerCase() + '.' + (i ? el.className : 'sidebar');
                const r = el.getBoundingClientRect();
                out[name + ' box'] = [r.x, r.y, r.width, r.height].join(' ');
                for (const pseudo of [null, '::before', '::after']) {
                  const style = getComputedStyle(el, pseudo);
                  for (const p of props) out[name + (pseudo || '') + ' ' + p] = style.getPropertyValue(p);
                }
              });
              return out;
            }
            """;
        var toggled = await page.EvaluateAsync<Dictionary<string, string>>(read, new[] { "layout", $"sidebar collapsed {sidebar}", dir });
        var forced = await page.EvaluateAsync<Dictionary<string, string>>(read, new[] { "layout layout--responsive", $"sidebar {sidebar}", dir });

        Assert.True(toggled.Count > 1000, "The fixture read no computed style.");
        var different = toggled.Where(t => forced[t.Key] != t.Value).Select(t => $"{t.Key}: toggled {t.Value}, forced {forced[t.Key]}").ToList();
        Assert.True(different.Count == 0,
            $"[{Engine}] the rail .layout--responsive forces is not .sidebar.collapsed:\n  " + string.Join("\n  ", different.Take(40)));
        Assert.Empty(errors);
    }

    /// <summary>The label of a folding group is its hint on both rails, beside the icon.</summary>
    [Fact]
    public async Task A_groups_hint_opens_in_the_same_place_on_both_rails()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(FullSidebar);
        await page.EmulateMediaAsync(new() { ReducedMotion = Microsoft.Playwright.ReducedMotion.Reduce });
        await page.SetViewportSizeAsync(800, 900);
        var seen = new List<string>();

        foreach (var (layout, aside) in new[] { ("layout", "sidebar collapsed"), ("layout layout--responsive", "sidebar") })
        {
            await Js.Run(page, $$"""() => { document.getElementById('layout').className = '{{layout}}'; document.getElementById('sidebar').className = '{{aside}}'; }""");
            await page.Mouse.MoveAsync(600, 600);
            await page.Locator(".sedna-tip").WaitForAsync(new() { State = Microsoft.Playwright.WaitForSelectorState.Hidden });
            await page.Locator("summary[data-tip='Fulfilment']").HoverAsync();
            await page.Locator(".sedna-tip", new() { HasText = "Fulfilment" }).WaitForAsync();
            seen.Add(await page.EvaluateAsync<string>("""
                () => { const t = document.querySelector('.sedna-tip').getBoundingClientRect(), s = document.querySelector('summary').getBoundingClientRect();
                        return [t.left >= s.right - 1, Math.round(t.left), Math.round(t.top)].join(' '); }
                """));
        }

        Assert.StartsWith("true", seen[0], StringComparison.Ordinal);
        Assert.Equal(seen[0], seen[1]);
        Assert.Empty(errors);
    }

    /// <summary>
    /// A page banner's trailing actions sit beside its words down to 560px and go under them
    /// below it, while the dismiss stays on the first row and every slot stands on the first line.
    /// </summary>
    [Theory]
    [InlineData(1000, false)]
    [InlineData(600, false)]
    [InlineData(560, true)]
    [InlineData(360, true)]
    public async Task A_page_banners_actions_go_under_its_words_on_a_phone(int width, bool under)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <style>body { margin: 0; }</style>
            <div class="page-banner page-banner--info" id="banner">
              <i class="ri-information-line" id="icon"></i>
              <div class="page-banner-body" id="body"><span id="words">Exports pause on Saturday.</span></div>
              <div class="page-banner-actions" id="actions"><a class="btn btn--sm" href="#">Details</a></div>
              <button class="page-banner-dismiss" id="dismiss" type="button" aria-label="Dismiss"><i class="ri-close-line"></i></button>
            </div>
            """);
        await page.SetViewportSizeAsync(width, 700);
        await Js.Settle(page);

        var box = await page.EvaluateAsync<double[]>("""
            () => ['body', 'actions', 'dismiss', 'icon'].flatMap(id => { const r = document.getElementById(id).getBoundingClientRect(); return [r.top, r.bottom]; })
            """);
        double bodyTop = box[0], bodyBottom = box[1], actionsTop = box[2], dismissTop = box[4], dismissBottom = box[5], iconTop = box[6], iconBottom = box[7];
        var line = await page.EvaluateAsync<double>("""
            () => { const r = document.createRange(); r.selectNodeContents(document.getElementById('words'));
                    const b = r.getClientRects()[0]; return b.top + b.height / 2; }
            """);

        if (under) Assert.True(actionsTop >= bodyBottom, $"At {width}px the actions start at {actionsTop}, beside words that end at {bodyBottom}.");
        else Assert.True(actionsTop < bodyBottom, $"At {width}px the actions dropped under the words, to {actionsTop}.");
        Assert.True(dismissTop < bodyBottom, $"At {width}px the dismiss left the first row.");
        Assert.True(Math.Abs((dismissTop + dismissBottom) / 2 - line) <= 1.5, $"At {width}px the dismiss is off the first line ({line}).");
        Assert.True(Math.Abs((iconTop + iconBottom) / 2 - line) <= 1.5, $"At {width}px the icon is off the first line ({line}).");
        Assert.True(bodyTop >= 0);
        Assert.Empty(errors);
    }
}
