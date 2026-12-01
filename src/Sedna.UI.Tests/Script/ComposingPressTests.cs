using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The press that confirms or cancels an input-method composition is not a command: Enter does not pick the
/// first result, Escape does not close or clear. Both shapes the press arrives in are sent — a keydown with
/// <c>isComposing</c>, and a WebKit one that reports <c>keyCode</c> 229 with <c>isComposing</c> already false.
/// </summary>
public class ComposingPressTests : ScriptTestBase
{
    private const string Fixture = """
        <div class="menu-anchor">
            <button type="button" data-menu-toggle aria-expanded="true" id="trigger">Move to queue</button>
            <div class="menu" id="panel">
                <input class="form-input menu-filter" id="menu-filter" type="search" data-menu-filter aria-label="Find a queue">
                <button class="menu-item" type="button" id="incoming" onclick="window.chosen = this.id">Incoming</button>
            </div>
        </div>
        <nav class="nav">
            <div class="nav-filter"><input class="nav-filter-input" type="search" aria-label="Filter pages" data-nav-filter id="nav-filter"></div>
            <div class="nav-scroll"><a class="nav-link" href="#queue" id="queue" onclick="window.followed = true"><span>Queue</span></a></div>
        </nav>
        <input class="search-input" type="search" data-search id="search" aria-label="Search">
        """;

    private const string Grid = """
        <table class="table" role="grid" id="g" aria-label="Lines">
          <thead><tr><th>Line</th></tr></thead>
          <tbody><tr><td id="cell">Desk lamp<input class="cell-editor" id="editor" type="text" value="12" aria-label="Quantity"></td></tr></tbody>
        </table>
        """;

    private static string Press(string target, string key, string shape) => $$"""
        () => {
          const el = document.getElementById('{{target}}');
          const e = new KeyboardEvent('keydown', { key: '{{key}}', bubbles: true, cancelable: true, {{(shape == "isComposing" ? "isComposing: true" : "keyCode: 229")}} });
          el.dispatchEvent(e);
          return e.defaultPrevented;
        }
        """;

    [Theory]
    [InlineData("isComposing")]
    [InlineData("keyCode229")]
    public async Task A_composition_press_does_nothing_in_the_menu_filter_the_nav_filter_and_the_search(string shape)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        await page.EvaluateAsync("() => sednaUi.search.register([{ title: 'Queue', href: '/queue' }])");

        // Enter would click the first item; Escape would close the menu.
        Assert.False(await page.EvaluateAsync<bool>(Press("menu-filter", "Enter", shape)));
        Assert.False(await page.EvaluateAsync<bool>(Press("menu-filter", "Escape", shape)));
        Assert.Null(await page.EvaluateAsync<string?>("() => window.chosen ?? null"));
        Assert.Equal("true", await page.GetAttributeAsync("#trigger", "aria-expanded"));

        // Escape would clear the typed filter.
        await page.FillAsync("#nav-filter", "que");
        Assert.False(await page.EvaluateAsync<bool>(Press("nav-filter", "Escape", shape)));
        Assert.Equal("que", await page.InputValueAsync("#nav-filter"));
        Assert.Null(await page.EvaluateAsync<bool?>("() => window.followed ?? null"));

        // Escape would clear the typed query.
        await page.FillAsync("#search", "que");
        Assert.False(await page.EvaluateAsync<bool>(Press("search", "Escape", shape)));
        Assert.Equal("que", await page.InputValueAsync("#search"));
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("isComposing")]
    [InlineData("keyCode229")]
    public async Task A_composition_press_in_a_grid_cell_editor_neither_commits_nor_discards_the_edit(string shape)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Grid);
        await page.Locator("#cell").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("editor", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.FillAsync("#editor", "99");

        Assert.False(await page.EvaluateAsync<bool>(Press("editor", "Escape", shape)));
        Assert.False(await page.EvaluateAsync<bool>(Press("editor", "Enter", shape)));
        Assert.Equal("editor", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Equal("99", await page.InputValueAsync("#editor"));

        // The same keys without a composition end the edit, so the guard is what held it.
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("cell", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Empty(errors);
    }
}
