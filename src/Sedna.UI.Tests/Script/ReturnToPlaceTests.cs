using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The page column scrolls in a box the browser's history knows nothing of. Back and Forward put it where
/// the reader left it, also through the app's own <c>scrollPageTop</c>; any other navigation starts at the top.
/// </summary>
public class ReturnToPlaceTests : ScriptTestBase
{
    private const string Shell = """
        <div class="layout"><div class="content"><div class="page" id="page"><div id="body" style="height:3000px">First</div></div></div></div>
        <script>
          // A router as Blazor's: it changes the address, tells the app, and renders afterwards.
          window.render = (height) => { body.style.height = '10px'; requestAnimationFrame(() => { const next = body.cloneNode(); next.style.height = height + 'px'; body.replaceWith(next); }); };
          window.go = (url, height) => { history.pushState({ _index: 1 }, '', url); sednaUi.scrollPageTop(); render(height); };
          addEventListener('popstate', () => { sednaUi.scrollPageTop(); render(3000); });
        </script>
        """;

    private static Task<double> Top(IPage page) => page.EvaluateAsync<double>("() => page.scrollTop");

    [Fact]
    public async Task Back_and_forward_stand_where_the_reader_left_and_a_new_page_at_the_top()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Shell);
        await Js.Run(page, "() => { page.scrollTop = 900; go('/orders', 2500); }");
        await page.WaitForFunctionAsync("() => page.scrollHeight >= 2500");
        Assert.Equal(0, await Top(page));

        await Js.Run(page, "() => { page.scrollTop = 400; history.back(); }");
        await page.WaitForFunctionAsync("() => Math.abs(page.scrollTop - 900) < 2");
        await Js.Run(page, "() => history.forward()");
        await page.WaitForFunctionAsync("() => Math.abs(page.scrollTop - 400) < 2");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_reader_who_scrolls_after_going_back_is_left_alone_and_a_button_to_the_top_works()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Shell);
        await Js.Run(page, "() => { page.scrollTop = 900; go('/orders', 2500); }");
        await page.WaitForFunctionAsync("() => page.scrollHeight >= 2500");
        await Js.Run(page, "() => history.back()");
        await page.WaitForFunctionAsync("() => Math.abs(page.scrollTop - 900) < 2 && page.scrollHeight >= 3000");

        await page.Keyboard.PressAsync("Shift");
        await Js.Run(page, "() => sednaUi.scrollPageTop()");
        Assert.Equal(0, await Top(page));
        await Js.Run(page, "() => new Promise(r => { body.append('more'); requestAnimationFrame(() => requestAnimationFrame(r)); })");
        Assert.Equal(0, await Top(page));
    }

    [Fact]
    public async Task A_link_of_the_page_contents_writes_its_section_into_the_address_and_adds_no_entry()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <nav class="page-toc" data-spy aria-label="On this page"><a class="page-toc-link" id="toc" href="#two">Two</a></nav>
            <a id="plain" href="#one">One</a>
            <h2 id="one">One</h2><div style="height:2000px"></div><h2 id="two">Two</h2><div style="height:2000px"></div>
            """);
        await Js.Run(page, "() => { history.replaceState({ _index: 4 }, '', '/fixture.html?tab=a'); window.entries = history.length; }");
        await page.ClickAsync("#toc");
        Assert.Equal("?tab=a#two|4|true", await page.EvaluateAsync<string>("() => location.search + location.hash + '|' + history.state._index + '|' + (history.length === entries)"));
        await Js.Run(page, "() => { scrollTo(0, 0); plain.click(); }");
        Assert.Equal("#two", await page.EvaluateAsync<string>("() => location.hash"));
    }
}
