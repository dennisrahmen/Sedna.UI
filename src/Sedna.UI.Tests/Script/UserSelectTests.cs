using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A double-click on a drag item or a listbox option selects no text: WebKit honours only the
/// prefixed <c>-webkit-user-select</c>.
/// </summary>
public class UserSelectTests : ScriptTestBase
{
    private const string Fixture = """
        <div style="padding:20px; width:360px">
          <ul class="drag-list" data-drag-zone="q" aria-label="Queue">
            <li class="drag-item" data-drag-item="a" tabindex="0">Alpha beta</li>
          </ul>
          <div class="listbox" role="listbox" id="lb" aria-label="Groups" tabindex="0">
            <div role="option" data-value="x">Xray yankee</div>
          </div>
        </div>
        """;

    [Theory]
    [InlineData(".drag-item")]
    [InlineData("#lb [role=option]")]
    public async Task A_double_click_selects_no_text(string target)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        await page.Locator(target).ClickAsync(new() { ClickCount = 2 });
        var selected = await page.EvaluateAsync<string>("() => String(getSelection())");
        Assert.Equal("", selected);
        // The drag script cancels selectstart while an item is pressed, so a drag item's own
        // computed value is what shows the prefix.
        Assert.Equal("none", await page.Locator(target).EvaluateAsync<string>("el => getComputedStyle(el).webkitUserSelect"));
        Assert.Empty(errors);
    }
}
