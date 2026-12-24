using System.Collections.Immutable;

namespace Sedna.UI;

/// <summary>
/// One family's shades, step 50 (lightest) to 950 (darkest), as <c>#rrggbb</c> literals.
/// </summary>
/// <remarks>
/// <para>
/// A ramp is worked out from one colour by <see cref="FromMain"/>, and its steps are indexed by
/// WCAG relative luminance: step N has the same luminance for every hue, so a step carries the
/// same contrast against a surface whatever the main colour is. That is the stylesheet's own
/// algorithm (<c>css-parts/00-palette.css</c>) written once more in C#, and the two are held equal
/// by a test that drives many main colours through both. <c>docs/BRANDING.md</c> §2 gives the
/// table and what each step is for.
/// </para>
/// <para>
/// The neutral spine is the one ramp not drawn that way: <see cref="Surface"/> keeps Sedna's slate
/// lightness and moves its chroma and hue to the base colour's.
/// </para>
/// </remarks>
public sealed class SednaRamp
{
    private readonly ImmutableSortedDictionary<int, string> _steps;

    /// <summary>The steps this ramp defines, ascending.</summary>
    public IReadOnlyList<int> Steps => _steps.Keys.ToImmutableArray();

    /// <summary>The <c>#rrggbb</c> literal at <paramref name="step"/>.</summary>
    /// <exception cref="KeyNotFoundException">The ramp has no such step.</exception>
    public string this[int step] =>
        _steps.TryGetValue(step, out var hex)
            ? hex
            : throw new KeyNotFoundException(
                $"This ramp has no step {step}. Defined steps: {string.Join(", ", _steps.Keys)}.");

    /// <summary>A ramp from literal steps. Every value is validated and normalised to lowercase.</summary>
    public SednaRamp(IReadOnlyDictionary<int, string> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0)
            throw new ArgumentException("A ramp must define at least one step.", nameof(steps));

        var builder = ImmutableSortedDictionary.CreateBuilder<int, string>();
        foreach (var (step, hex) in steps)
            builder[step] = NormaliseHex(hex);
        _steps = builder.ToImmutable();
    }

    /// <summary>The standard chromatic steps.</summary>
    public static IReadOnlyList<int> StandardSteps { get; } = [50, 100, 200, 300, 400, 500, 600, 700, 800, 900, 950];

    /// <summary>The steps of a <see cref="Surface"/> ramp.</summary>
    public static IReadOnlyList<int> SurfaceSteps { get; } =
        [50, 100, 200, 300, 400, 500, 600, 700, 750, 800, 850, 900, 925, 950];

    /// <summary>
    /// The relative luminance a lightened step is raised to at least: the main colour is used as it
    /// is when it is already lighter.
    /// </summary>
    internal static IReadOnlyDictionary<int, double> LightSteps { get; } = new Dictionary<int, double>
    {
        [50] = 0.93, [100] = 0.86, [200] = 0.70, [300] = 0.56, [400] = 0.46, [500] = 0.26,
    };

    /// <summary>
    /// The relative luminance a darkened step is held to at most: 600 is the step white reads on at
    /// 4.6:1, and the main colour is used as it is when it is already darker.
    /// </summary>
    internal static IReadOnlyDictionary<int, double> DarkSteps { get; } = new Dictionary<int, double>
    {
        [600] = 0.1783, [700] = 0.135, [800] = 0.105, [900] = 0.062, [950] = 0.03,
    };

    /// <summary>How far a darkened step pushes its channels apart, at most, so it stays vivid.</summary>
    internal const double Vividness = 0.25;

    /// <summary>
    /// How fast the push fades as the smallest channel runs out of room for it: a power, so a colour
    /// with less than the whole room is close to a plain darkening, which keeps its hue.
    /// </summary>
    internal const int PushFade = 3;

    /// <summary>
    /// A colour counts as darkened when it ends within this share of the step's luminance, and a
    /// colour that needed no darkening is left exactly as it is: the push applies only to a colour
    /// the step made darker.
    /// </summary>
    internal const double DarkenedShare = 0.999;

    /// <summary>The relative luminance the darkest base colour is held to.</summary>
    internal const double CanvasLuminance = 0.012;

    /// <summary>
    /// The ramp of one main colour, with a step's luminance fixed by the table in
    /// <c>docs/BRANDING.md</c> §2 and its hue and chroma from <paramref name="mainHex"/>.
    /// </summary>
    /// <remarks>
    /// Steps 50 to 500 lift the colour towards white in linear light until it has the step's
    /// luminance; a colour already lighter is left as it is. Steps 600 to 950 darken it to the
    /// step's luminance, push its channels apart by up to <see cref="Vividness"/> so it does not
    /// go dull, and darken again to hold the luminance; a colour already darker is left as it is.
    /// The push fades out for a colour with a channel near zero: it is saturated already, and
    /// emptying that channel would change its hue.
    /// </remarks>
    /// <param name="mainHex">The main colour, <c>#rrggbb</c>.</param>
    public static SednaRamp FromMain(string mainHex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mainHex);
        var main = Oklch.LinearOf(mainHex);

        var steps = new Dictionary<int, string>(StandardSteps.Count);
        foreach (var step in StandardSteps)
        {
            var (r, g, b) = LightSteps.TryGetValue(step, out var light)
                ? Lift(main, light)
                : Darken(main, DarkSteps[step]);
            steps[step] = Oklch.LinearToHex(r, g, b);
        }

        return new SednaRamp(steps);
    }

    /// <summary>One lightened step, in linear light.</summary>
    internal static (double R, double G, double B) Lift((double R, double G, double B) colour, double luminance)
    {
        var y = Oklch.Luminance(colour.R, colour.G, colour.B);
        var t = y >= 1 ? 0 : Math.Max(0, (luminance - y) / (1 - y));
        return (colour.R + (1 - colour.R) * t, colour.G + (1 - colour.G) * t, colour.B + (1 - colour.B) * t);
    }

    /// <summary>One darkened step, in linear light.</summary>
    internal static (double R, double G, double B) Darken((double R, double G, double B) colour, double luminance)
    {
        var scaled = Scale(colour, luminance);
        var y1 = Oklch.Luminance(scaled.R, scaled.G, scaled.B);
        var smallest = Math.Min(scaled.R, Math.Min(scaled.G, scaled.B));
        var spare = Math.Min(1, smallest / Vividness / Math.Max(1e-6, y1 - smallest));
        var vivid = 1 + Vividness * Math.Pow(spare, PushFade) * Math.Clamp((y1 / luminance - DarkenedShare) * 1000, 0, 1);
        var pushed = (
            R: Math.Max(0, y1 + vivid * (scaled.R - y1)),
            G: Math.Max(0, y1 + vivid * (scaled.G - y1)),
            B: Math.Max(0, y1 + vivid * (scaled.B - y1)));
        return Scale(pushed, luminance);
    }

    /// <summary>The colour scaled in linear light so its luminance is at most <paramref name="luminance"/>.</summary>
    internal static (double R, double G, double B) Scale((double R, double G, double B) colour, double luminance)
    {
        var y = Oklch.Luminance(colour.R, colour.G, colour.B);
        var k = y <= 0 ? 1 : Math.Min(1, luminance / y);
        return (colour.R * k, colour.G * k, colour.B * k);
    }

    /// <summary>
    /// The neutral spine, from the dark canvas colour: Sedna's slate lightness at every step, with
    /// the chroma and hue drift moved to the base colour's.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The base colour is darkened to a relative luminance of at most <see cref="CanvasLuminance"/>
    /// first, and is step 900 as it is when it is already that dark. Each other step takes the
    /// base's chroma scaled by Sedna's slate chroma ratio, capped to what the step's lightness
    /// holds in the gamut, and its hue shifted by Sedna's slate drift: 248° at the light end to
    /// 271° at the dark, which is what keeps light surfaces from reading cold.
    /// </para>
    /// <para>
    /// This is not <see cref="FromMain"/>: that ramp's steps are indexed by luminance and lose
    /// chroma towards white, which would turn the greys of a light surface to plain grey.
    /// </para>
    /// </remarks>
    /// <param name="baseHex">The dark canvas colour, <c>#rrggbb</c>.</param>
    public static SednaRamp Surface(string baseHex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseHex);
        var canvas = Scale(Oklch.LinearOf(baseHex), CanvasLuminance);
        var (_, c, h) = Oklch.FromLinear(canvas.R, canvas.G, canvas.B);

        var steps = new Dictionary<int, string>(SurfaceSteps.Count);
        foreach (var (step, l, chromaScale, drift, cap) in SurfaceProfile)
        {
            if (step == 900)
            {
                steps[step] = Oklch.LinearToHex(canvas.R, canvas.G, canvas.B);
                continue;
            }

            var (r, g, b) = Oklch.OklchToLinear(l, Math.Min(c * chromaScale, cap), h + drift);
            steps[step] = Oklch.LinearToHex(r, g, b);
        }

        return new SednaRamp(steps);
    }

    /// <summary>
    /// Sedna's slate, measured: each step's OKLCH lightness, its chroma as a share of step 900's,
    /// its hue's drift from step 900's, and the most chroma the step takes.
    /// </summary>
    internal static IReadOnlyList<(int Step, double L, double ChromaScale, double Drift, double Cap)> SurfaceProfile { get; } =
    [
        (50, 0.9842, 0.0857, -17.90, 0.006), (100, 0.9646, 0.2855, -13.67, 0.0135),
        (200, 0.9240, 0.4907, -12.87, 0.03), (300, 0.8680, 0.6600, -12.17, 0.052),
        (400, 0.7107, 0.8817, -8.97, 0.12), (500, 0.5892, 0.9108, -7.39, 0.17),
        (600, 0.4786, 0.9096, -6.84, 0.14), (700, 0.3757, 0.9274, -7.97, 0.11),
        (750, 0.3307, 0.9426, -6.32, 0.10), (800, 0.2795, 0.9253, -5.72, 0.09),
        (850, 0.2441, 0.9866, -3.17, 0.09), (900, 0.2077, 1.0, 0, double.PositiveInfinity),
        (925, 0.1860, 1.0248, -0.34, 0.10), (950, 0.1395, 1.1129, 4.87, 0.07),
    ];

    private static string NormaliseHex(string hex)
    {
        // Round-trips through the parser so a malformed value fails here, at construction,
        // rather than silently reaching the emitted stylesheet.
        Oklch.FromHex(hex);
        var span = hex.AsSpan().TrimStart('#');
        return "#" + span.ToString().ToLowerInvariant();
    }
}
