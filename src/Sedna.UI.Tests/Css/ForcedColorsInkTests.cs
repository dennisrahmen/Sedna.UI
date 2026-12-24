using System.Text;
using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// Every rule that sets the label of a solid fill opts out of forced colours, so the fill and
/// the label stay a pair.
/// </summary>
/// <remarks>
/// Forced colours keeps the system colour a label names and takes the fill for Canvas, so an
/// ink such as <c>HighlightText</c> lands on Canvas and the words are gone. An element that
/// opts out paints its tokens, which the forced block maps to the user's palette in pairs.
/// The rules that read an ink are found here, so a new solid cannot be missed.
/// </remarks>
public class ForcedColorsInkTests
{
    /// <summary>The tokens that hold the ink of a fill: the label's, or the tick, knob or bar drawn in it.</summary>
    private static readonly string[] Inks =
    [
        "--on-solid", "--tone-on-solid", "--info-on-solid", "--go-on-solid", "--warn-on-solid",
        "--danger-on-solid", "--sev-1-fg", "--on-viz", "--on-media", "--cal-solid-ink", "--switch-knob-off",
    ];

    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);
    private static readonly Regex Declaration = new(@"(?<![-\w])(?<name>[a-z-]+)\s*:\s*(?<value>[^;]+)", RegexOptions.Compiled);

    /// <summary>
    /// Elements whose ink is a data colour or a colour the reader's palette has no say in, with
    /// the reason; the forced block does not need to name them.
    /// </summary>
    private static readonly Dictionary<string, string> NotAFill = new(StringComparer.Ordinal)
    {
        // An avatar's initials sit on a series colour. The mode paints the disc as the page and
        // outlines it, so the initials read in the user's text colour.
        [".avatar--viz-3"] = "outlined, not opted out",
        [".avatar--viz-4"] = "outlined, not opted out",
        [".avatar--viz-5"] = "outlined, not opted out",
        [".avatar--viz-6"] = "outlined, not opted out",
        // The ink of the info and severity tones reaches an element through --tone-on-solid, which
        // the rules that read it are named for.
    };

    [Fact]
    public void Every_rule_that_sets_the_ink_of_a_fill_opts_out_of_forced_colours()
    {
        var css = Assets.StripComments(Assets.Css);
        var optedOut = OptedOut(css);
        Assert.NotEmpty(optedOut);

        var readers = Readers(css).ToList();
        Assert.NotEmpty(readers);

        var uncovered = readers.Where(r => !Covered(r.Element, optedOut)).ToList();
        var elements = Exemptions.Apply(nameof(NotAFill), uncovered.Select(r => r.Element), NotAFill.Keys);
        var missing = uncovered
            .Where(r => elements.Contains(r.Element))
            .Select(r => r.Selector)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.True(missing.Count == 0,
            "These rules set the ink of a solid fill, and forced colours would paint the label on Canvas. "
            + "Name each element in a forced-color-adjust: none rule in 71-forced-colors.css:\n  "
            + string.Join("\n  ", missing));
    }

    [Fact]
    public void The_guard_finds_the_rules_it_is_about()
    {
        var found = Readers(Assets.StripComments(Assets.Css)).Select(r => r.Element).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(".btn.btn--solid", found);
        Assert.Contains(".nav-count", found);
        Assert.Contains(".skip-link", found);
    }

    /// <summary>Every selector of an unconditional rule that paints from an ink, as (selector, the element it is on).</summary>
    private static IEnumerable<(string Selector, string Element)> Readers(string css)
    {
        foreach (Match rule in Rule.Matches(Tokens.WithoutMediaBlocks(css)))
        {
            var reads = Declaration.Matches(rule.Groups["body"].Value)
                .Where(d => !d.Groups["name"].Value.StartsWith("--", StringComparison.Ordinal))
                .Any(d => Inks.Any(ink => Regex.IsMatch(d.Groups["value"].Value, @"var\(\s*" + Regex.Escape(ink) + @"\s*[,)]")));
            if (!reads) continue;
            foreach (var selector in Split(rule.Groups["selector"].Value))
                yield return (selector, Element(selector));
        }
    }

    /// <summary>
    /// The selector of the element an ink is read on: a state, a state of the element's own
    /// (<c>:hover</c>, <c>:checked</c>), a pseudo-element and a trailing <c>:is(…)</c> of states
    /// do not name another element, and the rule that opts it out names the element once.
    /// </summary>
    private static string Element(string selector)
    {
        var s = Assets.Squash(selector);
        string before;
        do
        {
            before = s;
            s = Regex.Replace(s, @"::?(?:before|after|hover|focus|focus-visible|active|checked|indeterminate|disabled|focus-within)$", "");
            s = Regex.Replace(s, @":is\((?:[^()]|\([^()]*\))*\)$", "");
        } while (s != before);
        return s;
    }

    /// <summary>
    /// Whether an element a rule paints is opted out: named exactly, named without the
    /// conditions the rule adds to it (<c>.cal-pick</c> for <c>.cal-pick[aria-pressed="true"]</c>),
    /// or, in a rule that reaches it through its ancestors, named as the element alone.
    /// </summary>
    private static bool Covered(string element, HashSet<string> optedOut)
    {
        if (optedOut.Contains(element)) return true;
        var last = Regex.Match(element, @"[^\s>+~]+$").Value;
        return optedOut.Any(o => NamedWithConditions(element, o) || (!Regex.IsMatch(o, @"[\s>+~]") && (last == o || NamedWithConditions(last, o))));
    }

    /// <summary>Whether <paramref name="element"/> is <paramref name="name"/> followed by an attribute, a pseudo-class or another class.</summary>
    private static bool NamedWithConditions(string element, string name) =>
        element.Length > name.Length
        && element.StartsWith(name, StringComparison.Ordinal)
        && "[:.".Contains(element[name.Length], StringComparison.Ordinal);

    /// <summary>The elements the forced block opts out, in the same form <see cref="Element"/> gives.</summary>
    private static HashSet<string> OptedOut(string css)
    {
        var forced = new StringBuilder();
        foreach (Match open in Regex.Matches(css, @"@media[^{]*forced-colors\s*:\s*active[^{]*\{"))
        {
            var depth = 1;
            var i = open.Index + open.Length;
            var start = i;
            for (; i < css.Length && depth > 0; i++)
            {
                if (css[i] == '{') depth++;
                else if (css[i] == '}') depth--;
            }
            forced.Append(css, start, i - 1 - start).Append('\n');
        }

        return Rule.Matches(forced.ToString())
            .Where(m => Regex.IsMatch(m.Groups["body"].Value, @"forced-color-adjust\s*:\s*none"))
            .SelectMany(m => Split(m.Groups["selector"].Value))
            .Select(Element)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IEnumerable<string> Split(string list)
    {
        var depth = 0;
        var current = new StringBuilder();
        foreach (var c in list)
        {
            if (c == '(' || c == '[') depth++;
            if (c == ')' || c == ']') depth--;
            if (c == ',' && depth == 0)
            {
                if (current.ToString().Trim() is { Length: > 0 } s) yield return s;
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        if (current.ToString().Trim() is { Length: > 0 } last) yield return last;
    }
}
