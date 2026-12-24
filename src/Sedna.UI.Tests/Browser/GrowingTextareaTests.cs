using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A <c>.form-input--grow</c> text area starts as tall as its <c>rows</c>, grows with its text to
/// <c>--form-grow-height</c> and scrolls from there; in a Markdown editor it keeps growing after a
/// look at the preview.
/// </summary>
public class GrowingTextareaTests : ScriptTestBase
{
    private static string Lines(int n) => string.Join("\n", Enumerable.Range(1, n).Select(i => "Line " + i));

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "")]
    [InlineData(4, "")]
    [InlineData(3, "form-input--sm")]
    [InlineData(3, "form-input--lg")]
    public async Task It_starts_at_its_rows(int rows, string size)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <textarea class="form-input {size}" id="plain" rows="{rows}"></textarea>
            <textarea class="form-input {size} form-input--grow" id="grow" rows="{rows}"></textarea>
            <textarea class="form-input {size} form-input--grow" id="text" rows="{rows}">One</textarea>
            """);
        foreach (var density in new[] { "comfortable", "compact", "touch" })
        {
            await Js.Run(page, "d => document.documentElement.setAttribute('data-density', d)", density);
            var h = await page.EvaluateAsync<double[]>("() => ['plain', 'grow', 'text'].map(id => document.getElementById(id).getBoundingClientRect().height)");
            Assert.True(Math.Abs(h[1] - h[0]) <= 1 && Math.Abs(h[2] - h[0]) <= 1, $"{density}: {rows} rows are {h[0]}px, growing {h[1]}px empty and {h[2]}px with a word.");
        }
    }

    [Fact]
    public async Task It_grows_with_what_is_typed_and_scrolls_at_the_ceiling()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""<div style="--form-grow-height:160px"><textarea class="form-input form-input--grow" id="t" rows="2" style="width:300px"></textarea></div>""");
        const string Measure = "() => { const t = document.getElementById('t'); return [t.getBoundingClientRect().height, t.scrollHeight - t.clientHeight, parseFloat(getComputedStyle(t).lineHeight)]; }";
        await page.FocusAsync("#t");
        var start = await page.EvaluateAsync<double[]>(Measure);
        await page.Keyboard.InsertTextAsync(Lines(5));
        var five = await page.EvaluateAsync<double[]>(Measure);
        Assert.InRange(five[0] - start[0], 3 * start[2] - 2, 3 * start[2] + 2);
        Assert.InRange(five[1], 0, 1);
        await page.Keyboard.InsertTextAsync("\n" + Lines(20));
        var full = await page.EvaluateAsync<double[]>(Measure);
        Assert.Equal(160, full[0], 0.5);
        Assert.True(full[1] > 100, "The text over the ceiling does not scroll.");
        Assert.Equal(160, await page.EvaluateAsync<double>("() => parseFloat(getComputedStyle(document.getElementById('t')).maxHeight)"), 0.5);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task It_has_no_grip_unless_one_is_asked_for()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <textarea class="form-input form-input--grow"></textarea>
            <textarea class="form-input form-input--grow form-input--resize-both"></textarea>
            <div class="md-editor"><textarea class="form-input md-input form-input--grow"></textarea></div>
            """);
        Assert.Equal(["none", "both", "none"], await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('textarea')].map(t => getComputedStyle(t).resize)"));
    }

    [Fact]
    public async Task A_markdown_source_still_grows_after_its_preview_was_shown()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="md-editor" data-md-editor data-md-view="write">
              <div class="md-toolbar"><label><input type="radio" name="v" data-md-tab="write" id="write" checked> Write</label><label><input type="radio" name="v" data-md-tab="preview" id="preview"> Preview</label></div>
              <textarea class="form-input md-input form-input--grow" data-md-input rows="3" id="t" aria-label="Source">One</textarea>
              <div class="md-preview markdown-body" data-md-preview id="pane"></div>
            </div>
            """);
        const string Height = "() => document.getElementById('t').getBoundingClientRect().height";
        await Js.Run(page, "() => sednaUi.md.init()");
        await page.ClickAsync("#preview");
        Assert.Equal("preview", await page.EvaluateAsync<string>("() => document.querySelector('.md-editor').getAttribute('data-md-view')"));
        await page.ClickAsync("#write");
        var before = await page.EvaluateAsync<double>(Height);
        await page.FocusAsync("#t");
        await page.Keyboard.InsertTextAsync(Lines(12));
        Assert.True(await page.EvaluateAsync<double>(Height) > before + 60, "The source kept the height the preview gave it.");

        // A preview the reader resized still hands its height back.
        await page.ClickAsync("#preview");
        await Js.Run(page, "() => { document.getElementById('pane').style.height = '222px'; }");
        await page.ClickAsync("#write");
        Assert.Equal(222, await page.EvaluateAsync<double>(Height), 0.5);
        Assert.Empty(errors);
    }
}
