using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// A state is an attribute a screen reader hears — <c>aria-selected</c>, <c>aria-current</c>, <c>aria-pressed</c>,
/// <c>disabled</c>, <c>open</c> — or a <c>data-</c> attribute where ARIA has no word, never a class that says it a second time.
/// </summary>
public class StateIsAnAttributeTests
{
    private static readonly Dictionary<string, string> Kept = new(StringComparer.Ordinal)
    {
        ["collapsed"] = "the reader's choice for the frame, kept on .sidebar and .layout by the app",
        ["chip--invalid"] = "a chip is a span, which takes no aria-invalid; its field carries the attribute",
        ["chart-marker--active"] = "a mark the chart draws in a picture hidden from a screen reader",
    };

    [Fact]
    public void No_class_names_a_state_that_has_an_attribute()
    {
        var states = Assets.ClassSelectors(Assets.StripComments(Assets.Css))
            .Where(c => Regex.IsMatch(c, @"^(?:.+--)?(?:active|sel|selected|current|open|opened|checked|disabled|pressed|focused|invalid|readonly|expanded|collapsed)$"))
            .Where(c => !Kept.ContainsKey(c)).Distinct(StringComparer.Ordinal).ToList();
        Assert.True(states.Count == 0, "Match the attribute instead: " + string.Join(", ", states));
    }

    [Fact]
    public void A_current_item_is_not_one_that_says_false()
    {
        var loose = Regex.Matches(Assets.StripComments(Assets.Css), @"\[aria-current\](?!:not\(\[aria-current=""false""\]\))")
            .Select(m => Assets.StripComments(Assets.Css)[Math.Max(0, m.Index - 60)..(m.Index + 14)].Trim()).ToList();
        Assert.True(loose.Count == 0, "Write [aria-current]:not([aria-current=\"false\"]):\n  " + string.Join("\n  ", loose));
    }
}
