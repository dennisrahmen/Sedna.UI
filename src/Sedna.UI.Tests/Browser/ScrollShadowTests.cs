using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// The shadow at a scroller's edge lies over what scrolls there — a card covers a background — in
/// every box the library knows the holder of, and it takes no room and no pointer.
/// </summary>
public class ScrollShadowTests : ScriptTestBase
{
    private static readonly string Cards = string.Concat(Enumerable.Repeat("""<div class="card"><div class="card-body">Ready to ship</div></div>""", 40));

    private static readonly Dictionary<string, string> Boxes = new()
    {
        ["page"] = $"""<div class="layout"><div class="content"><header class="topbar">Orders</header><main class="page" id="s">{Cards}</main></div></div>""",
        ["bare page"] = $"""<div class="bare-layout"><header class="topbar">Orders</header><main class="page" id="s">{Cards}</main></div>""",
        ["modal"] = $"""<dialog class="modal" id="d" aria-label="Orders"><div class="modal-header"><h3>Orders</h3></div><div class="modal-body" id="s">{Cards}</div><div class="modal-footer"><button class="btn" type="button">Close</button></div></dialog>""",
        ["modal with a form"] = $"""<dialog class="modal" id="d" aria-label="Orders"><form method="dialog"><div class="modal-header"><h3>Orders</h3></div><div class="modal-body" id="s">{Cards}</div><div class="modal-footer"><button class="btn">Close</button></div></form></dialog>""",
        ["drawer"] = $"""<dialog class="drawer" id="d" aria-label="Orders"><div class="drawer-header"><h3>Orders</h3></div><div class="drawer-body" id="s">{Cards}</div><div class="drawer-footer"><button class="btn" type="button">Close</button></div></dialog>""",
        ["palette"] = $"""<dialog class="palette" id="d" aria-label="Commands"><input class="palette-input" aria-label="Command"><div class="palette-list" id="s">{Cards}</div></dialog>""",
        ["nav"] = $"""<div style="display:flex;height:400px"><nav class="nav" aria-label="Main"><div class="nav-scroll" id="s">{Cards}</div></nav></div>""",
    };

    public static TheoryData<string> Names => [.. Boxes.Keys];

    public static TheoryData<string> Dialogs => [.. Boxes.Where(b => b.Value.StartsWith("<dialog", StringComparison.Ordinal)).Select(b => b.Key)];

    [BrowserTheory]
    [MemberData(nameof(Names))]
    public async Task The_shadow_lies_over_what_scrolls_at_the_edge_it_is_cut_at(string box)
    {
        var (page, errors) = await OpenStyled(Boxes[box]);
        await Js.Run(page, "() => document.getElementById('d')?.showModal()");
        await Js.Settle(page);

        var read = await page.EvaluateAsync<string[]>("""
            async () => {
              const s = document.getElementById('s'), holder = s.closest('.modal, .drawer, .palette, .nav, .content, .bare-layout');
              const frames = () => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
              const edge = (pseudo, name) => Number(getComputedStyle(holder, pseudo).getPropertyValue(name)).toFixed(1);
              const both = () => edge('::before', '--scroll-edge-start') + ' ' + edge('::after', '--scroll-edge-end');
              const out = [];
              for (const top of [0, 200, 1e6]) { s.scrollTop = top; await frames(); out.push(both()); }
              // Over the cards: later in the column than the scroller, or above it. Nothing of the scroller's own is drawn.
              out.push(getComputedStyle(holder, '::before').zIndex + ' ' + getComputedStyle(holder, '::after').zIndex + ' ' + getComputedStyle(s).backgroundImage);
              // No pointer, and no room: the scroller starts where what is before it ends.
              const r = s.getBoundingClientRect();
              out.push(String([r.top + 3, r.bottom - 3].every(y => s.contains(document.elementFromPoint(r.left + r.width / 2, y)))));
              const before = s.previousElementSibling, after = s.nextElementSibling;
              out.push(String((!before || Math.abs(before.getBoundingClientRect().bottom - r.top) < 1) && (!after || Math.abs(after.getBoundingClientRect().top - r.bottom) < 1)));
              return out;
            }
            """);

        Assert.Equal(["0.0 1.0", "1.0 1.0", "1.0 0.0", "2 1 none", "true", "true"], read);
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_box_that_fits_has_no_shadow()
    {
        var (page, _) = await OpenStyled("""<dialog class="modal" id="d" aria-label="Orders"><div class="modal-header"><h3>Orders</h3></div><div class="modal-body">One line</div></dialog>""");
        await Js.Run(page, "() => document.getElementById('d').showModal()");
        await Js.Settle(page);
        Assert.Equal("0 0", await page.EvaluateAsync<string>("""
            () => { const d = document.getElementById('d'); return Number(getComputedStyle(d, '::before').getPropertyValue('--scroll-edge-start')) + ' ' + Number(getComputedStyle(d, '::after').getPropertyValue('--scroll-edge-end')); }
            """));
    }

    /// <summary>
    /// In every frame of the opening, not only at rest: WebKit gave a dialog with an anchored box in
    /// it the height of all it holds for some frames, and its footer stood far below the window.
    /// </summary>
    [BrowserTheory]
    [MemberData(nameof(Dialogs))]
    public async Task An_opening_dialog_holds_its_parts_in_every_frame(string box)
    {
        var (page, errors) = await OpenStyled(Boxes[box]);
        var tallest = await page.EvaluateAsync<double>("""
            async () => {
              const d = document.getElementById('d');
              let most = 0;
              d.showModal();
              document.getElementById('s').querySelector('.card').scrollIntoView();
              for (let i = 0; i < 40; i++) {
                await new Promise(r => requestAnimationFrame(r));
                most = Math.max(most, d.scrollHeight - d.clientHeight);
              }
              return most;
            }
            """);
        Assert.True(tallest <= 1, $"The {box} was {tallest}px taller inside than its own box while it opened.");
        Assert.Empty(errors);
    }

    private const string Tiles = """<div class="k" style="height:60px; flex:none; background:white; margin-block:6px"></div>""";

    /// <summary>A scroll box on its own, in each form the library pads or spaces it: over the cards, at the box's own edges, and nothing moves.</summary>
    [BrowserTheory]
    [InlineData("class='sedna-scroll'")]
    [InlineData("class='card sedna-scroll'")]
    [InlineData("class='card-body sedna-scroll'")]
    [InlineData("class='card-body card-body--flush sedna-scroll'")]
    [InlineData("class='chat sedna-scroll'")]
    [InlineData("class='chat chat--flat sedna-scroll'")]
    [InlineData("class='list list--cards sedna-scroll'")]
    [InlineData("class='sedna-col sedna-scroll'")]
    [InlineData("class='sedna-col sedna-gap-24 sedna-scroll'")]
    [InlineData("class='sedna-scroll sedna-scroll-x' data-wide")]
    [InlineData("class='file-grid sedna-scroll'")]
    [InlineData("class='file-grid sedna-scroll' dir='rtl' data-wide")]
    [InlineData("class='panel-grid sedna-scroll' style='--panel-row:5rem'")]
    [InlineData("class='sedna-grid sedna-scroll' data-wide")]
    [InlineData("class='sedna-grid-24 sedna-scroll'")]
    [InlineData("class='sedna-place-center sedna-scroll'")]
    [InlineData("class='sedna-row-wrap sedna-gap-24 sedna-scroll' data-full")]
    [InlineData("class='sedna-split sedna-scroll'")]
    [InlineData("class='sedna-stack sedna-scroll'")]
    [InlineData("class='file-grid sedna-scroll' style='padding:24px'")]
    [InlineData("class='sedna-scroll' data-own style='padding:24px; --scroll-pad:24px'")]
    public async Task A_scroll_box_of_its_own_has_the_shadow_over_its_cards_and_nothing_moves(string box)
    {
        var (page, errors) = await OpenStyled($"""<div style="width:300px"><div id="s" {box}>{string.Concat(Enumerable.Repeat(Tiles, 20))}</div></div>""");
        await Js.Run(page, """
            () => {
              document.documentElement.style.setProperty('--scroll-shade', 'black');
              const s = document.getElementById('s');
              s.style.setProperty('--scroll-max', '200px');
              if (s.hasAttribute('data-full')) s.querySelectorAll('.k').forEach(k => k.style.width = '100%');
              if (s.hasAttribute('data-wide')) s.querySelectorAll('.k').forEach(k => k.style.width = '2000px');
            }
            """);
        const string Places = "() => { const s = document.getElementById('s'); return [s.scrollHeight, s.scrollWidth, s.clientHeight, ...[...s.children].map(k => k.offsetTop)]; }";
        var with = await page.EvaluateAsync<double[]>(Places);
        await Js.Run(page, "() => { const t = document.createElement('style'); t.id = 'off'; t.textContent = '#s::before, #s::after { content: none !important; }'; document.head.append(t); }");
        Assert.Equal(await page.EvaluateAsync<double[]>(Places), with);
        await Js.Run(page, "() => document.getElementById('off').remove()");

        async Task<(int Top, int Bottom)> At(int x, int y)
        {
            await Js.Run(page, "([x, y]) => document.getElementById('s').scrollTo(x, y)", new[] { x, y });
            await Js.Frames(page, 4);
            // The middle of the box: a card is there at the edge, or the padding the shadow reaches over.
            var r = await page.EvaluateAsync<float[]>("() => { const s = document.getElementById('s'), r = s.getBoundingClientRect(); return [r.left + s.clientLeft + s.clientWidth / 2, r.top + s.clientTop, r.top + s.clientTop + s.clientHeight]; }");
            await Js.Run(page, "() => document.querySelectorAll('.k').forEach(k => { k.style.outline = '12px solid white'; })");
            var shot = Ink.Png.Decode(await page.ScreenshotAsync(new() { Scale = Microsoft.Playwright.ScreenshotScale.Css }));
            return (shot.Pixel((int)r[0], (int)r[1] + 1).R, shot.Pixel((int)r[0], (int)r[2] - 2).R);
        }

        var middle = await At(0, 300);
        Assert.InRange(middle.Top, 0, 90);
        Assert.InRange(middle.Bottom, 0, 90);
        if (box.Contains("data-wide", StringComparison.Ordinal))
        {
            var aside = await At(1500, 300);
            Assert.InRange(aside.Top, 0, 90);
            Assert.InRange(aside.Bottom, 0, 90);
        }
        // None at an end it stands at: the strip is there and draws nothing.
        foreach (var (y, pseudo, name) in new[] { (0, "::before", "--scroll-edge-start"), (99999, "::after", "--scroll-edge-end") })
        {
            await At(0, y);
            Assert.Equal(0, await page.EvaluateAsync<double>("([p, n]) => Number(getComputedStyle(document.getElementById('s'), p).getPropertyValue(n))", new[] { pseudo, name }), 0.01);
        }
        Assert.Empty(errors);
    }

    /// <summary>A card clips, so a grid's row could shrink it to its borders: it keeps its height and the box scrolls.</summary>
    [BrowserTheory]
    [InlineData("file-grid")]
    [InlineData("sedna-grid")]
    [InlineData("sedna-grid-24")]
    public async Task A_grid_that_scrolls_keeps_the_height_of_its_cards(string grid)
    {
        var (page, _) = await OpenStyled($"""<div class="{grid} sedna-scroll" id="s" style="--scroll-max:200px">{string.Concat(Enumerable.Repeat("<div class='card'><div class='card-body'>Ready</div></div>", 60))}</div>""");
        Assert.True(await page.EvaluateAsync<bool>("() => [...document.querySelectorAll('.card')].every(c => c.scrollHeight <= c.clientHeight + 1 && c.clientHeight > 20)"));
    }

    /// <summary>With less motion asked for, and after the content got so short that nothing scrolls.</summary>
    [BrowserFact]
    public async Task A_scroll_box_keeps_its_shadow_with_reduced_motion_and_loses_it_when_it_fits()
    {
        var (page, _) = await OpenStyled($"""<div class="sedna-scroll" id="s" style="--scroll-max:200px">{string.Concat(Enumerable.Repeat(Tiles, 20))}</div>""");
        await page.EmulateMediaAsync(new() { ReducedMotion = Microsoft.Playwright.ReducedMotion.Reduce });
        const string Edges = "() => { const s = document.getElementById('s'); return Number(getComputedStyle(s, '::before').getPropertyValue('--scroll-edge-start')).toFixed(1) + ' ' + Number(getComputedStyle(s, '::after').getPropertyValue('--scroll-edge-end')).toFixed(1); }";
        await Js.Run(page, "() => document.getElementById('s').scrollTop = 300");
        await Js.Frames(page, 4);
        Assert.Equal("1.0 1.0", await page.EvaluateAsync<string>(Edges));
        await Js.Run(page, "() => [...document.querySelectorAll('.k')].slice(1).forEach(k => k.remove())");
        await Js.Frames(page, 6);
        Assert.Equal("0.0 0.0", await page.EvaluateAsync<string>(Edges));
    }
}
