using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary><c>data-name-edit</c>: a name edited where it stands, whose text is the reader's until the edit ends.</summary>
public class NameEditTests : ScriptTestBase
{
    private const string Body = """
        <table class="table" id="g" role="grid" aria-label="Files" data-row-select><tbody>
          <tr data-value="a"><td><span class="file-cell" id="cell"><span class="file-name">stock.check.xlsx</span></span></td></tr>
          <tr data-value="b"><td>Other</td></tr></tbody></table>
        <ul class="tree" role="tree" aria-label="Folders"><li role="treeitem" id="node" tabindex="0"><span class="tree-row"><span class="tree-toggle"></span><span id="node-name">Archive.old</span></span></li></ul>
        <button id="out" type="button">Out</button>
        <script>
          window.log = [];
          for (const n of ['sedna-name-save', 'sedna-name-cancel']) document.addEventListener(n, e => log.push(n.slice(11) + ':' + (e.detail.value ?? '')));
          window.edit = (id, value, all) => { document.getElementById(id).innerHTML =
            '<span class="name-edit"><input class="form-input form-input--sm" data-name-edit="' + id + '"' + (all ? ' data-name-edit-all' : '') + ' value="' + value + '" aria-label="Name"></span>'; };
        </script>
        """;

    private static Task<string> Selected(IPage page) =>
        page.EvaluateAsync<string>("() => { const f = document.activeElement; return f.value.slice(f.selectionStart, f.selectionEnd); }");

    private static Task<string> Log(IPage page) => page.EvaluateAsync<string>("() => log.join(' ')");

    [BrowserFact]
    public async Task The_field_takes_the_focus_with_the_name_picked_up_to_its_ending()
    {
        var (page, errors) = await OpenStyled(Body);
        await Js.Run(page, "() => edit('cell', 'stock.check.xlsx')");
        Assert.Equal("stock.check", await Selected(page));
        await page.Keyboard.TypeAsync("count");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("save:count.xlsx", await Log(page));
        await Js.Run(page, "() => edit('node-name', 'Archive.old', true)");
        Assert.Equal("Archive.old", await Selected(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Escape_gives_up_and_the_focus_goes_back_to_the_row()
    {
        var (page, errors) = await OpenStyled(Body);
        await page.Locator("[data-value=a]").ClickAsync();
        await Js.Run(page, "() => edit('cell', 'a.txt')");
        await page.Keyboard.TypeAsync("b");
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("cancel:", await Log(page));
        await Js.Run(page, "() => { cell.innerHTML = '<span class=\"file-name\">a.txt</span>'; }");
        await page.WaitForFunctionAsync("() => document.activeElement.dataset.value === 'a'");
        // A second edit of the same name starts afresh.
        await Js.Run(page, "() => edit('cell', 'a.txt')");
        Assert.Equal("a.txt", await page.EvaluateAsync<string>("() => document.activeElement.value"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_typed_text_survives_a_field_drawn_again_and_a_refusal()
    {
        var (page, errors) = await OpenStyled(Body);
        await Js.Run(page, "() => edit('cell', 'a.txt')");
        await page.Keyboard.TypeAsync("longer");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Js.Frames(page);
        // The row scrolled out of a virtualized list, and came back.
        await Js.Run(page, "() => { cell.innerHTML = ''; }");
        await Js.Frames(page, 3);
        Assert.Equal("", await Log(page));
        await Js.Run(page, "() => edit('cell', 'a.txt')");
        Assert.Equal("longer.txt", await page.EvaluateAsync<string>("() => document.activeElement.value"));
        await page.Keyboard.TypeAsync("X");
        Assert.Equal("longeXr.txt", await page.EvaluateAsync<string>("() => document.activeElement.value"));
        await page.Keyboard.PressAsync("Enter");
        // Refused: the app keeps the field, and leaving it does not send the same name again.
        await Js.Run(page, "() => document.activeElement.setAttribute('aria-invalid', 'true')");
        await page.Locator("#out").ClickAsync();
        await Js.Frames(page, 3);
        Assert.Equal("save:longeXr.txt", await Log(page));
        Assert.Equal("longeXr.txt", await page.Locator("[data-name-edit]").InputValueAsync());
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Leaving_the_field_saves_a_changed_name_and_gives_up_an_unchanged_one()
    {
        var (page, errors) = await OpenStyled(Body);
        await Js.Run(page, "() => edit('node-name', 'Archive')");
        // A press in the field is the field's, not the tree's.
        await page.Locator("#node-name input").ClickAsync();
        Assert.Equal("INPUT", await page.EvaluateAsync<string>("() => document.activeElement.tagName"));
        await page.Locator("#out").ClickAsync();
        await page.WaitForFunctionAsync("() => log.length === 1");
        await Js.Run(page, "() => { document.getElementById('node-name').textContent = 'Archive'; }");
        await Js.Settle(page);
        await Js.Run(page, "() => edit('node-name', 'Archive')");
        await page.Keyboard.TypeAsync("New");
        await page.Locator("#out").ClickAsync();
        await page.WaitForFunctionAsync("() => log.length === 2");
        Assert.Equal("cancel: save:New", await Log(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_field_is_as_wide_as_its_text_and_leaves_the_row_its_height()
    {
        var (page, errors) = await OpenStyled(Body);
        const string row = "() => document.querySelector('[data-value=a]').getBoundingClientRect().height";
        var before = await page.EvaluateAsync<double>(row);
        await Js.Run(page, "() => edit('cell', 'a-name-of-some-length.txt')");
        Assert.Equal(before, await page.EvaluateAsync<double>(row), 1.0);
        const string width = "() => document.activeElement.getBoundingClientRect().width";
        var narrow = await page.EvaluateAsync<double>(width);
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.TypeAsync("-and-more-of-it");
        Assert.True(await page.EvaluateAsync<double>(width) > narrow + 20);
        Assert.Empty(errors);
    }
}
