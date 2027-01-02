using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>Panes with a handle between them, a trail that folds, and the tray for work that is running.</summary>
public class FileExplorerLayoutTests : ScriptTestBase
{
    private static string Card(string id) => $"""<section class="card card--fill" id="{id}"><div class="card-body" tabindex="0" role="group" aria-label="{id}">Text</div></section>""";

    private static string Handle(string id, string property, string extra = "") =>
        $"""<div class="split-resize" id="{id}" role="separator" tabindex="0" aria-orientation="vertical" aria-label="Resize" data-resize="{property}" {extra}></div>""";

    private static string Panes(int count, string dir) => $"""
        <div class="layout" dir="{dir}"><div class="content"><main class="full-layout full-layout--panes"><div class="layout-panes" id="panes">
          {Card("a")}{Handle("h1", "--pane-first", "data-resize-measure='#a'")}{Card("b")}{(count == 3 ? Handle("h2", "--pane-third", "data-resize-measure='#c'") + Card("c") : "")}
        </div></main></div></div>
        """;

    private static Task<double[]> Box(IPage page, string id) => page.EvaluateAsync<double[]>(
        "id => { const r = document.getElementById(id).getBoundingClientRect(); return [r.left, r.top, r.width, r.height]; }", id);

    [BrowserTheory]
    [InlineData(2, "ltr")]
    [InlineData(3, "ltr")]
    [InlineData(3, "rtl")]
    public async Task The_panes_stay_side_by_side_and_a_drag_of_the_handle_sets_the_first(int count, string dir)
    {
        var (page, errors) = await OpenStyled(Panes(count, dir));
        await page.SetViewportSizeAsync(1400, 700);
        await Js.Settle(page);
        double[] a = await Box(page, "a"), b = await Box(page, "b"), h = await Box(page, "h1");
        Assert.Equal((a[1], a[3]), (b[1], b[3]));
        Assert.Equal(288, a[2], 1.0);
        Assert.Equal(dir == "rtl", b[0] < a[0]);
        // The handle stands in the middle of the gap.
        var gap = dir == "rtl" ? (b[0] + b[2] + a[0]) / 2 : (a[0] + a[2] + b[0]) / 2;
        Assert.Equal(gap, h[0] + h[2] / 2, 1.0);
        var x = (float)(h[0] + h[2] / 2);
        await page.Mouse.MoveAsync(x, 300);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + (dir == "rtl" ? -80 : 80), 300, new() { Steps = 5 });
        await page.Mouse.UpAsync();
        Assert.Equal(368, (await Box(page, "a"))[2], 2.0);
        if (count == 3)
        {
            double[] c = await Box(page, "c"), h2 = await Box(page, "h2"), b2 = await Box(page, "b");
            Assert.Equal(a[1], c[1]);
            Assert.Equal(288, c[2], 1.0);
            Assert.Equal(dir == "rtl" ? (c[0] + c[2] + b2[0]) / 2 : (b2[0] + b2[2] + c[0]) / 2, h2[0] + h2[2] / 2, 1.0);
        }
        await page.SetViewportSizeAsync(700, 700);
        await Js.Settle(page);
        Assert.True((await Box(page, "b"))[1] > (await Box(page, "a"))[1]);
        Assert.Equal((await Box(page, "a"))[2], (await Box(page, "panes"))[2], 1.0);
        Assert.True(await page.Locator("#h1").IsHiddenAsync());
        Assert.Empty(errors);
    }

    /// <summary>Stacking ranks above the three columns, with a handle and without; side by side, none runs out.</summary>
    [BrowserTheory]
    [InlineData("", true, 700, true)]
    [InlineData("", false, 700, true)]
    [InlineData("layout-panes--stack-sm", true, 620, false)]
    [InlineData("layout-panes--stack-sm", false, 620, false)]
    [InlineData("layout-panes--stack-sm", true, 400, true)]
    public async Task Three_panes_stack_or_fit(string variant, bool handles, int width, bool stacked)
    {
        var body = Panes(3, "ltr").Replace("layout-panes\" id", $"layout-panes {variant}\" id", StringComparison.Ordinal);
        if (!handles) body = System.Text.RegularExpressions.Regex.Replace(body, "<div class=\"split-resize\".*?</div>", "");
        var (page, _) = await OpenStyled(body);
        await page.SetViewportSizeAsync(width, 700);
        await Js.Settle(page);
        double[] panes = await Box(page, "panes"), a = await Box(page, "a"), c = await Box(page, "c");
        Assert.Equal(stacked, c[1] > a[1]);
        Assert.Equal(panes[0] + panes[2], c[0] + c[2], 1.0);
    }

    private const string Trail = """
        <div id="w"><nav aria-label="Folder"><ol role="list" class="breadcrumb breadcrumb--fold">
          <li class="breadcrumb-item"><a href="#">Files</a></li>
          <li class="breadcrumb-item breadcrumb-more" id="more"><div class="menu-anchor"><button class="btn btn--sm btn--icon" type="button" data-menu-toggle aria-expanded="false" aria-label="Levels between"><i class="ri-more-line"></i></button>
            <div class="menu" hidden><a class="menu-item" href="#">2026</a><a class="menu-item" href="#">Warehouse</a></div></div></li>
          <li class="breadcrumb-item" id="mid1"><a href="#">2026</a></li><li class="breadcrumb-item" id="mid2"><a href="#">Warehouse</a></li>
          <li class="breadcrumb-item" id="parent"><a href="#">Dock 4</a></li><li class="breadcrumb-item" id="here" aria-current="page">Week 38</li></ol></nav></div>
        """;

    [BrowserTheory]
    [InlineData(900, "mid1 mid2 parent here")]
    [InlineData(420, "more parent here")]
    public async Task The_middle_of_the_trail_gives_way_to_one_button(int width, string shown)
    {
        var (page, _) = await OpenStyled(Trail);
        await Js.Run(page, "w => { document.getElementById('w').style.width = w + 'px'; }", width);
        await Js.Settle(page);
        Assert.Equal(shown, await page.EvaluateAsync<string>("() => ['more', 'mid1', 'mid2', 'parent', 'here'].filter(i => document.getElementById(i).getClientRects().length).join(' ')"));
        if (width > 640) return;
        await page.Locator("#more button").ClickAsync();
        Assert.Equal(2, await page.Locator("#more .menu-item:visible").CountAsync());
    }

    private const string Tray = """
        <details class="task-tray" id="tray" open><summary class="task-tray-head"><i class="ri-upload-cloud-2-line"></i><span class="task-tray-title">Uploading 3 of 5</span>
          <span class="file-meta"><span>45%</span></span><span class="progress" role="progressbar" aria-valuenow="45" aria-label="All"><span class="progress-bar" style="width:45%"></span></span></summary>
          <div class="task-tray-body"><div style="height:900px">Rows</div></div></details>
        """;

    [BrowserTheory]
    [InlineData(1200, "ltr")]
    [InlineData(1200, "rtl")]
    [InlineData(360, "ltr")]
    public async Task The_tray_stands_in_the_end_corner_folds_to_a_line_and_lifts_the_toasts(int width, string dir)
    {
        var (page, _) = await OpenStyled(Tray);
        await page.SetViewportSizeAsync(width, 700);
        await Js.Run(page, "d => { document.documentElement.dir = d; sednaUi.toast('Saved', { ms: 0 }); }", dir);
        await Js.Settle(page);
        var t = await Box(page, "tray");
        Assert.Equal(16, dir == "rtl" ? t[0] : width - t[0] - t[2], 9.0);
        Assert.True(t[1] >= 0 && t[1] + t[3] <= 700 && t[3] > 200, $"{t[1]} {t[3]}");
        Assert.True(t[0] >= 0);
        await Js.Settle(page);
        var toast = await page.EvaluateAsync<double>("() => document.querySelector('.toast').getBoundingClientRect().bottom");
        if (width > 560) Assert.True(toast <= t[1] + 1, $"The toast ends at {toast}, the tray starts at {t[1]}.");
        await page.Locator("#tray summary").ClickAsync();
        await Js.Settle(page);
        Assert.InRange((await Box(page, "tray"))[3], 30, 70);
    }
}
