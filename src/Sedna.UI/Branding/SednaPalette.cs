namespace Sedna.UI;

/// <summary>
/// Every ramp a theme's stylesheet holds, worked out from its <see cref="SednaColours"/>.
/// </summary>
/// <remarks>
/// The stylesheet derives the same ramps in the browser from the main colours, so this is for
/// reading what a theme resolves to — in a test, in a tool that checks contrast, in the theme
/// builder — and nothing is emitted from it. The other categorical ramps (navy, cyan, orange,
/// teal) are not families: they have no main colour and are the same in every theme.
/// </remarks>
public sealed class SednaPalette
{
    /// <summary>The neutral spine, from <see cref="SednaColours.Base"/>.</summary>
    public SednaRamp Slate { get; }

    /// <summary>The brand ramp, from <see cref="SednaColours.Brand"/>. Its 600 is the filled step.</summary>
    public SednaRamp Coral { get; }

    /// <summary>The accent ramp, from <see cref="SednaColours.Accent"/>.</summary>
    public SednaRamp Orbit { get; }

    /// <summary>The information ramp, from <see cref="SednaColours.Info"/>.</summary>
    public SednaRamp Sky { get; }

    /// <summary>The go ramp, from <see cref="SednaColours.Go"/>.</summary>
    public SednaRamp Green { get; }

    /// <summary>The warn ramp, from <see cref="SednaColours.Warn"/>.</summary>
    public SednaRamp Amber { get; }

    /// <summary>The danger ramp, from <see cref="SednaColours.Danger"/>.</summary>
    public SednaRamp Crimson { get; }

    /// <summary>The secret ramp, from <see cref="SednaColours.Secret"/>.</summary>
    public SednaRamp Violet { get; }

    /// <summary>The mark and illustration ramp; no role reads it.</summary>
    public SednaRamp Navy { get; } = new(new Dictionary<int, string>
    {
        [50] = "#f4f7fc", [100] = "#e9eff9", [200] = "#d4def0", [300] = "#bacae7", [400] = "#9db4dd",
        [500] = "#809dd2", [600] = "#6484c2", [700] = "#4b6cab", [800] = "#35548f", [900] = "#17346e",
        [950] = "#0e2450",
    });

    /// <summary>A categorical hue.</summary>
    public SednaRamp Cyan { get; } = Categorical(
        "#9cecfc", "#6adcf1", "#22d3ee", "#00b0c8", "#0096aa", "#007b8d", "#00616f", "#004853");

    /// <summary>A categorical hue.</summary>
    public SednaRamp Orange { get; } = Categorical(
        "#ffd4ae", "#feb979", "#f59e4b", "#da852e", "#bf6e10", "#a15800", "#814400", "#623000");

    /// <summary>A categorical hue.</summary>
    public SednaRamp Teal { get; } = Categorical(
        "#a5eee1", "#79dfcf", "#47cbb9", "#14b8a6", "#009a8b", "#007f72", "#00645a", "#004b42");

    /// <summary>The sixth series and inline code, from <see cref="SednaColours.Indigo"/>.</summary>
    public SednaRamp Indigo { get; }

    /// <summary>The ramps of <paramref name="colours"/>.</summary>
    public SednaPalette(SednaColours colours)
    {
        ArgumentNullException.ThrowIfNull(colours);
        Slate = SednaRamp.Surface(colours.Base);
        Coral = SednaRamp.FromMain(colours.Brand);
        Orbit = SednaRamp.FromMain(colours.Accent);
        Sky = SednaRamp.FromMain(colours.Info);
        Green = SednaRamp.FromMain(colours.Go);
        Amber = SednaRamp.FromMain(colours.Warn);
        Crimson = SednaRamp.FromMain(colours.Danger);
        Violet = SednaRamp.FromMain(colours.Secret);
        Indigo = SednaRamp.FromMain(colours.Indigo);
    }

    private static SednaRamp Categorical(params string[] steps) =>
        new(steps.Select((hex, i) => (Step: 200 + i * 100, Hex: hex)).ToDictionary(s => s.Step, s => s.Hex));

    /// <summary>Every ramp with the family name the stylesheet gives its steps.</summary>
    internal IEnumerable<(string Family, SednaRamp Ramp)> Ramps()
    {
        yield return ("slate", Slate);
        yield return ("coral", Coral);
        yield return ("orbit", Orbit);
        yield return ("sky", Sky);
        yield return ("navy", Navy);
        yield return ("green", Green);
        yield return ("amber", Amber);
        yield return ("crimson", Crimson);
        yield return ("violet", Violet);
        yield return ("cyan", Cyan);
        yield return ("orange", Orange);
        yield return ("teal", Teal);
        yield return ("indigo", Indigo);
    }
}
