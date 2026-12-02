using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A save bar's status is rendered while the form is clean — empty, with its buttons out of the tab order — so the
/// sentence that appears with <c>data-dirty</c> arrives in a status region that already exists.
/// </summary>
public class SaveBarStatusTests : ScriptTestBase
{
    private const string Form = """
        <form id="f" method="post" style="padding:24px">
          <button type="button" id="before">Before</button>
          <div class="form-actions form-actions--save-bar" id="bar">
            <p class="form-actions-status" role="status" id="status"><i class="ri-error-warning-line"></i><span>Unsaved changes</span></p>
            <button class="btn" type="reset" id="discard">Discard</button>
            <button class="btn btn--brand btn--solid" type="submit" id="save">Save</button>
          </div>
          <button type="button" id="after">After</button>
        </form>
        """;

    [Fact]
    public async Task While_clean_the_status_is_rendered_and_empty_and_the_buttons_are_not_reachable_and_when_dirty_all_of_it_is_there()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Form);

        // Clean: the status element is in the tree and says nothing; the bar takes no room and no tab stop.
        Assert.NotEqual("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('bar')).display"));
        var status = await page.Locator("#status").AriaSnapshotAsync();
        Assert.Contains("status", status, StringComparison.Ordinal);
        Assert.DoesNotContain("Unsaved", status, StringComparison.Ordinal);
        Assert.DoesNotContain("Unsaved", await page.Locator("#f").AriaSnapshotAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain("Save", await page.Locator("#f").AriaSnapshotAsync(), StringComparison.Ordinal);
        await page.FocusAsync("#before");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("after", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('bar').getBoundingClientRect().height <= 1.5 || getComputedStyle(document.getElementById('bar')).clipPath !== 'none'"));

        // Dirty: the sentence and the buttons.
        await page.EvaluateAsync<bool>("() => { document.getElementById('f').setAttribute('data-dirty', ''); return true; }");
        var tree = await page.Locator("#f").AriaSnapshotAsync();
        Assert.Contains("Unsaved changes", tree, StringComparison.Ordinal);
        Assert.Contains("Save", tree, StringComparison.Ordinal);
        await page.FocusAsync("#before");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("discard", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('bar').getBoundingClientRect().height > 20"));
        Assert.Equal("sticky", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('bar')).position"));
        Assert.Empty(errors);
    }
}
