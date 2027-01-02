using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// <c>data-drag-axis="into"</c>: items put into a folder's row, a branch of a tree or a step of a breadcrumb. Nothing
/// leaves its place, the app's card follows the pointer, and only the place under it is marked.
/// </summary>
public class DragIntoTests : ScriptTestBase
{
    private const string Explorer = """
        <p class="visually-hidden" aria-live="assertive" data-drag-live data-drag-pickup="Picked up {items}" data-drag-move="Into {zone}"
           data-drag-drop="Moved to {zone}" data-drag-cancel="Back"></p>
        <div style="display:flex; gap:20px">
        <ul class="tree" role="tree" aria-label="Folders" style="width:200px">
          <li role="treeitem" id="branch" aria-expanded="false" data-value="n1" data-drag-zone="n1" data-drag-axis="into" data-drag-group="files" data-drag-label="Archive">
            <span class="tree-row"><span class="tree-toggle"></span><span class="tree-label">Archive</span></span>
            <ul role="group"><li role="treeitem" id="leaf" data-value="n2" data-drag-zone="n2" data-drag-axis="into" data-drag-group="files" data-drag-label="2025"><span class="tree-row"><span class="tree-toggle"></span><span class="tree-label">2025</span></span></li></ul>
          </li>
        </ul>
        <table class="table" id="t" style="width:500px" aria-label="Files"><tbody id="zone" data-drag-zone="inbox" data-drag-axis="into" data-drag-accept="" data-drag-group="files" data-drag-card="card">
          <tr data-value="d1" data-drag-item="d1" data-drag-zone="d1" data-drag-axis="into" data-drag-group="files" data-drag-label="Notes"><td><a href="#d1" class="file-name">Notes</a></td><td>folder</td></tr>
          <tr data-value="f1" data-drag-item="f1" data-drag-icon="ri-file-line" data-drag-label="one.pdf" aria-selected="true"><td><a href="#f1" class="file-name" id="link">one.pdf</a></td><td>12 KB</td></tr>
          <tr data-value="f2" data-drag-item="f2" aria-selected="true"><td>two.pdf</td><td>8 KB</td></tr>
          <tr data-value="f3" data-drag-item="f3" tabindex="0" data-drag-label="three.pdf"><td>three.pdf</td><td>3 KB</td></tr>
        </tbody></table></div>
        <div class="drag-card" id="card" popover="manual"><i data-drag-card-icon></i><span class="drag-card-name" data-drag-card-name></span><span class="count-badge" data-drag-card-count></span></div>
        """;

    private async Task<(IPage Page, List<string> Errors)> OpenInto(string body = Explorer)
    {
        var (page, errors) = await OpenStyled(body);
        await Js.Run(page, """
            () => { window.log = [];
              for (const n of ['sedna-dragstart', 'sedna-drop', 'sedna-dragend', 'sedna-tree-expand'])
                document.addEventListener(n, e => log.push([n, e.detail]));
              window.html = () => [...document.querySelectorAll('tr')].map(r => r.dataset.value).join(' '); }
            """);
        return (page, errors);
    }

    private static async Task Grab(IPage page, string from, string to)
    {
        await page.Locator(from).First.HoverAsync();
        await page.Mouse.DownAsync();
        var box = (await page.Locator(to).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 30, box.Y + box.Height / 2, new() { Steps = 8 });
        await Js.Frames(page);
    }

    private static Task<string> Marked(IPage page) =>
        page.EvaluateAsync<string>("() => [...document.querySelectorAll('[data-drop-state]')].map(z => z.dataset.dragZone + ':' + z.dataset.dropState).join(' ')");

    private static Task<string> Drop(IPage page) =>
        page.EvaluateAsync<string>("() => { const d = (log.filter(l => l[0] === 'sedna-drop').pop() || [])[1]; return d ? [d.item, d.items.join('+'), d.total, d.from, d.to].join(' ') : ''; }");

    [BrowserFact]
    public async Task The_items_stay_dimmed_a_card_follows_and_only_the_place_under_the_pointer_is_marked()
    {
        var (page, errors) = await OpenInto();
        var before = (await page.Locator("[data-value=f1]").BoundingBoxAsync())!;
        await Grab(page, "#link", "[data-value=d1]");
        Assert.Equal("d1:valid", await Marked(page));
        var during = (await page.Locator("[data-value=f1]").BoundingBoxAsync())!;
        Assert.Equal((before.X, before.Y, before.Width), (during.X, during.Y, during.Width));
        Assert.Equal("one.pdf|2|ri-file-line|true", await page.EvaluateAsync<string>("""
            () => [document.querySelector('[data-drag-card-name]').textContent, document.querySelector('[data-drag-card-count]').textContent,
                   document.querySelector('[data-drag-card-icon]').className, document.getElementById('card').matches(':popover-open')].join('|')
            """));
        Assert.True(await page.EvaluateAsync<bool>("() => +getComputedStyle(document.querySelector('[data-value=f1]')).opacity < 0.6 && +getComputedStyle(document.querySelector('[data-value=f2]')).opacity < 0.6"));
        await page.Mouse.UpAsync();
        Assert.Equal("f1 f1+f2 2 inbox d1", await Drop(page));
        Assert.Equal("d1 f1 f2 f3", await page.EvaluateAsync<string>("() => html()"));
        // The release is no click on the link, and nothing is left behind.
        Assert.DoesNotContain("#", page.Url, StringComparison.Ordinal);
        Assert.Equal("", await Marked(page));
        Assert.Equal(0, await page.Locator("[data-dragging], [data-drag-into], [data-drag-carried], :popover-open").CountAsync());
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_folder_does_not_take_itself_and_a_click_on_a_link_still_opens()
    {
        var (page, errors) = await OpenInto();
        await Grab(page, "[data-value=d1] td:last-child", "[data-value=d1]");
        Assert.Equal("", await Marked(page));
        await page.Mouse.UpAsync();
        Assert.Equal("", await Drop(page));
        await page.Locator("#link").ClickAsync();
        Assert.EndsWith("#f1", page.Url, StringComparison.Ordinal);
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_closed_branch_opens_under_a_resting_pointer_and_its_child_takes_the_drop()
    {
        var (page, errors) = await OpenInto();
        await Grab(page, "[data-value=f3] td", "#branch > .tree-row");
        Assert.Equal("n1:valid", await Marked(page));
        await page.WaitForFunctionAsync("() => document.getElementById('branch').getAttribute('aria-expanded') === 'true'");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => log.filter(l => l[0] === 'sedna-tree-expand').length"));
        var leaf = (await page.Locator("#leaf .tree-row").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(leaf.X + 30, leaf.Y + leaf.Height / 2, new() { Steps = 4 });
        await Js.Frames(page);
        Assert.Equal("n2:valid", await Marked(page));
        await page.Mouse.UpAsync();
        Assert.Equal("f3 f3 1 inbox n2", await Drop(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_zone_says_how_many_are_picked_when_not_all_are_in_the_page()
    {
        var (page, errors) = await OpenInto();
        await Js.Run(page, "() => document.getElementById('zone').setAttribute('data-drag-total', '340')");
        await Grab(page, "[data-value=f2] td", "[data-value=d1]");
        Assert.Equal("340", await page.Locator("[data-drag-card-count]").TextContentAsync());
        await page.Mouse.UpAsync();
        Assert.Equal("f2 f1+f2 340 inbox d1", await Drop(page));
        // One that is not in the selection travels alone.
        await Grab(page, "[data-value=f3] td:last-child", "[data-value=d1]");
        Assert.True(await page.Locator("[data-drag-card-count]").IsHiddenAsync());
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        Assert.Equal("f2 f1+f2 340 inbox d1", await Drop(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_keyboard_reaches_every_place_opens_a_branch_and_drops()
    {
        var (page, errors) = await OpenInto();
        await page.Locator("[data-value=f3]").FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await page.Keyboard.PressAsync("ArrowUp");
        Assert.Equal("d1:valid", await Marked(page));
        Assert.Equal("Into Notes", (await page.Locator("[data-drag-live]").TextContentAsync())!.Trim('\u00a0'));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("n1:valid", await Marked(page));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("true", await page.Locator("#branch").GetAttributeAsync("aria-expanded"));
        await page.Keyboard.PressAsync("PageDown");
        Assert.Equal("n2:valid", await Marked(page));
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("f3 f3 1 inbox n2", await Drop(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task An_item_taken_out_of_the_page_while_it_is_carried_still_lands()
    {
        var (page, errors) = await OpenInto();
        await Grab(page, "[data-value=f3] td", "#branch > .tree-row");
        await Js.Run(page, "() => document.querySelector('[data-value=f3]').remove()");
        await Js.Frames(page, 3);
        await page.Mouse.UpAsync();
        Assert.Equal("f3 f3 1 inbox n1", await Drop(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_dragged_row_keeps_the_widths_of_its_cells()
    {
        var (page, errors) = await OpenInto("""
            <table class="table" style="width:600px"><tbody data-drag-zone="rows">
              <tr data-drag-item="a"><td>A</td><td>A long second cell of words</td><td>3</td></tr>
              <tr data-drag-item="b"><td>A much longer first cell than that</td><td>B</td><td>4</td></tr>
              <tr data-drag-item="c"><td>C</td><td>C</td><td>5</td></tr></tbody></table>
            """);
        const string widths = "() => [...document.querySelectorAll('[data-drag-item=a] td')].map(c => Math.round(c.getBoundingClientRect().width)).join()";
        var before = await page.EvaluateAsync<string>(widths);
        var next = (await page.Locator("[data-drag-item=b]").BoundingBoxAsync())!.Y;
        await Grab(page, "[data-drag-item=a] td", "[data-drag-item=c]");
        Assert.Equal(before, await page.EvaluateAsync<string>(widths));
        // The row the line is drawn on keeps its columns too.
        Assert.Equal(before, await page.EvaluateAsync<string>(widths.Replace("=a]", "=c]", StringComparison.Ordinal)));
        // The line on the row under the pointer does not make the target come and go.
        Assert.Equal("true", await page.EvaluateAsync<string>("""
            () => new Promise(done => { const seen = []; (function look() {
                seen.push(document.querySelector('tbody').hasAttribute('data-drop-over'));
                if (seen.length < 8) requestAnimationFrame(look); else done([...new Set(seen)].join()); })(); })
            """));
        Assert.Equal(next, (await page.Locator("[data-drag-item=b]").BoundingBoxAsync())!.Y);
        await page.Mouse.UpAsync();
        Assert.Contains("a a 1 rows rows", await Drop(page), StringComparison.Ordinal);
        Assert.Empty(errors);
    }
}
