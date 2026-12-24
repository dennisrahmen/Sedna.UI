using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// An action in a live example that removes, hides or switches off the control it was started from leaves the
/// focus on something: on what shows the result, or on the control itself.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
public class InteropFocusTests(CatalogueAppFixture app)
{
    private async Task<(IBrowserContext, IPage)> Open(string path, int width = 1280)
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 900 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.Url(path), new() { WaitUntil = WaitUntilState.Load });
        await page.WaitForSelectorAsync("[data-interactive='true']");
        return (context, page);
    }

    private static ILocator Demo(IPage page, string holds) =>
        page.Locator(".ex-demo", new() { Has = page.Locator(holds) }).First;

    private static ILocator Button(ILocator within, string name) =>
        within.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static async Task Press(ILocator button)
    {
        await button.FocusAsync();
        await button.PressAsync("Enter");
    }

    /// <summary>The save bar goes with Save and with Discard; the focus goes to the heading of the form.</summary>
    [BrowserTheory]
    [InlineData("/form-validation", "#ef-name", "Depot")]
    [InlineData("/form-saving", "#uc-name", "North depot")]
    public async Task Saving_or_discarding_a_form_moves_the_focus_to_its_heading(string path, string field, string heading)
    {
        var (context, page) = await Open(path);
        var demo = Demo(page, field);
        var title = demo.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true });

        foreach (var action in new[] { "Save", "Discard" })
        {
            await demo.Locator(field).FillAsync("East depot " + action);
            await demo.Locator(field).PressAsync(Keys.Tab);
            await Press(Button(demo, action));
            await Assertions.Expect(title).ToBeFocusedAsync();
            await Assertions.Expect(Button(demo, action)).ToBeHiddenAsync();
        }

        await context.CloseAsync();
    }

    [BrowserFact]
    public async Task A_refused_form_links_to_the_field_that_is_wrong()
    {
        var (context, page) = await Open("/form-validation");
        var demo = Demo(page, "#ef-name");
        await demo.Locator("#ef-name").FillAsync("");
        await demo.Locator("#ef-name").PressAsync(Keys.Tab);
        await Press(Button(demo, "Save"));

        await Assertions.Expect(demo.Locator(".alert--danger")).ToBeFocusedAsync();
        await demo.Locator(".alert--danger a").ClickAsync();
        await Assertions.Expect(demo.Locator("#ef-name")).ToBeFocusedAsync();
        Assert.Contains("/form-validation", page.Url, StringComparison.Ordinal);

        await context.CloseAsync();
    }

    /// <summary>
    /// Ticking a row moves no row, the actions on the selection keep the focus, and a phone, where the
    /// heading is not seen, can still select the page.
    /// </summary>
    [BrowserTheory]
    [InlineData(1280)]
    [InlineData(390)]
    public async Task Selecting_rows_moves_nothing_and_acting_on_them_keeps_the_focus(int width)
    {
        var (context, page) = await Open("/table", width);
        var demo = Demo(page, "#delete-selection");
        var table = demo.Locator("table");
        var top = "e => e.getBoundingClientRect().top - e.closest('.ex-demo').getBoundingClientRect().top";
        var before = await table.EvaluateAsync<double>(top);

        await table.Locator("tbody input").Nth(0).CheckAsync();
        await Assertions.Expect(demo.GetByText("1 selected", new() { Exact = true }).First).ToBeVisibleAsync();
        Assert.Equal(before, await table.EvaluateAsync<double>(top), 0.5);

        var wholePage = width < 640 ? demo.Locator(".table-stack-only input") : table.Locator("thead input");
        await wholePage.ClickAsync();
        await Assertions.Expect(demo.GetByText("5 selected", new() { Exact = true }).First).ToBeVisibleAsync();
        Assert.Equal(before, await table.EvaluateAsync<double>(top), 0.5);

        await Press(Button(demo, "Clear"));
        await Assertions.Expect(Button(demo, "Clear")).ToHaveAttributeAsync("aria-disabled", "true");
        await Assertions.Expect(Button(demo, "Clear")).ToBeFocusedAsync();

        await table.Locator("tbody input").Nth(0).CheckAsync();
        await Press(Button(demo, "Delete"));
        await Press(page.Locator("dialog:modal .btn--danger"));
        await Assertions.Expect(demo.GetByText("0 selected", new() { Exact = true }).First).ToBeVisibleAsync();
        await Assertions.Expect(Button(demo, "Delete")).ToBeFocusedAsync();

        await context.CloseAsync();
    }

    /// <summary>Next on the last page switches itself off and stays focused, and does nothing when pressed again.</summary>
    [BrowserFact]
    public async Task A_pager_button_that_switches_itself_off_keeps_the_focus()
    {
        var (context, page) = await Open("/pager");
        var pager = page.Locator(".pagination", new() { HasText = "Page 1 of 61" });
        await Button(pager, "61").ClickAsync();
        pager = page.Locator(".pagination", new() { HasText = " of 61" });
        await Press(Button(pager, "Previous"));
        await Assertions.Expect(pager).ToContainTextAsync("Page 60 of 61");

        var next = Button(pager, "Next");
        await Press(next);
        await Assertions.Expect(next).ToHaveAttributeAsync("aria-disabled", "true");
        await Assertions.Expect(next).ToBeFocusedAsync();
        await next.PressAsync("Enter");
        await Assertions.Expect(pager).ToContainTextAsync("Page 61 of 61");
        await Assertions.Expect(next).ToBeFocusedAsync();

        await context.CloseAsync();
    }

    /// <summary>One button for two states: it changes its words under the focus.</summary>
    [BrowserFact]
    public async Task A_button_that_turns_into_its_opposite_keeps_the_focus()
    {
        var (context, page) = await Open("/editor");
        await Press(page.GetByRole(AriaRole.Button, new() { Name = "Send for review" }));
        var back = page.GetByRole(AriaRole.Button, new() { Name = "Back to editing" });
        await Assertions.Expect(back).ToBeFocusedAsync();
        await back.PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Send for review" })).ToBeFocusedAsync();

        await context.CloseAsync();
    }
}
