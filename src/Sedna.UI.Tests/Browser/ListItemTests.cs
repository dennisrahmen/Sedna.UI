using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A <c>.list-item</c> lays out one <c>.list-row</c> and the actions after it as one row: the row
/// cuts its text short in the room left, the actions end on the inset of the text of a plain row,
/// and the hover, the press and the selection are painted on both.
/// </summary>
public class ListItemTests : ScriptTestBase
{
    private const string Long = "Held orders waiting for a carrier to confirm the collection window at the second depot";

    private static string Items(string rowAttributes = "", string tag = "a") => $"""
        <li id="plain"><{tag} class="list-row" {(tag == "a" ? "href='#x'" : "type='button'")}><span class="list-main"><span class="list-title">{Long}</span></span><span class="list-meta" id="meta">x</span></{tag}></li>
        <li class="list-item" id="item"><{tag} class="list-row" id="row" {(tag == "a" ? "href='#x'" : "type='button'")} {rowAttributes}><span class="list-main"><span class="list-title" id="title">{Long}</span></span></{tag}>
          <button class="btn btn--ghost btn--icon btn--sm" id="first" type="button" aria-label="Pin"></button><button class="btn btn--ghost btn--icon btn--sm" id="action" type="button" aria-label="More"></button></li>
        """;

    private static readonly Dictionary<string, string> Places = new(StringComparer.Ordinal)
    {
        ["alone"] = """<ul class="list">ITEMS</ul>""",
        ["card"] = """<div class="card"><ul class="list">ITEMS</ul></div>""",
        ["cards"] = """<ul class="list list--cards">ITEMS</ul>""",
        ["cards in a card"] = """<div class="card"><ul class="list list--cards">ITEMS</ul></div>""",
        ["drawer"] = """<div class="drawer-body drawer-body--flush"><ul class="list">ITEMS</ul></div>""",
        ["compact"] = """<div class="card"><ul class="list" data-density="compact">ITEMS</ul></div>""",
        ["wrapped"] = """<div class="card"><ul class="list" style="--list-lines:none">ITEMS</ul></div>""",
    };

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var place in Places.Keys) { data.Add(place, "ltr"); data.Add(place, "rtl"); }
        return data;
    }

    private async Task<Microsoft.Playwright.IPage> Open(string place, string items, string dir = "ltr") =>
        (await OpenStyled($"""<div dir="{dir}" style="width:360px;padding:20px">{Places[place].Replace("ITEMS", items, StringComparison.Ordinal)}</div>""")).Item1;

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task The_row_takes_the_room_left_and_the_actions_end_on_the_rows_inset(string place, string dir)
    {
        if (NoBrowser) return;
        var page = await Open(place, Items(), dir);
        var faults = await page.EvaluateAsync<string[]>("""
            () => {
                const box = id => document.getElementById(id).getBoundingClientRect(), rtl = getComputedStyle(document.getElementById('item')).direction === 'rtl';
                const start = r => rtl ? -r.right : r.left, end = r => rtl ? -r.left : r.right, out = [];
                const near = (a, b, what) => { if (Math.abs(a - b) > 0.6) out.push(`${what}: ${a} against ${b}`); };
                const item = box('item'), row = box('row'), first = box('first'), action = box('action'), plain = box('plain');
                near(end(action), end(box('meta')), 'the actions end where a plain row does');
                near(start(row), start(item) + document.getElementById('item').clientLeft, 'the row starts with the item');
                near(end(item), end(plain), 'the item ends with the list');
                if (end(row) > start(first)) out.push('the row runs under the actions');
                if (start(action) < end(first)) out.push('the actions overlap');
                if (action.top < item.top || action.bottom > item.bottom) out.push('an action leaves the item');
                const t = document.getElementById('title'), wraps = getComputedStyle(t).webkitLineClamp === 'none';
                if (!wraps && t.scrollHeight <= t.clientHeight) out.push('the title is not cut short');
                if (wraps) { if (Math.abs(first.top - item.top) > 24) out.push('the actions do not stand on the first line'); }
                else near((action.top + action.bottom) / 2, (row.top + row.bottom) / 2, 'the actions are centred on the row');
                return out;
            }
            """);
        Assert.True(faults.Length == 0, string.Join("\n", faults));
    }

    private const string Paint = """
        id => {
            const cs = getComputedStyle(document.getElementById(id));
            return [cs.backgroundColor, cs.backgroundImage, cs.boxShadow].join(' | ');
        }
        """;
    private const string Clear = "rgba(0, 0, 0, 0) | none | none";

    private static Task Still(Microsoft.Playwright.IPage page) =>
        page.AddStyleTagAsync(new() { Content = "* { transition: none !important; }" });

    [Theory]
    [InlineData("card", "#row")]
    [InlineData("card", "#action")]
    [InlineData("cards", "#row")]
    [InlineData("cards", "#action")]
    public async Task The_hover_covers_the_row_and_its_actions(string place, string over)
    {
        if (NoBrowser) return;
        var page = await Open(place, Items());
        await Still(page);
        await page.HoverAsync("#plain .list-row");
        var expected = (await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('#plain .list-row')).backgroundColor"));
        var rest = await page.EvaluateAsync<string>(Paint, "item");
        await page.HoverAsync(over);
        var hovered = await page.EvaluateAsync<string>(Paint, "item");
        Assert.NotEqual(rest, hovered);
        Assert.StartsWith(expected, hovered, StringComparison.Ordinal);
        Assert.Equal(Clear, await page.EvaluateAsync<string>(Paint, "row"));
    }

    [Theory]
    [InlineData("card", "aria-current")]
    [InlineData("card", "aria-selected")]
    [InlineData("cards", "aria-current")]
    public async Task The_selection_is_painted_on_the_item_and_the_focus_on_the_row(string place, string attribute)
    {
        if (NoBrowser) return;
        var page = await Open(place, Items($"{attribute}='true'"));
        await Still(page);
        // The same state on a plain row, which is what the item has to look like.
        await Js.Run(page, "a => document.querySelector('#plain .list-row').setAttribute(a, 'true')", attribute);
        var plain = await page.EvaluateAsync<string>("""
            () => { const cs = getComputedStyle(document.querySelector('#plain .list-row')); return [cs.backgroundColor, cs.backgroundImage, cs.boxShadow].join(' | '); }
            """);
        Assert.Equal(plain, await page.EvaluateAsync<string>(Paint, "item"));
        Assert.Equal(Clear, await page.EvaluateAsync<string>(Paint, "row"));

        // Under the pointer too.
        await page.HoverAsync("#plain .list-row");
        var plainHovered = await page.EvaluateAsync<string>("""
            () => { const cs = getComputedStyle(document.querySelector('#plain .list-row')); return [cs.backgroundColor, cs.backgroundImage, cs.boxShadow].join(' | '); }
            """);
        await page.HoverAsync("#action");
        Assert.Equal(plainHovered, await page.EvaluateAsync<string>(Paint, "item"));
        Assert.Equal(Clear, await page.EvaluateAsync<string>(Paint, "row"));
        await page.Mouse.MoveAsync(0, 0);

        await page.FocusAsync("#plain .list-row");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("row", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        var focused = await page.EvaluateAsync<string[]>("() => { const s = getComputedStyle(document.getElementById('row')); return [s.outlineStyle, s.outlineWidth, s.outlineOffset]; }");
        Assert.Equal(["solid", "2px", "-2px"], focused);
        Assert.Equal(plain, await page.EvaluateAsync<string>(Paint, "item"));
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("aria-disabled='true'")]
    [InlineData("aria-busy='true'")]
    public async Task A_row_that_cannot_be_used_takes_no_hover_and_its_actions_still_work(string state)
    {
        if (NoBrowser) return;
        var page = await Open("card", Items(state, "button"));
        await Still(page);
        var rest = await page.EvaluateAsync<string>(Paint, "item");
        await page.HoverAsync("#action");
        Assert.Equal(rest, await page.EvaluateAsync<string>(Paint, "item"));
        Assert.Equal("auto", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('action')).pointerEvents"));
    }

    [Fact]
    public async Task A_pressed_row_presses_the_item_and_a_pressed_action_does_not()
    {
        if (NoBrowser) return;
        var page = await Open("card", Items("", "button"));
        await Still(page);
        await page.HoverAsync("#action");
        var hovered = await page.EvaluateAsync<string>(Paint, "item");
        await page.Mouse.DownAsync();
        Assert.Equal(hovered, await page.EvaluateAsync<string>(Paint, "item"));
        await page.Mouse.UpAsync();
        await page.HoverAsync("#row");
        await page.Mouse.DownAsync();
        Assert.NotEqual(hovered, await page.EvaluateAsync<string>(Paint, "item"));
        await page.Mouse.UpAsync();
    }

    [Fact]
    public async Task Forced_colours_outline_the_item_once()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open("card", Items("aria-current='true'"));
        await page.EmulateMediaAsync(new() { ForcedColors = Microsoft.Playwright.ForcedColors.Active });
        var r = await page.EvaluateAsync<string[]>("() => ['item', 'row'].map(id => getComputedStyle(document.getElementById(id)).outlineStyle)");
        Assert.Equal(["solid", "none"], r);
        await page.FocusAsync("#plain .list-row");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("solid", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('row')).outlineStyle"));
    }

    [Theory]
    [InlineData("ltr", "3px")]
    [InlineData("rtl", "-3px")]
    public async Task The_selected_bar_is_at_the_inline_start(string dir, string offset)
    {
        if (NoBrowser) return;
        var page = await Open("card", Items("aria-current='true'"), dir);
        await Js.Run(page, "() => document.querySelector('#plain .list-row').setAttribute('aria-current', 'true')");
        var shadows = await page.EvaluateAsync<string[]>("() => ['#item', '#plain .list-row'].map(s => getComputedStyle(document.querySelector(s)).boxShadow)");
        Assert.All(shadows, s => Assert.Contains($") {offset} 0px 0px 0px inset", s, StringComparison.Ordinal));
    }
}
