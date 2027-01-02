using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// The shapes of selector that make a page slow, measured in both engines and written down in
/// <c>css-parts/CLAUDE.md</c>. An engine sorts its rules by the class, attribute or tag of the last part of a
/// selector, and keeps for every <c>:has()</c> what has to be looked at again when anything under it changes:
/// a rule that gives it neither is tried on every element, or restyles a whole table for one row that moves.
/// </summary>
public class SelectorCostTests
{
    /// <summary>Classes found on so many elements that a rule under them is as good as one for every element.</summary>
    private static readonly HashSet<string> Everywhere = new(StringComparer.Ordinal)
    {
        "btn", "badge", "chip", "form-input", "form-select", "list-row", "card-body",
    };

    /// <summary>Selectors that keep a shape on purpose, by how they begin, with the reason.</summary>
    private static readonly Dictionary<string, string> Kept = new(StringComparer.Ordinal)
    {
        [".workflow-fork"] = "a drawing of a few steps, whose wires are worked out from the state of the steps on either side",
        [":where(.workflow-fork"] = "the same drawing",
        [".cal-timeline-row:not(:has(~"] = "the last row of one timeline, which a class would have to name otherwise",
        [".graph-frame:fullscreen"] = "matches while one graph fills the screen",
        [".form-signature:has("] = "one pad with one canvas",
        [".table--fixed:has("] = "a table with a fill column; the rule has to know the header",
        [".timeline:has(.timeline-mark)"] = "the marker sets where every entry stands",
        [".list-row:has(> .list-main > .list-meta:first-child)"] = "the parts of one row",
        [".list-item:has(> .list-row > .list-main > .list-meta:first-child)"] = "the parts of one row",
        ["html:has("] = "the document stops scrolling while an editor fills the screen or a dialog is open",
    };

    private static readonly Regex Function = new(@":(?:is|where|not|has)\((?:[^()]|\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\))*\)", RegexOptions.Compiled);

    private static IEnumerable<string> Selectors()
    {
        foreach (Match m in Regex.Matches(Assets.StripComments(Assets.Css), @"(?<=^|[{};])(?<s>[^{};]+)\{"))
        {
            var prelude = m.Groups["s"].Value.Trim();
            if (prelude.StartsWith('@')) continue;
            foreach (var s in Assets.SplitSelectors(prelude)) yield return Assets.Squash(s);
        }
    }

    /// <summary>The parts of a selector between its combinators.</summary>
    private static List<string> Compounds(string selector)
    {
        var parts = new List<string>();
        var depth = 0;
        var current = new System.Text.StringBuilder();
        foreach (var c in selector)
        {
            if (c is '(' or '[') depth++;
            if (c is ')' or ']') depth--;
            if (depth == 0 && (c is ' ' or '>' or '+' or '~'))
            {
                if (current.Length > 0) parts.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        if (current.Length > 0) parts.Add(current.ToString());
        return parts;
    }

    private static bool IsKept(string selector) => Kept.Keys.Any(k => selector.StartsWith(k, StringComparison.Ordinal));

    private static void Report(IEnumerable<string> offenders, string why)
    {
        var list = offenders.Distinct(StringComparer.Ordinal).ToList();
        Assert.True(list.Count == 0, $"{why}\n  " + string.Join("\n  ", list));
    }

    [Fact]
    public void No_has_names_the_state_of_a_picked_row()
    {
        // One is enough: the browser then looks again at every ancestor of a row picked anywhere, and the page
        // is restyled, 20 to 30 ms on a large one. What the state changes is said on the row itself.
        var offenders = Regex.Matches(Assets.StripComments(Assets.Css), @":has\((?:[^()]|\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\))*\)")
            .Select(m => m.Value).Where(v => v.Contains("aria-selected", StringComparison.Ordinal));
        Report(offenders, "A :has() names aria-selected, which restyles the page for every row picked in it:");
    }

    [Fact]
    public void A_has_that_is_not_the_target_names_its_target_by_a_class_of_its_own()
    {
        var all = Selectors().ToList();
        Assert.Contains(all, s => s.Contains(":has(", StringComparison.Ordinal));
        Report(all.Where(s =>
            {
                var parts = Compounds(s);
                if (!parts.SkipLast(1).Any(p => p.Contains(":has(", StringComparison.Ordinal))) return false;
                var target = Function.Replace(parts[^1], "");
                return !target.Contains('[', StringComparison.Ordinal)
                       && !Regex.Matches(target, @"\.([\w-]+)").Any(c => !Everywhere.Contains(c.Groups[1].Value));
            }).Where(s => !IsKept(s)),
            "The answer of a :has() is handed down to a tag, to * or to a class that is everywhere, so every such element is "
            + "looked at again when anything in the container changes. Set a custom property on the element with the :has() and "
            + "read it in the target's own rule:");
    }

    [Fact]
    public void Nothing_stands_below_a_not_has()
    {
        // WebKit takes twice as long to move the rows of a table while one such rule is in the sheet, whether it matches or not.
        Report(Selectors().Where(s => Compounds(s).SkipLast(1).Any(p => Regex.IsMatch(p, @":not\(\s*:has\(")))
                .Where(s => !IsKept(s)),
            "Turn it round: the default is the state without the thing, and :has() sets the property that changes it:");
    }

    [Fact]
    public void Empty_is_not_asked_together_with_has()
    {
        Report(Selectors().Where(s => Compounds(s).Any(p => p.Contains(":has(", StringComparison.Ordinal)
                                                          && Regex.IsMatch(p, @":has\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*:empty")))
                .Where(s => !s.Contains(".panel-grid-band", StringComparison.Ordinal)),
            ":empty inside :has() is answered again for every node that is added or removed anywhere in the document in WebKit:");
    }

    [Fact]
    public void Holding_an_element_is_asked_of_the_children()
    {
        // `:has(*)` looks through everything below the element, `:has(> *)` at its children, and both say the same.
        Report(Selectors().Where(s => s.Contains(":has(*)", StringComparison.Ordinal)), "Write :has(> *):");
    }

    [Fact]
    public void A_has_cannot_match_the_root()
    {
        // `:has(> .x)` with nothing before it is asked of <html> too, and there the whole document is under it.
        Report(Selectors().Where(s => Regex.IsMatch(Compounds(s)[0], @"^(?::where\()?:has\(")),
            "Give the element a class, or write :where(:not(:root)):has(…):");
    }

    [Fact]
    public void A_long_list_is_not_the_target()
    {
        Report(Selectors().Where(s =>
            {
                var target = Compounds(s)[^1];
                var m = Regex.Match(target, @"^:(?:is|where)\(");
                if (!m.Success) return false;
                var depth = 0;
                var end = 0;
                for (var i = m.Length - 1; i < target.Length; i++)
                {
                    if (target[i] == '(') depth++;
                    if (target[i] == ')' && --depth == 0) { end = i; break; }
                }
                if (Regex.IsMatch(Function.Replace(target[(end + 1)..], ""), @"[.\[]")) return false;   // sorted by what follows the list
                return Assets.SplitSelectors(target[m.Length..end]).Count() > 11;
            }).Where(s => !s.StartsWith(":is(.card-head-lead", StringComparison.Ordinal)),
            "An engine finds no class to sort such a rule by and tries it on every element. Write the list out, one selector each, "
            + "with :where(.a), :where(.b) where the weight has to stay nothing:");
    }

    [Fact]
    public void Every_kept_selector_is_still_in_the_stylesheet()
    {
        var all = Selectors().ToList();
        var stale = Kept.Keys.Where(k => !all.Any(s => s.StartsWith(k, StringComparison.Ordinal))).ToList();
        Assert.True(stale.Count == 0, "Remove from the list: " + string.Join(", ", stale));
    }
}
