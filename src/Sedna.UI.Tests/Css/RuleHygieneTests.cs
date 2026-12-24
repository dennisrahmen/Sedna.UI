using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>What a rule says once, and what a theme has to say together.</summary>
public class RuleHygieneTests
{
    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);
    private static readonly Regex Declaration = new(@"(?:^|;)\s*(?<name>[a-z-][a-z0-9-]*)\s*:\s*(?<value>[^;]+)", RegexOptions.Compiled);

    [Fact]
    public void No_rule_sets_a_property_twice_to_the_same_value()
    {
        var offenders = Rule.Matches(Assets.StripComments(Assets.Css))
            .SelectMany(r => Declaration.Matches(r.Groups["body"].Value)
                .GroupBy(d => (d.Groups["name"].Value, Assets.Squash(d.Groups["value"].Value)))
                .Where(g => g.Count() > 1)
                .Select(g => $"{Assets.Squash(r.Groups["selector"].Value)} {{ {g.Key.Item1} }}"))
            .ToList();
        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    /// A theme that writes a tone's background and leaves its hover and pressed steps gives the
    /// pointer the default theme's colour on the theme's own text.
    /// </summary>
    [Fact]
    public void A_theme_that_moves_a_tone_background_moves_its_hover_and_pressed_steps()
    {
        var offenders = new List<string>();
        foreach (Match rule in Rule.Matches(Assets.StripComments(Assets.Css)))
        {
            var selector = Assets.Squash(rule.Groups["selector"].Value);
            if (!selector.Contains("[data-cvd", StringComparison.Ordinal) && !selector.Contains("[data-contrast", StringComparison.Ordinal)) continue;
            var names = Declaration.Matches(rule.Groups["body"].Value).Select(d => d.Groups["name"].Value).ToHashSet(StringComparer.Ordinal);
            offenders.AddRange(from tone in new[] { "go", "warn", "danger", "secret" }
                               where names.Contains($"--{tone}-bg")
                               // The dark tokens mix these two tones' steps from the background, so they follow it.
                               where tone is "warn" or "danger" || selector.Contains("\"light\"", StringComparison.Ordinal)
                               from step in new[] { "hover", "active" }
                               where !names.Contains($"--{tone}-bg-{step}")
                               select $"{selector}: --{tone}-bg-{step}");
        }
        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }
}
