using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// <c>.layout--flow</c>: on a phone the document scrolls and the topbar sticks; on a
/// desktop the frame keeps its one scroller.
/// </summary>
public class FlowLayoutTests : ScriptTestBase
{
    private const string Shell = """
        <div class="layout layout--flow" id="layout">
            <div class="content">
                <header class="topbar" id="topbar"><span class="topbar-spacer"></span></header>
                <div class="page" id="page">
                    <div class="card"><div class="card-body" style="height: 3000px">Long</div></div>
                </div>
            </div>
        </div>
        """;

    [BrowserFact]
    public async Task On_a_phone_the_document_scrolls_and_the_topbar_sticks()
    {
        var (page, _) = await OpenStyled(Shell);
        await page.SetViewportSizeAsync(375, 700);

        Assert.True(await page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollHeight > window.innerHeight"),
            "The document did not grow with its content.");
        Assert.Equal("visible", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('page')).overflowY"));
        Assert.Equal("sticky", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('topbar')).position"));

        await Js.Run(page, "() => window.scrollTo(0, 400)");
        var top = await page.EvaluateAsync<double>("() => document.getElementById('topbar').getBoundingClientRect().top");
        Assert.True(Math.Abs(top) < 1, $"The topbar scrolled away: top {top}.");
    }

    [BrowserTheory]
    [InlineData("")]
    [InlineData("bottombar--card")]
    [InlineData("bottombar--tint")]
    [InlineData("bottombar--labels")]
    public async Task A_bar_that_hides_leaves_the_page_its_height_and_is_back_at_the_end(string look)
    {
        var (page, errors) = await OpenStyled($$"""
            <div class="layout layout--flow"><div class="content">
              <header class="topbar"></header>
              <div class="page"><div class="card"><div class="card-body" style="height: 3000px">Long</div></div></div>
              <nav class="bottombar {{look}}" id="bar" aria-label="Main" data-hide-on-scroll style="--safe-block-end: 20px">
                <div class="bottombar-items"><a class="bottombar-item" href="#o" aria-current="page"><span class="bottombar-icon"><i class="ri-inbox-line"></i></span><span class="bottombar-label">Orders</span></a></div>
              </nav></div></div>
            """);
        await page.EmulateMediaAsync(new() { ReducedMotion = Microsoft.Playwright.ReducedMotion.Reduce });
        await page.SetViewportSizeAsync(375, 700);
        const string height = "() => document.documentElement.scrollHeight";
        const string itemsTop = "() => window.innerHeight - document.querySelector('.bottombar-items').getBoundingClientRect().top";
        const string left = "() => window.innerHeight - document.getElementById('bar').getBoundingClientRect().top";
        var before = await page.EvaluateAsync<double>(height);
        var whole = await page.EvaluateAsync<double>(left);

        await Js.Run(page, "() => window.scrollTo(0, 400)");
        await page.WaitForFunctionAsync("() => document.getElementById('bar').hasAttribute('data-away')");
        await Js.Settle(page);
        Assert.Equal(before, await page.EvaluateAsync<double>(height));
        var rest = await page.EvaluateAsync<double>(left);
        Assert.True(rest >= 19.5 && rest < whole - 30, $"{rest}px of the bar's {whole}px are left on screen.");
        Assert.Equal("0", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.bottombar-items')).opacity"));

        await Js.Run(page, "() => window.scrollTo(0, document.documentElement.scrollHeight)");
        await page.WaitForFunctionAsync("() => !document.getElementById('bar').hasAttribute('data-away')");
        await Js.Settle(page);
        Assert.Equal(before, await page.EvaluateAsync<double>(height));
        Assert.Equal(whole, await page.EvaluateAsync<double>(left), 0.5);
        Assert.True(await page.EvaluateAsync<double>(itemsTop) > 30, "The items are not back at the end of the page.");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task On_a_desktop_the_page_is_still_the_scroller()
    {
        var (page, _) = await OpenStyled(Shell);
        await page.SetViewportSizeAsync(1280, 700);

        Assert.False(await page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollHeight > window.innerHeight"),
            "The document scrolls on a desktop.");
        Assert.Equal("auto", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('page')).overflowY"));
    }
}
