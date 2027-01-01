using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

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

    // Far enough inside that a usual corner leaves them none: the small radius until the parent's is larger than
    // that and the gap together. RoundnessTests measures both.
    private static readonly string[] SmallAtLeast = [".code-block-copy", ".file-tile-thumb"];

    private static bool Reads(string body) =>
        body.Contains("var(--radius-inner)", StringComparison.Ordinal) || body.Contains("var(--radius-inside)", StringComparison.Ordinal);

    /// <summary>A selector's specificity is zero when everything in it but combinators and `*` sits inside :where().</summary>
    private static bool HasNoSpecificity(string selector)
    {
        var left = new System.Text.StringBuilder();
        var depth = 0; var inWhere = false;
        for (var i = 0; i < selector.Length; i++)
        {
            if (depth == 0 && selector.AsSpan(i).StartsWith(":where(", StringComparison.Ordinal)) { inWhere = true; depth = 1; i += ":where(".Length - 1; continue; }
            if (depth > 0) { if (selector[i] == '(') depth++; else if (selector[i] == ')') { depth--; if (depth == 0) inWhere = false; } continue; }
            left.Append(selector[i]);
        }
        _ = inWhere;
        return Regex.IsMatch(left.ToString(), @"^[\s>*+~]*$");
    }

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
            .Where(r => Reads(r.Body))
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
        var offenders = Rules().Where(r => ByHand.IsMatch(r.Body)).Select(r => r.Selector).Except(SmallAtLeast).ToList();
        Assert.True(offenders.Count == 0,
            "A radius is taken from a radius token by arithmetic or a floor. The parent declares --outer-radius and --nest-gap " +
            "and the part reads --radius-inner:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void Only_the_token_block_declares_the_nested_radius()
    {
        var declarers = Rules()
            .Where(r => Regex.IsMatch(r.Body, @"(?<![\w-])--radius-(?:inner|inside)\s*:"))
            .Select(r => r.Selector).ToList();
        Assert.Equal(["*"], declarers);
    }

    /// <summary>
    /// A parent names its parts and gives them the pair at no specificity, so a part's own declaration, an app's and
    /// a nested parent's all outrank it, and a wrapper between the parent and the part changes nothing.
    /// </summary>
    [Fact]
    public void A_pair_is_declared_together_for_named_parts_at_no_specificity()
    {
        var offenders = new List<string>();
        foreach (var r in Rules().Where(r => Regex.IsMatch(r.Body, @"--(?:outer-radius|nest-gap|inside-radius|inside-gap)\s*:")))
        {
            var outer = Regex.IsMatch(r.Body, @"--outer-radius\s*:") && Regex.IsMatch(r.Body, @"--nest-gap\s*:");
            var inside = Regex.IsMatch(r.Body, @"--inside-radius\s*:") && Regex.IsMatch(r.Body, @"--inside-gap\s*:");
            if (!outer && !inside) offenders.Add($"{r.Selector} — declares half a pair");
            foreach (var sel in SplitSelectors(r.Selector).Where(m => !HasNoSpecificity(m)))
                offenders.Add($"{sel} — declares a pair with specificity; write it :where(.parent) :where(.part)");
        }
        Assert.True(Rules().Any(r => Regex.IsMatch(r.Body, @"--outer-radius\s*:")), "No rule declares a pair.");
        Assert.True(offenders.Count == 0, string.Join("\n  ", offenders));
    }

    /// <summary>
    /// A parent's pair for its named parts sits in an <c>@scope (.parent)</c>, so where two parents name one element
    /// the nearer scope root wins whatever the source order; and a pair is never declared outside one, bar a part's
    /// own corner (<c>--inside-*</c>).
    /// </summary>
    [Fact]
    public void A_parents_pair_for_its_parts_is_declared_inside_its_scope()
    {
        var css = Assets.StripComments(Assets.Css);
        var stack = new Stack<string>();
        var offenders = new List<string>();
        var scopes = 0;
        var header = new System.Text.StringBuilder();
        for (var i = 0; i < css.Length; i++)
        {
            var c = css[i];
            if (c == '{')
            {
                stack.Push(Assets.Squash(header.ToString()));
                header.Clear();
            }
            else if (c == '}')
            {
                if (stack.Count > 0) stack.Pop();
                header.Clear();
            }
            else if (c == ';')
            {
                header.Clear();
            }
            else
            {
                header.Append(c);
            }

            if (c == '{' && stack.Peek().StartsWith("@scope (", StringComparison.Ordinal)) scopes++;
            if (c == ':' && css.AsSpan(Math.Max(0, i - "--outer-radius".Length), "--outer-radius".Length).SequenceEqual("--outer-radius")
                && !stack.Any(h => h.StartsWith("@scope (", StringComparison.Ordinal)))
                offenders.Add($"--outer-radius declared outside an @scope at {stack.Peek()}");
        }
        Assert.True(scopes > 0, "No parent declares its pair inside an @scope.");
        Assert.True(offenders.Count == 0, string.Join("\n  ", offenders));
    }

    /// <summary>Each parent's scope names exactly the parts the table gives it: no extra, none missing.</summary>
    [Fact]
    public void Each_parent_names_the_parts_the_table_gives_it_and_no_others()
    {
        var css = Assets.StripComments(Assets.Css);
        var found = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(css, @"@scope \((?<parent>[^)]+)\)\s*\{\s*:where\((?<parts>[^{}]*)\)\s*\{\s*--outer-radius"))
            found[m.Groups["parent"].Value.Trim()] = SplitSelectors(m.Groups["parts"].Value).ToArray();
        Assert.Equal(NestedCorner.NamedParts.Keys.OrderBy(k => k, StringComparer.Ordinal), found.Keys.OrderBy(k => k, StringComparer.Ordinal));
        var offenders = new List<string>();
        foreach (var (parent, parts) in found)
        {
            var allowed = NestedCorner.NamedParts[parent];
            foreach (var extra in parts.Except(allowed, StringComparer.Ordinal)) offenders.Add($"@scope ({parent}) names {extra}, which the table does not give it");
            foreach (var gone in allowed.Except(parts, StringComparer.Ordinal)) offenders.Add($"@scope ({parent}) no longer names {gone}");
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
            .Where(r => Reads(r.Body))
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
        var input = string.Concat(Rules().Where(r => r.Selector == ":where(.form-color)").Select(r => r.Body));
        Assert.Contains("--inside-radius: var(--radius-control)", input, StringComparison.Ordinal);
        Assert.Contains("--inside-gap: calc(var(--space-1) + 1px)", input, StringComparison.Ordinal);
    }
}
