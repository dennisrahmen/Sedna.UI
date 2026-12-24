using System.Text.RegularExpressions;

namespace Sedna.UI.Tests.Branding;

/// <summary>
/// What <see cref="SednaUiBrand.ToCss"/> emits: the eight main colours only, one block for the default
/// theme at bare <c>:root</c>, one <c>[data-theme="…"]</c> block per additional theme, and
/// nothing else — no selectors, no ramp, no semantic roles.
/// </summary>
public class SednaUiBrandTests
{
    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);

    [Fact]
    public void The_default_theme_is_emitted_at_bare_root()
    {
        var options = new SednaUiOptions();
        var css = SednaUiBrand.ToCss(options);

        Assert.StartsWith(":root{", css, StringComparison.Ordinal);
        Assert.Contains("--brand:#ff6b4a;", css, StringComparison.Ordinal);
        Assert.Contains("--base:#0f172a;", css, StringComparison.Ordinal);
        Assert.Contains("--white:#ffffff;", css, StringComparison.Ordinal);
        Assert.Contains("--black:#000000;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void An_additional_theme_is_emitted_at_its_own_attribute_selector()
    {
        var forest = new SednaTheme("forest", SednaColours.Sedna);
        var options = new SednaUiOptions { Themes = [SednaTheme.Sedna, forest], Default = "sedna" };

        var css = SednaUiBrand.ToCss(options);

        Assert.Contains("[data-theme=\"forest\"]{", css, StringComparison.Ordinal);
        // The default theme's own name gets no attribute block — it is already the bare :root.
        Assert.DoesNotContain("[data-theme=\"sedna\"]", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_main_colours_are_emitted_and_no_ramp_or_role()
    {
        var css = SednaUiBrand.ToCss(new SednaUiOptions());

        // The stylesheet works every ramp step and role out of the main colours, so a theme that
        // sets them needs none of it repeated here — and a ramp step written here would stand
        // against a main colour an app sets later.
        foreach (var main in new[] { "--base", "--brand", "--accent", "--info", "--go", "--warn", "--danger", "--secret" })
            Assert.Contains(main + ":#", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--coral-", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--brand-solid:", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--bg:", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_rule_declares_only_custom_properties()
    {
        // The emitted CSS parses into rules that are nothing but `--x: value;` declarations —
        // no nested selector, no non-custom property, no stray text.
        var css = SednaUiBrand.ToCss(new SednaUiOptions
        {
            Themes = [SednaTheme.Sedna, new SednaTheme("forest", SednaColours.Sedna)],
            Default = "sedna",
        });

        var rules = Rule.Matches(css);
        Assert.True(rules.Count == 2, $"Expected exactly 2 rules (:root and one extra theme), found {rules.Count}.");

        foreach (Match rule in rules)
        {
            var body = rule.Groups["body"].Value;
            var declarations = body.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var declaration in declarations)
            {
                Assert.True(Regex.IsMatch(declaration + ";", @"^--[a-z0-9-]+\s*:\s*[^;]+;$"),
                    $"\"{declaration}\" in {rule.Groups["selector"].Value} is not a bare custom-property declaration.");
            }
        }
    }

    [Fact]
    public void Rejects_a_default_that_names_no_registered_theme()
    {
        var options = new SednaUiOptions { Default = "does-not-exist" };
        Assert.Throws<InvalidOperationException>(() => SednaUiBrand.ToCss(options));
    }

    [Fact]
    public void Rejects_an_empty_theme_list()
    {
        var options = new SednaUiOptions { Themes = [] };
        Assert.Throws<InvalidOperationException>(() => SednaUiBrand.ToCss(options));
    }

    [Fact]
    public void Rejects_a_null_options() =>
        Assert.Throws<ArgumentNullException>(() => SednaUiBrand.ToCss(null!));
}
