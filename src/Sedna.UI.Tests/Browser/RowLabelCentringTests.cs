using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A label in a row of the app's — whatever tag it is and whatever class it carries — is drawn with its capitals in the middle of
/// the row, to the tolerance the catalogue's alignment scan holds every page to. A label with no class is trimmed to its capitals;
/// one with a class is left as it is, and where the font draws its line a little high or low the label is that far off, so the
/// size of that is held here for every tag, every utility and every control height, in both engines.
/// </summary>
public class RowLabelCentringTests : ScriptTestBase
{
    /// <summary>The scan's tolerance: a pixel and a sixteenth of one.</summary>
    private const double Tolerance = 1.0 + 1.0 / 16;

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
        var rows = string.Concat(Classes.Select((c, i) =>
            $"<div class=\"sedna-row\" id=\"r{i}\" style=\"height:{height};width:300px\"><{tag}{(c is null ? "" : $" class=\"{c}\"")} id=\"c{i}\"{(tag == "a" ? " href=\"#\"" : "")}>HEH HEH</{tag}></div>"));
        var (page, errors) = await OpenStyled(
            "<style>html { font-size: " + root + "px } .app-tag { background: none } code, a { background: none; text-decoration: none }</style>" + rows, deviceScaleFactor: Ink.Scale);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);

        var ink = await Ink.Of(page, [.. Classes.Select((_, i) => $"#c{i}")]);
        var off = new List<string>();
        for (var i = 0; i < Classes.Length; i++)
        {
            var row = (await page.Locator($"#r{i}").BoundingBoxAsync())!;
            var d = Ink.Centre(ink[i]) - (row.Y + row.Height / 2);
            if (Math.Abs(d) > Tolerance) off.Add($"<{tag} class=\"{Classes[i]}\"> is {d:+0.00;-0.00}px from the middle of its {row.Height:0.0}px row");
        }

        Assert.True(off.Count == 0, $"At a {root}px root: {string.Join("; ", off)}.");
        Assert.Empty(errors);
    }
}
