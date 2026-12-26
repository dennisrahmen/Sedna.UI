using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>A pager written straight in a card is a row of it: its ends keep the card's padding.</summary>
public class PagerInACardTests : ScriptTestBase
{
    [BrowserTheory]
    [InlineData(1280)]
    [InlineData(390)]
    public async Task Neither_end_touches_the_edge(int width)
    {
        var (page, _) = await OpenStyled("""
            <div class="card" id="card">
              <table class="table"><tbody><tr><td>ORD-1041</td><td>Packed</td></tr></tbody></table>
              <nav class="pagination" aria-label="Pages" id="pager">
                <a class="page-link" id="first" href="#">1</a><a class="page-link" href="#">2</a><span class="page-count" id="count">Page 3 of 10</span>
              </nav>
            </div>
            """);
        await page.SetViewportSizeAsync(width, 800);
        var r = await page.EvaluateAsync<double[]>("""
            () => {
              const b = i => document.getElementById(i).getBoundingClientRect(), c = b('card');
              return [b('first').left - c.left, c.right - b('count').right, c.bottom - b('first').bottom, b('first').top - document.querySelector('table').getBoundingClientRect().bottom];
            }
            """);
        Assert.All(r, gap => Assert.InRange(gap, 8, 24));
        Assert.Equal(r[0], r[1], 1.0);
    }
}
