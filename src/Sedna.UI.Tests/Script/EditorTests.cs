using System.Text.Json;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The rich-text editor on a real page: the textarea it reads and writes, the app's toolbar driving
/// it, the link form, the keyboard, a form posting it, and the events a binding hears.
/// </summary>
/// <remarks>
/// Every keystroke and click is a real one at the element, so Quill's own handling is part of what is
/// tested — an editor that looks right and does not type is the failure that matters. The value is
/// read from the textarea, because that is what a form posts and what a binding reads.
/// </remarks>
[Collection(ClipboardCollection.Name)]
public class EditorTests : ScriptTestBase
{
    private const string Toolbar = """
        <div class="editor-toolbar" role="toolbar" aria-label="Formatting">
          <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-action="undo" aria-label="Undo" id="undo"></button>
          <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="bold" aria-label="Bold" id="bold"></button>
          <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="italic" aria-label="Italic" id="italic"></button>
          <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="header" value="2" aria-label="Heading" id="h2"></button>
          <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="list" value="bullet" aria-label="List" id="ul"></button>
          <button class="btn btn--ghost btn--icon btn--sm" type="button" data-editor-format="link" aria-label="Link" id="link"></button>
        </div>
        """;

    private const string LinkForm = """
        <div class="editor-link" data-editor-link hidden id="link-form">
          <input class="form-input" type="url" data-editor-link-url aria-label="Address" id="url" />
          <button class="btn btn--sm" type="button" data-editor-link-save id="save">Save</button>
          <button class="btn btn--ghost btn--sm" type="button" data-editor-link-remove id="remove">Remove</button>
        </div>
        """;

    private static string Editor(string value = "", string attrs = "data-editor-eager", string textarea = "",
        string toolbar = Toolbar, string link = LinkForm) => $"""
        <label for="note-value" id="note-label">Handover note</label>
        <div class="editor" data-editor id="note" {attrs}>
          {toolbar}
          <div class="editor-body prose" data-editor-body></div>
          {link}
          <textarea id="note-value" name="note" data-editor-value hidden placeholder="Write it here" {textarea}>{value}</textarea>
        </div>
        """;

    private async Task<IPage> OpenEditor(string body)
    {
        var page = await Open(body, head: StylesheetTag);
        await page.WaitForFunctionAsync("() => document.getElementById('note')?.dataset.editorState === 'ready'");
        return page;
    }

    // Read two frames on: the editor writes the field back when Quill reports a change, and
    // Quill hears typing through a mutation observer that runs after the key has landed.
    private static async Task<string> Value(IPage page)
    {
        await Js.Frames(page);
        return await page.EvaluateAsync<string>("() => document.getElementById('note-value').value");
    }

    private static Task<string?> Pressed(IPage page, string id) =>
        page.Locator("#" + id).GetAttributeAsync("aria-pressed");

    private static async Task TypeAtEnd(IPage page, string text)
    {
        // The first line, not the middle: in a document with a video the middle can be the
        // video's own controls, which take the keys — WebKit on Linux draws it there.
        await page.Locator(".ql-editor").ClickAsync(new() { Position = new() { X = 6, Y = 6 } });
        await page.Keyboard.PressAsync(Keys.DocumentEnd);
        await page.Keyboard.TypeAsync(text);
    }

    // ── Loading and writing back ──────────────────────────────────────────────

    [Fact]
    public async Task It_loads_the_textarea_and_cuts_away_what_it_cannot_hold()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor(
            "&lt;p&gt;Hello &lt;strong&gt;world&lt;/strong&gt;&lt;/p&gt;&lt;script&gt;window.ran = true&lt;/script&gt;&lt;p style=\"color:red\" onclick=\"window.ran = true\"&gt;styled&lt;/p&gt;"));

        var html = await page.EvaluateAsync<string>("() => document.querySelector('.ql-editor').innerHTML");
        Assert.Equal("<p>Hello <strong>world</strong></p><p>window.ran = true</p><p>styled</p>", html);
        Assert.False(await page.EvaluateAsync<bool>("() => !!window.ran"));
    }

    [Fact]
    public async Task Typing_writes_the_html_back_to_the_textarea_with_the_events_a_textarea_sends()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;Three lines reserved.&lt;/p&gt;") + """<button type="button" id="after">After</button>""");
        await Js.Run(page, """
            () => {
                window.heard = [];
                const ta = document.getElementById('note-value');
                ta.addEventListener('input', () => heard.push('input'));
                ta.addEventListener('change', () => heard.push('change'));
                document.addEventListener('sedna-editor-change', e => heard.push('sedna:' + e.detail.length + ':' + e.detail.isEmpty));
            }
            """);

        await TypeAtEnd(page, " Two to go.");
        Assert.Equal("<p>Three lines reserved. Two to go.</p>", await Value(page));
        var heard = await page.EvaluateAsync<string[]>("() => heard");
        Assert.Contains("input", heard);
        Assert.Contains("sedna:32:false", heard);
        Assert.DoesNotContain("change", heard);

        // change, once, when the focus leaves after an edit — as a textarea sends it.
        await page.Keyboard.PressAsync(Keys.Tab);
        await page.WaitForFunctionAsync("() => heard.includes('change')");
        Assert.Single(await page.EvaluateAsync<string[]>("() => heard.filter(h => h === 'change')"));
    }

    [Fact]
    public async Task A_value_written_to_the_textarea_from_outside_is_loaded_and_its_own_echo_is_not()
    {
        if (NoBrowser) return;
        // Blazor writes a bound textarea by setting its value; the editor follows it, and ignores a
        // value it wrote itself arriving back.
        var page = await OpenEditor(Editor());
        await Js.Run(page, "() => { document.getElementById('note-value').value = '<h2>From the app</h2><ul><li>one</li></ul>'; }");
        Assert.Equal("From the app\none\n", await page.EvaluateAsync<string>("() => sednaUi.editor.get('note').then(e => e.quill.getText())"));

        await TypeAtEnd(page, "!");
        var written = await Value(page);
        await Js.Run(page, "v => { document.getElementById('note-value').value = v; }", written);
        Assert.Equal(written, await Value(page));
        // Not loaded again: a load starts the history afresh, and the typing is still undoable.
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.editor.get('note').then(e => e.quill.history.stack.undo.length > 0)"));
    }

    [Fact]
    public async Task An_empty_document_is_the_empty_string()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;x&lt;/p&gt;"));
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.SelectAll);
        await page.Keyboard.PressAsync("Backspace");
        Assert.Equal("", await Value(page));
        var state = await page.EvaluateAsync<JsonElement>("() => sednaUi.editor.get('note').then(e => e.state())");
        Assert.True(state.GetProperty("isEmpty").GetBoolean());
    }

    // ── The toolbar ───────────────────────────────────────────────────────────

    [Fact]
    public async Task A_format_button_toggles_its_format_and_shows_the_text_under_the_caret()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;Hold two lines&lt;/p&gt;"));
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.DocumentEnd);
        await page.Keyboard.PressAsync(Keys.SelectToLineStart);

        await page.Locator("#bold").ClickAsync();
        Assert.Equal("true", await Pressed(page, "bold"));
        Assert.Equal("<p><strong>Hold two lines</strong></p>", await Value(page));
        // The pointer left the focus and the selection in the document.
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('ql-editor')"));

        await page.Locator("#h2").ClickAsync();
        Assert.Equal("true", await Pressed(page, "h2"));
        Assert.Equal("<h2><strong>Hold two lines</strong></h2>", await Value(page));

        await page.Locator("#h2").ClickAsync();
        Assert.Equal("false", await Pressed(page, "h2"));
        await page.Locator("#ul").ClickAsync();
        Assert.Equal("<ul><li><strong>Hold two lines</strong></li></ul>", await Value(page));
    }

    [Fact]
    public async Task Only_the_formats_the_toolbar_offers_survive_a_paste()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor(toolbar: """
            <div class="editor-toolbar" role="toolbar" aria-label="Formatting">
              <button type="button" data-editor-format="bold" aria-label="Bold" id="bold"></button>
            </div>
            """, link: ""));
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => e.set('<h1>Title</h1><p><strong>bold</strong> and <em>italic</em> and <a href=\"https://example.com\">a link</a></p>'))");

        Assert.Equal("<p>Title</p><p><strong>bold</strong> and italic and a link</p>", await Value(page));
    }

    [Fact]
    public async Task Undo_is_disabled_until_there_is_something_to_undo()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;A&lt;/p&gt;"));
        Assert.True(await page.Locator("#undo").IsDisabledAsync());

        await TypeAtEnd(page, "B");
        await Assertions.Expect(page.Locator("#undo")).ToBeEnabledAsync();
        await page.Locator("#undo").ClickAsync();
        Assert.Equal("<p>A</p>", await Value(page));
    }

    [Fact]
    public async Task The_toolbar_is_one_tab_stop_with_arrow_keys_and_alt_f10_reaches_it()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;A&lt;/p&gt;"));
        // Undo is disabled and cannot hold the stop, so the first enabled button does.
        var stops = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('.editor-toolbar button')].filter(b => b.tabIndex === 0).map(b => b.id)");
        Assert.Equal(["bold"], stops);

        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync("Alt+F10");
        Assert.Equal("bold", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("italic", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.Keyboard.PressAsync("End");
        Assert.Equal("link", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.Keyboard.PressAsync("Escape");
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('ql-editor')"));
    }

    [Fact]
    public async Task Tab_leaves_the_document_as_it_leaves_a_textarea()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;A&lt;/p&gt;") + """<button type="button" id="after">After</button>""");
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("after", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Equal("<p>A</p>", await Value(page));
    }

    // ── The link form ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Ctrl_k_opens_the_apps_link_form_and_enter_saves_the_address()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;See the guide&lt;/p&gt;"));
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.DocumentEnd);
        for (var i = 0; i < 5; i++) await page.Keyboard.PressAsync("Shift+ArrowLeft");

        await page.Keyboard.PressAsync(Keys.Primary("k"));
        await Assertions.Expect(page.Locator("#link-form")).ToBeVisibleAsync();
        Assert.Equal("url", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await Assertions.Expect(page.Locator("#remove")).ToBeHiddenAsync();

        await page.Locator("#url").FillAsync("https://example.com/guide");
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(page.Locator("#link-form")).ToBeHiddenAsync();
        Assert.Contains("<a href=\"https://example.com/guide\"", await Value(page), StringComparison.Ordinal);
        Assert.Contains(">guide</a>", await Value(page), StringComparison.Ordinal);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('ql-editor')"));

        // Opened again inside the link: the address is there, and Remove takes the link away.
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Locator("#link").ClickAsync();
        await Assertions.Expect(page.Locator("#url")).ToHaveValueAsync("https://example.com/guide");
        await page.Locator("#remove").ClickAsync();
        Assert.DoesNotContain("<a ", await Value(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ctrl_k_in_the_document_is_the_link_form_not_the_command_palette()
    {
        if (NoBrowser) return;
        // The palette's shortcut is global; a key the focused editor has already handled is not its.
        var page = await OpenEditor(Editor("&lt;p&gt;See the guide&lt;/p&gt;") + """
            <dialog class="palette" data-palette aria-label="Commands" id="palette">
              <input class="palette-input" type="text" aria-label="Find a command">
              <ul class="palette-list" aria-label="Commands"></ul>
              <template data-palette-item><li role="presentation"><div class="palette-item" role="option"><span data-label></span></div></li></template>
            </dialog>
            """);
        await Js.Run(page, "() => sednaUi.palette.register([{ label: 'Open the queue', run: () => {} }])");

        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.Primary("k"));
        await Assertions.Expect(page.Locator("#link-form")).ToBeVisibleAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('palette').open"));

        // Anywhere else on the page the palette keeps its key.
        await page.Keyboard.PressAsync("Escape");
        await page.Locator("#note-label").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });
        await Js.Run(page, "() => document.activeElement.blur()");
        await page.Keyboard.PressAsync(Keys.Primary("k"));
        await page.WaitForFunctionAsync("() => document.getElementById('palette').open");
    }

    [Fact]
    public async Task An_address_quill_does_not_accept_is_not_kept()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor("&lt;p&gt;x&lt;/p&gt;"));
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.SelectAll);
        await page.Keyboard.PressAsync(Keys.Primary("k"));
        await page.Locator("#url").FillAsync("javascript:alert(1)");
        await page.Keyboard.PressAsync("Enter");
        Assert.DoesNotContain("javascript:", await Value(page), StringComparison.Ordinal);
    }

    // ── Images and videos ─────────────────────────────────────────────────────

    private const string MediaToolbar = """
        <div class="editor-toolbar" role="toolbar" aria-label="Formatting">
          <button type="button" data-editor-format="bold" aria-label="Bold" id="bold"></button>
          <button type="button" data-editor-format="image" aria-label="Image" id="image"></button>
          <button type="button" data-editor-format="video" aria-label="Video" id="video"></button>
        </div>
        """;

    private const string MediaForm = """
        <div class="editor-media" data-editor-media hidden id="media-form">
          <span data-editor-media-for="image" id="for-image">Image</span>
          <span data-editor-media-for="video" id="for-video">Video</span>
          <input class="form-input" type="url" data-editor-media-url aria-label="Address" id="media-url" />
          <input class="form-input" type="text" data-editor-media-alt aria-label="Description" id="media-alt" />
          <input class="form-input" type="number" min="1" data-editor-media-width aria-label="Width" id="media-width" />
          <input class="form-input" type="number" min="1" data-editor-media-height aria-label="Height" id="media-height" />
          <button class="btn btn--sm" type="button" data-editor-media-save id="media-save">Insert</button>
          <button class="btn btn--ghost btn--sm" type="button" data-editor-media-cancel id="media-cancel">Cancel</button>
        </div>
        """;

    private static string MediaEditor(string value = "") => Editor(value, toolbar: MediaToolbar, link: MediaForm);

    private static Task<string> Html(IPage page) =>
        page.EvaluateAsync<string>("() => sednaUi.editor.get('note').then(e => e.html())");

    /// <summary>
    /// Quill writes the value of its own formula and video into the HTML as it is, unescaped. The editor holds no formula, and its video is
    /// its own, so markup in either value does not reach the field.
    /// </summary>
    [Fact]
    public async Task Markup_in_the_value_of_a_formula_or_a_video_never_reaches_the_field()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor());
        await Js.Run(page, """
            () => { document.getElementById('note-value').value =
                '<p>kept</p>' +
                '<p><span class="ql-formula" data-value="&lt;img src=x onerror=alert(1)&gt;">f</span></p>' +
                '<iframe class="ql-video" src="https://example.com/&quot;&gt;&lt;img src=x onerror=alert(1)&gt;"></iframe>' +
                '<video src="https://example.com/a.mp4?&quot;&gt;&lt;img src=x onerror=alert(1)&gt;"></video>'; }
            """);
        await TypeAtEnd(page, "!");
        foreach (var html in new[] { await Html(page), await Value(page) })
        {
            Assert.Contains("kept", html, StringComparison.Ordinal);
            // Parsed, as a page that shows the value parses it.
            Assert.Equal(0, await page.EvaluateAsync<int>("html => new DOMParser().parseFromString(html, 'text/html').querySelectorAll('img, iframe, [onerror]').length", html));
        }
    }

    [Fact]
    public async Task An_image_and_a_video_in_the_value_survive_the_round_trip()
    {
        if (NoBrowser) return;
        const string html = """<p>Before <img src="https://example.com/chart.png" alt="Orders by week" width="320"> after</p><video controls="" src="https://example.com/clip.mp4" aria-label="The new checkout"></video><p>End</p>""";
        var page = await OpenEditor(MediaEditor(System.Net.WebUtility.HtmlEncode(html)));

        Assert.Equal(html, await Html(page));
        await TypeAtEnd(page, "!");
        Assert.Equal(html.Replace("<p>End</p>", "<p>End!</p>", StringComparison.Ordinal), await Value(page));
        // The video never plays by itself.
        Assert.False(await page.EvaluateAsync<bool>("() => document.querySelector('.ql-editor video').autoplay"));
    }

    [Fact]
    public async Task A_video_written_with_a_source_element_keeps_its_address()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor(System.Net.WebUtility.HtmlEncode(
            """<video controls autoplay><source src="/media/clip.webm" type="video/webm"></video>""")));
        Assert.Equal("""<video controls="" src="/media/clip.webm"></video>""", await Html(page));
        // Written back as it was: the line Quill keeps after a closing video is not the reader's.
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => e.set(e.html()))");
        Assert.Equal("""<video controls="" src="/media/clip.webm"></video>""", await Value(page));
    }

    [Fact]
    public async Task An_editor_whose_toolbar_offers_no_media_cuts_it_away()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor(System.Net.WebUtility.HtmlEncode(
            """<p>A<img src="https://example.com/a.png">picture</p><video controls src="https://example.com/a.mp4"></video>""")));
        Assert.Equal("<p>Apicture</p>", await Html(page));
    }

    [Fact]
    public async Task A_pasted_image_or_video_from_an_address_the_editor_cannot_show_is_dropped()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor());
        await Js.Run(page, """
            () => sednaUi.editor.get('note').then(e => e.set(
                '<p>a<img src="data:image/png;base64,iVBORw0KGgo=">b<img src="javascript:alert(1)">c<img src="/kept.png">d</p>' +
                '<video src="javascript:alert(1)"></video><video src="https://example.com/kept.mp4" autoplay onplay="alert(1)"></video>'))
            """);
        Assert.Equal("""<p>abc<img src="/kept.png">d</p><video controls="" src="https://example.com/kept.mp4"></video>""", await Value(page));
    }

    [Fact]
    public async Task A_pasted_file_is_not_inlined_and_a_pasted_picture_keeps_its_address()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;x&lt;/p&gt;"));
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.DocumentEnd);

        // A file alone — dropped from the desktop, a screenshot — is the app's to upload.
        await Paste(page, html: null);
        Assert.Equal("<p>x</p>", await Value(page));

        // A picture copied from a page carries its HTML beside the file: the address is kept.
        await Paste(page, html: """<img src="https://example.com/copied.png" alt="Copied">""");
        Assert.Equal("""<p>x<img src="https://example.com/copied.png" alt="Copied"></p>""", await Value(page));
    }

    private static Task Paste(IPage page, string? html) => Js.Run(page, """
        html => {
            const data = new DataTransfer();
            data.items.add(new File([new Uint8Array([137, 80, 78, 71])], 'shot.png', { type: 'image/png' }));
            if (html) data.setData('text/html', html);
            document.querySelector('.ql-editor p').dispatchEvent(
                new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
        }
        """, html);

    [Fact]
    public async Task The_image_control_opens_the_apps_media_form_and_enter_inserts_at_the_caret()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;Week 12&lt;/p&gt;"));
        await Js.Run(page, "() => { window.asked = []; document.addEventListener('sedna-editor-media', e => asked.push(e.detail)); }");
        await TypeAtEnd(page, ":");

        await page.Locator("#image").ClickAsync();
        await Assertions.Expect(page.Locator("#media-form")).ToBeVisibleAsync();
        Assert.Equal("image", await page.Locator("#media-form").GetAttributeAsync("data-editor-media-kind"));
        await Assertions.Expect(page.Locator("#for-image")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#for-video")).ToBeHiddenAsync();
        Assert.Equal("media-url", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Equal("""[{"kind":"image","src":"","alt":"","width":null,"height":null}]""", await page.EvaluateAsync<string>("() => JSON.stringify(asked)"));

        // An address the editor would not keep is refused where it was typed.
        await page.Locator("#media-url").FillAsync("javascript:alert(1)");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("true", await page.Locator("#media-url").GetAttributeAsync("aria-invalid"));
        await Assertions.Expect(page.Locator("#media-form")).ToBeVisibleAsync();

        await page.Locator("#media-url").FillAsync("https://example.com/week-12.png");
        await page.Locator("#media-alt").FillAsync("Orders in week 12");
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(page.Locator("#media-form")).ToBeHiddenAsync();
        Assert.Equal("""<p>Week 12:<img src="https://example.com/week-12.png" alt="Orders in week 12"></p>""", await Value(page));
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('ql-editor')"));
        // Inserting is an act, not a state of the text.
        Assert.Null(await Pressed(page, "image"));

        // Opened on the image, the form holds it, and Insert replaces it.
        await page.Keyboard.PressAsync("Shift+ArrowLeft");
        await page.Locator("#image").ClickAsync();
        await Assertions.Expect(page.Locator("#media-url")).ToHaveValueAsync("https://example.com/week-12.png");
        await Assertions.Expect(page.Locator("#media-alt")).ToHaveValueAsync("Orders in week 12");
        await page.Locator("#media-url").FillAsync("/charts/week-12.png");
        await page.Locator("#media-save").ClickAsync();
        Assert.Equal("""<p>Week 12:<img src="/charts/week-12.png" alt="Orders in week 12"></p>""", await Value(page));
    }

    [Fact]
    public async Task The_video_control_inserts_a_video_block_with_controls()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;Watch this&lt;/p&gt;"));
        await TypeAtEnd(page, "");
        await page.Locator("#video").ClickAsync();
        await Assertions.Expect(page.Locator("#for-video")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#for-image")).ToBeHiddenAsync();
        await page.Locator("#media-url").FillAsync("https://example.com/tour.webm");
        await page.Locator("#media-alt").FillAsync("A tour of the queue");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("""<p>Watch this</p><video controls="" src="https://example.com/tour.webm" aria-label="A tour of the queue"></video>""", await Value(page));
    }

    [Fact]
    public async Task An_app_that_cancels_the_media_event_answers_with_its_own_address()
    {
        if (NoBrowser) return;
        // The app opens its own dialog — an upload — instead of the form, then inserts.
        var page = await OpenEditor(MediaEditor("&lt;p&gt;Ab&lt;/p&gt;"));
        await Js.Run(page, "() => document.addEventListener('sedna-editor-media', e => e.preventDefault())");
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.DocumentEnd);
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Locator("#image").ClickAsync();
        await Assertions.Expect(page.Locator("#media-form")).ToBeHiddenAsync();
        await Js.Run(page, "() => document.activeElement.blur()");

        var state = await page.EvaluateAsync<JsonElement>(
            "() => sednaUi.editor.invoke('note', 'image', ['/uploads/receipt.jpg', 'The receipt'])");
        Assert.Equal("""<p>A<img src="/uploads/receipt.jpg" alt="The receipt">b</p>""", state.GetProperty("html").GetString());
        Assert.Equal(state.GetProperty("html").GetString(), await Value(page));

        await page.EvaluateAsync<JsonElement>("() => sednaUi.editor.invoke('note', 'video', ['https://example.com/a.mp4', ''])");
        Assert.EndsWith("""<video controls="" src="https://example.com/a.mp4"></video><p>b</p>""", await Value(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_insert_the_editor_cannot_keep_answers_null_and_changes_nothing()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;x&lt;/p&gt;"));
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.editor.invoke('note', 'image', ['javascript:alert(1)', '']).then(r => r === null)"));
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.editor.invoke('note', 'video', ['data:video/mp4;base64,AAAA', '']).then(r => r === null)"));
        Assert.Equal("<p>x</p>", await Html(page));

        // An editor that offers no images takes none from a call either.
        var plain = await OpenEditor(Editor("&lt;p&gt;x&lt;/p&gt;"));
        Assert.True(await plain.EvaluateAsync<bool>("() => sednaUi.editor.invoke('note', 'image', ['https://example.com/a.png', '']).then(r => r === null)"));
    }

    // ── The size of an image or a video ───────────────────────────────────────

    [Fact]
    public async Task The_media_form_reads_and_writes_the_size_and_empty_removes_the_attribute()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;Week 12&lt;/p&gt;"));
        await Js.Run(page, "() => { window.asked = []; document.addEventListener('sedna-editor-media', e => asked.push(e.detail)); }");
        await TypeAtEnd(page, ":");

        // A new image: both fields start empty, and a size typed is written as the attributes.
        await page.Locator("#image").ClickAsync();
        await Assertions.Expect(page.Locator("#media-width")).ToHaveValueAsync("");
        await page.Locator("#media-url").FillAsync("https://example.com/poster.png");
        await page.Locator("#media-width").FillAsync("320");
        await page.Locator("#media-height").FillAsync("200");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("""<p>Week 12:<img src="https://example.com/poster.png" width="320" height="200"></p>""", await Value(page));

        // Opened on it, the form holds the size, and the event names it.
        await page.Keyboard.PressAsync("Shift+ArrowLeft");
        await page.Locator("#image").ClickAsync();
        await Assertions.Expect(page.Locator("#media-width")).ToHaveValueAsync("320");
        await Assertions.Expect(page.Locator("#media-height")).ToHaveValueAsync("200");
        Assert.Equal("""{"kind":"image","src":"https://example.com/poster.png","alt":"","width":320,"height":200}""",
            await page.EvaluateAsync<string>("() => JSON.stringify(asked.at(-1))"));

        // Changing one and emptying the other keeps one attribute: the aspect ratio holds.
        await page.Locator("#media-width").FillAsync("160");
        await page.Locator("#media-height").FillAsync("");
        await page.Locator("#media-save").ClickAsync();
        Assert.Equal("""<p>Week 12:<img src="https://example.com/poster.png" width="160"></p>""", await Value(page));

        await page.Keyboard.PressAsync("Shift+ArrowLeft");
        await page.Locator("#image").ClickAsync();
        await page.Locator("#media-width").FillAsync("");
        await page.Locator("#media-save").ClickAsync();
        Assert.Equal("""<p>Week 12:<img src="https://example.com/poster.png"></p>""", await Value(page));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("12.5")]
    [InlineData("1e3")]
    public async Task A_size_that_is_not_a_whole_number_of_pixels_marks_its_field_and_keeps_the_form_open(string typed)
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;x&lt;/p&gt;"));
        await TypeAtEnd(page, "");
        await page.Locator("#image").ClickAsync();
        await page.Locator("#media-url").FillAsync("https://example.com/a.png");
        await page.Locator("#media-height").FillAsync(typed);
        await page.Keyboard.PressAsync("Enter");

        Assert.Equal("true", await page.Locator("#media-height").GetAttributeAsync("aria-invalid"));
        Assert.Null(await page.Locator("#media-width").GetAttributeAsync("aria-invalid"));
        Assert.Null(await page.Locator("#media-url").GetAttributeAsync("aria-invalid"));
        await Assertions.Expect(page.Locator("#media-form")).ToBeVisibleAsync();
        Assert.Equal("media-height", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Equal("<p>x</p>", await Value(page));

        // Typing again clears the mark, and a good number goes in.
        await page.Locator("#media-height").FillAsync("90");
        Assert.Null(await page.Locator("#media-height").GetAttributeAsync("aria-invalid"));
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("""<p>x<img src="https://example.com/a.png" height="90"></p>""", await Value(page));
    }

    [Fact]
    public async Task A_video_takes_a_size_through_the_form_and_the_size_fields_follow_the_kind()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;Watch&lt;/p&gt;"));
        await TypeAtEnd(page, "");
        await page.Locator("#video").ClickAsync();
        await page.Locator("#media-url").FillAsync("https://example.com/a.mp4");
        await page.Locator("#media-width").FillAsync("640");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("""<p>Watch</p><video controls="" src="https://example.com/a.mp4" width="640"></video>""", await Value(page));
    }

    [Fact]
    public async Task A_form_without_the_size_fields_keeps_the_size_of_the_media_it_replaces()
    {
        if (NoBrowser) return;
        var form = MediaForm
            .Replace("""<input class="form-input" type="number" min="1" data-editor-media-width aria-label="Width" id="media-width" />""", "", StringComparison.Ordinal)
            .Replace("""<input class="form-input" type="number" min="1" data-editor-media-height aria-label="Height" id="media-height" />""", "", StringComparison.Ordinal);
        var page = await OpenEditor(Editor(
            System.Net.WebUtility.HtmlEncode("""<p>a<img src="https://example.com/a.png" alt="A" width="320" height="200">b</p>"""),
            toolbar: MediaToolbar, link: form));

        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => e.quill.setSelection(1, 1))");
        await page.Locator("#image").ClickAsync();
        await page.Locator("#media-url").FillAsync("/b.png");
        await page.Locator("#media-save").ClickAsync();
        Assert.Equal("""<p>a<img src="/b.png" alt="A" width="320" height="200">b</p>""", await Value(page));
    }

    [Fact]
    public async Task The_handle_inserts_with_a_size_keeps_it_when_none_is_given_and_removes_it_when_null()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;Ab&lt;/p&gt;"));
        await Js.Run(page, "() => document.addEventListener('sedna-editor-media', e => e.preventDefault())");
        await page.Locator(".ql-editor").ClickAsync();
        await page.Keyboard.PressAsync(Keys.DocumentEnd);
        await page.Keyboard.PressAsync("ArrowLeft");

        await Js.Run(page, "() => sednaUi.editor.invoke('note', 'image', ['/a.png', 'A', 480, null])");
        Assert.Equal("""<p>A<img src="/a.png" alt="A" width="480">b</p>""", await Value(page));
        // The size is numbers on the wire and strings from a script: both are written the same.
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => { e.quill.setSelection(1, 1); return e.insertImage('/b.png', 'B', '300', 150); })");
        Assert.Equal("""<p>A<img src="/b.png" alt="B" width="300" height="150">b</p>""", await Value(page));

        // Not given: the size of the image it replaces. Null: none.
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => { e.quill.setSelection(1, 1); return e.insertImage('/c.png', 'C'); })");
        Assert.Equal("""<p>A<img src="/c.png" alt="C" width="300" height="150">b</p>""", await Value(page));
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => { e.quill.setSelection(1, 1); return e.insertImage('/c.png', 'C', null, null); })");
        Assert.Equal("""<p>A<img src="/c.png" alt="C">b</p>""", await Value(page));

        // A video takes the same.
        await Js.Run(page, "() => sednaUi.editor.invoke('note', 'video', ['https://example.com/a.mp4', 'A tour', 640, 360])");
        Assert.Contains("""<video controls="" src="https://example.com/a.mp4" aria-label="A tour" width="640" height="360"></video>""", await Value(page), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("12.5")]
    [InlineData("50%")]
    [InlineData("wide")]
    public async Task A_size_the_editor_cannot_write_answers_null_and_inserts_nothing(string size)
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor("&lt;p&gt;x&lt;/p&gt;"));
        Assert.True(await page.EvaluateAsync<bool>(
            "s => sednaUi.editor.invoke('note', 'image', ['/a.png', '', s, null]).then(r => r === null)", size));
        Assert.True(await page.EvaluateAsync<bool>(
            "s => sednaUi.editor.invoke('note', 'video', ['/a.mp4', '', null, s]).then(r => r === null)", size));
        Assert.Equal("<p>x</p>", await Html(page));
    }

    [Fact]
    public async Task A_size_in_a_pasted_or_loaded_document_is_kept_and_a_size_removed_stays_removed()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor());
        await Js.Run(page, """
            () => sednaUi.editor.get('note').then(e => e.set(
                '<p><img src="/a.png" width="200" height="100"><img src="/b.png"></p>' +
                '<video src="/a.mp4" width="640" height="360"></video><video src="/b.mp4"></video>'))
            """);
        Assert.Equal("""<p><img src="/a.png" height="100" width="200"><img src="/b.png"></p><video controls="" src="/a.mp4" width="640" height="360"></video><video controls="" src="/b.mp4"></video>""", await Value(page));
    }

    // ── Choosing the media in the document ────────────────────────────────────

    private const string Sized = """<p>Before <img src="https://example.com/chart.png" alt="Orders" width="320" height="200"> after</p>""";
    private const string SizedVideo = """<p>Watch</p><video controls="" src="/missing.mp4" aria-label="A tour" width="320" height="180"></video><p>End</p>""";

    private static string Encoded(string html) => System.Net.WebUtility.HtmlEncode(html);

    [Fact]
    public async Task A_click_on_an_image_chooses_it_and_the_image_control_changes_that_image_not_a_second_one()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor(Encoded(Sized)));
        await Js.Run(page, "() => { window.changes = 0; document.addEventListener('sedna-editor-change', () => changes++); }");

        await page.Locator(".ql-editor img").ClickAsync();
        Assert.Equal("", await page.Locator(".ql-editor img").GetAttributeAsync("data-editor-selected"));
        // Choosing is not a change to the document: nothing is written, and the value has no mark.
        Assert.Equal(0, await page.EvaluateAsync<int>("() => changes"));
        Assert.DoesNotContain("data-editor-selected", await Value(page), StringComparison.Ordinal);

        await page.Locator("#image").ClickAsync();
        await Assertions.Expect(page.Locator("#media-url")).ToHaveValueAsync("https://example.com/chart.png");
        await Assertions.Expect(page.Locator("#media-width")).ToHaveValueAsync("320");
        await Assertions.Expect(page.Locator("#media-height")).ToHaveValueAsync("200");
        // The mark stays while the form is open on it.
        Assert.Equal("", await page.Locator(".ql-editor img").GetAttributeAsync("data-editor-selected"));

        await page.Locator("#media-width").FillAsync("160");
        await page.Locator("#media-save").ClickAsync();
        Assert.Equal("""<p>Before <img src="https://example.com/chart.png" alt="Orders" width="160" height="200"> after</p>""", await Value(page));
        Assert.Equal(1, await page.Locator(".ql-editor img").CountAsync());
        Assert.Null(await page.Locator(".ql-editor img").GetAttributeAsync("data-editor-selected"));
    }

    [Fact]
    public async Task A_click_elsewhere_or_typing_lets_the_image_go_and_the_control_then_adds_one()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor(Encoded(Sized)));
        await page.Locator(".ql-editor img").ClickAsync();
        Assert.Equal("", await page.Locator(".ql-editor img").GetAttributeAsync("data-editor-selected"));

        // Typing replaces the selected image, as it does any selection; the mark goes with it.
        await page.Keyboard.TypeAsync("x");
        Assert.Equal(0, await page.Locator(".ql-editor img").CountAsync());

        await Js.Run(page, "h => sednaUi.editor.get('note').then(e => e.set(h))", Sized);
        await page.Locator(".ql-editor img").ClickAsync();
        await page.Locator(".ql-editor p").ClickAsync(new() { Position = new() { X = 4, Y = 6 } });
        Assert.Null(await page.Locator(".ql-editor img").GetAttributeAsync("data-editor-selected"));

        // With nothing chosen the control is a new image, as before.
        await page.Locator("#image").ClickAsync();
        await Assertions.Expect(page.Locator("#media-url")).ToHaveValueAsync("");
    }

    [Fact]
    public async Task A_click_on_the_frame_of_a_video_chooses_it_and_the_video_control_changes_that_video()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor(Encoded(SizedVideo)));

        // The top of the frame, clear of the browser's own controls along the bottom.
        await page.Locator(".ql-editor video").ClickAsync(new() { Position = new() { X = 160, Y = 20 } });
        Assert.Equal("", await page.Locator(".ql-editor video").GetAttributeAsync("data-editor-selected"));

        await page.Locator("#video").ClickAsync();
        await Assertions.Expect(page.Locator("#media-url")).ToHaveValueAsync("/missing.mp4");
        await Assertions.Expect(page.Locator("#media-width")).ToHaveValueAsync("320");
        await Assertions.Expect(page.Locator("#media-height")).ToHaveValueAsync("180");
        await page.Locator("#media-width").FillAsync("640");
        await page.Locator("#media-height").FillAsync("");
        await page.Locator("#media-save").ClickAsync();

        Assert.Equal("""<p>Watch</p><video controls="" src="/missing.mp4" aria-label="A tour" width="640"></video><p>End</p>""", await Value(page));
        Assert.Equal(1, await page.Locator(".ql-editor video").CountAsync());
    }

    [Fact]
    public async Task Shift_arrow_from_the_line_after_a_video_or_before_it_chooses_it()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor(Encoded(SizedVideo)));

        // From the line after it, towards it.
        await page.Locator(".ql-editor > p").Last.ClickAsync();
        await page.Keyboard.PressAsync(Keys.LineStart);
        await page.Keyboard.PressAsync("Shift+ArrowLeft");
        Assert.Equal("", await page.Locator(".ql-editor video").GetAttributeAsync("data-editor-selected"));
        await page.Locator("#video").ClickAsync();
        await Assertions.Expect(page.Locator("#media-url")).ToHaveValueAsync("/missing.mp4");
        await page.Keyboard.PressAsync("Escape");
    }

    [Fact]
    public async Task Shift_right_from_the_end_of_the_line_before_a_video_chooses_it()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor(Encoded(SizedVideo)));
        await page.Locator(".ql-editor > p").First.ClickAsync();
        await page.Keyboard.PressAsync(Keys.LineEnd);
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        Assert.Equal("", await page.Locator(".ql-editor video").GetAttributeAsync("data-editor-selected"));
        await page.Keyboard.PressAsync("ArrowLeft");
        await Assertions.Expect(page.Locator(".ql-editor video")).Not.ToHaveAttributeAsync("data-editor-selected", "");
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task The_chosen_media_is_outlined_in_the_focus_ring_in_both_variants(string variant)
    {
        if (NoBrowser) return;
        var page = await OpenEditor(MediaEditor(Encoded(Sized)));
        await Js.Run(page, "v => document.documentElement.setAttribute('data-variant', v)", variant);
        await page.Locator(".ql-editor img").ClickAsync();

        var outline = await page.EvaluateAsync<string[]>(
            "() => { const c = getComputedStyle(document.querySelector('.ql-editor img')); const probe = document.createElement('i'); probe.style.color = 'var(--focus-ring)'; document.body.append(probe); const ring = getComputedStyle(probe).color; probe.remove(); return [c.outlineStyle, c.outlineWidth, c.outlineColor, ring]; }");
        Assert.Equal("solid", outline[0]);
        Assert.Equal("2px", outline[1]);
        Assert.Equal(outline[3], outline[2]);
        Assert.NotEqual(0, await ColourReader.Alpha(page, outline[2]));
    }

    // ── The textarea's own state ──────────────────────────────────────────────

    [Fact]
    public async Task The_document_takes_the_textareas_label_placeholder_and_state()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor(textarea: "aria-describedby=\"hint\"") + """<span id="hint">Two sentences.</span>""");
        var a11y = await page.EvaluateAsync<string[]>("""
            () => { const r = document.querySelector('.ql-editor');
                    return [r.getAttribute('role'), r.getAttribute('aria-multiline'), r.getAttribute('aria-labelledby'),
                            r.getAttribute('aria-describedby'), r.dataset.placeholder, r.getAttribute('aria-readonly')]; }
            """);
        Assert.Equal(["textbox", "true", "note-label", "hint", "Write it here", "false"], a11y);

        await Js.Run(page, "() => { document.getElementById('note-value').disabled = true; }");
        await page.WaitForFunctionAsync("() => document.querySelector('.ql-editor').getAttribute('aria-readonly') === 'true'");
        Assert.Equal("false", await page.EvaluateAsync<string>("() => document.querySelector('.ql-editor').getAttribute('contenteditable')"));
        Assert.True(await page.Locator("#undo").IsDisabledAsync());
    }

    // ── A form ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_form_posts_the_document_under_the_textareas_name()
    {
        if (NoBrowser) return;
        var page = await OpenEditor($"""<form method="post" action="/notes" id="f">{Editor("&lt;p&gt;Hi&lt;/p&gt;")}<button type="submit" id="send">Send</button></form>""");
        await TypeAtEnd(page, " there");
        var posted = page.WaitForRequestAsync(r => r.Method == "POST" && r.Url.EndsWith("/notes", StringComparison.Ordinal));
        await page.Locator("#send").ClickAsync();
        var body = Uri.UnescapeDataString(((await posted).PostData ?? "").Replace('+', ' '));
        Assert.Equal("note=<p>Hi there</p>", body);
    }

    [Fact]
    public async Task A_required_editor_that_is_empty_stops_the_submit_and_takes_the_focus()
    {
        if (NoBrowser) return;
        var page = await OpenEditor($"""<form method="post" action="/notes" id="f">{Editor(textarea: "required")}<button type="submit" id="send">Send</button></form>""");
        Assert.Equal("true", await page.EvaluateAsync<string>("() => document.querySelector('.ql-editor').getAttribute('aria-required')"));

        await page.Locator("#send").ClickAsync();
        Assert.Equal("true", await page.Locator("#note").GetAttributeAsync("aria-invalid"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('ql-editor')"));
        Assert.DoesNotContain(Requests, r => r.Method == "POST");

        await page.Keyboard.TypeAsync("Now it has one.");
        Assert.Null(await page.Locator("#note").GetAttributeAsync("aria-invalid"));
    }

    [Fact]
    public async Task A_form_reset_puts_the_document_back()
    {
        if (NoBrowser) return;
        var page = await OpenEditor($"""<form id="f">{Editor("&lt;p&gt;Start&lt;/p&gt;")}<button type="reset" id="reset">Reset</button></form>""");
        await TypeAtEnd(page, " and more");
        await page.Locator("#reset").ClickAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('.ql-editor').textContent === 'Start'");
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_page_without_an_editor_never_fetches_the_engine()
    {
        if (NoBrowser) return;
        var page = await Open("<p>No editor here.</p>", head: StylesheetTag);
        // Every request the page makes has been made once the network has been quiet.
        await page.WaitForLoadStateAsync(Microsoft.Playwright.LoadState.NetworkIdle);
        await Js.Frames(page);
        Assert.DoesNotContain(Requests, r => r.Url.Contains("/lib/quill/", StringComparison.Ordinal) || r.Url.EndsWith("Sedna.UI.editor.js", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Markup_without_a_textarea_is_an_error_state_not_an_exception_on_the_page()
    {
        if (NoBrowser) return;
        var page = await Open("""<div class="editor" data-editor data-editor-eager id="broken"><div class="editor-body"></div></div>""", head: StylesheetTag);
        await page.WaitForFunctionAsync("() => document.getElementById('broken').dataset.editorState === 'error'");
    }

    [Fact]
    public async Task An_id_with_no_editor_answers_null()
    {
        if (NoBrowser) return;
        var page = await Open("<p>No editor here.</p>", head: StylesheetTag);
        Assert.True(await page.EvaluateAsync<bool>("() => sednaUi.editor.invoke('nothing', 'state').then(r => r === null)"));
    }

    // ── The slash menu ────────────────────────────────────────────────────────

    // The toolbar offers a heading and a bulleted list, not a quote: the quote item is never shown.
    private const string SlashMenu = """
        <div class="menu editor-slash" data-editor-slash hidden aria-label="Turn the line into" id="slash">
          <div class="menu-label" id="slash-label">Turn into</div>
          <button class="menu-item" type="button" tabindex="-1" data-editor-block="paragraph" id="s-text"><span>Text</span></button>
          <button class="menu-item" type="button" tabindex="-1" data-editor-block="header" value="2" id="s-head"><span>Heading</span></button>
          <button class="menu-item" type="button" tabindex="-1" data-editor-block="list" value="bullet" id="s-list"><span>Bulleted list</span></button>
          <button class="menu-item" type="button" tabindex="-1" data-editor-block="blockquote" id="s-quote"><span>Quote</span></button>
        </div>
        """;

    private async Task<IPage> OpenSlash(string value = "", string dir = "ltr")
    {
        var page = await OpenEditor($"<div dir=\"{dir}\" style=\"width:560px\">" + Editor(value, link: LinkForm + SlashMenu) + "</div>");
        await page.Locator(".ql-editor").ClickAsync(new() { Position = new() { X = 6, Y = 6 } });
        await page.Keyboard.PressAsync(Keys.DocumentEnd);
        return page;
    }

    private static Task<bool> SlashOpen(IPage page) =>
        page.EvaluateAsync<bool>("() => !document.getElementById('slash').hidden");

    private static Task<string[]> SlashShown(IPage page) =>
        page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('#slash .menu-item')].filter(i => !i.hidden).map(i => i.id)");

    private static Task<string?> SlashActive(IPage page) =>
        page.EvaluateAsync<string?>("() => document.querySelector('#slash [data-active]')?.id ?? null");

    [Fact]
    public async Task Slash_at_the_start_of_a_line_opens_the_apps_menu_with_only_what_the_editor_takes()
    {
        if (NoBrowser) return;
        var page = await OpenSlash();
        Assert.False(await SlashOpen(page));

        await page.Keyboard.TypeAsync("/");
        await page.WaitForFunctionAsync("() => !document.getElementById('slash').hidden");
        Assert.Equal(["s-text", "s-head", "s-list"], await SlashShown(page));
        Assert.Equal("s-text", await SlashActive(page));
        Assert.Equal("s-text", await page.EvaluateAsync<string>("() => document.querySelector('.ql-editor').getAttribute('aria-activedescendant')"));
        Assert.Equal("listbox", await page.GetAttributeAsync("#slash", "role"));
        Assert.Equal("option", await page.GetAttributeAsync("#s-head", "role"));
        // The focus stays in the document.
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('ql-editor')"));
        // Under the line the "/" is on.
        var caret = await page.EvaluateAsync<double>("() => document.querySelector('.ql-editor p').getBoundingClientRect().bottom");
        var menu = (await page.Locator("#slash").BoundingBoxAsync())!;
        Assert.True(menu.Y >= caret - 0.5, $"The menu at {menu.Y} is not under the line ending at {caret}.");
    }

    [Fact]
    public async Task Typing_after_the_slash_filters_the_menu_and_hides_its_headings()
    {
        if (NoBrowser) return;
        var page = await OpenSlash();
        await page.Keyboard.TypeAsync("/he");
        await page.WaitForFunctionAsync("() => !document.getElementById('slash').hidden");

        Assert.Equal(["s-head"], await SlashShown(page));
        Assert.Equal("s-head", await SlashActive(page));
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('slash-label').hidden"));

        await page.Keyboard.TypeAsync("zz");
        await page.WaitForFunctionAsync("() => document.getElementById('slash').hidden");
        Assert.Null(await page.EvaluateAsync<string?>("() => document.querySelector('.ql-editor').getAttribute('aria-activedescendant')"));
    }

    [Fact]
    public async Task Enter_turns_the_line_into_the_chosen_block_and_takes_the_slash_away()
    {
        if (NoBrowser) return;
        var page = await OpenSlash();
        await page.Keyboard.TypeAsync("/head");
        await page.WaitForFunctionAsync("() => !document.getElementById('slash').hidden");
        await page.Keyboard.PressAsync("Enter");

        Assert.False(await SlashOpen(page));
        await page.Keyboard.TypeAsync("Shift handover");
        Assert.Equal("<h2>Shift handover</h2>", await Value(page));
        Assert.Equal("true", await Pressed(page, "h2"));
    }

    [Fact]
    public async Task The_arrows_choose_and_the_rest_of_the_line_keeps_its_text()
    {
        if (NoBrowser) return;
        var page = await OpenSlash("&lt;p&gt;Reserve lines&lt;/p&gt;");
        await page.Keyboard.TypeAsync(" /");
        await page.WaitForFunctionAsync("() => !document.getElementById('slash').hidden");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("s-list", await SlashActive(page));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("s-text", await SlashActive(page));   // it wraps
        await page.Keyboard.PressAsync("ArrowUp");
        Assert.Equal("s-list", await SlashActive(page));
        await page.Keyboard.PressAsync("Enter");

        Assert.Equal("<ul><li>Reserve lines </li></ul>", await Value(page));
    }

    [Fact]
    public async Task Escape_closes_it_and_Enter_is_a_new_line_again()
    {
        if (NoBrowser) return;
        var page = await OpenSlash();
        await page.Keyboard.TypeAsync("/he");
        await page.WaitForFunctionAsync("() => !document.getElementById('slash').hidden");
        await page.Keyboard.PressAsync("Escape");
        Assert.False(await SlashOpen(page));

        // The same word stays closed as it goes on.
        await page.Keyboard.TypeAsync("a");
        await Js.Frames(page);
        Assert.False(await SlashOpen(page));
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("next");
        Assert.Equal("<p>/hea</p><p>next</p>", await Value(page));
    }

    [Fact]
    public async Task A_slash_inside_a_word_opens_nothing_and_a_press_on_an_item_applies_it()
    {
        if (NoBrowser) return;
        var page = await OpenSlash();
        await page.Keyboard.TypeAsync("and/or");
        await Js.Frames(page);
        Assert.False(await SlashOpen(page));

        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("/");
        await page.WaitForFunctionAsync("() => !document.getElementById('slash').hidden");
        await page.Locator("#s-list").ClickAsync();

        Assert.False(await SlashOpen(page));
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('ql-editor')"));
        await page.Keyboard.TypeAsync("first");
        Assert.Equal("<p>and/or</p><ul><li>first</li></ul>", await Value(page));
    }

    [Fact]
    public async Task In_rtl_the_menu_lines_up_with_the_slash_from_the_right()
    {
        if (NoBrowser) return;
        var page = await OpenSlash(dir: "rtl");
        await page.Keyboard.TypeAsync("/");
        await page.WaitForFunctionAsync("() => !document.getElementById('slash').hidden");

        var right = await page.EvaluateAsync<double[]>("""
            () => [document.querySelector('.ql-editor').getBoundingClientRect().right,
                   document.getElementById('slash').getBoundingClientRect().right]
            """);
        Assert.True(Math.Abs(right[0] - right[1]) < 40, $"The menu ends at {right[1]}, the line at {right[0]}.");
    }

    [Fact]
    public async Task A_character_of_two_units_that_does_not_fit_is_left_out_whole()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor(textarea: "maxlength=\"5\""));
        await TypeAtEnd(page, "abcd");
        await page.Keyboard.InsertTextAsync("\U0001F600");
        Assert.Equal("<p>abcd</p>", await Value(page));
    }

    [Fact]
    public async Task A_label_is_wired_once_however_often_the_textarea_changes_and_not_while_it_is_disabled()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor());
        await Js.Run(page, """
            () => {
                const label = document.getElementById('note-label'), add = label.addEventListener, remove = label.removeEventListener;
                window.live = 0;
                label.addEventListener = function () { live++; return add.apply(this, arguments); };
                label.removeEventListener = function () { live--; return remove.apply(this, arguments); };
            }
            """);
        foreach (var (disabled, editable) in new[] { (true, "false"), (false, "true"), (true, "false") })
        {
            await Js.Run(page, "d => { document.getElementById('note-value').disabled = d; }", disabled);
            await page.WaitForFunctionAsync("e => document.querySelector('.ql-editor').getAttribute('contenteditable') === e", editable);
        }
        // The one of the start went, and one is there.
        Assert.Equal(0, await page.EvaluateAsync<int>("() => live"));
        const string Taken = "() => !document.getElementById('note-label').dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }))";
        Assert.False(await page.EvaluateAsync<bool>(Taken));
        await Js.Run(page, "() => { document.getElementById('note-value').disabled = false; }");
        await page.WaitForFunctionAsync("() => document.querySelector('.ql-editor').getAttribute('contenteditable') === 'true'");
        Assert.True(await page.EvaluateAsync<bool>(Taken));
    }

    [Fact]
    public async Task A_chord_with_an_arrow_on_the_toolbar_is_the_browsers()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor());
        await page.FocusAsync("#bold");
        Assert.Empty(await page.EvaluateAsync<string[]>("""
            () => ['altKey', 'ctrlKey', 'metaKey'].filter(mod => !document.getElementById('bold').dispatchEvent(
                new KeyboardEvent('keydown', { key: 'ArrowLeft', [mod]: true, bubbles: true, cancelable: true })))
            """));
    }
}
