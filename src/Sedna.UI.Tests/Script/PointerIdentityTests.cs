using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A gesture follows the one pointer that began it: another pointer's move does not carry the
/// held thing along and another pointer's release does not end it. Each pointer-driven part
/// is pressed with the mouse and then sent a move and a release from a pointer of another id;
/// <c>InputGuardScanTests</c> holds every other part to the same rule by reading it.
/// </summary>
public class PointerIdentityTests : ScriptTestBase
{
    /// <summary>A move and a release from a pointer that is not the mouse, at the given point.</summary>
    private static Task SendForeign(IPage page, double x, double y, string target = "body") =>
        page.EvaluateAsync($$"""
            () => {
              const send = type => document.querySelector('{{target}}').dispatchEvent(new PointerEvent(type, {
                pointerId: 77, pointerType: 'touch', isPrimary: false,
                clientX: {{x.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, clientY: {{y.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, bubbles: true, cancelable: true }));
              send('pointermove');
              send('pointerup');
            }
            """);

    [Fact]
    public async Task A_drag_ignores_a_move_and_a_release_from_another_pointer()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <ul class="drag-list" data-drag-zone="q" aria-label="Queue" style="width:300px">
              <li class="drag-item" data-drag-item="1" id="one">One</li>
              <li class="drag-item" data-drag-item="2">Two</li>
              <li class="drag-item" data-drag-item="3">Three</li>
            </ul>
            """);
        var box = (await page.Locator("#one").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 20, box.Y + 10);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + 20, box.Y + 30, new() { Steps = 4 });
        await Js.Frames(page);
        Assert.Equal("1", await page.EvaluateAsync<string>("() => sednaUi.drag.active()"));
        var at = await page.EvaluateAsync<string>("() => document.getElementById('one').style.getPropertyValue('--drag-y')");

        await SendForeign(page, box.X + 20, box.Y + 150);
        await Js.Frames(page);
        Assert.Equal("1", await page.EvaluateAsync<string>("() => sednaUi.drag.active()"));
        Assert.Equal(at, await page.EvaluateAsync<string>("() => document.getElementById('one').style.getPropertyValue('--drag-y')"));

        await page.Mouse.UpAsync();
        Assert.Null(await page.EvaluateAsync<string?>("() => sednaUi.drag.active()"));
    }

    [Fact]
    public async Task A_resize_ignores_a_move_and_a_release_from_another_pointer()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div style="width:400px"><div class="card card--resizable" id="card">
              <div class="card-body"><p style="height:600px">Rows</p></div>
              <div class="card-resize" id="h" data-resize="--card-height" role="separator" aria-orientation="horizontal"
                   aria-label="Resize" aria-valuemin="120" aria-valuemax="400" tabindex="0"></div>
            </div></div>
            """);
        var grip = (await page.Locator("#h").BoundingBoxAsync())!;
        var x = grip.X + grip.Width / 2; var y = grip.Y + grip.Height / 2;
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y - 40, new() { Steps = 4 });
        var held = await page.EvaluateAsync<double>("() => document.getElementById('card').getBoundingClientRect().height");

        await SendForeign(page, x, y + 100, "#h");
        Assert.Equal(held, await page.EvaluateAsync<double>("() => document.getElementById('card').getBoundingClientRect().height"), 1);
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('h').hasAttribute('data-resizing')"));

        await page.Mouse.UpAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('h').hasAttribute('data-resizing')"));
    }

    [Fact]
    public async Task A_sheet_drag_ignores_a_move_and_a_release_from_another_pointer()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <dialog id="sheet" class="drawer sheet" data-sheet aria-labelledby="t">
              <div class="drawer-header"><h3 id="t">Route</h3></div><div class="drawer-body"><p>Depot</p></div>
            </dialog>
            """);
        await Js.Run(page, "() => document.getElementById('sheet').showModal()");
        await Js.Frames(page);
        await Js.Run(page, """
            () => {
              const grip = document.querySelector('#sheet .drawer-header'), r = grip.getBoundingClientRect();
              window.fire = (type, dy, id) => grip.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: id,
                pointerType: 'mouse', button: 0, isPrimary: id === 7, clientX: r.left + r.width / 2, clientY: r.top + r.height / 2 + dy }));
              fire('pointerdown', 0, 7);
              fire('pointermove', 40, 7);
            }
            """);
        var moved = await page.EvaluateAsync<string>("() => document.getElementById('sheet').style.transform");
        Assert.NotEqual("", moved);

        await Js.Run(page, "() => { fire('pointermove', 300, 77); fire('pointerup', 300, 77); }");
        Assert.Equal(moved, await page.EvaluateAsync<string>("() => document.getElementById('sheet').style.transform"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('sheet').open"));

        await Js.Run(page, "() => fire('pointercancel', 40, 7)");
        Assert.Equal("", await page.EvaluateAsync<string>("() => document.getElementById('sheet').style.transform"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('sheet').open"));
    }
}
