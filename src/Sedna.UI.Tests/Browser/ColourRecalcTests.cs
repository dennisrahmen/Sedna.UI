using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The ramp steps are long relative-colour formulas, registered as colours so each is worked out once
/// where it is declared. Unregistered, every reader works the formula out again, and a variant or
/// colour-vision flip on a busy page recalculated styles two to three times slower.
/// </summary>
public class ColourRecalcTests : ScriptTestBase
{
    [Fact]
    public async Task A_variant_flip_on_a_busy_page_recalculates_styles_within_a_generous_bound()
    {
        if (NoBrowser) return;
        var rows = string.Concat(Enumerable.Range(0, 400).Select(i => $"""
            <div class="card"><span class="badge badge--go">Go</span> <span class="badge badge--danger">No</span>
            <button class="btn btn--brand btn--solid" type="button">Save {i}</button> <a href="#">link</a></div>
            """));
        var (page, _) = await OpenStyled(rows);

        var ms = await page.EvaluateAsync<double>("""
            () => {
              const root = document.documentElement;
              const flip = (n) => { root.setAttribute('data-variant', n % 2 ? 'light' : 'dark'); getComputedStyle(document.body).color; document.body.offsetHeight; };
              for (let i = 0; i < 3; i++) flip(i);
              const t = performance.now();
              for (let i = 0; i < 10; i++) flip(i);
              return (performance.now() - t) / 10;
            }
            """);

        Assert.True(ms < RecalcBound, $"[{Engine}] a variant flip took {ms:0} ms on 400 cards, over {RecalcBound} ms: are the ramp steps still registered (00-register.css)?");
    }

    // Unregistered, Chromium measures about twice this; the bound leaves room for a loaded machine.
    private static double RecalcBound => BrowserEngine.IsWebKit ? 150 : 55;
}
