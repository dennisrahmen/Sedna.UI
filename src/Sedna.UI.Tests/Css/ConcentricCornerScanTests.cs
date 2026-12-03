using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The nested corner is one formula, declared once. Every rule that reads <c>--radius-inner</c> is
/// a row of <see cref="NestedCorner"/>, which <c>ConcentricCornerTests</c> measures in both
/// engines; no rule works a nested radius out by hand; and nothing but the token block declares
/// <c>--radius-inner</c>.
/// </summary>
public class ConcentricCornerScanTests
{
    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);
    private static readonly Regex ByHand = new(
        @"border(?:-(?:start|end)-(?:start|end))?-radius\s*:[^;]*(?:calc\(\s*var\(--radius-[a-z]+\)\s*[-+]|max\(\s*var\(--radius-)",
        RegexOptions.Compiled);

    private static IEnumerable<(string Selector, string Body)> Rules() =>
        Rule.Matches(Assets.StripComments(Assets.Css))
            .Select(m => (Assets.Squash(m.Groups["selector"].Value), m.Groups["body"].Value));

    /// <summary>The members of a selector list, split at the commas outside any parentheses.</summary>
    private static IEnumerable<string> SplitSelectors(string list)
    {
        var depth = 0; var start = 0;
        for (var i = 0; i <= list.Length; i++)
        {
            if (i < list.Length && list[i] == '(') depth++;
            else if (i < list.Length && list[i] == ')') depth--;
            else if (i == list.Length || (list[i] == ',' && depth == 0))
            {
                yield return Assets.Squash(list[start..i]);
                start = i + 1;
            }
        }
    }

    [Fact]
    public void Every_rule_that_reads_the_nested_radius_is_a_registered_nested_part()
    {
        var registered = NestedCorner.All.SelectMany(s => s.Selectors).ToHashSet();
        var readers = Rules()
            .Where(r => r.Body.Contains("var(--radius-inner)", StringComparison.Ordinal))
            .SelectMany(r => SplitSelectors(r.Selector))
            .ToList();

        Assert.NotEmpty(readers);
        var unregistered = readers.Where(s => !registered.Contains(s)).Distinct().ToList();
        Assert.True(unregistered.Count == 0,
            "A rule reads --radius-inner and no NestedCorner row names it. Add the fixture, or give the part " +
            "--radius-small if it is not inside a rounded parent:\n  " + string.Join("\n  ", unregistered));

        var unread = registered.Where(s => !readers.Contains(s)).ToList();
        Assert.True(unread.Count == 0,
            "A NestedCorner row names a selector that no rule reads --radius-inner under:\n  " + string.Join("\n  ", unread));
    }

    [Fact]
    public void No_rule_works_a_nested_radius_out_by_hand()
    {
        var offenders = Rules().Where(r => ByHand.IsMatch(r.Body)).Select(r => r.Selector).ToList();
        Assert.True(offenders.Count == 0,
            "A radius is taken from a radius token by arithmetic or a floor. The parent declares --outer-radius and --nest-gap " +
            "and the part reads --radius-inner:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void Only_the_token_block_declares_the_nested_radius()
    {
        var declarers = Rules()
            .Where(r => Regex.IsMatch(r.Body, @"(?<![\w-])--radius-inner\s*:"))
            .Select(r => r.Selector).ToList();
        Assert.Equal(["*"], declarers);
    }

    /// <summary>
    /// The pair is declared on a parent's direct children (<c>.parent &gt; *</c>), where it does not inherit,
    /// or on the element a pseudo-element belongs to. Never on the parent for everything below it.
    /// </summary>
    [Fact]
    public void The_pair_is_declared_together_on_direct_children_or_on_the_element_of_a_pseudo()
    {
        var selfDeclared = new[] { ".form-input[type=\"file\"]", ".form-color", ".card > .card-resize--corner" };
        var offenders = new List<string>();
        foreach (var r in Rules().Where(r => Regex.IsMatch(r.Body, @"--(?:outer-radius|nest-gap)\s*:")))
        {
            if (!Regex.IsMatch(r.Body, @"--outer-radius\s*:") || !Regex.IsMatch(r.Body, @"--nest-gap\s*:"))
                offenders.Add($"{r.Selector} — declares one of the pair without the other");
            foreach (var sel in SplitSelectors(r.Selector).Where(m => !m.EndsWith("> *", StringComparison.Ordinal) && !selfDeclared.Contains(m)))
                offenders.Add($"{sel} — declares the pair on a parent for everything below it");
        }
        Assert.True(offenders.Count == 0, string.Join("\n  ", offenders));
    }

    /// <summary>
    /// A fill or a row inside its parent's padding is concentric with it. A component placed in
    /// content keeps its own radius, and a pill keeps its shape: neither reads the nested radius.
    /// </summary>
    [Fact]
    public void A_standalone_component_or_a_pill_never_reads_the_nested_radius()
    {
        var standalone = new Regex(@"\.(?:card|alert|callout|code-block|badge|chip|btn|count|stat|popover|modal|drawer|editor-toolbar|md-toolbar|toolbar)(?![\w-])");
        // A selector whose subject names no class — `> :first-child` — is a part of whatever its parent holds, so it
        // is a standalone component or a button as far as this scan can tell; only a group's own ends are allowed.
        var anyChild = new[] { ".input-group > :first-child", ".input-group > :last-child" };
        var offenders = Rules()
            .Where(r => r.Body.Contains("var(--radius-inner)", StringComparison.Ordinal))
            .SelectMany(r => SplitSelectors(r.Selector).Select(sel => (sel, r.Body)))
            .Where(x => standalone.IsMatch(LastCompound(x.sel))
                || (!Regex.IsMatch(LastCompound(x.sel), @"[.\[]|^[a-z]") && !anyChild.Contains(x.sel))
                || x.Body.Contains("var(--radius-pill)", StringComparison.Ordinal))
            .Select(x => x.sel).Distinct().ToList();
        Assert.True(offenders.Count == 0,
            "A standalone component, a button, a toolbar's control or a pill-shaped part reads --radius-inner. It keeps its own radius token:\n  " + string.Join("\n  ", offenders));
    }

    private static string LastCompound(string selector)
    {
        var parts = Regex.Split(selector, @"\s*[>+~]\s*|\s+");
        return parts[^1];
    }

    [Fact]
    public void The_colour_swatch_is_rounded_to_the_pair_its_input_declares()
    {
        var input = string.Concat(Rules().Where(r => r.Selector == ".form-color").Select(r => r.Body));
        Assert.Contains("--outer-radius: var(--radius-control)", input, StringComparison.Ordinal);
        Assert.Contains("--nest-gap: calc(var(--space-1) + 1px)", input, StringComparison.Ordinal);
    }
}
