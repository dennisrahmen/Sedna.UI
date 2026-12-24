using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// The script's global name, its storage prefix, and the two things it must not do.
/// </summary>
public class ScriptContractTests
{
    [Fact]
    public void The_javascript_global_is_sednaUi()
    {
        var js = File.ReadAllText(Assets.JsPath);
        Assert.Contains("window.sednaUi", js, StringComparison.Ordinal);
        Assert.Contains("configure", js, StringComparison.Ordinal);
    }

    [Fact]
    public void The_boot_script_and_the_main_script_share_a_default_storage_prefix()
    {
        // They read and write the same localStorage keys. If the defaults ever
        // disagree, an app that does not configure a prefix loses its theme on
        // every reload — the boot script would stamp one set of values and the
        // main script another.
        // Comments are stripped first — both files document a `storagePrefix:
        // 'myapp.'` usage example, which would otherwise match before the default.
        var boot = StripJsComments(File.ReadAllText(Assets.BootJsPath));
        var main = StripJsComments(File.ReadAllText(Assets.JsPath));

        var bootPrefix = Regex.Match(boot, @"dataset\.prefix\)\s*\|\|\s*'(?<p>[^']+)'").Groups["p"].Value;
        var mainPrefix = Regex.Match(main, @"storagePrefix:\s*'(?<p>[^']+)'").Groups["p"].Value;

        Assert.False(string.IsNullOrEmpty(bootPrefix), "Could not find the boot script's default prefix.");
        Assert.Equal(bootPrefix, mainPrefix);
    }

    [Fact]
    public void The_two_scripts_and_the_options_agree_on_the_default_theme_name()
    {
        // Three copies of one fact: the boot script's data-theme-default fallback, the main
        // script's config.themeDefault, and SednaUiOptions.Default — which is the theme
        // SednaUiBrand.ToCss emits at bare :root. If they disagree, an app that configures
        // none of them is stamped with a theme name whose palette is not the one at :root,
        // and it happens on the first visit only, where nothing is stored yet.
        var boot = StripJsComments(File.ReadAllText(Assets.BootJsPath));
        var main = StripJsComments(File.ReadAllText(Assets.JsPath));

        var bootTheme = Regex.Match(boot, @"dataset\.themeDefault\)\s*\|\|\s*'(?<t>[^']+)'").Groups["t"].Value;
        var mainTheme = Regex.Match(main, @"themeDefault:\s*'(?<t>[^']+)'").Groups["t"].Value;

        Assert.False(string.IsNullOrEmpty(bootTheme), "Could not find the boot script's default theme name.");
        Assert.Equal(bootTheme, mainTheme);
        Assert.Equal(new SednaUiOptions().Default, bootTheme);
        Assert.Equal(SednaTheme.Sedna.Name, bootTheme);
    }

    [Fact]
    public void The_boot_script_and_the_main_script_both_read_the_variant_key()
    {
        // data-variant is a second stored setting the two scripts must agree about,
        // alongside the prefix: boot.js resolves it before first paint, and
        // settings.js keeps it current afterwards (and both fall back through the
        // same "system" -> prefers-color-scheme path). A typo in either file's key
        // name would have the two silently stop meeting in localStorage.
        var boot = StripJsComments(File.ReadAllText(Assets.BootJsPath));
        var main = StripJsComments(File.ReadAllText(Assets.JsPath));

        Assert.Contains("get('variant')", boot, StringComparison.Ordinal);
        Assert.Contains("key('variant')", main, StringComparison.Ordinal);
    }

    [Fact]
    public void The_boot_script_and_the_main_script_accept_the_same_app_attribute_names()
    {
        // data-app-attrs is read twice: boot.js stamps the attributes before first paint
        // and settings.apply() keeps them in step. A name one accepts and the other
        // rejects would be stamped on load and then never updated, or the reverse.
        var boot = StripJsComments(File.ReadAllText(Assets.BootJsPath));
        var main = StripJsComments(File.ReadAllText(Assets.JsPath));
        const string pattern = "/^[a-z][a-z0-9-]*$/";

        Assert.Contains(pattern, boot, StringComparison.Ordinal);
        Assert.Contains(pattern, main, StringComparison.Ordinal);
        Assert.Contains("'data-app-' + name", boot, StringComparison.Ordinal);
        Assert.Contains("'data-app-' + name", main, StringComparison.Ordinal);
    }

    /// <summary>
    /// Removes JS comments. The line-comment rule skips a <c>//</c> preceded by a
    /// colon so URLs inside string literals survive.
    /// </summary>
    private static string StripJsComments(string js)
    {
        js = Regex.Replace(js, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        return Regex.Replace(js, @"(?<!:)//[^\n]*", string.Empty);
    }

    [Fact]
    public void The_scripts_name_nothing_real()
    {
        // Shapes, not names. The shipped script is served publicly by every app that
        // installs the package and its comments are part of what ships, so an example
        // ticket number in one of them is a customer's record number in somebody else's
        // browser. A literal deny-list would be a published list of the very names it
        // forbids, so what is matched is the FORM of a real record, host or company —
        // see the `No real names` section of the repo's CLAUDE.md for the rest.
        //
        // Read with comments intact, deliberately: a snippet inside one is as published
        // as a line of code — the served copy has none, and the readable copy that ships
        // in the package has all of them.
        foreach (var path in new[] { Assets.JsPath, Assets.Readable("Sedna.UI.js"), Assets.BootJsPath })
        {
            var js = File.ReadAllText(path);
            var found = RealWorldShapes.FoundIn(js);

            Assert.True(found.Count == 0,
                $"{Path.GetFileName(path)} names something real: {string.Join(", ", found)}");
        }
    }

    [Fact]
    public void The_chart_module_draws_svg_from_text_and_names_nothing()
    {
        // The chart draws, and draws only SVG: every element made in its own namespace, every
        // word put in as text, no markup as a string, no colour but a `.series-*` class, and
        // nothing real in the copy that ships with its comments.
        var readable = File.ReadAllText(Assets.Readable("Sedna.UI.chart.js"));
        var code = Regex.Replace(readable, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        code = Regex.Replace(code, @"(?m)(^|\s)//.*$", "$1");

        Assert.DoesNotMatch(@"innerHTML|outerHTML|insertAdjacentHTML|document\.write|DOMParser|createContextualFragment", code);
        Assert.DoesNotMatch(@"\.style\.(?:fill|stroke|color|background)|setAttribute\(\s*'(?:fill|stroke|style)'", code);
        Assert.DoesNotMatch(@"['""`]#[0-9a-fA-F]{3,8}['""`]|\b(?:rgba?|hsla?|oklch|oklab|lab|lch|hwb)\(\s*[\d.]", code);
        // The one HTML element is the measurer: a canvas never put on the page.
        var made = Regex.Matches(code, @"document\.createElement\(\s*'([a-z]+)'").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(["canvas"], made);
        Assert.Contains("createElementNS(SVG_NS", code, StringComparison.Ordinal);
        Assert.Contains("textContent = words", code, StringComparison.Ordinal);

        var found = RealWorldShapes.FoundIn(readable);
        Assert.True(found.Count == 0, $"Sedna.UI.chart.js names something real: {string.Join(", ", found)}");
    }

    [Fact]
    public void The_stylesheet_names_nothing_real()
    {
        // The same shapes for the sheet, which ships and is served publicly too, and
        // whose comments carry markup snippets — a first name used as demo content sat
        // in one of them and reached every installing app.
        var found = RealWorldShapes.FoundIn(File.ReadAllText(Assets.CssPath) + File.ReadAllText(Assets.Readable("Sedna.UI.css")));

        Assert.True(found.Count == 0,
            $"The stylesheet names something real: {string.Join(", ", found)}");
    }

    [Fact]
    public void The_rail_has_one_label_path_which_is_the_tip_engine()
    {
        // The collapsed rail's labels are the hover hint: no CSS flyout draws a second
        // one, and the engine does not skip the sidebar.
        var js = File.ReadAllText(Assets.JsPath);
        Assert.DoesNotContain("el.closest('.sidebar')) return null", js, StringComparison.Ordinal);
        var css = File.ReadAllText(Assets.CssPath);
        Assert.DoesNotContain("attr(data-tip)", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--sedna-rail-tip", css, StringComparison.Ordinal);
    }
}
