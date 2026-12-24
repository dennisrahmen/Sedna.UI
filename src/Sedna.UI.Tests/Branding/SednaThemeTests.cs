using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Branding;

/// <summary>
/// <see cref="SednaTheme.Sedna"/> is Sedna's main colours, and the stylesheet works its ramps out of
/// the same eight colours; this keeps the two in agreement.
/// </summary>
public class SednaThemeTests
{
    private static readonly Regex Declaration =
        new(@"(?<name>--[a-z0-9-]+)\s*:\s*(?<value>#[0-9a-fA-F]{6})\s*;", RegexOptions.Compiled);

    [Fact]
    public void Sednas_main_colours_are_the_ones_the_stylesheet_declares()
    {
        var css = Assets.StripComments(
            File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", "00-palette.css")));

        var declared = Declaration.Matches(css)
            .ToDictionary(m => m.Groups["name"].Value, m => m.Groups["value"].Value.ToLowerInvariant());

        foreach (var (token, hex) in SednaTheme.Sedna.Colours.Mains())
            Assert.True(declared.TryGetValue(token, out var shipped) && shipped == hex,
                $"{token}: SednaTheme.Sedna has {hex}, 00-palette.css has {declared.GetValueOrDefault(token) ?? "nothing"}.");
    }

    [Fact]
    public void The_palette_the_stylesheet_works_out_is_the_palette_a_theme_calculates()
    {
        // The stylesheet's formulas, evaluated; and the same algorithm in C#. A browser does the
        // first for real, and SednaColourParityTests holds it to the second.
        var shipped = Tokens.Resolved(Tokens.Dark);
        var mismatches = new List<string>();

        foreach (var (family, ramp) in SednaTheme.Sedna.Palette.Ramps())
            foreach (var step in ramp.Steps)
            {
                var name = $"--{family}-{step}";
                if (!shipped.TryGetValue(name, out var worked))
                {
                    mismatches.Add($"{name}: the theme has it, 00-palette.css does not.");
                    continue;
                }

                var a = Channels(worked);
                var b = Channels(ramp[step]);
                if (a.Zip(b).Any(p => Math.Abs(p.First - p.Second) > 1))
                    mismatches.Add($"{name}: the stylesheet works out {worked}, the theme {ramp[step]}.");
            }

        Assert.True(mismatches.Count == 0,
            "SednaTheme.Sedna has drifted from css-parts/00-palette.css:\n  " + string.Join("\n  ", mismatches));
    }

    private static int[] Channels(string hex) =>
        [Convert.ToInt32(hex[1..3], 16), Convert.ToInt32(hex[3..5], 16), Convert.ToInt32(hex[5..7], 16)];

    /// <summary>Every built-in theme — extend this when adding one.</summary>
    public static IEnumerable<object[]> BuiltInThemes()
    {
        yield return [SednaTheme.Sedna];
        yield return [SednaTheme.Forest];
        yield return [SednaTheme.Cobalt];
    }

    [Theory]
    [MemberData(nameof(BuiltInThemes))]
    public void A_theme_palette_covers_every_step_both_variants_reference(SednaTheme theme)
    {
        // This is what "every theme has a light and a dark variant" actually means. Tier 1 is
        // invariant across variant, so a theme supplies ONE palette — but the shipped light and
        // dark blocks reach for different steps of it, and a theme that only chose
        // dark-suitable anchors would leave the light variant pointing at ramp steps it never
        // declared. Nothing would error; light mode would simply render with missing colours.
        //
        // So: collect every palette token the semantic tier references in either variant, and
        // assert the theme declares all of them. Every built-in theme is checked, not just
        // Sedna's own — a theme built from generated ramps (forest, cobalt) is exactly the case
        // that could quietly miss a step the ramp was never asked to work out.
        var referenced = ReferencedPaletteTokens();
        Assert.NotEmpty(referenced);

        var declared = theme.Palette.Ramps()
            .SelectMany(r => r.Ramp.Steps.Select(step => $"--{r.Family}-{step}"))
            .ToHashSet(StringComparer.Ordinal);

        var missing = referenced.Except(declared, StringComparer.Ordinal)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        Assert.True(missing.Count == 0,
            $"\"{theme.Name}\"'s palette is missing steps the shipped semantic tier references:\n  "
            + string.Join("\n  ", missing)
            + "\n\nA theme must supply every step BOTH variants reach for, or one variant "
            + "renders with colours that were never declared.");
    }

    /// <summary>
    /// Every <c>--family-step</c> token referenced from a semantic block — dark, light,
    /// colour-vision and contrast alike.
    /// </summary>
    private static ISet<string> ReferencedPaletteTokens()
    {
        var css = Assets.StripComments(Assets.Css);
        var palette = Assets.DeclaredCustomProperties(File.ReadAllText(
            Path.Combine(Assets.ProjectDir, "css-parts", "00-palette.css")));

        return Regex.Matches(css, @"var\(\s*(--[a-z]+-\d+)\s*\)")
            .Select(m => m.Groups[1].Value)
            .Where(palette.Contains)
            .Where(name => !Regex.IsMatch(name, "^--(lift|sink|vivid)-"))
            .ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void A_theme_requires_its_colours()
    {
        Assert.Throws<ArgumentNullException>(() => new SednaTheme("x", null!));
    }

    [Fact]
    public void A_theme_requires_a_name()
    {
        var colours = SednaColours.Sedna;

        Assert.Throws<ArgumentException>(() => new SednaTheme("", colours));
        Assert.Throws<ArgumentNullException>(() => new SednaTheme(null!, colours));
    }

    [Theory]
    [InlineData("night\"] { color: red } [x=\"")]
    [InlineData("a</style><script>")]
    [InlineData("two words")]
    public void A_theme_name_cannot_break_out_of_its_selector(string name) =>
        Assert.Throws<ArgumentException>(() => new SednaTheme(name, SednaColours.Sedna));
}
