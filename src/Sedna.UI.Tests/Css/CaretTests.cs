using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>The caret of a control that opens something is one shape in one ink, drawn by one rule.</summary>
public class CaretTests
{
    private static readonly List<(string Selector, string Body)> Rules =
        Regex.Matches(Assets.StripComments(Assets.Css), @"(?<=^|[{};])(?<s>[^{};]+)\{(?<b>[^{}]*)\}")
            .Select(m => (Assets.Squash(m.Groups["s"].Value), m.Groups["b"].Value)).ToList();

    private static List<string> Carets() =>
        Assets.SplitSelectors(Rules.Single(r => r.Body.Contains("clip-path: var(--caret-shape)", StringComparison.Ordinal)
                                                && r.Body.Contains("opacity: var(--caret-opacity)", StringComparison.Ordinal)
                                                && r.Selector.Contains(".nav-group > summary::after", StringComparison.Ordinal)).Selector)
            .Select(Assets.Squash).ToList();

    [Fact]
    public void Every_part_that_turns_when_its_control_opens_is_a_caret()
    {
        var carets = Carets();
        // The element a caret belongs to, without the state that turns it.
        static string Bare(string s) => Regex.Replace(s, @"\[open\]|\[aria-expanded[^\]]*\]|:dir\([^)]*\)|:popover-open|details|\s+", "");
        var known = carets.Select(Bare).ToList();
        var others = Rules.Where(r => Regex.IsMatch(r.Body, @"(?<![-\w])rotate:"))
            .SelectMany(r => Assets.SplitSelectors(r.Selector)).Select(Assets.Squash)
            .Where(s => Regex.IsMatch(s, @"summary::(?:before|after)$|trigger[^ ]*::after$"))
            .Where(s => !known.Any(k => Bare(s).EndsWith(k, StringComparison.Ordinal) || Bare(s).Contains(k.Split('>')[^1], StringComparison.Ordinal))).ToList();
        Assert.True(others.Count == 0, "Add to the caret's list in 06-base-elements.css: " + string.Join(", ", others));
    }

    [Fact]
    public void No_caret_draws_a_shape_of_its_own()
    {
        var own = (from caret in Carets()
                   from rule in Rules
                   where Assets.SplitSelectors(rule.Selector).Select(Assets.Squash).Contains(caret)
                         && Regex.IsMatch(rule.Body, @"(?<![-\w])(?:mask|clip-path|border-(?:inline-end|block-end|right|bottom)):(?!\s*var\(--caret-shape\))")
                   select caret).ToList();
        Assert.True(own.Count == 0, "Take the shape from the shared rule: " + string.Join(", ", own));
    }
}
