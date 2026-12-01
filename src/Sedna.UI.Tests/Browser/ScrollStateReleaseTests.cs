using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A state drawn from how far a scroller has scrolled — the folded page head, the back-to-top
/// button, the contents' faded ends — is released when the content shrinks until nothing
/// scrolls any more: a scroll-driven animation that had finished must not keep its last frame
/// once its timeline is gone.
/// </summary>
/// <remarks>
/// WebKit keeps a length-ranged animation at its last progress when its scroller stops
/// overflowing (its timeline reports no time and the animation still runs), so the head and
/// the button are asserted in Chromium only; the contents' percentage range is released in both.
/// </remarks>
public class ScrollStateReleaseTests : ScriptTestBase
{
    private static string Rows(int n) => string.Concat(Enumerable.Range(1, n).Select(i => $"<p class=\"row\">Row {i}</p>"));

    private const string Shrink = "() => { document.querySelectorAll('#box .row').forEach((r, i) => { if (i > 1) r.remove(); }); }";

    [Fact]
    public async Task A_folded_page_head_unfolds_when_the_page_no_longer_scrolls()
    {
        if (NoBrowser || BrowserEngine.IsWebKit) return;
        var (page, _) = await OpenStyled($"""
            <div class="sedna-scroll" id="box" style="height:400px">
              <div class="page-head page-head--collapse" id="head"><div class="page-head-text"><h1>Orders</h1><p id="lede">Everything placed this week.</p></div></div>
              {Rows(60)}
            </div>
            """);
        if (await page.EvaluateAsync<bool>( "() => !CSS.supports('animation-timeline: scroll()')")) return;

        await Js.Run(page, "() => { document.getElementById('box').scrollTop = 9999; }");
        await Js.Frames(page);
        Assert.Equal("hidden", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('lede')).visibility"));

        await Js.Run(page, Shrink);
        await Js.Frames(page);
        Assert.Equal("visible", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('lede')).visibility"));
        Assert.Equal("1", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('lede')).opacity"));
        Assert.Equal("0px", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('head')).paddingBlockStart"));
    }

    [Fact]
    public async Task Back_to_top_goes_away_when_the_page_no_longer_scrolls()
    {
        if (NoBrowser || BrowserEngine.IsWebKit) return;
        var (page, _) = await OpenStyled($"""
            <div class="sedna-scroll" id="box" style="height:400px">
              {Rows(60)}
              <a class="back-to-top" id="top-btn" href="#top" aria-label="Back to top" style="--back-to-top-after: 200px"><i class="ri-arrow-up-line"></i></a>
            </div>
            """);
        if (await page.EvaluateAsync<bool>( "() => !CSS.supports('animation-timeline: scroll()')")) return;

        await Js.Run(page, "() => { document.getElementById('box').scrollTop = 9999; }");
        await Js.Frames(page);
        Assert.Equal("visible", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('top-btn')).visibility"));

        await Js.Run(page, Shrink);
        await Js.Frames(page);
        Assert.Equal("hidden", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('top-btn')).visibility"));
    }

    [Fact]
    public async Task The_contents_fade_ends_when_the_nav_no_longer_scrolls()
    {
        if (NoBrowser) return;
        var items = string.Concat(Enumerable.Range(0, 40).Select(i => $"<li><a class=\"page-toc-link\" href=\"#s{i}\">Section {i}</a></li>"));
        var (page, _) = await OpenStyled($"""
            <div class="sedna-scroll" id="box" style="height:400px">
              <div class="sedna-split sedna-split--sm sedna-split--stack-sm sedna-split--sticky">
                <article><div style="height:3000px"></div></article>
                <aside class="sedna-split-aside"><nav class="page-toc" id="toc" style="--page-toc-max: 300px" aria-label="On this page"><ol class="page-toc-list">{items}</ol></nav></aside>
              </div>
            </div>
            """);
        if (await page.EvaluateAsync<bool>( "() => !CSS.supports('animation-timeline: scroll()')")) return;

        await Js.Run(page, "() => { document.getElementById('toc').scrollTop = 9999; }");
        await Js.Frames(page);
        Assert.NotEqual("0px", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('toc')).getPropertyValue('--page-toc-fade-start')"));

        await Js.Run(page, "() => { const t = document.getElementById('toc'); t.style.setProperty('--page-toc-max', '99999px'); }");
        await Js.Frames(page);
        Assert.Equal("0px", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('toc')).getPropertyValue('--page-toc-fade-start')"));
        Assert.Equal("0px", await page.EvaluateAsync<string>( "() => getComputedStyle(document.getElementById('toc')).getPropertyValue('--page-toc-fade-end')"));
    }
}
