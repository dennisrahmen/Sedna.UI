using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What the units do in a layout engine at the default text size and at a larger one: a dot that is
/// round, a grid that keeps its rows, a sticky reach that adds up, a graph whose names follow the text.
/// </summary>
public class UnitsLayoutTests : GraphTestBase
{
    private static Task Root(IPage page, int px) =>
        page.EvaluateAsync("px => document.documentElement.style.fontSize = px + 'px'", px);

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public async Task An_empty_count_badge_is_a_square_dot_at_every_text_size(int root)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <span class="count-host" id="host"><i class="ri-mail-line"></i><span class="count-badge" id="dot"></span></span>
            <span class="count-host"><i class="ri-mail-line"></i><span class="count-badge count-badge--lg" id="dot-lg"></span></span>
            """);
        await Root(page, root);

        foreach (var id in new[] { "dot", "dot-lg" })
        {
            var box = await page.EvaluateAsync<double[]>("id => { const r = document.getElementById(id).getBoundingClientRect(); return [r.width, r.height]; }", id);
            Assert.True(Math.Abs(box[0] - box[1]) < 0.5, $"#{id} is {box[0]} by {box[1]} pixels at a root of {root}px.");
        }
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_holiday_in_a_weekday_heading_is_as_tall_as_its_line()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="cal-weekday" id="day"><span class="cal-holiday" id="h"><i class="ri-flag-2-line"></i><span class="cal-holiday-name">Bank holiday</span></span></div>
            """);

        var minimum = await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('h')).minBlockSize");
        Assert.Equal("0px", minimum);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public async Task A_grid_with_a_height_keeps_its_rows_stretched(int root)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="sedna-grid" id="grid" style="height:25rem">
              <div class="card" id="a"><div class="card-body">One</div></div>
              <div class="card"><div class="card-body">Two</div></div>
            </div>
            """);
        await Root(page, root);

        var cardHeight = await page.EvaluateAsync<double>("() => document.getElementById('a').getBoundingClientRect().height");
        var gridHeight = await page.EvaluateAsync<double>("() => document.getElementById('grid').getBoundingClientRect().height");
        Assert.True(cardHeight > gridHeight - 1, $"The card is {cardHeight}px of a grid {gridHeight}px tall.");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Cards_in_a_grid_hold_their_text_at_a_larger_root_size()
    {
        if (NoBrowser) return;
        // The catalogue's link cards: the grid's columns are a minimum in rem and its rows follow its cards.
        var (page, errors) = await OpenStyled("""
            <div class="sedna-grid sedna-grid--sm" id="grid">
              <a class="card" href="#"><div class="card-body"><i class="ri-store-2-line" aria-hidden="true"></i><h3>Webshops</h3><p>Catalogue, checkout and the back office behind it.</p></div></a>
              <a class="card" href="#"><div class="card-body"><i class="ri-route-line" aria-hidden="true"></i><h3>Logistics</h3><p>Stock, routes and handover, on one screen.</p></div></a>
              <a class="card" href="#"><div class="card-body"><i class="ri-customer-service-2-line" aria-hidden="true"></i><h3>Support</h3><p>Someone who knows the system answers the phone.</p></div></a>
            </div>
            """);
        foreach (var root in new[] { 20, 24, 32 })
        {
            await page.SetViewportSizeAsync(80 * root, 900);
            await Root(page, root);
            await Js.Settle(page);
            var cut = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#grid > .card')].filter(c => c.scrollHeight > c.clientHeight + 1)
                    .map(c => c.querySelector('h3').textContent + ': ' + c.scrollHeight + ' in ' + c.clientHeight)
                """);
            Assert.True(cut.Length == 0, $"At a root of {root}px a card is cut: {string.Join("; ", cut)}");
        }
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16, "")]
    [InlineData(20, "bottombar--tint")]
    [InlineData(24, "bottombar--icons")]
    [InlineData(24, "bottombar--card")]
    [InlineData(20, "")]
    public async Task The_bottom_bars_sticky_reach_is_its_height_at_a_phone_width_and_any_root_size(int root, string variant)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($"""
            <div class="layout layout--flow layout--bottombar" id="layout">
              <div class="content">
                <main class="page"><p>Page</p></main>
                <nav class="bottombar {variant}" id="bar" aria-label="Main">
                  <div class="bottombar-items">
                    <a class="bottombar-item active" href="#" aria-current="page"><span class="bottombar-icon"><i class="ri-home-line"></i></span><span class="bottombar-label">Home</span></a>
                    <a class="bottombar-item" href="#"><span class="bottombar-icon"><i class="ri-search-line"></i></span><span class="bottombar-label">Search</span></a>
                  </div>
                </nav>
              </div>
            </div>
            """);
        // A phone's width: the media query's rem is the browser's own size, so the window is 390 pixels.
        await page.SetViewportSizeAsync(390, 800);
        await Root(page, root);
        await Js.Settle(page);

        // The reach is what the layout sticky parts keep clear of; the bar is what it keeps clear of.
        var m = await page.EvaluateAsync<double[]>("""
            () => {
              const layout = document.getElementById('layout'), bar = document.getElementById('bar');
              const probe = document.createElement('div');
              probe.style.height = 'var(--bottombar-reach-items)';
              probe.style.position = 'absolute';
              layout.appendChild(probe);
              const reach = probe.getBoundingClientRect().height;
              probe.remove();
              const items = bar.querySelector('.bottombar-items').getBoundingClientRect().height;
              return [reach, items, bar.getBoundingClientRect().height];
            }
            """);
        // The bar's items plus the one-pixel border above them (a card bar: the space round it).
        var expected = variant == "bottombar--card" ? m[1] + 10 : m[1] + 1;
        Assert.True(Math.Abs(m[0] - expected) <= 1.01, $"{variant} at {root}px: reach {m[0]}px, bar items {m[1]}px, expected {expected}px.");
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public async Task A_group_heads_unmeasured_reach_is_its_height(int root)
    {
        if (NoBrowser) return;
        // Without the script, which measures the heads, the reach is the head's own height.
        var page = await Open("""
            <ul class="list" id="list"><li class="sticky-group-head" id="head">Today</li><li><div class="list-row">A row</div></li></ul>
            """, head: StylesheetTag, withMainScript: false);
        var errors = new List<string>();
        await Root(page, root);

        var m = await page.EvaluateAsync<string[]>("""
            () => [getComputedStyle(document.getElementById('head')).getPropertyValue('--group-head-height').trim(),
                   getComputedStyle(document.getElementById('list')).getPropertyValue('--group-head-measured').trim()]
            """);
        Assert.True(m[0] == m[1] && m[0].Length > 0, $"The head is {m[0]} and the parent's reach {m[1]}.");
        Assert.Empty(errors);
    }

    private async Task<double> NameSize(int root)
    {
        var page = await OpenGraph(Graph(inside: Services, attrs: "data-graph-eager"),
            head: $"<style>html {{ font-size: {root}px; }}</style>");
        await Ready(page);
        // A record's name at the zoom of the drawing it is in, and the widest it may be.
        return await Eval<double>(page, "() => { const n = cyOf('g').nodes().filter(x => !x.isParent()).first(); return parseFloat(n.style('font-size')) * (n.data('zoom') ?? 1); }");
    }

    [Fact]
    public async Task A_graphs_names_follow_the_root_font_size()
    {
        if (NoBrowser) return;
        var normal = await NameSize(16);
        var larger = await NameSize(24);
        Assert.InRange(larger / normal, 1.45, 1.55);
    }
}
