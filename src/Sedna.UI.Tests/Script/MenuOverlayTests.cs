using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// The state of a submenu, the arrow keys from a menu's button, where focus goes after a
/// choice, where a menu opened by its button sits, a touch long press, and the delay a
/// submenu keeps after the pointer leaves its row.
/// </summary>
public class MenuOverlayTests : ScriptTestBase
{
    // Every wait on a timer below is the page's own clock, paused and run by the test: no machine is slow enough to
    // cut a delay short or fast enough to pass one that should have held.
    private static readonly DateTime Epoch = new(2030, 1, 1);

    private const string Dropdown = """
        <div style="padding:80px; --menu-sub-close-delay: 1500ms">
          <div class="menu-anchor">
            <button type="button" id="t" data-menu-toggle aria-expanded="false">Actions</button>
            <div class="menu" hidden>
              <button class="menu-item" id="first" type="button">Copy</button>
              <div class="menu-sub-anchor" id="a1">
                <button class="menu-item" id="s1" type="button" data-menu-sub aria-expanded="false">Status</button>
                <div class="menu menu-sub" id="m1"><button class="menu-item" id="o1" type="button">Open</button></div>
              </div>
              <div class="menu-sub-anchor" id="a2">
                <button class="menu-item" id="s2" type="button" data-menu-sub aria-expanded="false">Owner</button>
                <div class="menu menu-sub" id="m2"><button class="menu-item" id="o2" type="button">Alex</button></div>
              </div>
              <button class="menu-item" id="last" type="button">Delete</button>
            </div>
          </div>
        </div>
        """;

    private static Task<string> Active(IPage p) => p.EvaluateAsync<string>("() => document.activeElement.id");
    private static Task<bool> Shown(IPage p, string id) => p.EvaluateAsync<bool>($"() => getComputedStyle(document.getElementById('{id}')).display !== 'none'");

    [BrowserFact]
    public async Task A_submenu_says_whether_it_is_open_and_Escape_and_ArrowLeft_close_one_level()
    {
        var (page, errors) = await OpenStyled(Dropdown);
        await page.FocusAsync("#t");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("s1", await Active(page));
        // Focused, so shown, so true.
        Assert.Equal("true", await page.GetAttributeAsync("#s1", "aria-expanded"));
        Assert.True(await Shown(page, "m1"));

        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("o1", await Active(page));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("s1", await Active(page));
        Assert.Equal("false", await page.GetAttributeAsync("#s1", "aria-expanded"));
        Assert.False(await Shown(page, "m1"));

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("s1", await Active(page));
        Assert.False(await Shown(page, "m1"));
        Assert.Equal("true", await page.GetAttributeAsync("#t", "aria-expanded"));   // the dropdown stays open
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("false", await page.GetAttributeAsync("#t", "aria-expanded"));
        Assert.Empty(errors);
    }

    [BrowserTheory]
    [InlineData("ArrowDown", "first")]
    [InlineData("ArrowUp", "last")]
    public async Task An_arrow_key_on_the_button_opens_the_menu_and_enters_it(string key, string landsOn)
    {
        var (page, errors) = await OpenStyled(Dropdown);
        await page.FocusAsync("#t");
        await page.Keyboard.PressAsync(key);
        Assert.Equal("true", await page.GetAttributeAsync("#t", "aria-expanded"));
        Assert.Equal(landsOn, await Active(page));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => Math.round(window.scrollY)"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Enter_on_the_button_opens_it_with_the_focus_where_it_was()
    {
        var (page, errors) = await OpenStyled(Dropdown);
        await page.FocusAsync("#t");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("true", await page.GetAttributeAsync("#t", "aria-expanded"));
        Assert.Equal("t", await Active(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Choosing_an_item_by_keyboard_returns_the_focus_to_the_button()
    {
        var (page, errors) = await OpenStyled(Dropdown);
        await page.FocusAsync("#t");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => document.activeElement.id === 't'");
        Assert.Equal("false", await page.GetAttributeAsync("#t", "aria-expanded"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_menu_opened_by_its_button_sits_against_the_button()
    {
        var (page, errors) = await OpenStyled("""
            <div style="padding:200px 300px">
              <button type="button" id="b" popovertarget="pm">More</button>
              <div class="menu" id="pm" popover><button class="menu-item" type="button">Copy</button></div>
            </div>
            """);
        await page.ClickAsync("#b");
        var gap = await page.EvaluateAsync<double[]>("""
            () => { const b = document.getElementById('b').getBoundingClientRect(), m = document.getElementById('pm').getBoundingClientRect();
                    return [m.top - b.bottom, m.left - b.left]; }
            """);
        Assert.InRange(gap[0], -1, 16);
        Assert.InRange(gap[1], -1, 1);
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_menu_opened_at_a_point_while_a_finger_is_down_opens_when_it_lifts()
    {
        var (page, errors) = await OpenStyled("""
            <div id="row" style="padding:100px">Row</div>
            <div class="menu" id="m" popover><button class="menu-item" type="button">Copy</button></div>
            """, clockPausedAt: Epoch);
        await Js.Run(page, "() => document.getElementById('row').dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'touch', pointerId: 7, bubbles: true }))");
        await Js.Run(page, "() => sednaUi.menu.openAt('m', 150, 150, 'row')");
        await page.Clock.RunForAsync(100);
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('m').matches(':popover-open')"));
        await Js.Run(page, "() => document.getElementById('row').dispatchEvent(new PointerEvent('pointerup', { pointerType: 'touch', pointerId: 7, bubbles: true }))");
        await page.Clock.RunForAsync(10);
        await page.WaitForFunctionAsync("() => document.getElementById('m').matches(':popover-open')");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_submenu_waits_for_the_pointer_and_a_neighbour_does_not_cover_it()
    {
        var (page, errors) = await OpenStyled(Dropdown, clockPausedAt: Epoch);
        await page.ClickAsync("#t");
        await page.HoverAsync("#s1");
        Assert.True(await Shown(page, "m1"));

        // Leave the row for the next one, as a diagonal move to the submenu does.
        await page.HoverAsync("#s2");
        Assert.True(await Shown(page, "m1"), "The submenu went the moment the pointer left its row.");
        Assert.False(await Shown(page, "m2"), "A neighbour's submenu opened over the one that waits.");

        // Nothing returns: the waiting one closes after the delay and the neighbour's opens.
        await page.Clock.RunForAsync(1400);
        Assert.True(await Shown(page, "m1"), "The submenu closed before its delay was over.");
        await page.Clock.RunForAsync(200);
        await page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('m1')).display === 'none' && getComputedStyle(document.getElementById('m2')).display !== 'none'");
        Assert.Equal("false", await page.GetAttributeAsync("#s1", "aria-expanded"));
        Assert.Equal("true", await page.GetAttributeAsync("#s2", "aria-expanded"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Returning_to_the_row_or_reaching_the_submenu_cancels_the_close()
    {
        var (page, errors) = await OpenStyled(Dropdown, clockPausedAt: Epoch);
        await page.ClickAsync("#t");
        await page.HoverAsync("#s1");
        await page.HoverAsync("#last");
        await page.HoverAsync("#s1");
        await page.Clock.RunForAsync(2000);
        Assert.True(await Shown(page, "m1"));

        await page.HoverAsync("#last");
        await page.HoverAsync("#o1");
        await page.Clock.RunForAsync(2000);
        Assert.True(await Shown(page, "m1"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_zero_delay_closes_at_once()
    {
        var (page, errors) = await OpenStyled(Dropdown.Replace("1500ms", "0ms", StringComparison.Ordinal), clockPausedAt: Epoch);
        await page.ClickAsync("#t");
        await page.HoverAsync("#s1");
        await page.HoverAsync("#last");
        await page.Clock.RunForAsync(10);
        await page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('m1')).display === 'none'");
        Assert.Empty(errors);
    }

    [BrowserTheory]
    [InlineData("1500ms")]
    [InlineData("1.5s")]
    [InlineData("calc(1s + 500ms)")]
    public async Task The_close_delay_is_read_in_milliseconds_or_seconds(string delay)
    {
        var (page, errors) = await OpenStyled(Dropdown.Replace("1500ms", delay, StringComparison.Ordinal), clockPausedAt: Epoch);
        await page.ClickAsync("#t");
        await page.HoverAsync("#s1");
        await page.HoverAsync("#last");
        Assert.True(await Shown(page, "m1"), $"A delay of {delay} closed the submenu at once.");
        // Read as 1500 milliseconds: held at 1400, gone by 1600.
        await page.Clock.RunForAsync(1400);
        Assert.True(await Shown(page, "m1"), $"A delay of {delay} closed the submenu before 1500 ms.");
        await page.Clock.RunForAsync(200);
        Assert.False(await Shown(page, "m1"), $"A delay of {delay} had not closed the submenu by 1600 ms.");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_submenu_waiting_behind_the_held_one_does_not_say_it_is_open()
    {
        var (page, errors) = await OpenStyled(Dropdown);
        await page.ClickAsync("#t");
        await page.HoverAsync("#s1");
        await page.HoverAsync("#s2");
        Assert.Equal("true", await page.GetAttributeAsync("#s1", "aria-expanded"));
        Assert.Equal("false", await page.GetAttributeAsync("#s2", "aria-expanded"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task An_arrow_key_another_handler_took_does_not_open_the_menu()
    {
        var (page, errors) = await OpenStyled(Dropdown);
        await Js.Run(page, "() => document.getElementById('t').addEventListener('keydown', e => e.preventDefault())");
        await page.FocusAsync("#t");
        await page.Keyboard.PressAsync("ArrowDown");
        await Js.Frames(page);
        Assert.Equal("false", await page.GetAttributeAsync("#t", "aria-expanded"));
        Assert.Empty(errors);
    }

    private const string Row = """
        <div id="row" data-menu-context="m" style="padding:100px">Row</div>
        <div class="menu" id="m" popover><button class="menu-item" type="button">Copy</button></div>
        """;

    private static Task Touch(IPage page, string type, int x = 150) =>
        Js.Run(page, $$"""() => document.getElementById('row').dispatchEvent(new PointerEvent('{{type}}', { pointerType: 'touch', pointerId: 5, clientX: {{x}}, clientY: 150, bubbles: true, cancelable: true }))""");

    [BrowserFact]
    public async Task A_finger_held_on_an_element_with_a_menu_opens_it_when_it_lifts_and_the_click_is_taken()
    {
        // No contextmenu event is sent, as on iOS: the hold is the route.
        var page = await Open(Row, head: StylesheetTag, clockPausedAt: new DateTime(2030, 1, 1));
        await Js.Run(page, "() => { window.clicks = 0; document.getElementById('row').addEventListener('click', () => window.clicks++); }");
        await Touch(page, "pointerdown");
        await page.Clock.RunForAsync(250);
        await Touch(page, "pointerup");
        await page.Clock.RunForAsync(50);
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('m').matches(':popover-open')"), "A tap opened the menu.");

        await Touch(page, "pointerdown");
        await page.Clock.RunForAsync(350);
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('m').matches(':popover-open')"), "The menu opened under the finger.");
        await Touch(page, "pointerup");
        await page.Clock.RunForAsync(50);
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('m').matches(':popover-open')"), "The held finger did not open the menu.");
        await page.Locator("#row").DispatchEventAsync("click");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.clicks"));
    }

    [BrowserFact]
    public async Task A_finger_that_moves_is_scrolling_and_opens_no_menu()
    {
        var page = await Open(Row, head: StylesheetTag, clockPausedAt: new DateTime(2030, 1, 1));
        await Touch(page, "pointerdown");
        await Touch(page, "pointermove", 190);
        await page.Clock.RunForAsync(400);
        await Touch(page, "pointerup");
        await page.Clock.RunForAsync(50);
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('m').matches(':popover-open')"));
    }

    private const string Under = """<div id="under" style="position:fixed;inset:0" onclick="window.__under = (window.__under || 0) + 1"></div>""";

    private const string AtTrigger = Under + """
        <div style="padding:80px; --menu-sub-close-delay: 300ms; position:relative">
          <div class="menu-anchor">
            <button type="button" id="t" data-menu-toggle aria-expanded="false">Actions</button>
            <div class="menu" hidden>
              <button class="menu-item" type="button">Copy</button>
              <div class="menu-sub-anchor">
                <button class="menu-item" id="s1" type="button" data-menu-sub aria-expanded="false">Status</button>
                <div class="menu menu-sub" id="m1"><button class="menu-item" id="o1" type="button" onclick="window.__picked = (window.__picked || 0) + 1">Open</button></div>
              </div>
            </div>
          </div>
        </div>
        """;

    private const string AtPointer = Under + """
        <div id="row" data-menu-context="m" style="position:relative;padding:100px;--menu-sub-close-delay: 300ms">Row</div>
        <div class="menu" id="m" popover>
          <button class="menu-item" type="button">Copy</button>
          <div class="menu-sub-anchor">
            <button class="menu-item" id="s1" type="button" data-menu-sub aria-expanded="false">Status</button>
            <div class="menu menu-sub" id="m1"><button class="menu-item" id="o1" type="button" onclick="window.__picked = (window.__picked || 0) + 1">Open</button></div>
          </div>
        </div>
        """;

    [BrowserTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task A_click_on_an_item_of_a_raised_submenu_arrives_and_nothing_under_it_gets_one(bool atPointer, bool rest)
    {
        var (page, errors) = await OpenStyled(atPointer ? AtPointer : AtTrigger, clockPausedAt: Epoch);
        if (atPointer) await page.Mouse.ClickAsync(160, 115, new() { Button = MouseButton.Right });
        else await page.ClickAsync("#t");
        await page.Clock.RunForAsync(10);   // a menu at the pointer is placed on a timer of zero
        await page.HoverAsync("#s1");
        Assert.True(await Shown(page, "m1"));

        // Into the raised submenu, and on to its item.
        var box = await page.Locator("#o1").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2, new() { Steps = 6 });
        // Resting on the submenu for longer than the close delay: the pointer is in it, so it stays.
        if (rest) await page.Clock.RunForAsync(800);
        Assert.True(await Shown(page, "m1"), "The submenu closed under the pointer.");

        await page.Mouse.DownAsync();
        Assert.True(await Shown(page, "m1"), "The press closed the submenu before the click.");
        await page.Mouse.UpAsync();

        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.__picked || 0"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__under || 0"));
        Assert.Empty(errors);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_menu_opened_again_after_an_item_was_picked_in_a_submenu_shows_no_submenu(bool atPointer)
    {
        var (page, errors) = await OpenStyled(atPointer ? AtPointer : AtTrigger);
        async Task OpenMenu()
        {
            if (atPointer) await page.Mouse.ClickAsync(160, 115, new() { Button = MouseButton.Right });
            else await page.ClickAsync("#t");
        }
        await OpenMenu();
        await page.HoverAsync("#s1");
        var box = await page.Locator("#o1").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2, new() { Steps = 6 });
        await page.Mouse.DownAsync();
        await page.Mouse.UpAsync();   // the pick closes the menu with the pointer still over where the item was
        await page.WaitForFunctionAsync("() => !document.querySelector('.menu-sub-anchor [data-menu-sub]').closest('.menu').matches(':popover-open') && !document.querySelector('[data-menu-toggle][aria-expanded=true]')");

        await OpenMenu();
        await Js.Frames(page);
        Assert.False(await Shown(page, "m1"), "The submenu was open when the menu was opened again.");
        Assert.Equal("false", await page.GetAttributeAsync("#s1", "aria-expanded"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => document.querySelectorAll('[data-hover], [data-closing], [data-sub-waiting]').length"));
        Assert.Empty(errors);
    }

    /// <summary>
    /// The account menu of the topbar: <c>data-menu-toggle</c> directly in a <c>.user-widget</c>, with no
    /// <c>.menu-anchor</c> around it.
    /// </summary>
    [BrowserTheory]
    [InlineData(1280)]
    [InlineData(390)]
    public async Task A_menu_button_in_the_user_widget_opens_its_panel_under_the_bar_and_gives_the_focus_back(int width)
    {
        var (page, errors) = await OpenStyled("""
            <header class="topbar">
              <div class="topbar-spacer"></div>
              <div class="user-widget" id="w">
                <button type="button" class="user-trigger" id="t" data-menu-toggle aria-expanded="false" aria-label="Alex Fischer, account">
                  <span class="user-avatar">AF</span>
                  <span class="user-info"><span class="user-name">Alex Fischer</span></span>
                </button>
                <div class="menu" id="m" hidden>
                  <a class="menu-item" id="profile" href="#profile">Profile</a>
                  <button class="menu-item" id="out" type="button">Sign out</button>
                </div>
              </div>
            </header>
            <div style="height: 300px"></div>
            """);
        await page.SetViewportSizeAsync(width, 700);
        Assert.False(await Shown(page, "m"));

        await page.ClickAsync("#t");
        Assert.Equal("true", await page.GetAttributeAsync("#t", "aria-expanded"));
        // Under the bar, inside the window, at the end of the bar.
        Assert.True(await page.EvaluateAsync<bool>("""
            () => {
                const m = document.getElementById('m').getBoundingClientRect();
                const bar = document.querySelector('.topbar').getBoundingClientRect();
                return m.height > 0 && m.top >= bar.bottom && m.right <= bar.right && bar.right - m.right < 24 && m.left >= 0;
            }
            """));

        await page.Keyboard.PressAsync("Escape");
        Assert.False(await Shown(page, "m"));
        Assert.Equal("t", await Active(page));

        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("profile", await Active(page));
        await page.ClickAsync("#out");
        Assert.False(await Shown(page, "m"));
        await page.WaitForFunctionAsync("() => document.activeElement.id === 't'");

        await page.ClickAsync("#t");
        await page.Mouse.ClickAsync(20, 200);
        Assert.False(await Shown(page, "m"));
        Assert.Equal("false", await page.GetAttributeAsync("#t", "aria-expanded"));
        Assert.Empty(errors);
    }
}
