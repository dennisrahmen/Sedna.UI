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
        "--viz-", "--spectrum-", "--agent-", "--mochi-", "--qr-", "--picker-",
        "--hero-scrim", "--spotlight-dim", "--scroll-shade", "--media-bg", "--shadow-", "--sedna-",
    ];

    private static readonly Regex Palette = new(
        @"^--(?:(?:slate|coral|orbit|navy|green|amber|crimson|orange|teal|cyan|violet|indigo)-\d+|white|black)$",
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
          for (const n of names) {
            const text = cs.getPropertyValue(n).trim();
            if (!text) continue;
            probe.style.backgroundColor = '';
            probe.style.setProperty('background-color', 'var(' + n + ')');
            if (getComputedStyle(probe).backgroundColor === 'rgba(0, 0, 0, 0)' && !/transparent/.test(text)) {
              // Not a colour, or a transparent one. A colour with alpha 0 reads the same, which is
              // no paint at all.
              continue;
            }
            // What is left once the system colours, the mixing and the numbers are taken out.
            const rest = text.replace(keywords, '').replace(/color-mix|in srgb|in oklch|transparent|currentColor|[0-9.]+%?|[(),\s]/g, '');
            if (rest) out.push(n + ': ' + text);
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
