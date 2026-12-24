using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The command palette and the header search over rows the app renders: the app answers each
/// keystroke with rows of its own, late or twice, and the script keeps the keyboard, the active
/// row, the focus and what is said.
/// </summary>
public class RenderedRowsTests : ScriptTestBase
{
    private const string Live = """
        data-say-results="{count} for {query}" data-say-empty="Nothing for {query}" data-say-loading="Searching"
        """;

    private const string Palette = $"""
        <button id="before">Before</button>
        <dialog class="palette" data-palette data-palette-source="server" aria-label="Find">
            <input class="palette-input" type="text" aria-label="Find">
            <div class="palette-list" aria-label="Results"></div>
            <p class="visually-hidden" role="status" data-palette-live {Live}></p>
        </dialog>
        """;

    private const string Search = $"""
        <search class="search" style="max-width: 20rem">
            <input class="search-input" type="search" data-search data-search-source="server" placeholder="Search" aria-label="Search">
            <p class="visually-hidden" role="status" data-search-live {Live}></p>
        </search>
        <button id="before">Before</button>
        <div class="search-panel" data-search-panel hidden>
            <div data-search-list aria-label="Results"></div>
        </div>
        """;

    /// <summary>
    /// The app: <c>app.answer('a b c')</c> renders a row per id with new elements, as a framework
    /// does for a list it replaces; <c>!</c> after an id is a disabled row. <c>app.log</c> holds
    /// what it heard, in order.
    /// </summary>
    private const string App = """
        () => {
            const list = document.querySelector('.palette-list, [data-search-list]');
            const input = document.querySelector('input');
            const look = list.matches('.palette-list') ? 'palette-item' : 'search-item';
            window.app = {
                log: [],
                answer(ids) {
                    list.innerHTML = ids ? '<div role="group" aria-label="Orders">' + ids.split(' ').map(id =>
                        `<div class="${look}" role="option" id="${id.replace('!', '')}"${id.endsWith('!') ? ' aria-disabled="true"' : ''}>${id}</div>`).join('') + '</div>' : '';
                },
                busy(on) { list.setAttribute('aria-busy', String(on)); },
                state() {
                    const chosen = [...list.querySelectorAll('[aria-selected="true"]')].map(r => r.id).join();
                    const active = input.getAttribute('aria-activedescendant') || '-';
                    return `${chosen || '-'} ${active} ${document.activeElement === input ? 'focus' : 'lost'}`;
                }
            };
            input.addEventListener('input', () => app.log.push('query:' + input.value));
            // On the document, where a framework listens.
            document.addEventListener('click', e => { const r = e.target.closest('[role=option]'); if (r) app.log.push('click:' + r.id); });
        }
        """;

    private async Task<IPage> Palettes(string answer = "a b c")
    {
        var (page, _) = await OpenStyled(Palette);
        await Js.Run(page, App);
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.palette.open()"));
        await Answer(page, answer);
        return page;
    }

    private async Task<IPage> Searches()
    {
        var (page, _) = await OpenStyled(Search);
        await Js.Run(page, App);
        await page.Locator("input").FocusAsync();
        return page;
    }

    /// <summary>The app's rows, and the frame in which the script has seen them.</summary>
    private static async Task Answer(IPage page, string ids)
    {
        await Js.Run(page, "ids => app.answer(ids)", ids);
        await Js.Frames(page);
    }

    private static Task<string> State(IPage page) => page.EvaluateAsync<string>("() => app.state()");
    private static Task<string> Log(IPage page) => page.EvaluateAsync<string>("() => app.log.splice(0).join(' ')");
    private static Task<string> Said(IPage page) => page.EvaluateAsync<string>("() => document.querySelector('[role=status]').textContent.trim()");
    private static Task<bool> IsOpen(IPage page) => page.EvaluateAsync<bool>("() => document.querySelector('dialog').open");

    [Fact]
    public async Task The_shortcut_opens_it_with_nothing_registered_and_the_keys_walk_the_apps_rows()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Palette);
        await Js.Run(page, App);
        await page.Keyboard.PressAsync(Keys.Primary("k"));
        await Answer(page, "x! a b c");

        Assert.Equal("a a focus", await State(page));
        string[] keys = ["ArrowDown", "ArrowDown", "ArrowDown", "ArrowUp", "Home", "End"];
        string[] at = ["b", "c", "a", "c", "a", "c"];
        for (var i = 0; i < keys.Length; i++)
        {
            await page.Keyboard.PressAsync(keys[i]);
            Assert.Equal($"{at[i]} {at[i]} focus", await State(page));
        }

        var roles = await page.EvaluateAsync<string>("""
            () => {
                const i = document.querySelector('input'), l = document.querySelector('.palette-list');
                return [i.getAttribute('role'), l.getAttribute('role'), i.getAttribute('aria-controls') === l.id && !!l.id].join();
            }
            """);
        Assert.Equal("combobox,listbox,true", roles);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_late_answer_keeps_the_row_the_reader_moved_to()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        await page.Keyboard.PressAsync("ArrowDown");

        // The same record in a new element, further down.
        await Answer(page, "n a m b c");
        Assert.Equal("b b focus", await State(page));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("c c focus", await State(page));

        // The same elements, written with other records.
        await Js.Run(page, """
            () => {
                const rows = document.querySelectorAll('[role=option]'), ids = ['c', 'a', 'm', 'b', 'n'];
                rows.forEach(r => r.removeAttribute('id'));
                rows.forEach((r, i) => { r.id = ids[i]; r.textContent = ids[i]; });
            }
            """);
        await Js.Frames(page);
        Assert.Equal("c c focus", await State(page));

        // Its record is gone: back to the first row, and the next answer's first after it.
        await Answer(page, "d e");
        Assert.Equal("d d focus", await State(page));
        await Answer(page, "f d e");
        Assert.Equal("f f focus", await State(page));
    }

    [Fact]
    public async Task Typing_starts_again_from_the_first_row_at_the_top()
    {
        if (NoBrowser) return;
        var page = await Palettes(string.Join(' ', Enumerable.Range(1, 60).Select(n => "r" + n)));
        await page.Keyboard.PressAsync("End");
        Assert.True(await page.EvaluateAsync<double>("() => document.querySelector('.palette-list').scrollTop") > 0);

        await page.Keyboard.TypeAsync("q");
        await Answer(page, string.Join(' ', Enumerable.Range(1, 60).Reverse().Select(n => "r" + n)));

        Assert.Equal("r60 r60 focus", await State(page));
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.querySelector('.palette-list').scrollTop"));
    }

    [Fact]
    public async Task Enter_clicks_the_row_and_the_palette_closes_and_empties_after_the_click()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        await page.Keyboard.TypeAsync("q");
        await page.Keyboard.PressAsync("ArrowDown");
        await Log(page);

        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => !document.querySelector('dialog').open && app.log.length > 1");

        // The app hears the click before the emptied query, which would render the row away.
        Assert.Equal("click:b query:", await Log(page));

        // The next time starts from the first row.
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.palette.open()"));
        await Js.Frames(page);
        Assert.Equal("a a focus", await State(page));
    }

    [Fact]
    public async Task A_row_can_keep_the_palette_open_and_a_pointer_leaves_the_focus_in_the_input()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        await Js.Run(page, "() => document.getElementById('b').setAttribute('data-palette-keep', '')");

        await page.Locator("#b").ClickAsync();
        await Js.Frames(page, 5);

        Assert.Equal("click:b", await Log(page));
        Assert.True(await IsOpen(page));
        Assert.Equal("a a focus", await State(page));

        await page.Locator("#c").ClickAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('dialog').open");
    }

    [Fact]
    public async Task While_an_answer_is_awaited_enter_picks_only_a_row_the_reader_moved_to()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        await page.Keyboard.TypeAsync("q");
        await Js.Run(page, "() => app.busy(true)");
        await Log(page);

        await page.Keyboard.PressAsync("Enter");
        await Js.Frames(page, 5);
        Assert.Equal("", await Log(page));
        Assert.True(await IsOpen(page));

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => !document.querySelector('dialog').open");
        Assert.StartsWith("click:b", await Log(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_was_found_is_said_once_in_the_apps_words()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        Assert.Equal("", await Said(page));

        await page.Keyboard.TypeAsync("q");
        await Js.Run(page, "() => app.busy(true)");
        await Js.Frames(page);
        Assert.Equal("Searching", await Said(page));

        await Js.Run(page, "() => { app.answer('a b'); app.busy(false); }");
        await Js.Frames(page);
        Assert.Equal("2 for q", await Said(page));

        // The same answer rendered again is not news.
        await Js.Run(page, "() => { window.changes = 0; new MutationObserver(() => changes++).observe(document.querySelector('[role=status]'), { childList: true, characterData: true, subtree: true }); }");
        await Answer(page, "a b");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => changes"));

        await page.Keyboard.TypeAsync("z");
        await Answer(page, "");
        Assert.Equal("Nothing for qz", await Said(page));

        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.PressAsync("Backspace");
        await Answer(page, "a b c");
        Assert.Equal("", await Said(page));
    }

    [Fact]
    public async Task Escape_and_the_backdrop_close_it_and_the_apps_query_empties()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        await page.Keyboard.TypeAsync("q");
        await Log(page);
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => !document.querySelector('dialog').open && app.log.length");
        Assert.Equal("query:", await Log(page));

        await Js.Run(page, "() => sednaUi.palette.open()");
        await page.Mouse.ClickAsync(3, 3);
        await page.WaitForFunctionAsync("() => !document.querySelector('dialog').open");
    }

    [Fact]
    public async Task A_press_that_ends_a_composed_word_picks_nothing()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        await Js.Run(page, "() => document.querySelector('input').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', isComposing: true, bubbles: true, cancelable: true }))");
        await Js.Frames(page, 5);
        Assert.Equal("", await Log(page));
        Assert.True(await IsOpen(page));
    }

    [Fact]
    public async Task Registered_commands_leave_the_apps_rows_alone()
    {
        if (NoBrowser) return;
        var page = await Palettes();
        await Js.Run(page, "() => sednaUi.palette.register([{ label: 'Alpha', run: () => {} }])");
        await page.Keyboard.TypeAsync("q");
        await Js.Frames(page);
        Assert.Equal("a a focus", await State(page));
    }

    [Fact]
    public async Task A_palette_in_the_page_that_is_not_the_shortcuts_works_the_same()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="palette" data-palette-source="server">
                <input class="palette-input" type="text" aria-label="Find">
                <div class="palette-list" aria-label="Results"></div>
            </div>
            """);
        await Js.Run(page, App);
        await Answer(page, "a b");
        await page.Locator("input").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Js.Frames(page, 5);

        Assert.Equal("click:b", await Log(page));
        Assert.Equal("b b focus", await State(page));
    }

    [Fact]
    public async Task The_header_searchs_panel_opens_once_there_is_something_in_it()
    {
        if (NoBrowser) return;
        var page = await Searches();
        await Js.Run(page, "() => sednaUi.search.register([{ title: 'quite another index' }])");
        var panel = page.Locator(".search-panel");

        await page.Keyboard.TypeAsync("q");
        await Js.Frames(page);
        Assert.True(await panel.IsHiddenAsync());

        await Answer(page, "a b c");
        Assert.True(await panel.IsVisibleAsync());
        Assert.Equal("a a focus", await State(page));
        Assert.Equal("true", await page.Locator("input").GetAttributeAsync("aria-expanded"));
        Assert.Equal("3 for q", await Said(page));

        // The index the app registered leaves the app's rows alone.
        await page.Keyboard.TypeAsync("u");
        Assert.Equal("a a focus", await State(page));

        // Under the box it belongs to.
        var gap = await page.EvaluateAsync<double>("() => document.querySelector('.search-panel').getBoundingClientRect().top - document.querySelector('.search').getBoundingClientRect().bottom");
        Assert.InRange(gap, 5, 7);

        await page.Keyboard.PressAsync("ArrowDown");
        await Answer(page, "n a b c");
        Assert.Equal("b b focus", await State(page));
        await Log(page);

        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => app.log.length > 1");
        Assert.Equal("click:b query:", await Log(page));
        Assert.True(await panel.IsHiddenAsync());
    }

    [Fact]
    public async Task A_late_answer_does_not_open_a_panel_the_reader_closed()
    {
        if (NoBrowser) return;
        var page = await Searches();
        await page.Keyboard.TypeAsync("q");
        await Answer(page, "a b");
        await page.Keyboard.PressAsync("Escape");
        await Answer(page, "a b c");

        Assert.True(await page.Locator(".search-panel").IsHiddenAsync());
        Assert.Equal("2 for q", await Said(page));
        // Its keys are the page's again.
        await page.Keyboard.PressAsync("Enter");
        await Js.Frames(page, 5);
        Assert.DoesNotContain("click", await Log(page), StringComparison.Ordinal);

        await page.Keyboard.TypeAsync("r");
        await Js.Frames(page);
        Assert.True(await page.Locator(".search-panel").IsVisibleAsync());

        // What the app says in place of rows stands beside the list, and opens the panel as rows do.
        await page.Keyboard.PressAsync("Escape");
        await Answer(page, "");
        await page.Keyboard.TypeAsync("s");
        await Answer(page, "a");
        Assert.True(await page.Locator(".search-panel").IsVisibleAsync());
        await Answer(page, "");
        Assert.True(await page.Locator(".search-panel").IsHiddenAsync());
        await Js.Run(page, "() => document.querySelector('.search-panel').insertAdjacentHTML('beforeend', '<div class=\"search-status\">None</div>')");
        await Js.Frames(page);
        Assert.True(await page.Locator(".search-panel").IsVisibleAsync());
    }

    [Fact]
    public async Task The_pointer_moving_over_a_result_moves_the_selection()
    {
        if (NoBrowser) return;
        var page = await Searches();
        await page.Keyboard.TypeAsync("q");
        await Answer(page, "a b c");
        await page.Locator("#c").HoverAsync();
        Assert.Equal("c c focus", await State(page));
        Assert.True(await Painted(page, "c"));
        Assert.False(await Painted(page, "a"));

        await page.Keyboard.PressAsync("ArrowUp");
        Assert.True(await Painted(page, "b"));
    }

    private static async Task<bool> Painted(IPage page, string row) =>
        await ColourReader.Alpha(page, await page.EvaluateAsync<string>("id => getComputedStyle(document.getElementById(id)).backgroundColor", row)) > 0;

    [Theory]
    [InlineData("palette")]
    [InlineData("search")]
    public async Task What_the_script_finds_itself_is_said_too(string surface)
    {
        if (NoBrowser) return;
        var body = surface == "palette"
            ? $"""
              <dialog class="palette" data-palette aria-label="Commands">
                  <input type="text" aria-label="Find"><ul class="palette-list" aria-label="Commands"></ul>
                  <p role="status" data-palette-live {Live}></p>
                  <template data-palette-item><li role="option"><span data-label></span></li></template>
              </dialog>
              """
            : $"""
              <search class="search"><input type="search" data-search aria-label="Search"></search>
              <p role="status" data-search-live {Live}></p>
              <div class="search-panel" data-search-panel hidden><div data-search-list aria-label="Results"></div>
                  <template data-search-item><a class="search-item"><span data-title></span></a></template></div>
              """;
        var (page, _) = await OpenStyled(body);
        await Js.Run(page, """
            () => {
                sednaUi.palette.register([{ label: 'alpha', run() {} }, { label: 'alpine', run() {} }]);
                sednaUi.search.register([{ title: 'alpha' }, { title: 'alpine' }]);
                if (document.querySelector('dialog')) sednaUi.palette.open(); else document.querySelector('input').focus();
            }
            """);

        Assert.Equal("", await Said(page));
        await page.Keyboard.TypeAsync("alp");
        Assert.Equal("2 for alp", await Said(page));
        await page.Keyboard.TypeAsync("zz");
        Assert.Equal("Nothing for alpzz", await Said(page));
    }

    [Fact]
    public async Task A_badge_keeps_its_place_beside_a_long_second_line_on_a_phone()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="palette" style="width: 18rem">
                <div class="palette-list">
                    <div class="palette-item"><i class="ri-inbox-line"></i>
                        <span class="palette-item-text"><span class="palette-item-title">Carrier rejected the delivery address given by the customer</span>
                        <span class="palette-item-meta">ORD4182REPLACEMENTWITHAVERYLONGREFERENCENUMBERWITHOUTABREAK</span></span>
                        <span class="badge">On hold</span></div>
                    <div class="palette-item"><i class="ri-inbox-line"></i>
                        <span class="palette-item-text"><span class="palette-item-title">Short</span></span>
                        <span class="badge">On hold</span></div>
                </div>
            </div>
            """);
        var ends = await page.EvaluateAsync<double[]>("""
            () => {
                const row = document.querySelectorAll('.palette-item'), list = document.querySelector('.palette-list');
                const b = [...document.querySelectorAll('.badge')].map(x => x.getBoundingClientRect());
                return [b[0].right - b[1].right, b[0].width - b[1].width, list.scrollWidth - list.clientWidth,
                    b[0].left - document.querySelector('.palette-item-meta').getBoundingClientRect().right];
            }
            """);
        Assert.Equal(0, ends[0], 0.1);
        Assert.Equal(0, ends[1], 0.1);
        Assert.Equal(0, ends[2]);
        Assert.True(ends[3] >= 0, $"the second line reaches {-ends[3]}px into the badge");
    }
}
