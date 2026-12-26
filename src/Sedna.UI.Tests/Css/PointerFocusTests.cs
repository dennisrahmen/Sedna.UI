using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// The ring says where the keyboard is. After a press, whatever a script or a closing dialog focuses has none
/// until a key is pressed, and a box that is no control has none at all.
/// </summary>
public class PointerFocusTests : ScriptTestBase
{
    public const string Root = ":root[data-input=\"pointer\"]";

    /// <summary>Rings of the keyboard's that <see cref="Root"/> covers in another way.</summary>
    private static readonly HashSet<string> Covered = new(StringComparer.Ordinal)
    {
        ":focus-visible",                                        // the shared rule, in 06-base-elements.css
        ".chart:focus-visible:not([data-chart-pointer])::after", // .chart:focus-visible::after
        ".graph:focus-visible:not([data-graph-pointer])::after",
        ".form-range:focus-visible",                             // forced colours keep every ring
        ".form-range:focus-visible::-webkit-slider-thumb",       // takes its colour from the field
        ".gantt-bar:focus-visible",                              // named without the bars a link is drawn between
    };

    [Fact]
    public void Every_ring_a_component_draws_itself_is_off_for_a_pointers_focus()
    {
        var css = Assets.Squash(Assets.StripComments(Assets.Css));
        var pointer = string.Join(' ', Regex.Matches(css, Regex.Escape(Root) + @"[^{}]*(?=\{)").Select(m => m.Value));
        var rings = Regex.Matches(css, @"(?<s>[^{}]+)\{(?<b>[^{}]*)\}")
            .Where(m => Regex.IsMatch(m.Groups["b"].Value, @"outline\s*:[^;]*var\(--focus-ring\)"))
            .SelectMany(m => Regex.Split(m.Groups["s"].Value, @",(?![^(]*\))")).Select(s => s.Trim())
            .Where(s => s.Contains(":focus-visible", StringComparison.Ordinal)).Distinct().ToList();
        Assert.NotEmpty(rings);

        var missing = rings.Where(s => !Covered.Contains(s) && !pointer.Contains(s, StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0,
            "A tap leaves these rings on. Name them in 69-pointer-focus.css:\n  " + string.Join("\n  ", missing));
    }

    private const string Fixture = """
        <button id="open" class="btn" type="button" command="show-modal" commandfor="nav">Menu</button>
        <button id="ask" class="btn" type="button" command="show-modal" commandfor="sure">Delete</button>
        <dialog id="nav" class="drawer drawer--start" aria-label="Navigation" autofocus>
            <a id="link" href="/orders">Orders</a><button id="close" type="button" command="close" commandfor="nav">Close</button>
        </dialog>
        <dialog id="sure" class="modal" aria-label="Sure"><button id="keep" class="btn" autofocus>Keep it</button></dialog>
        <div class="input-group" id="group"><input id="word" class="form-input" aria-label="Word"><button id="show" class="btn" type="button">Show</button></div>
        <button id="day" class="form-input form-trigger" type="button">24 Sep 2026</button>
        <div id="message" role="alert" tabindex="-1">It failed.</div>
        <ul class="tree" role="tree" aria-label="Teams"><li id="item" role="treeitem" tabindex="0"><div class="tree-row" id="row">North</div></li></ul>
        """;

    private static Task<bool> Ringed(IPage page, string id) =>
        page.EvaluateAsync<bool>("id => { const s = getComputedStyle(document.getElementById(id)); return s.outlineStyle !== 'none' && parseFloat(s.outlineWidth) > 0; }", id);

    private static Task<string?> Focused(IPage page) => page.EvaluateAsync<string?>("() => document.activeElement.id");

    [BrowserFact]
    public async Task A_drawer_that_takes_the_focus_has_no_ring_and_the_button_it_returns_to_has_none_after_a_press()
    {
        var page = await Open(Fixture, head: StylesheetTag);
        await page.ClickAsync("#open");
        await page.WaitForFunctionAsync("() => document.getElementById('nav').matches(':focus, :focus-within')");
        Assert.False(await Ringed(page, "nav"));

        await page.ClickAsync("#close");
        await page.WaitForFunctionAsync("() => !document.getElementById('nav').open");
        Assert.False(await Ringed(page, "open"));
    }

    [BrowserFact]
    public async Task A_control_a_dialog_focuses_after_a_press_is_ringed_from_the_first_key()
    {
        var page = await Open(Fixture, head: StylesheetTag);
        await page.ClickAsync("#ask");
        await page.WaitForFunctionAsync("() => document.activeElement.id === 'keep'");
        Assert.False(await Ringed(page, "keep"));

        await page.Keyboard.PressAsync("Shift");
        Assert.False(await Ringed(page, "keep"));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.True(await Ringed(page, "keep"));
    }

    [BrowserFact]
    public async Task The_keyboard_keeps_its_ring_on_the_way_in_and_back()
    {
        var page = await Open(Fixture, head: StylesheetTag);
        await page.FocusAsync("#open");
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => document.getElementById('nav').matches(':focus, :focus-within')");
        Assert.False(await Ringed(page, "nav"));
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => !document.getElementById('nav').open");
        Assert.Equal("open", await Focused(page));
        Assert.True(await Ringed(page, "open"));
    }

    [BrowserFact]
    public async Task A_field_keeps_its_ring_after_a_press_and_a_button_beside_it_does_not_ring_the_group()
    {
        var page = await Open(Fixture, head: StylesheetTag);
        await page.ClickAsync("#word");
        Assert.True(await Ringed(page, "group"));
        await page.ClickAsync("#show");
        await Js.Run(page, "() => document.getElementById('show').focus()");
        Assert.False(await Ringed(page, "group"));
        Assert.False(await Ringed(page, "show"));
    }

    [BrowserFact]
    public async Task A_button_that_looks_like_a_field_rings_for_the_keyboard_only()
    {
        var page = await Open(Fixture, head: StylesheetTag);
        await page.ClickAsync("#day");
        await page.FocusAsync("#day");
        Assert.False(await Ringed(page, "day"));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.True(await Ringed(page, "day"));
    }

    [BrowserFact]
    public async Task A_message_the_app_focuses_has_no_ring_and_a_row_has_one_only_for_the_keyboard()
    {
        var page = await Open(Fixture, head: StylesheetTag);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.FocusAsync("#message");
        Assert.False(await Ringed(page, "message"));

        await page.FocusAsync("#item");
        Assert.True(await Ringed(page, "row"));
        await page.ClickAsync("#show");
        await page.FocusAsync("#item");
        Assert.False(await Ringed(page, "row"));
    }
}
