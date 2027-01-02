using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// What a file explorer asks of the parts it is put together from: a toggle in a link row, a menu opened from a
/// long press of the app's own, a folder dropped on the page, and the head of a table in a card that fills.
/// </summary>
public class FileExplorerFixTests : ScriptTestBase
{
    private const string LinkTree = """
        <ul class="tree" role="tree" aria-label="Folders">
          <li role="treeitem" id="a" aria-expanded="false" tabindex="0"><a class="tree-row" href="#a-page" tabindex="-1"><span class="tree-toggle" id="t"></span><span class="tree-label" id="l">A</span></a>
            <ul role="group"><li role="treeitem" tabindex="-1"><a class="tree-row" href="#b-page" tabindex="-1"><span class="tree-toggle"></span><span class="tree-label">B</span></a></li></ul></li></ul>
        <script>window.routed = 0; document.addEventListener('click', e => { if (e.target.closest('a') && !e.defaultPrevented) routed++; });</script>
        """;

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_toggle_of_a_link_row_opens_the_branch_and_goes_nowhere(bool touch)
    {
        var page = await Open(LinkTree, head: StylesheetTag, hasTouch: touch);
        const string open = "() => document.getElementById('a').getAttribute('aria-expanded')";
        foreach (var expected in new[] { "true", "false" })
        {
            if (touch) await page.Locator("#t").TapAsync();
            else await page.Locator("#t").ClickAsync();
            Assert.Equal(expected, await page.EvaluateAsync<string>(open));
        }
        await page.Locator("#a").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("true", await page.EvaluateAsync<string>(open));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => routed"));
        Assert.DoesNotContain("#", page.Url, StringComparison.Ordinal);
        // The rest of the row is still the link.
        await page.Locator("#l").ClickAsync();
        Assert.EndsWith("#a-page", page.Url, StringComparison.Ordinal);
    }

    [BrowserTheory]
    [InlineData("pointerdown")]
    [InlineData("pointerup")]
    [InlineData("touchend")]
    public async Task A_menu_the_app_opens_from_a_press_outlives_the_click_after_it(string when)
    {
        var page = await Open("""
            <div id="row" style="height:80px">Row</div>
            <div class="menu" id="m" popover><button class="menu-item" type="button" onclick="window.picked = true">Rename</button></div>
            """, head: StylesheetTag, hasTouch: true);
        await Js.Run(page, "w => document.getElementById('row').addEventListener(w, e => sednaUi.menu.openAt('m', 40, 40))", when);
        await page.Locator("#row").TapAsync();
        await page.WaitForFunctionAsync("() => document.getElementById('m').matches(':popover-open')");
        await Js.Frames(page, 8);
        Assert.Equal((true, false), (await page.EvaluateAsync<bool>("() => document.getElementById('m').matches(':popover-open')"), await page.EvaluateAsync<bool>("() => !!window.picked")));
        // The next tap is an ordinary one.
        await page.Locator("#m .menu-item").TapAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => !!window.picked"));
    }

    [BrowserTheory]
    [InlineData("")]
    [InlineData("card-body--flush")]
    public async Task The_head_of_a_table_in_a_filling_card_sticks_to_the_edge(string body)
    {
        var rows = string.Concat(Enumerable.Range(0, 40).Select(i => $"<tr><td>{i}</td></tr>"));
        var page = await Open($"""
            <div class="card card--fill" style="height:300px"><div class="card-body {body}" id="b">
              <table class="table table--sticky"><thead><tr><th id="h">No.</th></tr></thead><tbody>{rows}</tbody></table></div></div>
            """, head: StylesheetTag);
        await Js.Run(page, "() => { document.getElementById('b').scrollTop = 200; }");
        await Js.Frames(page);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('h').getBoundingClientRect().top - document.getElementById('b').getBoundingClientRect().top"), 1.0);
    }

    /// <summary>Files and folders as a browser hands them over: an entry each, a folder as a file of no bytes too.</summary>
    private const string Drop = """
        <input type="file" id="in" multiple>
        <div class="dropzone dropzone--page dropzone--frame" id="page" data-dropzone="page" data-dropzone-input="in" aria-hidden="true"><span>Drop to add</span></div>
        <div id="row" data-dropzone-target="week-38" style="height:60px">Week 38</div><p id="text">Text</p>
        <script>
          window.log = [];
          document.addEventListener('sedna-dropzone', e => log.push('event ' + JSON.stringify(e.detail)));
          document.addEventListener('change', e => log.push('change ' + [...e.target.files].map(f => f.name + ':' + f.size).join(',')));
          const file = name => ({ name, isFile: true, file: ok => ok(new File(['xy'], name)) });
          const dir = (name, kids) => ({ name, isDirectory: true, createReader: () => { let left = [...kids]; return { readEntries: ok => setTimeout(() => ok(left.splice(0, 1)), 0) }; } });
          window.tree = dir('week-38', [file('a.pdf'), dir('photos', [file('b.jpg'), file('c.jpg')]), dir('empty', [])]);
          window.fire = (type, id, entries) => {
            const e = new Event(type, { bubbles: true, cancelable: true });
            const files = entries.map(x => new File(x.isFile ? ['xy'] : [], x.name));
            Object.defineProperty(e, 'dataTransfer', { value: { types: ['Files'], files, items: entries.map(x => ({ kind: 'file', webkitGetAsEntry: () => x })), dropEffect: '' } });
            document.getElementById(id).dispatchEvent(e);
          };
        </script>
        """;

    private static Task<string> Log(IPage page) => page.EvaluateAsync<string>("() => log.join('\\n')");

    [BrowserFact]
    public async Task A_dropped_folder_is_its_files_with_their_paths()
    {
        var page = await Open(Drop, head: StylesheetTag);
        await Js.Run(page, "() => { page.setAttribute('data-dropzone-folders', ''); fire('dragenter', 'row', [tree]); fire('drop', 'row', [file('note.txt'), tree]); }");
        await page.WaitForFunctionAsync("() => log.length === 2");
        Assert.Equal("""
            event {"target":"week-38","paths":["note.txt","week-38/a.pdf","week-38/photos/b.jpg","week-38/photos/c.jpg"],"folders":["week-38"],"taken":true}
            change note.txt:2,a.pdf:2,b.jpg:2,c.jpg:2
            """.ReplaceLineEndings("\n"), await Log(page));
    }

    [BrowserFact]
    public async Task A_folder_the_zone_does_not_take_is_left_out_and_named()
    {
        var page = await Open(Drop, head: StylesheetTag);
        await Js.Run(page, "() => { fire('dragenter', 'text', [tree]); fire('drop', 'text', [tree]); }");
        await page.WaitForFunctionAsync("() => log.length === 1");
        await Js.Frames(page, 3);
        Assert.Equal("""event {"target":null,"paths":[],"folders":["week-38"],"taken":false}""", await Log(page));
        // Files alone are delivered as ever, in the drop itself.
        Assert.Equal("change n.txt:2", await page.EvaluateAsync<string>("() => { log = []; fire('dragenter', 'text', [file('n.txt')]); fire('drop', 'text', [file('n.txt')]); return log[1]; }"));
    }

    [BrowserFact]
    public async Task The_frame_leaves_the_page_in_sight_and_marks_the_place_under_the_pointer()
    {
        var page = await Open(Drop, head: StylesheetTag);
        await Js.Run(page, "() => { fire('dragenter', 'row', [file('a')]); fire('dragover', 'row', [file('a')]); }");
        Assert.Equal("true|rgba(0, 0, 0, 0)|true", await page.EvaluateAsync<string>("""
            () => [page.classList.contains('dropzone--over') && getComputedStyle(page).display !== 'none', getComputedStyle(page).backgroundColor, row.hasAttribute('data-dropzone-over')].join('|')
            """));
        await Js.Run(page, "() => fire('dragover', 'text', [file('a')])");
        Assert.False(await page.EvaluateAsync<bool>("() => row.hasAttribute('data-dropzone-over')"));
        await Js.Run(page, "() => { fire('dragover', 'row', [file('a')]); fire('drop', 'row', [file('a')]); }");
        Assert.Equal(0, await page.Locator("[data-dropzone-over], .dropzone--over").CountAsync());
    }
}
