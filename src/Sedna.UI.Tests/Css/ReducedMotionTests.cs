using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// One rule in the last layer switches off every transition and animation under
/// <c>prefers-reduced-motion</c>, so a new one cannot be missed. What is held here is that the rule is there,
/// that nothing comes after it, and that a pseudo-element the rule cannot name has a line of its own.
/// </summary>
public class ReducedMotionTests
{
    private const string Part = "95-reduced-motion.css";
    private const string Sweep =
        ":where(.sedna-busy, [aria-busy=\"true\"], :not(.back-to-top, .page, .nav-scroll, .sedna-scroll, .drawer-body, .palette-list, .form-combo-list, .modal-body, .deck-body)), :where(:not(.content, .bare-layout, .modal, .drawer, .palette, .nav, .sedna-scroll))::before, :where(:not(.content, .bare-layout, .modal, .drawer, .palette, .nav, .sedna-scroll))::after, ::backdrop";

    private static List<(string Selector, string Body)> Off() =>
        [.. Assets.MediaBlocks(Assets.StripComments(Assets.CssPart(Part)))
            .Where(m => m.Condition.Contains("prefers-reduced-motion", StringComparison.Ordinal))
            .SelectMany(m => Assets.TopLevelRules(m.Body))
            .Select(r => (Assets.Squash(r.Selector), Assets.Squash(r.Body)))];

    private static IEnumerable<(string File, string Selector, string Body)> OtherParts() =>
        from path in Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css")
        where Path.GetFileName(path) != Part
        from rule in AllRules(Assets.StripComments(File.ReadAllText(path)))
        select (Path.GetFileName(path), rule.Selector, rule.Body);

    private static IEnumerable<(string Selector, string Body)> AllRules(string css) =>
        Regex.Matches(css, @"(?<s>[^{};]+)\{(?<b>[^{}]*)\}").Select(m => (Assets.Squash(m.Groups["s"].Value), m.Groups["b"].Value));

    private static bool DeclaresMotion(string body) =>
        Regex.IsMatch(body, @"(?<![\w-])(transition|animation)(-[a-z]+)?\s*:(?!\s*none)", RegexOptions.IgnoreCase);

    [Fact]
    public void One_rule_switches_off_every_transition_and_animation()
    {
        var sweep = Off().Single(r => r.Selector == Sweep);
        Assert.Contains("animation: none", sweep.Body, StringComparison.Ordinal);
        Assert.Contains("transition: none", sweep.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void The_rule_is_in_the_last_part()
    {
        // A later layer beats an earlier one whatever the specificity; within the layer the rule has none.
        var last = Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css")
            .Select(Path.GetFileName).Order(StringComparer.Ordinal).Last();
        Assert.Equal(Part, last);

        var sameLayer = OtherParts().Where(r => string.CompareOrdinal(r.File, "90") > 0 && DeclaresMotion(r.Body))
            .Select(r => $"{r.File} → {r.Selector}").ToList();
        Assert.True(sameLayer.Count == 0,
            "Motion declared in the overrides layer beats the rule that switches motion off:\n  " + string.Join("\n  ", sameLayer));
    }

    [Fact]
    public void A_pseudo_element_the_rule_cannot_name_has_a_line_of_its_own()
    {
        var own = Off().SelectMany(r => Assets.SplitSelectors(r.Selector)).Select(Assets.Squash).ToHashSet(StringComparer.Ordinal);
        var missing = OtherParts()
            .Where(r => DeclaresMotion(r.Body))
            .SelectMany(r => Assets.SplitSelectors(r.Selector).Select(Assets.Squash).Select(s => (r.File, Selector: s)))
            .Select(r => (r.File, r.Selector, Pseudo: Regex.Match(r.Selector, @"::[a-z-]+(?:\([^)]*\))?$").Value))
            .Where(r => r.Pseudo.Length > 0 && r.Pseudo is not ("::before" or "::after" or "::backdrop"))
            .Where(r => !own.Any(o => r.Selector == o || o == r.Pseudo))
            .Select(r => $"{r.File} → {r.Selector}").Distinct().ToList();
        Assert.True(missing.Count == 0,
            $"The rule in {Part} reaches elements, ::before, ::after and ::backdrop. Give these a line there:\n  " + string.Join("\n  ", missing));
    }

    [Fact]
    public void No_other_line_only_switches_motion_off()
    {
        var idle = Off()
            .Where(r => r.Selector != Sweep && !Regex.IsMatch(r.Selector, "::(?!before|after|backdrop)"))
            .Where(r => r.Body.Split(';').Select(d => d.Trim()).Where(d => d.Length > 0)
                .All(d => Regex.IsMatch(d, @"^(transition|animation)\s*:\s*none$")))
            .Select(r => r.Selector).ToList();
        Assert.True(idle.Count == 0, "The one rule already covers these:\n  " + string.Join("\n  ", idle));
    }

    [Fact]
    public void Motion_is_switched_off_in_one_part_only()
    {
        var elsewhere = Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css")
            .Where(p => Path.GetFileName(p) != Part)
            .Where(p => Assets.MediaBlocks(Assets.StripComments(File.ReadAllText(p)))
                .Any(m => m.Condition.Contains("prefers-reduced-motion: reduce", StringComparison.Ordinal)
                          && Regex.IsMatch(m.Body, @"(transition|animation)\s*:\s*none")))
            .Select(Path.GetFileName).ToList();
        Assert.True(elsewhere.Count == 0, $"{Part} covers this already: " + string.Join(", ", elsewhere));
    }
}
