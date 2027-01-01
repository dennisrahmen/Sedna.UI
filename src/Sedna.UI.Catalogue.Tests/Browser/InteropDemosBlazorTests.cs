using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The demos that call <c>ISednaUi</c> from C#, through a real Blazor circuit: each button reaches the browser
/// and shows what it names, and a modal swapped for its neighbour by the app's own handler leaves exactly one open.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
public class InteropDemosBlazorTests(CatalogueAppFixture app)
{
    private async Task<(IBrowserContext, IPage)> Open(string path)
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.Url(path), new() { WaitUntil = WaitUntilState.Load });
        await page.WaitForSelectorAsync("[data-interactive='true']");
        return (context, page);
    }

    private static async Task Click(IPage page, string name)
    {
        var button = page.GetByRole(AriaRole.Button, new() { Name = name, Exact = false }).First;
        await button.ScrollIntoViewIfNeededAsync();
        await button.ClickAsync();
    }

    private static Task Toast(IPage page, string text) =>
        page.WaitForSelectorAsync($".toast:has-text('{text}')");

    [BrowserFact]
    public async Task The_toast_demos_each_show_their_toast()
    {
        var (context, page) = await Open("/toast");

        foreach (var (button, text) in new[]
        {
            ("Dispatch", "Order dispatched"),
            ("Ship what is in stock", "Partially fulfilled"),
            ("Import orders", "Import failed"),
            ("Reconcile now", "Reconciliation closed 4 stale orders"),
            ("Dispatch four, piled", "ORD-4250"),
            ("Show them in a column", "Every toast stands in its own place again"),
            ("Show an assignment", "Assigned to you"),
        })
        {
            await Click(page, button);
            await Toast(page, text);
        }

        await Click(page, "Save the route plan");
        await Toast(page, "Saving route plan 14");
        await Toast(page, "Saved");
        await Click(page, "Save, and fail");
        await Toast(page, "Not saved");

        await Click(page, "Show a value to check");
        await Toast(page, "Retention set to 400 days");
        await page.Locator(".toast:has-text('Retention set to 400 days') [data-toast-value='review']").ClickAsync();
        await Toast(page, "Opened the retention setting");

        await context.CloseAsync();
    }

    [BrowserFact]
    public async Task A_citation_marks_its_passage_and_scrolls_the_source_to_it()
    {
        var (context, page) = await Open("/agent-chat");
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });

        foreach (var (name, id) in new[] { ("Source 1, damage in transit", "cr-damage"), ("Source 2, when a refund is paid", "cr-paid") })
        {
            // By key: WebKit on macOS does not focus a button that is clicked.
            await page.GetByRole(AriaRole.Button, new() { Name = name }).FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.WaitForFunctionAsync("""
                id => {
                    const mark = document.getElementById(id), source = document.getElementById('cr-source');
                    if (mark.getAttribute('aria-current') !== 'true' || document.querySelectorAll('#cr-source mark[aria-current]').length !== 1) return false;
                    const m = mark.getBoundingClientRect(), s = source.getBoundingClientRect();
                    // In the upper third, or as near it as the end of the source lets it come.
                    const end = source.scrollTop + source.clientHeight >= source.scrollHeight - 1;
                    return source.scrollTop > 0 && m.top >= s.top - 1 && (end ? m.bottom <= s.bottom + 1 : m.top <= s.top + s.height / 3);
                }
                """, id);
            Assert.Equal(name, await page.EvaluateAsync<string>("() => document.activeElement.getAttribute('aria-label')"));
        }

        await context.CloseAsync();
    }

    [BrowserFact]
    public async Task The_modeless_drawers_and_the_assistant_dock_open_from_C_sharp()
    {
        var (context, page) = await Open("/assistant-panels");
        await Click(page, "Open the incident summary");
        await page.WaitForFunctionAsync("() => document.getElementById('art-doc').open");
        // Out of the way: the drawer is drawn over the dock's button in a narrow page.
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => !document.getElementById('art-doc').open");

        await Click(page, "Assistant");
        await page.WaitForFunctionAsync("() => document.getElementById('dock-assistant').open");
        // The call completes when the dialog closes, by whatever route.
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => !document.getElementById('dock-assistant').open");
        await context.CloseAsync();

        (context, page) = await Open("/drawer");
        await Click(page, "Filters beside the list");
        await page.WaitForFunctionAsync("() => document.getElementById('side-filters').open");
        await context.CloseAsync();
    }

    [BrowserTheory]
    [InlineData("/media", "lb-racking", "lb-dock")]
    [InlineData("/chat", "lb-chat-1", "lb-chat-2")]
    public async Task A_lightbox_hands_over_to_its_neighbour_and_back(string route, string first, string second)
    {
        var (context, page) = await Open(route);

        await page.Locator($"[commandfor='{first}']").First.ScrollIntoViewIfNeededAsync();
        await page.Locator($"[commandfor='{first}']").First.ClickAsync();
        await page.WaitForFunctionAsync($"() => document.getElementById('{first}').open");

        await page.Locator($"#{first} .lightbox-next").ClickAsync();
        await page.WaitForFunctionAsync($"() => document.getElementById('{second}').open && !document.getElementById('{first}').open");

        await page.Locator($"#{second} .lightbox-prev").ClickAsync();
        await page.WaitForFunctionAsync($"() => document.getElementById('{first}').open && !document.getElementById('{second}').open");

        await context.CloseAsync();
    }

    /// <summary>A paused page wakes up in a new circuit: that one hears of the settings, and the old watcher goes without an error.</summary>
    [BrowserFact]
    public async Task A_page_that_slept_hears_of_the_settings_again()
    {
        var (context, page) = await Open("/script");
        var errors = new List<string>();
        page.Console += (_, m) => { if (m.Type == "error") errors.Add(m.Text); };
        var variant = page.Locator(".kv:has(.k:text-is('Variant')) .v").First;
        await Js.Run(page, "() => sednaUi.settings.save('variant', 'light')");
        await Assertions.Expect(variant).ToHaveTextAsync("light");

        await Js.Run(page, "async () => { await Blazor.pauseCircuit(); await Blazor.resumeCircuit(); }");
        await Assertions.Expect(page.Locator(".kv:has(.k:text-is('Read from the browser')) .v").First).ToHaveTextAsync("True");
        await Js.Run(page, "() => sednaUi.settings.save('variant', 'dark')");
        await Assertions.Expect(variant).ToHaveTextAsync("dark");
        Assert.DoesNotContain(errors, e => e.Contains("watchSettings", StringComparison.Ordinal));
        await context.CloseAsync();
    }
}
