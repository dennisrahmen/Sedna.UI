using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>A button with <c>data-variant-toggle</c> switches light and dark by itself.</summary>
public class VariantToggleTests : ScriptTestBase
{
    private const string Button = """<button class="topbar-btn" type="button" data-variant-toggle aria-label="Dark theme">x</button>""";

    [BrowserFact]
    public async Task A_press_switches_saves_and_says_so()
    {
        var (page, errors) = await OpenStyled(Button);
        await Js.Run(page, "sednaUi.settings.save('variant', 'dark')");
        await page.WaitForFunctionAsync("document.querySelector('button').getAttribute('aria-pressed') === 'true'");

        await page.ClickAsync("button");
        await page.WaitForFunctionAsync("document.querySelector('button').getAttribute('aria-pressed') === 'false'");
        Assert.Equal("light light", await page.EvaluateAsync<string>("document.documentElement.dataset.variant + ' ' + sednaUi.settings.load().variant"));

        await page.ClickAsync("button");
        await page.WaitForFunctionAsync("document.querySelector('button').getAttribute('aria-pressed') === 'true'");
        Assert.Equal("dark", await page.EvaluateAsync<string>("sednaUi.settings.load().variant"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_button_a_render_adds_says_the_state_the_page_is_in()
    {
        var (page, _) = await OpenStyled("<main></main>");
        await Js.Run(page, "sednaUi.settings.save('variant', 'light')");
        await Js.Run(page, "html => { document.querySelector('main').innerHTML = html; }", Button);
        await page.WaitForFunctionAsync("document.querySelector('button').getAttribute('aria-pressed') === 'false'");
    }
}
