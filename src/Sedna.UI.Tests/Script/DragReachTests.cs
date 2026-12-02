using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What a drag leaves for a person who cannot or does not drag, and for a finger: the script
/// move an app's own button calls, the held state a screen reader is told, the outcome of a
/// pointer drop said in the app's words, a held item near an edge of a scroller that scrolls
/// smoothly, and no blocking touch listener on a page that has nothing to drag.
/// </summary>
public class DragReachTests : ScriptTestBase
{
    private const string Queue = """
        <p class="visually-hidden" aria-live="assertive" data-drag-live
           data-drag-drop="Dropped {item} at {position} of {count} in {zone}."
           data-drag-cancel="{item} is back."></p>
        <ul class="drag-list" style="width:300px" data-drag-zone="queue" aria-label="Queue" id="queue">
          <li class="drag-item" data-drag-item="a" id="a"><button class="drag-handle" type="button" data-drag-handle id="ha" aria-label="Move A">A</button> Alpha</li>
          <li class="drag-item" data-drag-item="b" id="b"><button class="drag-handle" type="button" data-drag-handle id="hb" aria-label="Move B">B</button> Bravo</li>
          <li class="drag-item" data-drag-item="c" id="c"><button class="drag-handle" type="button" data-drag-handle id="hc" aria-label="Move C">C</button> Charlie</li>
        </ul>
        <ul class="drag-list" style="width:300px" data-drag-zone="done" data-drag-group="g" aria-label="Done" id="done"></ul>
        """;

    private const string Record = """
        () => {
          window.seen = [];
          for (const t of ['sedna-dragstart', 'sedna-drop', 'sedna-dragend'])
            document.addEventListener(t, e => window.seen.push(t + ':' + e.detail.item + ':' + e.detail.keyboard + ':' + (e.detail.index ?? '') + ':' + (e.detail.to ?? '')));
        }
        """;

    [Fact]
    public async Task A_script_move_sends_the_events_a_drop_does_and_moves_no_node()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Queue);
        await Js.Run(page, Record);

        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('a', 'queue', 2)"));
        Assert.Equal(["sedna-dragstart:a:false:0:", "sedna-drop:a:false:2:queue", "sedna-dragend:a:false:2:"],
            await page.EvaluateAsync<string[]>("() => window.seen"));
        // The app moves the item; the script left the order as it was, and nothing held.
        Assert.Equal(["a", "b", "c"], await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('#queue > li')].map(li => li.id)"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => document.querySelectorAll('[data-dragging], [data-drop-state], [popover]').length"));
        Assert.Equal("Dropped A Alpha at 3 of 3 in Queue.", (await page.EvaluateAsync<string>("() => document.querySelector('[data-drag-live]').textContent")).Trim());

        // Where it already is, in a zone that refuses it, and a cancelled start are no move.
        Assert.False(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('a', 'queue', 0)"));
        Assert.False(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('a', 'done', 0)"));
        Assert.False(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('nobody', 'queue', 0)"));
        await Js.Run(page, "() => document.addEventListener('sedna-dragstart', e => e.preventDefault())");
        Assert.False(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('b', 'queue', 2)"));
    }

    [Fact]
    public async Task A_held_handle_says_so_and_a_pointer_drop_is_announced()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Queue);

        await page.FocusAsync("#ha");
        await page.Keyboard.PressAsync("Space");
        Assert.Equal("true", await page.GetAttributeAsync("#ha", "aria-pressed"));
        await page.Keyboard.PressAsync("Escape");
        Assert.Null(await page.GetAttributeAsync("#ha", "aria-pressed"));

        var box = (await page.Locator("#ha").BoundingBoxAsync())!;
        var to = (await page.Locator("#hc").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 5, box.Y + 5);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X + 5, to.Y + 30, new() { Steps = 10 });
        await Js.Frames(page);
        await page.Mouse.UpAsync();
        Assert.Equal("Dropped A Alpha at 3 of 3 in Queue.", (await page.EvaluateAsync<string>("() => document.querySelector('[data-drag-live]').textContent")).Trim());
    }

    [Fact]
    public async Task A_cancelled_keyboard_drag_leaves_the_focus_in_view()
    {
        if (NoBrowser) return;
        var rows = string.Concat(Enumerable.Range(1, 30).Select(i =>
            $"<li class=\"drag-item\" data-drag-item=\"r{i}\"><button class=\"drag-handle\" type=\"button\" data-drag-handle id=\"h{i}\" aria-label=\"Move {i}\">{i}</button> Row {i}</li>"));
        var (page, _) = await OpenStyled($"<div id=\"box\" style=\"height:240px;overflow:auto\"><ul class=\"drag-list\" data-drag-zone=\"z\" aria-label=\"Rows\">{rows}</ul></div>");

        await page.FocusAsync("#h1");
        await page.Keyboard.PressAsync("Space");
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Escape");
        await Js.ScrollAtRest(page, "#box");
        Assert.True(await page.EvaluateAsync<bool>("""
            () => { const h = document.getElementById('h1').getBoundingClientRect(), b = document.getElementById('box').getBoundingClientRect();
                    return h.top >= b.top - 1 && h.bottom <= b.bottom + 1; }
            """), "The focused handle is outside its scroller.");
    }

    [Fact]
    public async Task A_held_item_near_the_edge_scrolls_a_container_that_scrolls_smoothly()
    {
        if (NoBrowser) return;
        var rows = string.Concat(Enumerable.Range(1, 40).Select(i =>
            $"<li class=\"drag-item\" data-drag-item=\"r{i}\">Row {i}</li>"));
        var (page, _) = await OpenStyled($"<div id=\"box\" style=\"height:240px;overflow:auto;scroll-behavior:smooth\"><ul class=\"drag-list\" data-drag-zone=\"z\" aria-label=\"Rows\">{rows}</ul></div>");

        var box = (await page.Locator("#box").BoundingBoxAsync())!;
        var item = (await page.Locator("[data-drag-item='r1']").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(item.X + 20, item.Y + 8);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(item.X + 20, item.Y + 30, new() { Steps = 3 });
        await page.Mouse.MoveAsync(item.X + 20, box.Y + box.Height - 10, new() { Steps = 6 });
        await page.WaitForFunctionAsync("() => document.getElementById('box').scrollTop > 150");
        await page.Mouse.UpAsync();
    }

    [Fact]
    public async Task A_page_with_nothing_to_drag_has_no_blocking_touch_listener_and_a_zone_has_one()
    {
        if (NoBrowser) return;
        var page = await Open("<p>Nothing to drag</p><div id=\"later\"></div>", beforeLoad: p => p.AddInitScriptAsync("""
            window.__blocking = [];
            const add = EventTarget.prototype.addEventListener;
            EventTarget.prototype.addEventListener = function (type, fn, opts) {
              if (type === 'touchmove' && opts && typeof opts === 'object' && opts.passive === false)
                window.__blocking.push(this === document ? 'document' : this.getAttribute && this.getAttribute('data-drag-zone') || 'other');
              return add.call(this, type, fn, opts);
            };
            """).GetAwaiter().GetResult());
        Assert.Empty(await page.EvaluateAsync<string[]>("() => window.__blocking"));

        await Js.Run(page, "() => { document.getElementById('later').innerHTML = '<ul data-drag-zone=\"z\" aria-label=\"Z\"><li data-drag-item=\"1\">One</li></ul>'; }");
        await page.WaitForFunctionAsync("() => window.__blocking.includes('z')");
        Assert.DoesNotContain("document", await page.EvaluateAsync<string[]>("() => window.__blocking"));
    }
}
