using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A small heading outside a card head is <c>.text-lg</c> with its margins named: every level comes
/// out the same, at the size of a card's title, in the page and in a card.
/// </summary>
public class SmallHeadingTests : ScriptTestBase
{
    [Theory]
    [InlineData("<div>", "</div>")]
    [InlineData("<div class=\"card\"><div class=\"card-body\"><p>Before.</p>", "<p>After.</p></div></div>")]
    public async Task Every_heading_level_comes_out_the_same(string before, string after)
    {
        if (NoBrowser) return;
        var headings = string.Concat(Enumerable.Range(1, 6).Select(n => $"<h{n} class=\"text-lg sedna-mt-0 sedna-mb-8\" data-h>Delivery window</h{n}><p>Text.</p>"));
        var (page, _) = await OpenStyled($"{before}{headings}{after}<div class=\"card\"><div class=\"card-head\"><h3 id=\"card\">Orders</h3></div></div>");
        var looks = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('[data-h]')].map(h => {
                const c = getComputedStyle(h);
                return [c.fontSize, c.fontWeight, c.marginTop, c.marginBottom, c.lineHeight, c.color, h.getBoundingClientRect().height].join(' ');
            })
            """);
        Assert.Equal(6, looks.Length);
        Assert.Single(looks.Distinct());
        Assert.Contains(" 0px 8px ", looks[0], StringComparison.Ordinal);
        Assert.StartsWith(await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('card')).fontSize") + " ", looks[0], StringComparison.Ordinal);
    }
}
