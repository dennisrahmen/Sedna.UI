using System.Globalization;
using Microsoft.Playwright;
using Sedna.UI.Catalogue.Theming;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// An app sets one main colour per family and every shade, text colour, edge, tint and ring follows,
/// readable, in every theme variant, colour-vision setting and contrast mode. The browser works the
/// stylesheet's relative-colour formulas out for random main colours, and what it paints is held to
/// the C# solver and to every documented pair's floor.
/// </summary>
public class ColourFormulaTests : ScriptTestBase
{
    private static readonly string[] Families =
        ["--base", "--brand", "--accent", "--info", "--go", "--warn", "--danger", "--secret", "--indigo"];

    /// <summary>What the browser paints for a token, over an opaque ground, in 8-bit sRGB.</summary>
    private const string Paint = """
        ([mains, state, pairs, tokens]) => {
          const root = document.documentElement;
          for (const [n, v] of Object.entries(mains)) root.style.setProperty(n, v);
          root.setAttribute('data-variant', state.variant);
          if (state.cvd) root.setAttribute('data-cvd', '1'); else root.removeAttribute('data-cvd');
          if (state.contrast) root.setAttribute('data-contrast', 'more'); else root.removeAttribute('data-contrast');

          const probe = document.getElementById('probe');
          const canvas = document.createElement('canvas');
          canvas.width = canvas.height = 1;
          const ctx = canvas.getContext('2d', { willReadFrequently: true });
          const colour = n => { probe.style.color = ''; probe.style.color = 'var(' + n + ')'; return getComputedStyle(probe).color; };
          const lay = (css) => { ctx.fillStyle = css; ctx.fillRect(0, 0, 1, 1); const d = ctx.getImageData(0, 0, 1, 1).data; return [d[0], d[1], d[2]]; };
          const clear = () => { ctx.fillStyle = '#000'; ctx.globalCompositeOperation = 'copy'; ctx.fillRect(0, 0, 1, 1); ctx.globalCompositeOperation = 'source-over'; };

          const pair = (fg, bg, under) => {
            clear(); lay(colour(under));
            const ground = lay(colour(bg));
            const ink = lay(colour(fg));
            return { ground, ink };
          };
          const out = { pairs: pairs.map(p => pair(p[0], p[1], p[2])), tokens: {} };
          for (const n of tokens) { clear(); out.tokens[n] = lay(colour(n)); }
          return out;
        }
        """;

    private static double Linear(int channel)
    {
        var c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static double Luminance(int[] rgb) => 0.2126 * Linear(rgb[0]) + 0.7152 * Linear(rgb[1]) + 0.0722 * Linear(rgb[2]);

    private static double Contrast(int[] a, int[] b)
    {
        var (hi, lo) = Luminance(a) > Luminance(b) ? (Luminance(a), Luminance(b)) : (Luminance(b), Luminance(a));
        return (hi + 0.05) / (lo + 0.05);
    }

    /// <summary>Colours that are not a plain sRGB hex: outside the gamut, wide-gamut, grey, black and white.</summary>
    private static readonly string[] Extremes =
    [
        "color(srgb 1.2 -0.1 0.3)", "oklch(0.7 0.4 30)", "oklch(0.95 0.3 110)", "color(display-p3 0 1 0)",
        "#bcbcbc", "#000000", "#ffffff", "#ff0000", "#00ff00", "#0000ff", "rgb(300 -20 40)",
    ];

    private static Dictionary<string, string> RandomMains(Random random) =>
        Families.ToDictionary(f => f, _ => random.Next(4) == 0 ? Extremes[random.Next(Extremes.Length)] : $"#{random.Next(0x1000000):x6}", StringComparer.Ordinal);

    private static SednaColours ColoursOf(Dictionary<string, string> m) => new()
    {
        Base = m["--base"], Brand = m["--brand"], Accent = m["--accent"], Info = m["--info"], Go = m["--go"],
        Warn = m["--warn"], Danger = m["--danger"], Secret = m["--secret"], Indigo = m["--indigo"],
    };

    private static readonly Dictionary<string, Func<SednaPalette, SednaRamp>> Ramps = new()
    {
        ["slate"] = p => p.Slate, ["coral"] = p => p.Coral, ["orbit"] = p => p.Orbit, ["sky"] = p => p.Sky,
        ["green"] = p => p.Green, ["amber"] = p => p.Amber, ["crimson"] = p => p.Crimson,
        ["violet"] = p => p.Violet, ["indigo"] = p => p.Indigo,
    };

    private static readonly string[] Saturated =
        ["#ec2427", "#e30613", "#ff8800", "#ffcc00", "#22c55e", "#0057ff", "#7a00ff", "#e6007e", "#000000", "#808080"];

    /// <summary>What a reader sees a brand fill in, in each variant and contrast mode: the brand's own hue.</summary>
    [Theory]
    [MemberData(nameof(States))]
    public async Task A_saturated_brand_keeps_its_hue_in_every_filled_role(string variant, bool cvd, bool contrast)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i>");
        var roles = new[] { "--brand-solid", "--brand-hover", "--brand-active", "--on-solid" };
        var failures = new List<string>();

        foreach (var brand in Saturated.Where(c => c is not ("#000000" or "#808080")))
        {
            var read = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[]
                { new Dictionary<string, string> { ["--brand"] = brand }, new { variant, cvd, contrast }, Array.Empty<string[]>(), roles });
            int[] Of(string role) => read.GetProperty("tokens").GetProperty(role).EnumerateArray().Select(e => e.GetInt32()).ToArray();
            static string Hex(int[] c) => $"#{c[0]:x2}{c[1]:x2}{c[2]:x2}";

            foreach (var role in roles.Take(3))
            {
                var shift = Math.Abs(Oklch.FromHex(Hex(Of(role))).H - Oklch.FromHex(brand).H);
                if (Math.Min(shift, 360 - shift) > 1.5) failures.Add($"{role} for {brand} is {Hex(Of(role))}, {shift:0.0} degrees off.");
            }

            if (Contrast(Of("--on-solid"), Of("--brand-solid")) < 4.5) failures.Add($"the label on {brand}'s fill {Hex(Of("--brand-solid"))} is under 4.5:1.");
        }

        Assert.True(failures.Count == 0, $"[{Engine}] {variant}:\n  " + string.Join("\n  ", failures));
    }

    [Fact]
    public async Task The_browser_works_every_ramp_out_as_the_C_sharp_solver_does()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i>");
        var random = new Random(20261202);
        var failures = new List<string>();

        for (var i = 0; i < 40; i++)
        {
            // The saturated brand colours first: their smallest channel leaves the push little room or none.
            var mains = i < Saturated.Length
                ? Families.ToDictionary(f => f, f => Saturated[(i + Array.IndexOf(Families, f)) % Saturated.Length], StringComparer.Ordinal)
                : Families.ToDictionary(f => f, _ => $"#{random.Next(0x1000000):x6}", StringComparer.Ordinal);
            var palette = new SednaPalette(ColoursOf(mains));
            var names = Ramps.SelectMany(r => SednaRamp.StandardSteps.Where(s => r.Key != "slate" || SednaRamp.SurfaceSteps.Contains(s))
                .Select(s => $"--{r.Key}-{s}")).Concat(["--slate-750", "--slate-850", "--slate-925"]).ToArray();
            var read = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[]
                { mains, new { variant = "dark", cvd = false, contrast = false }, Array.Empty<string[]>(), names });

            foreach (var name in names)
            {
                var parts = name[2..].Split('-');
                var expected = Ramps[parts[0]](palette)[int.Parse(parts[1], CultureInfo.InvariantCulture)];
                var rgb = read.GetProperty("tokens").GetProperty(name).EnumerateArray().Select(e => e.GetInt32()).ToArray();
                var want = new[]
                {
                    Convert.ToInt32(expected[1..3], 16), Convert.ToInt32(expected[3..5], 16), Convert.ToInt32(expected[5..7], 16),
                };
                if (rgb.Zip(want).Any(p => Math.Abs(p.First - p.Second) > 2))
                    failures.Add($"{name} for {string.Join(" ", mains.Select(m => m.Key + m.Value))}: browser #{rgb[0]:x2}{rgb[1]:x2}{rgb[2]:x2}, solver {expected}");
            }
        }

        Assert.True(failures.Count == 0,
            $"[{Engine}] the stylesheet's formulas and SednaRamp work a ramp out differently in {failures.Count} places:\n  "
            + string.Join("\n  ", failures.Take(30)));
    }

    public static IEnumerable<object[]> States() =>
        from variant in new[] { "dark", "light" }
        from cvd in new[] { false, true }
        from contrast in new[] { false, true }
        select new object[] { variant, cvd, contrast };

    [Theory]
    [MemberData(nameof(States))]
    public async Task Every_documented_pair_holds_for_random_main_colours(string variant, bool cvd, bool contrast)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i>");
        var random = new Random(20261202 + (variant == "dark" ? 0 : 1) + (cvd ? 10 : 0) + (contrast ? 100 : 0));
        var pairs = ColourPairs.All;
        var wanted = pairs.Select(p => new[] { p.Foreground, p.Background, p.Under }).ToArray();
        var failures = new List<string>();

        for (var i = 0; i < 150; i++)
        {
            var mains = RandomMains(random);
            var read = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[]
                { mains, new { variant, cvd, contrast }, wanted, Array.Empty<string>() });

            var results = read.GetProperty("pairs").EnumerateArray().ToList();
            for (var p = 0; p < pairs.Count; p++)
            {
                var ground = results[p].GetProperty("ground").EnumerateArray().Select(e => e.GetInt32()).ToArray();
                var ink = results[p].GetProperty("ink").EnumerateArray().Select(e => e.GetInt32()).ToArray();
                var ratio = Contrast(ink, ground);

                if (pairs[p].AlternativeForeground is { } alternative)
                {
                    var other = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[]
                        { mains, new { variant, cvd, contrast }, new[] { new[] { alternative, pairs[p].Background, pairs[p].Under } }, Array.Empty<string>() });
                    var alt = other.GetProperty("pairs")[0].GetProperty("ink").EnumerateArray().Select(e => e.GetInt32()).ToArray();
                    ratio = Math.Max(ratio, Contrast(alt, ground));
                }

                if (ratio < pairs[p].Floor)
                    failures.Add($"{pairs[p].Title}: {ratio:0.00}:1, needs {pairs[p].Floor:0.0} — {string.Join(" ", mains.Select(m => m.Key[2..] + m.Value))}");
            }
        }

        Assert.True(failures.Count == 0,
            $"[{Engine}] {variant}{(cvd ? ", colour-blind" : "")}{(contrast ? ", contrast" : "")}: {failures.Count} pairs under their floor for random main colours:\n  "
            + string.Join("\n  ", failures.Take(40)));
    }

    /// <summary>
    /// High contrast keeps an app's main colours, from the app's setting (data-contrast="more") and from the
    /// system's (prefers-contrast: more): its roles are worked out from them, so changing a main colour moves
    /// them, and every documented pair still holds.
    /// </summary>
    [Theory]
    [InlineData("attribute")]
    [InlineData("system")]
    public async Task High_contrast_follows_the_main_colours_and_every_pair_holds(string trigger)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i>");
        if (trigger == "system") await page.EmulateMediaAsync(new() { Contrast = Microsoft.Playwright.Contrast.More });
        var random = new Random(4242);
        var pairs = ColourPairs.All;
        var wanted = pairs.Select(p => new[] { p.Foreground, p.Background, p.Under }).ToArray();
        var failures = new List<string>();

        foreach (var variant in new[] { "dark", "light" })
        {
            var seen = new HashSet<string>();
            for (var i = 0; i < 25; i++)
            {
                var mains = RandomMains(random);
                var state = new { variant, cvd = false, contrast = trigger == "attribute" };
                var read = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[]
                    { mains, state, wanted, new[] { "--brand-text", "--brand-soft", "--go-fg", "--info-fg" } });
                seen.Add(read.GetProperty("tokens").GetProperty("--brand-text").ToString());

                var results = read.GetProperty("pairs").EnumerateArray().ToList();
                for (var p = 0; p < pairs.Count; p++)
                {
                    var ground = results[p].GetProperty("ground").EnumerateArray().Select(e => e.GetInt32()).ToArray();
                    var ink = results[p].GetProperty("ink").EnumerateArray().Select(e => e.GetInt32()).ToArray();
                    var ratio = Contrast(ink, ground);
                    if (pairs[p].AlternativeForeground is { } alternative)
                    {
                        var other = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[]
                            { mains, state, new[] { new[] { alternative, pairs[p].Background, pairs[p].Under } }, Array.Empty<string>() });
                        ratio = Math.Max(ratio, Contrast(other.GetProperty("pairs")[0].GetProperty("ink").EnumerateArray().Select(e => e.GetInt32()).ToArray(), ground));
                    }
                    if (ratio < pairs[p].Floor) failures.Add($"{variant} {pairs[p].Title}: {ratio:0.00}:1");
                }
            }

            Assert.True(seen.Count > 10, $"[{Engine}] {trigger}, {variant}: the main colours did not move high contrast's brand text.");
        }

        Assert.True(failures.Count == 0, $"[{Engine}] high contrast ({trigger}): {failures.Count} pairs under their floor:\n  " + string.Join("\n  ", failures.Take(20)));
    }

    /// <summary>
    /// The colour-blind palette's go is blue so go and danger separate; it is not an app family, so an app's
    /// red accent cannot turn it red beside danger.
    /// </summary>
    [Fact]
    public async Task The_colour_blind_go_does_not_follow_the_apps_accent()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i>");
        var state = new { variant = "dark", cvd = true, contrast = false };
        var names = new[] { "--go-solid", "--go-fg", "--go-hover" };
        var plain = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[] { new Dictionary<string, string>(), state, Array.Empty<string[]>(), names });
        var red = await page.EvaluateAsync<System.Text.Json.JsonElement>(Paint, new object[] { new Dictionary<string, string> { ["--accent"] = "#e11d2f", ["--danger"] = "#e11d2f" }, state, Array.Empty<string[]>(), names });

        foreach (var name in names)
            Assert.Equal(plain.GetProperty("tokens").GetProperty(name).ToString(), red.GetProperty("tokens").GetProperty(name).ToString());
    }

    /// <summary>
    /// The ramps are worked out at :root, so the main colours are set there: a main set on a descendant moves
    /// nothing, and a subtree that names its own variant still follows the ones set on :root.
    /// </summary>
    [Fact]
    public async Task Main_colours_are_set_on_root_and_a_variant_subtree_follows_them()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""<section id="below"><i id="probe"></i></section><section data-variant="light" id="band"><i id="inner"></i></section>""");
        var read = """
            () => {
              const c = (id, n) => { const p = document.getElementById(id); p.style.color = ''; p.style.color = 'var(' + n + ')'; return getComputedStyle(p).color; };
              return [c('probe', '--coral-600'), c('inner', '--coral-600'), c('inner', '--brand-text')];
            }
            """;
        var before = await page.EvaluateAsync<string[]>(read);

        await page.EvaluateAsync<object?>("() => document.getElementById('below').style.setProperty('--brand', '#16a34a')");
        Assert.Equal(before, await page.EvaluateAsync<string[]>(read));   // below :root, nothing moves

        await page.EvaluateAsync<object?>("() => document.documentElement.style.setProperty('--brand', '#16a34a')");
        var after = await page.EvaluateAsync<string[]>(read);
        Assert.NotEqual(before[1], after[1]);                              // the light band follows the root's
        Assert.NotEqual(before[2], after[2]);
    }
}
