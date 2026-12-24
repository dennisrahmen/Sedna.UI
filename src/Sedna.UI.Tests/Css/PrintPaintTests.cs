using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// A part that is nothing but its own paint survives both places a browser takes paint away: forced
/// colours, and paper, where backgrounds are left out unless the sheet says that one is the content.
/// </summary>
public class PrintPaintTests
{
    private static string Part(string file) =>
        Assets.StripComments(File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", file)));

    /// <summary>A control the reader works: its paint says nothing on paper that its value does not.</summary>
    private static readonly string[] OnScreenOnly = [".form-range"];

    [Fact]
    public void What_keeps_its_paint_in_forced_colours_keeps_it_on_paper()
    {
        var raw = File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", "71-forced-colors.css"));
        var own = Regex.Match(raw, @"its own paint and has no label to carry it\. \*/(?<list>[^{]+)\{\s*forced-color-adjust: none");
        Assert.True(own.Success, "71-forced-colors.css no longer lists the parts that are their own paint.");
        var parts = own.Groups["list"].Value.Split(',').Select(p => p.Trim())
            .Concat([".chart-swatch", ".stack-bar-swatch"]).Except(OnScreenOnly);

        var printed = Regex.Matches(Part("72-print.css"), @"(?<list>[^{}]+)\{\s*print-color-adjust: exact")
            .SelectMany(m => m.Groups["list"].Value.Split(',')).Select(p => p.Trim()).ToHashSet(StringComparer.Ordinal);
        var missing = parts.Where(p => !printed.Contains(p)).ToList();
        Assert.True(missing.Count == 0, $"These vanish on paper: {string.Join(", ", missing)}. Add them to the list in 72-print.css.");
    }

    [Theory]
    [InlineData("54-chart.css")]
    [InlineData("54-graph.css")]
    public void A_panel_a_script_places_starts_at_the_physical_left(string file)
    {
        // The script moves it by a translate from the left edge, so in a right-to-left page a logical
        // start would send it out of the frame.
        var css = Part(file);
        foreach (Match rule in Regex.Matches(css, @"(?<selector>\.(?:chart-tip|graph-tip|graph-menu)[^{}]*)\{(?<body>[^{}]*position:\s*absolute[^{}]*)\}"))
            Assert.DoesNotContain("inset-inline-start", rule.Groups["body"].Value, StringComparison.Ordinal);
    }
}
