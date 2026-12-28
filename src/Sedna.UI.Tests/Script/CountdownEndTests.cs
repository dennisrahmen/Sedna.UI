using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>A countdown that is over says so in the app's words and carries <c>data-ended</c>.</summary>
public class CountdownEndTests : ScriptTestBase
{
    [BrowserFact]
    public async Task The_end_is_said_in_words_and_taken_back_by_a_later_time()
    {
        var (page, _) = await OpenStyled("""
            <p class="countdown"><time class="countdown-time" datetime="2020-01-01T00:00:00Z" data-countdown data-hours="{n} h" data-over="Time is up">1 h</time></p>
            <time id="plain" datetime="2020-01-01T00:00:00Z" data-countdown data-hours="{n} h">1 h</time>
            """, clockPausedAt: new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc));
        await page.WaitForFunctionAsync("document.querySelector('.countdown-time').hasAttribute('data-ended')");
        Assert.Equal("Time is up|0 h", await page.EvaluateAsync<string>("document.querySelector('.countdown-time').textContent + '|' + document.getElementById('plain').textContent"));

        await Js.Run(page, "document.querySelector('.countdown-time').setAttribute('datetime', '2026-11-08T17:30:00Z')");
        await page.WaitForFunctionAsync("!document.querySelector('.countdown-time').hasAttribute('data-ended')");
        Assert.Equal("5 h", await page.EvaluateAsync<string>("document.querySelector('.countdown-time').textContent"));
    }
}
