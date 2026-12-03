using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The reader every test reads a computed colour with is held to what the browser paints: for a table of
/// colours in every notation an engine may serialise, its 8-bit sRGB and alpha are those of the engine's own
/// canvas, over white where the colour is translucent.
/// </summary>
public class ColourReaderTests : ScriptTestBase
{
    public static TheoryData<string> Colours() =>
    [
        "rgb(12, 200, 99)", "rgb(12 200 99)", "rgb(10% 50% 90%)", "rgba(12, 200, 99, 0.5)", "rgb(12 200 99 / 25%)", "rgb(255 0 0 / 0)",
        "color(srgb 0.1 0.5 0.9)", "color(srgb 0.1 0.5 0.9 / 0.4)", "color(srgb 1.2 -0.1 0.3)",
        "color(srgb-linear 0.1 0.5 0.9)", "color(srgb-linear 0.01 0.2 0.6 / 0.7)", "color(srgb-linear 0 0 0)",
        "oklab(0.7 0.1 -0.05)", "oklab(0.55 -0.12 0.08 / 0.6)", "oklab(0.2 0 0)",
        "oklch(0.7 0.15 250)", "oklch(0.6 0.2 30deg)", "oklch(0.9 0.05 120 / 0.5)", "oklch(70% 0.15 250)",
        "#3aa8e2", "#3ae", "#3aa8e280", "rebeccapurple", "transparent", "hsl(200 70% 50%)", "hsla(10, 90%, 40%, 0.3)",
        "color-mix(in srgb, red 40%, blue)", "color(display-p3 0.2 0.8 0.4)", "lab(60 40 -20)"
    ];

    [Theory]
    [MemberData(nameof(Colours))]
    public async Task The_reader_gives_what_the_browser_paints(string css)
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>");
        // What the engine computes for the colour is what a test reads, so it is the computed value that is read.
        var read = await page.EvaluateAsync<double[][]>("""
            css => {
                const probe = document.createElement('i');
                probe.style.color = css;
                document.body.appendChild(probe);
                const computed = getComputedStyle(probe).color;
                probe.remove();
                const k = document.createElement('canvas'); k.width = k.height = 1;
                const x = k.getContext('2d', { willReadFrequently: true });
                x.fillStyle = '#fff'; x.fillRect(0, 0, 1, 1); // colour-reference: the engine's own canvas is what the reader is held to
                x.fillStyle = css; x.fillRect(0, 0, 1, 1); // colour-reference: the engine's own canvas is what the reader is held to
                const over = Array.from(x.getImageData(0, 0, 1, 1).data).slice(0, 3);
                const [r, g, b, a] = sednaColour.rgba(computed);
                const mine = [r, g, b].map(v => v * a + 255 * (1 - a));
                const [r2, g2, b2, a2] = sednaColour.rgba(css);
                return [over, mine, [a, a2]];
            }
            """, css);
        for (var i = 0; i < 3; i++)
            Assert.True(Math.Abs(read[0][i] - read[1][i]) <= 2, $"{css}: the page paints {string.Join(',', read[0])} over white, the reader says {string.Join(',', read[1].Select(v => Math.Round(v)))} for its computed value.");
        // The colour as written and as computed read the same, so a test may read either.
        Assert.True(Math.Abs(read[2][0] - read[2][1]) < 0.02, $"{css}: alpha {read[2][0]} as computed, {read[2][1]} as written.");
    }
}
