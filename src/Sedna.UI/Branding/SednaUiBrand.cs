using System.Text;

namespace Sedna.UI;

/// <summary>
/// Turns registered themes into the palette CSS <see cref="SednaBrandStyle"/> writes
/// into <c>&lt;head&gt;</c>.
/// </summary>
public static class SednaUiBrand
{
    /// <summary>
    /// The palette CSS for every theme in <paramref name="options"/> — <c>:root { … }</c> for
    /// <see cref="SednaUiOptions.Default"/>, then <c>:root[data-theme="&lt;name&gt;"] { … }</c> for
    /// each other registered theme.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Palette tokens, and the roles a theme sets itself.</b> The semantic tier
    /// (<c>--brand</c>, <c>--bg</c> and the rest) already ships in the stylesheet and already
    /// points at the palette, so a theme that changes only its anchors needs no semantic block.
    /// A theme with <see cref="SednaTheme.DarkRoles"/> or <see cref="SednaTheme.LightRoles"/>
    /// gets one block per variant for those roles alone, inside <c>@media (forced-colors: none)</c>:
    /// a reader whose system forces its own colours gets the library's mapping of them, which an
    /// unlayered role would replace. The two absolutes, <c>--white</c> and <c>--black</c>, are emitted once, in the
    /// <c>:root</c> block, because they do not vary by theme.
    /// </para>
    /// <para>
    /// <b>One block per theme, not per theme×variant.</b> A theme has one
    /// <see cref="SednaTheme.Palette"/> and it serves both variants, because tier 1 is never
    /// remapped by variant — <c>docs/BRANDING.md</c> §4.1, enforced by
    /// <c>TokenTierTests.The_palette_is_declared_once_and_never_remapped_by_a_variant</c>. The
    /// dark/light difference is a tier-2 concern and already ships in the stylesheet: the light
    /// block simply reaches for different steps of the same ramps.
    /// </para>
    /// </remarks>
    /// <param name="options">The app's options, whose <see cref="SednaUiOptions.Themes"/> are written.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// No themes are registered, or <see cref="SednaUiOptions.Default"/> does not name one of them.
    /// </exception>
    public static string ToCss(SednaUiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var themes = options.Themes;
        if (themes.Count == 0)
            throw new InvalidOperationException(
                "SednaUiOptions.Themes has no themes registered. At minimum, register SednaTheme.Sedna.");

        var defaultTheme = themes.FirstOrDefault(t => t.Name == options.Default)
            ?? throw new InvalidOperationException(
                $"SednaUiOptions.Default is \"{options.Default}\", which does not match any " +
                $"registered theme name ({string.Join(", ", themes.Select(t => t.Name))}).");

        var css = new StringBuilder();

        css.Append(":root{");
        AppendAbsolutes(css);
        AppendColours(css, defaultTheme.Colours);
        css.Append('}');

        foreach (var theme in themes)
        {
            if (theme.Name == options.Default) continue;

            css.Append(":root[data-theme=\"").Append(theme.Name).Append("\"]{");
            AppendColours(css, theme.Colours);
            css.Append('}');
        }

        // A theme's own roles per variant, after its palette. They stand aside in the reader's
        // own colours (forced colours) and in high contrast, whose roles are the library's measured
        // ones: the setting inside the app (data-contrast="more"), and the system's
        // (prefers-contrast: more) unless the app has set data-contrast="off". The default theme's
        // also apply before a data-theme is set.
        var roles = new StringBuilder();
        var rolesAgainstSystemContrast = new StringBuilder();
        foreach (var theme in themes)
        {
            var self = theme.Name == options.Default
                ? ":root:is([data-theme=\"" + theme.Name + "\"],:not([data-theme]))"
                : ":root[data-theme=\"" + theme.Name + "\"]";
            // Each block's selector list also names the same state on a subtree that carries its
            // own data-variant, which redeclares the variant-sensitive tokens and would otherwise
            // drop the theme's roles. The page's own form comes last in the list, and counts
            // the same specificity as the scope form beside it.
            AppendRoles(roles,
                self + ":not([data-contrast=\"more\"]) :where([data-variant]:not([data-variant=\"light\"]))," +
                self + ":not([data-variant=\"light\"],[data-contrast=\"more\"])", theme.DarkRoles);
            AppendRoles(roles,
                self + ":not([data-contrast=\"more\"]) [data-variant=\"light\"]," +
                self + "[data-variant=\"light\"]:not([data-contrast=\"more\"])", theme.LightRoles);
            AppendRoles(rolesAgainstSystemContrast,
                self + "[data-contrast=\"off\"] :where([data-variant]:not([data-variant=\"light\"]))," +
                self + ":not([data-variant=\"light\"])[data-contrast=\"off\"]", theme.DarkRoles);
            AppendRoles(rolesAgainstSystemContrast,
                self + "[data-contrast=\"off\"] [data-variant=\"light\"]," +
                self + "[data-variant=\"light\"][data-contrast=\"off\"]", theme.LightRoles);
        }
        if (roles.Length > 0)
            css.Append("@media (forced-colors:none) and (not (prefers-contrast:more)){").Append(roles).Append('}');
        if (rolesAgainstSystemContrast.Length > 0)
            css.Append("@media (forced-colors:none) and (prefers-contrast:more){").Append(rolesAgainstSystemContrast).Append('}');

        return css.ToString();
    }

    private static void AppendRoles(StringBuilder css, string selector, IReadOnlyDictionary<string, string> roles)
    {
        if (roles.Count == 0) return;
        css.Append(selector).Append('{');
        foreach (var (name, value) in roles.OrderBy(r => r.Key, StringComparer.Ordinal))
            css.Append(name).Append(':').Append(value).Append(';');
        css.Append('}');
    }

    private static void AppendAbsolutes(StringBuilder css)
    {
        css.Append("--white:#ffffff;--black:#000000;");
    }

    private static void AppendColours(StringBuilder css, SednaColours colours)
    {
        foreach (var (token, hex) in colours.Mains())
            css.Append(token).Append(':').Append(hex).Append(';');
    }
}
