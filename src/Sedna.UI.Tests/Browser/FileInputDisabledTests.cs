using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// A dropzone and a file button whose input is disabled look disabled, at rest and under the
/// pointer, whether the attribute is on the input or on a fieldset around it, and in forced colours.
/// </summary>
public class FileInputDisabledTests : ScriptTestBase
{
    private const string Fixture = """
        <label class="dropzone" id="on"><input type="file" class="visually-hidden"><i id="on-i">x</i><span>Drop files here</span><span class="form-hint" id="on-hint">Up to 10 MB</span></label>
        <label class="dropzone" id="attr"><input type="file" class="visually-hidden" disabled><i id="attr-i">x</i><span>Drop files here</span><span class="form-hint" id="attr-hint">Closed</span></label>
        <fieldset disabled><label class="dropzone dropzone--sm" id="set"><input type="file" class="visually-hidden"><i id="set-i">x</i><span>Drop files here</span><span class="form-hint" id="set-hint">Closed</span></label></fieldset>
        <label class="form-file" id="file"><input type="file" disabled><span class="btn btn--brand btn--solid" id="file-btn">Choose</span><span class="form-file-name" id="file-name">None</span></label>
        <input class="form-input" type="file" id="bare" disabled>
        <button class="btn" id="ref" disabled style="background:var(--disabled-bg);border-color:var(--disabled-border);color:var(--disabled-fg)">x</button>
        """;

    private const string Look = "id => { const c = getComputedStyle(document.getElementById(id)); return [c.backgroundColor, c.borderTopColor, c.color, c.cursor].join(' | '); }";
    private const string Ink = "id => getComputedStyle(document.getElementById(id)).color";

    [BrowserTheory]
    [InlineData("dark")]
    [InlineData("light")]
    public Task A_disabled_input_shows_on_what_the_reader_sees(string variant) => DisabledShows(variant, forced: false);

    [BrowserFact(Needs = Capability.ForcedColors)]
    public Task A_disabled_input_shows_on_what_the_reader_sees_in_forced_colours() => DisabledShows("dark", forced: true);

    private async Task DisabledShows(string variant, bool forced)
    {
        var (page, errors) = await OpenStyled(Fixture);
        if (forced) await page.EmulateMediaAsync(new() { ForcedColors = Microsoft.Playwright.ForcedColors.Active });
        await page.AddStyleTagAsync(new() { Content = "* { transition: none !important; }" });
        await Js.Run(page, "v => document.documentElement.setAttribute('data-variant', v)", variant);

        var reference = (await page.EvaluateAsync<string>(Look, "ref")).Split(" | ")[..3];
        var expected = string.Join(" | ", reference) + " | not-allowed";
        foreach (var id in new[] { "attr", "set", "file-btn" })
        {
            Assert.Equal(expected, await page.EvaluateAsync<string>(Look, id));
            await page.HoverAsync("#" + id, new() { Force = true });
            Assert.Equal(expected, await page.EvaluateAsync<string>(Look, id));
        }
        foreach (var id in new[] { "attr-i", "attr-hint", "set-i", "set-hint", "file-name" })
            Assert.Equal(reference[2], await page.EvaluateAsync<string>(Ink, id));
        await page.Mouse.MoveAsync(0, 0);
        Assert.NotEqual(expected, await page.EvaluateAsync<string>(Look, "on"));
        Assert.Equal("not-allowed", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('bare'), '::file-selector-button').cursor"));
        Assert.Empty(errors);
    }
}
