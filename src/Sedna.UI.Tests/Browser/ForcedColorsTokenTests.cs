using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Under forced colours every colour a role token holds is the reader's own palette — a system
/// colour or a mix of them — whichever variant, colour-vision setting or contrast the page is in.
/// </summary>
/// <remarks>
/// An element that opts out of forced colours, and every pseudo-element drawn from a token,
/// paints exactly what its tokens say. A token that still ends at a ramp step paints the
/// library's colour over the reader's, on every such element at once.
/// </remarks>
public class ForcedColorsTokenTests : ScriptTestBase
{
    /// <summary>
    /// Tokens that are data or a picture's own, not a role: a series colour, the colour picker's
    /// spectrum, an agent's or a mascot's hues, a QR code's ink, a scrim over a picture. What they
    /// paint has no counterpart in a palette of five or six colours.
    /// </summary>
    private static readonly string[] Data =
    [
        "--viz-", "--series-ink", "--spectrum-", "--agent-", "--mochi-", "--qr-", "--picker-",
        "--hero-scrim", "--spotlight-dim", "--scroll-shade", "--media-bg", "--shadow-", "--sedna-",
    ];

    private static readonly Regex Palette = new(
        @"^--(?:(?:slate|coral|orbit|sky|navy|green|amber|crimson|orange|teal|cyan|violet|indigo)-\d+|white|black"
        // The main colours and the pieces of the formulas that work the ramps out of them: palette
        // tier, and no role reads a system colour from here.
        + @"|(?:base|brand|accent|info|go|warn|danger|secret|indigo)(?:-in)?|lum|spare|ink|lift-\d+|sink-(?:\d+|base)|vivid-\d+)$",
        RegexOptions.Compiled);

    private const string Scan = """
        (names) => {
          const root = document.documentElement;
          const probe = document.getElementById('probe');
          // Opted out, so the mode does not paint it Canvas whatever the token is.
          probe.style.forcedColorAdjust = 'none';
          const keywords = /\b(?:Canvas|CanvasText|Highlight|HighlightText|GrayText|LinkText|VisitedText|ActiveText|ButtonFace|ButtonText|ButtonBorder|Field|FieldText|Mark|MarkText|SelectedItem|SelectedItemText|AccentColor|AccentColorText)\b/g;
          const cs = getComputedStyle(root);
          const out = [];
          const system = new Set();
          for (const k of 'Canvas CanvasText Highlight HighlightText GrayText LinkText VisitedText ActiveText ButtonFace ButtonText ButtonBorder Field FieldText Mark MarkText SelectedItem SelectedItemText AccentColor AccentColorText'.split(' ')) {
            probe.style.backgroundColor = k;
            system.add(getComputedStyle(probe).backgroundColor);
          }
          for (const n of names) {
            const text = cs.getPropertyValue(n).trim();
            if (!text) continue;
            probe.style.backgroundColor = '';
            probe.style.setProperty('background-color', 'var(' + n + ')');
            if (sednaColour.rgba(getComputedStyle(probe).backgroundColor)[3] === 0 && !/transparent/.test(text)) {
              // Not a colour, or a transparent one. A colour with alpha 0 reads the same, which is
              // no paint at all.
              continue;
            }
            // What is left once the system colours, the mixing and the numbers are taken out.
            const rest = text.replace(keywords, '').replace(/color-mix|in srgb|in oklch|transparent|currentColor|[0-9.]+%?|[(),\s]/g, '');
            if (rest) {
              // A token registered as a colour is read back as the colour it computed to, which is a system
              // colour's own when the mode mapped it: compared as painted, with the system's.
              if (sednaColour.isFunction(text) && system.has(getComputedStyle(probe).backgroundColor)) continue;
              out.push(n + ': ' + text);
            }
          }
          return out;
        }
        """;

    private static string[] Names() =>
        [.. Assets.DeclaredCustomProperties(Assets.StripComments(Assets.Css))
            .Where(n => !Palette.IsMatch(n) && !Data.Any(d => n.StartsWith(d, StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal)];

    [Theory]
    [InlineData("dark", false, "")]
    [InlineData("light", false, "")]
    [InlineData("dark", true, "")]
    [InlineData("light", true, "")]
    [InlineData("dark", false, "more")]
    [InlineData("light", false, "more")]
    public async Task Every_colour_role_resolves_to_the_readers_palette(string variant, bool colourBlind, string contrast)
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i><div data-variant=\"dark\" id=\"dark-inside\"></div>");
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        await page.EvaluateAsync<object?>("""
            ([v, cvd, c]) => {
              const r = document.documentElement;
              r.setAttribute('data-variant', v);
              if (cvd) r.setAttribute('data-cvd', '1');
              if (c) r.setAttribute('data-contrast', c);
            }
            """, new object[] { variant, colourBlind, contrast });

        var left = await page.EvaluateAsync<string[]>(Scan, Names());

        Assert.True(left.Length == 0,
            $"In forced colours ({variant}{(colourBlind ? ", colour-blind" : "")}{(contrast.Length > 0 ? ", contrast" : "")}) "
            + "these role tokens still end at a colour of the library's own. Remap each in 71-forced-colors.css:\n  "
            + string.Join("\n  ", left));
    }

    /// <summary>
    /// The main colours are the palette tier's: under forced colours an app's own main colours reach
    /// no role, so what is painted stays the reader's, whatever the app set.
    /// </summary>
    [Theory]
    [InlineData("dark", "")]
    [InlineData("light", "")]
    [InlineData("dark", "more")]
    public async Task A_main_colour_the_app_sets_does_not_reach_the_readers_palette(string variant, string contrast)
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i>");
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        const string Read = """
            ([v, c, set]) => {
              const r = document.documentElement;
              r.setAttribute('data-variant', v);
              if (c) r.setAttribute('data-contrast', c);
              for (const [n, value] of Object.entries(set)) r.style.setProperty(n, value);
              const probe = document.getElementById('probe');
              probe.style.forcedColorAdjust = 'none';
              return ['--bg', '--fg', '--brand-solid', '--on-solid', '--brand-text', '--accent-text', '--go-solid', '--go-on-solid',
                      '--warn-solid', '--danger-solid', '--info-solid', '--info-on-solid', '--secret-fg', '--focus-ring', '--field-border', '--sev-1-fg']
                .map(n => { probe.style.color = ''; probe.style.color = 'var(' + n + ')'; return n + ' ' + getComputedStyle(probe).color; });
            }
            """;
        var none = new Dictionary<string, string>();
        var set = new Dictionary<string, string>
        {
            ["--base"] = "#3a1c71", ["--brand"] = "#0b8a3e", ["--accent"] = "#d4a017", ["--info"] = "#c2185b",
            ["--go"] = "#1565c0", ["--warn"] = "#6a1b9a", ["--danger"] = "#00897b", ["--secret"] = "#ef6c00", ["--indigo"] = "#9e9d24",
        };

        var before = await page.EvaluateAsync<string[]>(Read, new object[] { variant, contrast, none });
        var after = await page.EvaluateAsync<string[]>(Read, new object[] { variant, contrast, set });

        Assert.Equal(before, after);
    }

    [Fact]
    public async Task A_subtree_that_names_its_own_variant_gets_the_same_mapping()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var (page, _) = await OpenStyled("<i id=\"probe\"></i><section data-variant=\"light\" id=\"inside\"><i id=\"inner\"></i></section>");
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        // The words, not the colours they paint: a system colour is the light or the dark palette's
        // by the subtree's own colour scheme, and is the reader's either way.
        var colours = await page.EvaluateAsync<string[]>("""
            () => ['--brand', '--go-solid', '--sev-1-solid', '--field-border', '--info-solid', '--on-solid', '--bg'].map(n =>
              getComputedStyle(document.getElementById('inner')).getPropertyValue(n).trim() + '|'
              + getComputedStyle(document.documentElement).getPropertyValue(n).trim())
            """);

        Assert.All(colours, c => Assert.Equal(c.Split('|')[0], c.Split('|')[1]));
    }
}
