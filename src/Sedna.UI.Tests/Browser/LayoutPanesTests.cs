using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>.full-layout--panes</c>: two or three cards side by side, each as tall as the window leaves and
/// scrolling on its own; stacked at their own height in a narrow layout, where the layout scrolls, or the
/// document under <c>.layout--flow</c>; and whole on paper.
/// </summary>
public class LayoutPanesTests : ScriptTestBase
{
    private static string Card(string id) => $"""
        <section class="card card--fill" id="{id}"><div class="card-head" id="{id}-head"><h2 id="{id}-title">Pane</h2></div>
          <div class="card-body" id="{id}-body" tabindex="0" role="group" aria-labelledby="{id}-title"><div style="block-size: 1500px">Text</div><a href="#" id="{id}-end">End</a></div></section>
        """;

    private static string Shell(string panes, string classes = "", string style = "", string layout = "") => $"""
        <div class="layout {layout}" id="layout"><div class="content">
          <header class="topbar" id="topbar"><span class="topbar-spacer"></span></header>
          <main class="full-layout full-layout--panes" id="full">
            <div class="page-head" id="head"><div class="page-head-text"><h1>Return policy</h1></div></div>
            <div class="layout-panes {classes}" id="panes" style="{style}">{panes}</div>
          </main></div></div>
        """;

    private static readonly string Two = Card("a") + Card("b");
    private static readonly string Three = Two + Card("c");
    private static readonly string Halves = Card("a") + $"""<div class="layout-panes-stack" id="stack">{Card("b")}{Card("c")}</div>""";

    private async Task<IPage> Open(string body, int width, int height = 800, string dir = "ltr")
    {
        var (page, _) = await OpenStyled(body);
        await page.SetViewportSizeAsync(width, height);
        await Js.Run(page, "dir => { document.documentElement.dir = dir; }", dir);
        await Js.Settle(page);
        return page;
    }

    private record Box(double X, double Y, double W, double H, double Scroll)
    {
        public double Right => X + W;
        public double Bottom => Y + H;
    }

    private static async Task<Box> At(IPage page, string id)
    {
        var r = await page.EvaluateAsync<double[]>(
            "id => { const e = document.getElementById(id), b = e.getBoundingClientRect(); return [b.left, b.top, b.width, b.height, /auto|scroll/.test(getComputedStyle(e).overflowY) ? e.scrollHeight - e.clientHeight : 0]; }", id);
        return new(r[0], r[1], r[2], r[3], r[4]);
    }

    private static void Same(double expected, double actual, string what) =>
        Assert.True(Math.Abs(expected - actual) < 1, $"{what}: {actual:0.0}px, not {expected:0.0}px.");

    private static Task<double> Token(IPage page, string name) => page.EvaluateAsync<double>(
        "name => { const p = document.createElement('div'); p.style.cssText = `position:absolute;inline-size:var(${name})`; document.getElementById('full').append(p); const w = p.getBoundingClientRect().width; p.remove(); return w; }", name);

    public static TheoryData<string, string, string> Environments() => new()
    {
        { "ltr", "", "" }, { "rtl", "", "" }, { "ltr", "compact", "" }, { "ltr", "touch", "" }, { "ltr", "", "125%" },
    };

    [Theory]
    [MemberData(nameof(Environments))]
    public async Task Panes_fill_the_window_and_scroll_on_their_own(string dir, string density, string root)
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Three), 1500, dir: dir);
        await Js.Run(page, "([density, root]) => { const h = document.documentElement; if (density) h.dataset.density = density; h.style.fontSize = root; }", new[] { density, root });
        await Js.Settle(page);

        var (a, b, c, full, head) = (await At(page, "a"), await At(page, "b"), await At(page, "c"), await At(page, "full"), await At(page, "head"));
        var (pad, gap) = (await Token(page, "--page-pad"), await Token(page, "--page-rhythm"));
        Same(a.Y, b.Y, "The second pane's top");
        Same(a.H, b.H, "The second pane's height");
        Same(a.H, c.H, "The third pane's height");
        Same(a.W, b.W, "The second pane's width");
        Same(800 - pad, a.Bottom, "The panes' foot");
        Same(full.Y + pad, head.Y, "The page head's top");
        Assert.True(a.Y > head.Bottom, "The panes touch the page head.");
        var (first, last) = dir == "rtl" ? (c, a) : (a, c);
        Same(pad, first.X, "The first edge");
        Same(1500 - pad, last.Right, "The last edge");
        Same(gap, dir == "rtl" ? a.X - b.Right : b.X - a.Right, "The gap");
        Assert.Equal(0, full.Scroll);
        foreach (var id in new[] { "a-body", "b-body", "c-body" }) Assert.True((await At(page, id)).Scroll > 500, $"#{id} does not scroll.");
        Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight > innerHeight || document.documentElement.scrollWidth > innerWidth"));
    }

    [Fact]
    public async Task A_named_width_is_the_panes_width()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Three, style: "--pane-first: 18rem; --pane-second: 2fr; --pane-third: 1fr"), 1500);
        var (a, b, c) = (await At(page, "a"), await At(page, "b"), await At(page, "c"));
        Same(288, a.W, "The first pane");
        Same(2 * c.W, b.W, "The second pane");
    }

    [Fact]
    public async Task A_stack_shares_the_height_of_its_pane()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Halves), 1280);
        var (a, b, c) = (await At(page, "a"), await At(page, "b"), await At(page, "c"));
        Same(b.H, c.H, "The lower card's height");
        Same(a.Y, b.Y, "The stack's top");
        Same(a.Bottom, c.Bottom, "The stack's foot");
        Same(await Token(page, "--page-rhythm"), c.Y - b.Bottom, "The gap in the stack");
        Assert.True((await At(page, "b-body")).Scroll > 500 && (await At(page, "c-body")).Scroll > 500);
    }

    [Fact]
    public async Task The_keyboard_reaches_and_scrolls_each_pane()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Halves), 1280);
        foreach (var id in new[] { "a", "b", "c" })
        {
            await Js.Run(page, "id => document.getElementById(id + '-body').focus({ focusVisible: true })", id);
            Assert.Equal(id + "-body", await page.EvaluateAsync<string>("() => document.activeElement.id"));
            await page.Keyboard.PressAsync("End");
            await page.WaitForFunctionAsync("id => { const e = document.getElementById(id + '-body'); return e.scrollTop > 0 && e.scrollTop + e.clientHeight >= e.scrollHeight - 1; }", id);
        }
    }

    [Fact]
    public async Task In_a_low_window_the_layout_scrolls_and_no_pane_is_squeezed()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Halves), 1280, 300);
        Same(320, (await At(page, "a")).H, "The pane");
        Assert.True((await At(page, "full")).Scroll > 0);
    }

    [Theory]
    [InlineData("", 1280, false)]
    [InlineData("", 800, true)]
    [InlineData("layout-panes--stack-sm", 800, false)]
    [InlineData("layout-panes--stack-sm", 500, true)]
    public async Task Below_the_set_width_the_panes_stack_and_the_layout_scrolls(string classes, int width, bool stacked)
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Halves, classes), width);
        var (a, b, c, full) = (await At(page, "a"), await At(page, "b"), await At(page, "c"), await At(page, "full"));
        if (!stacked)
        {
            Same(a.Y, b.Y, "The second pane's top");
            Assert.Equal(0, full.Scroll);
            return;
        }
        var gap = await Token(page, "--page-rhythm");
        Same(a.Bottom + gap, b.Y, "The second pane's top");
        Same(b.Bottom + gap, c.Y, "The third card's top");
        Same(a.W, b.W, "The second pane's width");
        Assert.True(a.H > 1500, $"The pane is {a.H:0}px high and holds 1500px.");
        Assert.True(full.Scroll > 3000);
        Assert.Equal(0, (await At(page, "a-body")).Scroll);
        Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight > innerHeight"));
    }

    [Fact]
    public async Task Twice_the_text_size_stacks_the_panes_on_a_laptop()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Two), 1280);
        await Js.Run(page, "() => { document.documentElement.style.fontSize = '200%'; }");
        await Js.Settle(page);
        Assert.True((await At(page, "b")).Y > (await At(page, "a")).Bottom);
        Assert.True((await At(page, "full")).Scroll > 0);
        Assert.False(await page.EvaluateAsync<bool>("() => { const f = document.getElementById('full'); return f.scrollWidth > f.clientWidth; }"));
    }

    [Fact]
    public async Task In_a_flowing_layout_on_a_phone_the_document_scrolls()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Halves, "layout-panes--stack-sm", layout: "layout--flow"), 375, 700);
        Assert.Equal(0, (await At(page, "full")).Scroll);
        Assert.True((await At(page, "a")).H > 1500);
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight > 4500 && document.documentElement.scrollWidth <= innerWidth"));
        await Js.Run(page, "() => window.scrollTo(0, 400)");
        Same(0, (await At(page, "topbar")).Y, "The topbar's top");

        await page.SetViewportSizeAsync(1280, 700);
        await Js.Settle(page);
        Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight > innerHeight"));
    }

    [Fact]
    public async Task What_sticks_in_a_stacked_pane_sticks_to_the_layouts_edge()
    {
        if (NoBrowser) return;
        var body = Shell("""
            <section class="card card--fill" id="a"><div class="card-body" id="a-body" tabindex="0" role="group" aria-label="Orders">
              <div class="toolbar toolbar--sticky" id="bar"><button class="btn" type="button">Filter</button></div><div style="block-size: 2000px">Text</div></div></section>
            """ + Card("b"));
        var page = await Open(body, 800);
        await Js.Run(page, "() => { document.getElementById('full').scrollTop = 600; }");
        await Js.Settle(page);
        var (bar, full) = (await At(page, "bar"), await At(page, "full"));
        Assert.True(bar.Y >= full.Y && bar.Y - full.Y < 12, $"The toolbar stands {bar.Y - full.Y:0}px from the layout's edge.");
    }

    [Fact]
    public async Task On_paper_every_pane_is_whole()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Halves), 1280);
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        await Js.Settle(page);
        var (a, b, c) = (await At(page, "a"), await At(page, "b"), await At(page, "c"));
        foreach (var card in new[] { a, b, c }) Assert.True(card.H > 1500, $"A pane prints {card.H:0}px of 1500px.");
        Assert.True(b.Y > a.Bottom && c.Y > b.Bottom, "The panes print over each other.");
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight >= document.getElementById('c').getBoundingClientRect().bottom + scrollY - 1"));
        Assert.Equal("auto", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('a')).breakInside"));
    }

    [Fact]
    public async Task A_new_page_starts_at_the_top_of_the_layout()
    {
        if (NoBrowser) return;
        var page = await Open(Shell(Two), 800);
        var tops = await page.EvaluateAsync<double[]>("() => { const f = document.getElementById('full'); f.scrollTop = 500; const was = f.scrollTop; sednaUi.scrollPageTop(); return [was, f.scrollTop]; }");
        Assert.Equal([500d, 0d], tops);
    }
}
