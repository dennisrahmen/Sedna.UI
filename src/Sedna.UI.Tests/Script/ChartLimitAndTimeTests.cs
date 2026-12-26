using System.Text.Json;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// A chart's targets and limits, read from the table's foot, and its time axis: points as far apart as their times,
/// labels at whole units in the page's language, and the clock of the zone the app names.
/// </summary>
public class ChartLimitAndTimeTests : ScriptTestBase
{
    private const string Foot = """
        <tfoot>
          <tr data-chart-limit data-tone="danger"><th>Limit</th><td data-value="1500">1 500</td></tr>
          <tr data-chart-limit><th>Target</th><td>1450</td></tr>
          <tr><th>Total</th><td>9000</td></tr>
        </tfoot>
        """;

    private static string Table(IEnumerable<(string At, string Value)> rows, string foot = "") => $"""
        <table class="chart-data" data-chart-data><thead><tr><th>When</th><th>Orders</th></tr></thead>
        <tbody>{string.Concat(rows.Select(r => $"<tr><th>{r.At}</th><td>{r.Value}</td></tr>"))}</tbody>{foot}</table>
        """;

    private static readonly (string, string)[] Months = [("Jan", "1240"), ("Feb", "1310"), ("Mar", "1100")];

    private async Task<IPage> OpenChart(string type, string table, string attrs = "", int width = 480, string lang = "en-GB", string dir = "ltr")
    {
        var page = await Open($"""
            <div style="width:{width}px" lang="{lang}" dir="{dir}"><div class="chart" id="c" data-chart="{type}" data-chart-eager aria-label="Orders" {attrs}>
            {table}<div class="chart-plot"></div></div></div>
            """, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await page.WaitForFunctionAsync("() => document.getElementById('c').hasAttribute('data-chart-state')");
        return page;
    }

    private static Task<string[]> Ticks(IPage page) => page.EvaluateAsync<string[]>("""
        () => { const all = [...document.querySelectorAll('.chart-ticks text')], low = Math.max(...all.map(t => +t.getAttribute('y')));
                return all.filter(t => +t.getAttribute('y') === low).map(t => t.textContent); }
        """);

    private static Task<double[]> Across(IPage page) => page.EvaluateAsync<double[]>("""
        async () => { const c = await sednaUi.chart.get('c'), out = [];
          for (const m of c.element.querySelectorAll('.chart-marker')) { const b = m.getBBox(); out.push(b.x + b.width / 2); } return out; }
        """);

    [BrowserTheory]
    [InlineData("line", "ltr")]
    [InlineData("area", "ltr")]
    [InlineData("column", "rtl")]
    [InlineData("bar", "ltr")]
    [InlineData("bar", "rtl")]
    public async Task A_marked_foot_row_is_a_line_at_its_value_with_its_name_clear_of_the_others(string type, string dir)
    {
        var page = await OpenChart(type, Table(Months, Foot), dir: dir);
        var m = await page.EvaluateAsync<JsonElement>("""
            () => {
              const svg = document.querySelector('.chart-svg').getBoundingClientRect();
              const box = e => { const r = e.getBoundingClientRect(); return [r.left - svg.left, r.top - svg.top, r.right - svg.left, r.bottom - svg.top]; };
              return {
                names: [...document.querySelectorAll('.chart-limit-name')].map(t => t.textContent),
                tones: [...document.querySelectorAll('.chart-limit')].map(l => l.getAttribute('class')),
                boxes: [...document.querySelectorAll('.chart-limit-name')].map(box), w: svg.width, h: svg.height,
              };
            }
            """);

        Assert.Equal(["Limit 1 500", "Target 1450"], m.GetProperty("names").EnumerateArray().Select(n => n.GetString()));
        Assert.Equal(["chart-limit series-danger", "chart-limit series-muted"], m.GetProperty("tones").EnumerateArray().Select(n => n.GetString()));
        var b = m.GetProperty("boxes").EnumerateArray().Select(x => x.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray();
        Assert.False(b[0][0] < b[1][2] && b[1][0] < b[0][2] && b[0][1] < b[1][3] - 3 && b[1][1] < b[0][3] - 3, "The two names lie over each other.");
        Assert.All(b, x => Assert.True(x[0] >= -1 && x[1] >= -2 && x[2] <= m.GetProperty("w").GetDouble() + 1 && x[3] <= m.GetProperty("h").GetDouble() + 1,
            $"A name is outside the drawing: {string.Join(", ", x)}"));
    }

    [BrowserFact]
    public async Task The_value_axis_takes_a_limit_in_and_a_fixed_end_leaves_it_out()
    {
        var page = await OpenChart("column", Table(Months, """<tfoot><tr data-chart-limit><th>Target</th><td>3000</td></tr></tfoot>"""));
        Assert.Equal(1, await page.Locator(".chart-limit").CountAsync());
        Assert.Contains("3,000", await page.Locator(".chart-ticks text").AllTextContentsAsync());

        await Js.Run(page, "async () => { const c = await sednaUi.chart.get('c'); c.element.setAttribute('data-chart-max', '2000'); c.redraw(); }");
        Assert.Equal(0, await page.Locator(".chart-limit").CountAsync());
    }

    [BrowserFact]
    public async Task Limits_come_from_JSON_too_and_a_pie_draws_none()
    {
        var page = await OpenChart("line", "", """data-chart-json='{"categories":["a","b"],"series":[{"name":"s","values":[1,2]}],"limits":[{"name":"Top","value":2500,"tone":"warn"}]}'""");
        Assert.Equal("Top 2,500", await page.Locator(".chart-limit-name").TextContentAsync());
        Assert.Equal(2500, await page.EvaluateAsync<double>("async () => (await sednaUi.chart.get('c')).data.limits[0].value"));

        await Js.Run(page, "async () => { const c = await sednaUi.chart.get('c'); c.element.setAttribute('data-chart', 'pie'); c.redraw(); }");
        Assert.Equal(0, await page.Locator(".chart-limit").CountAsync());
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task Points_stand_as_far_apart_as_their_times(string dir)
    {
        var page = await OpenChart("line", Table([("<time datetime='2026-03-02T06:00'>six</time>", "1"), ("<time datetime='2026-03-02T07:00'>seven</time>", "2"), ("<time datetime='2026-03-02T16:00'>four</time>", "3")]), "data-chart-time", dir: dir);
        var x = await Across(page);

        Assert.Equal(9, (x[2] - x[1]) / (x[1] - x[0]), 0.2);
        Assert.Equal(dir == "rtl", x[1] < x[0]);
        Assert.All(await Ticks(page), t => Assert.Matches(@"^\d\d:00$", t));
    }

    [BrowserTheory]
    [InlineData("en-GB", "2026-03-01T00:00", "2026-03-03T00:00", "2 Mar")]
    [InlineData("de", "2026-03-01", "2026-03-12", "4. März")]
    [InlineData("en-GB", "2025-10-01", "2026-04-01", "2026")]
    [InlineData("en-GB", "2016-01-01", "2026-01-01", "2020")]
    [InlineData("en-GB", "2026-03-02T10:00:00", "2026-03-02T10:00:20", "10:00:05")]
    public async Task The_axis_is_labelled_at_whole_units_in_the_pages_language(string lang, string from, string to, string expected)
    {
        var page = await OpenChart("line", Table([(from, "1"), (to, "2")]), "data-chart-time", width: 640, lang: lang);

        Assert.Contains(expected, await Ticks(page));
    }

    [BrowserFact]
    public async Task A_moment_is_shown_on_the_named_zones_clock_and_a_written_time_as_written()
    {
        var page = await OpenChart("line", Table([("2026-07-01T08:00Z", "1"), ("2026-07-01T12:00Z", "2")]), "data-chart-time=\"Asia/Tokyo\"");
        var tokyo = await Ticks(page);
        Assert.Contains("17:00", tokyo);
        Assert.DoesNotContain("08:00", tokyo);

        page = await OpenChart("line", Table([("2026-07-01T08:00", "1"), ("2026-07-01T12:00", "2")]), "data-chart-time");
        Assert.Contains("08:00", await Ticks(page));
    }

    [BrowserFact]
    public async Task The_hour_the_clocks_go_back_is_an_hour_wide_and_the_line_never_runs_back()
    {
        // In Berlin, 25 October 2026 has 25 hours: 00:00Z is 02:00, and so is 01:00Z.
        var page = await OpenChart("line", Table([("2026-10-24T23:00Z", "1"), ("2026-10-25T00:00Z", "2"), ("2026-10-25T01:00Z", "3"), ("2026-10-25T02:00Z", "4")]), "data-chart-time=\"Europe/Berlin\"");
        var x = await Across(page);

        Assert.Equal(x[1] - x[0], x[2] - x[1], 0.3);
        Assert.Equal(x[2] - x[1], x[3] - x[2], 0.3);
        Assert.Contains("03:00", await Ticks(page));
    }

    [BrowserTheory]
    [InlineData(120)]
    [InlineData(200)]
    [InlineData(900)]
    public async Task Labels_stand_clear_of_each_other_at_any_width_and_there_is_always_one(int width)
    {
        var page = await OpenChart("area", Table([("2026-03-02T09:10", "1"), ("2026-03-02T11:50", "2")]), "data-chart-time", width: width);
        var gaps = await page.EvaluateAsync<double[]>("""
            () => { const all = [...document.querySelectorAll('.chart-ticks text')].map(t => t.getBoundingClientRect()), low = Math.max(...all.map(r => r.top));
                    const row = all.filter(r => r.top === low).sort((a, b) => a.left - b.left); return [row.length, ...row.slice(1).map((r, i) => r.left - row[i].right)]; }
            """);

        Assert.True(gaps[0] >= 1);
        Assert.All(gaps.Skip(1), g => Assert.True(g >= 6, $"Two labels are {g:0.#}px apart."));
    }

    [BrowserFact]
    public async Task A_bare_JSON_time_is_named_in_the_pages_language_and_no_time_is_no_point()
    {
        var page = await OpenChart("line", "", """data-chart-time data-chart-json='{"categories":["2026-03-02","2026-03-04","soon"],"series":[{"name":"s","values":[1,2,3]}]}'""", lang: "de");

        Assert.Equal(["02.03.2026", "04.03.2026", "soon"], await page.EvaluateAsync<string[]>("async () => (await sednaUi.chart.get('c')).data.categories"));
        Assert.Equal(2, await page.Locator(".chart-marker").CountAsync());
    }

    [BrowserFact]
    public async Task One_moment_is_drawn_and_a_column_keeps_its_row()
    {
        var page = await OpenChart("line", Table([("2026-03-02", "1")]), "data-chart-time");
        Assert.Equal(1, await page.Locator(".chart-marker").CountAsync());

        page = await OpenChart("column", Table([("2026-03-02", "1"), ("2026-03-09", "2")]), "data-chart-time");
        Assert.Equal(2, await page.Locator(".chart-bar").CountAsync());
        Assert.Equal(["2026-03-02", "2026-03-09"], await page.Locator(".chart-category").AllTextContentsAsync());
    }
}
