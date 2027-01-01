using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// What holds still: an avatar marked still moves in no state, and an indeterminate bar under
/// reduced motion is striped across its track rather than filled, so it does not look finished.
/// </summary>
public class StillStateTests : ScriptTestBase
{
    [BrowserFact]
    public async Task An_avatar_marked_still_does_not_swirl_in_any_state()
    {
        var (page, _) = await OpenStyled("""
            <span class="agent-avatar" id="moving" data-state="working" role="img" aria-label="Working"></span>
            <span class="agent-avatar agent-avatar--still" id="still" data-state="working" role="img" aria-label="Working"></span>
            """);
        var names = await page.EvaluateAsync<string[]>("""
            () => ['moving', 'still'].map(id => getComputedStyle(document.getElementById(id), '::before').animationName)
            """);
        Assert.Contains("agent-avatar-swirl", names[0], StringComparison.Ordinal);
        Assert.Equal("none", names[1]);
    }

    [BrowserFact]
    public async Task An_indeterminate_bar_under_reduced_motion_is_striped_and_not_solid()
    {
        var page = await Open("""
            <div class="progress progress--indeterminate" id="bar" role="progressbar" aria-label="Loading"><div class="progress-bar" id="fill"></div></div>
            """, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        var r = await page.EvaluateAsync<string[]>("""
            () => { const cs = getComputedStyle(document.getElementById('fill')); return [cs.animationName, cs.width, document.getElementById('bar').clientWidth + 'px', cs.maskImage || cs.webkitMaskImage]; }
            """);
        Assert.Equal("none", r[0]);
        Assert.Equal(r[2], r[1]);
        Assert.Contains("repeating-linear-gradient", r[3], StringComparison.Ordinal);
    }

    /// <summary>A drawing shown through <c>&lt;use&gt;</c> is out of reach of a rule on its parts: what is seen is compared instead.</summary>
    [BrowserTheory]
    [InlineData("Sedna.UI.mochi.svg", "<span class='mochi' data-action='celebrate' role='img' aria-label='Ops agent'><svg viewBox='0 0 160 160'><use href='#sedna-mochi'/></svg></span>")]
    [InlineData("Sedna.UI.mochi.svg", "<span class='mochi' data-action='wave' role='img' aria-label='Ops agent'><svg viewBox='0 0 160 160'><use href='#sedna-mochi'/></svg></span>")]
    [InlineData("Sedna.UI.states.svg", "<svg class='state-art state-art--live' aria-hidden='true'><use href='#sedna-state-offline'/></svg>")]
    public async Task A_drawing_shown_through_use_holds_still_under_reduced_motion(string sprite, string drawing)
    {
        var body = await File.ReadAllTextAsync(Path.Combine(Assets.ProjectDir, "StateArt", sprite)) + $"<div id='stage' style='width:200px; padding:20px'>{drawing}</div>";
        async Task<bool> Moves(ReducedMotion motion)
        {
            var page = await Open(body, head: StylesheetTag, reducedMotion: motion);
            await Js.Frames(page, 5);
            var first = await page.Locator("#stage").ScreenshotAsync();
            for (var i = 0; i < 6; i++)
            {
                await Js.Frames(page, 15);
                var next = await page.Locator("#stage").ScreenshotAsync();
                if (!Enumerable.SequenceEqual(first, next)) return true;
            }
            return false;
        }
        Assert.True(await Moves(ReducedMotion.NoPreference), "The drawing does not move at all, so this test says nothing.");
        Assert.False(await Moves(ReducedMotion.Reduce), "The drawing moves for a reader who asked for less motion.");
    }
}
