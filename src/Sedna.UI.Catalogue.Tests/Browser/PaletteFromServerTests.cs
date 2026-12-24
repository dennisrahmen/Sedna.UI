using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The palette whose rows Blazor renders, through a real circuit: a grouped answer that arrives after the
/// keystroke, the reader's row kept through the next one, and the row's own handler run on Enter.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
public class PaletteFromServerTests(CatalogueAppFixture app)
{
    private static Task ActiveIs(IPage page, string id) => page.WaitForFunctionAsync("""
        id => {
            const input = document.querySelector('#find-record input'), row = document.getElementById(id);
            return document.activeElement === input && input.getAttribute('aria-activedescendant') === id
                && row?.getAttribute('aria-selected') === 'true'
                && document.querySelectorAll('#find-record [aria-selected="true"]').length === 1;
        }
        """, id);

    [Fact]
    public async Task An_answer_from_the_server_keeps_the_readers_row_and_enter_runs_its_handler()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/palette");
        await page.GetByRole(AriaRole.Button, new() { Name = "Find a record" }).ClickAsync();
        var dialog = page.Locator("#find-record[open]");
        await dialog.WaitForAsync();

        await page.Keyboard.TypeAsync("wolf");
        await dialog.Locator(".palette-loading").WaitForAsync();
        await ActiveIs(page, "find-ORD-4182");
        await page.WaitForFunctionAsync("() => document.querySelector('#find-record [data-palette-live]').textContent.trim() === 'Records for wolf: 3.'");

        await page.Keyboard.PressAsync("ArrowUp");
        await ActiveIs(page, "find-C-311");

        // The same answer to another query, and then one the reader's row moves up in.
        await page.Keyboard.TypeAsync(" xyz");
        await dialog.GetByText("Nothing matches “wolf xyz”.").WaitForAsync();
        await page.Locator("#find-record input").FillAsync("fischer");
        await ActiveIs(page, "find-ORD-4177");
        await page.Keyboard.PressAsync("End");
        await ActiveIs(page, "find-C-208");

        await page.Keyboard.PressAsync("Enter");
        await dialog.WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await page.GetByText("Opened C-208.").WaitForAsync();

        // The app's query emptied with the input, so the next time starts afresh.
        await page.GetByRole(AriaRole.Button, new() { Name = "Find a record" }).ClickAsync();
        await dialog.GetByText("Type a number, a name or a city.").WaitForAsync();
        Assert.Equal("", await page.Locator("#find-record input").InputValueAsync());
        await page.CloseAsync();
    }

    [Fact]
    public async Task The_open_palette_passes_axe_empty_and_with_grouped_rows()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/palette");
        await page.GetByRole(AriaRole.Button, new() { Name = "Find a record" }).ClickAsync();
        await page.Locator("#find-record[open]").WaitForAsync();
        await Js.Settle(page);
        var problems = await Problems(page);

        await page.Keyboard.TypeAsync("wolf");
        await ActiveIs(page, "find-ORD-4182");
        problems += await Problems(page);
        await page.CloseAsync();

        Assert.Equal("", problems);
    }

    private static async Task<string> Problems(IPage page)
    {
        var result = await page.Locator("#find-record").RunAxe(new AxeRunOptions
        {
            RunOnly = new RunOnlyOptions { Type = "tag", Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"] },
        });
        return string.Concat(result.Violations.Select(v => $"{v.Id}: {string.Join(", ", v.Nodes.Select(n => n.Target))}\n"));
    }
}
