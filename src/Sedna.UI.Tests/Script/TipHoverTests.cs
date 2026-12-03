using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The hover-hint bubble can be reached with the pointer, describes its trigger while it
/// shows and leaves nothing behind when it goes; the collapsed rail's labels are those hints.
/// </summary>
public class TipHoverTests : ScriptTestBase
{
    private const string Body = """
        <div style="padding:120px">
          <button type="button" id="b" data-tip="Deletes the order and its reservations">Delete</button>
          <p id="cell" data-tip="Full text of a truncated cell" style="width:100px;margin-top:80px">Full text of a truncated cell</p>
        </div>
        """;

    // The page's clock is paused where a test waits for a hint's delay or for it to stay: the test runs the time.
    private static readonly DateTime Epoch = new(2030, 1, 1);

    private static string Visible => "() => !!document.querySelector('.sedna-tip--visible')";

    [Fact]
    public async Task The_pointer_can_move_onto_the_bubble_without_it_going()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Body, clockPausedAt: Epoch);
        await page.Locator("#b").HoverAsync();
        await page.Clock.RunForAsync(600);
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToBeVisibleAsync();

        var tip = await page.Locator(".sedna-tip").BoundingBoxAsync();
        await page.Mouse.MoveAsync(tip!.X + tip.Width / 2, tip.Y + tip.Height / 2, new() { Steps = 8 });
        await page.Clock.RunForAsync(500);
        Assert.True(await page.EvaluateAsync<bool>(Visible), "The bubble went while the pointer was on it.");

        await page.Mouse.MoveAsync(5, 5);
        await page.Clock.RunForAsync(600);
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToHaveCountAsync(0);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_trigger_is_described_by_the_bubble_while_it_shows_and_the_text_goes_with_it()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Body);
        await page.Keyboard.PressAsync(Keys.Tab);
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToBeVisibleAsync();
        Assert.Equal("sedna-tip", await page.EvaluateAsync<string>("() => document.activeElement.getAttribute('aria-describedby')"));

        await page.Keyboard.PressAsync(Keys.Tab);
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToHaveCountAsync(0);
        Assert.Null(await page.Locator("#b").GetAttributeAsync("aria-describedby"));
        // The bubble holds nothing to be read, and nothing to be reached.
        await page.WaitForFunctionAsync("() => document.querySelector('.sedna-tip').textContent === ''");
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('.sedna-tip').inert"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_click_does_not_show_the_hint_it_is_about_to_dismiss()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Body, clockPausedAt: Epoch);
        var box = await page.Locator("#b").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + 5, box.Y + 5);
        await page.Mouse.DownAsync();
        await page.Clock.RunForAsync(600);
        Assert.False(await page.EvaluateAsync<bool>(Visible));
        await page.Mouse.UpAsync();
        Assert.False(await page.EvaluateAsync<bool>(Visible));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_hinted_text_can_be_selected_with_a_mouse()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Body);
        Assert.NotEqual("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('cell')).userSelect"));
    }

    private const string Rail = """
        <div class="layout" style="height:300px">
          <aside class="sidebar collapsed"><nav class="nav"><div class="nav-scroll">
            <a class="nav-link" id="q" href="#" data-tip="Queue"><i class="ri-inbox-line"></i><span>Queue</span></a>
            <a class="nav-link" href="#" data-tip="Orders"><i class="ri-shopping-bag-3-line"></i><span>Orders</span></a>
          </div></nav></aside>
          <div class="content"><div class="page"><p>Content</p></div></div>
        </div>
        """;

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task A_rail_label_is_the_hint_placed_beside_the_icon_on_the_inline_end(string dir)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($"<div dir=\"{dir}\">{Rail}</div>");
        await page.Locator("#q").HoverAsync();
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToHaveTextAsync("Queue");
        var at = await page.EvaluateAsync<double[]>("""
            () => { const t = document.querySelector('.sedna-tip').getBoundingClientRect();
                    const r = document.getElementById('q').getBoundingClientRect(); return [t.left, t.right, r.left, r.right]; }
            """);
        if (dir == "ltr") Assert.True(at[0] >= at[3] - 1, "The label is not beside the rail's inline end.");
        else Assert.True(at[1] <= at[2] + 1, "The label is not beside the rail's inline end.");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => [...document.querySelectorAll('.sidebar *')].filter(e => getComputedStyle(e, '::after').content.includes('Queue')).length"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task An_expanded_rail_shows_no_hint_that_repeats_its_visible_label()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Rail.Replace("sidebar collapsed", "sidebar", StringComparison.Ordinal), clockPausedAt: Epoch);
        await page.Locator("#q").HoverAsync();
        await page.Clock.RunForAsync(600);
        Assert.False(await page.EvaluateAsync<bool>(Visible), "A hint repeated the label the link shows.");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_rail_label_is_the_name_so_the_hint_does_not_also_describe_it()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Rail);
        await page.Locator("#q").HoverAsync();
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToHaveTextAsync("Queue");
        Assert.Null(await page.Locator("#q").GetAttributeAsync("aria-describedby"));
    }

    [Fact]
    public async Task A_rail_label_shows_on_keyboard_focus()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Rail);
        await page.Keyboard.PressAsync(Keys.Tab);
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToHaveTextAsync("Queue");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_rail_label_shows_after_the_hold_beside_the_icon_and_lingers_after_release()
    {
        if (NoBrowser) return;
        // The page clock is paused: the hold (300 ms) and the linger (1500 ms) last exactly as long as the test runs them.
        var page = await Open(Rail, head: StylesheetTag, clockPausedAt: new DateTime(2030, 1, 1));
        var visible = "() => !!document.querySelector('.sedna-tip--visible')";
        await Js.Run(page, "() => document.getElementById('q').dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'touch', bubbles: true, cancelable: true }))");

        await page.Clock.RunForAsync(250);
        Assert.False(await page.EvaluateAsync<bool>(visible), "The label showed before the hold was long enough.");
        await page.Clock.RunForAsync(100);
        Assert.True(await page.EvaluateAsync<bool>(visible), "The label did not show after the hold.");
        Assert.Equal("Queue", await page.EvaluateAsync<string>("() => document.querySelector('.sedna-tip').textContent"));
        var at = await page.EvaluateAsync<double[]>("""
            () => { const t = document.querySelector('.sedna-tip').getBoundingClientRect(), r = document.getElementById('q').getBoundingClientRect(); return [t.left, r.right]; }
            """);
        Assert.True(at[0] >= at[1] - 1, "The label is not beside the icon on the inline end.");

        await Js.Run(page, "() => document.getElementById('q').dispatchEvent(new PointerEvent('pointerup', { pointerType: 'touch', bubbles: true, cancelable: true }))");
        await page.Clock.RunForAsync(1000);
        Assert.True(await page.EvaluateAsync<bool>(visible), "The label went before its linger ran out.");
        await page.Clock.RunForAsync(800);
        await Assertions.Expect(page.Locator(".sedna-tip--visible")).ToHaveCountAsync(0);
    }
}
