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
            document.addEventListener(t, e => { window.seen.push(t + ':' + e.detail.item + ':' + e.detail.keyboard + ':' + (e.detail.index ?? '') + ':' + (e.detail.to ?? '')); (window.zones ??= []).push(e.detail.zone); });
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

    [Fact]
    public async Task A_refused_script_move_says_nothing_and_one_that_lands_is_said_as_a_drop_is()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Queue);
        var live = "() => document.querySelector('[data-drag-live]').textContent.trim()";
        Assert.False(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('a', 'done', 0)"));   // 'done' takes nothing from queue
        Assert.Equal("", await page.EvaluateAsync<string>(live));
        Assert.False(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('a', 'queue', 0)"));  // already there
        Assert.Equal("", await page.EvaluateAsync<string>(live));
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('a', 'queue', 2)"));
        Assert.Equal("Dropped A Alpha at 3 of 3 in Queue.", await page.EvaluateAsync<string>(live));
    }

    [Fact]
    public async Task An_id_given_with_a_zone_is_the_one_inside_that_zone_and_without_one_the_first_in_the_document()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <ul data-drag-zone="one" id="one"><li data-drag-item="x" id="x1">One</li><li data-drag-item="y" id="y1">Why</li></ul>
            <ul data-drag-zone="two" id="two"><li data-drag-item="x" id="x2">Two</li><li data-drag-item="y" id="y2">Why</li></ul>
            """);
        await Js.Run(page, Record);

        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('x', 'two', 1)"));
        Assert.StartsWith("sedna-dragstart:x:false:0:", (await page.EvaluateAsync<string[]>("() => window.seen"))[0], StringComparison.Ordinal);
        // The drag started on the item inside 'two' — its zone is the one it was lifted from — not the first x in the page.
        Assert.Equal("two", await page.EvaluateAsync<string>("() => window.zones[0]"));

        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('y', 'one', 0)"));
        Assert.Equal("one", await page.EvaluateAsync<string>("() => window.zones[3]"));
    }

    [Fact]
    public async Task A_slot_takes_a_script_move_whole_and_says_so()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <p class="visually-hidden" aria-live="assertive" data-drag-live data-drag-drop="{item} moved to {zone}." data-drag-cancel="{item} stays."></p>
            <div class="sedna-row">
              <div id="s1" style="width:100px;height:40px" data-drag-zone="s1" data-drag-group="cal" data-drag-axis="slot" data-drag-label="Monday"><span data-drag-item="e1" data-drag-label="Stand-up" id="e1">Stand-up</span></div>
              <div id="s2" style="width:100px;height:40px" data-drag-zone="s2" data-drag-group="cal" data-drag-axis="slot" data-drag-label="Tuesday"></div>
            </div>
            """);
        await Js.Run(page, "() => { window.seen = []; for (const t of ['sedna-dragstart', 'sedna-drop', 'sedna-dragend']) document.addEventListener(t, e => window.seen.push(t + ':' + e.detail.item + ':' + e.detail.keyboard + ':' + (e.detail.to ?? ''))); }");
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('e1', 's2')"));
        Assert.Equal(["sedna-dragstart:e1:false:", "sedna-drop:e1:false:s2", "sedna-dragend:e1:false:"], await page.EvaluateAsync<string[]>("() => window.seen"));
        Assert.Equal("Stand-up moved to Tuesday.", (await page.EvaluateAsync<string>("() => document.querySelector('[data-drag-live]').textContent")).Trim());
        // Onto the slot it is in: nothing moves, and nothing is said.
        await Js.Run(page, "() => { document.querySelector('[data-drag-live]').textContent = ''; window.seen = []; }");
        Assert.False(await page.EvaluateAsync<bool>("() => sednaUi.drag.move('e1', 's1')"));
        Assert.Equal("", (await page.EvaluateAsync<string>("() => document.querySelector('[data-drag-live]').textContent")).Trim());
    }
}
