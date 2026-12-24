using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// Every family that reports how something went — a test, a suite, an upload, a monitored
/// dependency, an agent's step — paints the same three outcomes: it went well, it went with
/// something to look at, it went wrong — and names them with the same words.
/// </summary>
/// <remarks>
/// <c>.test-case</c> had pass, fail and skip but no warn, though the warn tone runs through the
/// whole library, and an app found it. A family is found here by its words, not listed: any block
/// whose modifiers or <c>data-state</c> values colour a success word in the go tone and a failure
/// word in the danger tone is an outcome family, and it must colour some state in the warn tone
/// too. A new family that misses it fails without anyone adding it to a list.
/// </remarks>
public class OutcomeFamilyTests
{
    /// <summary>The one list of outcomes <c>data-state</c> takes on these families.</summary>
    private static readonly string[] Outcomes = ["done", "failed", "warn", "running", "waiting", "skipped", "paused"];

    private static readonly string[] Success = ["pass", "passed", "ok", "done", "success", "healthy"];
    private static readonly string[] Failure = ["fail", "failed", "error", "down"];

    private static readonly Regex Rule = new(@"(?<selectors>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);

    // `.block--state`, or `.block[data-state="state"]`, or `.block > li[data-state="state"]`.
    private static readonly Regex Subject = new(
        @"\.(?<block>[a-z][a-z0-9-]*?)(?:--(?<mod>[a-z]+)(?![\w-])|(?<child>\s*>\s*[a-z]+)?\[data-state=""(?<state>[a-z]+)""\])",
        RegexOptions.Compiled);

    private static readonly Regex Tone = new(@"var\(--(?<tone>go|warn|danger)-[a-z-]+\)", RegexOptions.Compiled);

    /// <summary>family → state → the outcome tones its rules paint it in.</summary>
    internal static Dictionary<string, Dictionary<string, HashSet<string>>> Families()
    {
        var css = Assets.StripComments(Assets.Css);
        var families = new Dictionary<string, Dictionary<string, HashSet<string>>>(StringComparer.Ordinal);
        foreach (Match rule in Rule.Matches(css))
        {
            var tones = Tone.Matches(rule.Groups["body"].Value).Select(t => t.Groups["tone"].Value).ToHashSet(StringComparer.Ordinal);
            foreach (var selector in rule.Groups["selectors"].Value.Split(','))
                foreach (Match s in Subject.Matches(selector))
                {
                    var family = s.Groups["mod"].Success
                        ? s.Groups["block"].Value
                        : s.Groups["block"].Value + Regex.Replace(s.Groups["child"].Value, @"\s+", " ");
                    var state = s.Groups["mod"].Success ? s.Groups["mod"].Value : s.Groups["state"].Value;
                    if (!families.TryGetValue(family, out var states))
                        families[family] = states = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                    if (!states.TryGetValue(state, out var set))
                        states[state] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.UnionWith(tones);
                }
        }
        return families;
    }

    /// <summary>The families that colour a success in go and a failure in danger.</summary>
    internal static Dictionary<string, Dictionary<string, HashSet<string>>> OutcomeFamilies() =>
        Families()
            .Where(f => f.Value.Any(s => Success.Contains(s.Key) && s.Value.Contains("go"))
                     && f.Value.Any(s => Failure.Contains(s.Key) && s.Value.Contains("danger")))
            .ToDictionary(f => f.Key, f => f.Value, StringComparer.Ordinal);

    [Fact]
    public void Every_outcome_family_paints_a_warning_between_success_and_failure()
    {
        var families = OutcomeFamilies();
        var missing = families
            .Where(f => !f.Value.Values.Any(t => t.Contains("warn")))
            .Select(f => $".{f.Key} ({string.Join(", ", f.Value.Keys.Order(StringComparer.Ordinal))})")
            .ToList();
        Assert.True(missing.Count == 0,
            "These families colour a success and a failure but no state in the warn tone: " + string.Join("; ", missing));
    }

    [Theory]
    [InlineData("test-case")]
    [InlineData("test-suite")]
    [InlineData("nav-status-card")]
    [InlineData("file-item")]
    [InlineData("file-batch")]
    [InlineData("agent-steps > li")]
    [InlineData("agent-tool")]
    [InlineData("workflow-step")]
    [InlineData("health-badge")]
    public void The_scan_finds_the_known_outcome_families(string family)
    {
        // The scan's own check: were it to stop matching, the rule above would pass on nothing.
        Assert.Contains(family, OutcomeFamilies().Keys);
    }

    [Theory]
    [InlineData("test-case")]
    [InlineData("test-suite")]
    [InlineData("nav-status-card")]
    [InlineData("file-item")]
    [InlineData("file-batch")]
    public void An_outcome_is_a_data_state_from_one_list(string family)
    {
        // An app writes the outcome it has, and the same word works on every family that shows one.
        var css = Assets.StripComments(Assets.Css);
        var states = Regex.Matches(css, $@"\.{family}\[data-state=""(?<s>[a-z]+)""\]").Select(m => m.Groups["s"].Value).ToHashSet(StringComparer.Ordinal);
        Assert.Superset(new HashSet<string>(["done", "warn", "failed"], StringComparer.Ordinal), states);
        Assert.Empty(states.Except(Outcomes));
        foreach (var state in Outcomes.Append("ok").Append("pass").Append("fail").Append("error").Append("skip"))
            Assert.DoesNotContain($".{family}--{state}", css, StringComparison.Ordinal);
    }
}
