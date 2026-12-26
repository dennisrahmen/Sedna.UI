using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// How a surface that draws on a canvas reads a colour: in any notation, and without a canvas, which a
/// browser may answer with nothing or with noise to protect the reader's privacy.
/// </summary>
public class ColourChannelsTests : ScriptTestBase
{
    [BrowserTheory]
    [InlineData("#ff8000", "255,128,0,1")]
    [InlineData("rgb(0, 150, 170)", "0,150,170,1")]
    [InlineData("rgb(0 150 170 / 0.5)", "0,150,170,0.5")]
    [InlineData("color(srgb-linear 1 0 0)", "255,0,0,1")]
    [InlineData("oklch(1 0 0)", "255,255,255,1")]
    [InlineData("var(--own)", "0,128,0,1")]
    [InlineData("transparent", "0,0,0,0")]
    [InlineData("no-colour", "")]
    public async Task A_colour_in_any_notation_is_read_as_its_channels(string css, string expected)
    {
        var page = await Open("""<i id="probe" style="--own: green"></i>""");

        var read = await page.EvaluateAsync<string>("""
            css => {
                CanvasRenderingContext2D.prototype.getImageData = () => { throw new Error('read from a canvas'); };
                return (sednaUi._.channelsOf(css, document.getElementById('probe')) || []).join();
            }
            """, css);

        Assert.Equal(expected, read);
    }
}
