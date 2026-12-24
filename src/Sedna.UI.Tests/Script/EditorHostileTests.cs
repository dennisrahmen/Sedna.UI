using System.Text.Json;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Documents written to run a script, loaded, pasted and read back. Quill's HTML export writes a
/// formula's text and a framed video's address unescaped (CVE-2025-15056): the editor registers a
/// video of its own and accepts no formula, and what every format writes is held here — the value
/// posted, the handle's HTML, and the HTML once a page has rendered it.
/// </summary>
[Collection(ClipboardCollection.Name)]
public class EditorHostileTests : EditorTestBase
{
    private const string Editor = """
        <div class="editor" data-editor data-editor-eager id="note"
             data-editor-formats="bold italic underline strike code script link image video header list blockquote code-block align indent color background table direction divider mention">
          <div class="editor-toolbar" role="toolbar" aria-label="Formatting"><button type="button" data-editor-format="bold" aria-label="Bold"></button></div>
          <div class="editor-body prose" data-editor-body></div>
          <textarea id="note-value" data-editor-value hidden aria-label="Note"></textarea>
        </div>
        """;

    // `hit` is what a script that ran would call.
    public static TheoryData<string, string> Documents => new()
    {
        { "formula", """<p>a<span class="ql-formula" data-value="&lt;img src=x onerror=hit()&gt;">x</span></p>""" },
        { "formula text", """<p><span class="ql-formula" data-value="x">&lt;img src=x onerror=hit()&gt;</span></p>""" },
        { "framed video", """<iframe class="ql-video" src="https://example.com/&quot;&gt;&lt;img src=x onerror=hit()&gt;"></iframe>""" },
        { "video address", """<video src="https://example.com/a.mp4?&quot;&gt;&lt;img src=x onerror=hit()&gt;"></video>""" },
        { "video script address", """<video src="javascript:hit()"></video>""" },
        { "video source", """<video><source src="https://example.com/&quot; onerror=&quot;hit()"></video>""" },
        { "video poster", """<video src="https://example.com/a.mp4" poster="javascript:hit()" aria-label="&quot;&gt;&lt;img src=x onerror=hit()&gt;"></video>""" },
        { "image handler", """<p><img src="x" onerror="hit()" alt="&quot; onerror=&quot;hit()"></p>""" },
        { "image address", """<p><img src="javascript:hit()" alt="a"></p>""" },
        { "image svg", """<p><img src="data:image/svg+xml,&lt;svg onload=hit()&gt;" alt="a"></p>""" },
        { "link", """<p><a href="javascript:hit()">a</a> <a href="https://example.com/&quot; onclick=&quot;hit()">b</a></p>""" },
        { "link tab", "<p><a href=\"java&#9;script:hit()\">a</a></p>" },
        { "script", """<p>a</p><script>hit()</script><svg onload="hit()"></svg><p onclick="hit()">b</p>""" },
        { "code language", """<pre data-language="&quot;&gt;&lt;img src=x onerror=hit()&gt;">code</pre>""" },
        { "code text", """<pre>&lt;/pre&gt;&lt;img src=x onerror=hit()&gt;</pre>""" },
        { "list", """<ol><li data-list="&quot;&gt;&lt;img src=x onerror=hit()&gt;">a</li><li data-list="bullet" onclick="hit()">b</li></ol>""" },
        { "table", """<table><tbody><tr><td data-row="&quot;&gt;&lt;img src=x onerror=hit()&gt;">a</td></tr></tbody></table>""" },
        { "colour", """<p><span style="color: red; background: url(javascript:hit())">a</span></p>""" },
        { "mention", """<p><data class="mention" value="&quot;&gt;&lt;img src=x onerror=hit()&gt;">&lt;img src=x onerror=hit()&gt;</data></p>""" },
        { "text", """<p>&lt;img src=x onerror=hit()&gt;&lt;script&gt;hit()&lt;/script&gt;</p>""" },
    };

    /// <summary>What is wrong with <paramref name="html"/>, by the browser's own reading of it; nothing when it is clean.</summary>
    private static Task<string[]> Faults(IPage page, string html) => page.EvaluateAsync<string[]>("""
        html => {
            const doc = new DOMParser().parseFromString(html, 'text/html');
            const bad = [];
            for (const el of doc.body.querySelectorAll('*')) {
                if (/^(script|iframe|object|embed|svg|math|style|link|meta|base|form)$/i.test(el.localName)) bad.push(el.localName);
                for (const a of el.attributes) {
                    if (/^on/i.test(a.name)) bad.push(el.localName + ' ' + a.name);
                    if (/^(src|href|poster|srcdoc|action)$/.test(a.name) && !/^(https?:|\/\/:0$|about:blank$)/i.test(new URL(a.value, 'https://example.com/').href) && a.value !== '//:0') bad.push(el.localName + ' ' + a.name + '=' + a.value);
                    if (a.name === 'style' && /url\(/i.test(a.value)) bad.push('style ' + a.value);
                }
            }
            return bad;
        }
        """, html);

    private async Task<IPage> OpenGuarded()
    {
        var page = await OpenEditor(Editor);
        await Js.Run(page, "() => { window.hits = 0; window.hit = () => { hits++; }; }");
        return page;
    }

    private static async Task Clean(IPage page, string how)
    {
        // The reader writes: the field holds what the app put there until then.
        Assert.Empty(await Faults(page, await Html(page)));
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => e.insert('x'))");
        foreach (var html in new[] { await Html(page), await Value(page) })
        {
            var faults = await Faults(page, html);
            Assert.True(faults.Length == 0, $"{how}: {string.Join(", ", faults)} in {html}");
            // As an app without a sanitiser shows it.
            await Js.Run(page, "html => { const d = document.createElement('div'); d.innerHTML = html; document.body.append(d); }", html);
        }

        await Js.Frames(page);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.hits"));
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public async Task A_document_written_to_run_a_script_is_loaded_and_read_back_without_one(string name, string html)
    {
        if (NoBrowser) return;
        var page = await OpenGuarded();

        await Js.Run(page, "html => { document.getElementById('note-value').value = html; }", html);
        await Clean(page, $"{name}, bound");

        await Js.Run(page, "html => sednaUi.editor.get('note').then(e => e.set(html))", html);
        await Clean(page, $"{name}, set");

        // And what it gave back is itself a document it loads.
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => e.set(e.html()))");
        await Clean(page, $"{name}, again");
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public async Task A_paste_written_to_run_a_script_brings_none(string name, string html)
    {
        if (NoBrowser) return;
        var page = await OpenGuarded();

        await Js.Run(page, """
            html => {
                const q = document.querySelector('.ql-editor');
                q.focus();
                const data = new DataTransfer();
                data.setData('text/html', html);
                data.setData('text/plain', 'pasted');
                q.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
            }
            """, html);
        await Clean(page, name);
    }

    [Fact]
    public async Task A_formula_is_no_format_of_an_editor_even_when_the_app_names_it()
    {
        if (NoBrowser) return;
        var page = await OpenEditor(Editor.Replace("formats=\"bold", "formats=\"formula bold", StringComparison.Ordinal));
        await Js.Run(page, "() => sednaUi.editor.get('note').then(e => e.set('<p>a<span class=\"ql-formula\" data-value=\"&lt;b&gt;\">b</span></p>'))");
        Assert.DoesNotContain("ql-formula", await Html(page), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<form id=\"f\" novalidate>", "", false)]
    [InlineData("<form id=\"f\">", "formnovalidate", false)]
    [InlineData("<form id=\"f\">", "", true)]
    public async Task A_required_editor_stops_a_submit_only_where_the_browser_would_check(string form, string button, bool stopped)
    {
        if (NoBrowser) return;
        var page = await OpenEditor($"{form}{Editor.Replace("data-editor-value", "data-editor-value required", StringComparison.Ordinal)}<button {button} id=\"go\">Save</button></form>");
        await Js.Run(page, "() => { window.sent = 0; document.getElementById('f').addEventListener('submit', e => { e.preventDefault(); sent++; }); }");
        await page.ClickAsync("#go");
        Assert.Equal(stopped ? 0 : 1, await page.EvaluateAsync<int>("() => window.sent"));
    }
}
