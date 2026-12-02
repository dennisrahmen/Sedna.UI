using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What holds still: an avatar marked still moves in no state, and an indeterminate bar under
/// reduced motion is striped across its track rather than filled, so it does not look finished.
/// </summary>
public class StillStateTests : ScriptTestBase
{
    [Fact]
    public async Task An_avatar_marked_still_does_not_swirl_in_any_state()
    {
        if (NoBrowser) return;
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

    [Fact]
    public async Task An_indeterminate_bar_under_reduced_motion_is_striped_and_not_solid()
    {
        if (NoBrowser) return;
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
}
