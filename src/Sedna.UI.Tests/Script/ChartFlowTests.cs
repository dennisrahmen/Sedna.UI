using System.Text.Json;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>The waterfall and the funnel: where each bar stands, what it is coloured, and what the reader is told of it.</summary>
public class ChartFlowTests : ScriptTestBase
{
    private async Task<IPage> OpenChart(string type, string rows, string dir = "ltr", string foot = "", int width = 600)
    {
        var page = await Open($"""
            <div style="width:{width}px" dir="{dir}"><div class="chart" id="c" data-chart="{type}" data-chart-eager aria-label="Orders">
            <table class="chart-data" data-chart-data><thead><tr><th>Step</th><th>Orders</th></tr></thead><tbody>{rows}</tbody>{foot}</table>
            <div class="chart-plot"></div><p data-chart-live data-chart-announce="{"{category}|{value}|{percent}|{total}|{step}"}"></p></div></div>
            """, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await page.WaitForFunctionAsync("() => document.getElementById('c').hasAttribute('data-chart-state')");
        return page;
    }

    private static string Row(string name, string value, string attributes = "") => $"<tr {attributes}><th>{name}</th><td>{value}</td></tr>";

    private static readonly string Steps = Row("Start", "100", "data-chart-total") + Row("In", "50") + Row("Out", "-80") + Row("Gap", "") + Row("Back", "30", "data-tone='go'") + Row("End", "", "data-chart-total");

    private static async Task<(double X, double Y, double W, double H, string Class)[]> Bars(IPage page) =>
        (await page.EvaluateAsync<JsonElement>("() => [...document.querySelectorAll('.chart-bar')].map(b => ({ x: +b.getAttribute('x'), y: +b.getAttribute('y'), w: +b.getAttribute('width'), h: +b.getAttribute('height'), c: b.getAttribute('class') }))"))
            .EnumerateArray().Select(b => (b.GetProperty("x").GetDouble(), b.GetProperty("y").GetDouble(), b.GetProperty("w").GetDouble(), b.GetProperty("h").GetDouble(), b.GetProperty("c").GetString()!.Split(' ')[^1])).ToArray();

    private static async Task<string> Said(IPage page, string key)
    {
        await Js.Run(page, "() => { document.querySelector('[data-chart-live]').textContent = ''; }");
        await page.Keyboard.PressAsync(key);
        await page.WaitForFunctionAsync("() => document.querySelector('[data-chart-live]').textContent");
        return (await page.Locator("[data-chart-live]").TextContentAsync())!;
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task A_waterfall_column_starts_where_the_one_before_ended_and_a_total_stands_on_zero(string dir)
    {
        var page = await OpenChart("waterfall", Steps, dir);
        var b = await Bars(page);

        Assert.Equal(["series-muted", "series-1", "series-2", "series-go", "series-muted"], b.Select(x => x.Class));
        var unit = b[0].H / 100;
        Assert.Equal([100d, 50, 80, 30, 100], b.Select(x => Math.Round(x.H / unit)));
        Assert.Equal(b[0].Y, b[1].Y + b[1].H, 0.2);                 // in: up from 100
        Assert.Equal(b[1].Y, b[2].Y, 0.2);                          // out: down from 150
        Assert.Equal(b[2].Y + b[2].H, b[3].Y + b[3].H, 0.2);        // back: up from 70, past the gap
        Assert.Equal(b[0].Y + b[0].H, b[4].Y + b[4].H, 0.2);        // the end stands on zero
        Assert.Equal(dir == "rtl", b[1].X < b[0].X);
        Assert.Equal(4, await page.Locator(".chart-join").CountAsync());
    }

    [BrowserFact]
    public async Task A_waterfall_says_the_level_after_each_step_and_takes_a_limit_and_a_loss()
    {
        var page = await OpenChart("waterfall", Row("A", "10.1") + Row("B", "0.2") + Row("C", "-20") + Row("Now", "", "data-chart-total"),
            foot: "<tfoot><tr data-chart-limit><th>Goal</th><td>15</td></tr></tfoot>");
        await page.FocusAsync("#c");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-chart-live]').textContent");

        Assert.Equal("B|0.2|1.9%|10.3|", await Said(page, "ArrowRight"));
        Assert.Contains("|-9.7|", await Said(page, "ArrowRight"), StringComparison.Ordinal);
        Assert.StartsWith("Now|-9.7|", await Said(page, "ArrowRight"), StringComparison.Ordinal);
        Assert.Equal(1, await page.Locator(".chart-limit").CountAsync());
    }

    [BrowserTheory]
    [InlineData("ltr", 600)]
    [InlineData("rtl", 600)]
    [InlineData("ltr", 220)]
    public async Task A_funnels_bars_are_as_long_as_their_values_in_the_middle_with_name_and_value_clear_of_them(string dir, int width)
    {
        var page = await OpenChart("funnel", Row("Basket", "4000") + Row("Paid", "2000", "data-tone='go'") + Row("Delivered", "1000"), dir, width: width);
        var b = await Bars(page);

        Assert.Equal(["series-1", "series-go", "series-1"], b.Select(x => x.Class));
        Assert.Equal(b[0].W / 2, b[1].W, 0.3);
        Assert.Equal(b[0].W / 4, b[2].W, 0.3);
        Assert.All(b, x => Assert.Equal(b[0].X + (b[0].W / 2), x.X + (x.W / 2), 0.3));
        Assert.Equal(2, await page.Locator(".chart-taper").CountAsync());
        Assert.Equal(["4000", "2000", "1000"], await page.Locator(".chart-figure").AllTextContentsAsync());
        var clear = await page.EvaluateAsync<bool>("""
            () => { const bar = document.querySelector('.chart-bar').getBoundingClientRect(), svg = document.querySelector('.chart-svg').getBoundingClientRect();
              return [...document.querySelectorAll('.chart-ticks text')].every(t => { const r = t.getBoundingClientRect(); return (r.right <= bar.left || r.left >= bar.right) && r.left >= svg.left - 1 && r.right <= svg.right + 1; }); }
            """);
        Assert.True(clear, "A name or a value lies over the bars or outside the drawing.");
    }

    [BrowserFact]
    public async Task A_funnel_says_the_share_of_the_first_stage_and_of_the_one_before()
    {
        var page = await OpenChart("funnel", Row("Basket", "4000") + Row("Paid", "2000") + Row("Delivered", "1000"));
        await page.FocusAsync("#c");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-chart-live]').textContent");

        Assert.Equal("Paid|2000|50%|4,000|50%", await Said(page, "ArrowDown"));
        Assert.Equal("Delivered|1000|25%|4,000|50%", await Said(page, "ArrowDown"));
        Assert.Equal("Basket|4000|100%|4,000|", await Said(page, "Home"));

        await page.Locator(".chart-bar").Nth(2).HoverAsync();
        Assert.Equal(1, await page.Locator(".chart-band").CountAsync());
    }

    [BrowserTheory]
    [InlineData("waterfall")]
    [InlineData("funnel")]
    public async Task Nothing_to_draw_is_the_empty_state(string type)
    {
        var page = await OpenChart(type, Row("A", ""));
        Assert.Equal("empty", await page.GetAttributeAsync("#c", "data-chart-state"));
    }
}
