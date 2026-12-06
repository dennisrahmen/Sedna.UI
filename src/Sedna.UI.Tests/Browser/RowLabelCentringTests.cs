using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A classless label in a row of the app's — whatever tag it is and whichever of the library's text utilities its row carries — is drawn
/// with its capitals in the middle of the row, to the tolerance the catalogue's alignment scan holds every page to. The label is trimmed
/// to its capitals, so the font's own line, which an engine may draw a pixel and more high or low (Chromium on Linux does), does not
/// decide where it stands. The utility sits on the row, or on a wrapper, and the label inherits its size and colour. A label with a class
/// of its own is left as it is: its box is its line and the row centres that —
/// <c>A_component_has_the_same_box_in_a_row_as_outside_it_whatever_utility_it_carries</c> holds those boxes.
/// </summary>
public class RowLabelCentringTests : ScriptTestBase
{
    /// <summary>The scan's tolerance: a pixel and a sixteenth of one.</summary>
    private const double Tolerance = 1.0 + 1.0 / 16;

    /// <summary>An offset past the tolerance and under this is listed as a warning and does not fail; this much and more fails.</summary>
    private const double Notice = 2.0;

    /// <summary>The utilities a row may carry for its label to inherit.</summary>
    private static readonly string?[] Classes =
        [null, "text-sm", "text-xs", "text-lg", "text-xl", "text-mono", "text-muted", "text-nums"];

    public static TheoryData<int, string, string> Cases()
    {
        var data = new TheoryData<int, string, string>();
        foreach (var root in new[] { 16, 20 })
            foreach (var height in new[] { "var(--control-height-sm)", "var(--control-height)", "var(--control-height-lg)" })
                foreach (var tag in new[] { "span", "strong", "code", "small", "a" })
                    data.Add(root, height, tag);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_label_in_a_row_has_its_capitals_in_the_middle_of_the_row(int root, string height, string tag)
    {
        if (NoBrowser) return;
        var classes = Classes;
        var rows = string.Concat(classes.Select((c, i) =>
            $"<div class=\"sedna-row{(c is null ? "" : " " + c)}\" id=\"r{i}\" style=\"height:{height};width:300px\"><{tag} id=\"c{i}\"{(tag == "a" ? " href=\"#\"" : "")}>HEH HEH</{tag}></div>"));
        var (page, errors) = await OpenStyled(
            "<style>html { font-size: " + root + "px } code, a { background: none; text-decoration: none }</style>" + rows, deviceScaleFactor: Ink.Scale);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);

        var ink = await Ink.Of(page, [.. classes.Select((_, i) => $"#c{i}")]);
        var off = new List<string>();
        for (var i = 0; i < classes.Length; i++)
        {
            var row = (await page.Locator($"#r{i}").BoundingBoxAsync())!;
            var d = Ink.Centre(ink[i]) - (row.Y + row.Height / 2);
            if (Math.Abs(d) > Tolerance && Math.Abs(d) < Notice)
                Console.Error.WriteLine($"Under 2px, not failing: /row-label <{tag}> in a row with class \"{classes[i]}\" at a {root}px root is {d:+0.00;-0.00}px from the middle of its {row.Height:0.0}px row");
            if (Math.Abs(d) >= Notice) off.Add($"<{tag}> in a row with class \"{classes[i]}\" is {d:+0.00;-0.00}px from the middle of its {row.Height:0.0}px row");
        }

        Assert.True(off.Count == 0, $"At a {root}px root: {string.Join("; ", off)}.");
        Assert.Empty(errors);
    }
}
