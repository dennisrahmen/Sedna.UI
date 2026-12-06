using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// When the editor writes its document back to the textarea: at every change while the document is
/// short, once after a pause while it is long, and always before anything reads it.
/// </summary>
[Collection(ClipboardCollection.Name)]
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

    private static Task<string> Seen(IPage page) => page.EvaluateAsync<string>("() => window.__seen");

    private static Task Watch(IPage page, string target, string type) => Js.Run(page, """
        ([target, type]) => { window.__seen = null; const el = target === 'document' ? document : document.querySelector(target);
                              el.addEventListener(type, () => { window.__seen = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').get.call(document.getElementById('note-value')); }); }
        """, new[] { target, type });

    [Fact]
    public async Task A_button_pressed_inside_the_editor_finds_the_document_written()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);
        await Watch(page, "[data-editor-format=bold]", "pointerdown");
        await TypeAtEnd(page, "pressed");

        await page.Locator("[data-editor-format=bold]").DispatchEventAsync("pointerdown");

        Assert.Contains("pressed", await Seen(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_click_inside_the_editor_finds_the_document_written()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);
        await Watch(page, "[data-editor-format=bold]", "click");
        await TypeAtEnd(page, "clicked");

        await page.Locator("[data-editor-format=bold]").DispatchEventAsync("click");

        Assert.Contains("clicked", await Seen(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_shortcut_with_a_modifier_or_enter_finds_the_document_written()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);
        await Watch(page, "document", "keydown");
        await TypeAtEnd(page, "shortcut");

        await page.Keyboard.PressAsync(Keys.Primary("Enter"));

        Assert.Contains("shortcut", await Seen(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_document_of_exactly_the_limit_is_written_at_once_and_one_character_more_waits()
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        var result = await page.EvaluateAsync<bool[]>("""
            async () => {
                const handle = await sednaUi.editor.get(document.getElementById('note'));
                const q = handle.quill, ta = document.getElementById('note-value');
                const read = () => Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').get.call(ta);
                q.setText('a'.repeat(4998), 'silent');          // length 4999 with the final newline
                q.insertText(4998, 'b', 'user');                // length 5000: at once
                const atLimit = read().includes('b');
                q.insertText(4999, 'c', 'user');                // length 5001: after a pause
                const over = read().includes('c');
                await new Promise(r => setTimeout(r, 400)); // page-timer: the pause after which a long document is written
                return [atLimit, over, read().includes('c')];
            }
            """);

        Assert.Equal([true, false, true], result);
    }

    [Fact]
    public async Task A_pasted_document_and_a_crafted_change_are_written_back()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);

        var html = await page.EvaluateAsync<string>("""
            async () => {
                const handle = await sednaUi.editor.get(document.getElementById('note'));
                handle.quill.clipboard.dangerouslyPasteHTML(handle.quill.getLength() - 1, '<p>pasted text</p>', 'user');
                handle.quill.updateContents({ ops: [{ retain: 1 }, { insert: 'crafted', attributes: { bold: true } }] }, 'user');
                return document.getElementById('note-value').value;
            }
            """);

        Assert.Contains("pasted text", html, StringComparison.Ordinal);
        Assert.Contains("crafted", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_this_editors_entry_is_replaced_in_the_form_data_and_a_disabled_one_is_left_alone()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument, form: """<input name="note" value="before"><input name="note" value="after"><fieldset id="off" disabled><textarea name="gone">x</textarea></fieldset>""");
        await TypeAtEnd(page, "typed");

        var entries = await page.EvaluateAsync<string[]>("() => new FormData(document.getElementById('form')).getAll('note').map(v => v.slice(0, 7) === '<p>a lo' ? 'editor' : v)");
        Assert.Equal(["editor", "before", "after"], entries.OrderBy(x => x == "editor" ? 0 : x == "before" ? 1 : 2).ToArray());
        Assert.Equal(3, entries.Length);

        await Js.Run(page, "() => { const f = document.createElement('fieldset'); f.disabled = true; const form = document.getElementById('form'); f.append(document.getElementById('note')); form.append(f); }");
        var disabled = await page.EvaluateAsync<string[]>("() => new FormData(document.getElementById('form')).getAll('note')");
        Assert.DoesNotContain(disabled, v => v.Contains("typed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Leaving_the_page_writes_what_is_waiting_even_while_it_still_shows()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);
        await Watch(page, "document", "pagehide");
        await Js.Run(page, "() => window.addEventListener('pagehide', () => {}, true)");
        await TypeAtEnd(page, "leaving");

        await Js.Run(page, "() => window.dispatchEvent(new Event('pagehide'))");

        Assert.Contains("leaving", await Field(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Destroying_the_editor_with_a_write_waiting_writes_it_and_starts_no_timer()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(LongDocument);
        await TypeAtEnd(page, "gone");

        await Js.Run(page, "async () => (await sednaUi.editor.get(document.getElementById('note'))).destroy()");
        var first = await Field(page);
        await Js.Run(page, "() => new Promise(r => setTimeout(r, 400))"); // page-timer: the pause after which a long document would have been written

        Assert.Contains("gone", first, StringComparison.Ordinal);
        Assert.Equal(first, await Field(page));
    }
}
