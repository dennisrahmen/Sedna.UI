using System.Text.RegularExpressions;

namespace Sedna.UI;

/// <summary>
/// A named theme — main colours, reachable at <c>[data-theme="&lt;name&gt;"]</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>A theme is its main colours.</b> The stylesheet works every shade, text colour, edge,
/// tint and ring out of them, in both variants, so a theme names no ramp step. The palette is
/// worked out here too, with the same algorithm, for reading what a theme resolves to.
/// </para>
/// <para>
/// The dark/light difference lives in the roles, which ship in the stylesheet, and every theme
/// has both variants because they read the same main colours.
/// </para>
/// </remarks>
public sealed partial class SednaTheme
{
/// <summary>The theme name, matched against <c>data-theme</c>.</summary>
    public string Name { get; }

    /// <summary>The main colours this theme sets.</summary>
    public SednaColours Colours { get; }

    /// <summary>The ramps those colours work out to, in both variants.</summary>
    public SednaPalette Palette { get; }

    /// <summary>
    /// Semantic roles this theme sets in its dark variant, by token name — for a brand whose
    /// surfaces a ramp cannot express: <c>["--card-bg"] = "var(--navy-950)"</c>.
    /// </summary>
    /// <remarks>
    /// A value is a ramp step, <c>var(--&lt;ramp&gt;-&lt;step&gt;)</c>, or a hex colour. They are
    /// written after the stylesheet's own blocks and outrank them, except where the reader's own
    /// settings decide: in forced colours, and in high contrast — <c>data-contrast="more"</c>, or the
    /// system's <c>prefers-contrast: more</c> unless the app sets <c>data-contrast="off"</c> — whose
    /// roles stay the library's. A role moved here still has
    /// to clear the contrast its text or edge needs; the library measures only its own.
    /// </remarks>
    /// <exception cref="ArgumentException">A name is not a custom property, or a value is neither form.</exception>
    public IReadOnlyDictionary<string, string> DarkRoles
    {
        get => _darkRoles;
        init => _darkRoles = Validated(value, nameof(DarkRoles));
    }

    /// <summary>The same for the light variant.</summary>
    /// <exception cref="ArgumentException">A name is not a custom property, or a value is neither form.</exception>
    public IReadOnlyDictionary<string, string> LightRoles
    {
        get => _lightRoles;
        init => _lightRoles = Validated(value, nameof(LightRoles));
    }

    private readonly IReadOnlyDictionary<string, string> _darkRoles = new Dictionary<string, string>();
    private readonly IReadOnlyDictionary<string, string> _lightRoles = new Dictionary<string, string>();

    // Written into a <style> element, so a name and a value are held to the two shapes a role
    // can take and nothing that could end the declaration, the rule or the element.
    private static IReadOnlyDictionary<string, string> Validated(IReadOnlyDictionary<string, string>? roles, string parameter)
    {
        ArgumentNullException.ThrowIfNull(roles, parameter);
        foreach (var (name, value) in roles)
        {
            if (!TokenName().IsMatch(name))
                throw new ArgumentException($"\"{name}\" is not a token name such as --card-bg.", parameter);
            if (!RoleValue().IsMatch(value))
                throw new ArgumentException(
                    $"{name}: \"{value}\" is neither a hex colour nor a ramp step such as var(--navy-950).", parameter);
        }
        return new Dictionary<string, string>(roles, StringComparer.Ordinal);
    }

    // \z and not $, which also matches before a line break at the end.
    [GeneratedRegex(@"^--[a-z][a-z0-9-]*\z")]
    private static partial Regex TokenName();

    // Three, four, six or eight digits: with another number the browser drops the declaration without a word.
    [GeneratedRegex(@"^(?:#(?:[0-9A-Fa-f]{3,4}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})|var\(--[a-z][a-z0-9-]*\))\z")]
    private static partial Regex RoleValue();

    [GeneratedRegex(@"^[A-Za-z0-9_-]+\z")]
    private static partial Regex ThemeName();

    /// <summary>Builds a theme.</summary>
    /// <param name="name">The theme name, matched against <c>data-theme</c>.</param>
    /// <param name="colours">The main colours.</param>
    public SednaTheme(string name, SednaColours colours)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        // Written into a selector inside a <style> block ([data-theme="…"]), so only what a
        // theme name needs: letters, digits, '-' and '_'. Anything else could end the
        // attribute selector, the rule or the style element.
        if (!ThemeName().IsMatch(name))
            throw new ArgumentException(
                $"A theme name may hold only letters, digits, '-' and '_'; \"{name}\" does not.", nameof(name));
        Name = name;
        Colours = colours ?? throw new ArgumentNullException(nameof(colours));
        Palette = new SednaPalette(colours);
    }

    /// <summary>Sedna's own theme: Deep Space, Sedna Red and Orbit Blue.</summary>
    public static SednaTheme Sedna { get; } = new("sedna", SednaColours.Sedna);

    /// <summary>A forest-floor canvas under a forest-green brand, with go moved off the brand's hue.</summary>
    public static SednaTheme Forest { get; } = new("forest", new SednaColours
    {
        Base = "#101b0d",
        Brand = "#16a34a",
        Go = "#0a8c8c",
    })
    {
        // A green brand sits beside the teal series, so in the light variant that series takes a darker step.
        LightRoles = new Dictionary<string, string> { ["--viz-4"] = "var(--teal-900)" },
    };

    /// <summary>The pre-rebrand blue, with the accent, information and sixth series moved off its hue.</summary>
    public static SednaTheme Cobalt { get; } = new("cobalt", new SednaColours
    {
        Brand = "#2563eb",
        Accent = "#0ea5b7",
        Info = "#0ea5b7",
        Indigo = "#d36dea",
    })
    {
        // A blue brand is within a series' reach of the cyan, violet and indigo around it, so the series
        // that meet it take other steps: the first a lighter blue on a dark surface, the fifth and sixth
        // their own, and the sixth one step darker in the light variant.
        DarkRoles = new Dictionary<string, string>
        {
            ["--viz-1"] = "var(--coral-300)",
            ["--viz-5"] = "var(--violet-600)",
            ["--viz-6"] = "var(--indigo-500)",
        },
        LightRoles = new Dictionary<string, string> { ["--viz-6"] = "var(--indigo-700)" },
    };

    /// <summary>A neutral grey canvas under Sedna's own brand.</summary>
    public static SednaTheme Graphite { get; } = new("graphite", new SednaColours { Base = "#18181b" });
}
