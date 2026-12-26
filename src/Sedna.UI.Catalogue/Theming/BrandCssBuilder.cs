using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Sedna.UI.Catalogue.Theming;

/// <summary>One main colour the builder asks for.</summary>
/// <param name="Token">The token an app sets, such as <c>--brand</c>.</param>
/// <param name="Name">What the builder calls it.</param>
/// <param name="Reads">What it becomes, in a sentence.</param>
/// <param name="Sedna">Sedna's own colour, <c>#rrggbb</c>.</param>
internal sealed record MainColour(string Token, string Name, string Reads, string Sedna);

/// <summary>The main colours the builder was given.</summary>
/// <param name="Chosen">Each main colour that differs from Sedna's, by token, as <c>#rrggbb</c>.</param>
/// <param name="Problem">Why a colour was not used, or null.</param>
internal sealed record MainColours(IReadOnlyDictionary<string, string> Chosen, string? Problem);

/// <summary>What the theme builder generates.</summary>
/// <param name="Css">The <c>brand.css</c> an app pastes.</param>
/// <param name="Root">What it sets at bare <c>:root</c>, in declaration order.</param>
/// <param name="Light">What it sets for the light variant.</param>
/// <param name="Dark">Every token's value in the dark variant, the library's with the CSS over it.</param>
/// <param name="LightValues">The same for the light variant.</param>
/// <param name="DarkColours">Those values that read as a colour, resolved.</param>
/// <param name="LightColours">The same for the light variant.</param>
/// <param name="Checks">The contrast pairs, measured in both variants.</param>
/// <param name="HueChecks">The brand's hue against each semantic family's.</param>
/// <param name="SeriesChecks">The brand, the first chart series, against the other five.</param>
internal sealed record ThemeResult(
    string Css,
    IReadOnlyList<KeyValuePair<string, string>> Root,
    IReadOnlyList<KeyValuePair<string, string>> Light,
    IReadOnlyDictionary<string, string> Dark,
    IReadOnlyDictionary<string, string> LightValues,
    IReadOnlyDictionary<string, Rgba> DarkColours,
    IReadOnlyDictionary<string, Rgba> LightColours,
    IReadOnlyList<ContrastCheck> Checks,
    IReadOnlyList<HueCheck> HueChecks,
    IReadOnlyList<SeriesCheck> SeriesChecks)
{
    /// <summary>How many tokens the CSS changes, counting a token set in both blocks once.</summary>
    public int Changed => Root.Select(t => t.Key).Union(Light.Select(t => t.Key)).Count();
}

/// <summary>
/// Builds a <c>brand.css</c>: the main colours of every family (<c>docs/BRANDING.md</c> §2), and any
/// other token an app may redefine, per variant — written out only where it differs from the library.
/// </summary>
/// <remarks>
/// <para>
/// The main colours are written plain at <c>:root</c>. The stylesheet works every ramp step and role out of
/// them in both variants, so a main colour re-themes every role, tint, ring and glow, in dark and light alike.
/// Sedna Red, Orbit Blue and Deep Space are Sedna's own and so change nothing.
/// </para>
/// <para>
/// A token set at bare <c>:root</c> in an app's unlayered stylesheet also beats the library's
/// light value for it (<c>docs/architecture.md</c>), so where the library gives a token a light
/// value of its own and only the dark one is changed, the light block restates the library's.
/// </para>
/// </remarks>
internal static class BrandCssBuilder
{
    /// <summary>The longest value a token takes: over twice the library's own longest formula.</summary>
    public const int MaxValueLength = 1000;

    private static readonly Regex Hex = new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// The main colours, in the order the builder shows them: Sedna's own values from
    /// <see cref="SednaColours.Sedna"/>, so the two cannot disagree.
    /// </summary>
    public static IReadOnlyList<MainColour> Mains { get; } =
    [
        .. SednaColours.Sedna.Mains().Select(m => m.Key switch
        {
            "--base" => new MainColour(m.Key, "Base", "The dark canvas. The cards, borders, grey text and the whole light variant follow from it; a lighter colour is darkened until text reads on it.", m.Value),
            "--brand" => new MainColour(m.Key, "Brand", "The colour your brand is seen in. Its filled step, hover, text, tint and ring follow; the fill is this colour darkened only as far as white text needs.", m.Value),
            "--accent" => new MainColour(m.Key, "Accent", "Links and decorative icons.", m.Value),
            "--info" => new MainColour(m.Key, "Information", "The info family: banners, badges and the filled info mark.", m.Value),
            "--go" => new MainColour(m.Key, "Go", "The action that sends something outward: approve, apply, send.", m.Value),
            "--warn" => new MainColour(m.Key, "Warn", "The action that changes who is in control.", m.Value),
            "--danger" => new MainColour(m.Key, "Danger", "Destructive and failed.", m.Value),
            "--secret" => new MainColour(m.Key, "Secret", "Sensitive values.", m.Value),
            _ => new MainColour(m.Key, "Sixth series", "The sixth chart series and inline code: the one categorical hue to move when the brand's hue lands on it.", m.Value),
        }),
    ];

    /// <summary>
    /// Reads the colours a person typed: the ones that differ from Sedna's, and a sentence for the
    /// first that is not <c>#rrggbb</c>, which is left as Sedna's.
    /// </summary>
    public static MainColours Choose(IReadOnlyDictionary<string, string> given)
    {
        string? problem = null;
        var chosen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var main in Mains)
        {
            if (!given.TryGetValue(main.Token, out var value)) continue;
            var hex = Normalise(value);
            if (hex is null)
            {
                problem ??= $"\"{value}\" is not a colour of the form #rrggbb, so {main.Name.ToLowerInvariant()} keeps Sedna's. Pick it again.";
                continue;
            }
            if (hex != main.Sedna) chosen[main.Token] = hex;
        }

        return new MainColours(chosen, problem);
    }

    public static ThemeResult Build(
        ThemeTokens library,
        MainColours mains,
        IReadOnlyDictionary<string, string> dark,
        IReadOnlyDictionary<string, string> light)
    {
        var generated = mains.Chosen;

        var root = new List<KeyValuePair<string, string>>();
        foreach (var name in library.Order)
        {
            var value = dark.GetValueOrDefault(name) ?? generated.GetValueOrDefault(name);
            if (value is not null && !Same(value, library.DarkDefaults[name]))
                root.Add(new(name, value.Trim()));
        }

        var rootValues = root.ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
        var lightBlock = new List<KeyValuePair<string, string>>();
        var restated = new List<string>();
        foreach (var name in library.Order)
        {
            var own = library.LightDefaults.GetValueOrDefault(name);
            // What light shows without a value of its own here: the library's light value, or,
            // where it has none, whatever bare :root now says.
            var baseline = own ?? rootValues.GetValueOrDefault(name) ?? library.DarkDefaults[name];

            if (light.GetValueOrDefault(name) is { } chosen && !Same(chosen, baseline))
            {
                lightBlock.Add(new(name, chosen.Trim()));
            }
            else if (own is not null && rootValues.ContainsKey(name))
            {
                lightBlock.Add(new(name, own));
                restated.Add(name);
            }
        }

        var darkValues = new Dictionary<string, string>(library.DarkDefaults, StringComparer.Ordinal);
        foreach (var (name, value) in root) darkValues[name] = value;
        var lightValues = ThemeTokens.LightEffective(library.DarkDefaults, library.LightDefaults);
        foreach (var (name, value) in root) lightValues[name] = value;
        foreach (var (name, value) in lightBlock) lightValues[name] = value;

        var darkColours = CssColour.ResolveAll(darkValues);
        var lightColours = CssColour.ResolveAll(lightValues);

        return new ThemeResult(
            Css(mains, root, lightBlock, restated, library),
            root, lightBlock, darkValues, lightValues, darkColours, lightColours,
            ThemeChecks.Contrast(darkColours, lightColours),
            ThemeChecks.Hue(darkColours),
            ThemeChecks.Series(darkColours, lightColours));
    }

    /// <summary>Why a value cannot go into the stylesheet, or null when it can.</summary>
    public static string? Refuse(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Empty. Reset the token instead to keep the library's value.";
        if (value.Length > MaxValueLength)
            return $"A value is at most {MaxValueLength} characters. This one is {value.Length}.";
        if (value.IndexOfAny([';', '{', '}', '<', '>']) >= 0)
            return "A value cannot contain ; { } < or >: it would end the declaration it is written in.";
        if (value.Contains("!important", StringComparison.OrdinalIgnoreCase))
            return "No !important: the app's stylesheet already wins over the library, and important flips the cascade layers.";
        return null;
    }

    /// <summary>Whether two CSS values are the same text, ignoring case and spacing.</summary>
    public static bool Same(string a, string b) =>
        string.Equals(Whitespace.Replace(a.Trim(), " "), Whitespace.Replace(b.Trim(), " "), StringComparison.OrdinalIgnoreCase);

    public static string? Normalise(string? value)
    {
        var trimmed = value?.Trim();
        return trimmed is not null && Hex.IsMatch(trimmed) ? trimmed.ToLowerInvariant() : null;
    }

    private static string Css(
        MainColours mains,
        List<KeyValuePair<string, string>> root,
        List<KeyValuePair<string, string>> light,
        List<string> restated,
        ThemeTokens library)
    {
        var css = new StringBuilder();
        css.Append("/* brand.css: the Sedna.UI theme builder");
        if (mains.Chosen.Count > 0)
            css.Append(", ").Append(string.Join(", ", mains.Chosen.Select(c => c.Key[2..] + " " + c.Value)));
        css.Append(".\n   Load it after Sedna.UI.css. Only what differs from the library is here. */\n");

        if (root.Count == 0 && light.Count == 0)
        {
            css.Append("\n/* Nothing is changed yet: every token has the library's value. */\n");
            return css.ToString();
        }

        var header = css;
        bool IsColour(KeyValuePair<string, string> t) => library.ByName.GetValueOrDefault(t.Key)?.Kind == TokenKind.Colour;

        // What is not a colour — a radius, a width, a font, a duration — has nothing to do with the
        // reader's colours and stays as written. A colour stands aside: for the reader's own palette
        // (forced colours) and for the library's measured high-contrast roles, which an unlayered
        // token of the app's would otherwise replace — the setting inside the app (data-contrast="more")
        // and the system's (prefers-contrast: more), unless the app has set data-contrast="off".
        var values = new StringBuilder();
        Emit(values, root.Where(t => !IsColour(t)).ToList(), light.Where(t => !IsColour(t)).ToList(), "", "");

        var colours = new StringBuilder();
        // The main colours are written plain: forced colours ignore them and high contrast works its roles
        // out from them.
        var mainTokens = Mains.Select(m => m.Token).ToHashSet(StringComparer.Ordinal);
        var colourRoot = root.Where(t => IsColour(t) && !mainTokens.Contains(t.Key)).ToList();
        var colourLight = light.Where(IsColour).ToList();
        var mainsBlock = new StringBuilder();
        var mainRoot = root.Where(t => mainTokens.Contains(t.Key)).ToList();
        if (mainRoot.Count > 0)
        {
            mainsBlock.Append(":root {\n");
            foreach (var (name, value) in mainRoot) mainsBlock.Append("    ").Append(name).Append(": ").Append(value).Append(";\n");
            mainsBlock.Append("}\n");
        }
        if (colourRoot.Count > 0 || colourLight.Count > 0)
        {
            var again = new StringBuilder();
            Emit(again, colourRoot, colourLight, ":not([data-contrast=\"more\"])", "    ");
            colours.Append("@media (forced-colors: none) and (not (prefers-contrast: more)) {\n").Append(again).Append("}\n");
            again.Clear();
            Emit(again, colourRoot, colourLight, "[data-contrast=\"off\"]", "    ");
            colours.Append("@media (forced-colors: none) and (prefers-contrast: more) {\n").Append(again).Append("}\n");
        }

        if (values.Length > 0) header.Append("\n/* Not colours: they hold in every mode. */").Append(values);
        if (mainsBlock.Length > 0)
        {
            header.Append("\n/* The main colours apply in every mode: forced colours ignore them, and high contrast works its roles\n");
            header.Append("   out from them and keeps them readable. */\n").Append(mainsBlock);
        }
        if (colours.Length > 0)
        {
            header.Append("\n/* Colours stand aside for the reader's own (forced colours) and for high contrast, whose roles the\n");
            header.Append("   library has measured: in the app's setting, in the system's, and unless data-contrast=\"off\". */\n");
            header.Append(colours);
        }
        void Emit(StringBuilder sb, List<KeyValuePair<string, string>> rootTokens, List<KeyValuePair<string, string>> lightTokens, string state, string indent)
        {
            void Line(string text) { foreach (var l in text.Split('\n')) sb.Append(l.Length == 0 ? "" : indent + l).Append('\n'); }
            void Declare(IEnumerable<KeyValuePair<string, string>> tokens)
            {
                foreach (var (name, value) in tokens)
                    sb.Append(indent).Append("    ").Append(name).Append(": ").Append(value).Append(";\n");
            }

            if (rootTokens.Count > 0)
            {
                // The palette first and the roles after it, a blank line apart: the main colours are what a
                // reader chooses first, the roles what they change one at a time. A role that differs by
                // variant — or reads one that does — is also written for a subtree that names the dark
                // variant, which redeclares it; the rest is inherited and needs only :root.
                var palette = rootTokens.Where(t => library.ByName.GetValueOrDefault(t.Key)?.Tier == TokenTier.Palette).ToList();
                var roles = rootTokens.Except(palette).ToList();
                var scoped = roles.Where(t => library.Sensitive.Contains(t.Key)).ToList();
                var plain = roles.Except(scoped).ToList();
                sb.Append('\n'); Line(":root" + state + " {");
                Declare(palette);
                if (palette.Count > 0 && plain.Count > 0) sb.Append('\n');
                Declare(plain);
                Line("}");

                if (scoped.Count > 0)
                {
                    sb.Append('\n');
                    Line("/* These differ by variant, so they are written for a subtree that names the dark\n   variant (data-variant=\"dark\") as well as for the page. */");
                    Line(":root" + state + ",\n:root" + state + " :where([data-variant=\"dark\"]) {");
                    Declare(scoped);
                    Line("}");
                }
            }

            if (lightTokens.Count > 0)
            {
                sb.Append('\n');
                Line("/* The light variant, for the page and for a subtree that names it. A token set on :root above also wins in light"
                    + (restated.Count > 0 ? ",\n   so the library's own light value is restated where it has one. */" : ". */"));
                Line(":root[data-variant=\"light\"]" + state + ",\n:root" + state + " [data-variant=\"light\"] {");
                Declare(lightTokens);
                Line("}");
            }
        }
        return header.ToString();

    }
}
