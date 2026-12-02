using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A link in running text is told from its words by more than colour; a link that is a control
/// names its family and is left as it was.
/// </summary>
public class RunningTextLinkTests : ScriptTestBase
{
    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task A_link_in_running_text_is_underlined_and_a_button_like_link_is_not(string variant)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <p>Read the <a id="plain" href="#a">delivery terms</a> before you book.</p>
            <ul><li>See <a id="inlist" href="#b">the manual</a>.</li></ul>
            <table class="table"><tr><td><a id="incell" href="#c">ORD-4187</a></td></tr></table>
            <a id="btn" class="btn btn--brand btn--solid" href="#d">Open</a>
            <a id="nav" class="nav-link" href="#e">Orders</a>
            <a id="tab" class="tab" href="#f">Open</a>
            <a id="row" class="list-row" href="#g">Row</a>
            <a id="card" class="card" href="#h">Card</a>
            <a id="chip" class="chip" href="#i">Chip</a>
            """);
        await page.EvaluateAsync<object?>("v => document.documentElement.setAttribute('data-variant', v)", variant);

        async Task<string> Line(string id) =>
            await page.EvaluateAsync<string>("id => getComputedStyle(document.getElementById(id)).textDecorationLine", id);

        foreach (var id in new[] { "plain", "inlist", "incell" })
            Assert.Equal("underline", await Line(id));
        foreach (var id in new[] { "btn", "nav", "tab", "row", "card", "chip" })
            Assert.Equal("none", await Line(id));
    }
}
