using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The focus a toast's close button holds goes on to a neighbour, or back where it came from,
/// when the toast goes or is replaced; a swipe that springs back does not eat the next Enter.
/// </summary>
public class ToastFocusTests : ScriptTestBase
{
    private static Task<string> Active(IPage p) => p.EvaluateAsync<string>("() => document.activeElement.className + '|' + document.activeElement.tagName");

    [Fact]
    public async Task Dismissing_a_toast_with_the_keyboard_moves_the_focus_to_the_next_one()
    {
        if (NoBrowser) return;
        var page = await Open("<button id='b'>Before</button>");
        await Js.Run(page, "() => { sednaUi.toast('One', { timeout: 0 }); sednaUi.toast('Two', { timeout: 0 }); }");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('.toast').length === 2 && ![...document.querySelectorAll('.toast')].some(t => t.hidden)");
        await page.Locator(".toast").First.Locator(".toast-close").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("toast-close|BUTTON", await Active(page));
        Assert.Equal(1, await page.Locator(".toast").CountAsync());
    }

    [Fact]
    public async Task Dismissing_the_last_toast_returns_the_focus_to_where_it_came_from()
    {
        if (NoBrowser) return;
        var page = await Open("<button id='b'>Before</button>");
        await Js.Run(page, "() => sednaUi.toast('One', { timeout: 0 })");
        await page.WaitForSelectorAsync(".toast:not([hidden]) .toast-close");
        await page.FocusAsync("#b");
        await page.Locator(".toast-close").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("b", await page.EvaluateAsync<string>("() => document.activeElement.id"));
    }

    [Fact]
    public async Task Replacing_a_toast_whose_close_button_has_focus_keeps_the_focus_on_its_new_one()
    {
        if (NoBrowser) return;
        var page = await Open("<div></div>");
        await Js.Run(page, "() => { window.id = sednaUi.toast.show('Uploading', { timeout: 0 }); }");
        await page.WaitForSelectorAsync(".toast:not([hidden]) .toast-close");
        await page.Locator(".toast-close").FocusAsync();
        await Js.Run(page, "() => sednaUi.toast.replace(window.id, 'Uploaded', { kind: 'go', timeout: 0 })");
        Assert.Equal("toast-close|BUTTON", await Active(page));
    }

    [Fact]
    public async Task A_swipe_the_platform_cancelled_does_not_eat_the_next_click()
    {
        if (NoBrowser) return;
        var page = await Open("<div></div>", clockPausedAt: new DateTime(2030, 1, 1));
        await Js.Run(page, "() => sednaUi.toast('One', { timeout: 0 })");
        await page.Clock.RunForAsync(500);
        await Js.Run(page, """
            () => { const t = document.querySelector('.toast');
              const ev = (type, x) => t.dispatchEvent(new PointerEvent(type, { pointerId: 3, isPrimary: true, button: 0, clientX: x, clientY: 10, bubbles: true, cancelable: true }));
              ev('pointerdown', 10); ev('pointermove', 60); ev('pointercancel', 60); }
            """);
        // Dispatched: a real press would begin with a pointerdown, which disarms the guard on its own.
        await page.Locator(".toast-close").DispatchEventAsync("click");
        Assert.Equal(0, await page.Locator(".toast").CountAsync());
    }

    [Fact]
    public async Task Replacing_a_toast_the_app_wrote_with_one_the_library_draws_keeps_the_focus()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <template id="t"><div class="toast toast--info"><span data-text></span><button class="toast-close" type="button" aria-label="Dismiss">x</button></div></template>
            """);
        await Js.Run(page, "() => { window.id = sednaUi.toast.present('t', { text: 'Working' }, { timeout: 0 }); }");
        await page.WaitForFunctionAsync("() => !document.querySelector('.toast').hidden");
        await page.Locator(".toast-close").FocusAsync();
        await Js.Run(page, "() => sednaUi.toast.replace(window.id, 'Done', { kind: 'go', timeout: 0 })");
        Assert.Equal("toast-close|BUTTON", await Active(page));
        Assert.Equal("Done", (await page.Locator(".toast-body").TextContentAsync())?.Trim());
    }

    [Fact]
    public async Task Presenting_in_place_of_a_toast_that_holds_the_focus_moves_it_to_the_new_card()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <template id="t"><div class="toast toast--info"><span data-text></span><button class="toast-close" type="button" aria-label="Dismiss">x</button></div></template>
            """);
        await Js.Run(page, "() => { window.id = sednaUi.toast.present('t', { text: 'Working' }, { timeout: 0 }); }");
        await page.WaitForFunctionAsync("() => !document.querySelector('.toast').hidden");
        await page.Locator(".toast-close").FocusAsync();
        await Js.Run(page, "() => sednaUi.toast.present('t', { text: 'Done' }, { timeout: 0, replace: window.id })");
        Assert.Equal("toast-close|BUTTON", await Active(page));
        Assert.Contains("Done", await page.Locator(".toast").TextContentAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Replacing_a_toast_that_holds_the_focus_with_one_that_has_no_control_moves_the_focus_on()
    {
        if (NoBrowser) return;
        var page = await Open("<button id='b'>Before</button>");
        await Js.Run(page, "() => { sednaUi.toast('One', { timeout: 0 }); window.id = sednaUi.toast.show('Two', { timeout: 0 }); }");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('.toast').length === 2 && ![...document.querySelectorAll('.toast')].some(t => t.hidden)");
        await page.Locator(".toast").Nth(1).Locator(".toast-close").FocusAsync();
        await Js.Run(page, "() => sednaUi.toast.replace(window.id, 'Saved', { kind: 'go', timeout: 0, dismissible: false })");
        // No control is left on the replaced toast: the focus goes to the other toast's.
        Assert.Equal("toast-close|BUTTON", await Active(page));
        Assert.Equal(1, await page.Locator(".toast-close").CountAsync());
    }

    [Fact]
    public async Task Replacing_the_only_toast_with_one_that_has_no_control_returns_the_focus_to_where_it_came_from()
    {
        if (NoBrowser) return;
        var page = await Open("<button id='b'>Before</button>");
        await Js.Run(page, "() => { window.id = sednaUi.toast.show('One', { timeout: 0 }); }");
        await page.WaitForFunctionAsync("() => !document.querySelector('.toast').hidden");
        await page.FocusAsync("#b");
        await page.Locator(".toast-close").FocusAsync();
        await Js.Run(page, "() => sednaUi.toast.replace(window.id, 'Saved', { kind: 'go', timeout: 0, dismissible: false })");
        Assert.Equal("b", await page.EvaluateAsync<string>("() => document.activeElement.id"));
    }
}
