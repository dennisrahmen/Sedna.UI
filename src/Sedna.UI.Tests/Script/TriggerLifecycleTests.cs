using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A panel hanging off a trigger closes when a render removes the trigger, as a hint does
/// (<see cref="TipLayerTests"/>): what pointed at nothing used to stay open.
/// </summary>
public class TriggerLifecycleTests : ScriptTestBase
{
    [Fact]
    public async Task A_menu_closes_when_its_toggle_is_removed()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <div class="menu-anchor">
                <button type="button" id="t" data-menu-toggle aria-expanded="false">Actions</button>
                <div class="menu" id="m" hidden><button class="menu-item" type="button">Copy</button></div>
            </div>
            """);

        await page.Locator("#t").ClickAsync();
        await Assertions.Expect(page.Locator("#m")).ToBeVisibleAsync();

        await Js.Run(page, "() => document.getElementById('t').remove()");

        await Assertions.Expect(page.Locator("#m")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task A_popover_closes_when_its_invoker_is_removed()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <button type="button" id="t" popovertarget="p">Details</button>
            <div class="popover" id="p" popover>Three letters wait to be sent.</div>
            """);

        await page.Locator("#t").ClickAsync();
        await page.WaitForFunctionAsync("() => document.getElementById('p').matches(':popover-open')");

        await Js.Run(page, "() => document.getElementById('t').remove()");

        await page.WaitForFunctionAsync("() => !document.getElementById('p').matches(':popover-open')");
    }

    /// <summary>
    /// A render can remove the invoker in the task that opened the panel, before the panel's `toggle` event is
    /// dispatched. The panel closes all the same: what it hangs off is known when it opens, not when the event arrives.
    /// </summary>
    [Fact]
    public async Task A_popover_closes_when_its_invoker_is_removed_in_the_task_that_opened_it()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <button type="button" id="t" popovertarget="p">Details</button>
            <div class="popover" id="p" popover>Three letters wait to be sent.</div>
            """);

        await Js.Run(page, "() => { const t = document.getElementById('t'); t.click(); t.remove(); }");

        await Assertions.Expect(page.Locator("#p")).Not.ToBeVisibleAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('p').matches(':popover-open')"));
    }

    /// <summary>Counts what waits for an element to leave: opened again and again, a panel leaves no more watches than the first time.</summary>
    [Theory]
    [InlineData("""<div class="menu-anchor"><button type="button" id="t" data-menu-toggle aria-expanded="false">Actions</button><div class="menu" id="m" hidden><button class="menu-item" type="button">Copy</button></div></div>""",
        "() => document.getElementById('t').getAttribute('aria-expanded') === '{0}'", "true", "false")]
    [InlineData("""<button type="button" id="t" popovertarget="p">Details</button><div class="popover" id="p" popover>Three letters.</div>""",
        "() => window.toggled === '{0}'", "open", "closed")]
    public async Task A_panel_opened_again_and_again_waits_once_for_its_trigger(string body, string reached, string open, string closed)
    {
        if (NoBrowser) return;
        var page = await Open(body + """
            <script>document.addEventListener('toggle', e => { window.toggled = e.newState; }, true);</script>
            """);
        await Js.Run(page, """
            () => {
                const watch = sednaUi._.layer.whenGone;
                window.live = 0;
                sednaUi._.layer.whenGone = (el, fn) => { live++; const stop = watch(el, fn); return () => { live--; stop(); }; };
            }
            """);
        var once = 0;
        for (var i = 0; i < 5; i++)
        {
            await Js.Run(page, "() => document.getElementById('t').click()");
            await page.WaitForFunctionAsync(reached.Replace("{0}", open, StringComparison.Ordinal));
            var live = await page.EvaluateAsync<int>("() => live");
            if (i == 0) once = live;
            Assert.True(live > 0 && live == once, $"Opened {i + 1} times, {live} watches wait where the first opening left {once}.");
            await Js.Run(page, "() => document.getElementById('t').click()");
            await page.WaitForFunctionAsync(reached.Replace("{0}", closed, StringComparison.Ordinal));
        }
        Assert.Equal(0, await page.EvaluateAsync<int>("() => live"));
    }
}
