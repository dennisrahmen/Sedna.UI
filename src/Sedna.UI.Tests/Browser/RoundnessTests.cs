using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>What follows a radius token follows it at any value: the rows of a select, the current navigation link's bar, a list inside a flush popover.</summary>
public class RoundnessTests : ScriptTestBase
{
    private const string Tokens = "--radius-surface:{0}px; --radius-control:{1}px; --nav-radius:{1}px";

    private static Task Set(Microsoft.Playwright.IPage page, int surface, int control) =>
        Js.Run(page, "css => { document.documentElement.style.cssText = css; }", string.Format(System.Globalization.CultureInfo.InvariantCulture, Tokens, surface, control));

    [BrowserTheory]
    [InlineData("", 6, 5)]
    [InlineData("", 14, 8)]
    [InlineData("", 0, 0)]
    [InlineData("size='3'", 14, 8)]
    [InlineData("multiple", 20, 12)]
    public async Task A_selects_rows_are_concentric_with_what_they_are_in(string attribute, int surface, int control)
    {
        var (page, _) = await OpenStyled($"<select class='form-select' id='s' aria-label='State' {attribute}><option>Open</option><option>Closed</option></select>");
        await Set(page, surface, control);
        var field = await page.EvaluateAsync<double>("() => parseFloat(getComputedStyle(document.getElementById('s')).borderTopLeftRadius)");
        Assert.Equal(control, field, 0.05);

        // Where a select cannot be styled the platform draws its rows, and the field is all there is to measure.
        if (await page.EvaluateAsync<bool>("() => CSS.supports('appearance', 'base-select')"))
        {
            if (attribute.Length == 0) await page.ClickAsync("#s");
            await Js.Settle(page);
            var r = await page.EvaluateAsync<double[]>("""
                picker => { const s = document.getElementById('s'), box = getComputedStyle(s, picker ? '::picker(select)' : null);
                            return [parseFloat(box.borderTopLeftRadius), parseFloat(box.paddingTop) + parseFloat(box.borderTopWidth),
                                    parseFloat(getComputedStyle(s.options[0]).borderTopLeftRadius)]; }
                """, attribute.Length == 0);
            Assert.Equal(attribute.Length == 0 ? surface : control, r[0], 0.05);
            Assert.Equal(Math.Max(0, r[0] - r[1]), r[2], 0.05);
        }
    }

    [BrowserTheory]
    [InlineData(0, 0, 0)]
    [InlineData(8, 8, 3)]
    [InlineData(999, 8, 3)]
    public async Task The_bar_of_the_current_link_is_between_its_corners(int radius, double inset, double end)
    {
        var (page, _) = await OpenStyled("<nav class='nav' style='width:220px'><a class='nav-link' href='#' aria-current='page' id='a' style='height:32px; box-sizing:border-box'>Orders</a></nav>");
        await Set(page, 14, radius);
        await Js.Settle(page);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const a = document.getElementById('a'), b = getComputedStyle(a, '::before');
                    return [parseFloat(getComputedStyle(a).borderTopLeftRadius), parseFloat(b.top), 32 - parseFloat(b.top) - parseFloat(b.height), parseFloat(b.borderTopRightRadius), parseFloat(b.borderTopLeftRadius)]; }
            """);
        Assert.Equal(radius, r[0], 0.05);
        Assert.Equal(inset, r[1], 0.5);
        Assert.Equal(inset, r[2], 0.5);
        Assert.Equal(end, r[3], 0.05);
        Assert.Equal(0, r[4], 0.05);
    }

    [BrowserFact]
    public async Task A_button_at_the_end_of_a_group_and_a_tiles_picture_follow_a_larger_corner()
    {
        var (page, _) = await OpenStyled("""
            <div class="input-group" style="width:300px"><input class="form-input" aria-label="Label"><button class="btn" type="button" id="b">Look up</button></div>
            <ul class="file-grid" style="width:200px"><li class="file-tile"><a class="file-tile-open" href="#"><span class="file-tile-thumb" id="f"></span>plan.pdf</a></li></ul>
            <div class="code-block" style="width:300px"><button class="code-block-copy" type="button" aria-label="Copy" id="c"></button><pre>npm test</pre></div>
            """);
        await Set(page, 18, 12);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const b = getComputedStyle(document.getElementById('b')), f = getComputedStyle(document.getElementById('f')), c = getComputedStyle(document.getElementById('c'));
                    return [b.borderTopLeftRadius, b.borderTopRightRadius, f.borderTopLeftRadius, c.borderTopLeftRadius].map(parseFloat); }
            """);
        Assert.Equal([0d, 11d, 11d, 10d], r);
    }

    /// <summary>What reaches a clipping box's corner rings with that corner, and only while it has the focus and only there.</summary>
    [BrowserFact]
    public async Task A_focused_row_at_a_cards_corner_takes_the_corner()
    {
        var (page, _) = await OpenStyled("""
            <div class="card" style="width:300px"><ul class="list" role="list"><li><a class="list-row" href="#" id="first">One</a></li><li><a class="list-row" href="#" id="mid">Two</a></li><li><a class="list-row" href="#" id="last">Three</a></li></ul></div>
            """);
        await Set(page, 18, 12);
        async Task<double[]> Focused(string id) => await page.EvaluateAsync<double[]>("""
            id => { const e = document.getElementById(id); e.focus({ focusVisible: true }); const s = getComputedStyle(e);
                    return [s.borderTopLeftRadius, s.borderBottomRightRadius].map(parseFloat); }
            """, id);
        Assert.Equal(new double[] { 17d, 0d }, await Focused("first"));
        Assert.Equal(new double[] { 0d, 0d }, await Focused("mid"));
        Assert.Equal(new double[] { 0d, 17d }, await Focused("last"));
    }

    [BrowserTheory]
    [InlineData("2.25rem", 44)]
    [InlineData("3.25rem", 56)]
    public async Task A_taller_control_still_fits_in_the_topbar(string control, double bar)
    {
        var (page, _) = await OpenStyled("<header class='topbar' id='bar'><button class='btn' type='button' id='b'>Save</button></header>");
        await Js.Run(page, "h => document.documentElement.style.setProperty('--control-height', h)", control);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const a = document.getElementById('bar').getBoundingClientRect(), b = document.getElementById('b').getBoundingClientRect();
                    return [a.height, b.top - a.top, a.bottom - b.bottom]; }
            """);
        Assert.Equal(bar, r[0], 0.5);
        Assert.True(r[1] >= 0 && r[2] >= 0, $"The button leaves the bar: {r[1]}px above, {r[2]}px below.");
    }

    [BrowserFact]
    public async Task A_list_inside_a_flush_popover_has_the_popovers_frame_only()
    {
        var (page, _) = await OpenStyled("""
            <div class="popover popover--flush" id="p" popover style="width:240px"><div class="form-combo form-combo--inline" data-combo="single">
              <div class="form-combo-box"><input class="form-combo-input" type="text" role="combobox" aria-label="State" aria-expanded="false" aria-controls="l"></div>
              <div class="form-combo-panel" id="panel"><div class="form-combo-list" id="l" role="listbox" aria-label="States"><div class="form-combo-option" role="option" id="o" aria-selected="false">Open</div></div></div></div></div>
            """);
        await Set(page, 14, 8);
        await Js.Run(page, "() => document.getElementById('p').showPopover()");
        await Js.Settle(page);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const q = i => document.getElementById(i), s = getComputedStyle(q('panel')), o = q('o').getBoundingClientRect(), p = q('p').getBoundingClientRect();
                    return [parseFloat(s.borderTopWidth), parseFloat(s.borderTopLeftRadius), parseFloat(getComputedStyle(q('o')).borderBottomLeftRadius), o.left - p.left, p.bottom - o.bottom]; }
            """);
        Assert.Equal(0, r[0]);
        Assert.Equal(0, r[1]);
        Assert.Equal(14 - r[3], r[2], 0.5);
        Assert.Equal(r[3], r[4], 0.5);
    }
}
