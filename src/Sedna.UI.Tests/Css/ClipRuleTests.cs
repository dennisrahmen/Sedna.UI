using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// What a rule that clips must also say. <c>overflow: hidden</c> on a flex or grid item made its automatic minimum size nothing,
/// so the item shrank to the room it had; <c>overflow-x: clip</c> clips the same pixels and leaves the minimum size as it was,
/// so an item that clips inline words and says nothing more grows to the whole text and paints over its neighbours. And a line
/// clamp only hides the lines past it where the box clips them.
/// </summary>
public class ClipRuleTests
{
    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);

    private static IEnumerable<(string Selector, string Body)> Rules() =>
        Rule.Matches(Assets.StripComments(File.ReadAllText(Assets.Readable("Sedna.UI.css"))))
            .Select(m => (Assets.Squash(m.Groups["selector"].Value), m.Groups["body"].Value));

    [Fact]
    public void A_rule_that_clips_the_inline_axis_with_clip_states_the_item_s_minimum_size()
    {
        var offenders = Rules()
            .Where(r => Regex.IsMatch(r.Body, @"(^|;)\s*overflow(-x|-inline)?\s*:\s*clip\b"))
            .Where(r => !Regex.IsMatch(r.Body, @"(^|;)\s*(min-width|min-inline-size)\s*:\s*(?!auto\b)[^;]+(;|$)"))
            .Select(r => r.Selector)
            .Distinct()
            .ToList();

        Assert.True(offenders.Count == 0,
            "Each of these clips the inline axis with `clip`, which does not make a flex or grid item's minimum size nothing the way " +
            $"`hidden` did, so it grows to its text. State its minimum size on the rule: min-width: 0 is the usual value, and a floor such as the room " +
            $"for an ellipsis is as good, since either says the item does not grow to its text:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void A_rule_that_clamps_lines_clips_the_block_axis_too()
    {
        var offenders = Rules()
            .Where(r => Regex.IsMatch(r.Body, @"(^|;)\s*display\s*:\s*-webkit-box\b") && Regex.IsMatch(r.Body, @"(^|;)\s*-webkit-line-clamp\s*:\s*(?!none)"))
            .Where(r => !Regex.IsMatch(r.Body, @"(^|;)\s*overflow(-y|-block)?\s*:\s*(hidden|clip)\b"))
            .Select(r => r.Selector)
            .Distinct()
            .ToList();

        Assert.True(offenders.Count == 0,
            "Each of these clamps its text to lines and leaves the block axis open, so the lines past the clamp are painted over " +
            $"what follows. State overflow: hidden on the rule:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }
}
