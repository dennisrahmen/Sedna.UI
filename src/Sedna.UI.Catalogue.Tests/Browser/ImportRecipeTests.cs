using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>The import recipe from the file to the result, through a real circuit: matching columns, what is asked for, what is left out.</summary>
[Collection(CatalogueAppCollection.Name)]
public class ImportRecipeTests(CatalogueAppFixture app)
{
    private async Task<(IBrowserContext, IPage)> Open()
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await app.GotoInteractiveAsync(page, "/page-recipes");
        return (context, page);
    }

    private static ILocator Card(IPage page) => page.Locator("section[aria-labelledby='import-title']");
    private static Task Press(IPage page, string name) => Card(page).GetByRole(AriaRole.Button, new() { Name = name }).ClickAsync();
    private static Task Says(IPage page, string text) => Assertions.Expect(Card(page)).ToContainTextAsync(text);
    private static Task Choose(IPage page, string name, string text) => Card(page).Locator("input[type=file]")
        .SetInputFilesAsync(new FilePayload { Name = name, MimeType = "text/csv", Buffer = System.Text.Encoding.UTF8.GetBytes(text) });

    [BrowserFact]
    public async Task The_sample_goes_through_to_the_result()
    {
        var (context, page) = await Open();
        await Press(page, "Try it with a sample file");
        await Says(page, "Rows in customers.csv: 5.");
        await Assertions.Expect(page.Locator("#import-title")).ToBeFocusedAsync();
        await Assertions.Expect(Card(page).GetByLabel("Mail goes into")).ToHaveValueAsync("E-mail");

        await Press(page, "Check the rows");
        await Says(page, "3 ready");
        await Says(page, "The e-mail address is missing.");
        await Says(page, "tomas.ferreira is not an e-mail address.");
        await Press(page, "Back");
        await Press(page, "Check the rows");
        await Press(page, "Import ready rows");
        await Says(page, "Customers added: 3.");
        await Press(page, "Import another file");
        await Says(page, "Which file?");
        await context.CloseAsync();
    }

    [BrowserFact]
    public async Task A_file_is_asked_about_until_its_columns_are_clear()
    {
        var (context, page) = await Open();
        await Choose(page, "empty.csv", "Name,Mail\n");
        await Says(page, "empty.csv has no rows under its column names.");

        await Choose(page, "people.csv", "Who,Mail\nAlex Fischer,alex.fischer@example.com\n,nobody@example.com");
        await Says(page, "Rows in people.csv: 2.");
        await Press(page, "Check the rows");
        await Says(page, "Choose the column that goes into Name.");
        await Card(page).GetByLabel("Who goes into").SelectOptionAsync("E-mail");
        await Press(page, "Check the rows");
        await Says(page, "Two columns go into E-mail.");
        await Card(page).GetByLabel("Who goes into").SelectOptionAsync("Name");
        await Press(page, "Check the rows");
        await Says(page, "1 ready");
        await Says(page, "The name is missing.");
        await context.CloseAsync();
    }
}
