using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A pinned group row of a <c>.table--sticky</c> sits directly under the head however tall the head
/// is — a head cell that wraps, a filter row — and is opaque where it pins, so a second pinned row
/// never shows through the first.
/// </summary>
public class StickyGroupRowTests : ScriptTestBase
{
    private static string Body() => string.Concat(Enumerable.Range(0, 4).Select(g =>
        $"""<tr class="tr-group"><th colspan="2" scope="rowgroup"><div class="tr-group-body">Group {g}</div></th></tr>"""
        + string.Concat(Enumerable.Range(0, 12).Select(i => $"<tr><td>ORD-{g}{i}</td><td>Waiting on stock</td></tr>"))));

    private static string Page(string head) => $"""
        <div class="layout" style="height:420px; width:420px"><div class="content">
          <main class="page" id="scroller"><div class="card"><table class="table table--sticky" id="table">
            <thead id="thead">{head}</thead><tbody>{Body()}</tbody></table></div></main>
        </div></div>
        """;

    private static readonly string[] Heads =
    [
        "<tr><th>Order</th><th>Assigned to someone responsible for the order</th></tr>",
        "<tr><th>Order</th><th>Reason</th></tr><tr class=\"tr-filter\"><th><input class=\"form-input form-input--sm\" aria-label=\"Order\"></th><th><input class=\"form-input form-input--sm\" aria-label=\"Reason\"></th></tr>",
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task The_pinned_group_row_starts_where_the_head_ends_and_is_opaque(int head)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Page(Heads[head]));
        await Js.Run(page, "() => { document.getElementById('scroller').scrollTop = 300; }");
        await Js.Frames(page, 3);
        var r = await page.EvaluateAsync<double[]>("""
            () => {
              const head = document.getElementById('thead').getBoundingClientRect();
              const rows = [...document.querySelectorAll('.tr-group > th')].map(e => e.getBoundingClientRect());
              const pinned = rows.filter(r => r.top <= head.bottom + 2 && r.bottom > head.bottom - 2);
              const bg = getComputedStyle(document.querySelector('.tr-group > th')).backgroundColor;
              const alpha = bg.startsWith('rgba') ? parseFloat(bg.split(',')[3]) : 1;
              return [pinned.length ? pinned[0].top - head.bottom : -99, alpha, head.height];
            }
            """);
        Assert.True(r[2] > 40, "The head did not take more than a line.");
        Assert.InRange(r[0], -1.5, -0.5);
        Assert.Equal(1, r[1]);
    }
}
