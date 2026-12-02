using System.Globalization;

namespace Sedna.UI.Catalogue.Theming;

/// <summary>One variant's measurement of a contrast check.</summary>
/// <param name="Foreground">The colour on top, as painted — a translucent one already laid over its ground.</param>
/// <param name="Background">The colour under it, as painted.</param>
/// <param name="Ratio">The WCAG contrast ratio, or null when one of the two is not a colour the builder can read.</param>
internal sealed record PairReading(Rgba? Foreground, Rgba? Background, double? Ratio)
{
    public string RatioText => Ratio is { } r ? r.ToString("0.00", CultureInfo.InvariantCulture) + ":1" : "not measured";
}

/// <summary>One pair of colours the library paints on top of each other, measured in both variants.</summary>
/// <param name="Title">What the reader sees, in their words.</param>
/// <param name="Rule">Why it matters and what it has to reach, in a sentence.</param>
/// <param name="Foreground">The token on top.</param>
/// <param name="Background">The token under it.</param>
/// <param name="Floor">The ratio it has to reach.</param>
/// <param name="Fix">What to change when it falls short.</param>
internal sealed record ContrastCheck(
    string Title, string Rule, string Foreground, string Background, double Floor, string Fix,
    PairReading Dark, PairReading Light)
{
    public bool PassesIn(PairReading reading) => reading.Ratio is not { } r || r >= Floor;

    public bool Passes => PassesIn(Dark) && PassesIn(Light);

    public string FloorText => Floor.ToString("0.0", CultureInfo.InvariantCulture) + ":1";
}

/// <summary>How far the brand's hue is from one semantic family's — <c>docs/BRANDING.md</c> §3.3.</summary>
internal sealed record HueCheck(string Family, string FamilyToken, Rgba Brand, Rgba Other, double? Distance, double Floor, string Fix)
{
    public bool Passes => Distance is not { } d || d >= Floor;

    public string DistanceText => Distance is { } d ? d.ToString("0", CultureInfo.InvariantCulture) + "°" : "no hue";
}

/// <summary>
/// The pairs a theme can break, measured on what the generated <c>brand.css</c> produces.
/// </summary>
/// <remarks>
/// Each one is a pair the library's own tests hold its default theme to — <c>TokenTierTests</c>,
/// <c>SolidToneContrastTests</c>, <c>TintedTextContrastTests</c>, <c>ButtonEdgeContrastTests</c>,
/// <c>StateContrastTests</c>, <c>SurfaceTokenTests</c> — so every check passes until an edit
/// breaks it. The contrast arithmetic is <see cref="Colour.Contrast(Rgba, Rgba)"/>, the one this
/// project has.
/// </remarks>
internal static class ThemeChecks
{
    private static readonly (string Family, string Token)[] Families =
    [
        ("danger", "--danger-solid"), ("go", "--go-solid"), ("warn", "--warn-solid"), ("info and links", "--info-solid"),
    ];

    /// <summary>The hue distance below which a brand reads as a semantic family.</summary>
    public const double HueFloor = 15;

    public static List<ContrastCheck> Contrast(
        IReadOnlyDictionary<string, Rgba> dark, IReadOnlyDictionary<string, Rgba> light) =>
        ColourPairs.All.Select(d => new ContrastCheck(d.Title, d.Rule, d.Foreground, d.Background, d.Floor, d.Fix,
            Read(d, dark), Read(d, light))).ToList();

    public static List<HueCheck> Hue(IReadOnlyDictionary<string, Rgba> dark)
    {
        var checks = new List<HueCheck>();
        if (!dark.TryGetValue("--brand-solid", out var brand)) return checks;
        var brandHue = Colour.Hue(brand);

        foreach (var (family, token) in Families)
        {
            if (!dark.TryGetValue(token, out var other)) continue;
            var otherHue = Colour.Hue(other);
            double? distance = brandHue is { } a && otherHue is { } b ? Colour.HueDistance(a, b) : null;
            checks.Add(new HueCheck(family, token, brand, other, distance, HueFloor,
                $"Choose a brand further from {family}'s hue, or move the {family} family's ramp, as docs/BRANDING.md §3.3 says."));
        }

        return checks;
    }

    private static PairReading Read(Pair d, IReadOnlyDictionary<string, Rgba> colours)
    {
        if (!colours.TryGetValue(d.Under, out var under)) return new PairReading(null, null, null);
        var canvas = under.Over(new Rgba(0, 0, 0));
        if (!colours.TryGetValue(d.Background, out var bgRaw) || !colours.TryGetValue(d.Foreground, out var fgRaw))
            return new PairReading(null, null, null);

        var background = bgRaw.Over(canvas);
        var foreground = fgRaw.Over(background);
        var ratio = Colour.Contrast(foreground, background);

        if (d.AlternativeForeground is { } alternative && colours.TryGetValue(alternative, out var altRaw))
        {
            var other = altRaw.Over(background);
            var otherRatio = Colour.Contrast(other, background);
            if (otherRatio > ratio) (foreground, ratio) = (other, otherRatio);
        }

        return new PairReading(foreground, background, ratio);
    }
}
