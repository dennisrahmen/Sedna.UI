using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// A page's own wide tables scroll sideways in a box, and the box is reached by keyboard and has a
/// name: not every browser puts a scroller in the Tab order by itself.
/// </summary>
public class PageScrollerTests
{
    [Fact]
    public void A_box_that_scrolls_sideways_is_reached_by_keyboard_and_named()
    {
        var pages = CatalogueAssets.PagesDir;
        var bare = Directory.EnumerateFiles(pages, "*.razor")
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), """<div class="sedna-scroll-x"[^>]*>""")
                .Where(m => !m.Value.Contains("tabindex=\"0\"", StringComparison.Ordinal) || !m.Value.Contains("aria-label", StringComparison.Ordinal))
                .Select(_ => Path.GetFileName(file)))
            .ToList();
        Assert.True(bare.Count == 0, "Write tabindex=\"0\" role=\"group\" and an aria-label on: " + string.Join(", ", bare));
    }
}
