using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The script under a CSS <c>zoom</c>, which a kiosk frame sets: a pointer and a measured box are in the
/// viewport's pixels, what a style takes is in the element's own, and the two differ by the zoom.
/// </summary>
public class CssZoomTests : ScriptTestBase
{
    private static Task<double[]> Corner(IPage page, string selector) =>
        page.EvaluateAsync<double[]>("s => { const r = document.querySelector(s).getBoundingClientRect(); return [r.left, r.top, r.width, r.height]; }", selector);

    private static async Task Drag(IPage page, double x, double y, double dx, double dy, bool release = true)
    {
        await page.Mouse.MoveAsync((float)x, (float)y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync((float)(x + dx), (float)(y + dy), new() { Steps = 6 });
        if (release) await page.Mouse.UpAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_zoom_read_is_exact_with_and_without_the_engine_s_own(bool native)
    {
        if (NoBrowser) return;
        // An engine without currentCSSZoom rounds a box's laid-out width, so nothing may be reckoned from it.
        var (page, errors) = await OpenStyled("""
            <div id="plain" style="width: 12.4px; height: 10px"></div>
            <div style="zoom: 1.5"><div id="inside" style="width: 12.4px; height: 10px"></div>
              <div style="zoom: 2"><div id="nested" style="width: 7.3px; height: 10px"></div><span id="empty"></span></div>
              <dialog class="modal" id="open" style="zoom: 80%" aria-label="Late start"></dialog></div>
            """);
        if (!native) await Js.Run(page, "() => { delete Element.prototype.currentCSSZoom; }");
        await Js.Run(page, "() => { document.getElementById('open').showModal(); }");
        var read = await page.EvaluateAsync<double[]>(
            "() => ['plain', 'inside', 'nested', 'empty', 'open'].map(id => window.sednaUi._.zoomOf(document.getElementById(id)))");
        Assert.Equal([1, 1.5, 3, 3, 1.2], read.Select(z => Math.Round(z, 6)));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_moved_dialog_stays_under_the_pointer()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <dialog class="modal modal--sm" data-movable id="d" style="zoom: 1.5" aria-labelledby="t">
              <div class="modal-header" id="head"><h3 id="t">Late start</h3></div><div class="modal-body">Go on.</div></dialog>
            """);
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await Js.Run(page, "() => { document.getElementById('d').showModal(); }");
        await page.WaitForFunctionAsync("() => document.getAnimations().length === 0");
        var from = await Corner(page, "#head");
        await Drag(page, from[0] + 60, from[1] + 12, 45, 30);
        var to = await Corner(page, "#head");
        Assert.Equal(45, to[0] - from[0], 1.5);
        Assert.Equal(30, to[1] - from[1], 1.5);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_resized_card_follows_the_pointer()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div style="zoom: 2; width: 300px"><div class="card card--resizable" id="card" style="--card-height: 100px">
              <div class="card-body"><p style="height: 300px">Rows</p></div>
              <div class="card-resize" id="h" data-resize="--card-height" data-resize-step="1" role="separator" aria-orientation="horizontal"
                   aria-label="Resize" aria-valuemin="50" aria-valuemax="600" tabindex="0"></div></div></div>
            """);
        var from = await Corner(page, "#card");
        var h = await Corner(page, "#h");
        await Drag(page, h[0] + 40, h[1] + h[3] / 2, 0, 40);
        Assert.Equal(from[3] + 40, (await Corner(page, "#card"))[3], 2.5);
        Assert.Equal("120px", await page.EvaluateAsync<string>("() => document.getElementById('card').style.getPropertyValue('--card-height')"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_dragged_item_stays_under_the_pointer()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div style="zoom: 1.5"><ul class="drag-list" style="width: 300px" data-drag-zone="q" aria-label="Queue">
              <li class="drag-item" data-drag-item="a" id="a">Alpha</li><li class="drag-item" data-drag-item="b">Bravo</li>
              <li class="drag-item" data-drag-item="c">Charlie</li></ul></div>
            """);
        var from = await Corner(page, "#a");
        await Drag(page, from[0] + 60, from[1] + from[3] / 2, 12, 40, release: false);
        await Js.Frames(page, 4);
        var held = await page.EvaluateAsync<double[]>("() => { const r = document.querySelector('[data-dragging]').getBoundingClientRect(); return [r.left, r.top, r.width]; }");
        Assert.Equal(from[1] + 40, held[1], 6.0);
        Assert.Equal(from[2], held[2], 6.0);
        await page.Mouse.UpAsync();
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_sticky_toolbar_is_measured_in_its_own_pixels()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div style="zoom: 1.5"><div class="page" id="page"><div class="toolbar toolbar--sticky" id="bar" style="height: 60px">Orders</div>
              <div style="height: 2000px">Rows</div></div></div>
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('page').style.getPropertyValue('--toolbar-sticky-measured') !== ''");
        var (measured, own) = (await page.EvaluateAsync<double>("() => parseFloat(document.getElementById('page').style.getPropertyValue('--toolbar-sticky-measured'))"),
            await page.EvaluateAsync<double>("() => document.getElementById('bar').offsetHeight"));
        Assert.Equal(own, measured, 1.0);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_context_menu_opens_at_the_pointer()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <style>body { zoom: 1.5 }</style><div><div data-menu-context="m" id="area" style="width: 400px; height: 250px">Orders</div>
              <div class="menu" id="m" role="menu" popover><button class="menu-item" type="button">Copy</button></div></div>
            """);
        await page.Mouse.ClickAsync(200, 120, new() { Button = MouseButton.Right });
        await Assertions.Expect(page.Locator("#m")).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("() => document.getAnimations().length === 0");
        var at = await Corner(page, "#m");
        Assert.InRange(at[0], 192, 212);
        Assert.InRange(at[1], 112, 136);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_chart_is_drawn_and_read_in_its_own_pixels()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <div style="zoom: 2; width: 400px"><div class="chart" id="c" data-chart="column" data-chart-eager aria-label="Orders">
              <table class="chart-data" data-chart-data><thead><tr><th>Month</th><th>2026</th></tr></thead>
                <tbody><tr><th>Jan</th><td>10</td></tr><tr><th>Feb</th><td>20</td></tr><tr><th>Mar</th><td>30</td></tr></tbody></table>
              <div class="chart-plot"></div>
              <div class="chart-tip" data-chart-tip id="tip" hidden><span data-chart-field="category" id="said"></span></div></div></div>
            """, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await page.WaitForFunctionAsync("() => document.querySelectorAll('.chart-bar').length === 3");
        Assert.Equal(1, await page.EvaluateAsync<double>("() => { const s = document.querySelector('.chart-svg'); return s.viewBox.baseVal.width / document.querySelector('.chart-plot').clientWidth; }"), 0.01);

        await page.Locator(".chart-bar").Nth(1).HoverAsync();
        await Assertions.Expect(page.Locator("#said")).ToHaveTextAsync("Feb");
        var bar = await page.EvaluateAsync<double[]>("() => { const r = document.querySelectorAll('.chart-bar')[1].getBoundingClientRect(); return [r.left, r.right]; }");
        var tip = await Corner(page, "#tip");
        // Beside the bar it speaks of, not half the chart away.
        Assert.InRange(tip[0], bar[0] - tip[2] - 40, bar[1] + 40);
    }

    [Fact]
    public async Task A_grid_cell_reached_by_the_keyboard_is_scrolled_just_into_view()
    {
        if (NoBrowser) return;
        var cells = string.Concat(Enumerable.Range(0, 12).Select(i => $"<td id=\"k{i}\" style=\"min-width: 100px\">Value {i}</td>"));
        var (page, errors) = await OpenStyled($"""
            <div style="zoom: 2; width: 300px"><div class="table-wrap" id="wrap" style="overflow-x: auto"><table class="table" role="grid" aria-label="Orders" style="width: max-content">
              <tbody><tr>{cells}</tr></tbody></table></div></div>
            """);
        await page.FocusAsync("#k0");
        for (var i = 0; i < 4; i++) await page.Keyboard.PressAsync("ArrowRight");
        var past = await page.EvaluateAsync<double>("() => document.getElementById('wrap').getBoundingClientRect().right - document.getElementById('k4').getBoundingClientRect().right");
        // In view, and scrolled no further than it takes: twice as far would leave a cell's width beyond it.
        Assert.InRange(past, -4, 60);
        Assert.Empty(errors);
    }
}
