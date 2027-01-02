using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// <c>data-row-select</c>: whole rows picked as a file manager picks them, in a table, in a grid of tiles and in a
/// list that renders only a window of its rows.
/// </summary>
public class RowSelectTests : ScriptTestBase
{
    private static string Rows(int count, string extra = "") => string.Concat(Enumerable.Range(0, count).Select(i => $"""
        <tr data-value="r{i}"{(i == 3 ? " aria-disabled=\"true\"" : "")}>
          <td><a class="file-cell" href="#opened-{i}" data-row-open><span class="file-name">{(char)('A' + i)}file</span></a></td>
          <td>{i} KB</td><td><button type="button" class="btn btn--sm">Menu</button>{extra}</td>
        </tr>
        """));

    private static string Table(string extra = "") => $"""
        <button id="before" type="button">Before</button>
        <table class="table" id="g" role="grid" aria-label="Files" aria-multiselectable="true" data-row-select>
          <thead><tr><th>Name</th><th>Size</th><th>Actions</th></tr></thead>
          <tbody>{Rows(6, extra)}</tbody>
        </table>
        <button id="after" type="button">After</button>
        """;

    private static readonly string Tiles = $"""
        <div style="width:420px">
        <div class="file-grid" id="g" role="grid" aria-label="Files" aria-multiselectable="true" data-row-select style="grid-template-columns:repeat(3,1fr)">
        {string.Concat(Enumerable.Range(0, 8).Select(i => $"""
          <div class="file-tile" role="row" data-value="r{i}"><div role="gridcell">
            <label class="form-check file-tile-check"><input type="checkbox" data-row-check aria-label="Select {i}"></label>
            <a class="file-tile-open" href="#opened-{i}" data-row-open><span class="file-name">Tile {i}</span></a></div></div>
          """))}
        </div></div>
        """;

    private async Task<(IPage Page, List<string> Errors)> OpenRows(string body, bool hasTouch = false)
    {
        // Heard from the start: a grid says how many tiles fit as soon as it is laid out.
        var page = await Open(body, head: StylesheetTag + """
            <script>window.log = [];
              for (const n of ['sedna-row-select', 'sedna-row-open', 'sedna-row-find', 'sedna-tile-columns'])
                document.addEventListener(n, e => log.push([n.replace('sedna-', ''), e.detail]));</script>
            """, hasTouch: hasTouch);
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);
        return (page, errors);
    }

    private static Task<string> Picked(IPage page) =>
        page.EvaluateAsync<string>("() => [...document.querySelectorAll('#g [aria-selected=true]')].map(r => r.dataset.value).join(' ')");

    private static Task<string> Focused(IPage page) =>
        page.EvaluateAsync<string>("() => document.activeElement.dataset.value || document.activeElement.id || document.activeElement.tagName");

    private static Task<string> Last(IPage page, string name) =>
        page.EvaluateAsync<string>("n => { const d = (log.filter(l => l[0] === n).pop() || [])[1]; return d ? JSON.stringify(d) : ''; }", name);

    [BrowserFact]
    public async Task A_click_picks_one_row_ctrl_adds_and_shift_picks_the_range()
    {
        var (page, errors) = await OpenRows(Table());
        await page.Locator("[data-value=r1] td:nth-child(2)").ClickAsync();
        Assert.Equal("r1", await Picked(page));
        Assert.Equal("r1", await Focused(page));
        await page.Locator("[data-value=r4] td:nth-child(2)").ClickAsync(new() { Modifiers = [KeyboardModifier.ControlOrMeta] });
        Assert.Equal("r1 r4", await Picked(page));
        await page.Locator("[data-value=r1] td:nth-child(2)").ClickAsync();
        await page.Locator("[data-value=r5] td:nth-child(2)").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        // The disabled row is passed over.
        Assert.Equal("r1 r2 r4 r5", await Picked(page));
        Assert.Equal("""{"item":"r5","reset":true,"from":1,"to":5,"selected":true,"items":["r1","r2","r4","r5"]}""", await Last(page, "row-select"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_rows_are_one_tab_stop_and_the_keys_move_pick_and_extend()
    {
        var (page, errors) = await OpenRows(Table());
        await page.Locator("#before").FocusAsync();
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("r0", await Focused(page));
        Assert.Equal("", await Picked(page));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("r1", await Picked(page));
        await page.Keyboard.PressAsync("Shift+ArrowDown");
        Assert.Equal("r1 r2", await Picked(page));
        await page.Keyboard.PressAsync("Shift+ArrowUp");
        Assert.Equal("r1", await Picked(page));
        await page.Keyboard.PressAsync(Keys.PageMoveToEnd);
        Assert.Equal("r1", await Picked(page));
        Assert.Equal("r5", await Focused(page));
        await page.Keyboard.PressAsync("Space");
        Assert.Equal("r1 r5", await Picked(page));
        await page.Keyboard.PressAsync("c");
        Assert.Equal("r2", await Picked(page));
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        Assert.Equal("r0 r1 r2 r4 r5", await Picked(page));
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("", await Picked(page));
        await page.Keyboard.PressAsync("F2");
        Assert.Equal("A", await Focused(page));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("BUTTON", await Focused(page));
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("r2", await Focused(page));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_link_picks_on_a_click_and_opens_on_a_double_click_and_enter()
    {
        var (page, errors) = await OpenRows(Table());
        await page.Locator("[data-value=r1] .file-name").ClickAsync();
        Assert.Equal("r1", await Picked(page));
        Assert.DoesNotContain("#", page.Url, StringComparison.Ordinal);
        await page.Locator("[data-value=r1] .file-name").DblClickAsync();
        Assert.EndsWith("#opened-1", page.Url, StringComparison.Ordinal);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        Assert.EndsWith("#opened-2", page.Url, StringComparison.Ordinal);
        Assert.Equal("""{"item":"r2","index":2}""", await Last(page, "row-open"));
        // The row's own button is its own, and a handler keeps the link from being followed.
        await page.Locator("[data-value=r4] button").ClickAsync();
        Assert.Equal("r2", await Picked(page));
        await Js.Run(page, "() => addEventListener('sedna-row-open', e => e.preventDefault())");
        await page.Locator("[data-value=r0] .file-name").DblClickAsync();
        Assert.EndsWith("#opened-2", page.Url, StringComparison.Ordinal);
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_finger_opens_with_a_tap_and_picks_while_something_is_picked()
    {
        var (page, errors) = await OpenRows(Tiles, hasTouch: true);
        await page.Locator("[data-value=r1] .file-name").TapAsync();
        Assert.EndsWith("#opened-1", page.Url, StringComparison.Ordinal);
        Assert.Equal("", await Picked(page));
        await page.Locator("[data-value=r2] .file-tile-check").TapAsync();
        Assert.Equal("r2", await Picked(page));
        await page.Locator("[data-value=r4] .file-name").TapAsync();
        Assert.Equal("r2 r4", await Picked(page));
        Assert.EndsWith("#opened-1", page.Url, StringComparison.Ordinal);
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Tiles_move_in_two_directions_and_their_checkboxes_follow()
    {
        var (page, errors) = await OpenRows(Tiles);
        await page.Locator("[data-value=r1] .file-name").ClickAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("r4", await Picked(page));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("r5", await Picked(page));
        await page.Keyboard.PressAsync("ArrowDown");
        // The line below has no third tile: the last one is as near as it gets.
        Assert.Equal("r7", await Picked(page));
        Assert.Equal("7", await page.EvaluateAsync<string>("() => [...document.querySelectorAll('#g input')].map((c, i) => c.checked ? i : '').join('')"));
        await page.Locator("[data-value=r0] input").ClickAsync();
        Assert.Equal("r0 r7", await Picked(page));
        await Js.Run(page, "() => { document.documentElement.dir = 'rtl'; }");
        await page.Locator("[data-value=r1] .file-name").ClickAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("r2", await Picked(page));
        Assert.Empty(errors);
    }

    /// <summary>A list that draws a window of 1,000 rows as it scrolls, as a virtualizing component does.</summary>
    private const string Virtual = """
        <div id="box" style="height:300px; overflow:auto">
        <table class="table table--sticky" id="g" role="grid" aria-label="Files" aria-multiselectable="true" aria-rowcount="1001" data-row-select>
          <thead><tr aria-rowindex="1"><th>Name</th></tr></thead><tbody></tbody></table></div>
        <script>
          const box = document.getElementById('box'), body = document.querySelector('#g tbody'), H = 30;
          window.picked = new Set();
          document.addEventListener('sedna-row-select', e => { const d = e.detail;
            if (d.reset) picked.clear();
            for (let i = d.from; i <= d.to; i++) d.selected ? picked.add(i) : picked.delete(i); });
          window.draw = () => {
            const from = Math.max(0, Math.floor(box.scrollTop / H) - 3), to = Math.min(1000, from + 18);
            const keep = new Map([...body.querySelectorAll('tr[data-value]')].map(r => [r.dataset.value, r]));
            const rows = [];
            const gap = h => { const r = document.createElement('tr'); r.style.height = h + 'px'; return r; };
            rows.push(gap(from * H));
            for (let i = from; i < to; i++) {
              let r = keep.get('r' + i);
              if (!r) { r = document.createElement('tr'); r.dataset.value = 'r' + i; r.style.height = H + 'px';
                r.setAttribute('aria-rowindex', i + 2); r.innerHTML = '<td style="padding:0">Row ' + i + '</td>'; }
              r.setAttribute('aria-selected', String(picked.has(i)));
              rows.push(r);
            }
            rows.push(gap((1000 - to) * H));
            body.replaceChildren(...rows);
          };
          draw();
          let waiting; box.addEventListener('scroll', () => { clearTimeout(waiting); waiting = setTimeout(draw, 30); }); // page-timer: a list that renders after the scroll has rested
        </script>
        """;

    [BrowserFact]
    public async Task A_row_outside_the_window_is_reached_and_a_range_runs_over_rows_never_drawn()
    {
        var (page, errors) = await OpenRows(Virtual);
        await page.Locator("[data-value=r2]").ClickAsync();
        await page.Keyboard.PressAsync(Keys.PageSelectToEnd);
        await page.WaitForFunctionAsync("() => document.activeElement.dataset.value === 'r999'");
        Assert.Equal(998, await page.EvaluateAsync<int>("() => picked.size"));
        await page.Keyboard.PressAsync("Home");
        await page.WaitForFunctionAsync("() => document.activeElement.dataset.value === 'r0'");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => picked.size"));
        // Under the sticky header is not in view.
        Assert.True(await page.EvaluateAsync<bool>("""
            () => document.activeElement.getBoundingClientRect().top >= document.querySelector('thead').getBoundingClientRect().bottom - 1
            """));
        await Js.Run(page, "() => sednaUi.rowSelect.go('g', 500)");
        await page.WaitForFunctionAsync("() => document.activeElement.dataset.value === 'r500'");
        await page.Keyboard.PressAsync("z");
        Assert.Equal("""{"text":"z","index":500}""", await Last(page, "row-find"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Scrolling_the_focused_row_away_keeps_the_place_and_one_tab_stop()
    {
        var (page, errors) = await OpenRows(Virtual);
        await page.Locator("[data-value=r2]").ClickAsync();
        await Js.Run(page, "() => { box.scrollTop = 9000; }");
        await page.WaitForFunctionAsync("() => document.activeElement.id === 'g'");
        Assert.Equal("0", await page.EvaluateAsync<string>("() => [...document.querySelectorAll('#g, #g tr')].filter(r => r.tabIndex === 0).map(r => r.tabIndex).join()"));
        await page.Keyboard.PressAsync("ArrowDown");
        await page.WaitForFunctionAsync("() => document.activeElement.dataset.value === 'r3'");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_grid_of_tiles_says_how_many_fit_and_its_lines_keep_the_columns()
    {
        var (page, errors) = await OpenRows("""
            <div id="w" style="width:600px"><div class="file-grid" id="t" data-tile-columns="2">
              <div class="file-grid-row"><div class="file-tile">A</div><div class="file-tile">B</div></div>
              <div class="file-grid-row"><div class="file-tile" id="c">C</div></div></div></div>
            """);
        await page.WaitForFunctionAsync("() => log.length > 0");
        var columns = await page.EvaluateAsync<int>("() => log[0][1].columns");
        Assert.Equal(await page.EvaluateAsync<int>("() => getComputedStyle(t).gridTemplateColumns.split(' ').length"), columns);
        Assert.True(columns > 2);
        Assert.True(await page.EvaluateAsync<bool>("() => Math.abs(c.offsetWidth - document.querySelector('.file-tile').offsetWidth) < 1"));
        Assert.Empty(errors);
    }
}
