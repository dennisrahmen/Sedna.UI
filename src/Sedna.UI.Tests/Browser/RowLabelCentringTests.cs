using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A label in a row of the app's — whatever tag it is and whatever class it carries — is drawn with its capitals in the middle of
/// the row, to the tolerance the catalogue's alignment scan holds every page to. A label with no class is trimmed to its capitals;
/// one with a class is left as it is, and where the font draws its line a little high or low the label is that far off, so the
/// size of that is held here for every tag, every utility and every control height, in both engines. A label whose class is
/// exactly <c>text-mono</c>, and a <c>code</c> with no class, are trimmed as an unclassed one is. A <c>code</c> with a class of
/// any kind is not: the trim hands its padding back, and a component's box that the trim does not reach (a flex box, a grid, a
/// clamped block) would grow by it. Such a <c>code</c> is off its row's middle by 1.6px at a 16px root and 1.17px at a 20px
/// root in Chromium, and by under a pixel in WebKit; <c>A_component_has_the_same_box_in_a_row_as_outside_it_whatever_utility_it_carries</c>
/// holds the boxes the other way.
/// </summary>
public class RowLabelCentringTests : ScriptTestBase
{
    /// <summary>The scan's tolerance: a pixel and a sixteenth of one.</summary>
    private const double Tolerance = 1.0 + 1.0 / 16;

    private static string?[] ClassesOf(string tag) => tag == "code" ? [null, "text-mono"] : Classes;

    private static readonly string?[] Classes =
    [
        null, "text-sm", "text-xs", "text-lg", "text-xl", "text-mono", "text-muted", "text-nums", "text-strong", "text-truncate",
        "sedna-shrink-0", "app-tag",
    ];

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
        var classes = ClassesOf(tag);
        var rows = string.Concat(classes.Select((c, i) =>
            $"<div class=\"sedna-row\" id=\"r{i}\" style=\"height:{height};width:300px\"><{tag}{(c is null ? "" : $" class=\"{c}\"")} id=\"c{i}\"{(tag == "a" ? " href=\"#\"" : "")}>HEH HEH</{tag}></div>"));
        var (page, errors) = await OpenStyled(
            "<style>html { font-size: " + root + "px } .app-tag { background: none } code, a { background: none; text-decoration: none }</style>" + rows, deviceScaleFactor: Ink.Scale);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);

        var ink = await Ink.Of(page, [.. classes.Select((_, i) => $"#c{i}")]);
        var off = new List<string>();
        for (var i = 0; i < classes.Length; i++)
        {
            var row = (await page.Locator($"#r{i}").BoundingBoxAsync())!;
            var d = Ink.Centre(ink[i]) - (row.Y + row.Height / 2);
            if (Math.Abs(d) > Tolerance) off.Add($"<{tag} class=\"{classes[i]}\"> is {d:+0.00;-0.00}px from the middle of its {row.Height:0.0}px row");
        }

        Assert.True(off.Count == 0, $"At a {root}px root: {string.Join("; ", off)}.");
        Assert.Empty(errors);
    }
}
