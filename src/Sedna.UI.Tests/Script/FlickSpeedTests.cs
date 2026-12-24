using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A flick is told by how fast the finger went when it lifted, not over the whole press: a sheet or a
/// toast held for a while and then flicked goes, and one moved quickly that stops before it is let go stays.
/// </summary>
public class FlickSpeedTests : ScriptTestBase
{
    /// <summary>Plays pointer events with times of their own: each step is the time in ms, x and y from the start.</summary>
    private const string Play = """
        window.play = (el, steps) => {
          const r = el.getBoundingClientRect(), x = r.x + 40, y = r.y + r.height / 2;
          steps.forEach(([t, dx, dy], i) => {
            const type = i === 0 ? 'pointerdown' : i === steps.length - 1 ? 'pointerup' : 'pointermove';
            const e = new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0, clientX: x + dx, clientY: y + dy });
            Object.defineProperty(e, 'timeStamp', { value: 1000 + t });
            el.dispatchEvent(e);
          });
        };
        """;

    private const string Sheet = """
        <dialog class="drawer sheet" id="sheet" data-sheet aria-label="Route">
          <div class="drawer-header" id="head"><h3>Route</h3></div><div class="drawer-body"><p style="height:400px">Body</p></div>
        </dialog>
        """;

    private async Task<IPage> OpenSheet()
    {
        var page = await Open(Sheet, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await Js.Run(page, $"() => {{ {Play} sheet.showModal(); }}");
        return page;
    }

    [Fact]
    public async Task A_sheet_held_and_then_flicked_closes()
    {
        if (NoBrowser) return;
        var page = await OpenSheet();
        await Js.Run(page, "() => play(head, [[0,0,0],[600,0,5],[620,0,30],[640,0,60],[660,0,80],[662,0,80]])");
        await page.WaitForFunctionAsync("() => !sheet.open");
    }

    [Fact]
    public async Task A_sheet_pulled_quickly_and_held_still_stays_open()
    {
        if (NoBrowser) return;
        var page = await OpenSheet();
        await Js.Run(page, "() => play(head, [[0,0,0],[20,0,30],[40,0,60],[60,0,80],[300,0,80]])");
        Assert.True(await page.EvaluateAsync<bool>("() => sheet.open && sheet.style.transform === ''"));
    }

    [Theory]
    [InlineData("ltr", 1)]
    [InlineData("rtl", -1)]
    public async Task A_toast_held_after_a_slow_pull_and_then_flicked_goes(string dir, int way)
    {
        if (NoBrowser) return;
        var page = await Open("<div></div>", head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await Js.Run(page, $"() => {{ {Play} document.documentElement.dir = '{dir}'; sednaUi.toast('Saved', {{ timeout: 0 }}); }}");
        await page.WaitForSelectorAsync(".toast:not([hidden]) .toast-close", new() { State = WaitForSelectorState.Attached });
        await Js.Run(page, $"() => play(document.querySelector('.toast'), [[0,0,0],[50,{12 * way},0],[900,{14 * way},0],[920,{40 * way},0],[940,{60 * way},0],[941,{60 * way},0]])");
        await page.WaitForFunctionAsync("() => !document.querySelector('.toast')");
    }
}
