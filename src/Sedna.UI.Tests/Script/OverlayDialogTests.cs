using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What every modal dialog does as it closes and while it scrolls, and how a header holds its
/// heading: one rule for a modal, a drawer, a sheet, the palette and a lightbox.
/// </summary>
public class OverlayDialogTests : ScriptTestBase
{
    private static readonly string[] Families =
    [
        """<dialog id="d" class="modal"><div class="modal-body"><p>Body</p></div></dialog>""",
        """<dialog id="d" class="drawer"><div class="drawer-body"><p>Body</p></div></dialog>""",
        """<dialog id="d" class="drawer sheet"><div class="drawer-body"><p>Body</p></div></dialog>""",
        """<dialog id="d" class="palette"><ul class="palette-list"><li>One</li></ul></dialog>""",
        """<dialog id="d" class="lightbox"><div class="lightbox-stage"></div></dialog>""",
    ];

    public static TheoryData<int> Each()
    {
        var d = new TheoryData<int>();
        for (var i = 0; i < Families.Length; i++) d.Add(i);
        return d;
    }

    [Theory]
    [MemberData(nameof(Each))]
    public async Task A_modal_dialog_and_its_backdrop_contain_scroll(int family)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("<div style=\"height:4000px\">Page</div>" + Families[family]);
        await Js.Run(page, "() => document.getElementById('d').showModal()");
        var computed = await page.EvaluateAsync<string[]>("""
            () => { const d = document.getElementById('d');
                    return [getComputedStyle(d).overscrollBehaviorY, getComputedStyle(d, '::backdrop').overscrollBehaviorY, getComputedStyle(d, '::backdrop').overflowY]; }
            """);
        Assert.Equal("contain", computed[0]);
        Assert.Equal("contain", computed[1]);
        Assert.Equal("hidden", computed[2]);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_parts_that_scroll_inside_a_dialog_contain_scroll()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="modal"><div class="modal-body" id="a"></div></div>
            <div class="drawer"><div class="drawer-body" id="b"></div></div>
            <ul class="palette-list" id="c"></ul>
            """);
        foreach (var id in new[] { "a", "b", "c" })
            Assert.Equal("contain", await page.EvaluateAsync<string>($"() => getComputedStyle(document.getElementById('{id}')).overscrollBehaviorY"));
    }

    [Theory]
    [InlineData("modal")]
    [InlineData("drawer")]
    public async Task A_closing_dialog_leaves_over_a_fade_instead_of_vanishing(string kind)
    {
        if (NoBrowser) return;
        // Both engines: where there is no `overlay` property 42-modal-exit.js holds the dialog.
        var (page, errors) = await OpenStyled($"""
            <dialog id="d" class="{kind}"><div class="{kind}-body"><p>Body</p></div></dialog>
            """);
        await Js.Run(page, "() => document.getElementById('d').showModal()");
        await Js.Settle(page);
        // The close event has run, and with it the hold where an engine takes a closing dialog away at once.
        var during = await page.EvaluateAsync<string>("""
            async () => { const d = document.getElementById('d');
                          const closed = new Promise(r => d.addEventListener('close', r, { once: true }));
                          d.close(); await closed;
                          return getComputedStyle(d).display; }
            """);
        Assert.NotEqual("none", during);
        await page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('d')).display === 'none'");
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("modal", "modal-header")]
    [InlineData("drawer", "drawer-header")]
    public async Task A_header_styles_every_heading_level_alike(string kind, string header)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div class="{kind}"><div class="{header}"><h1>A</h1></div></div>
            <div class="{kind}"><div class="{header}"><h2>A</h2></div></div>
            <div class="{kind}"><div class="{header}"><h3>A</h3></div></div>
            <div class="{kind}"><div class="{header}"><h4>A</h4></div></div>
            <div class="{kind}"><div class="{header}"><h5>A</h5></div></div>
            <div class="{kind}"><div class="{header}"><h6>A</h6></div></div>
            """);
        var seen = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('h1,h2,h3,h4,h5,h6')].map(h => { const s = getComputedStyle(h); return s.fontSize + '/' + s.marginTop + '/' + s.fontWeight; })
            """);
        Assert.Single(seen.Distinct());
    }

    [Fact]
    public async Task The_tip_of_a_step_takes_the_focus_when_asked_and_gives_it_back()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <button id="anchor" type="button">Anchor</button>
            <div class="spotlight-hole" id="hole"></div>
            <div class="spotlight-tip" id="tip" role="dialog" aria-labelledby="tt"><h3 class="spotlight-tip-title" id="tt">Step</h3><button type="button" id="next">Next</button></div>
            """);
        await page.FocusAsync("#anchor");
        await Js.Run(page, "() => { window.step = sednaUi.spotlight.follow('#hole', '#anchor', { tip: '#tip', focus: true }); }");
        Assert.Equal("tip", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await Js.Run(page, "() => window.step.stop()");
        Assert.Equal("anchor", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_closing_modal_is_held_where_it_was_open_not_at_its_place_in_the_document()
    {
        if (NoBrowser) return;
        // 3000px of content before the dialog: held at its document place, the fade plays there.
        var (page, errors) = await OpenStyled("""
            <div style="height:3000px">Page</div>
            <dialog id="d" class="modal"><div class="modal-body"><p>Body</p></div></dialog>
            """);
        await Js.Run(page, "() => document.getElementById('d').showModal()");
        await Js.Settle(page);
        var open = await page.EvaluateAsync<double[]>("() => { const r = document.getElementById('d').getBoundingClientRect(); return [r.left, r.top, document.documentElement.scrollHeight]; }");
        var held = await page.EvaluateAsync<double[]>("""
            async () => { const d = document.getElementById('d');
                    const closed = new Promise(r => d.addEventListener('close', r, { once: true }));
                    d.close(); await closed;
                    const r = d.getBoundingClientRect(); return [r.left, r.top, document.documentElement.scrollHeight, getComputedStyle(d).display === 'none' ? 1 : 0]; }
            """);
        Assert.Equal(0, held[3]);
        Assert.InRange(held[0], open[0] - 40, open[0] + 40);
        Assert.InRange(held[1], open[1] - 40, open[1] + 40);
        Assert.Equal(open[2], held[2]);
        Assert.Empty(errors);
    }

    [Theory]
    [MemberData(nameof(Each))]
    public async Task A_wheel_over_an_open_modal_or_its_backdrop_does_not_scroll_the_page(int family)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("<div style=\"height:4000px\">Page</div>" + Families[family]);
        await Js.Run(page, "() => document.getElementById('d').showModal()");
        await Js.Settle(page);
        var box = await page.Locator("#d").BoundingBoxAsync();

        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.WheelAsync(0, 400);
        await Js.Elapse(page, 300);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => window.scrollY"));

        await page.Mouse.MoveAsync(3, 3);
        await page.Mouse.WheelAsync(0, 400);
        await Js.Elapse(page, 300);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => window.scrollY"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_page_that_does_not_scroll_keeps_its_width_when_a_modal_opens()
    {
        if (NoBrowser) return;
        // An app shell scrolls its own regions and never the document, so locking the document must reserve
        // nothing: the page behind a modal is as wide as it was, on a classic scrollbar too.
        var (page, errors) = await OpenStyled("<div id=\"w\" style=\"width:100%\">Shell</div>" + Families[0]);
        var width = "() => document.getElementById('w').getBoundingClientRect().width";
        var before = await page.EvaluateAsync<double>(width);
        await Js.Run(page, "() => document.getElementById('d').showModal()");
        Assert.Equal("hidden", await page.EvaluateAsync<string>("() => getComputedStyle(document.documentElement).overflowY"));
        Assert.Equal("auto", await page.EvaluateAsync<string>("() => getComputedStyle(document.documentElement).scrollbarGutter"));
        Assert.Equal(before, await page.EvaluateAsync<double>(width), 1);
        Assert.Empty(errors);
    }
}
