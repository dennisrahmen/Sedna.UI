using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// The frame's edges: a page has scroll shadows only while it scrolls, a button straight in the topbar
/// keeps its own height, a sign-in page has its legal links at the bottom of the window and a logo of
/// the app's size, and a row's title link takes a finger without showing a second line.
/// </summary>
public class FrameFaultTests : ScriptTestBase
{
    /// <summary>How far the shadow at the top and the one at the bottom reach, in px, where they are drawn.</summary>
    private const string Edges = """
        ([id, pseudo]) => getComputedStyle(document.getElementById(id), pseudo).backgroundSize.split(',').map(s => parseFloat(s.trim().split(' ')[1]))
        """;

    private static Task<double[]> Shades(Microsoft.Playwright.IPage page, string id, string? pseudo) =>
        page.EvaluateAsync<double[]>(Edges, new[] { id, pseudo });

    /// <summary>A panel has slid in. <c>Js.Settle</c> would finish the scroll-driven animations with it.</summary>
    private static Task Arrived(Microsoft.Playwright.IPage page) => page.WaitForFunctionAsync(
        "() => document.getAnimations().every(a => a.timeline !== document.timeline || a.playState !== 'running')");

    /// <summary>
    /// A scroller that holds more than it shows has a shadow at each edge with something behind it, and exactly
    /// none at an end it stands at. In a page, a dialog and a drawer it lies over the content.
    /// </summary>
    [BrowserTheory]
    [InlineData("<div class='content' id='holder' style='width:600px; height:400px'><main class='page' id='box'>{0}</main></div>", true, false)]
    [InlineData("<div class='content' id='holder' style='width:600px; height:400px'><main class='page' id='box'>{0}</main></div>", true, true)]
    [InlineData("<div class='bare-layout' id='holder' style='height:400px'><main class='page' id='box'>{0}</main></div>", true, false)]
    [InlineData("<dialog class='modal' id='holder' open style='height:400px'><div class='modal-body' id='box'>{0}</div></dialog>", true, false)]
    [InlineData("<dialog class='modal' id='holder' open style='height:400px'><form><div class='modal-body' id='box' style='max-height:300px'>{0}</div></form></dialog>", true, false)]
    [InlineData("<dialog class='drawer' id='holder' open style='height:400px'><div class='drawer-body' id='box'>{0}</div></dialog>", true, false)]
    [InlineData("<div class='sedna-scroll' id='box' style='--scroll-max:300px'>{0}</div>", false, false)]
    [InlineData("<div class='sedna-scroll' id='box' style='--scroll-max:300px'>{0}</div>", false, true)]
    [InlineData("<nav class='sidebar' style='height:400px'><div class='nav-scroll' id='box'>{0}</div></nav>", false, false)]
    public async Task A_scroller_has_a_shadow_only_where_more_is_behind_the_edge(string markup, bool over, bool reduced)
    {
        var (page, _) = await OpenStyled(markup.Replace("{0}", "<div id='fill' style='height:100px; flex:none'>Short</div>", StringComparison.Ordinal));
        if (reduced) await page.EmulateMediaAsync(new() { ReducedMotion = Microsoft.Playwright.ReducedMotion.Reduce });
        var id = over ? "holder" : "box";
        var pseudo = over ? "::after" : null;
        async Task Is(bool top, bool bottom)
        {
            await Js.ScrollAtRest(page, "#box");
            await Js.Frames(page, 3);
            var edges = await Shades(page, id, pseudo);
            // A panel that slides in has its timeline a few frames after it has come to rest.
            for (var i = 0; i < 20 && (edges[0] > 5 != top || edges[1] > 5 != bottom); i++)
            {
                await Js.Frames(page, 3);
                edges = await Shades(page, id, pseudo);
            }
            Assert.Equal(top ? 10 : 0, edges[0], 0.01);
            Assert.Equal(bottom ? 10 : 0, edges[1], 0.01);
        }
        // At rest: WebKit gives a timeline that turns active while its panel slides in no progress until a scroll.
        await Arrived(page);
        await Is(false, false);

        await Js.Run(page, "() => document.getElementById('fill').style.height = '2000px'");
        await Is(false, true);
        await Js.Run(page, "() => document.getElementById('box').scrollTop = 700");
        await Is(true, true);
        await Js.Run(page, "() => document.getElementById('box').scrollTop = 99999");
        await Is(true, false);
        await Js.Run(page, "() => document.getElementById('fill').style.height = '100px'");
        await Is(false, false);
    }

    /// <summary>The shadow of a page, a dialog and a drawer is where the scroller is, over an opaque card and under a sticky head.</summary>
    [BrowserTheory]
    [InlineData("<div class='content' style='width:600px; height:400px'><div style='height:40px'>Head</div><main class='page' id='box'>{0}</main></div>")]
    [InlineData("<dialog class='modal' open style='height:400px'><div class='modal-header'>Head</div><div class='modal-body' id='box'>{0}</div><div class='modal-footer'>Foot</div></dialog>")]
    [InlineData("<dialog class='drawer' open style='height:400px'><div class='drawer-header'>Head</div><div class='drawer-body' id='box'>{0}</div></dialog>")]
    public async Task The_shadow_lies_over_an_opaque_card_at_the_scrollers_own_edge(string markup)
    {
        var (page, _) = await OpenStyled(markup.Replace("{0}", "<div id='fill' style='height:2000px; flex:none; background:white'></div>", StringComparison.Ordinal));
        await Arrived(page);
        await Js.Run(page, "() => { document.documentElement.style.setProperty('--scroll-shade', 'black'); document.getElementById('box').scrollTop = 700; }");
        await Js.ScrollAtRest(page, "#box");
        await Js.Frames(page, 3);
        var box = await page.EvaluateAsync<float[]>("() => { const b = document.getElementById('box'), r = b.getBoundingClientRect(), f = document.getElementById('fill').getBoundingClientRect(); return [f.left + f.width / 2, r.top, r.top + b.clientHeight]; }");
        var shot = Ink.Png.Decode(await page.ScreenshotAsync(new() { Scale = Microsoft.Playwright.ScreenshotScale.Css }));
        int At(float y) => shot.Pixel((int)box[0], (int)y).R;
        var (dark, middle, foot) = (At(box[1] + 1), At((box[1] + box[2]) / 2), At(box[2] - 2));
        Assert.InRange(middle, 254, 255);
        Assert.InRange(dark, 0, 60);
        Assert.InRange(foot, 0, 60);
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
                    return [t.clientHeight - parseFloat(cs.paddingBottom), parseFloat(cs.lineHeight), bottom - top, document.elementFromPoint(s.left + 5, s.top + s.height / 2)?.id === 'sub' ? 1 : 0]; }
            """);
        Assert.Equal(r[1], r[0], 1.0);
        Assert.True(r[2] >= 43, $"The title's link takes {r[2]}px.");
        Assert.Equal(1, r[3]);
    }
}
