using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>The JSON viewer: the text as it was written, the tree's keyboard over it, and a large document drawn as it is opened.</summary>
[Collection(ClipboardCollection.Name)]
public class JsonViewTests : ScriptTestBase
{
    private const string Order = """
        { "number": "ORD-1", "10": 1, "2": 2, "id": 12345678901234567890, "rate": 1.50, "same": 1, "same": 2,
          "ok": true, "none": null, "path": "C:\\dock \"3\"", "to": { "city": "Kiel", "at": [1, [2, 3], {}] }, "a/b~c": [] }
        """;

    private async Task<IPage> OpenView(string json, string attributes = "", string dir = "ltr")
    {
        var page = await Open($"""
            <main dir="{dir}"><button id="before">Before</button><div class="code-block"><button id="open" data-json-view-action="open">Open</button><button id="close" data-json-view-action="close">Close</button>
            <button id="copy" data-copy-target>Copy</button>
            <div class="json-view" id="j" data-json-view data-json-view-eager data-json-view-label="Order" {attributes}><pre></pre></div></div></main>
            """, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await Js.Run(page, "t => { document.querySelector('#j pre').textContent = t; }", json);
        await page.WaitForFunctionAsync("() => { const s = document.getElementById('j').dataset.jsonViewState; return s && s !== 'empty'; }");
        return page;
    }

    private static async Task<string[]> Rows(IPage page) => await page.EvaluateAsync<string[]>("""
        () => [...document.querySelectorAll('#j [role="treeitem"]')].filter(i => i.checkVisibility())
          .map(i => [...i.querySelector('.tree-row').children].map(c => c.textContent).filter(Boolean).join(': '))
        """);

    [BrowserFact]
    public async Task Every_value_shows_as_it_was_written_in_its_order_and_with_its_type()
    {
        var page = await OpenView(Order);

        Assert.Equal(["number: \"ORD-1\"", "10: 1", "2: 2", "id: 12345678901234567890", "rate: 1.50", "same: 1", "same: 2",
            "ok: true", "none: null", "path: \"C:\\\\dock \\\"3\\\"\"", "to: {2}", "a/b~c: [0]"], await Rows(page));
        Assert.Equal(["string", "number", "number", "number", "number", "number", "number", "boolean", "null", "string", "object", "array"],
            await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('#j .json-view-value')].map(v => v.dataset.jsonViewType)"));
        Assert.False(await page.Locator("#j pre").IsVisibleAsync());
        Assert.Equal("Order", await page.GetAttributeAsync("#j [role=tree]", "aria-label"));
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task The_keyboard_opens_a_branch_and_walks_into_it_in_either_direction_of_the_page(string dir)
    {
        var page = await OpenView(Order, dir: dir);
        await page.FocusAsync("#copy");
        await page.Keyboard.PressAsync(Keys.Tab);
        await page.Keyboard.PressAsync("t");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.WaitForFunctionAsync("() => document.activeElement.querySelector('[role=group]')");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowRight");

        Assert.Equal("/to/at", await page.EvaluateAsync<string>("() => document.activeElement.dataset.value"));
        Assert.Contains("1: [2]", await Rows(page));
        Assert.Null(await page.GetAttributeAsync("[data-value='/to/at']", "aria-busy"));
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("/to", await page.EvaluateAsync<string>("() => document.activeElement.dataset.value"));
    }

    [BrowserFact]
    public async Task Buttons_open_and_close_all_and_the_copy_button_takes_the_text_as_written()
    {
        var page = await OpenView(Order);
        await page.ClickAsync("#open");
        Assert.Contains("1: 3", await Rows(page));
        Assert.Contains("2: {0}", await Rows(page));

        await page.FocusAsync("[data-value='/to/at/1/0']");
        await Js.Run(page, "() => document.getElementById('close').click()");
        Assert.Equal(12, (await Rows(page)).Length);
        Assert.Equal("/to", await page.EvaluateAsync<string>("() => document.activeElement.dataset.value"));
        Assert.Equal(1, await page.Locator("#j [role=treeitem][tabindex='0']").CountAsync());

        await Js.Run(page, "() => { navigator.clipboard.writeText = t => { window.taken = t; return Promise.resolve(); }; }");
        await page.ClickAsync("#copy");
        await page.WaitForFunctionAsync("() => document.getElementById('copy').dataset.copied");
        Assert.Equal(Order, await page.EvaluateAsync<string>("() => window.taken"));
    }

    [BrowserFact]
    public async Task A_changed_text_keeps_what_the_reader_opened_and_where_the_keyboard_is()
    {
        var page = await OpenView("""{ "a": { "x": 1 }, "b": { "y": 1 } }""");
        await page.FocusAsync("[data-value='/b']");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.WaitForSelectorAsync("[data-value='/b/y']");
        await Js.Run(page, """t => { document.querySelector('#j pre').textContent = t; }""", """{ "b": { "y": 2 }, "a": { "x": 1 } }""");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-value=\"/b/y\"]')?.textContent.includes('2')");

        Assert.Equal(["b: {1}", "y: 2", "a: {1}"], await Rows(page));
        Assert.Equal("/b", await page.EvaluateAsync<string>("() => document.activeElement.dataset.value"));
    }

    [BrowserTheory]
    [InlineData("0", 2)]
    [InlineData("2", 4)]
    [InlineData("all", 5)]
    public async Task As_many_levels_start_open_as_the_app_says(string open, int rows)
    {
        var page = await OpenView("""{ "a": { "b": { "c": 1 } }, "d": { "e": 1 } }""", $"data-json-view-open=\"{open}\"");
        Assert.Equal(rows, (await Rows(page)).Length);
    }

    [BrowserTheory]
    [InlineData("{ \"a\": ")]
    [InlineData("<b>no</b>")]
    public async Task A_text_that_is_not_json_stays_as_it_was_written(string text)
    {
        var page = await OpenView(text);

        Assert.Equal("invalid", await page.GetAttributeAsync("#j", "data-json-view-state"));
        Assert.True(await page.Locator("#j pre").IsVisibleAsync());
        Assert.False(await page.Locator("#j [role=tree]").IsVisibleAsync());
    }

    [BrowserTheory]
    [InlineData("42", "42")]
    [InlineData("\"text\"", "\"text\"")]
    [InlineData("[]", "[0]")]
    public async Task A_document_that_is_one_value_is_one_row(string text, string row)
    {
        var page = await OpenView(text);
        Assert.Equal([row], await Rows(page));
    }

    [BrowserFact]
    public async Task A_long_list_is_drawn_in_ranges_and_opening_all_of_it_stops_in_time()
    {
        var page = await OpenView("[" + string.Join(',', Enumerable.Range(0, 25_000).Select(i => $"{{\"id\":{i}}}")) + "]");
        Assert.Equal(["0 – 9999", "10000 – 19999", "20000 – 24999"], await Rows(page));

        await page.ClickAsync("#open");
        var count = await page.Locator("#j [role=treeitem]").CountAsync();
        Assert.InRange(count, 1000, 2000);
        Assert.Contains("24900 – 24999", await Rows(page));
    }

    [BrowserFact]
    public async Task A_deep_document_opens()
    {
        var page = await OpenView(string.Concat(Enumerable.Repeat("[", 400)) + string.Concat(Enumerable.Repeat("]", 400)), "data-json-view-open=\"all\"");
        Assert.Equal(399, await page.Locator("#j [role=treeitem]").CountAsync());
    }
}
