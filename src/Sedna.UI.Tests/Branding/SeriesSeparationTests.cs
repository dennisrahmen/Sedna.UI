using System.Globalization;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The six series colours stay told apart: every pair, in both variants and every built-in
/// theme, for full colour vision and under protanopia and deuteranopia.
/// </summary>
/// <remarks>
/// <para>
/// A series colour has one job, which is being different from the other five. The palette's
/// support ramps share one lightness curve, so two hues at the same step differ by hue alone —
/// and cyan and teal, and violet and indigo, are close hues. At one step each, a graph's
/// <c>data-tone="2"</c> and <c>"4"</c> were one colour at a glance. Every pair is measured, not
/// only neighbours, because a graph or a legend puts any two side by side.
/// </para>
/// <para>
/// Distance is Euclidean in OKLab ×100. 15 is the floor for full colour vision. 7.5 is the
/// floor under the Machado, Oliveira and Fernandes (2009) simulation at severity 1.0 — the model
/// the figure is calibrated against, so replacing the model means re-deriving the floor.
/// </para>
/// <para>
/// 8 is the usual target under simulation, and the light variant cannot reach it: a theme's
/// brand takes <c>--viz-1</c>, and no choice of steps on these ramps keeps Sedna's coral, Forest's
/// green and Cobalt's blue all 15 from every series while also holding coral and orange 8 apart
/// under deuteranopia. The worst pair is that one, at 7.7. A value under 8 is legal only beside a
/// second channel — a legend label, a direct label, a graph record's shape — so a chart that
/// uses the series carries one. Do not lower either floor to fit a new step — move the step.
/// </para>
/// <para>
/// A theme is measured because it replaces <c>--viz-1</c> with its brand. A brand that lands on a
/// series hue is the theme's collision to move, the way <see cref="SednaThemeCollisionTests"/>
/// makes it move a semantic family — Cobalt regenerates <c>indigo</c> for exactly this.
/// </para>
/// </remarks>
public class SeriesSeparationTests
{
    private const double FullColourFloor = 15;
    private const double ColourBlindFloor = 7.5;

    private static readonly string[] Series = ["--viz-1", "--viz-2", "--viz-3", "--viz-4", "--viz-5", "--viz-6"];

    /// <summary>Machado, Oliveira and Fernandes (2009), severity 1.0, on linear sRGB.</summary>
    internal static readonly (string Name, double[,] Matrix)[] Simulations =
    [
        ("protanopia", new[,]
        {
            { 0.152286, 1.052583, -0.204868 },
            { 0.114503, 0.786281, 0.099216 },
            { -0.003882, -0.048116, 1.051998 },
        }),
        ("deuteranopia", new[,]
        {
            { 0.367322, 0.860646, -0.227968 },
            { 0.280085, 0.672501, 0.047413 },
            { -0.011820, 0.042940, 0.968881 },
        }),
    ];

    public static IEnumerable<object[]> ThemesAndVariants() =>
        from row in SednaThemeTests.BuiltInThemes()
        from variant in new[] { Tokens.Dark, Tokens.Light }
        select new[] { row[0], variant };

    [Theory]
    [MemberData(nameof(ThemesAndVariants))]
    public void Every_pair_of_series_colours_is_told_apart(SednaTheme theme, string variant)
    {
        var tokens = Tokens.Resolved(variant, theme);
        var colours = Series.Select(name => Tokens.Rgb(tokens, name)).ToArray();
        var failures = new List<string>();

        for (var i = 0; i < colours.Length; i++)
            for (var j = i + 1; j < colours.Length; j++)
            {
                var full = Distance(colours[i], colours[j], simulation: null);
                if (full < FullColourFloor)
                    failures.Add($"{Series[i]} / {Series[j]}: ΔE {full:0.0}, under {FullColourFloor}");

                foreach (var (name, matrix) in Simulations)
                {
                    var simulated = Distance(colours[i], colours[j], matrix);
                    if (simulated < ColourBlindFloor)
                        failures.Add($"{Series[i]} / {Series[j]}: ΔE {simulated:0.0} under {name}, under {ColourBlindFloor}");
                }
            }

        Assert.True(failures.Count == 0,
            $"\"{theme.Name}\", {variant}: these series colours read as one colour.\n  "
            + string.Join("\n  ", failures)
            + "\nMove one of the pair to another step of its own ramp — a close pair separates "
            + "by lightness — and re-run; see the comment above --viz-1 in 01-tokens.css.");
    }

    /// <summary>
    /// The chart is the figure that puts the most series side by side, so it carries the second
    /// channel the floor above relies on: every one of the six series has a marker of its own,
    /// in the order the series take by default, and the legend has a swatch for each shape.
    /// Its colours are the series' own — no chart palette beside them for a theme to miss.
    /// </summary>
    [Fact]
    public void A_chart_gives_every_series_a_shape_of_its_own_and_no_colour_but_the_series()
    {
        var model = File.ReadAllText(Path.Combine(Assets.ProjectDir, "chart-parts", "10-model.js"));
        var list = System.Text.RegularExpressions.Regex.Match(model, @"const SHAPES = \[(?<list>[^\]]+)\]");
        Assert.True(list.Success, "chart-parts/10-model.js no longer declares SHAPES.");
        var shapes = System.Text.RegularExpressions.Regex.Matches(list.Groups["list"].Value, "'([a-z-]+)'")
            .Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(Series.Length, shapes.Length);
        Assert.Equal(shapes.Length, shapes.Distinct(StringComparer.Ordinal).Count());

        // A series with no tone of its own takes the run 1 to 6, in the shapes' order.
        Assert.Contains("String((index % 6) + 1)", model, StringComparison.Ordinal);
        Assert.Contains("SHAPES[(index + Math.floor(index / SHAPES.length)) % SHAPES.length]", model, StringComparison.Ordinal);

        // The legend names every shape; the first is the swatch's own circle.
        var classes = Assets.ClassSelectors(Assets.StripComments(Assets.Css));
        Assert.Equal("circle", shapes[0]);
        foreach (var shape in shapes.Skip(1))
            Assert.Contains("chart-swatch--" + shape, classes);

        // Marks paint the series class they wear; there is no chart colour token.
        var css = Assets.StripComments(File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", "54-chart.css")));
        Assert.Matches(@"\.chart-mark\s*\{[^}]*fill:\s*var\(--chart-fill, currentColor\)", css);
        Assert.DoesNotMatch(@"--chart-\d", Assets.Css);
        foreach (var token in Series)
            Assert.Contains($"var({token})", css, StringComparison.Ordinal);
    }

    /// <summary>OKLab distance ×100, optionally after simulating a colour-vision deficiency.</summary>
    internal static double Distance(
        (double R, double G, double B) a, (double R, double G, double B) b, double[,]? simulation)
    {
        var (l1, a1, b1) = Oklab(a, simulation);
        var (l2, a2, b2) = Oklab(b, simulation);
        return 100 * Math.Sqrt((l1 - l2) * (l1 - l2) + (a1 - a2) * (a1 - a2) + (b1 - b2) * (b1 - b2));
    }

    /// <summary>OKLab lightness, 0 to 1 — what orders the steps of a ramp for every colour vision.</summary>
    internal static double Lightness((double R, double G, double B) srgb) => Oklab(srgb, simulation: null).L;

    /// <summary>
    /// OKLab through <see cref="Oklch.FromHex"/>, so the conversion has one implementation. A
    /// simulated colour is re-encoded to 8-bit hex on the way, which moves a distance by well
    /// under 1 — immaterial next to the floors.
    /// </summary>
    private static (double L, double A, double B) Oklab((double R, double G, double B) srgb, double[,]? simulation)
    {
        double[] rgb = [srgb.R, srgb.G, srgb.B];

        if (simulation is not null)
        {
            double[] linear = [.. rgb.Select(ToLinear)];
            rgb = [.. Enumerable.Range(0, 3).Select(row => ToSrgb(
                simulation[row, 0] * linear[0] + simulation[row, 1] * linear[1] + simulation[row, 2] * linear[2]))];
        }

        var hex = "#" + string.Concat(rgb.Select(c =>
            ((int)Math.Round(Math.Clamp(c, 0, 1) * 255, MidpointRounding.AwayFromZero))
                .ToString("x2", CultureInfo.InvariantCulture)));

        var (l, c, h) = Oklch.FromHex(hex);
        var radians = h * Math.PI / 180;
        return (l, c * Math.Cos(radians), c * Math.Sin(radians));
    }

    private static double ToLinear(double channel) =>
        channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

    private static double ToSrgb(double linear)
    {
        var c = Math.Clamp(linear, 0, 1);
        return c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;
    }
}
