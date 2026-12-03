using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The current item of a list of steps is marked with <c>aria-current="step"</c> and with nothing else, and every
/// family that styles a current item draws it.
/// </summary>
public class CurrentStepTests : ScriptTestBase
{
    private const string Fixture = """
        <ol class="steps"><li id="s-on" aria-current="step">One</li><li id="s-off">One</li></ol>
        <ul class="agent-plan"><li id="p-on" aria-current="step"><span class="agent-plan-mark"></span><span>One</span></li><li id="p-off"><span class="agent-plan-mark"></span><span>One</span></li></ul>
        <ul class="timeline"><li id="t-on" aria-current="step"><span class="timeline-what">One</span></li><li id="t-off"><span class="timeline-what">One</span></li></ul>
        """;

    [Theory]
    [InlineData("s")]
    [InlineData("p")]
    [InlineData("t")]
    public async Task The_attribute_draws_a_current_item_differently_from_the_rest(string family)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);

        var look = await page.EvaluateAsync<string[]>("""
            f => ['on', 'off'].map(kind => {
              const li = document.getElementById(f + '-' + kind);
              return [li, ...li.querySelectorAll('*')].map(e => {
                const s = getComputedStyle(e), b = getComputedStyle(e, '::before');
                return [s.fontWeight, s.color, s.boxShadow, b.boxShadow, b.backgroundColor].join('|');
              }).join(';');
            })
            """, family);

        Assert.NotEqual(look[0], look[1]);
    }
}
