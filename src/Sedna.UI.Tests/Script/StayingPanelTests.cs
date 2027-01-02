using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// Every value of <c>popover</c> gives the focus back to what opened the panel and closes on Escape: the
/// platform does it for <c>auto</c> and <c>hint</c>, the script for a <c>manual</c> dialog.
/// </summary>
public class StayingPanelTests : ScriptTestBase
{
    private static string Body(string kind) => $"""
        <button class="btn" id="opener" type="button" popovertarget="p">Open the chat</button>
        <button class="btn" id="other" type="button">Another</button>
        <div class="popover" id="p" popover="{kind}" role="dialog" aria-label="Chat">
          <input class="form-input" id="field" aria-label="Message">
          <button class="btn" id="close" type="button" popovertarget="p" popovertargetaction="hide">Close</button>
          <button class="btn" id="more" type="button" popovertarget="inner">More</button>
          <div class="popover" id="inner" popover><button class="btn" id="inside" type="button">Mute</button></div>
        </div>
        """;

    [BrowserTheory]
    [InlineData("auto")]
    [InlineData("manual")]
    public async Task Closing_from_inside_gives_the_focus_back_to_the_opener(string kind)
    {
        var (page, errors) = await OpenStyled(Body(kind));
        foreach (var way in new[] { "Enter on Close", "Escape" })
        {
            await page.FocusAsync("#opener");
            await page.Keyboard.PressAsync("Enter");
            Assert.True(await PopoverIsOpen(page, "p"));
            await page.FocusAsync(way == "Escape" ? "#field" : "#close");
            await page.Keyboard.PressAsync(way == "Escape" ? "Escape" : "Enter");
            await page.WaitForFunctionAsync("() => !p.matches(':popover-open')");
            Assert.Equal("opener", await FocusedId(page));
        }
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Escape_closes_what_is_open_inside_first_and_outside_leaves_the_panel()
    {
        var (page, _) = await OpenStyled(Body("manual"));
        await page.ClickAsync("#opener");
        await page.ClickAsync("#more");
        await page.FocusAsync("#inside");
        await page.Keyboard.PressAsync("Escape");
        Assert.False(await PopoverIsOpen(page, "inner"));
        Assert.True(await PopoverIsOpen(page, "p"));

        // It stays while the reader works on the page.
        await page.FocusAsync("#other");
        await page.Keyboard.PressAsync("Escape");
        Assert.True(await PopoverIsOpen(page, "p"));

        // Closed while the reader is elsewhere, it takes no focus.
        await Js.Run(page, "() => p.hidePopover()");
        Assert.Equal("other", await FocusedId(page));
    }

    /// <summary>What answers Escape inside a container: its markup, how it is started, whether it is under way.</summary>
    private static readonly Dictionary<string, (string Html, string Focus, string[] Keys, string UnderWay)> Inside = new(StringComparer.Ordinal)
    {
        ["combo"] = (Combo, "#c", ["ArrowDown"], "c.getAttribute('aria-expanded') === 'true'"),
        ["search"] = ("""
            <input id="c" class="form-input" type="search" data-search="results" aria-label="Search">
            <div class="search-panel" id="results" hidden></div>
            """, "#c", ["a"], "c.value === 'a'"),
        ["drag"] = ("""
            <ul class="list" data-drag-zone="x"><li id="i" data-drag-item tabindex="0">One</li><li id="j" data-drag-item tabindex="0">Two</li></ul>
            """, "#i", ["Space"], "sednaUi.drag.active() !== null"),
        ["nav filter"] = ("""
            <nav class="nav"><div class="nav-filter"><input class="nav-filter-input" type="search" id="c" data-nav-filter aria-label="Filter"></div>
            <div class="nav-scroll"><a class="nav-link" href="#a">Orders</a></div></nav>
            """, "#c", ["o"], "c.value === 'o'"),
        ["cell editor"] = (Grid("""12<input class="cell-editor" id="c" value="12" aria-label="Quantity">"""), "#cell", ["Enter"], "cell.hasAttribute('data-editing')"),
        ["combo in a cell"] = (Grid(Combo), "#c", ["ArrowDown"], "c.getAttribute('aria-expanded') === 'true' || document.activeElement !== c"),
        ["menu"] = ("""
            <span class="menu-anchor"><button class="btn" type="button" id="m" data-menu-toggle aria-haspopup="true" aria-expanded="false">Actions</button>
            <span class="menu" hidden><button class="menu-item" type="button">Copy</button></span></span>
            """, "#m", ["ArrowDown"], "m.getAttribute('aria-expanded') === 'true'"),
        ["mention"] = ("""
            <div class="mention-field"><textarea class="form-input" id="c" data-mention="people" aria-label="Comment"></textarea>
            <div class="menu" id="people" hidden aria-label="People"><button class="menu-item" type="button" tabindex="-1" data-mention-value="alex.fischer">Alex Fischer</button></div></div>
            """, "#c", ["@"], "!people.hidden"),
        ["hint"] = ("""<button class="btn" type="button" id="b" data-tip="Sends the message">Send</button>""", "#in", [],
            "!!document.querySelector('.sedna-tip--visible')"),
    };

    private const string Combo = """
        <div class="form-combo" data-combo><div class="form-combo-box"><input id="c" class="form-combo-input" role="combobox" aria-expanded="false" aria-controls="l" aria-label="Site" autocomplete="off"></div>
        <div class="form-combo-panel"><ul id="l" class="form-combo-list" role="listbox"><li class="form-combo-option" role="option" data-value="a">Alpha</li><li class="form-combo-option" role="option" data-value="b">Beta</li></ul></div></div>
        """;

    private static string Grid(string cell) => $"""
        <table class="table" role="grid" aria-label="Lines"><tbody><tr><td id="cell">{cell}</td></tr></tbody></table>
        """;

    public static TheoryData<string, string> Containers()
    {
        var data = new TheoryData<string, string>();
        foreach (var part in Inside.Keys)
            foreach (var container in new[] { "panel", "window", "guarded dialog" })
                data.Add(container, part);
        return data;
    }

    [BrowserTheory]
    [MemberData(nameof(Containers))]
    public async Task Escape_ends_what_is_under_way_inside_and_only_the_next_one_closes_the_container(string container, string part)
    {
        var (html, focus, keys, underWay) = Inside[part];
        html = $"""<button class="btn" type="button" id="in">First</button>{html}""";
        var (page, errors) = await OpenStyled(container switch
        {
            "panel" => $"""<div class="popover" id="p" popover="manual" role="dialog" aria-label="Chat">{html}</div>""",
            "window" => $"""<dialog class="modal" id="p" data-modeless aria-label="Chat">{html}</dialog>""",
            _ => $"""<dialog class="modal" id="p" data-close-guard aria-label="Chat">{html}</dialog>""",
        });
        await Js.Run(page, container switch
        {
            "panel" => "() => p.showPopover()",
            "window" => "() => p.show()",
            // A guarded dialog asks the app; the app here says yes.
            _ => "() => { p.addEventListener('cancel', () => p.close()); p.showModal(); }",
        });
        // While it still moves, focusing scrolls it, and a scroll closes an anchored list.
        await Js.Run(page, "() => Promise.all(p.getAnimations({ subtree: true }).filter(a => a.timeline === document.timeline).map(a => a.finished)).then(() => {})");
        const string open = "p.matches(':popover-open, [open]')";

        // A grid makes its cells reachable when it is shown, which is the next frame.
        if (focus == "#cell") await page.WaitForFunctionAsync("() => cell.tabIndex === 0");
        await page.FocusAsync(focus);
        if (part == "hint") await page.HoverAsync("#b");
        foreach (var key in keys) await page.Keyboard.PressAsync(key);
        await page.WaitForFunctionAsync($"() => {underWay}");

        await page.Keyboard.PressAsync("Escape");
        Assert.True(await page.EvaluateAsync<bool>($"() => {open}"), $"The {container} closed with the {part}'s Escape.");
        await page.WaitForFunctionAsync($"() => !({underWay})");

        // Nothing is left that has a use for the key.
        await page.FocusAsync("#in");
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync($"() => !{open}");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Escape_in_an_empty_search_field_is_the_panels()
    {
        var (page, _) = await OpenStyled($"""<div class="popover" id="p" popover="manual" role="dialog" aria-label="Chat">{Inside["search"].Html}</div>""");
        await Js.Run(page, "() => p.showPopover()");
        await page.FocusAsync("#c");
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => !p.matches(':popover-open')");
    }
}
