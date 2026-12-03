using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>sednaUi.openTab</c> opens a web address, a relative one or a <c>blob:</c> address, and nothing
/// the one address rule refuses.
/// </summary>
public class OpenTabTests : ScriptTestBase
{
    [Theory]
    [InlineData("https://example.com/report.pdf", true)]
    [InlineData("  http://example.com/a  ", true)]
    [InlineData("/orders/4?x=1", true)]
    [InlineData("orders/4", true)]
    [InlineData("blob:https://sedna-ui.test/4d1f", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData(" JaVaScRiPt:alert(1)", false)]
    [InlineData("java\tscript:alert(1)", false)]
    [InlineData("\u0001javascript:alert(1)", false)]
    [InlineData("data:text/html,<script>alert(1)</script>", false)]
    [InlineData("vbscript:x", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("mailto:alex.fischer@example.com", false)]
    [InlineData("", false)]
    public async Task A_tab_opens_only_for_an_address_the_rule_keeps(string address, bool opens)
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>");

        var result = await page.EvaluateAsync<System.Text.Json.JsonElement>("""
            a => { const asked = []; window.open = (...args) => { asked.push(args[0]); return null; };
                   return { answer: sednaUi.openTab(a), asked }; }
            """, address);

        Assert.Equal(opens, result.GetProperty("answer").GetBoolean());
        Assert.Equal(opens ? 1 : 0, result.GetProperty("asked").GetArrayLength());
    }

    [Fact]
    public async Task Nothing_that_names_no_address_opens_a_tab()
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>");

        var asked = await page.EvaluateAsync<int>("""
            () => { let n = 0; window.open = () => { n++; return null; };
                    for (const v of [null, undefined, [], { toString() { return 'javascript:alert(1)'; } }]) sednaUi.openTab(v);
                    return n; }
            """);

        Assert.Equal(0, asked);
    }
}
