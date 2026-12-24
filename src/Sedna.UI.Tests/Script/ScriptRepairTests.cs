using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>What one part of the script does for the reader or the app where another part already did it.</summary>
public class ScriptRepairTests : ScriptTestBase
{
    private static readonly DateTime Epoch = new(2030, 1, 1);

    // ── Hints ──────────────────────────────────────────────────────────────

    [BrowserTheory]
    [InlineData("top")]
    [InlineData("bottom")]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("inline-start")]
    [InlineData("inline-end")]
    public async Task On_a_narrow_screen_a_hint_never_covers_its_trigger(string side)
    {
        var (page, errors) = await OpenStyled($"""
            <div style="display:flex;justify-content:space-between;padding-top:200px">
              <button class="btn btn--icon" id="a" type="button" data-tip="Marks the order as urgent for the warehouse" data-tip-pos="{side}">A</button>
              <button class="btn btn--icon" id="b" type="button" data-tip="Marks the order as urgent for the warehouse" data-tip-pos="{side}">B</button>
              <button class="btn btn--icon" id="c" type="button" data-tip="Marks the order as urgent for the warehouse" data-tip-pos="{side}">C</button>
            </div>
            """);
        await page.SetViewportSizeAsync(320, 640);
        foreach (var id in new[] { "a", "b", "c" })
        {
            await page.HoverAsync("#" + id);
            await page.WaitForFunctionAsync("id => document.getElementById(id).getAttribute('aria-describedby') && document.querySelector('.sedna-tip--visible')", id);
            Assert.True(await page.EvaluateAsync<bool>("""
                id => { const t = document.querySelector('.sedna-tip').getBoundingClientRect(), r = document.getElementById(id).getBoundingClientRect();
                        return t.left >= 0 && t.right <= innerWidth && (t.right <= r.left || t.left >= r.right || t.bottom <= r.top || t.top >= r.bottom); }
                """, id), $"The hint of #{id} covers it on side {side}.");
            await page.Mouse.MoveAsync(160, 600);
            await page.WaitForFunctionAsync("() => !document.querySelector('.sedna-tip--visible')");
        }
        Assert.Empty(errors);
    }

    // ── Hover cards ────────────────────────────────────────────────────────

    private const string HoverCard = """
        <button class="btn" id="t" type="button" data-popover="card" data-popover-hover>Alex Fischer</button>
        <button class="btn" id="next" type="button">Next</button>
        <div class="popover" id="card" popover>Shift lead</div>
        """;

    [BrowserFact]
    public async Task Enter_pins_a_hover_card_and_presses_again_to_close_it_as_a_click_does()
    {
        var (page, _) = await OpenStyled(HoverCard, clockPausedAt: Epoch);
        await page.Keyboard.PressAsync(Keys.Tab);
        await page.Clock.RunForAsync(2000);
        Assert.True(await PopoverIsOpen(page, "card"));

        await page.Keyboard.PressAsync("Enter");
        Assert.True(await PopoverIsOpen(page, "card"), "Enter closed the card it was meant to keep.");
        await page.Keyboard.PressAsync("Enter");
        await page.Clock.RunForAsync(2000);
        Assert.False(await PopoverIsOpen(page, "card"));
    }

    [BrowserFact]
    public async Task Escape_calls_off_a_hover_card_that_is_on_its_way()
    {
        var (page, _) = await OpenStyled(HoverCard, clockPausedAt: Epoch);
        await page.Keyboard.PressAsync(Keys.Tab);
        await page.Keyboard.PressAsync("Escape");
        await page.Clock.RunForAsync(2000);
        Assert.False(await PopoverIsOpen(page, "card"));
    }

    // ── Toasts ─────────────────────────────────────────────────────────────

    [BrowserFact]
    public async Task A_toast_replaced_while_it_holds_the_focus_still_runs_out()
    {
        var page = await Open("<button id='b'>Before</button>", clockPausedAt: Epoch);
        await Js.Run(page, "() => { window.id = sednaUi.toast.show('Uploading', { timeout: 0 }); }");
        await page.Clock.RunForAsync(500);
        await page.FocusAsync("#b");
        await page.Locator(".toast-close").FocusAsync();
        await Js.Run(page, "() => { sednaUi.toast.replace(window.id, 'Uploaded', { timeout: 1000, dismissible: false }); }");
        Assert.Equal("b", await FocusedId(page));
        await page.Clock.RunForAsync(5000);
        Assert.Equal(0, await page.Locator(".toast").CountAsync());
    }

    // ── Resizing ───────────────────────────────────────────────────────────

    private const string Card = """
        <dialog id="d"><div class="card card--resizable" id="card" style="--card-height: 200px">
          <div class="card-body"><p style="height:600px">Rows</p></div>
          <div class="card-resize" id="h" data-resize="--card-height" role="separator" aria-orientation="horizontal"
               aria-label="Resize" aria-valuemin="120" aria-valuemax="400" aria-valuenow="200" tabindex="0"></div>
        </div></dialog>
        """;

    [BrowserFact]
    public async Task A_handle_always_says_a_value_and_after_Home_it_is_the_size_drawn()
    {
        var (page, _) = await OpenStyled(Card);
        await Js.Run(page, "() => { d.show(); window.ended = []; addEventListener('sedna-resize', e => ended.push(e.detail.value)); h.focus(); }");
        await page.Keyboard.PressAsync("Home");
        Assert.Equal(await page.EvaluateAsync<double>("() => Math.round(card.getBoundingClientRect().height)"),
            await page.EvaluateAsync<double>("() => Number(h.getAttribute('aria-valuenow') ?? NaN)"));
        Assert.True(await page.EvaluateAsync<bool>("() => ended.length === 1 && ended[0] === null"));
    }

    [BrowserFact]
    public async Task Escape_puts_a_size_back_and_leaves_the_dialog_open()
    {
        var (page, _) = await OpenStyled(Card);
        await Js.Run(page, "() => { d.showModal(); window.ended = 0; addEventListener('sedna-resize', () => ended++); }");
        var box = (await page.Locator("#h").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + 80, new() { Steps = 4 });
        Assert.NotEqual("200", await page.GetAttributeAsync("#h", "aria-valuenow"));
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + 120);
        await page.Mouse.UpAsync();

        Assert.Equal("200px|200|0|true|false", await page.EvaluateAsync<string>(
            "() => [card.style.getPropertyValue('--card-height'), h.getAttribute('aria-valuenow'), ended, d.open, h.hasAttribute('data-resizing')].join('|')"));
    }

    // ── A backdrop ─────────────────────────────────────────────────────────

    [BrowserTheory]
    [InlineData("modal")]
    [InlineData("palette")]
    public async Task Text_dragged_out_of_a_field_onto_the_backdrop_closes_nothing(string kind)
    {
        var (page, _) = await OpenStyled($"""
            <dialog class="{kind}" id="d" {(kind == "palette" ? "data-palette" : "")} aria-label="Go to">
              <input class="form-input" id="f" value="orders" aria-label="Search" {(kind == "palette" ? "data-palette-input" : "")}>
              <div data-palette-list role="listbox"></div>
            </dialog>
            """);
        await Js.Run(page, "() => d.showModal()");
        var box = (await page.Locator("#f").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 20, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(4, box.Y + box.Height / 2, new() { Steps = 5 });
        await page.Mouse.UpAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => d.open"), "A selection dragged out of the field closed the dialog.");

        await page.Mouse.ClickAsync(4, 4);
        await page.WaitForFunctionAsync("() => !d.open");
    }

    // ── The keys of the page ───────────────────────────────────────────────

    /// <summary>Everything that opens a panel and keeps the keyboard outside it, with the page scrolled part of the way.</summary>
    [BrowserTheory]
    [InlineData("combo", """<div class="form-combo" data-combo><div class="form-combo-box"><input id="at" class="form-combo-input" role="combobox" aria-expanded="false" aria-label="Fruit"></div><div class="form-combo-panel" id="p"><div class="form-combo-list" role="listbox"><div class="form-combo-option" role="option">Apple</div><div class="form-combo-option" role="option">Pear</div></div></div></div>""")]
    [InlineData("menu", """<div class="menu-anchor"><button id="at" class="btn" type="button" data-menu-toggle aria-expanded="false" aria-haspopup="menu">More</button><div class="menu" id="p" role="menu" hidden><button class="menu-item" role="menuitem" type="button">Copy</button><button class="menu-item" role="menuitem" type="button">Rename</button></div></div>""")]
    [InlineData("mention", """<textarea id="at" class="form-input" data-mention="p" aria-label="Note"></textarea><div class="menu" id="p" role="listbox" hidden><button class="menu-item" role="option" type="button" data-mention-value="ada">Ada</button></div>""")]
    public async Task Home_End_and_the_page_keys_leave_the_page_where_it_is_and_the_panel_open(string kind, string markup)
    {
        var (page, _) = await OpenStyled($"""<div style="height:900px"></div>{markup}<div style="height:3000px"></div>""");
        await Js.Run(page, "() => scrollTo(0, 700)");
        await Js.ScrollAtRest(page);
        if (kind == "mention") { await page.FocusAsync("#at"); await page.Keyboard.TypeAsync("@"); }
        else await page.ClickAsync("#at");
        await page.WaitForSelectorAsync("#p");
        await Js.Run(page, "() => { window.passed = []; addEventListener('keydown', e => { if (!e.defaultPrevented) passed.push(e.key); }); }");
        foreach (var key in new[] { "End", "Home", "PageDown", "PageUp" })
        {
            await page.Keyboard.PressAsync(key);
            await Js.ScrollAtRest(page);
            Assert.Equal(700, await page.EvaluateAsync<double>("() => scrollY"));
            // Home moves the caret in a text field on some systems and not on others. In front of
            // the "@" there is no mention any more, and the list closes.
            if (kind == "mention" && await page.EvaluateAsync<int>("() => at.selectionStart") == 0)
            {
                Assert.False(await page.IsVisibleAsync("#p"), $"The mention stayed open with the caret in front of it after {key}.");
                await page.Keyboard.PressAsync("ArrowRight");
                await page.Keyboard.PressAsync("Backspace");
                await page.Keyboard.TypeAsync("@");
            }
            Assert.True(await page.IsVisibleAsync("#p"), $"{key} closed the {kind}.");
        }
        // A caret in text keeps its keys; a list without text takes them all.
        if (kind == "combo") Assert.Empty(await page.EvaluateAsync<string[]>("() => passed"));
    }

    [BrowserTheory]
    [InlineData(1400, true)]
    [InlineData(800, false)]
    public async Task The_button_that_folds_the_sidebar_is_shown_only_where_it_does_something(int width, bool shown)
    {
        var (page, _) = await OpenStyled("""
            <div class="layout layout--responsive"><header class="topbar"><button class="topbar-btn topbar-btn--rail" id="fold" type="button">Fold</button></header>
            <aside class="sidebar"></aside><div class="content"></div></div>
            """);
        await page.SetViewportSizeAsync(width, 700);
        Assert.Equal(shown, await page.IsVisibleAsync("#fold"));
    }

    // ── Ranking ────────────────────────────────────────────────────────────

    [BrowserTheory]
    [InlineData("queue open", "Open queue")]
    [InlineData("open queue", "Open queue")]
    [InlineData("open", "Open queue,Open settings")]
    [InlineData("queue nothing", "")]
    public async Task The_palette_and_the_header_search_find_the_same(string query, string found)
    {
        var page = await Open("<p>x</p>");
        var ranked = await page.EvaluateAsync<string[]>("""
            q => {
              const names = ['Open queue', 'Open settings', 'Print labels'];
              sednaUi.palette.register(names.map(label => ({ label, href: '/x' })));
              sednaUi.search.register(names.map(title => ({ title, href: '/x' })));
              return [sednaUi.palette.rank(q).map(c => c.label).join(','), sednaUi.search.rank(q).map(c => c.title).join(',')];
            }
            """, query);
        Assert.Equal([found, found], ranked);
    }

    // ── Settings ───────────────────────────────────────────────────────────

    [BrowserFact]
    public async Task Null_takes_a_setting_back_to_the_default_and_removes_an_item()
    {
        var page = await Open("<p>x</p>", head: BootTag);
        Assert.Equal("|null|null|ltr", await page.EvaluateAsync<string>("""
            () => {
              const root = document.documentElement;
              for (const [k, v] of [['theme', 'lake'], ['density', 'compact'], ['contrast', 'more'], ['dir', 'rtl']]) { sednaUi.settings.save(k, v); sednaUi.settings.save(k, null); }
              sednaUi.setItem('app.key', 'x'); sednaUi.setItem('app.key', null);
              const kept = Object.keys(localStorage).filter(k => localStorage.getItem(k) === 'null' || k === 'app.key');
              return [kept.join(), root.getAttribute('data-density'), root.getAttribute('data-contrast'), root.dir || 'ltr'].join('|').replace('||', '|null|').replace('||', '|null|');
            }
            """));
        Assert.NotEqual("null", await page.EvaluateAsync<string>("() => document.documentElement.dataset.theme"));
    }

    // ── Read-only ──────────────────────────────────────────────────────────

    [BrowserTheory]
    [InlineData("Alt+ArrowDown")]
    [InlineData("Alt+ArrowUp")]
    public async Task A_read_only_select_does_not_open_with_Alt_and_an_arrow(string key)
    {
        var page = await Open("<select id='s' aria-readonly='true' aria-label='Zone'><option>A</option><option>B</option></select>");
        await Js.Run(page, "() => { window.taken = null; addEventListener('keydown', e => { if (e.key.startsWith('Arrow')) taken = e.defaultPrevented; }); }");
        await page.FocusAsync("#s");
        await page.Keyboard.PressAsync(key);
        Assert.True(await page.EvaluateAsync<bool>("() => taken"));
    }

    // ── A menu at a point ──────────────────────────────────────────────────

    [BrowserFact]
    public async Task A_menu_waiting_for_a_release_that_never_comes_opens_once_the_window_loses_the_focus()
    {
        var (page, _) = await OpenStyled("""<div class="menu" id="m" role="menu" popover="manual"><button class="menu-item" role="menuitem" type="button">Copy</button></div>""");
        await Js.Run(page, """
            () => { document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, pointerId: 9, button: 0 }));
                    sednaUi.menu.openAt(m, 20, 20); }
            """);
        Assert.False(await PopoverIsOpen(page, "m"));
        await Js.Run(page, "() => dispatchEvent(new Event('blur'))");
        await page.WaitForFunctionAsync("() => m.matches(':popover-open')");
    }

    // ── A locked item ──────────────────────────────────────────────────────

    [BrowserFact]
    public async Task A_key_on_a_locked_item_says_why_nothing_happens()
    {
        var page = await Open("""
            <p id="live" aria-live="assertive" data-drag-live data-drag-pickup="Picked up {item}." data-drag-locked="{item} is locked."></p>
            <ol data-drag-zone="z"><li data-drag-item="a" data-drag-label="Freeze" aria-disabled="true"><button id="h" type="button" data-drag-handle>Move</button></li></ol>
            """);
        await page.FocusAsync("#h");
        await page.Keyboard.PressAsync("Space");
        Assert.Equal("Freeze is locked.", await page.TextContentAsync("#live"));
        Assert.Null(await page.EvaluateAsync<string?>("() => sednaUi.drag.active()"));
    }

    // ── Markdown counts ────────────────────────────────────────────────────

    [BrowserFact]
    public async Task Counts_in_the_hint_line_of_the_field_follow_the_text()
    {
        var page = await Open("""
            <div class="form-field"><div class="md-editor" id="e"><textarea id="t" data-md-input aria-label="Summary"></textarea></div>
              <p class="form-hint"><span id="w" data-md-count="words"></span> words</p></div>
            <div class="form-field"><p class="form-hint"><span id="other" data-md-count="words">9</span></p></div>
            """);
        await Js.Run(page, "() => sednaUi.md.init()");
        await page.FillAsync("#t", "three plain words");
        Assert.Equal("3|9", await page.EvaluateAsync<string>("() => w.textContent + '|' + other.textContent"));
    }

    // ── Following ──────────────────────────────────────────────────────────

    [BrowserFact]
    public async Task A_pane_without_data_follow_or_scrolled_away_is_not_following()
    {
        var (page, _) = await OpenStyled("""
            <div class="output" id="p" data-follow style="height:60px;overflow:auto"><div style="height:400px">Lines</div></div>
            <button type="button" class="btn" id="back" data-follow-resume aria-controls="p">Jump to latest</button>
            """);
        const string Following = "() => sednaUi.output.isFollowing('p')";
        await page.WaitForFunctionAsync(Following);
        await page.Locator("#p").HoverAsync();
        await page.Mouse.WheelAsync(0, -200);
        await page.WaitForFunctionAsync("() => !sednaUi.output.isFollowing('p')");
        await page.ClickAsync("#back");
        await page.WaitForFunctionAsync(Following);
        await Js.Run(page, "() => p.removeAttribute('data-follow')");
        await page.WaitForFunctionAsync("() => !sednaUi.output.isFollowing('p')");
    }
}
