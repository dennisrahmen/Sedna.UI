using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What shows on hover is reachable without one: the strip of actions on a chat message takes the keyboard's
/// focus and shows itself, and where there is no hover (a phone) it and the toast pile are shown all the time.
/// </summary>
public class ChatActionsReachTests : ScriptTestBase
{
    private const string Fixture = """
        <div class="chat" style="padding:48px 24px">
          <button type="button" id="before">Before</button>
          <div class="chat-message" style="margin-top:32px">
            <span class="avatar avatar--sm">AF</span>
            <div class="chat-body"><div class="chat-bubble">Thanks.</div></div>
            <div class="chat-actions" role="toolbar" aria-label="Message actions">
              <button class="btn btn--sm btn--ghost btn--icon" type="button" id="react" aria-label="React"><i class="ri-emotion-line"></i></button>
              <button class="btn btn--sm btn--ghost btn--icon" type="button" id="reply" aria-label="Reply"><i class="ri-reply-line"></i></button>
            </div>
          </div>
        </div>
        """;

    [Fact]
    public async Task Tab_reaches_the_actions_of_a_message_and_the_strip_shows_itself()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        var opacity = "() => getComputedStyle(document.querySelector('.chat-actions')).opacity";
        Assert.Equal("0", await page.EvaluateAsync<string>(opacity));

        await page.FocusAsync("#before");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("react", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.WaitForFunctionAsync("() => getComputedStyle(document.querySelector('.chat-actions')).opacity === '1'");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("reply", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Empty(errors);
    }

    [Fact]
    public void Where_there_is_no_hover_the_actions_and_the_toast_pile_are_shown_all_the_time()
    {
        var css = Assets.StripComments(Assets.Css);
        var none = string.Concat(Assets.MediaBlocks(css)
            .Where(m => m.Condition.Contains("hover: none", StringComparison.Ordinal)).Select(m => m.Body));
        Assert.Matches(@"\.chat-actions\s*\{[^{}]*opacity\s*:\s*1", none);
        Assert.Contains(".toast-stack--pile:is(:hover, :focus-within, :where(*)) > .toast", none, StringComparison.Ordinal);

        // A hidden button has no tab stop, so the strip is only ever transparent.
        var rest = Regex.Match(css, @"\.chat-actions\s*\{(?<body>[^{}]*)\}");
        Assert.True(rest.Success);
        Assert.DoesNotContain("visibility", rest.Groups["body"].Value, StringComparison.Ordinal);
    }
}
