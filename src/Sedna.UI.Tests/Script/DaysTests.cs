using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A picker's grid of days, months or years is one tab stop with the arrow keys (23-days.js): the stop is the chosen
/// button, Left and Right step by one, Up and Down by a row, Home and End to the ends of the row, a disabled button
/// is passed over, and a right-to-left grid mirrors.
/// </summary>
public class DaysTests : ScriptTestBase
{
    private static string Month(string dir = "ltr") => $$"""
        <div dir="{{dir}}" style="width:320px">
          <button type="button" id="before">Before</button>
          <div class="cal-month cal-month--mini" id="m">
            <div class="cal-row"><span class="cal-day cal-day--outside"></span>
              <button class="cal-day" type="button" id="d1" aria-pressed="false" disabled>1</button><button class="cal-day" type="button" id="d2" aria-pressed="false">2</button>
              <button class="cal-day" type="button" id="d3" aria-pressed="false">3</button><button class="cal-day" type="button" id="d4" aria-pressed="false">4</button>
              <button class="cal-day" type="button" id="d5" aria-pressed="false">5</button><button class="cal-day" type="button" id="d6" aria-pressed="false">6</button></div>
            <div class="cal-row">
              <button class="cal-day" type="button" id="d7" aria-pressed="false">7</button><button class="cal-day" type="button" id="d8" aria-pressed="true">8</button>
              <button class="cal-day" type="button" id="d9" aria-pressed="false">9</button><button class="cal-day" type="button" id="d10" aria-pressed="false">10</button>
              <button class="cal-day" type="button" id="d11" aria-pressed="false">11</button><button class="cal-day" type="button" id="d12" aria-pressed="false">12</button>
              <button class="cal-day" type="button" id="d13" aria-pressed="false">13</button></div>
          </div>
          <button type="button" id="after">After</button>
        </div>
        """;

    private static Task<string> Active(IPage page) => page.EvaluateAsync<string>("() => document.activeElement.id");

    private static Task<string[]> Stops(IPage page) =>
        page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('#m .cal-day[tabindex=\"0\"]')].map(b => b.id)");

    [Fact]
    public async Task The_grid_is_one_tab_stop_at_the_chosen_day_and_the_arrows_move_it()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Month());
        Assert.Equal(["d8"], await Stops(page));

        await page.FocusAsync("#before");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("d8", await Active(page));
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("after", await Active(page));

        await page.FocusAsync("#d8");
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("d9", await Active(page));
        Assert.Equal(["d9"], await Stops(page));
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("d7", await Active(page));

        // A row up: the day above across, and past a disabled one.
        await page.Keyboard.PressAsync("ArrowUp");
        Assert.Equal("d2", await Active(page));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("d2", await Active(page));            // d1 is disabled and the outside cell is no button
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("d9", await Active(page));            // d2 is in the third column, as d9 is
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("d7", await Active(page));
        await page.Keyboard.PressAsync("End");
        Assert.Equal("d13", await Active(page));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_right_to_left_grid_mirrors_left_and_right_and_home_and_end()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Month("rtl"));
        await page.FocusAsync("#d8");
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("d9", await Active(page));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("d8", await Active(page));
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("d13", await Active(page));
    }

    [Fact]
    public async Task A_grid_of_months_and_one_of_events_are_handled_as_they_should_be()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="cal-months" id="months" style="width:300px">
              <button class="cal-pick" type="button" id="jan" aria-pressed="false">Jan</button><button class="cal-pick" type="button" id="feb" aria-pressed="true">Feb</button>
              <button class="cal-pick" type="button" id="mar" aria-pressed="false">Mar</button><button class="cal-pick" type="button" id="apr" aria-pressed="false">Apr</button>
              <button class="cal-pick" type="button" id="may" aria-pressed="false">May</button><button class="cal-pick" type="button" id="jun" aria-pressed="false">Jun</button>
            </div>
            <div class="cal-month" id="events"><div class="cal-row"><div class="cal-day"><a href="#a" id="ev">Stand-up</a></div></div></div>
            """);
        Assert.Equal("0", await page.GetAttributeAsync("#feb", "tabindex"));
        Assert.Equal("-1", await page.GetAttributeAsync("#jan", "tabindex"));
        await page.FocusAsync("#feb");
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("may", await Active(page));    // the same column, the row below
        await page.Keyboard.PressAsync("ArrowUp");
        Assert.Equal("feb", await Active(page));
        // Days that are not buttons are left as they are.
        Assert.Null(await page.GetAttributeAsync("#ev", "tabindex"));
    }

    [Fact]
    public async Task The_stop_follows_what_the_app_marks_chosen_when_the_reader_is_elsewhere()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Month());
        await Js.Run(page, "() => { document.getElementById('d8').setAttribute('aria-pressed', 'false'); document.getElementById('d12').setAttribute('aria-pressed', 'true'); }");
        await page.WaitForFunctionAsync("() => document.getElementById('d12').getAttribute('tabindex') === '0'");
        Assert.Equal(["d12"], await Stops(page));
    }

    [Fact]
    public async Task An_arrow_at_the_edge_goes_on_to_the_page_and_a_day_marked_aria_disabled_is_passed_over()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Month());
        await page.EvaluateAsync<bool>("() => { document.getElementById('d9').setAttribute('aria-disabled', 'true'); return true; }");
        await page.FocusAsync("#d8");
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("d10", await Active(page));            // d9 is aria-disabled

        // The first enabled day of the grid has nothing before it: the key is not taken.
        await page.FocusAsync("#d2");
        var taken = await page.EvaluateAsync<bool>("""
            () => { const e = new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true, cancelable: true });
                    document.getElementById('d2').dispatchEvent(e); return e.defaultPrevented; }
            """);
        Assert.False(taken);
        Assert.Equal("d2", await Active(page));
        var up = await page.EvaluateAsync<bool>("""
            () => { const e = new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true, cancelable: true });
                    document.getElementById('d2').dispatchEvent(e); return e.defaultPrevented; }
            """);
        Assert.False(up);
        var last = await page.EvaluateAsync<bool>("""
            () => { const e = new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true });
                    document.getElementById('d13').dispatchEvent(e); return e.defaultPrevented; }
            """);
        Assert.False(last);
    }
}
