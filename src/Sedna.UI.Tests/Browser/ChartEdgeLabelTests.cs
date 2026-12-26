using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// Every label under a chart is whole inside the drawing and clear of the next: the first and the last
/// category of a column, and the first and the last number of a scale.
/// </summary>
public class ChartEdgeLabelTests : ScriptTestBase
{
    private static string Chart(string type, IEnumerable<(string Label, int Value)> rows, string extra) => $"""
        <div class="chart" id="c" data-chart="{type}" {extra} data-chart-eager aria-label="Growth">
          <table class="chart-data" data-chart-data><thead><tr><th>Day</th><th>Notes</th><th>Tasks</th></tr></thead><tbody>
          {string.Concat(rows.Select(r => $"<tr><th>{r.Label}</th><td>{r.Value}</td><td>{r.Value / 2}</td></tr>"))}
          </tbody></table>
          <div class="chart-plot"></div>
        </div>
        """;

    private static IEnumerable<(string, int)> Days(int n) => Enumerable.Range(0, n)
        .Select(i => (new DateTime(2026, 11, 26).AddDays(i).ToString("dd.MM", System.Globalization.CultureInfo.InvariantCulture), 10 + i));

    public static TheoryData<string, string, int, string> Cases()
    {
        var data = new TheoryData<string, string, int, string>();
        foreach (var dir in new[] { "ltr", "rtl" })
            foreach (var width in new[] { 300, 343, 420, 560, 731, 900 })
            {
                data.Add("column", "days", width, dir);
                data.Add("column", "names", width, dir);
                data.Add("line", "names", width, dir);
                data.Add("bar", "wide numbers", width, dir);
            }
        return data;
    }

    [BrowserTheory]
    [MemberData(nameof(Cases))]
    public async Task Every_label_is_whole_and_clear_of_the_next(string type, string what, int width, string dir)
    {
        var rows = what switch
        {
            "days" => Days(31),
            "names" => new[] { ("Northern", 12), ("Eastern", 9), ("Southern", 14), ("Western", 7), ("Everywhere", 11) },
            _ => new[] { ("A", -1_500_000), ("B", 2_400_000) },
        };
        var (page, _) = await OpenStyled($"""<div dir="{dir}" style="width:{width}px">{Chart(type, rows, type == "line" ? "" : "data-chart-stack")}</div>""");
        await page.WaitForFunctionAsync("() => document.querySelector('#c .chart-svg .chart-marks')");
        await Js.Settle(page);
        var wrong = await page.EvaluateAsync<string[]>("""
            () => {
              const svg = document.querySelector('#c .chart-svg').getBoundingClientRect(), out = [];
              const all = [...document.querySelectorAll('#c .chart-tick')].map(e => ({ t: e.textContent, r: e.getBoundingClientRect() }));
              for (const { t, r } of all) if (r.left < svg.left - 1 || r.right > svg.right + 1) out.push(`${t} runs out: ${r.left - svg.left} to ${r.right - svg.left} of ${svg.width}`);
              const foot = all.filter(a => Math.abs(a.r.top - Math.max(...all.map(b => b.r.top))) < 1).sort((a, b) => a.r.left - b.r.left);
              foot.forEach((a, i) => { if (i && a.r.left < foot[i - 1].r.right + 2) out.push(`${foot[i - 1].t} touches ${a.t}`); });
              if (foot.length < 2) out.push('only one label');
              return out;
            }
            """);
        Assert.True(wrong.Length == 0, string.Join("; ", wrong));
    }
}
