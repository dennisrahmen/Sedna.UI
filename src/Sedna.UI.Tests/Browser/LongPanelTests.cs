using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>More content than the window or the panel has room for: nothing is out of reach and nothing is pushed out.</summary>
public class LongPanelTests : ScriptTestBase
{
    private const string Word = "Donaudampfschifffahrtselektrizitaetenhauptbetriebswerkbauunterbeamtengesellschaft";

    private static string Items(int n) => string.Concat(Enumerable.Range(1, n).Select(i => $"""<button class="menu-item" type="button" id="i{i}">Item {i}</button>"""));

    private async Task<IPage> Open(string body, int width = 900, int height = 400)
    {
        var (page, _) = await OpenStyled(body);
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await page.SetViewportSizeAsync(width, height);
        return page;
    }

    [Fact]
    public async Task The_last_item_of_a_long_menu_can_be_reached_and_its_submenu_is_not_clipped()
    {
        if (NoBrowser) return;
        var page = await Open($"""
            <div class="menu-anchor"><button class="btn" type="button" id="toggle" data-menu-toggle aria-expanded="false">Actions</button>
              <div class="menu" id="menu" hidden>
                <div class="menu-sub-anchor"><button class="menu-item" type="button" id="more" data-menu-sub aria-expanded="false">More</button>
                  <div class="menu menu-sub" id="sub"><button class="menu-item" type="button" id="inner">Inner</button></div></div>
                {Items(40)}</div></div>
            """);
        await page.ClickAsync("#toggle");
        var menu = (await page.Locator("#menu").BoundingBoxAsync())!;
        Assert.True(menu.Y >= 0 && menu.Y + menu.Height <= 400, $"The menu runs from {menu.Y} for {menu.Height}px.");
        await page.HoverAsync("#more");
        await Assertions.Expect(page.Locator("#sub")).ToBeVisibleAsync();
        Assert.True(await Reached(page, "inner"));

        await page.Locator("#i40").ScrollIntoViewIfNeededAsync();
        await Assertions.Expect(page.Locator("#menu")).ToBeVisibleAsync();
        Assert.True(await Reached(page, "i40"));
    }

    [Fact]
    public async Task A_long_popover_stays_inside_the_window_and_scrolls()
    {
        if (NoBrowser) return;
        var page = await Open($"""<button class="btn" type="button" popovertarget="p">Open</button><div class="popover" popover id="p">{Items(40)}</div>""");
        await page.ClickAsync("[popovertarget]");
        var r = await page.EvaluateAsync<double[]>("() => { const p = document.getElementById('p'), b = p.getBoundingClientRect(); return [b.top, b.bottom, p.scrollHeight - p.clientHeight]; }");
        Assert.True(r[0] >= 0 && r[1] <= 400 && r[2] > 0, string.Join(", ", r));
    }

    [Theory]
    [InlineData("modal", "modal")]
    [InlineData("drawer", "drawer")]
    public async Task A_long_title_leaves_the_close_button_whole_and_inside(string kind, string part)
    {
        if (NoBrowser) return;
        var page = await Open($"""
            <dialog class="{kind}" id="d"><div class="{part}-header"><h3>{Word} {Word}</h3><button class="modal-close" type="button" id="x" aria-label="Close">x</button></div>
            <div class="{part}-body"><p>Text</p></div></dialog>
            """, 390, 700);
        await Js.Run(page, "() => { document.getElementById('d').showModal(); }");
        var r = await page.EvaluateAsync<double[]>("() => { const x = document.getElementById('x').getBoundingClientRect(), d = document.getElementById('d').getBoundingClientRect(); return [x.width, x.height, d.right - x.right, d.left, d.width]; }");
        Assert.Equal(28, r[0], 0.5);
        Assert.Equal(28, r[1], 0.5);
        Assert.True(r[2] > 0, $"The close button ends {-r[2]}px past the panel.");
        if (kind == "modal") Assert.True(r[3] >= 8 && r[3] + r[4] <= 382, $"The modal runs from {r[3]} for {r[4]}px in a window of 390.");
    }

    [Fact]
    public async Task What_scrolls_on_screen_is_printed_whole()
    {
        if (NoBrowser) return;
        var page = await Open($"""<div class="sedna-scroll sedna-scroll--sm" id="a">{Items(40)}</div><pre class="output" id="b" style="max-block-size: 5rem">{string.Join('\n', Enumerable.Range(1, 60))}</pre>""");
        const string Hidden = "() => ['a', 'b'].map(id => { const e = document.getElementById(id); return e.scrollHeight - e.clientHeight; })";
        Assert.True((await page.EvaluateAsync<int[]>(Hidden))[0] > 0);
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.InRange((await page.EvaluateAsync<int[]>(Hidden))[0], -1, 1);
        Assert.Equal("visible", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('b')).overflowY"));
    }

    [Fact]
    public async Task A_combo_sheet_in_a_moved_window_is_placed_by_the_screen()
    {
        if (NoBrowser) return;
        // What is fixed inside a dialog stands at the window's edge only while the dialog holds no transform.
        var page = await Open("""<dialog class="modal modal--sm modal--floating" data-modeless data-movable id="d"><div class="modal-header"><h3>Late start</h3></div><div class="modal-body"><i id="f" style="position: fixed; inset: 0"></i></div></dialog>""", 390, 700);
        await Js.Run(page, "() => { window.sednaUi.modal.show('d'); window.sednaUi.move.by('d', 10, 40); }");
        await page.WaitForFunctionAsync("() => document.getAnimations().length === 0");
        var box = await page.EvaluateAsync<double[]>("() => { const r = document.getElementById('f').getBoundingClientRect(); return [r.left, r.top, r.width, r.height]; }");
        Assert.Equal(new double[] { 0, 0, 390, 700 }, box);
    }

    [Fact]
    public async Task A_wrapped_title_of_a_boxed_section_stands_above_its_fields()
    {
        if (NoBrowser) return;
        var page = await Open($"""<fieldset class="form-section form-section--box" style="inline-size: 16rem"><legend id="l">{string.Join(' ', Enumerable.Repeat("Delivery", 12))}</legend><div class="form-group" id="f"><label class="form-label" for="i">Street</label><input class="form-input" id="i"></div></fieldset>""");
        var r = await page.EvaluateAsync<double[]>("() => { const l = document.getElementById('l'), range = document.createRange(); range.selectNodeContents(l); return [range.getBoundingClientRect().bottom, l.getBoundingClientRect().bottom, document.getElementById('f').getBoundingClientRect().top]; }");
        Assert.True(r[0] <= r[1] + 1 && r[1] <= r[2] + 1, string.Join(", ", r));
    }

    private static Task<bool> Reached(IPage page, string id) => page.EvaluateAsync<bool>("id => { const e = document.getElementById(id), r = e.getBoundingClientRect(), at = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2); return !!at && e.contains(at); }", id);
}
