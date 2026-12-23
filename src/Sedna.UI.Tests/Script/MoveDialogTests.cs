using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>A floating window that never blocks the page, moved by its header, the arrow keys or the app's own button.</summary>
public class MoveDialogTests : ScriptTestBase
{
    private static string Window(string id) => $"""
        <dialog class="modal modal--sm modal--floating" data-modeless data-movable id="{id}" aria-labelledby="{id}-t">
          <form method="dialog"><div class="modal-header" id="{id}-head">
            <button class="btn btn--icon btn--sm" type="button" data-move-handle id="{id}-grip" aria-label="Move"><i class="ri-drag-move-2-line"></i></button>
            <h3 id="{id}-t">Late start</h3><button class="modal-close" id="{id}-close" aria-label="Close">x</button></div>
          <div class="modal-body"><p>Go on working.</p></div></form></dialog>
        """;

    private async Task<IPage> OpenWindows(params string[] ids)
    {
        var (page, _) = await OpenStyled("""<button id="behind" type="button" onclick="this.dataset.hit = 1" style="position:fixed; inset-block-end:0; inset-inline-start:0">Save</button>""" + string.Concat(ids.Select(Window)));
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        foreach (var id in ids) await Js.Run(page, $"() => {{ window.sednaUi.modal.show('{id}'); }}");
        await Settled(page);
        return page;
    }

    private static Task Settled(IPage page) => page.WaitForFunctionAsync("() => document.getAnimations().length === 0");

    private static Task<double[]> Box(IPage page, string id) => page.EvaluateAsync<double[]>("id => { const r = document.getElementById(id).getBoundingClientRect(); return [r.left, r.top, r.right, r.bottom]; }", id);

    [Fact]
    public async Task A_floating_window_leaves_the_page_usable_and_stands_under_the_modal_rung()
    {
        if (NoBrowser) return;
        var page = await OpenWindows("a");
        await page.ClickAsync("#behind");
        var r = await page.EvaluateAsync<string[]>("() => { const d = document.getElementById('a'), c = getComputedStyle(d); return [document.getElementById('behind').dataset.hit, String(d.matches(':modal')), c.position, c.zIndex]; }");
        Assert.Equal(["1", "false", "fixed", "490"], r);
    }

    [Fact]
    public async Task The_header_drags_the_window_and_never_leaves_the_screen()
    {
        if (NoBrowser) return;
        var page = await OpenWindows("a");
        var before = await Box(page, "a");
        var title = await Box(page, "a-t");
        float x = (float)(title[0] + 30), y = (float)((title[1] + title[3]) / 2);
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 40, y + 60);
        var moved = await Box(page, "a");
        Assert.Equal(before[0] + 40, moved[0], 1.0);
        Assert.Equal(before[1] + 60, moved[1], 1.0);

        await page.Mouse.MoveAsync(-4000, -4000);
        var head = await Box(page, "a-head");
        Assert.InRange(head[1], -0.5, 1);
        Assert.True(head[2] >= 47);
        await page.Mouse.MoveAsync(9000, 9000);
        head = await Box(page, "a-head");
        var size = await page.EvaluateAsync<double[]>("() => [document.documentElement.clientWidth, document.documentElement.clientHeight]");
        Assert.True(head[0] <= size[0] - 47 && head[3] <= size[1] + 0.5);

        // Escape gives the drag up and closes nothing.
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        var back = await Box(page, "a");
        Assert.Equal(before[0], back[0], 1.0);
        Assert.Equal(before[1], back[1], 1.0);
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('a').open"));
    }

    [Fact]
    public async Task The_arrow_keys_the_script_and_home_move_it_too()
    {
        if (NoBrowser) return;
        var page = await OpenWindows("a");
        var before = await Box(page, "a");
        await page.FocusAsync("#a-grip");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Shift+ArrowDown");
        var moved = await Box(page, "a");
        Assert.Equal(before[0] + 16, moved[0], 1.0);
        Assert.Equal(before[1] + 64, moved[1], 1.0);
        await page.Keyboard.PressAsync("Home");
        Assert.Equal(before[1], (await Box(page, "a"))[1], 1.0);
        Assert.True(await page.EvaluateAsync<bool>("() => window.sednaUi.move.by('a', -20, 10)"));
        Assert.Equal(before[0] - 20, (await Box(page, "a"))[0], 1.0);
        Assert.True(await page.EvaluateAsync<bool>("() => window.sednaUi.move.reset('a')"));
        Assert.False(await page.EvaluateAsync<bool>("() => window.sednaUi.move.by('nothing', 1, 1)"));
    }

    [Fact]
    public async Task A_press_on_a_control_in_the_header_is_the_controls()
    {
        if (NoBrowser) return;
        var page = await OpenWindows("a");
        await page.ClickAsync("#a-close");
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('a').open"));
    }

    [Fact]
    public async Task A_second_window_opens_a_step_away_and_a_freed_place_is_used_again()
    {
        if (NoBrowser) return;
        var page = await OpenWindows("a", "b");
        var (a, b) = (await Box(page, "a"), await Box(page, "b"));
        Assert.Equal(a[0] + 24, b[0], 1.0);
        Assert.Equal(a[1] + 24, b[1], 1.0);
        await Js.Run(page, "() => { window.sednaUi.modal.close('a'); window.sednaUi.modal.close('b'); window.sednaUi.modal.show('b'); }");
        await Settled(page);
        Assert.Equal(a[0], (await Box(page, "b"))[0], 1.0);
    }

    private const string Head = "id => { const r = document.getElementById(id + '-head').getBoundingClientRect(); return [r.left, r.top]; }";

    [Fact]
    public async Task A_window_closed_under_the_pointer_is_not_still_held_when_it_opens_again()
    {
        if (NoBrowser) return;
        var page = await OpenWindows("a");
        var at = await page.EvaluateAsync<double[]>(Head, "a");
        await page.Mouse.MoveAsync((float)at[0] + 80, (float)at[1] + 12);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync((float)at[0] + 110, (float)at[1] + 22);
        await Js.Run(page, "() => document.getElementById('a').close()");
        await Js.Frames(page);
        await Js.Run(page, "() => { sednaUi.modal.show('a'); }");
        await Settled(page);
        await Js.Frames(page);
        var opened = await page.EvaluateAsync<double[]>(Head, "a");
        await page.Mouse.MoveAsync((float)at[0] + 200, (float)at[1] + 60);
        Assert.Equal(opened, await page.EvaluateAsync<double[]>(Head, "a"));
        await page.Mouse.UpAsync();
    }

    [Fact]
    public async Task A_secondary_click_with_Control_does_not_take_hold_of_a_window()
    {
        if (NoBrowser) return;
        var page = await OpenWindows("a");
        Assert.False(await page.EvaluateAsync<bool>("""
            () => {
                const head = document.getElementById('a-head'), r = head.getBoundingClientRect();
                const e = new PointerEvent('pointerdown', { bubbles: true, cancelable: true, button: 0, buttons: 1, ctrlKey: true,
                    pointerId: 1, clientX: r.left + 80, clientY: r.top + 10 });
                head.dispatchEvent(e);
                const before = head.getBoundingClientRect().left;
                document.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, buttons: 1, pointerId: 1, clientX: r.left + 160, clientY: r.top + 10 }));
                return head.getBoundingClientRect().left !== before;
            }
            """));
    }

    [Fact]
    public async Task Windows_rendered_open_are_stepped_and_kept_in_reach()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled((Window("a") + Window("b")).Replace("<dialog", "<dialog open", StringComparison.Ordinal)
            .Replace("id=\"b\"", "id=\"b\" style=\"--move-x: -5000px; --move-y: 0px\"", StringComparison.Ordinal));
        await Settled(page);
        Assert.True((await Box(page, "b"))[2] > 0, "The window is out of the reader's reach.");
        Assert.NotEqual(await page.EvaluateAsync<string>("() => document.getElementById('a').style.getPropertyValue('--float-index')"),
            await page.EvaluateAsync<string>("() => document.getElementById('b').style.getPropertyValue('--float-index')"));
        Assert.Empty(errors);
    }
}
