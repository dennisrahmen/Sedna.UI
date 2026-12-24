using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// Motion that decorates can be held still, and motion that means something says so. Every part
/// with an infinite animation either offers a still state — a <c>--still</c> modifier, or a
/// play-state token the page sets — or is named here with what its motion says: busy, live or
/// reconnecting, which 95-reduced-motion.css still switches off for a reader who asked.
/// And every grip a finger drags is at least a touch target on a coarse pointer.
/// </summary>
public class StillStateScanTests
{
    private static readonly Dictionary<string, string> Signals = new(StringComparer.Ordinal)
    {
        ["18-frame-status-bar.css"] = "reconnecting: the pulse says the connection is being tried",
        ["33-buttons.css"] = "the busy button's ring says work is running",
        ["39-spinner.css"] = "a spinner is the signal that work is running",
        ["40-skeleton.css"] = "the shimmer says content is on its way",
        ["41-progress.css"] = "an indeterminate bar says there is no estimate",
        ["54-graph.css"] = "the flowing link says data is moving; a still link is a different link",
        ["60-tree.css"] = "a lazy branch's spinner says it is loading",
        ["64-palette-spotlight.css"] = "the tour's pulse points at the control to press",
        ["66-agent-activity.css"] = "the shimmer says words are still being decided",
        ["66-calendar.css"] = "the pulse on a live event says it is happening now",
        ["66-chat.css"] = "the typing dots say someone is typing",
        ["66-status-indicator.css"] = "a pulse says the state is live or connecting",
        ["67-agent-chat.css"] = "the caret says the answer is still being written",
        ["69-busy.css"] = "aria-busy's spinner and bar say work is running",
        ["68-workflow.css"] = "a spinner and a pulse say a step is running",
    };

    [Fact]
    public void A_part_with_an_infinite_animation_offers_a_still_state_or_says_what_its_motion_means()
    {
        var offenders = new List<string>();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css").OrderBy(p => p, StringComparer.Ordinal))
        {
            var name = Path.GetFileName(path);
            if (name == "95-reduced-motion.css") continue;
            var css = Assets.StripComments(File.ReadAllText(path));
            if (!Regex.IsMatch(css, @"\binfinite\b")) continue;
            var still = Regex.IsMatch(css, @"--still\b|-play\b|-play\s*:|--state-motion|animation-play-state|--loops");
            if (!still && !Signals.ContainsKey(name)) offenders.Add(name);
        }
        Assert.True(offenders.Count == 0,
            "These parts loop an animation with no way to hold it still and no word on what the motion means. Add a `--still` "
            + "modifier or a play-state token, or name the part in Signals:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void Signals_name_only_parts_that_still_loop()
    {
        foreach (var name in Signals.Keys)
        {
            var path = Path.Combine(Assets.ProjectDir, "css-parts", name);
            Assert.True(File.Exists(path), $"{name} is named in Signals and does not exist.");
            Assert.Matches(@"\binfinite\b", Assets.StripComments(File.ReadAllText(path)));
        }
    }

    [Theory]
    [InlineData(".card-resize")]
    [InlineData(".col-resize")]
    [InlineData(".cal-resize")]
    public void A_grip_a_finger_drags_grows_to_a_touch_target_on_a_coarse_pointer(string grip)
    {
        var css = Assets.StripComments(Assets.Css);
        var found = Assets.MediaBlocks(css)
            .Where(b => b.Condition.Contains("pointer: coarse", StringComparison.Ordinal))
            .SelectMany(b => Assets.TopLevelRules(b.Body))
            .Any(r => r.Selector.Contains(grip, StringComparison.Ordinal) && r.Body.Contains("--touch-target", StringComparison.Ordinal));
        Assert.True(found, $"{grip} has no `@media (pointer: coarse)` rule sizing it from --touch-target.");
    }
}
