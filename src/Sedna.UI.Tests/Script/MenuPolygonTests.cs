using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A submenu is held for a pointer heading for it, inside the polygon of the pointer's position and
/// the submenu's four corners, and let go when the pointer leaves the polygon or rests; the row the
/// pointer is on then opens its own submenu at once. Real mouse movement, in a menu at a trigger and
/// at the pointer, left to right and right to left.
/// </summary>
public class MenuPolygonTests : ScriptTestBase
{
    private static string Rows => """
          <button class="menu-item" id="first" type="button">Copy</button>
          <div class="menu-sub-anchor">
            <button class="menu-item" id="s1" type="button" data-menu-sub aria-expanded="false">Status</button>
            <div class="menu menu-sub" id="m1">
              <button class="menu-item" id="o1" type="button">Open</button><button class="menu-item" type="button">Waiting</button>
              <button class="menu-item" type="button">Shipped</button><button class="menu-item" type="button">On hold</button>
              <button class="menu-item" type="button">Returned</button><button class="menu-item" id="o6" type="button">Cancelled</button>
            </div>
          </div>
          <div class="menu-sub-anchor">
            <button class="menu-item" id="s2" type="button" data-menu-sub aria-expanded="false">Owner</button>
            <div class="menu menu-sub" id="m2"><button class="menu-item" id="p1" type="button">Alex</button></div>
          </div>
          <button class="menu-item" id="last" type="button">Delete</button>
        """;

    private static string Page(bool atPointer, bool rtl, string delay) => atPointer
        ? $"""
            <div dir="{(rtl ? "rtl" : "ltr")}" style="--menu-sub-close-delay: {delay}">
              <div id="row" data-menu-context="m" style="padding:60px 0 60px 400px">Row</div>
              <div class="menu" id="m" popover>{Rows}</div>
            </div>
            """
        : $"""
            <div dir="{(rtl ? "rtl" : "ltr")}" style="padding:60px 400px; --menu-sub-close-delay: {delay}">
              <div class="menu-anchor">
                <button type="button" id="t" data-menu-toggle aria-expanded="false">Actions</button>
                <div class="menu" hidden>{Rows}</div>
              </div>
            </div>
            """;

    private static readonly DateTime Epoch = new(2030, 1, 1);

    public static TheoryData<bool, bool> Cases() => new() { { false, false }, { false, true }, { true, false }, { true, true } };

    private static async Task<IPage> Opened(MenuPolygonTests t, bool atPointer, bool rtl, string delay)
    {
        // The page's clock is paused: a rest timeout or a hover delay runs only when the test runs the clock,
        // so no machine is too slow for a glide, or fast enough to cut one short.
        var (page, _) = await t.OpenStyled(Page(atPointer, rtl, delay), clockPausedAt: Epoch);
        if (atPointer) await page.Mouse.ClickAsync(rtl ? 700 : 500, 60, new() { Button = MouseButton.Right });
        else await page.ClickAsync("#t");
        await page.Clock.RunForAsync(10);   // a menu at the pointer is placed on a timer of zero
        return page;
    }

    private static async Task<(float X, float Y)> Centre(IPage page, string selector)
    {
        var b = await page.Locator(selector).BoundingBoxAsync();
        return (b!.X + b.Width / 2, b.Y + b.Height / 2);
    }

    private static Task<bool> Shown(IPage page, string id) =>
        page.EvaluateAsync<bool>($"() => getComputedStyle(document.getElementById('{id}')).display !== 'none'");

    // Moves the pointer in even steps, each followed by `pauseMs` of the page's own time, which the test runs.
    private static async Task Glide(IPage page, (float X, float Y) from, (float X, float Y) to, int steps, int pauseMs, Func<Task>? each = null)
    {
        for (var i = 1; i <= steps; i++)
        {
            await page.Mouse.MoveAsync(from.X + (to.X - from.X) * i / steps, from.Y + (to.Y - from.Y) * i / steps);
            if (each is not null) await each();
            await page.Clock.RunForAsync(pauseMs);
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_slow_diagonal_from_a_row_to_its_submenu_across_the_neighbouring_row_keeps_the_submenu(bool atPointer, bool rtl)
    {
        if (NoBrowser) return;
        // 250 ms of rest is allowed; the move takes more than that in all, a step at a time.
        var page = await Opened(this, atPointer, rtl, "250ms");
        await page.HoverAsync("#s1");
        Assert.True(await Shown(page, "m1"));

        var start = await Centre(page, "#s1");
        var end = await Centre(page, "#o6");
        var neighbourSeen = false;
        await Glide(page, start, end, 10, 70, async () =>
        {
            Assert.True(await Shown(page, "m1"), "The submenu went while the pointer was on its way.");
            // The neighbour's row is crossed on the way down, and its submenu does not cover the held one.
            neighbourSeen |= await page.EvaluateAsync<bool>("() => document.getElementById('s2').matches(':hover')");
            Assert.False(await Shown(page, "m2"), "The neighbour's submenu opened while the pointer was heading for another.");
        });
        Assert.True(neighbourSeen, "The path did not cross the neighbouring row; the test proves nothing.");
        Assert.True(await Shown(page, "m1"));
        Assert.Equal("true", await page.GetAttributeAsync("#s1", "aria-expanded"));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Leaving_the_polygon_for_the_neighbour_opens_its_submenu_at_once(bool atPointer, bool rtl)
    {
        if (NoBrowser) return;
        // 5 s of rest: only leaving the polygon can open the neighbour's submenu now.
        var page = await Opened(this, atPointer, rtl, "5s");
        await page.HoverAsync("#s1");
        Assert.True(await Shown(page, "m1"));

        await page.Mouse.MoveAsync((await Centre(page, "#s2")).X, (await Centre(page, "#s2")).Y, new() { Steps = 4 });
        Assert.True(await Shown(page, "m2"), "The neighbour's submenu did not open on leaving the polygon.");
        Assert.False(await Shown(page, "m1"), "The held submenu stayed after the pointer left the polygon.");
        Assert.Equal("true", await page.GetAttributeAsync("#s2", "aria-expanded"));
        Assert.Equal("false", await page.GetAttributeAsync("#s1", "aria-expanded"));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_resting_pointer_settles_and_the_submenu_goes(bool atPointer, bool rtl)
    {
        if (NoBrowser) return;
        var page = await Opened(this, atPointer, rtl, "200ms");
        await page.HoverAsync("#s1");
        // Onto the neighbouring row, on its side towards the submenu, and no further: the pointer is in
        // the polygon and rests there, so the held submenu goes after the rest and the row opens its own.
        var s2 = await page.Locator("#s2").BoundingBoxAsync();
        await page.Mouse.MoveAsync(rtl ? s2!.X + 4 : s2!.X + s2.Width - 4, s2.Y + s2.Height / 2);
        Assert.True(await Shown(page, "m1"), "The submenu went before the pointer had rested.");
        await page.Clock.RunForAsync(150);
        Assert.True(await Shown(page, "m1"), "The submenu went before the rest was over.");
        await page.Clock.RunForAsync(100);
        await page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('m1')).display === 'none'");
        await page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('m2')).display !== 'none'");
        Assert.Equal("false", await page.GetAttributeAsync("#s1", "aria-expanded"));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_zero_rest_closes_at_once(bool atPointer, bool rtl)
    {
        if (NoBrowser) return;
        var page = await Opened(this, atPointer, rtl, "0ms");
        await page.HoverAsync("#s1");
        await page.HoverAsync("#last");
        Assert.False(await Shown(page, "m1"));
    }
}
