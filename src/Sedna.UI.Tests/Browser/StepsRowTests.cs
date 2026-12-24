using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A row of steps keeps its names whole in a narrow place: four or more stand under each other there, and beside
/// each other where there is room. Three stay a row.
/// </summary>
public class StepsRowTests : ScriptTestBase
{
    private static string Fixture(int width, int count, string dir) => $"""
        <div dir="{dir}" style="width:{width}px"><ol role="list" class="steps">{string.Concat(
            new[] { "Organisation", "Administrator", "Certificate", "Connection", "Confirmation" }.Take(count)
                .Select((name, i) => $"<li{(i == 0 ? " data-state=\"done\"" : i == 1 ? " aria-current=\"step\"" : "")}><span>{name}</span></li>"))}</ol></div>
        """;

    private const string Read = """
        () => {
          const ol = document.querySelector('.steps'), box = ol.getBoundingClientRect();
          const items = [...ol.children].map(li => {
            const r = document.createRange(); r.selectNodeContents(li.firstElementChild);
            return { top: li.getBoundingClientRect().top, lines: new Set([...r.getClientRects()].map(x => Math.round(x.top))).size, left: r.getBoundingClientRect().left, right: r.getBoundingClientRect().right };
          });
          return JSON.stringify({
            rows: new Set(items.map(i => Math.round(i.top))).size,
            broken: items.filter(i => i.lines > 1).length,
            outside: items.filter(i => i.left < box.left - 0.5 || i.right > box.right + 0.5).length,
            width: Math.round(box.width),
          });
        }
        """;

    [Theory]
    [InlineData(320, 5, "ltr", 5)]
    [InlineData(320, 5, "rtl", 5)]
    [InlineData(320, 4, "ltr", 4)]
    [InlineData(320, 3, "ltr", 1)]
    [InlineData(700, 5, "ltr", 1)]
    public async Task Every_name_is_whole_and_inside_the_row(int width, int count, string dir, int rows)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture(width, count, dir));
        Assert.Equal($"{{\"rows\":{rows},\"broken\":0,\"outside\":0,\"width\":{width}}}", await page.EvaluateAsync<string>(Read));
    }

    [Fact]
    public async Task A_stacked_connector_runs_from_the_marker_to_the_next_step()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture(320, 4, "ltr"));
        var off = await page.EvaluateAsync<double[]>("""
            () => [...document.querySelectorAll('.steps > li:not(:last-child)')].flatMap(li => {
              const line = getComputedStyle(li, '::after'), mark = getComputedStyle(li, '::before');
              return [parseFloat(line.top) - parseFloat(mark.height), parseFloat(line.top) + parseFloat(line.height) - li.offsetHeight];
            })
            """);
        Assert.Equal(6, off.Length);
        Assert.All(off, v => Assert.InRange(v, -1, 1));
    }
}
