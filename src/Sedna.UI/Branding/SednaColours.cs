using System.Text.RegularExpressions;

namespace Sedna.UI;

/// <summary>
/// The eight main colours a theme is made of, one per family, and a ninth categorical hue. Every shade, text colour, edge,
/// tint and ring of a family is worked out from its main colour, in both variants, in the
/// stylesheet and in <see cref="SednaPalette"/>.
/// </summary>
/// <remarks>
/// A property left unset keeps Sedna's own colour. Each is <c>#rrggbb</c> and is refused
/// otherwise, because it is written into a style element.
/// </remarks>
public sealed class SednaColours
{
    private static readonly Regex Hex = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    private string _base = "#0f172a";
    private string _brand = "#ff6b4a";
    private string _accent = "#59c3ff";
    private string _info = "#59c3ff";
    private string _go = "#22c55e";
    private string _warn = "#f59e0b";
    private string _danger = "#f44588";
    private string _secret = "#a283ff";
    private string _indigo = "#8590fd";

    /// <summary>The dark canvas, Deep Space; the neutral spine and every surface come from it.</summary>
    public string Base { get => _base; init => _base = Checked(value, nameof(Base)); }

    /// <summary>The brand colour you see, Sedna Red; its filled step, hover, text, tint and ring follow.</summary>
    public string Brand { get => _brand; init => _brand = Checked(value, nameof(Brand)); }

    /// <summary>Links and decorative icons, Orbit Blue.</summary>
    public string Accent { get => _accent; init => _accent = Checked(value, nameof(Accent)); }

    /// <summary>Information.</summary>
    public string Info { get => _info; init => _info = Checked(value, nameof(Info)); }

    /// <summary>The action that sends something outward.</summary>
    public string Go { get => _go; init => _go = Checked(value, nameof(Go)); }

    /// <summary>The action that changes who is in control.</summary>
    public string Warn { get => _warn; init => _warn = Checked(value, nameof(Warn)); }

    /// <summary>Destructive and failed.</summary>
    public string Danger { get => _danger; init => _danger = Checked(value, nameof(Danger)); }

    /// <summary>Sensitive values.</summary>
    public string Secret { get => _secret; init => _secret = Checked(value, nameof(Secret)); }

    /// <summary>
    /// The sixth series and inline code: the one categorical hue a theme moves, off its brand's.
    /// The other categorical hues are not themed.
    /// </summary>
    public string Indigo { get => _indigo; init => _indigo = Checked(value, nameof(Indigo)); }

    /// <summary>Sedna's own colours.</summary>
    public static SednaColours Sedna { get; } = new();

    /// <summary>The families' tokens and their colours, in the order the stylesheet declares them.</summary>
    internal IEnumerable<(string Token, string Hex)> Mains()
    {
        yield return ("--base", Base);
        yield return ("--brand", Brand);
        yield return ("--accent", Accent);
        yield return ("--info", Info);
        yield return ("--go", Go);
        yield return ("--warn", Warn);
        yield return ("--danger", Danger);
        yield return ("--secret", Secret);
        yield return ("--indigo", Indigo);
    }

    private static string Checked(string? value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        if (!Hex.IsMatch(value))
            throw new ArgumentException($"{name}: \"{value}\" is not a colour of the form #rrggbb.", name);
        return value.ToLowerInvariant();
    }
}
