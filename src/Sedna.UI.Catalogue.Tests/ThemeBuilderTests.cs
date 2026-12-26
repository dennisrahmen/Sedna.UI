using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Catalogue.Theming;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// <c>/theme-builder</c>: the tokens it offers, the <c>brand.css</c> it generates, the checks it
/// measures, and the page that shows them.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class ThemeBuilderTests(CatalogueAppFixture app)
{
    private static readonly Regex Declared = new(@"(?:^|[{;])\s*(--[\w-]+)\s*:", RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Lazy<ThemeTokens> LazyLibrary =
        new(() => ThemeTokens.From(JsonDocument.Parse(File.ReadAllText(Assets.TokensPath))));

    private static ThemeTokens Library => LazyLibrary.Value;

    private static readonly Dictionary<string, string> None = new(StringComparer.Ordinal);

    private static HashSet<string> Names(string css) =>
        Declared.Matches(Assets.StripComments(css)).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    private static ThemeResult Build(
        MainColours? mains = null, Dictionary<string, string>? dark = null, Dictionary<string, string>? light = null) =>
        BrandCssBuilder.Build(Library, mains ?? BrandCssBuilder.Choose(None), dark ?? None, light ?? None);

    private static MainColours Mains(params (string Token, string Hex)[] given) =>
        BrandCssBuilder.Choose(given.ToDictionary(g => g.Token, g => g.Hex, StringComparer.Ordinal));

    private static Dictionary<string, string> Set(params (string Name, string Value)[] values) =>
        values.ToDictionary(v => v.Name, v => v.Value, StringComparer.Ordinal);

    private static Dictionary<string, string> Block(string selector)
    {
        using var export = JsonDocument.Parse(File.ReadAllText(Assets.TokensPath));
        return export.RootElement.GetProperty("blocks").EnumerateArray()
            .Where(b => b.GetProperty("media").ValueKind == JsonValueKind.Null && b.GetProperty("selector").GetString() == selector)
            .SelectMany(b => b.GetProperty("tokens").EnumerateObject())
            .ToDictionary(t => t.Name, t => t.Value.GetString()!, StringComparer.Ordinal);
    }

    // ── The tokens it offers ───────────────────────────────────────────────

    [Fact]
    public void Every_token_at_root_is_offered_unless_the_device_or_the_app_sets_it()
    {
        var root = Block(":root");
        Assert.NotEmpty(root);

        foreach (var (name, value) in root)
        {
            var leftOut = value.Trim() == "initial" || value.Contains("env(", StringComparison.Ordinal);
            Assert.True(leftOut != Library.ByName.ContainsKey(name),
                leftOut ? $"{name} ({value}) is offered, but nothing an app writes sets it."
                        : $"{name} is declared at :root and the theme builder does not offer it.");
        }

        Assert.DoesNotContain("--level", Library.ByName.Keys);
        Assert.DoesNotContain("--safe-block-start", Library.ByName.Keys);
    }

    [Fact]
    public void Each_token_carries_the_librarys_dark_and_light_values()
    {
        var root = Block(":root");
        var light = Block(ThemeTokens.LightSelector);
        Assert.NotEmpty(light);

        foreach (var token in Library.ByName.Values)
        {
            Assert.Equal(root[token.Name], token.Dark);
            Assert.Equal(light.GetValueOrDefault(token.Name), token.Light);
        }

        Assert.Equal("var(--slate-900)", Library.ByName["--bg"].Dark);
        Assert.Equal("var(--slate-50)", Library.ByName["--bg"].Light);
    }

    [Fact]
    public void The_groups_are_the_token_pages_and_every_one_is_placed()
    {
        // TokenPageTests holds TokenGroups to the export, so nothing should fall through.
        Assert.DoesNotContain(Library.Groups, g => g.Name == ThemeTokens.Ungrouped);
        Assert.All(Library.Groups, g => Assert.Contains(TokenGroups.All, t => t.Name == g.Name));
        Assert.Equal(Library.ByName.Count, Library.Groups.Sum(g => g.Tokens.Count));
        Assert.Equal(Library.Groups.Count, Library.Groups.Select(g => g.Slug).Distinct().Count());

        // Sections in order: roles, then the sizes, then the palette.
        var sections = Library.Groups.Select(g => g.Section).Distinct().ToList();
        Assert.Equal(ThemeTokens.Sections, sections);
    }

    [Theory]
    [InlineData("--brand-solid", "Colour", "Role")]
    [InlineData("--brand", "Colour", "Palette")]
    [InlineData("--brand-tint", "Colour", "Role")]
    [InlineData("--coral-600", "Colour", "Palette")]
    [InlineData("--slate-900", "Colour", "Palette")]
    [InlineData("--radius-control", "Value", "Role")]
    [InlineData("--font-sans", "Value", "Role")]
    [InlineData("--motion-fast", "Value", "Role")]
    [InlineData("--shadow-modal", "Value", "Role")]
    [InlineData("--control-height", "Value", "Role")]
    public void A_token_is_offered_as_what_it_is(string name, string kind, string tier)
    {
        var token = Library.ByName[name];
        Assert.Equal(kind, token.Kind.ToString());
        Assert.Equal(tier, token.Tier.ToString());
    }

    [Fact]
    public void The_resolver_follows_the_stylesheets_own_forms()
    {
        // var() through the palette, and a color-mix with transparent keeps its alpha.
        Assert.Equal("#d24409", Library.DarkColours["--brand-solid"].Hex);
        Assert.Equal("#ff6b4a", Library.DarkColours["--brand"].Hex);
        Assert.Equal("#0f172a", Library.DarkColours["--bg"].Hex);
        Assert.Equal("#f8fafc", Library.LightColours["--bg"].Hex);
        var divider = Library.DarkColours["--divider"];
        Assert.InRange(divider.A, 0.059, 0.061);

        var mixed = CssColour.Resolve("color-mix(in srgb, #ff0000 50%, #0000ff)", new Dictionary<string, string>())!.Value;
        Assert.Equal("#800080", mixed.Hex);
        Assert.Equal("#f4a6bc", CssColour.Resolve("rgb(244, 166, 188)", new Dictionary<string, string>())!.Value.Hex);
        Assert.Null(CssColour.Resolve("currentColor", new Dictionary<string, string>()));
    }

    [Fact]
    public void Every_value_the_library_writes_is_within_the_length_a_token_takes()
    {
        Assert.All(Library.DarkDefaults.Concat(Library.LightDefaults), t =>
            Assert.True(t.Value.Length * 2 < BrandCssBuilder.MaxValueLength, $"{t.Key} is {t.Value.Length} characters."));
        Assert.All(Library.ByName.Values, t => Assert.Null(BrandCssBuilder.Refuse(t.Dark)));
    }

    [Fact]
    public void A_value_over_the_length_a_token_takes_is_refused_in_words()
    {
        Assert.Null(BrandCssBuilder.Refuse(new string('a', BrandCssBuilder.MaxValueLength)));
        var problem = BrandCssBuilder.Refuse(new string('a', BrandCssBuilder.MaxValueLength + 1));
        Assert.Contains(BrandCssBuilder.MaxValueLength.ToString(CultureInfo.InvariantCulture), problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_that_reads_many_others_is_measured_up_to_a_bound()
    {
        static string Repeat(string text, int times) => string.Concat(Enumerable.Repeat(text, times));

        // Three steps of ninety: far past the bound, and small enough to finish without one.
        var steps = Set(("--a", "x"), ("--b", Repeat("var(--a)", 90)), ("--c", Repeat("var(--b)", 90)), ("--d", Repeat("var(--c)", 90)));
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(CssColour.Resolve("var(--d)", steps));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 4 * 1024 * 1024);

        // A chain within it still resolves.
        Assert.Equal("#ff0000", CssColour.Resolve("var(--two)", Set(("--one", "#ff0000"), ("--two", "var(--one)")))!.Value.Hex);
    }

    [Theory]
    [InlineData("color(from ", "#ff0000", " srgb r g b)")]
    [InlineData("color-mix(in srgb, ", "#ff0000", ", #ff0000)")]
    [InlineData("oklch(from ", "#ff0000", " l c h)")]
    [InlineData("color(srgb ", "1", " 0 0)", "(", ")")]
    [InlineData("color(srgb ", "1", " 0 0)", "--", "")]
    public void Functions_are_read_to_a_bounded_depth(string open, string core, string close, string? innerOpen = null, string innerClose = "")
    {
        string Nested(int depth) => innerOpen is null
            ? string.Concat(Enumerable.Repeat(open, depth)) + core + string.Concat(Enumerable.Repeat(close, depth))
            : open + string.Concat(Enumerable.Repeat(innerOpen, depth)) + core + string.Concat(Enumerable.Repeat(innerClose, depth)) + close;

        Assert.Equal("#ff0000", CssColour.Resolve(Nested(10), None)!.Value.Hex);
        Assert.Null(CssColour.Resolve(Nested(CssColour.MaxDepth + 10), None));
    }

    // ── What it generates ──────────────────────────────────────────────────

    [Fact]
    public void Nothing_changed_writes_no_declaration_and_every_check_passes()
    {
        var result = Build();

        Assert.Equal(0, result.Changed);
        Assert.Empty(Names(result.Css));
        Assert.NotEmpty(result.Checks);
        Assert.NotEmpty(result.HueChecks);
        Assert.All(result.Checks, c =>
        {
            Assert.True(c.Dark.Ratio is not null && c.Light.Ratio is not null, $"{c.Title} was not measured.");
            Assert.True(c.Passes, $"{c.Title}: {c.Dark.RatioText} dark, {c.Light.RatioText} light, needs {c.FloorText}");
        });
        Assert.All(result.HueChecks, c => Assert.True(c.Passes, $"Brand against {c.Family}: {c.DistanceText}"));
        Assert.Equal([2, 3, 4, 5, 6], result.SeriesChecks.Select(c => c.Series));
        Assert.All(result.SeriesChecks, c => Assert.True(c.Passes, $"Brand against series {c.Series}: {c.Dark.DistanceText} dark, {c.Light.DistanceText} light"));
    }

    [Fact]
    public void A_teal_brand_is_told_which_series_it_meets_and_the_documented_colours_settle_it()
    {
        var teal = Mains(("--brand", "#0f8a7e"));
        Assert.Contains(Build(teal).SeriesChecks, c => !c.Passes && c.Series is 2 or 4);

        var moved = Build(teal, dark: Set(("--viz-2", "#da6c1e"), ("--viz-4", "#2fefbe")), light: Set(("--viz-2", "#da6c1e"), ("--viz-4", "#033816")));
        Assert.All(moved.SeriesChecks, c => Assert.True(c.Passes, $"Series {c.Series}: {c.Dark.DistanceText} dark, {c.Light.DistanceText} light"));
    }

    [Fact]
    public void Only_a_changed_token_is_written()
    {
        var result = Build(dark: Set(("--radius-control", "10px")));

        Assert.Equal(["--radius-control"], Names(result.Css));
        Assert.Contains("--radius-control: 10px;", result.Css, StringComparison.Ordinal);
        Assert.Equal(1, result.Changed);

        // The library's own value, however it is spaced, is no change.
        Assert.Empty(Names(Build(dark: Set(("--radius-control", " 5px "))).Css));
        Assert.Empty(Names(Build(dark: Set(("--brand-solid", "VAR(--coral-600)"))).Css));
    }

    [Fact]
    public void A_dark_value_restates_the_librarys_light_value_where_it_has_one()
    {
        // --bg has a light value: a bare :root --bg would otherwise win in light too.
        var bg = Build(dark: Set(("--bg", "#101010")));
        Assert.Equal([new("--bg", "#101010")], bg.Root);
        Assert.Equal([new("--bg", "var(--slate-50)")], bg.Light);
        Assert.Contains("    :root[data-variant=\"light\"]:not([data-contrast=\"more\"]),\n    :root:not([data-contrast=\"more\"]) [data-variant=\"light\"] {\n        --bg: var(--slate-50);", bg.Css, StringComparison.Ordinal);
        Assert.Equal("#f8fafc", bg.LightColours["--bg"].Hex);

        // --brand-solid has none, so light follows the dark value and no light block is written.
        var brand = Build(dark: Set(("--brand-solid", "#123456")));
        Assert.Empty(brand.Light);
        Assert.Equal("#123456", brand.LightColours["--brand-solid"].Hex);
        Assert.DoesNotContain("[data-variant=\"light\"]", brand.Css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_variant_sensitive_value_is_written_for_a_subtree_that_names_its_variant()
    {
        // --brand-text differs by variant, so a subtree that names the dark variant redeclares it
        // and would drop the app's value unless the scope is in the selector.
        var result = Build(dark: Set(("--brand-text", "#ff9b93"), ("--radius-control", "10px")));

        Assert.True(Library.Sensitive.Contains("--brand-text"));
        Assert.Contains("    :root:not([data-contrast=\"more\"]),\n    :root:not([data-contrast=\"more\"]) :where([data-variant=\"dark\"]) {\n        --brand-text: #ff9b93;\n    }", result.Css, StringComparison.Ordinal);

        // A token that is the same in both variants is inherited, and needs only :root.
        Assert.False(Library.Sensitive.Contains("--radius-control"));
        Assert.Contains("\n:root {\n    --radius-control: 10px;\n}", result.Css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_main_colour_is_written_once_at_root_for_every_variant_and_subtree()
    {
        var result = Build(Mains(("--brand", "#16a34a")));
        var scoped = result.Css.IndexOf(":root :where", StringComparison.Ordinal);
        var main = result.Css.IndexOf("--brand: #16a34a", StringComparison.Ordinal);
        Assert.True(main >= 0);
        Assert.True(scoped < 0 || main < scoped, "A main colour is not variant-sensitive and belongs in the plain :root block.");
        Assert.DoesNotContain("--coral-", result.Css, StringComparison.Ordinal);
    }

    [Fact]
    public void The_sensitive_set_is_what_the_stylesheets_scoped_block_declares()
    {
        // The library's own scoped block (01-tokens.css) and the builder's idea of which tokens
        // differ by variant are computed twice, from the shipped stylesheet and from the export.
        var css = Assets.StripComments(Assets.Css);
        var start = css.IndexOf(":root :where([data-variant]),\n:root {", StringComparison.Ordinal);
        if (start < 0) start = css.IndexOf(":root :where([data-variant]), :root {", StringComparison.Ordinal);
        Assert.True(start >= 0, "The library's scoped token block was not found.");
        var body = css[css.IndexOf('{', start)..css.IndexOf('}', start)];
        var declared = Declared.Matches(body).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

        var extra = declared.Where(n => !Library.Sensitive.Contains(n)).ToList();
        var missing = Library.Sensitive.Where(n => Library.DarkDefaults.ContainsKey(n) && !declared.Contains(n)).ToList();
        Assert.True(extra.Count == 0, "In the scoped block, not sensitive: " + string.Join(", ", extra));
        Assert.True(missing.Count == 0, "Sensitive, not in the scoped block: " + string.Join(", ", missing));
    }

    [Fact]
    public void A_colour_stands_aside_in_forced_colours_and_in_high_contrast_and_a_value_that_is_no_colour_does_not()
    {
        var css = Build(dark: Set(("--brand-text", "#ff9b93"), ("--radius-control", "10px")), light: Set(("--accent-text", "#004466"))).Css;
        var firstMedia = css.IndexOf("@media", StringComparison.Ordinal);

        // A radius is the app's whatever the reader's system does: outside every wrapper.
        Assert.True(css.IndexOf("--radius-control: 10px", StringComparison.Ordinal) is var radius && radius >= 0 && radius < firstMedia,
            "A token that is no colour is inside a wrapper.");

        // Every colour is inside the two blocks: not forced, and not in high contrast — the setting inside the app
        // (data-contrast="more"), and the system's unless the app set data-contrast="off".
        var notSystem = css.IndexOf("@media (forced-colors: none) and (not (prefers-contrast: more)) {", StringComparison.Ordinal);
        var system = css.IndexOf("@media (forced-colors: none) and (prefers-contrast: more) {", StringComparison.Ordinal);
        Assert.True(notSystem >= 0 && system > notSystem, "The two wrappers are missing.");
        var first = css[notSystem..system];
        var second = css[system..];
        foreach (var colour in new[] { "--brand-text: #ff9b93;", "--accent-text: #004466;" })
        {
            Assert.Contains(colour, first, StringComparison.Ordinal);
            Assert.Contains(colour, second, StringComparison.Ordinal);
            Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(css, System.Text.RegularExpressions.Regex.Escape(colour)).Count);
        }
        Assert.Contains(":not([data-contrast=\"more\"])", first, StringComparison.Ordinal);
        Assert.DoesNotContain("[data-contrast=\"off\"]", first, StringComparison.Ordinal);
        Assert.Contains("[data-contrast=\"off\"]", second, StringComparison.Ordinal);
        Assert.DoesNotContain("!important", css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_main_colour_is_written_plain_so_it_applies_in_every_mode()
    {
        var css = Build(Mains(("--brand", "#16a34a")), dark: Set(("--brand-text", "#ff9b93"))).Css;

        Assert.Contains("\n:root {\n    --brand: #16a34a;\n}", css, StringComparison.Ordinal);
        // Written once: not again inside the wrappers that stand aside for high contrast.
        Assert.Single(Regex.Matches(css, @"--brand: #16a34a;"));
    }

    [Fact]
    public void A_light_value_alone_is_written_for_light_alone()
    {
        var result = Build(light: Set(("--accent-text", "#004466")));

        Assert.Empty(result.Root);
        Assert.Equal([new("--accent-text", "#004466")], result.Light);
        Assert.Equal("#59c3ff", result.DarkColours["--accent-text"].Hex);
        Assert.Equal("#004466", result.LightColours["--accent-text"].Hex);

        // The library's own light value is no change.
        Assert.Empty(Build(light: Set(("--accent-text", "var(--orbit-700)"))).Light);
    }

    [Theory]
    [InlineData("#16a34a", null, null)]
    [InlineData("#2563eb", "#0ea5b7", null)]
    [InlineData("#7c3aed", "#f59e0b", "#18181b")]
    public void The_generated_css_sets_only_tokens_the_library_declares(string brand, string? accent, string? canvas)
    {
        var dark = Set(("--radius-surface", "12px"), ("--fg", "#ffffff"));
        var light = Set(("--fg", "#000000"));
        var mains = new List<(string, string)> { ("--brand", brand) };
        if (accent is not null) mains.Add(("--accent", accent));
        if (canvas is not null) mains.Add(("--base", canvas));
        var generated = Names(Build(Mains([.. mains]), dark, light).Css);
        var library = Names(Assets.Css);

        Assert.NotEmpty(generated);
        var unknown = generated.Except(library).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.True(unknown.Count == 0, "The generated brand.css sets tokens the library does not declare: " + string.Join(", ", unknown));
    }

    [Fact]
    public void A_main_colour_is_all_the_css_holds_and_every_family_follows_it()
    {
        // Every family, set to a colour of its own: the CSS is the eight (and the sixth series)
        // main colours and nothing else, and what the builder reads back follows each of them.
        var chosen = new[]
        {
            ("--base", "#18181b"), ("--brand", "#16a34a"), ("--accent", "#0ea5b7"), ("--info", "#3b82f6"),
            ("--go", "#0d9488"), ("--warn", "#eab308"), ("--danger", "#dc2626"), ("--secret", "#c026d3"),
            ("--indigo", "#6366f1"),
        };
        var result = Build(Mains(chosen));

        Assert.Equal(chosen.Select(c => c.Item1).Order(StringComparer.Ordinal), Names(result.Css).Order(StringComparer.Ordinal));
        foreach (var (token, hex) in chosen)
            Assert.Contains($"{token}: {hex};", result.Css, StringComparison.Ordinal);

        // A family's roles moved with its colour.
        Assert.NotEqual(Library.DarkColours["--go-fg"].Hex, result.DarkColours["--go-fg"].Hex);
        Assert.NotEqual(Library.DarkColours["--warn-solid"].Hex, result.DarkColours["--warn-solid"].Hex);
        Assert.NotEqual(Library.DarkColours["--danger-solid"].Hex, result.DarkColours["--danger-solid"].Hex);
        Assert.NotEqual(Library.DarkColours["--info-fg"].Hex, result.DarkColours["--info-fg"].Hex);
        Assert.NotEqual(Library.DarkColours["--secret-fg"].Hex, result.DarkColours["--secret-fg"].Hex);
        Assert.NotEqual(Library.DarkColours["--accent-text"].Hex, result.DarkColours["--accent-text"].Hex);
        Assert.NotEqual(Library.DarkColours["--bg"].Hex, result.DarkColours["--bg"].Hex);
    }

    [Fact]
    public void Every_pair_it_shows_passes_in_both_variants_for_random_main_colours()
    {
        // The builder's own claim: whatever the eight colours are, the pairs it measures hold in the
        // dark variant and in the light one. The hue checks are the person's to read, not a floor.
        var random = new Random(20261202);
        string Colour() => $"#{random.Next(0x1000000):x6}";
        var tokens = BrandCssBuilder.Mains.Select(m => m.Token).ToList();

        for (var i = 0; i < 60; i++)
        {
            var given = tokens.Select(token => (token, Colour())).ToArray();
            var result = Build(Mains(given));
            foreach (var check in result.Checks)
            {
                Assert.True(check.Dark.Ratio is not null && check.Light.Ratio is not null,
                    $"{check.Title} was not measured for {string.Join(" ", given.Select(g => g.Item2))}.");
                Assert.True(check.Passes,
                    $"{check.Title}: {check.Dark.RatioText} dark, {check.Light.RatioText} light, needs {check.FloorText}, "
                    + $"for {string.Join(" ", given.Select(g => g.token + " " + g.Item2))}.");
            }
        }
    }

    [Fact]
    public void A_different_brand_colour_gives_a_different_brand_css()
    {
        var green = Mains(("--brand", "#16a34a"));
        var result = Build(green);

        Assert.Null(green.Problem);
        Assert.Equal(["--brand"], Names(result.Css));
        Assert.Contains("brand #16a34a", result.Css, StringComparison.Ordinal);
        // The step the fill takes carries white text, as the built-in themes' does, and the brand
        // colour itself is the one the person gave.
        Assert.True(Colour.Contrast("#ffffff", result.DarkColours["--brand-solid"].Hex) >= 4.5);
        Assert.Equal("#16a34a", result.DarkColours["--brand-soft"].Hex);
        // The accent and the base are left alone until they are asked for.
        Assert.DoesNotContain("--accent", result.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("--base", result.Css, StringComparison.Ordinal);
        Assert.Contains("--accent: #0ea5b7", Build(Mains(("--brand", "#16a34a"), ("--accent", "#0ea5b7"))).Css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_base_colour_works_out_the_neutral_ramp()
    {
        var start = Mains(("--base", "#18181b"));
        var result = Build(start);

        Assert.Null(start.Problem);
        Assert.Equal(["--base"], Names(result.Css));
        Assert.Equal("#18181b", result.DarkColours["--bg"].Hex);
        // The light variant comes from the same ramp.
        Assert.Equal(SednaRamp.Surface("#18181b")[50], result.LightColours["--bg"].Hex);
    }

    [Fact]
    public void Sedna_red_and_orbit_blue_change_nothing()
    {
        var sedna = Mains(("--brand", "#ff6b4a"), ("--accent", "#59c3ff"), ("--base", "#0f172a"));

        Assert.Empty(sedna.Chosen);
        Assert.Equal(0, Build(sedna).Changed);
        Assert.Equal(SednaTheme.Sedna.Palette.Coral[600], Library.DarkColours["--coral-600"].Hex, ignoreCase: true);
    }

    [Fact]
    public void A_value_that_is_no_colour_is_refused_and_said_so()
    {
        var result = Mains(("--brand", "coral"));

        Assert.Empty(result.Chosen);
        Assert.NotNull(result.Problem);
    }

    [Theory]
    [InlineData("red; } body { display: none")]
    [InlineData("</style><script>")]
    [InlineData("#fff !important")]
    [InlineData("  ")]
    public void A_value_that_would_escape_its_declaration_is_refused(string value) =>
        Assert.NotNull(BrandCssBuilder.Refuse(value));

    // ── What it measures ───────────────────────────────────────────────────

    [Fact]
    public void A_brand_that_lands_on_a_semantic_family_fails_the_hue_check()
    {
        // Crimson, the danger family's own hue: brand and danger would read as one.
        var result = Build(Mains(("--brand", "#c72268")));

        Assert.Contains(result.HueChecks, c => !c.Passes && c.Family == "danger");
    }

    [Fact]
    public void Text_moved_onto_its_own_background_fails_in_that_variant_only()
    {
        var result = Build(dark: Set(("--fg", "var(--slate-900)")), light: Set(("--fg", "var(--slate-950)")));
        var body = result.Checks.Single(c => c.Title == "Body text on the page");

        Assert.False(body.PassesIn(body.Dark));
        Assert.Equal(1.0, body.Dark.Ratio!.Value, 2);
        Assert.True(body.PassesIn(body.Light));
        Assert.False(body.Passes);
        Assert.False(string.IsNullOrWhiteSpace(body.Fix));
    }

    [Fact]
    public void A_light_fill_set_by_hand_fails_the_label_on_the_filled_button()
    {
        // --brand-solid at coral 500, the mistake docs/BRANDING.md §3.1 warns against: white on it is
        // 2.82:1, and the label no longer follows because the ink is worked out from the fill it is
        // given — so the pair holds, and the fix is for the fill to be what the label is not.
        var result = Build(dark: Set(("--brand-solid", "var(--coral-500)"), ("--on-solid", "var(--white)")));
        var label = result.Checks.Single(c => c.Title == "Label on a filled brand button");

        Assert.False(label.Passes);
        Assert.InRange(label.Dark.Ratio!.Value, 2.7, 2.9);
    }

    [Fact]
    public void A_tint_is_measured_over_the_page_it_sits_on()
    {
        // An opaque, mid-strength go tint takes its text below 4.5:1.
        var result = Build(dark: Set(("--go-bg", "var(--green-700)")));
        var tint = result.Checks.Single(c => c.Title == "Go text on its tint");

        Assert.Equal(Library.DarkColours["--green-700"].Hex, tint.Dark.Background!.Value.Hex);
        Assert.False(tint.PassesIn(tint.Dark));
    }

    // ── The page ───────────────────────────────────────────────────────────

    [Fact]
    public async Task The_page_renders_the_editor_the_checks_and_the_brand_css_it_applies()
    {
        var html = await app.Client.GetStringAsync("/theme-builder");

        // Applied to the page, and printed for copying: the same text in both places.
        Assert.Matches(new Regex(@"<style(?: nonce=""[^""]*"")?>/\* brand.css: the Sedna.UI theme builder[^<]*</style>"), html);
        Assert.Contains("id=\"theme-css\"", html, StringComparison.Ordinal);
        Assert.Contains("data-copy-target", html, StringComparison.Ordinal);
        Assert.Contains("type=\"color\"", html, StringComparison.Ordinal);

        // The brand group is open, with a dark and a light field for --brand.
        Assert.Contains("data-token=\"--brand-solid\" data-token-variant=\"dark\"", html, StringComparison.Ordinal);
        Assert.Contains("data-token=\"--brand-solid\" data-token-variant=\"light\"", html, StringComparison.Ordinal);
        // Every main colour has a picker.
        foreach (var main in BrandCssBuilder.Mains)
            Assert.Contains($"id=\"theme-main-{main.Token[2..]}\"", html, StringComparison.Ordinal);
        // Every group is in the picker.
        foreach (var group in Library.Groups)
            Assert.Contains($"value=\"{group.Slug}\"", html, StringComparison.Ordinal);

        Assert.Contains("Body text on the page", html, StringComparison.Ordinal);
        Assert.Contains("class=\"cat-pair-sample\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tr--danger", html, StringComparison.Ordinal);
    }
}
