using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Marks that colour alone carries are drawn some other way in forced colours: the days between a range's ends, the
/// ring on a selected row that has the focus, and a button on a row the pointer is over.
/// </summary>
public class ForcedColorsMarksTests : ScriptTestBase
{
    private const string Fixture = """
        <div class="popover datepicker" style="position:static; display:block; width:300px">
          <div class="cal-month cal-month--mini" role="group" aria-label="September 2026">
            <div class="cal-row">
              <button class="cal-day" type="button" id="plain" aria-pressed="false">3</button>
              <button class="cal-day cal-day--range-start" type="button" id="start" aria-pressed="true">4</button>
              <button class="cal-day cal-day--in-range" type="button" id="mid" aria-pressed="true">5</button>
              <button class="cal-day cal-day--range-end" type="button" id="end" aria-pressed="true">6</button>
            </div>
          </div>
        </div>
        <table class="table">
          <tbody>
            <tr id="row" tabindex="0" aria-selected="true"><td id="cell">Order 4209</td><td>Held</td></tr>
            <tr class="tr-clickable" id="click"><td>Order 4210</td><td><button class="btn btn--sm" id="act" type="button">Open</button></td></tr>
          </tbody>
        </table>
        """;

    private static Task<string[]> Outline(IPage page, string id) =>
        page.EvaluateAsync<string[]>("id => { const c = getComputedStyle(document.getElementById(id)); return [c.outlineStyle, c.outlineWidth, c.outlineColor, c.outlineOffset]; }", id);

    [Fact]
    public async Task The_days_between_a_ranges_ends_do_not_look_like_plain_days()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open(Fixture, head: StylesheetTag, forcedColors: ForcedColors.Active);
        var plain = await Outline(page, "plain");
        var mid = await Outline(page, "mid");
        Assert.Equal("none", plain[0]);
        Assert.NotEqual("none", mid[0]);
        Assert.NotEqual(await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('mid')).backgroundColor"),
                        mid[2]);   // a mark in a colour other than the day's own ground
    }

    [Fact]
    public async Task A_selected_row_with_the_focus_shows_its_ring_and_its_cells_mark_inside_it()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open(Fixture, head: StylesheetTag, forcedColors: ForcedColors.Active);
        await page.FocusAsync("#row");
        await page.Keyboard.PressAsync(Keys.ShiftTab);
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("row", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        var ring = await Outline(page, "row");
        var cell = await Outline(page, "cell");
        Assert.Equal("solid", ring[0]);
        Assert.Equal("solid", cell[0]);
        // The cells' mark sits inside the row's ring, not on it.
        Assert.NotEqual(ring[3], cell[3]);
    }

    [Fact]
    public async Task A_button_on_a_row_the_pointer_is_over_is_ringed_off_the_rows_fill()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open(Fixture, head: StylesheetTag, forcedColors: ForcedColors.Active);
        Assert.Equal("none", (await Outline(page, "act"))[0]);
        await page.HoverAsync("#click td:first-child");
        await page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('act')).outlineStyle !== 'none'");
        var ring = await Outline(page, "act");
        Assert.Equal("solid", ring[0]);
    }
}
