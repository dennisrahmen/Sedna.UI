namespace Sedna.UI.Tests.Branding;

/// <summary>
/// A theme's own roles per variant: written for that theme and variant only, never in high
/// contrast, and nothing but a token name and a colour reaches the style element.
/// </summary>
public class ThemeRolesTests
{
    private static readonly SednaTheme Pink = new("pink", SednaColours.Sedna)
    {
        LightRoles = new Dictionary<string, string> { ["--card-bg"] = "#fff0f6", ["--sidebar-bg"] = "var(--coral-50)" },
        DarkRoles = new Dictionary<string, string> { ["--card-bg"] = "var(--navy-950)" },
    };

    [Fact]
    public void Each_variant_gets_its_own_block_outside_high_contrast()
    {
        var css = SednaUiBrand.ToCss(new SednaUiOptions { Themes = [SednaTheme.Sedna, Pink], Default = "sedna" });

        Assert.Contains(":root[data-theme=\"pink\"][data-variant=\"light\"]:not([data-contrast=\"more\"]){--card-bg:#fff0f6;--sidebar-bg:var(--coral-50);}", css, StringComparison.Ordinal);
        Assert.Contains(":root[data-theme=\"pink\"]:not([data-variant=\"light\"],[data-contrast=\"more\"]){--card-bg:var(--navy-950);}", css, StringComparison.Ordinal);
        // The built-in theme sets no roles, so it gets no role block.
        Assert.DoesNotContain("[data-theme=\"sedna\"],:not([data-theme]))", css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_subtree_that_names_its_own_variant_gets_the_roles_too()
    {
        // The subtree redeclares the variant-sensitive tokens, so a role the theme sets on the
        // page has to be set on the subtree as well, in the same state and at the same weight.
        var css = SednaUiBrand.ToCss(new SednaUiOptions { Themes = [SednaTheme.Sedna, Pink], Default = "sedna" });

        Assert.Contains(":root[data-theme=\"pink\"]:not([data-contrast=\"more\"]) [data-variant=\"light\"],:root[data-theme=\"pink\"][data-variant=\"light\"]:not([data-contrast=\"more\"]){--card-bg:#fff0f6;", css, StringComparison.Ordinal);
        Assert.Contains(":root[data-theme=\"pink\"]:not([data-contrast=\"more\"]) :where([data-variant]:not([data-variant=\"light\"])),:root[data-theme=\"pink\"]:not([data-variant=\"light\"],[data-contrast=\"more\"]){--card-bg:var(--navy-950);}", css, StringComparison.Ordinal);
    }

    [Fact]
    public void The_default_theme_s_roles_apply_before_a_theme_is_set()
    {
        var css = SednaUiBrand.ToCss(new SednaUiOptions { Themes = [Pink], Default = "pink" });
        Assert.Contains(":root:is([data-theme=\"pink\"],:not([data-theme]))[data-variant=\"light\"]", css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("card-bg", "#fff")]
    [InlineData("--card-bg}", "#fff")]
    [InlineData("--card-bg", "red")]
    [InlineData("--card-bg", "#fff;}</style><script>")]
    [InlineData("--card-bg", "var(--x));")]
    public void A_name_or_value_of_any_other_shape_is_refused(string name, string value) =>
        Assert.Throws<ArgumentException>(() => new SednaTheme("t", SednaColours.Sedna)
        {
            DarkRoles = new Dictionary<string, string> { [name] = value },
        });

    [Fact]
    public void Only_a_length_CSS_reads_as_a_colour_is_taken_and_nothing_after_it()
    {
        SednaTheme With(string value) => new("t", SednaColours.Sedna) { DarkRoles = new Dictionary<string, string> { ["--card-bg"] = value } };

        foreach (var digits in Enumerable.Range(1, 9))
        {
            var colour = "#" + new string('a', digits);
            if (digits is 3 or 4 or 6 or 8) Assert.Equal(colour, With(colour).DarkRoles["--card-bg"]);
            else Assert.Throws<ArgumentException>(() => With(colour));
            Assert.Throws<ArgumentException>(() => With(colour + "\n"));
        }
        Assert.Throws<ArgumentException>(() => With("var(--navy-950)\n"));
    }
}
