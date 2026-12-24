using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Blazor's own form components with the library's classes on <c>/form-validation</c>: a refused
/// submit marks the fields, ties each message to its field and moves the focus to the summary, and
/// a page with an <c>EditForm</c> on it sets no cookie.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
public class EditFormTests(CatalogueAppFixture app)
{
    [BrowserFact]
    public async Task A_refused_submit_marks_the_fields_and_says_so_and_a_good_one_clears_both()
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, "form-validation");
            Assert.Empty(await context.CookiesAsync());

            await page.FillAsync("#ef-name", "");
            await page.PressAsync("#ef-name", "Enter");
            await Assertions.Expect(page.Locator("form:has(#ef-name) .alert--danger")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#ef-name")).ToHaveAttributeAsync("aria-invalid", "true");
            await Assertions.Expect(page.Locator("#ef-name")).ToHaveAccessibleDescriptionAsync(
                new System.Text.RegularExpressions.Regex("Enter the depot's name"));

            await page.FillAsync("#ef-name", "West depot");
            await page.PressAsync("#ef-name", "Enter");
            await Assertions.Expect(page.Locator("#ef-name")).Not.ToHaveAttributeAsync("aria-invalid", "true");
            await Assertions.Expect(page.Locator("form:has(#ef-name) .alert--danger")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("form:has(#ef-name)")).Not.ToHaveAttributeAsync("data-dirty", "");
        }
        finally { await context.CloseAsync(); }
    }
}
