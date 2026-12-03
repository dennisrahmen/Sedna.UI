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

        // The same page with the registrations taken out, to measure against.
        var ms = await page.EvaluateAsync<double[]>("""
            async () => {
              const root = document.documentElement;
              const flip = (n) => { root.setAttribute('data-variant', n % 2 ? 'light' : 'dark'); getComputedStyle(document.body).color; document.body.offsetHeight; };
              const measure = () => {
                for (let i = 0; i < 3; i++) flip(i);
                const t = performance.now();
                for (let i = 0; i < 10; i++) flip(i);
                return (performance.now() - t) / 10;
              };
              const registered = measure();
              // The stylesheet again, without its @property rules, in place of the linked one.
              const css = await (await fetch('/css/Sedna.UI.css')).text();
              const style = document.createElement('style');
              style.textContent = css.replace(/@property[^{]*\{[^}]*\}/g, '');
              document.head.appendChild(style);
              document.querySelector('link[href$="Sedna.UI.css"]').disabled = true;
              getComputedStyle(document.body).color;
              return [registered, measure()];
            }
            """);

        // WebKit takes the formulas as fast either way, so it keeps an absolute bound; Chromium is measured
        // against itself, so the bound does not depend on how fast the machine is.
        if (BrowserEngine.IsWebKit)
            Assert.True(ms[0] < 150, $"[{Engine}] a variant flip took {ms[0]:0} ms on 400 cards, over 150 ms.");
        else
            Assert.True(ms[0] < ms[1] * Ratio,
                $"[{Engine}] a variant flip took {ms[0]:0} ms on 400 cards registered and {ms[1]:0} ms without the registrations: "
                + "the ramp steps should make it clearly cheaper (00-register.css).");
    }

    // Unregistered, Chromium takes two to three times as long; half again leaves room for a loaded machine.
    private const double Ratio = 0.67;
}
