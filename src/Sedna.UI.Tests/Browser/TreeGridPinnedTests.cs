using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A tree grid with <c>.table--sticky</c> and <c>.table--pin-start</c> in a scroller keeps its head
/// at the scroller's top and its tree column at the scroller's start, for child rows that were
/// hidden at first paint too, and opening a branch while the box is scrolled leaves both in place.
/// </summary>
public class TreeGridPinnedTests : ScriptTestBase
{
    private static string Row(int level, string? expanded, string value, bool hidden) =>
        $"""<tr aria-level="{level}"{(expanded is null ? "" : $" aria-expanded=\"{expanded}\"")} data-value="{value}"{(hidden ? " hidden" : "")}><td><span class="tree-toggle"></span>{value}</td>{string.Concat(Enumerable.Range(0, 6).Select(_ => "<td class=\"col-num\">12,345,678</td>"))}</tr>""";

    private static string Page() => $"""
        <div class="sedna-scroll sedna-scroll-x" id="box" style="--scroll-max: 200px; width: 420px" tabindex="0" role="group" aria-label="Cost by team">
          <table class="table table--sticky table--pin-start" role="treegrid" aria-label="Cost" style="min-inline-size: 56rem">
            <thead id="thead"><tr><th>Team</th>{string.Concat(Enumerable.Range(0, 6).Select(i => $"<th class=\"col-num\">Col {i}</th>"))}</tr></thead>
            <tbody>
              {Row(1, "false", "parent", false)}
              {Row(2, null, "child-a", true)}
              {Row(2, null, "child-b", true)}
              {string.Concat(Enumerable.Range(0, 20).Select(i => Row(1, null, $"row-{i}", false)))}
            </tbody>
          </table>
        </div>
        """;

    [Fact]
    public async Task The_head_and_the_tree_column_stay_in_view_for_child_rows_and_after_a_branch_opens()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Page());
        await Js.Run(page, "() => { document.querySelector('[data-value=parent] .tree-toggle').click(); }");
        await Js.Frames(page, 3);
        await Js.Run(page, "() => { const b = document.getElementById('box'); b.scrollTop = 40; b.scrollLeft = 160; }");
        await Js.Frames(page, 3);
        var r = await page.EvaluateAsync<double[]>("""
            () => {
              const box = document.getElementById('box').getBoundingClientRect();
              const head = document.getElementById('thead').getBoundingClientRect();
              const child = document.querySelector('[data-value=child-a] > td').getBoundingClientRect();
              const hidden = document.querySelector('[data-value=child-a]').hidden ? 1 : 0;
              return [head.top - box.top, child.left - box.left, hidden, child.bottom > head.bottom ? 1 : 0];
            }
            """);
        Assert.Equal(0, r[2]);
        Assert.InRange(r[0], -1, 1);
        Assert.InRange(r[1], -1, 1);
    }
}
