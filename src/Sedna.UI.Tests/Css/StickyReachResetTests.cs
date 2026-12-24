using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// A scroller of its own and a panel over the page is the edge for what is in it, so the parts that
/// stick to what scrolls round it do not reach into it: every box the stylesheet makes scroll is in
/// the rule that resets the reach.
/// </summary>
public class StickyReachResetTests
{
    // Not a scroller to reset: the frame's own scroller states the page's reach itself, a native
    // control and a foreign document hold nothing the reach could apply to.
    private static readonly string[] NotReset =
    [
        ".page", ".form-select[multiple]", ".form-select[size]:not([size=\"1\"])", ".graph-frame:fullscreen",
        ".pdf-frame > :is(object, iframe, embed)",
    ];

    private static string ResetList()
    {
        var css = Assets.StripComments(Assets.Css);
        var rule = Regex.Match(css, @":where\(([^{}]*)\)\s*\{\s*--sticky-reach-start:\s*0px;", RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.True(rule.Success, "The rule that resets --sticky-reach-start is not in the stylesheet.");
        return rule.Groups[1].Value;
    }

    // Splits at top-level commas, or at top-level combinators, leaving what is in () and [] alone.
    private static List<string> SplitTop(string text, Func<char, bool> at)
    {
        var parts = new List<string>();
        var depth = 0;
        var from = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
            else if (depth == 0 && at(c)) { parts.Add(text[from..i]); from = i + 1; }
        }
        parts.Add(text[from..]);
        return parts.Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
    }

    // The block axis: a box that scrolls sideways only is not what a part's reach applies to.
    private static IEnumerable<string> ScrollerSelectors()
    {
        var css = Assets.StripComments(Assets.Css);
        foreach (Match m in Regex.Matches(css, @"([^{}@]+)\{([^{}]*)\}", RegexOptions.None, TimeSpan.FromSeconds(10)))
        {
            if (!Regex.IsMatch(m.Groups[2].Value, @"(?<![-\w])overflow(-y|-block)?\s*:\s*(auto|scroll)\b", RegexOptions.None, TimeSpan.FromSeconds(2))) continue;
            foreach (var part in SplitTop(m.Groups[1].Value, c => c == ','))
                yield return Regex.Replace(part, @"\s+", " ");
        }
    }

    // The last compound of a selector, without its pseudo-classes: the box that scrolls.
    private static string Box(string selector)
    {
        var last = SplitTop(selector, c => c is ' ' or '>' or '+' or '~')[^1];
        var bare = new System.Text.StringBuilder();
        var depth = 0;
        foreach (var c in last)
        {
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
            else if (depth == 0) bare.Append(c);
        }
        var text = Regex.Replace(bare.ToString(), @":[a-z-]+", "", RegexOptions.None, TimeSpan.FromSeconds(2));
        var classes = Regex.Matches(text, @"\.[\w-]+", RegexOptions.None, TimeSpan.FromSeconds(2));
        return classes.Count > 0 ? classes[^1].Value : selector;
    }

    [Fact]
    public void Every_box_that_scrolls_is_in_the_rule_that_resets_the_reach()
    {
        var list = ResetList();
        var found = new List<string>();
        foreach (var selector in ScrollerSelectors().Distinct())
        {
            var box = Box(selector);
            if (!Regex.IsMatch(list, Regex.Escape(box) + @"(?![\w-])", RegexOptions.None, TimeSpan.FromSeconds(2)))
                found.Add(selector);
        }
        var missing = Exemptions.Apply(nameof(NotReset), found, NotReset);
        Assert.True(missing.Count == 0,
            "These scroll but are not in the :where(…) rule that resets --sticky-reach-start and -end in 16-frame-page-scroll.css, so what is in them is kept clear of a part that is not over them: "
            + string.Join(", ", missing));
    }

    [Fact]
    public void A_scroller_that_is_not_a_sticky_scope_of_its_own_is_in_the_list_the_test_reads()
    {
        // The test finds the rule by its first declaration; the declaration of the end follows it.
        Assert.Contains("--sticky-reach-end: 0px", Assets.StripComments(Assets.Css), StringComparison.Ordinal);
        Assert.Contains(".sedna-scroll", ResetList(), StringComparison.Ordinal);
    }
}
