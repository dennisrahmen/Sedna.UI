using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>.toolbar--sticky</c> and the <c>.table--sticky</c> head under it, measured in a layout
/// engine: the toolbar's band reaches the top edge of what scrolls the page, the head starts
/// where the band ends however many lines the toolbar wraps onto, a card round the table does
/// not stop it sticking, and a table that scrolls sideways keeps its head in its own frame.
/// </summary>
public class StickyToolbarTests : ScriptTestBase
{
    private static string Rows(int count) => string.Concat(Enumerable.Range(0, count).Select(i =>
        $"""<tr><td><a href="#">ORD-{4300 - i}</a></td><td>Waiting on stock</td><td class="col-num">{i % 9 + 1}</td></tr>"""));

    private static string Toolbar(string search = "toolbar-input--grow") => $"""
        <div class="toolbar toolbar--sticky" id="bar">
          <div class="toolbar-filters">
            <input class="form-input toolbar-input {search}" type="search" placeholder="Search held orders" aria-label="Search held orders">
            <select class="form-select toolbar-input" aria-label="Reason"><option>Any reason</option></select>
          </div>
          <div class="toolbar-actions"><span class="toolbar-count">40 held</span></div>
        </div>
        """;

    private static string Table(string around = "card") => $"""
        <div class="{around}" id="around">
          <table class="table table--sticky" id="table">
            <thead id="thead"><tr><th>Order</th><th>Reason</th><th class="col-num">Lines</th></tr></thead>
            <tbody>{Rows(40)}</tbody>
          </table>
        </div>
        """;

    private static string ListPage(string table) => $"""
        <div class="page-head"><div class="page-head-text"><h1 id="title">Held orders</h1><p>Every order waiting on stock.</p></div></div>
        {Toolbar()}
        {table}
        """;

    private static string InFrame(string content, int width = 1000) => $"""
        <div class="layout" style="height:600px; width:{width}px">
          <div class="content">
            <header class="topbar"><span class="topbar-spacer"></span></header>
            <main class="page" id="scroller">{content}</main>
          </div>
        </div>
        """;

    private sealed record Reading(
        double ScrollerTop, double TitleBottom, double BarTop, double BarBottom, double BarHeight,
        double Pad, double HeadTop, double Measured, string AroundOverflow);

    private static async Task<Reading> At(IPage page, int scrollTop, bool measured = true)
    {
        await Js.Run(page, "y => { document.getElementById('scroller').scrollTop = y; }", scrollTop);
        await Js.Frames(page, 3);
        if (measured)
            await page.WaitForFunctionAsync("""
                () => {
                  const bar = document.getElementById('bar');
                  const written = parseFloat(bar.parentElement.style.getPropertyValue('--toolbar-sticky-measured'));
                  return Math.abs(written - bar.getBoundingClientRect().height) < 0.02;
                }
                """);
        return System.Text.Json.JsonSerializer.Deserialize<Reading>(await page.EvaluateAsync<string>("""
            () => {
              const el = id => document.getElementById(id);
              const r = e => e.getBoundingClientRect();
              const bar = el('bar');
              return JSON.stringify({
                scrollerTop: r(el('scroller')).top + el('scroller').clientTop,
                titleBottom: el('title') ? r(el('title')).bottom : 0,
                barTop: r(bar).top, barBottom: r(bar).bottom, barHeight: r(bar).height,
                pad: parseFloat(getComputedStyle(bar).getPropertyValue('--toolbar-sticky-pad')),
                headTop: r(el('thead')).top,
                measured: parseFloat(bar.parentElement.style.getPropertyValue('--toolbar-sticky-measured')) || 0,
                aroundOverflow: getComputedStyle(el('around')).overflowY,
              });
            }
            """), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(375)]
    public async Task In_the_frame_the_toolbar_reaches_the_page_edge_and_the_head_in_a_card_sits_under_it(int width)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(InFrame(ListPage(Table()), width));

        var rest = await At(page, 0);
        // At rest the band takes no room: the toolbar is where an ordinary one would be.
        Assert.True(rest.BarTop > rest.TitleBottom);

        foreach (var y in new[] { 400, 900 })
        {
            var r = await At(page, y);
            Assert.Equal("clip", r.AroundOverflow);
            Assert.True(r.TitleBottom <= r.ScrollerTop, "The page head stayed in view.");
            Assert.True(r.Pad > 0);
            Assert.Equal(r.ScrollerTop, r.BarTop - r.Pad, 1);
            Assert.Equal(r.BarBottom + r.Pad, r.HeadTop, 1);
            Assert.Equal(r.BarHeight, r.Measured, 1);
        }
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_toolbar_that_wraps_moves_the_head_down_with_it()
    {
        if (NoBrowser) return;
        // 360px of page is narrower than the wide search and the select side by side.
        var (page, _) = await OpenStyled(InFrame(ListPage(Table()).Replace("toolbar-input--grow", "toolbar-input--wide", StringComparison.Ordinal), 408));

        var r = await At(page, 600);
        var control = await page.EvaluateAsync<double>(
            "() => { const p = document.createElement('div'); p.style.blockSize = 'var(--control-height)'; document.body.append(p); const h = p.getBoundingClientRect().height; p.remove(); return h; }");
        Assert.True(r.BarHeight > control * 1.5, $"The toolbar did not wrap: {r.BarHeight}px.");
        Assert.Equal(r.BarBottom + r.Pad, r.HeadTop, 1);
    }

    [Fact]
    public async Task Without_the_script_a_toolbar_on_one_line_still_has_the_head_under_it()
    {
        if (NoBrowser) return;
        var page = await Open(InFrame(ListPage(Table())), head: StylesheetTag, withMainScript: false);

        var r = await At(page, 600, measured: false);
        Assert.Equal(0, r.Measured);
        Assert.Equal(r.ScrollerTop, r.BarTop - r.Pad, 1);
        Assert.Equal(r.BarBottom + r.Pad, r.HeadTop, 1);
    }

    [Fact]
    public async Task In_a_scroller_of_its_own_the_toolbar_sticks_to_that_scroller()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(
            $"""<div class="sedna-scroll" id="scroller" style="--scroll-max: 320px; width: 700px">{Toolbar()}{Table()}</div>""");

        var r = await At(page, 500);
        Assert.Equal(r.ScrollerTop, r.BarTop - r.Pad, 1);
        Assert.Equal(r.BarBottom + r.Pad, r.HeadTop, 1);
    }

    [Fact]
    public async Task A_table_that_scrolls_sideways_keeps_its_head_in_its_own_frame()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(InFrame(ListPage(Table("sedna-scroll-x"))));

        await At(page, 600);
        var top = await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('thead')).top");
        Assert.Equal("0px", top);
    }

    [Fact]
    public async Task A_sticky_head_with_no_toolbar_sticks_at_the_page_edge()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(InFrame(Table()));

        await Js.Run(page, "y => { document.getElementById('scroller').scrollTop = y; }", 600);
        await Js.Frames(page, 3);
        var gap = await page.EvaluateAsync<double>("""
            () => { const s = document.getElementById('scroller'); return document.getElementById('thead').getBoundingClientRect().top - s.getBoundingClientRect().top - s.clientTop; }
            """);
        Assert.Equal(0, gap, 1);
    }

    [Fact]
    public async Task A_toolbar_that_leaves_takes_its_height_off_its_parent()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(InFrame(ListPage(Table())));

        await At(page, 0);
        await Js.Run(page, "() => document.getElementById('bar').remove()");
        await page.WaitForFunctionAsync(
            "() => document.getElementById('scroller').style.getPropertyValue('--toolbar-sticky-measured') === ''");
    }

    [Fact]
    public async Task A_render_that_puts_the_parents_style_back_is_measured_again()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(InFrame(ListPage(Table())));

        await At(page, 0);
        await Js.Run(page, "() => document.getElementById('scroller').setAttribute('style', '')");
        await page.WaitForFunctionAsync(
            "() => document.getElementById('scroller').style.getPropertyValue('--toolbar-sticky-measured') !== ''");
    }

    // `overflow: clip` gives a card no zero minimum of its own, as `hidden` did; the card
    // states one, so a wide table does not widen its grid column and a fill card in a fixed
    // row still scrolls its body.
    [Fact]
    public async Task A_card_that_clips_keeps_the_zero_minimum_of_a_card_that_scrolled()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div style="display:grid; grid-template-columns: 1fr 1fr; width: 600px">
              <div class="card" id="wide"><div style="width: 900px">A row too wide for its column</div></div>
              <div class="card">Beside it</div>
            </div>
            <div style="display:grid; grid-template-rows: 160px; width: 300px">
              <div class="card card--fill" id="fill">
                <div class="card-head"><h3>Held</h3></div>
                <div class="card-body" id="fill-body"><div style="height: 600px">Long</div></div>
              </div>
            </div>
            """);

        Assert.Equal(300, await page.EvaluateAsync<double>("() => document.getElementById('wide').getBoundingClientRect().width"), 1);
        Assert.Equal(160, await page.EvaluateAsync<double>("() => document.getElementById('fill').getBoundingClientRect().height"), 1);
        Assert.True(await page.EvaluateAsync<bool>(
            "() => { const b = document.getElementById('fill-body'); return b.scrollHeight > b.clientHeight; }"));
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(375)]
    public async Task The_keyboard_leaves_every_row_wholly_clear_of_the_band_and_the_head(int width)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(InFrame(ListPage(Table()), width));
        await Js.Frames(page, 3);
        await page.FocusAsync("input[type=search]");
        var problems = new List<string>();
        for (var i = 0; i < 30; i++)
        {
            await page.Keyboard.PressAsync(Keys.Tab);
            await Js.Frames(page, 2);
            var c = await page.EvaluateAsync<string>(FocusReach.Covered);
            if (c.Length > 0) problems.Add($"Tab {i}: {c}");
        }
        for (var i = 0; i < 30; i++)
        {
            await page.Keyboard.PressAsync(Keys.ShiftTab);
            await Js.Frames(page, 2);
            var c = await page.EvaluateAsync<string>(FocusReach.Covered);
            if (c.Length > 0) problems.Add($"Shift+Tab {i}: {c}");
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }
}
