using System.Text.Json;
using Sedna.UI.Tests.TestSupport;
using Microsoft.Playwright;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// Delegated tabs exist mostly for the keyboard: arrows that skip a disabled tab, Home/End, and a roving tabindex.
/// </summary>
public class TabsTests : ScriptTestBase
{
    private const string TabsFixture = """
        <div class="tabs" data-tabs>
            <button class="tab" role="tab" aria-controls="p1" aria-selected="true" id="t1">One</button>
            <button class="tab" role="tab" aria-controls="p2" aria-selected="false" id="t2" disabled>Two</button>
            <button class="tab" role="tab" aria-controls="p3" aria-selected="false" id="t3">Three</button>
        </div>
        <div class="tab-panel" role="tabpanel" id="p1">first</div>
        <div class="tab-panel" role="tabpanel" id="p2" hidden>second</div>
        <div class="tab-panel" role="tabpanel" id="p3" hidden>third</div>
        """;

    [BrowserFact]
    public async Task Selecting_a_tab_shows_its_panel_and_leaves_only_it_in_the_tab_order()
    {
        var page = await Open(TabsFixture);

        await page.Locator("#t3").ClickAsync();

        var state = await page.EvaluateAsync<JsonElement>("""
            () => ({
                selected: [...document.querySelectorAll('[role=tab]')]
                    .map(t => t.getAttribute('aria-selected')),
                tabIndexes: [...document.querySelectorAll('[role=tab]')].map(t => t.tabIndex),
                visible: [...document.querySelectorAll('[role=tabpanel]')].map(p => !p.hidden)
            })
            """);

        Assert.Equal(new[] { "false", "false", "true" },
            state.GetProperty("selected").EnumerateArray().Select(e => e.GetString()).ToArray());
        // Roving tabindex: Tab steps past the whole tablist, not through every tab.
        Assert.Equal(new[] { -1, -1, 0 },
            state.GetProperty("tabIndexes").EnumerateArray().Select(e => e.GetInt32()).ToArray());
        Assert.Equal(new[] { false, false, true },
            state.GetProperty("visible").EnumerateArray().Select(e => e.GetBoolean()).ToArray());
    }

    [BrowserFact]
    public async Task Arrow_keys_skip_a_disabled_tab_and_wrap_and_Home_End_jump()
    {
        var page = await Open(TabsFixture);

        await page.Locator("#t1").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        // t2 is disabled, so right from t1 lands on t3, not on t2.
        Assert.Equal("t3", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("t1", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        await page.Keyboard.PressAsync("End");
        Assert.Equal("t3", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        await page.Keyboard.PressAsync("Home");
        Assert.Equal("t1", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        // A disabled tab is never selectable, by key or by click.
        await page.Locator("#t2").ClickAsync(new() { Force = true });
        Assert.Equal("false", await page.Locator("#t2").GetAttributeAsync("aria-selected"));
    }

    [BrowserFact]
    public async Task In_a_right_to_left_page_the_left_arrow_goes_to_the_next_tab()
    {
        var page = await Open($"<div dir=\"rtl\">{TabsFixture}</div>");

        await page.Locator("#t1").FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("t3", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("t1", await page.EvaluateAsync<string>("() => document.activeElement.id"));
    }

    [BrowserFact]
    public async Task Tabs_can_be_selected_programmatically_by_panel_id()
    {
        var page = await Open(TabsFixture);

        await Js.Run(page, "() => sednaUi.tabs.select('p3')");

        Assert.Equal("true", await page.Locator("#t3").GetAttributeAsync("aria-selected"));
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('p3').hidden"));
    }

    [BrowserFact]
    public async Task Tabs_can_be_selected_programmatically_by_their_own_id()
    {
        var page = await Open(TabsFixture);

        await Js.Run(page, "() => sednaUi.tabs.select('t3')");

        Assert.Equal("true", await page.Locator("#t3").GetAttributeAsync("aria-selected"));
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('p3').hidden"));
    }

    // ── declarative copy ────────────────────────────────────────────────────

    [BrowserFact]
    public async Task A_managed_tablist_leaves_the_selection_to_the_app_and_clicks_on_the_keys()
    {
        // data-tabs="managed": the app renders aria-selected, tabindex and hidden from its
        // own state. The script must not write them, or there are two writers again; it moves
        // focus and clicks, and the app's handler — a stand-in here — does the rest.
        var page = await Open("""
            <div class="tabs" role="tablist" data-tabs="managed">
                <button class="tab" role="tab" aria-controls="m1" aria-selected="true" tabindex="0" id="m-t1">One</button>
                <button class="tab" role="tab" aria-controls="m2" aria-selected="false" tabindex="-1" id="m-t2">Two</button>
            </div>
            <div role="tabpanel" id="m1">first</div>
            <div role="tabpanel" id="m2" hidden>second</div>
            """);

        await Js.Run(page, """
            () => {
                window.clicked = [];
                document.querySelectorAll('[role=tab]').forEach(t =>
                    t.addEventListener('click', () => window.clicked.push(t.id)));
            }
            """);

        await page.Locator("#m-t1").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        Assert.Equal(["m-t2"], await page.EvaluateAsync<string[]>("() => window.clicked"));
        Assert.Equal("m-t2", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        // Untouched: nothing the app rendered was rewritten.
        Assert.Equal("false", await page.GetAttributeAsync("#m-t2", "aria-selected"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('m2').hidden"));

        // A pointer click is the app's too: the script neither cancels nor answers it.
        await page.Locator("#m-t1").ClickAsync();
        Assert.Equal("true", await page.GetAttributeAsync("#m-t1", "aria-selected"));
        Assert.Equal(["m-t2", "m-t1"], await page.EvaluateAsync<string[]>("() => window.clicked"));
    }

    [BrowserTheory]
    [InlineData("Alt+ArrowRight")]
    [InlineData("Control+ArrowRight")]
    [InlineData("Meta+ArrowRight")]
    [InlineData("Alt+Home")]
    public async Task A_key_with_a_modifier_is_the_browsers_and_moves_no_tab(string chord)
    {
        var page = await Open(TabsFixture);
        await Js.Run(page, "() => { window.prevented = null; document.addEventListener('keydown', e => { window.prevented = e.defaultPrevented; }); }");
        await page.Locator("#t1").FocusAsync();
        await page.Keyboard.PressAsync(chord);
        Assert.Equal("t1", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Equal("true", await page.GetAttributeAsync("#t1", "aria-selected"));
        Assert.False(await page.EvaluateAsync<bool>("() => window.prevented === true"));
    }

    [BrowserFact]
    public async Task The_arrows_follow_the_orientation_of_the_tablist()
    {
        var page = await Open(TabsFixture.Replace("class=\"tabs\" data-tabs", "class=\"tabs\" role=\"tablist\" data-tabs", StringComparison.Ordinal));

        // Horizontal: the vertical arrows are the page's.
        await page.Locator("#t1").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("t1", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        await Js.Run(page, "() => document.querySelector('[data-tabs]').setAttribute('aria-orientation', 'vertical')");
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("t1", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("t3", await page.EvaluateAsync<string>("() => document.activeElement.id"));
    }

    [BrowserFact]
    public async Task An_aria_disabled_tab_cannot_be_selected_by_a_click_or_by_the_script()
    {
        var page = await Open(TabsFixture.Replace("id=\"t3\"", "id=\"t3\" aria-disabled=\"true\"", StringComparison.Ordinal));

        await page.Locator("#t3").ClickAsync(new() { Force = true });
        Assert.Equal("false", await page.GetAttributeAsync("#t3", "aria-selected"));
        await Js.Run(page, "() => window.sednaUi.tabs.select('t3')");
        Assert.Equal("false", await page.GetAttributeAsync("#t3", "aria-selected"));
        Assert.Equal("true", await page.GetAttributeAsync("#t1", "aria-selected"));
    }

    [BrowserFact]
    public async Task A_panel_a_tab_hides_is_found_by_the_browser_and_a_match_selects_its_tab()
    {
        var page = await Open(TabsFixture);

        await page.Locator("#t3").ClickAsync();
        Assert.Equal("until-found", await page.GetAttributeAsync("#p1", "hidden"));
        Assert.Null(await page.GetAttributeAsync("#p3", "hidden"));

        // The browser asks for the panel the match is in before it shows it.
        await Js.Run(page, "() => document.getElementById('p1').dispatchEvent(new Event('beforematch', { bubbles: true }))");
        Assert.Equal("true", await page.GetAttributeAsync("#t1", "aria-selected"));
        Assert.Equal("until-found", await page.GetAttributeAsync("#p3", "hidden"));
    }

    [BrowserFact]
    public async Task The_selected_tab_is_scrolled_into_view_in_a_strip_that_scrolls()
    {
        var tabs = string.Concat(Enumerable.Range(1, 12).Select(i =>
            $"<button class=\"tab\" role=\"tab\" aria-controls=\"q{i}\" aria-selected=\"{(i == 1 ? "true" : "false")}\" id=\"s{i}\">Section number {i}</button>"));
        var page = await Open($"<div class=\"tabs\" role=\"tablist\" data-tabs id=\"strip\" style=\"width:300px\">{tabs}</div>", head: StylesheetTag);

        await page.Locator("#s12").ClickAsync(new() { Force = true });
        await Js.ScrollAtRest(page, "#strip");
        Assert.True(await page.EvaluateAsync<bool>("""
            () => { const t = document.getElementById('s12').getBoundingClientRect(), s = document.getElementById('strip').getBoundingClientRect();
                    return t.left >= s.left - 1 && t.right <= s.right + 1; }
            """), "The clicked tab is not wholly in view.");

        await Js.Run(page, "() => window.sednaUi.tabs.select('s1')");
        await Js.ScrollAtRest(page, "#strip");
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('strip').scrollLeft < 5"));
    }

    [BrowserFact]
    public async Task A_strip_of_links_opens_on_the_current_page_and_brings_a_pressed_link_into_view()
    {
        var links = string.Concat(Enumerable.Range(1, 12).Select(i =>
            $"<a class=\"tab\" href=\"#\" id=\"l{i}\"{(i == 12 ? " aria-current=\"page\"" : "")}>Section number {i}</a>"));
        var page = await Open($"<nav class=\"tabs\" aria-label=\"Order\" id=\"strip\" style=\"width:300px\">{links}</nav>", head: StylesheetTag);
        const string inView = "id => { const t = document.getElementById(id).getBoundingClientRect(), s = document.getElementById('strip').getBoundingClientRect(); return t.left >= s.left - 1 && t.right <= s.right + 1; }";
        await page.WaitForFunctionAsync(inView, "l12");

        await Js.Run(page, "() => { document.getElementById('strip').scrollLeft = 0; document.getElementById('l3').click(); }");
        await page.WaitForFunctionAsync(inView, "l3");
    }

    [BrowserFact]
    public async Task A_strip_that_opens_on_a_tab_past_its_edge_shows_it_without_moving_the_page()
    {
        var tabs = string.Concat(Enumerable.Range(1, 12).Select(i =>
            $"<button class=\"tab\" role=\"tab\" aria-controls=\"o{i}\" aria-selected=\"{(i == 12 ? "true" : "false")}\" id=\"o{i}t\">Section number {i}</button>"));
        var page = await Open($"<div style=\"height:2000px\"></div><div class=\"tabs\" role=\"tablist\" data-tabs id=\"strip\" style=\"width:300px\">{tabs}</div>", head: StylesheetTag);
        await page.WaitForFunctionAsync("() => document.getElementById('strip').scrollLeft > 0");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => scrollY"));
    }

    private const string UntilFound = """
        <button type="button" id="before">Before</button>
        <div class="tabs" data-tabs>
            <button class="tab" role="tab" aria-controls="u1" aria-selected="true" id="u-t1">One</button>
            <button class="tab" role="tab" aria-controls="u2" aria-selected="false" id="u-t2" tabindex="-1">Two</button>
        </div>
        <div class="tab-panel" role="tabpanel" id="u1" tabindex="0">first</div>
        <div class="tab-panel" role="tabpanel" id="u2" tabindex="0" hidden="until-found">second</div>
        <button type="button" id="after">After</button>
        """;

    [BrowserFact]
    public async Task A_panel_the_tabs_hide_has_no_box_of_its_own_and_no_tab_stop_even_when_it_was_written_with_one()
    {
        var (page, errors) = await OpenStyled(UntilFound);

        var box = await page.EvaluateAsync<string[]>("""
            () => { const c = getComputedStyle(document.getElementById('u2'));
                    return [c.paddingTop, c.paddingBottom, c.borderTopWidth, c.marginTop, String(document.getElementById('u2').tabIndex)]; }
            """);
        Assert.Equal(["0px", "0px", "0px", "0px", "-1"], box);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('u2').getBoundingClientRect().height"));

        // Tab from the tab strip goes to the shown panel, then past the hidden one.
        await page.FocusAsync("#u-t1");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("u1", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("after", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        // Selecting the other tab swaps which panel is the stop.
        await page.ClickAsync("#u-t2");
        Assert.Equal(["-1", "0"], await page.EvaluateAsync<string[]>("() => ['u1', 'u2'].map(id => String(document.getElementById(id).tabIndex))"));
        Assert.Empty(errors);
    }
}
