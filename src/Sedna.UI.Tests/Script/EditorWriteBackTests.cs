using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// When the editor writes its document back to the textarea: at every change while the document is
/// short, once after a pause while it is long, and always before anything reads it.
/// </summary>
public class EditorWriteBackTests : ScriptTestBase
{
    private const string Toolbar = """
        <div class="editor-toolbar" role="toolbar" aria-label="Formatting">
          <button type="button" data-editor-format="bold" aria-label="Bold"></button>
        </div>
        """;

    private async Task<IPage> OpenEditor(string value = "", string form = "")
    {
        var page = await Open($"""
            <form id="form" onsubmit="return false">
            <div class="editor" data-editor data-editor-eager id="note">
              {Toolbar}
              <div class="editor-body prose" data-editor-body></div>
              <textarea id="note-value" name="note" data-editor-value hidden>{value}</textarea>
            </div>
            {form}
            </form>
            """, head: StylesheetTag);
        await page.WaitForFunctionAsync("() => document.getElementById('note')?.dataset.editorState === 'ready'");
        return page;
    }

    private static string LongDocument => "<p>" + string.Concat(Enumerable.Repeat("a long sentence in a long document ", 300)) + "</p>";

    private static Task<string> Field(IPage page) =>
        page.EvaluateAsync<string>("() => Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').get.call(document.getElementById('note-value'))");

    private static async Task TypeAtEnd(IPage page, string text)
    {
        await page.Locator(".ql-editor").ClickAsync(new() { Position = new() { X = 6, Y = 6 } });
        await page.Keyboard.PressAsync(Keys.DocumentEnd);
        await page.Keyboard.TypeAsync(text);
    }

    [Fact]
    public async Task A_short_document_is_written_back_at_every_change()
    {
        if (NoBrowser) return;
        var page = await OpenEditor("<p>short</p>");

        await TypeAtEnd(page, "abc");
        await Js.Frames(page);

        Assert.Contains("abc", await Field(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_long_document_is_written_back_once_after_a_pause_in_the_typing()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);
        await Js.Run(page, "() => { window.__inputs = 0; document.getElementById('note-value').addEventListener('input', () => window.__inputs++); }");

        await TypeAtEnd(page, "abcdefghij");
        var during = await page.EvaluateAsync<int>("() => window.__inputs");
        await page.WaitForFunctionAsync("() => window.__inputs > 0");
        await Js.Frames(page);
        var after = await page.EvaluateAsync<int>("() => window.__inputs");

        Assert.True(during < 10, $"{during} writes during ten key presses");
        Assert.Equal(1, after);
        Assert.Contains("abcdefghij", await Field(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_textarea_holds_the_current_document_whenever_something_reads_it()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);

        // Each of these asks before the pause is over, so each one finds the typing still waiting.
        await TypeAtEnd(page, "one");
        Assert.Contains("one", await page.EvaluateAsync<string>("() => document.getElementById('note-value').value"), StringComparison.Ordinal);

        await page.Keyboard.TypeAsync("two");
        Assert.Contains("onetwo", await page.EvaluateAsync<string>("() => new FormData(document.getElementById('form')).get('note')"), StringComparison.Ordinal);

        await page.Keyboard.TypeAsync("three");
        var state = await page.EvaluateAsync<string>("""
            async () => (await sednaUi.editor.get(document.getElementById('note'))).state().html
            """);
        Assert.Contains("onetwothree", state, StringComparison.Ordinal);

        await page.Keyboard.TypeAsync("four");
        var submitted = await page.EvaluateAsync<string>("""
            () => { let seen = ''; const form = document.getElementById('form');
                    form.addEventListener('submit', () => { seen = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').get.call(document.getElementById('note-value')); });
                    form.requestSubmit(); return seen; }
            """);
        Assert.Contains("onetwothreefour", submitted, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Leaving_the_editor_writes_what_is_waiting_and_then_says_the_field_changed()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument, form: """<button type="button" id="after">After</button>""");
        await Js.Run(page, """
            () => { window.__order = []; const ta = document.getElementById('note-value');
                    ta.addEventListener('input', () => window.__order.push('input'));
                    ta.addEventListener('change', () => window.__order.push('change:' + Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').get.call(ta).includes('xyz'))); }
            """);

        await TypeAtEnd(page, "xyz");
        await page.Locator("#after").FocusAsync();
        await Js.Frames(page);

        Assert.Equal(["input", "change:true"], await page.EvaluateAsync<string[]>("() => window.__order"));
    }
}
