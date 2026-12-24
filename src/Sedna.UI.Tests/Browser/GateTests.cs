using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// The engine this run asked for starts. It fails with the reason, and the command that installs
/// the browser, on a machine that has none.
/// </summary>
public class GateTests : BrowserTestBase
{
    [BrowserFact]
    public async Task A_browser_is_available() =>
        Assert.Equal(Engine, (await NewContextAsync()).Browser!.BrowserType.Name);
}
