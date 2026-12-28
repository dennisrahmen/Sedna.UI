using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// The frame's edges: a page has scroll shadows only while it scrolls, a button straight in the topbar
/// keeps its own height, a sign-in page has its legal links at the bottom of the window and a logo of
/// the app's size, and a row's title link takes a finger without showing a second line.
/// </summary>
public class FrameFaultTests : ScriptTestBase
{
    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_page_has_its_scroll_shadows_only_while_it_overflows(bool reduced)
    {
        var (page, _) = await OpenStyled("""
            <div class="content" style="width:600px; height:400px"><main class="page" id="page"><div id="fill" style="height:100px">Short</div><i id="shade" style="color:var(--shade-here)"></i></main></div>
            """);
        if (reduced) await page.EmulateMediaAsync(new() { ReducedMotion = Microsoft.Playwright.ReducedMotion.Reduce });
        async Task<double> Shade() => await ColourReader.Alpha(page,
            await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('shade')).color"));
        await Js.Frames(page);
        Assert.Equal(0, await Shade());

        await Js.Run(page, "() => document.getElementById('fill').style.height = '2000px'");
        await Js.Frames(page, 3);
        Assert.True(await Shade() > 0, "The page overflows and has no shadow.");

        await Js.Run(page, "() => document.getElementById('page').scrollTop = 900");
        await Js.Frames(page, 3);
        Assert.True(await Shade() > 0, "The page overflows and has no shadow.");

        await Js.Run(page, "() => document.getElementById('fill').style.height = '100px'");
        await Js.ScrollAtRest(page, "#page");
        await Js.Frames(page, 3);
        Assert.Equal(0, await Shade());
    }

    [BrowserFact]
    public async Task A_button_straight_in_the_topbar_keeps_its_height_and_stands_in_the_middle()
    {
        var (page, _) = await OpenStyled("""
            <header class="topbar" id="bar"><div class="topbar-spacer"></div>
              <button class="btn btn--icon" type="button" aria-label="Add" id="a"><i class="ri-add-line"></i></button></header>
            <button class="btn btn--icon" type="button" aria-label="Add" id="b"><i class="ri-add-line"></i></button>
            """);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const r = id => document.getElementById(id).getBoundingClientRect(), a = r('a'), bar = r('bar');
                    return [a.height, r('b').height, a.top - bar.top, bar.bottom - a.bottom, a.width, r('b').width]; }
            """);
        Assert.Equal(r[1], r[0], 0.5);
        Assert.Equal(r[5], r[4], 0.5);
        Assert.Equal(r[2], r[3], 1.5);
    }

    [BrowserFact]
    public async Task A_sign_in_page_keeps_its_legal_links_at_the_bottom_and_takes_a_wordmark()
    {
        var (page, _) = await OpenStyled("""
            <div class="auth-layout" id="layout" style="--auth-logo-height: 48px; --auth-logo-width: auto">
              <div class="auth-brand"><img id="logo" alt="Northwind Retail" src="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='300' height='100'%3E%3C/svg%3E" /></div>
              <div class="card auth-card" id="card"><div class="card-body">Sign in</div></div>
              <footer class="auth-foot auth-foot--page" id="foot"><a href="#">Legal notice</a><a href="#">Privacy</a></footer>
            </div>
            """);
        var r = await page.EvaluateAsync<double[]>("""
            async () => { const r = id => document.getElementById(id).getBoundingClientRect(); await document.getElementById('logo').decode();
                    const l = r('layout'), pad = parseFloat(getComputedStyle(document.getElementById('layout')).paddingBottom);
                    return [r('logo').width, r('logo').height, l.bottom - pad - r('foot').bottom, r('logo').top - l.top, r('foot').top - r('card').bottom]; }
            """);
        Assert.Equal(144, r[0], 0.5);
        Assert.Equal(48, r[1], 0.5);
        Assert.Equal(0, r[2], 0.5);
        Assert.True(Math.Abs(r[3] - r[4]) < 60, $"The card is not in the middle: {r[3]}px above it, {r[4]}px below.");
    }

    [BrowserFact]
    public async Task A_cut_title_link_takes_a_finger_and_shows_one_line()
    {
        var page = await Open("""
            <ul class="list" role="list" data-touch="large" style="width:260px"><li><span class="list-row"><span class="list-main" id="main">
              <a class="list-title" id="title" href="#t">A title that is far too long for the one line that this narrow row has for it</a>
              <span class="list-sub"><a href="#s" id="sub">Details</a></span></span></span></li></ul>
            """, head: StylesheetTag, hasTouch: true);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const t = document.getElementById('title'), b = t.getBoundingClientRect(), cs = getComputedStyle(t), x = b.left + 20;
                    let top = b.top, bottom = b.bottom;
                    while (document.elementFromPoint(x, top - 1) === t) top--;
                    while (document.elementFromPoint(x, bottom + 1) === t) bottom++;
                    const s = document.getElementById('sub').getBoundingClientRect();
                    return [t.clientHeight, parseFloat(cs.lineHeight), bottom - top, document.elementFromPoint(s.left + 5, s.top + s.height / 2)?.id === 'sub' ? 1 : 0]; }
            """);
        Assert.Equal(r[1], r[0], 1.0);
        Assert.True(r[2] >= 43, $"The title's link takes {r[2]}px.");
        Assert.Equal(1, r[3]);
    }
}
