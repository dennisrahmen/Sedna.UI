using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A rule that makes something scroll sideways says what it does on the other axis.
/// </summary>
/// <remarks>
/// <c>overflow-x: auto</c> on its own computes <c>overflow-y</c> to <c>auto</c> as well, so a
/// strip one row high is a vertical scroller too, and any pixel that overhangs it — a tab pulled
/// over its line, a bar drawn a border past its cell — is a pixel a trackpad scrolls its contents
/// by. A strip says <c>overflow-y: hidden</c>; a scroller meant to go both ways says
/// <c>overflow-y: auto</c>, so that is a decision and not a default. The catalogue's
/// <c>StripScrollScanTests</c> measures every page for one that scrolls anyway.
/// </remarks>
public class OverflowAxisTests
{
    /// <summary>
    /// Selectors not yet stating it. Each is a defect to fix, not a decision: remove the line
    /// when its rule states <c>overflow-y</c>.
    /// </summary>
    private static readonly HashSet<string> NotYetStated = [".tr-detail-body"];

    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);

    [Fact]
    public void Every_sideways_scroller_states_its_vertical_overflow()
    {
        var css = Assets.StripComments(File.ReadAllText(Assets.Readable("Sedna.UI.css")));
        var offenders = Rule.Matches(css)
            .Where(m => Regex.IsMatch(m.Groups["body"].Value, @"(^|;)\s*overflow-x\s*:\s*(auto|scroll)\b"))
            .Where(m => !Regex.IsMatch(m.Groups["body"].Value, @"(^|;)\s*overflow(-y)?\s*:"))
            .Select(m => Assets.Squash(m.Groups["selector"].Value))
            .Where(s => !NotYetStated.Contains(s))
            .ToList();

        Assert.True(offenders.Count == 0,
            "Each of these scrolls sideways and leaves overflow-y to compute to auto, so a pixel that " +
            "overhangs it scrolls it up and down. State overflow-y: hidden for a strip, auto for a " +
            $"scroller meant to go both ways:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void The_exceptions_are_still_exceptions()
    {
        var css = Assets.StripComments(File.ReadAllText(Assets.Readable("Sedna.UI.css")));
        foreach (var selector in NotYetStated)
        {
            var body = Rule.Matches(css).FirstOrDefault(m => Assets.Squash(m.Groups["selector"].Value) == selector)?.Groups["body"].Value;
            Assert.True(body is not null, $"{selector} no longer has a rule of its own; remove it from NotYetStated.");
            Assert.False(Regex.IsMatch(body!, @"(^|;)\s*overflow(-y)?\s*:"), $"{selector} states overflow-y now; remove it from NotYetStated.");
        }
    }
}
