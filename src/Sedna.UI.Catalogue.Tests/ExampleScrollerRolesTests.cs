using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// What an example's scrolling and measuring boxes carry for the person who pastes it: a box that
/// scrolls sideways is a tab stop with a name, because Safari does not make a scroller reachable
/// and a reader without a pointer could not read past its edge; a carousel's track and every bar or ring that
/// stands for a value have a role, because a name sits only on an element whose role allows one.
/// </summary>
public class ExampleScrollerRolesTests
{
    private static IEnumerable<(string Path, string Source)> Live() =>
        Directory.EnumerateFiles(CatalogueAssets.ExamplesDir, "*", SearchOption.AllDirectories)
            .Where(p => p.EndsWith(".razor", StringComparison.Ordinal) || p.EndsWith(".html", StringComparison.Ordinal))
            .Select(p => (Path.GetRelativePath(CatalogueAssets.ExamplesDir, p), File.ReadAllText(p)));

    private static void AssertNone(IEnumerable<string> problems, string rule)
    {
        var list = problems.ToList();
        Assert.True(list.Count == 0, $"{rule}\n\n{string.Join("\n", list)}");
    }

    private static IEnumerable<(string Path, string Tag)> Tags(string pattern) =>
        Live().SelectMany(e => Regex.Matches(e.Source, pattern).Select(m => (e.Path, Regex.Replace(m.Value, @"\s+", " "))));

    [Fact]
    public void A_box_that_scrolls_sideways_is_a_tab_stop_with_a_role_and_a_name()
    {
        AssertNone(Tags(@"<[a-z]+\b[^>]*class=""[^""]*\bsedna-scroll-x\b[^""]*""[^>]*>")
            .Where(t => !t.Tag.Contains("tabindex=\"0\"", StringComparison.Ordinal)
                     || !t.Tag.Contains("role=\"", StringComparison.Ordinal)
                     || !t.Tag.Contains("aria-label", StringComparison.Ordinal))
            .Select(t => $"{t.Path}: {t.Tag}"),
            "A sideways scroller needs tabindex=\"0\", a role (group) and an aria-label, so the keyboard reaches it in every engine:");
    }

    [Fact]
    public void A_carousel_track_is_a_named_group()
    {
        AssertNone(Tags(@"<[a-z]+\b[^>]*class=""[^""]*\bcarousel-track\b[^""]*""[^>]*>")
            .Where(t => !t.Tag.Contains("role=\"group\"", StringComparison.Ordinal))
            .Select(t => $"{t.Path}: {t.Tag}"),
            "A name sits only on an element whose role allows one; give the track role=\"group\":");
    }

    [Fact]
    public void A_bar_or_ring_that_stands_for_a_value_is_a_named_progressbar_or_meter_or_is_hidden_beside_its_number()
    {
        // `.confidence` is a label with its words beside it and is not counted.
        AssertNone(Tags(@"<[a-z]+\b[^>]*class=""(?:[^""]*\s)?(?:progress|progress-ring|context-ring|meter|gauge)(?:\s[^""]*)?""[^>]*>")
            .Where(t => !t.Tag.Contains("aria-hidden=\"true\"", StringComparison.Ordinal)
                     && !(Regex.IsMatch(t.Tag, "role=\"(progressbar|meter|img)\"") && Regex.IsMatch(t.Tag, "aria-label(ledby)?=")))
            .Select(t => $"{t.Path}: {t.Tag}"),
            "A bar or ring is read as nothing without a role and a name: give it role=\"progressbar\" (or meter) with aria-label and the values, or aria-hidden=\"true\" where the number beside it says the same:");
    }
}
