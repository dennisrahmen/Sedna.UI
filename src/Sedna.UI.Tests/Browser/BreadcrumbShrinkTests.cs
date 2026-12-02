using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A breadcrumb too long for its row gives up the width of its ancestors and keeps the
/// current page whole; it is an ordered list, never scrolls, and its separator is not part
/// of a link's name.
/// </summary>
public class BreadcrumbShrinkTests : ScriptTestBase
{
    private const string Trail = """
        <div style="width:260px">
        <nav aria-label="Breadcrumb"><ol class="breadcrumb" id="trail">
          <li class="breadcrumb-item"><a href="#">Warehouse operations</a></li>
          <li class="breadcrumb-item"><a href="#">Outbound orders</a></li>
          <li class="breadcrumb-item"><a href="#">EU-Central region</a></li>
          <li class="breadcrumb-item" aria-current="page" id="current">ORD-4209</li>
        </ol></nav>
        </div>
        """;

    [Fact]
    public async Task The_ancestors_shrink_and_the_current_page_stays_whole()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Trail);

        var r = await page.EvaluateAsync<double[]>("""
            () => {
              const trail = document.getElementById('trail'), cur = document.getElementById('current');
              const first = trail.querySelector('a');
              const range = document.createRange(); range.selectNodeContents(cur);
              return [trail.scrollWidth - trail.clientWidth, cur.getBoundingClientRect().width,
                      range.getBoundingClientRect().width, first.scrollWidth - first.clientWidth,
                      cur.getBoundingClientRect().right, trail.getBoundingClientRect().right];
            }
            """);
        Assert.True(r[0] <= 0, $"The trail overflows its row by {r[0]}px.");
        Assert.True(r[1] + 0.5 >= r[2], "The current page is narrower than its own text.");
        Assert.True(r[3] > 0, "An ancestor did not give up any width.");
        Assert.True(r[4] <= r[5] + 0.5, "The current page runs past the end of the row.");
    }

    [Fact]
    public async Task The_trail_is_a_list_whose_separator_has_no_text_alternative()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Trail);
        Assert.Equal("OL", await page.EvaluateAsync<string>("() => document.getElementById('trail').tagName"));
        var content = await page.EvaluateAsync<string>("""
            () => getComputedStyle(document.querySelectorAll('#trail > li')[1], '::before').content
            """);
        Assert.Contains("/", content, StringComparison.Ordinal);
        Assert.Contains("\"\"", content.Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        // The ancestors scroll nowhere.
        Assert.Equal("visible", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('trail')).overflowX"));
    }
}
