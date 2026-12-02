using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A toolbar's stop follows the controls that can change it — one hidden, disabled or removed — and only those: a class or a
/// style that changes on an icon inside a control changes no stop, so it is not a reason to look again.
/// </summary>
public class ToolbarStopTests : ScriptTestBase
{
    private const string Bar = """
        <div role="toolbar" aria-label="Actions" id="bar">
          <button type="button" id="a"><i id="icon" class="ri-file-copy-line"></i> Copy</button>
          <button type="button" id="b">Retry</button>
          <button type="button" id="c">Undo</button>
        </div>
        """;

    private static Task<string[]> Stops(Microsoft.Playwright.IPage page) =>
        page.EvaluateAsync<string[]>("() => ['a', 'b', 'c'].map(id => document.getElementById(id).getAttribute('tabindex'))");

    [Fact]
    public async Task One_stop_follows_a_control_that_is_hidden_and_ignores_a_class_on_an_icon_inside_one()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Bar);
        Assert.Equal(["0", "-1", "-1"], await Stops(page));

        // The stop's control is hidden by a class on it: the stop moves on.
        await page.EvaluateAsync<bool>("() => { document.getElementById('a').style.display = 'none'; return true; }");
        await page.WaitForFunctionAsync("() => document.getElementById('b').getAttribute('tabindex') === '0'");
        Assert.Equal(["-1", "0", "-1"], await Stops(page));

        // Marked by hand, so a settle would put it right again; the attribute is not watched.
        await page.EvaluateAsync<bool>("() => { document.getElementById('c').setAttribute('tabindex', '0'); return true; }");
        // A class on an icon, and a style on a word inside a control, are no reason to settle.
        await page.EvaluateAsync<bool>("() => { const i = document.getElementById('icon'); i.className = 'ri-check-line'; i.style.opacity = '0.5'; return true; }");
        await Js.Frames(page);
        Assert.Equal("0", await page.GetAttributeAsync("#c", "tabindex"));

        // A change on a control does settle: both are now stops, and the settle leaves one.
        await page.EvaluateAsync<bool>("() => { document.getElementById('b').className = 'x'; return true; }");
        await page.WaitForFunctionAsync("() => document.getElementById('c').getAttribute('tabindex') === '-1'");
        Assert.Empty(errors);
    }
}
