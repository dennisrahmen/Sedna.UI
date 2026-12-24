using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What sticks to an edge never covers the element the keyboard reaches or the heading a link names:
/// tabbing forward and back through a page with a sticky toolbar and table head, sticky form actions,
/// a pinned group head, a folding page head and a flowing page's bars leaves every focused element
/// visible, and the reach tokens say how far each part covers.
/// </summary>
public class StickyReachTests : ScriptTestBase
{
    private static string Rows(int count) => string.Concat(Enumerable.Range(0, count).Select(i =>
        $"""<tr><td><a href="#">ORD-{4300 - i}</a></td><td>Waiting on stock</td></tr>"""));

    private static string Frame(string content, int width, int height) => $"""
        <div class="layout" style="height:{height}px; width:{width}px">
          <div class="content">
            <header class="topbar"><span class="topbar-spacer"></span></header>
            <main class="page" id="scroller">{content}</main>
          </div>
        </div>
        """;


    private static async Task<List<string>> Walk(IPage page, int stops)
    {
        var problems = new List<string>();
        await Js.Run(page, "() => { document.getElementById('scroller').scrollTop = 0; }");
        await page.Locator("#start").FocusAsync();
        for (var i = 0; i < stops; i++)
        {
            await page.Keyboard.PressAsync(Keys.Tab);
            await Js.Frames(page, 2);
            var c = await page.EvaluateAsync<string>(FocusReach.Covered);
            if (c.Length > 0) problems.Add("forward " + i + ": " + c);
        }
        for (var i = 0; i < stops; i++)
        {
            await page.Keyboard.PressAsync("Shift+" + Keys.Tab);
            await Js.Frames(page, 2);
            var c = await page.EvaluateAsync<string>(FocusReach.Covered);
            if (c.Length > 0) problems.Add("back " + i + ": " + c);
        }
        return problems;
    }

    [Theory]
    [InlineData(1000, 600)]
    [InlineData(700, 420)]
    [InlineData(375, 700)]
    public async Task Tabbing_through_a_list_with_a_sticky_toolbar_and_head_never_lands_under_them(int width, int height)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame($"""
            <a href="#" id="start">start</a>
            <div class="toolbar toolbar--sticky"><div class="toolbar-filters">
              <input class="form-input toolbar-input toolbar-input--wide" type="search" aria-label="Search">
            </div></div>
            <div class="card"><table class="table table--sticky"><thead><tr><th>Order</th><th>Reason</th></tr></thead>
              <tbody>{Rows(40)}</tbody></table></div>
            """, width, height));
        await Js.Frames(page, 3);
        var problems = await Walk(page, 30);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public async Task Tabbing_through_a_form_with_sticky_actions_never_lands_under_them()
    {
        if (NoBrowser) return;
        var fields = string.Concat(Enumerable.Range(0, 24).Select(i =>
            $"""<div class="form-row"><label class="form-label" for="f{i}">Field {i}</label><input class="form-input" id="f{i}"></div>"""));
        var (page, _) = await OpenStyled(Frame($"""
            <a href="#" id="start">start</a>
            <form>{fields}
              <div class="form-actions form-actions--sticky"><button class="btn" type="button">Cancel</button><button class="btn btn--brand btn--solid" type="submit">Save</button></div>
            </form>
            """, 900, 500));
        await Js.Frames(page, 3);
        var problems = await Walk(page, 26);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    // What sticks to a scroller's inline edge covers what scrolls sideways under it.
    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task Tabbing_sideways_never_lands_under_a_pinned_column_or_a_timelines_labels(string dir)
    {
        if (NoBrowser) return;
        var cells = string.Concat(Enumerable.Range(0, 12).Select(i => $"<td style=\"min-width:110px\"><a class=\"stop\" href=\"#\">Value {i}</a></td>"));
        var pills = string.Concat(Enumerable.Range(1, 12).Select(i => $"<a class=\"cal-event stop\" href=\"#\" style=\"grid-column: {i}; grid-row: 1\">Event {i}</a>"));
        var (page, _) = await OpenStyled($"""
            <div style="width: 360px">
              <div class="sedna-scroll-x"><table class="table table--pin-start table--pin-end"><tbody><tr><td>ORD-4209</td>{cells}<td>Open</td></tr></tbody></table></div>
              <div class="sedna-scroll-x"><div class="cal-timeline" style="--cal-columns: 12; --cal-column-min: 90px"><div class="cal-timeline-row"><span class="cal-timeline-label">Dock 1</span><div class="cal-row-events">{pills}</div></div></div></div>
            </div>
            """);
        await Js.Run(page, $"() => document.documentElement.dir = '{dir}'");
        await Js.Frames(page, 3);
        var under = new List<string>();
        foreach (var key in Enumerable.Repeat(Keys.Tab, 24).Concat(Enumerable.Repeat("Shift+" + Keys.Tab, 23)))
        {
            await page.Keyboard.PressAsync(key);
            await Js.Frames(page, 2);
            var name = await page.EvaluateAsync<string>("""
                () => {
                  const el = document.activeElement, r = el.getBoundingClientRect(), box = el.closest('.sedna-scroll-x');
                  if (!box) return '';
                  const over = [...box.querySelectorAll('.cal-timeline-label, td:first-child, td:last-child')].filter(s => !s.contains(el)).map(s => s.getBoundingClientRect());
                  return over.some(o => Math.min(o.right, r.right) - Math.max(o.left, r.left) > 2 && Math.min(o.bottom, r.bottom) > Math.max(o.top, r.top)) ? el.textContent : '';
                }
                """);
            if (name.Length > 0) under.Add($"{key}: {name}");
        }
        Assert.True(under.Count == 0, string.Join("; ", under));
    }

    [Fact]
    public async Task A_link_to_a_heading_leaves_it_clear_of_the_toolbar()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame($"""
            <a href="#later" id="start">go</a>
            <div class="toolbar toolbar--sticky"><input class="form-input toolbar-input" type="search" aria-label="Search"></div>
            <div style="height:1200px"></div><h2 id="later">Later</h2><div style="height:1200px"></div>
            """, 900, 500));
        await Js.Frames(page, 3);
        await page.Locator("#start").ClickAsync();
        await Js.Frames(page, 3);
        var gap = await page.EvaluateAsync<double>("""
            () => document.getElementById('later').getBoundingClientRect().top
                - document.querySelector('.toolbar--sticky').getBoundingClientRect().bottom
            """);
        Assert.True(gap >= 0, $"The heading stands {gap}px under the toolbar's foot.");
    }

    [Fact]
    public async Task Each_sticky_part_states_how_far_it_reaches_and_keeps_its_own_contents_clear_of_it()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame($"""
            <div class="toolbar toolbar--sticky" id="bar"><input class="form-input toolbar-input" id="search" aria-label="Search"></div>
            <div class="card" id="card"><table class="table table--sticky" id="table"><thead id="thead"><tr><th><button class="btn" id="sort" type="button">Order</button></th></tr></thead>
              <tbody><tr class="tr-group"><th colspan="1" scope="rowgroup">Group</th></tr>{Rows(5)}</tbody></table></div>
            <form id="form"><input class="form-input" id="field" aria-label="Field"><div class="form-actions form-actions--sticky" id="actions"><button class="btn" id="save" type="button">Save</button></div></form>
            """, 900, 500));
        await Js.Frames(page, 3);
        var r = await page.EvaluateAsync<string>("""
            () => {
              const v = (id, p) => getComputedStyle(document.getElementById(id)).getPropertyValue(p).trim();
              const h = id => document.getElementById(id).getBoundingClientRect().height;
              return JSON.stringify({
                bar: getComputedStyle(document.getElementById('card')).getPropertyValue('--sticky-reach-start'), barH: h('bar'),
                own: [v('search', '--sticky-reach-start'), v('sort', '--sticky-reach-start'), v('save', '--sticky-reach-end')],
                tableStart: getComputedStyle(document.querySelector('#table tbody a')).scrollMarginTop, barFoot: h('bar') + 32,
                end: getComputedStyle(document.getElementById('field')).scrollMarginBottom, actionsH: h('actions'),
                head: parseFloat(document.getElementById('table').style.getPropertyValue('--table-head-measured')), theadH: h('thead'),
              });
            }
            """);
        var o = System.Text.Json.JsonDocument.Parse(r).RootElement;
        // A row's own margin: the toolbar's band, the head and the group row above it.
        Assert.True(double.Parse(o.GetProperty("tableStart").GetString()!.Replace("px", "", StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture)
            >= o.GetProperty("barFoot").GetDouble() + o.GetProperty("theadH").GetDouble());
        foreach (var own in o.GetProperty("own").EnumerateArray()) Assert.Equal("0px", own.GetString());
        Assert.Equal($"{Math.Floor(o.GetProperty("actionsH").GetDouble() * 100) / 100:0.##}px", o.GetProperty("end").GetString());
        Assert.Equal(o.GetProperty("theadH").GetDouble(), o.GetProperty("head").GetDouble(), 1);
    }

    [Fact]
    public async Task A_size_the_app_sets_wins_over_the_measurement_and_a_render_of_the_style_neither_loops_nor_loses_it()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame($"""
            <div id="host" style="--toolbar-sticky-height: 90px">
              <div class="toolbar toolbar--sticky" id="bar"><input class="form-input toolbar-input" aria-label="Search"></div>
              <div class="card"><table class="table table--sticky" id="table" style="--table-head-height: 70px">
                <thead><tr><th>Order</th></tr></thead><tbody><tr class="tr-group"><th colspan="1" scope="rowgroup" id="group">Group</th></tr>{Rows(30)}</tbody></table></div>
            </div>
            """, 900, 500));
        await Js.Frames(page, 3);
        const string Read = """
            () => {
              const v = (id, p) => getComputedStyle(document.getElementById(id)).getPropertyValue(p).trim();
              const own = (id, p) => document.getElementById(id).style.getPropertyValue(p);
              return [v('host', '--toolbar-sticky-height'), own('host', '--toolbar-sticky-measured'), v('table', '--table-head-height'), own('table', '--table-head-measured')];
            }
            """;
        var r = await page.EvaluateAsync<string[]>(Read);
        Assert.Equal("90px", r[0]);
        Assert.NotEqual("", r[1]);
        Assert.Equal("70px", r[2]);
        Assert.NotEqual("", r[3]);

        // The app's value reaches the layout: the group row pins under a head of the app's height.
        await Js.Run(page, "() => { document.getElementById('scroller').scrollTop = 600; }");
        await Js.Frames(page, 3);
        var top = await page.EvaluateAsync<double>("() => parseFloat(getComputedStyle(document.getElementById('group')).top)");
        var sticky = await page.EvaluateAsync<double>("() => parseFloat(getComputedStyle(document.querySelector('#table thead')).top)");
        Assert.Equal(sticky + 70 - 1, top, 0.5);

        // A render that puts the host's style back: the measurement returns once, the app's value stays, nothing loops.
        await Js.Run(page, """
            () => {
              window.__writes = 0;
              new MutationObserver(r => { window.__writes += r.length; }).observe(document.getElementById('table'), { attributes: true, attributeFilter: ['style'] });
              document.getElementById('table').setAttribute('style', '--table-head-height: 70px');
            }
            """);
        await Js.Frames(page, 20);
        var again = await page.EvaluateAsync<string[]>(Read);
        Assert.Equal("70px", again[2]);
        Assert.NotEqual("", again[3]);
        // The render, then one write for each measured property: and then it stops.
        var writes = await page.EvaluateAsync<int>("() => window.__writes");
        Assert.InRange(writes, 1, 5);
        await Js.Frames(page, 20);
        Assert.Equal(writes, await page.EvaluateAsync<int>("() => window.__writes"));
    }

    [Fact]
    public async Task A_pointer_never_scrolls_the_page_and_an_idle_page_reads_no_layout()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame($"""
            <div class="page-head" id="head"><div class="page-head-text"><h1>Held orders</h1></div><div class="page-head-actions"><button class="btn" type="button" id="above">Export</button></div></div>
            <div class="toolbar toolbar--sticky"><input class="form-input toolbar-input" aria-label="Search"></div>
            <div class="card" id="card" tabindex="0" style="padding: 8px">A card that takes focus</div>
            <div class="card"><table class="table table--sticky"><thead><tr><th>Order</th></tr></thead><tbody>
              <tr><td tabindex="0" id="cell">Cell that takes focus</td></tr>{Rows(40)}</tbody></table></div>
            """, 900, 500));
        await Js.Frames(page, 3);
        // Clicking what is just under the stuck toolbar, and what is above it, leaves the scroll alone.
        foreach (var (target, scroll) in new[] { ("#cell", 60), ("#above", 30), ("#card", 40) })
        {
            await Js.Run(page, "y => { document.getElementById('scroller').scrollTop = y; }", scroll);
            await Js.Frames(page, 3);
            var before = await page.EvaluateAsync<double>("() => document.getElementById('scroller').scrollTop");
            var at = await page.EvaluateAsync<double[]>($"() => {{ const r = document.querySelector('{target}').getBoundingClientRect(); return [r.left + 6, Math.min(Math.max(r.top + 3, 2), innerHeight - 2)]; }}");
            await page.Mouse.ClickAsync((float)at[0], (float)at[1]);
            await Js.Frames(page, 4);
            Assert.Equal(before, await page.EvaluateAsync<double>("() => document.getElementById('scroller').scrollTop"));
        }

        // Idle: no part is observed again, so nothing reads layout.
        await Js.Run(page, """
            () => {
              window.__reads = 0;
              const rect = Element.prototype.getBoundingClientRect;
              Element.prototype.getBoundingClientRect = function () { window.__reads++; return rect.call(this); };
              const all = Document.prototype.querySelectorAll;
              Document.prototype.querySelectorAll = function () { window.__reads++; return all.apply(this, arguments); };
            }
            """);
        await Js.Frames(page, 30);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__reads"));
    }

    [Fact]
    public async Task A_compact_toolbar_keeps_the_control_that_has_the_focus()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame($"""
            <div class="toolbar toolbar--sticky toolbar--compact"><div class="toolbar-filters">
              <input class="form-input toolbar-input toolbar-keep" aria-label="Search">
              <select class="form-select toolbar-input" aria-label="Reason" id="reason"><option>Any reason</option></select>
            </div></div>
            <div class="card"><table class="table table--sticky"><thead><tr><th>Order</th></tr></thead><tbody>{Rows(40)}</tbody></table></div>
            """, 375, 700));
        await page.SetViewportSizeAsync(375, 700);
        await page.FocusAsync("#reason");
        await Js.Run(page, "() => { document.getElementById('scroller').scrollTop = 400; }");
        await page.WaitForFunctionAsync("() => document.querySelector('.toolbar--sticky').hasAttribute('data-stuck')");
        await Js.Frames(page, 3);
        Assert.Equal("reason", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.NotEqual("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('reason')).display"));
    }

    [Fact]
    public async Task What_is_in_a_scroller_or_a_panel_beside_a_sticky_part_is_not_kept_clear_of_it()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame($"""
            <div class="toolbar toolbar--sticky"><input class="form-input toolbar-input" aria-label="Search"></div>
            <div class="sedna-scroll" style="--scroll-max: 120px"><a href="#" id="inscroll">A link</a></div>
            <div class="menu" id="menu"><button class="menu-item" type="button" id="item">Item</button></div>
            <ul class="listbox" role="listbox" aria-label="Options"><li role="option" id="option" tabindex="-1">One</li></ul>
            <div class="card"><a href="#" id="outside">A link in the page</a></div>
            """, 900, 500));
        var margins = await page.EvaluateAsync<string[]>("() => ['inscroll', 'item', 'option', 'outside'].map(id => getComputedStyle(document.getElementById(id)).scrollMarginTop)");
        Assert.Equal(["0px", "0px", "0px"], margins[..3]);
        Assert.NotEqual("0px", margins[3]);
    }

    /// <summary>
    /// A field in a scroller of its own, whose sticky row sits partly below the viewport, is cleared of the row: the
    /// row is found by what is painted, and what lies below the viewport is not painted until an outer scroll
    /// brings it in, so one pass over the scrollers is not enough.
    /// </summary>
    [Theory]
    [InlineData(695)]   // five pixels of the row are in the viewport
    [InlineData(690)]
    [InlineData(660)]
    public async Task A_field_in_a_scroller_is_cleared_of_a_sticky_row_that_is_partly_below_the_viewport(int barTop)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div style="height:500px"></div>
            <div class="sedna-scroll" id="sc" style="height:360px">
              <form>
                <div style="height:200px"></div>
                <input class="form-input" id="a">
                <div style="height:60px"></div>
                <textarea class="form-input" id="b" style="display:block; height:86px; box-sizing:border-box"></textarea>
                <div style="height:400px"></div>
                <div class="form-actions form-actions--sticky"><button class="btn" type="button">Cancel</button></div>
              </form>
            </div>
            <div style="height:2000px"></div>
            """);
        await page.SetViewportSizeAsync(390, 700);
        await Js.Frames(page, 3);
        await page.Locator("#a").FocusAsync();
        await Js.Frames(page, 3);
        // The row's top at barTop in the viewport, and the textarea's foot 25 px under the row's top edge.
        await Js.Run(page, """
            () => {
              const sc = document.getElementById('sc'), b = document.getElementById('b'), bar = sc.querySelector('.form-actions');
              sc.scrollTop += b.getBoundingClientRect().bottom - (bar.getBoundingClientRect().top + 25);
              window.scrollBy(0, bar.getBoundingClientRect().top - %BARTOP%);
            }
            """.Replace("%BARTOP%", barTop.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
        await Js.Frames(page, 2);
        await page.Keyboard.PressAsync(Keys.Tab);
        await Js.Frames(page, 4);
        Assert.Equal("b", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Equal("", await page.EvaluateAsync<string>(FocusReach.Covered));
    }
}
