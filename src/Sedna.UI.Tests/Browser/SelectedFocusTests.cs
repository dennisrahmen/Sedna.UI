using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A selected control that the keyboard reaches looks different from the same control at rest, in
/// every variant: where the selected ring and the focus ring are one colour, only their geometry
/// can say so.
/// </summary>
public class SelectedFocusTests : ScriptTestBase
{
    private const string Fixture = """
        <div style="display:flex;gap:40px;padding:40px;flex-wrap:wrap">
          <button class="workflow-node" type="button" aria-pressed="true" id="workflow">Node</button>
          <button class="swatch" type="button" aria-pressed="true" aria-label="Coral" style="--swatch: var(--coral-500)" id="swatch"></button>
          <button class="chat-reaction" type="button" aria-pressed="true" id="reaction">+1</button>
          <button class="cal-day" type="button" aria-pressed="true" id="day"><span class="cal-day-num">14</span></button>
          <button class="chip chip--brand" type="button" aria-pressed="true" id="chip">Chip</button>
        </div>
        """;

    [Theory]
    [InlineData("workflow", "dark")]
    [InlineData("workflow", "light")]
    [InlineData("swatch", "dark")]
    [InlineData("swatch", "light")]
    [InlineData("reaction", "dark")]
    [InlineData("reaction", "light")]
    [InlineData("day", "dark")]
    [InlineData("day", "light")]
    public async Task A_focused_selected_control_paints_differently_from_a_resting_one(string id, string variant)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);
        await page.EvaluateAsync<object?>("v => document.documentElement.setAttribute('data-variant', v)", variant);

        const string Paint = """
            id => {
              const cs = getComputedStyle(document.getElementById(id));
              return [cs.boxShadow, cs.outline, cs.borderColor, cs.backgroundColor].join(' | ');
            }
            """;
        var resting = await page.EvaluateAsync<string>(Paint, id);

        await page.EvaluateAsync<object?>("id => { document.activeElement?.blur(); }", id);
        await page.Keyboard.PressAsync(Keys.Tab);
        for (var i = 0; i < 6 && await page.EvaluateAsync<string>("() => document.activeElement?.id ?? ''") != id; i++)
            await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal(id, await page.EvaluateAsync<string>("() => document.activeElement?.id ?? ''"));
        var focused = await page.EvaluateAsync<string>(Paint, id);

        Assert.NotEqual(resting, focused);
    }
}
