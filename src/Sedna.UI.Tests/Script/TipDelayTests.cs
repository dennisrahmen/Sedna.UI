using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>A hint waits for <c>--tip-delay</c>, read from its trigger, and the keyboard never waits.</summary>
public class TipDelayTests : ScriptTestBase
{
    private const string Visible = "!!document.querySelector('.sedna-tip--visible')";
    private const string Buttons = """
        <div style="padding: 80px"><button type="button" id="slow" data-tip="Keep it out of the next wave." style="--tip-delay: 2s">Hold</button>
        <button type="button" id="quick" data-tip="Ship what is in stock.">Split</button></div>
        """;

    [BrowserFact]
    public async Task A_pointer_waits_as_long_as_the_trigger_says()
    {
        var (page, _) = await OpenStyled(Buttons, clockPausedAt: new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc));
        await page.HoverAsync("#slow");
        // Longer than the delay every other hint has.
        await page.Clock.RunForAsync(1500);
        Assert.False(await page.EvaluateAsync<bool>(Visible));
        await page.Clock.RunForAsync(600);
        Assert.True(await page.EvaluateAsync<bool>(Visible));

        // Away, then onto one that says nothing.
        await page.Mouse.MoveAsync(1, 1);
        await page.Clock.RunForAsync(600);
        Assert.False(await page.EvaluateAsync<bool>(Visible));
        await page.HoverAsync("#quick");
        await page.Clock.RunForAsync(200);
        Assert.True(await page.EvaluateAsync<bool>(Visible));
    }

    [BrowserFact]
    public async Task The_keyboard_does_not_wait()
    {
        var (page, _) = await OpenStyled(Buttons, clockPausedAt: new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc));
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("slow", await FocusedId(page));
        Assert.True(await page.EvaluateAsync<bool>(Visible));
    }
}
