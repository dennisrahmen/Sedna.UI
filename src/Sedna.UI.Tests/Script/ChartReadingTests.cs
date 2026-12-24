using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// Whether a chart can be read, against <c>docs/charts.md</c>: axes that hold for numbers of any
/// size, names on the axes, a series told from the next by more than its colour, every value tone,
/// a series that starts hidden, and columns that stay columns when there are few.
/// </summary>
public class ChartReadingTests : ScriptTestBase
{
    private static string Chart(string type, string json, string attrs = "", string style = "width:480px") => $"""
        <div style="{style}"><div class="chart" id="c" data-chart="{type}" data-chart-eager aria-label="Orders" data-chart-json='{json}' {attrs}>
          <div class="chart-plot"></div></div></div>
        """;

    private static string Json(IEnumerable<string> categories, params string[] series) =>
        $$"""{"categories":[{{string.Join(",", categories.Select(c => $"\"{c}\""))}}],"series":[{{string.Join(",", series)}}]}""";

    private static string Series(string name, string values, string more = "") => $$"""{"name":"{{name}}","values":[{{values}}]{{more}}}""";

    private async Task<IPage> OpenChart(string body, ForcedColors? forced = null, bool touch = false)
    {
        var page = await Open(body, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce, forcedColors: forced, hasTouch: touch);
        await page.WaitForFunctionAsync("() => { const c = document.getElementById('c'); return c.dataset.chartState && c.dataset.chartState !== 'loading'; }");
        return page;
    }

    private static Task<string[]> Texts(IPage page, string selector) =>
        page.EvaluateAsync<string[]>("s => [...document.querySelectorAll(s)].map(t => t.textContent)", selector);

    private static Task<int> Count(IPage page, string selector) =>
        page.EvaluateAsync<int>("s => document.querySelectorAll(s).length", selector);

    [BrowserTheory]
    [InlineData("0.0000001,0.0000003")]
    [InlineData("0.00012,0.00015")]
    [InlineData("1000000.01,1000000.02")]
    [InlineData("1e300,9e300")]
    [InlineData("-1.7e308,1.7e308")]
    [InlineData("5e-324,1e-323")]
    [InlineData("7,7")]
    [InlineData("0,0")]
    public async Task An_axis_ends_and_its_ticks_read_apart_whatever_the_numbers(string values)
    {
        var page = await OpenChart(Chart("line", Json(["Mon", "Tue"], Series("Orders", values)), "data-chart-min=\"auto\""));

        var ticks = await page.EvaluateAsync<string[]>("""
            () => { const all = [...document.querySelectorAll('#c .chart-svg text')].map(t => t.textContent); return all.filter(t => t !== 'Mon' && t !== 'Tue'); }
            """);
        Assert.InRange(ticks.Length, 2, 12);
        Assert.Equal(ticks.Length, ticks.Distinct().Count());
    }

    [BrowserFact]
    public async Task A_long_run_of_categories_keeps_labels_that_can_be_read()
    {
        var hours = Enumerable.Range(0, 2000).Select(i => $"01.{i % 12 + 1:00} {i % 24:00}:00").ToArray();
        var page = await OpenChart(Chart("line", Json(hours, Series("Load", string.Join(",", hours.Select((_, i) => i % 40))))));

        var labels = (await Texts(page, "#c .chart-svg text")).Where(t => t.Contains('.', StringComparison.Ordinal)).ToArray();
        Assert.InRange(labels.Length, 2, 10);
        Assert.All(labels, l => Assert.DoesNotContain("…", l, StringComparison.Ordinal));
    }

    [BrowserFact]
    public async Task The_axes_carry_the_names_the_app_gives_them()
    {
        var page = await OpenChart(Chart("scatter", Json(["4", "40"], Series("Search", "92,150")),
            "data-chart-x-label=\"Request size (KB)\" data-chart-y-label=\"Response time (ms)\""));
        Assert.Equal(["Request size (KB)", "Response time (ms)"], (await Texts(page, "#c .chart-axis-name")).Order());

        // Inside the drawing, and on no tick.
        var clear = await page.EvaluateAsync<bool>("""
            () => {
                const svg = document.querySelector('#c .chart-svg').getBoundingClientRect();
                const all = [...document.querySelectorAll('#c .chart-svg text')];
                const boxes = all.map(t => t.getBoundingClientRect());
                return all.every((t, i) => !t.matches('.chart-axis-name') || (
                    boxes[i].left >= svg.left - 1 && boxes[i].right <= svg.right + 1 && boxes[i].top >= svg.top - 1 && boxes[i].bottom <= svg.bottom + 1
                    && boxes.every((b, j) => i === j || b.right <= boxes[i].left || b.left >= boxes[i].right || b.bottom <= boxes[i].top + 1 || b.top >= boxes[i].bottom - 1)));
            }
            """);
        Assert.True(clear, "An axis name leaves the drawing or lies on another label.");

        await Js.Run(page, "() => document.getElementById('c').removeAttribute('data-chart-x-label')");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('#c .chart-axis-name').length === 1");
    }

    [BrowserFact]
    public async Task Past_six_series_none_wears_the_colour_shape_and_line_of_another()
    {
        var page = await OpenChart(Chart("line", Json(["Mon", "Tue"], Enumerable.Range(1, 12).Select(i => Series($"S{i}", $"{i},{i + 1}")).ToArray())));

        var looks = await page.EvaluateAsync<string[]>("""
            () => {
                const lines = [...document.querySelectorAll('#c .chart-line')];
                const tone = e => [...e.classList].find(c => c.startsWith('series-'));
                return lines.map(l => tone(l) + ' ' + ([...l.classList].find(c => c.startsWith('chart-line--')) ?? 'solid'));
            }
            """);
        Assert.Equal(12, looks.Length);
        Assert.Equal(12, looks.Distinct().Count());
    }

    [BrowserFact]
    public async Task Every_value_tone_is_one_a_chart_and_a_graph_take()
    {
        var css = Assets.StripComments(File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", "54-data-viz.css")));
        var tones = Regex.Matches(css, @"(?m)^\.series-([a-z0-9]+)\s*\{").Select(m => m.Groups[1].Value).Distinct().ToArray();
        Assert.Contains("brand", tones);
        Assert.Contains("secret", tones);

        var graph = File.ReadAllText(Path.Combine(Assets.ProjectDir, "graph-parts", "10-model.js"));
        var graphTones = Regex.Match(graph, @"TONE_TOKENS = \{(?<list>[^}]+)\}").Groups["list"].Value;
        Assert.All(tones, t => Assert.Matches($@"(?:^|[\s'{{,]){t}'?:", graphTones));

        var warned = new List<string>();
        var page = await Open(Chart("column", Json(["Mon"], tones.Select(t => Series(t, "3", $",\"tone\":\"{t}\"")).ToArray())),
            head: StylesheetTag, beforeLoad: p => p.Console += (_, m) => { if (m.Type == "warning") warned.Add(m.Text); });
        await page.WaitForFunctionAsync("() => document.querySelector('#c .chart-bar')");
        foreach (var t in tones) Assert.Equal(1, await Count(page, $"#c .chart-bar.series-{t}"));
        Assert.DoesNotContain(warned, w => w.Contains("tone", StringComparison.Ordinal));
    }

    [BrowserFact]
    public async Task Patterns_say_a_filled_series_without_its_colour_and_the_legend_wears_them_too()
    {
        var body = $"""
            <div data-chart-frame>
              <div class="chart-legend"><span class="chart-key"><span class="chart-swatch chart-swatch--block series-2" id="key"></span><span id="word">B</span></span></div>
              {Chart("column", Json(["Mon"], Series("A", "3"), Series("B", "4"), Series("C", "5")))}
            </div>
            """;
        var page = await OpenChart(body);
        Assert.Equal(0, await Count(page, "#c pattern"));
        const string place = "() => { const r = document.getElementById('word').getBoundingClientRect(); return [r.left, r.top]; }";
        var plain = await page.EvaluateAsync<double[]>(place);

        await Js.Run(page, "() => document.getElementById('c').setAttribute('data-chart-patterns', '')");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('#c pattern').length === 2");
        const string looks = """
            () => [...document.querySelectorAll('#c .chart-bar')].map(b => getComputedStyle(b).fill.replace(/.*(#sedna[-\w]+).*/, '$1'))
            """;
        Assert.Equal(3, (await page.EvaluateAsync<string[]>(looks)).Distinct().Count());
        Assert.NotEqual("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('key')).backgroundImage"));
        // The keys grow to show their pattern when the chart is drawn, and the words beside them stay where they are.
        Assert.Equal(plain, await page.EvaluateAsync<double[]>(place));

        // A reader who asked for more contrast gets them without the app's say, and the app can refuse.
        await Js.Run(page, "() => { document.getElementById('c').removeAttribute('data-chart-patterns'); }");
        await page.WaitForFunctionAsync("() => !document.querySelector('#c pattern')");
        await Js.Run(page, "() => { document.documentElement.dataset.contrast = 'more'; }");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('#c pattern').length === 2");
        await Js.Run(page, "() => document.getElementById('c').setAttribute('data-chart-patterns', 'none')");
        await page.WaitForFunctionAsync("() => !document.querySelector('#c pattern')");
    }

    [BrowserFact]
    public async Task A_key_written_as_switched_off_starts_its_series_hidden()
    {
        var page = await OpenChart($"""
            <div data-chart-frame>
              <button type="button" data-chart-toggle="2025" aria-pressed="false">2025</button>
              {Chart("line", Json(["Jan", "Feb"], Series("2026", "4,5"), Series("2025", "2,3")))}
            </div>
            """);
        Assert.Equal(1, await Count(page, "#c .chart-line"));

        await page.ClickAsync("[data-chart-toggle]");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('#c .chart-line').length === 2");
        Assert.Equal("true", await page.GetAttributeAsync("[data-chart-toggle]", "aria-pressed"));
    }

    [BrowserFact]
    public async Task Few_columns_stay_columns()
    {
        var page = await OpenChart(Chart("column", Json(["Mon", "Tue"], Series("Orders", "3,4")), style: "width:1200px"));
        var widths = await page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('#c .chart-bar')].map(b => b.getBBox().width)");
        Assert.All(widths, w => Assert.InRange(w, 20, 48.5));
    }

    [BrowserFact]
    public async Task A_scatter_without_numbers_across_is_empty_and_says_why()
    {
        var warned = new List<string>();
        var page = await Open(Chart("scatter", Json(["Small", "Large"], Series("Search", "92,150"))), head: StylesheetTag,
            beforeLoad: p => p.Console += (_, m) => { if (m.Type == "warning") warned.Add(m.Text); });
        await page.WaitForFunctionAsync("() => document.getElementById('c').dataset.chartState === 'empty'");
        Assert.Contains(warned, w => w.Contains("scatter", StringComparison.Ordinal));
    }

    [BrowserFact(Needs = Capability.ForcedColors)]
    public async Task In_forced_colours_every_series_is_seen_on_the_readers_ground()
    {
        var page = await OpenChart("<script>document.documentElement.dataset.variant = 'dark'</script>"
            + Chart("line", Json(["Mon", "Tue"], Enumerable.Range(1, 6).Select(i => Series($"S{i}", $"{i},{i + 1}")).ToArray())), ForcedColors.Active);
        var ratios = await page.EvaluateAsync<double[]>("""
            () => {
                const lum = c => { const f = v => (v /= 255) <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; const [r, g, b] = sednaColour.rgb(c); return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b); };
                const p = document.createElement('i'); p.style.color = 'Canvas'; document.body.append(p);
                const ground = lum(getComputedStyle(p).color);
                return [...document.querySelectorAll('#c .chart-line')].map(l => { const x = lum(getComputedStyle(l).stroke); return (Math.max(x, ground) + 0.05) / (Math.min(x, ground) + 0.05); });
            }
            """);
        Assert.Equal(6, ratios.Length);
        Assert.All(ratios, r => Assert.True(r >= 3, $"A series is drawn at {r:0.00}:1 on the reader's ground."));
    }

    [BrowserFact]
    public async Task A_tap_shows_the_librarys_hint_and_it_stays()
    {
        var page = await OpenChart(Chart("column", Json(["Mon", "Tue"], Series("Orders", "3,4"))), touch: true);
        var box = (await page.Locator("#c .chart-bar").First.BoundingBoxAsync())!;

        await page.Touchscreen.TapAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await Js.Frames(page);
        await Assertions.Expect(page.Locator(".sedna-tip")).ToHaveClassAsync(new Regex("sedna-tip--visible"));

        // A press anywhere else takes it down.
        await Js.Run(page, "() => document.body.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }))");
        await Assertions.Expect(page.Locator(".sedna-tip")).Not.ToHaveClassAsync(new Regex("sedna-tip--visible"));
    }
}
