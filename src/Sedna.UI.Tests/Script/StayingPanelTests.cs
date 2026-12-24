using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Every value of <c>popover</c> gives the focus back to what opened the panel and closes on Escape: the
/// platform does it for <c>auto</c> and <c>hint</c>, the script for a <c>manual</c> dialog.
/// </summary>
public class StayingPanelTests : ScriptTestBase
{
    private static string Body(string kind) => $"""
        <button class="btn" id="opener" type="button" popovertarget="p">Open the chat</button>
        <button class="btn" id="other" type="button">Another</button>
        <div class="popover" id="p" popover="{kind}" role="dialog" aria-label="Chat">
          <input class="form-input" id="field" aria-label="Message">
          <button class="btn" id="close" type="button" popovertarget="p" popovertargetaction="hide">Close</button>
          <button class="btn" id="more" type="button" popovertarget="inner">More</button>
          <div class="popover" id="inner" popover><button class="btn" id="inside" type="button">Mute</button></div>
        </div>
        """;

    [Theory]
    [InlineData("auto")]
    [InlineData("manual")]
    public async Task Closing_from_inside_gives_the_focus_back_to_the_opener(string kind)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Body(kind));
        foreach (var way in new[] { "Enter on Close", "Escape" })
        {
            await page.FocusAsync("#opener");
            await page.Keyboard.PressAsync("Enter");
            Assert.True(await PopoverIsOpen(page, "p"));
            await page.FocusAsync(way == "Escape" ? "#field" : "#close");
            await page.Keyboard.PressAsync(way == "Escape" ? "Escape" : "Enter");
            await page.WaitForFunctionAsync("() => !p.matches(':popover-open')");
            Assert.Equal("opener", await FocusedId(page));
        }
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Escape_closes_what_is_open_inside_first_and_outside_leaves_the_panel()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Body("manual"));
        await page.ClickAsync("#opener");
        await page.ClickAsync("#more");
        await page.FocusAsync("#inside");
        await page.Keyboard.PressAsync("Escape");
        Assert.False(await PopoverIsOpen(page, "inner"));
        Assert.True(await PopoverIsOpen(page, "p"));

        // It stays while the reader works on the page.
        await page.FocusAsync("#other");
        await page.Keyboard.PressAsync("Escape");
        Assert.True(await PopoverIsOpen(page, "p"));

        // Closed while the reader is elsewhere, it takes no focus.
        await Js.Run(page, "() => p.hidePopover()");
        Assert.Equal("other", await FocusedId(page));
    }
}
