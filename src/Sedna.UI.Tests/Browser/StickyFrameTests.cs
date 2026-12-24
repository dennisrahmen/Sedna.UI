using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// The two list-page needs of a sticky toolbar and head: a frame that is a scroller only when its
/// table is wider than the room, and a toolbar that shrinks to what the app keeps while it is stuck,
/// on a narrow screen, without moving the rows under it.
/// </summary>
public class StickyFrameTests : ScriptTestBase
{
    private static string Rows(int count, int columns = 6) => string.Concat(Enumerable.Range(0, count).Select(i =>
        $"""<tr><td>ORD-{i}</td>{string.Concat(Enumerable.Range(0, columns).Select(_ => "<td>Waiting on stock</td>"))}</tr>"""));

    private static string Frame(string content, int width) => $"""
        <div class="layout" style="height:500px; width:{width}px"><div class="content">
          <main class="page" id="scroller">{content}</main></div></div>
        """;

    private static string Table(string wrapper, string min, int columns = 6) => $"""
        <div class="{wrapper}" id="frame" tabindex="0" role="group" aria-label="Orders">
          <table class="table table--sticky" id="table" style="min-inline-size: {min}">
            <thead id="thead"><tr><th>Order</th>{string.Concat(Enumerable.Range(0, columns).Select(i => $"<th>Col {i}</th>"))}</tr></thead>
            <tbody>{Rows(40, columns)}</tbody></table></div>
        """;

    [BrowserFact]
    public async Task A_fit_frame_is_a_scroller_only_while_its_table_is_wider_than_it()
    {
        var (page, _) = await OpenStyled(Frame(Table("sedna-scroll-fit", "20rem"), 900));
        await Js.Frames(page, 3);
        var fits = await page.EvaluateAsync<string[]>("() => { const f = document.getElementById('frame'); return [getComputedStyle(f).overflowX, String(f.hasAttribute('data-scroll-fit'))]; }");
        Assert.Equal(["visible", "false"], fits);

        // While it fits, the head sticks to the page.
        await Js.Run(page, "() => { document.getElementById('scroller').scrollTop = 300; }");
        await Js.Frames(page, 3);
        var stuck = await page.EvaluateAsync<double>("() => document.getElementById('thead').getBoundingClientRect().top - document.getElementById('scroller').getBoundingClientRect().top");
        Assert.InRange(stuck, -1, 1);

        await Js.Run(page, "() => { document.getElementById('table').style.minInlineSize = '70rem'; }");
        await page.WaitForFunctionAsync("() => document.getElementById('frame').hasAttribute('data-scroll-fit')");
        var over = await page.EvaluateAsync<string[]>("() => { const f = document.getElementById('frame'); const c = getComputedStyle(f); return [c.overflowX, c.overflowY, String(f.getBoundingClientRect().height <= parseFloat(c.maxHeight) + 0.5 && c.maxHeight !== 'none')]; }");
        Assert.Equal(["auto", "auto", "true"], over);

        await Js.Run(page, "() => { document.getElementById('table').style.minInlineSize = '20rem'; }");
        await page.WaitForFunctionAsync("() => !document.getElementById('frame').hasAttribute('data-scroll-fit')");
    }

    [BrowserFact]
    public async Task A_compact_toolbar_keeps_what_is_marked_while_stuck_and_the_rows_stay_where_they_are()
    {
        var bar = """
            <div class="toolbar toolbar--sticky toolbar--compact" id="bar">
              <div class="toolbar-filters">
                <input class="form-input toolbar-input toolbar-keep" type="search" aria-label="Search" id="keep">
                <select class="form-select toolbar-input" aria-label="Reason" id="drop"><option>Any reason</option></select>
                <select class="form-select toolbar-input" aria-label="Region"><option>Any region</option></select>
              </div>
              <div class="toolbar-actions"><button class="btn" type="button" id="action">Export</button></div>
            </div>
            """;
        var (page, _) = await OpenStyled(Frame(bar + Table("card", "16rem", 1), 375));
        // The state is for a screen narrower than 40rem. The table fits beside a scrollbar that takes
        // room: in a frame it overflows, the head would pin to the frame.
        await page.SetViewportSizeAsync(375, 700);
        await Js.Frames(page, 3);
        const string Read = """
            () => {
              const s = document.getElementById('scroller');
              const row = document.querySelector('#table tbody tr:nth-child(5)');
              const b = document.getElementById('bar');
              return [row.getBoundingClientRect().top + s.scrollTop, b.getBoundingClientRect().height, b.hasAttribute('data-stuck') ? 1 : 0,
                getComputedStyle(document.getElementById('drop')).display === 'none' ? 1 : 0,
                getComputedStyle(document.getElementById('keep')).display === 'none' ? 1 : 0,
                document.getElementById('thead').getBoundingClientRect().top - s.getBoundingClientRect().top];
            }
            """;
        var rest = await page.EvaluateAsync<double[]>(Read);
        Assert.Equal(0, rest[2]);
        Assert.Equal(0, rest[3]);

        await Js.Run(page, "() => { document.getElementById('scroller').scrollTop = 400; }");
        await page.WaitForFunctionAsync("() => document.getElementById('bar').hasAttribute('data-stuck')");
        await Js.Frames(page, 3);
        var stuck = await page.EvaluateAsync<double[]>(Read);
        Assert.Equal(1, stuck[3]);
        Assert.Equal(0, stuck[4]);
        Assert.True(stuck[1] < rest[1], "The toolbar did not shrink while stuck.");
        // The rows keep their place in the page: what the toolbar gave up is in its margin.
        Assert.Equal(rest[0], stuck[0], 1);
        // And the head pins at the shrunk toolbar's foot.
        var pad = await page.EvaluateAsync<double>("() => parseFloat(getComputedStyle(document.getElementById('bar')).getPropertyValue('--toolbar-sticky-pad'))");
        Assert.Equal(stuck[1] + 2 * pad, stuck[5], 1.5);

        await Js.Run(page, "() => { document.getElementById('scroller').scrollTop = 0; }");
        await page.WaitForFunctionAsync("() => !document.getElementById('bar').hasAttribute('data-stuck')");
        Assert.Equal(rest[1], (await page.EvaluateAsync<double[]>(Read))[1], 1);
    }
}
