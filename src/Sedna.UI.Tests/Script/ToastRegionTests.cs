using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// The toast stack is a live region that is not atomic, so a toast added to it is read alone.
/// </summary>
public class ToastRegionTests : ScriptTestBase
{
    [BrowserFact]
    public async Task The_stack_is_not_atomic_and_adding_a_toast_leaves_the_earlier_ones_as_they_were()
    {
        var page = await Open("<div></div>");
        await Js.Run(page, "() => sednaUi.toast('First', { timeout: 0 })");
        Assert.Equal("false", await page.GetAttributeAsync("[data-sedna-toasts]", "aria-atomic"));
        Assert.Equal("status", await page.GetAttributeAsync("[data-sedna-toasts]", "role"));

        var before = await page.EvaluateAsync<string>("() => document.querySelector('.toast').textContent");
        await Js.Run(page, "() => sednaUi.toast('Second', { timeout: 0 })");
        var after = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('.toast')].map(t => t.textContent)");
        Assert.Equal(2, after.Length);
        Assert.Equal(before, after[0]);
        Assert.Contains("Second", after[1], StringComparison.Ordinal);
    }
}
