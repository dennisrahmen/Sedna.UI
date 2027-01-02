using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// What gives way where there is little room: the margins of the topbar's items, the app's name, the
/// address under the user's name, a row's metadata, a label in a table cell, and the page behind a dialog.
/// </summary>
public class NarrowFrameTests : ScriptTestBase
{
    private async Task<IPage> At(int width, string body, int height = 800)
    {
        var (page, _) = await OpenStyled(body);
        await page.SetViewportSizeAsync(width, height);
        await Js.Settle(page);
        return page;
    }

    [BrowserTheory]
    [InlineData(360, 0)]
    [InlineData(320, 9)]
    public async Task Small_buttons_straight_in_the_topbar_fit_a_phone(int width, int most)
    {
        var page = await At(width, """
            <header class="topbar" id="bar">
              <button class="topbar-btn" type="button" aria-label="Menu"><i class="ri-menu-line"></i></button>
              <button class="topbar-btn" type="button" aria-label="Light or dark"><i class="ri-sun-line"></i></button>
              <span class="topbar-spacer"></span>
              <span class="badge">Alex Fischer</span>
              <a class="btn btn--sm" href="#">Account</a>
              <form><button class="btn btn--sm" type="submit">Sign out</button></form>
            </header>
            """);
        Assert.InRange(await page.EvaluateAsync<int>("() => document.getElementById('bar').scrollWidth - document.getElementById('bar').clientWidth"), 0, most);
    }

    [BrowserFact]
    public async Task The_apps_name_takes_two_lines_before_it_is_cut()
    {
        var page = await At(390, """
            <div class="bare-layout"><header class="topbar" id="bar">
              <a class="bare-brand" href="#"><span class="brand-logo"><i class="ri-box-3-line"></i></span><span id="name">Northwind Orders</span></a>
              <span class="topbar-spacer"></span>
              <button class="topbar-btn" type="button" aria-label="Light or dark"><i class="ri-sun-line"></i></button>
              <a class="btn btn--ghost btn--sm" href="#">Help</a>
              <a class="btn btn--ghost btn--sm" href="#">Sign in</a>
            </header></div>
            """);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const n = document.getElementById('name'), b = document.getElementById('bar'), range = document.createRange();
                    range.selectNodeContents(n); const t = range.getBoundingClientRect(), box = b.getBoundingClientRect();
                    n.style.webkitLineClamp = 'none'; const whole = range.getBoundingClientRect().height;
                    return [n.scrollWidth - n.clientWidth, whole - t.height, b.scrollWidth - b.clientWidth, t.top - box.top, box.bottom - t.bottom]; }
            """);
        Assert.Equal(0, r[0], 1.0);
        Assert.Equal(0, r[1], 1.0);
        Assert.Equal(0, r[2], 1.0);
        Assert.True(r[3] >= 0 && r[4] >= 0, $"The name leaves the bar: {r[3]}px above, {r[4]}px below.");
    }

    [BrowserFact]
    public async Task A_logo_tile_has_its_glyph_in_the_middle()
    {
        var page = await At(800, """<span class="brand-logo" id="tile"><i class="ri-box-3-line" id="glyph"></i></span>""");
        var r = await page.EvaluateAsync<double[]>("""
            () => { const a = document.getElementById('tile').getBoundingClientRect(), b = document.getElementById('glyph').getBoundingClientRect();
                    return [a.left + a.width / 2 - b.left - b.width / 2, a.top + a.height / 2 - b.top - b.height / 2]; }
            """);
        Assert.Equal(0, r[0], 1.0);
        Assert.Equal(0, r[1], 1.0);
    }

    [BrowserFact]
    public async Task The_address_under_a_name_is_cut_before_anything_else_and_the_name_is_whole()
    {
        var page = await At(1100, """
            <header class="topbar topbar--responsive" id="bar">
              <span class="topbar-section" id="middle"><span>Orders and returns of the northern warehouses</span></span>
              <span class="topbar-spacer"></span>
              <div class="user-widget"><button class="user-trigger" type="button"><span class="avatar">AF</span>
                <span class="user-info"><span class="user-name" id="name">Alex Fischer</span><span class="user-email" id="mail">alex.fischer.of.the.returns.department@example.com</span></span></button></div>
            </header>
            """);
        const string Read = """
            () => { const q = id => document.getElementById(id), cut = e => e.scrollWidth - e.clientWidth + e.scrollHeight - e.clientHeight;
                    return [cut(q('mail')), cut(q('name')), q('middle').getBoundingClientRect().width, cut(q('bar')), q('mail').getBoundingClientRect().width]; }
            """;
        var wide = await page.EvaluateAsync<double[]>(Read);
        Assert.Equal(0, wide[0], 1.0);

        await page.SetViewportSizeAsync(600, 800);
        await Js.Settle(page);
        var narrow = await page.EvaluateAsync<double[]>(Read);
        Assert.True(narrow[4] > 0, "The address is gone while there is room for a part of it.");
        Assert.True(narrow[4] < wide[4], "The address did not give way.");
        Assert.Equal(0, narrow[1], 1.0);
        Assert.Equal(wide[2], narrow[2], 1.0);
        Assert.Equal(0, narrow[3], 1.0);
    }

    [BrowserTheory]
    [InlineData(390, true)]
    [InlineData(1000, false)]
    public async Task A_stacking_row_has_its_metadata_under_the_text_on_a_phone(int width, bool under)
    {
        var page = await At(width, """
            <ul class="list" role="list"><li><a class="list-row list-row--stack" href="#" id="row">
              <span class="list-main" id="main"><span class="list-title">Return of a garden table, order ORD-4211</span><span class="list-sub">Damaged in transit</span></span>
              <span class="list-meta" id="meta"><span class="badge badge--warn">Over limit</span><span class="badge">Price change</span></span>
              <i class="ri-arrow-right-s-line" id="go"></i></a></li></ul>
            """);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const q = id => document.getElementById(id).getBoundingClientRect();
                    return [q('meta').top - q('main').bottom, q('go').top - q('main').bottom, q('main').left - q('meta').left, q('main').width / q('row').width]; }
            """);
        Assert.Equal(under, r[0] >= 0);
        Assert.True(r[1] < 0, "What trails the row left the first line.");
        if (!under) return;
        Assert.Equal(0, r[2], 0.5);
        Assert.InRange(r[3], 0.7, 1);
    }

    [BrowserFact]
    public async Task A_wrapping_label_in_a_table_cell_keeps_its_words_whole()
    {
        var page = await At(700, """
            <table class="table" style="width:100%"><tbody><tr>
              <td><div class="drag-item drag-item--wrap" id="item"><span class="drag-item-label" id="label">Featherstonehaugh</span></div></td>
              <td>A second column whose text is long enough to want all of the room that the table has to give, and then some more of it besides, so that the first is pressed.</td>
            </tr></tbody></table>
            """);
        Assert.Equal(1, await page.EvaluateAsync<int>("""
            () => { const range = document.createRange(); range.selectNodeContents(document.getElementById('label'));
                    return new Set([...range.getClientRects()].map(r => Math.round(r.top))).size; }
            """));
    }

    /// <summary>A phone widens its viewport to a page that is too wide, and a dialog with it, unless the page is clipped.</summary>
    [BrowserFact]
    public async Task A_dialog_over_a_page_that_is_too_wide_fits_the_phone_and_the_page_stays_where_it_was()
    {
        var browser = await SharedBrowser.GetAsync();
        await using var context = await browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 800 }, IsMobile = true, HasTouch = true });
        var page = await context.NewPageAsync();
        await page.SetContentAsync($$"""
            <!doctype html><html><head><meta name="viewport" content="width=device-width, initial-scale=1"><style>{{await File.ReadAllTextAsync(Assets.CssPath)}}</style></head>
            <body><div style="width:457px; height:3000px">Page</div><dialog class="modal" id="d"><div class="modal-body">Body</div></dialog></body></html>
            """);
        await Js.Run(page, "() => { scrollTo(0, 1000); document.getElementById('d').showModal(); }");
        await Js.Settle(page);
        var r = await page.EvaluateAsync<double[]>("() => { const r = document.getElementById('d').getBoundingClientRect(); return [r.left, r.right, scrollY]; }");
        Assert.InRange(r[0], 0, 390);
        Assert.InRange(r[1], 0, 390);
        Assert.Equal(1000, r[2], 1.0);
    }

    /// <summary>The app moves the mark of the current link itself, for one pressed elsewhere on the page.</summary>
    [BrowserTheory]
    [InlineData("nav", "topbar-nav", "a class='topbar-nav-link' href='#'", "a", "aria-current", "page")]
    [InlineData("div", "tabs", "button class='tab' role='tab' type='button'", "button", "aria-selected", "true")]
    public async Task A_strip_follows_the_current_mark_the_app_moves(string strip, string cls, string open, string close, string mark, string value)
    {
        var items = string.Concat(Enumerable.Range(1, 20).Select(i => $"<{open} id='i{i}'{(i == 1 ? $" {mark}='{value}'" : "")}>Section {i}</{close}>"));
        var page = await At(390, $"<{strip} class='{cls}' id='strip' style='width:300px; overflow-x:auto'>{items}</{strip}>");
        await Js.Run(page, "([mark, value]) => { document.getElementById('i1').removeAttribute(mark); document.getElementById('i18').setAttribute(mark, value); }", new[] { mark, value });
        await page.WaitForFunctionAsync("""
            () => { const s = document.getElementById('strip').getBoundingClientRect(), t = document.getElementById('i18').getBoundingClientRect();
                    return t.left >= s.left - 1 && t.right <= s.right + 1; }
            """);
    }

    [BrowserTheory]
    [InlineData("<div class='chat-composer chat-composer--prompt' id='frame'><div class='chat-composer-row'><textarea class='form-input' id='field' aria-label='Message'></textarea></div></div>")]
    [InlineData("<div class='chat-composer chat-composer--prompt' id='frame'><div class='chat-composer-row'><div class='ghost-field'><textarea class='form-input' id='field' aria-label='Message'></textarea></div></div></div>")]
    [InlineData("<div class='input-group' id='frame'><span class='input-affix'>€</span><input class='form-input' id='field' aria-label='Amount'></div>")]
    public async Task A_field_inside_a_frame_leaves_the_focus_ring_to_it(string markup)
    {
        var page = await At(800, markup);
        await page.FocusAsync("#field");
        await Js.Settle(page);
        Assert.Equal(["none", "solid"], await page.EvaluateAsync<string[]>("() => ['field', 'frame'].map(id => getComputedStyle(document.getElementById(id)).outlineStyle)"));
    }
}
