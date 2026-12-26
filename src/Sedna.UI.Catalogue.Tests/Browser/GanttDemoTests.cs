using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>The Gantt chart in a Blazor app: a bar moved, linked or opened reaches the app's tasks, and what the app renders reaches the bar.</summary>
[Collection(CatalogueAppCollection.Name)]
public class GanttDemoTests(CatalogueAppFixture app)
{
    [BrowserFact]
    public async Task A_plan_edited_in_the_chart_is_the_apps_plan()
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await app.GotoInteractiveAsync(page, "/gantt");
        var demo = page.Locator("[data-gantt-frame]", new() { Has = page.Locator(".gantt[data-gantt-edit]") }).First;
        await demo.ScrollIntoViewIfNeededAsync();
        await Assertions.Expect(demo.Locator(".gantt")).ToHaveAttributeAsync("data-gantt-state", "ready");
        var row = demo.Locator("tr[data-gantt-task='racks']");
        var bar = demo.Locator(".gantt-bar").Nth(1);

        await bar.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Assertions.Expect(row).ToContainTextAsync("7 Mar to 14 Mar");
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        await Assertions.Expect(row).ToContainTextAsync("7 Mar to 15 Mar");
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(demo.Locator(".form-hint")).ToHaveTextAsync("Opened: Set up the racks.");

        // The move of the goods waits for the racks; linking them again takes the link away, and once more puts it back.
        var waits = demo.Locator("tr[data-gantt-task='move']");
        foreach (var after in new[] { "", "racks" })
        {
            await bar.FocusAsync();
            await page.Keyboard.PressAsync("l");
            await page.Keyboard.PressAsync("ArrowDown");
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(waits).ToHaveAttributeAsync("data-gantt-after", after);
        }

        await demo.GetByLabel("Month", new() { Exact = true }).CheckAsync();
        await Assertions.Expect(demo.Locator(".gantt")).ToHaveAttributeAsync("data-gantt-scale", "month");
        await context.CloseAsync();
    }
}
