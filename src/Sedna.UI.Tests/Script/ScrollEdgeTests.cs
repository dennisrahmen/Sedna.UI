using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The scroll-edge marks a pinned table column reads where the engine has no
/// <c>scroll-state()</c> query.
/// </summary>
public class ScrollEdgeTests : ScriptTestBase
{
    private const string Wide = """
        <div class="sedna-scroll-x" id="s" style="width:200px">
            <table class="table table--pin-end" style="min-width:600px">
                <thead><tr><th>A</th><th>B</th><th>C</th></tr></thead>
                <tbody><tr><td>1</td><td>2</td><td>3</td></tr></tbody>
            </table>
        </div>
        """;

    private const string Fits = """
        <div class="sedna-scroll-x" id="s" style="width:600px">
            <table class="table table--pin-end" style="width:300px">
                <thead><tr><th>A</th><th>B</th></tr></thead>
                <tbody><tr><td>1</td><td>2</td></tr></tbody>
            </table>
        </div>
        """;

    private static Task<string[]> Marks(Microsoft.Playwright.IPage page) =>
        page.EvaluateAsync<string[]>("""
            () => ['data-scroll-start', 'data-scroll-end']
                .filter(a => document.getElementById('s').hasAttribute(a))
            """);

    [Fact]
    public async Task A_scroller_that_fits_is_at_both_edges()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fits);
        await page.WaitForFunctionAsync("() => document.getElementById('s').hasAttribute('data-scroll-end')");
        Assert.Equal(["data-scroll-start", "data-scroll-end"], await Marks(page));
    }

    [Fact]
    public async Task The_marks_follow_the_scroll()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Wide);
        await page.WaitForFunctionAsync("() => document.getElementById('s').hasAttribute('data-scroll-start')");
        Assert.Equal(["data-scroll-start"], await Marks(page));

        await Js.Run(page, "() => { document.getElementById('s').scrollLeft = 100; }");
        await page.WaitForFunctionAsync("() => !document.getElementById('s').hasAttribute('data-scroll-start')");
        Assert.Empty(await Marks(page));

        await Js.Run(page, "() => { const s = document.getElementById('s'); s.scrollLeft = s.scrollWidth; }");
        await page.WaitForFunctionAsync("() => document.getElementById('s').hasAttribute('data-scroll-end')");
        Assert.Equal(["data-scroll-end"], await Marks(page));
    }

    [Fact]
    public async Task A_scroller_rendered_later_is_marked_too()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<div id=\"host\"></div>");
        await Js.Run(page, $$"""
            () => { document.getElementById('host').innerHTML = `{{Fits}}`; }
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('s').hasAttribute('data-scroll-end')");
    }

    [Fact]
    public async Task A_scroller_that_stops_overflowing_when_its_container_narrows_or_widens_is_marked_again()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div id="shell" style="width:200px">
              <div class="sedna-scroll-x" id="s"><table class="table" style="width:400px"><tbody><tr><td>1</td></tr></tbody></table></div>
            </div>
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('s').hasAttribute('data-scroll-start')");
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('s').hasAttribute('data-scroll-end')"));

        // Wide enough for the table: nothing scrolls, so it is at both edges.
        await Js.Run(page, "() => { document.getElementById('shell').style.width = '600px'; }");
        await page.WaitForFunctionAsync("() => document.getElementById('s').hasAttribute('data-scroll-end')");

        await Js.Run(page, "() => { document.getElementById('shell').style.width = '200px'; }");
        await page.WaitForFunctionAsync("() => !document.getElementById('s').hasAttribute('data-scroll-end')");
    }

    [Fact]
    public async Task Rows_added_to_a_scroller_that_is_already_there_are_measured()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="sedna-scroll-x" id="s" style="width:200px"><table class="table" id="t"><tbody id="b"><tr><td>1</td></tr></tbody></table></div>
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('s').hasAttribute('data-scroll-end')");

        await Js.Run(page, "() => { const b = document.getElementById('b'); const tr = document.createElement('tr'); tr.innerHTML = '<td><div style=\"width:600px\">wide</div></td>'; b.append(tr); }");
        await page.WaitForFunctionAsync("() => !document.getElementById('s').hasAttribute('data-scroll-end')");
    }
}
