using System.Text.Json;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What the rich-text editor writes into its textarea: only the elements and attributes its formats
/// write, and a value for each that is the shape of one.
/// </summary>
/// <remarks>
/// <para>
/// The editor loads whatever the textarea holds and whatever is pasted, cut down to the formats
/// its toolbar offers, and writes the document back as HTML. Quill writes some format values
/// into that HTML as it finds them, so every format here is fed attributes that are not names,
/// both as a stored value and through the handle, and the exported HTML is held to the set below.
/// </para>
/// </remarks>
public class EditorExportTests : ScriptTestBase
{
    private const string Toolbar = """
        <div class="editor-toolbar" role="toolbar" aria-label="Formatting">
          <button type="button" data-editor-format="bold" aria-label="Bold"></button>
          <button type="button" data-editor-format="italic" aria-label="Italic"></button>
          <button type="button" data-editor-format="underline" aria-label="Underline"></button>
          <button type="button" data-editor-format="strike" aria-label="Strike"></button>
          <button type="button" data-editor-format="code" aria-label="Code"></button>
          <button type="button" data-editor-format="script" value="sub" aria-label="Subscript"></button>
          <button type="button" data-editor-format="link" aria-label="Link"></button>
          <button type="button" data-editor-format="header" value="2" aria-label="Heading"></button>
          <button type="button" data-editor-format="blockquote" aria-label="Quote"></button>
          <button type="button" data-editor-format="code-block" aria-label="Code block"></button>
          <button type="button" data-editor-format="list" value="bullet" aria-label="List"></button>
          <button type="button" data-editor-format="align" value="center" aria-label="Align"></button>
          <button type="button" data-editor-format="color" aria-label="Colour"></button>
          <button type="button" data-editor-format="background" aria-label="Background"></button>
          <button type="button" data-editor-format="direction" value="rtl" aria-label="Direction"></button>
          <button type="button" data-editor-format="image" aria-label="Image"></button>
          <button type="button" data-editor-format="video" aria-label="Video"></button>
          <button type="button" data-editor-action="indent" aria-label="Indent"></button>
          <button type="button" data-editor-action="rule" aria-label="Rule"></button>
          <button type="button" data-editor-action="table-insert" aria-label="Table"></button>
        </div>
        """;

    private static string Editor(string value = "", string toolbar = Toolbar, string form = "") => $"""
        <form id="form" onsubmit="return false">
        <div class="editor" data-editor data-editor-eager id="note">
          {toolbar}
          <div class="editor-body prose" data-editor-body></div>
          <textarea id="note-value" name="note" data-editor-value hidden>{value}</textarea>
        </div>
        {form}
        </form>
        """;

    private async Task<IPage> OpenEditor(string value = "", string toolbar = Toolbar, string form = "")
    {
        var page = await Open(Editor(value, toolbar, form), head: StylesheetTag);
        await page.WaitForFunctionAsync("() => document.getElementById('note')?.dataset.editorState === 'ready'");
        return page;
    }

    /// <summary>Sources whose attributes and elements are not the ones the formats write.</summary>
    private static readonly string[] Hostile =
    [
        "<p><strong onclick=\"x()\" style=\"x:y\" class=\"evil\" id=\"z\" data-x=\"1\">b</strong><em onmouseover=x()>i</em><u onclick=x()>u</u><s onclick=x()>s</s><code onclick=x()>c</code><sub onclick=x()>2</sub><sup onclick=x()>3</sup></p>",
        "<p><a href=\"javascript:x()\" onclick=\"x()\">1</a><a href=\"https://e.test\" target=\"_top\" rel=\"opener\" onmouseover=x() title=\"t\" download>2</a><a href=\"data:text/html,<script>x()</script>\">3</a><a href=\"  JaVa&#10;Script:x()\">4</a><a href=\"vbscript:x\">5</a><a href=\"//e.test\">6</a></p>",
        "<p><span style=\"color:red;background:url(javascript:x());x:expression(x());position:fixed\" onclick=x()>1</span><span style=\"color:&quot;><img src=x onerror=x()>\">2</span><span style=\"background-color:red;top:0\" class=\"ql-cursor\">3</span></p>",
        "<p class=\"ql-align-center onclick ql-indent-99 evil\" dir=\"rtl\" onclick=x() id=a style=\"x:y\">1</p><p class=\"ql-direction-rtl\" dir=\"ltr\">2</p><p class=\"ql-indent-9999999\">3</p>",
        "<h1 onclick=x() class=a style=b>h</h1><h2 data-x=1>h</h2><blockquote onclick=x() class=ql-indent-1 style=x>q</blockquote>",
        "<ul><li data-list='x\" onfocus=\"y' onclick=x()>1</li><li data-list=\"checked\" class=\"a\">2</li></ul><ol onclick=x()><li class=\"ql-indent-1 evil\">3</li></ol>",
        "<pre data-language='x\"><img src=x onerror=x()>' onclick=x() class=a>code</pre><pre data-language=\"a b\">x</pre><pre>no language</pre>",
        "<p><img src=x onerror=x() alt='\"><script>x()</script>' width=\"100%\" height=\"1e9\" data-align='\"onfocus=' srcset=\"a 1x\" style=x class=y id=z onclick=x() loading=lazy></p>",
        "<p><img src=\"https://e.test/a.png\" width=\"-1\" height=\"0x10\" alt=\"a\"></p><p><img src=\"https://e.test/a.png\" width=\"99999999999999999999\" height=\"1.5\"></p>",
        "<p><img src=\"javascript:x()\"><img src=\"data:image/svg+xml,<svg onload=x()>\"><img src=\"data:text/html;base64,AAAA\"><img src=\"data:image/png;base64,iVBOR&quot;onerror=x()\"></p>",
        "<video src=\"https://e.test/a.mp4\" poster=\"javascript:x()\" width=\"100%\" height=\"a\" onloadstart=x() autoplay loop muted style=x class=y data-align=\"x\" aria-label='\"><img src=x onerror=x()>'></video>",
        "<video width=\"1e3\" height=\"-5\" poster=\"https://e.test/p.png\" data-align=\"center\"><source src=\"https://e.test/a.mp4\" onerror=x()><track src=x onerror=x()></video>",
        "<video><source src=\"javascript:x()\"></video><video src=\"data:video/mp4;base64,AAAA\"></video>",
        "<table style=\"x:y\" onclick=x() class=a><thead onclick=x()><tr onclick=x() class=b><th data-row=\"x\" onclick=x()>h</th></tr></thead><tbody><tr><td data-row='\"><img src=x onerror=x()>' colspan=9 rowspan=9 style=x onclick=x() class=a>c</td><td data-row=\"row-1\" style=x>d</td></tr></tbody></table>",
        "<hr onclick=x() id=a class=b style=c><hr data-x=1>",
        "<p>a <data value='\"><img src=x onerror=x()>' onclick=x() class=a>@Alex</data> <data value=\"alex.fischer\" style=x>@A</data></p>",
        "<script>x()</script><style>*{}</style><iframe src=\"javascript:x()\"></iframe><object data=x></object><embed src=x><form action=x><input><button>b</button></form><svg onload=x()><script>x()</script></svg><math><mi xlink:href=\"javascript:x()\">x</mi></math><base href=\"//e.test\"><link rel=stylesheet href=x><meta http-equiv=refresh content=\"0;url=x\"><template><img src=x onerror=x()></template><noscript><img src=x onerror=x()></noscript><textarea><img src=x onerror=x()></textarea><title><img src=x onerror=x()></title><marquee onstart=x()>m</marquee><details open ontoggle=x()>d</details><input autofocus onfocus=x()><audio src=x onerror=x() autoplay></audio><div onclick=x() style=\"x:y\"><span onclick=x()>in</span></div>",
        "<p style=\"x:y\" onclick=\"x()\" id=\"a\" class=\"b\" data-x=\"1\" lang=\"x\" title=\"t\" contenteditable tabindex=1 draggable=true hidden>p</p>",
        "<ul><li><input type=checkbox checked onclick=x()> a</li></ul><p><br onclick=x() class=a></p>"
    ];

    /// <summary>
    /// A function from exported HTML to the offences in it: an element or an attribute the formats
    /// do not write, and an attribute whose value is not the shape its format's values take.
    /// </summary>
    private const string Offences = """
        // the allowed set for exported HTML
        (html) => {
          const COLOR = /^(?:color|background-color): (?:rgb\(\d{1,3}, \d{1,3}, \d{1,3}\)|#[0-9a-f]{3,8}|[a-z]{3,20});?$/i; // colour-literal: the shape of a style attribute the editor wrote, not a computed colour
          const rules = {
            H1:[],H2:[],H3:[],H4:[],H5:[],H6:[],P:['class','dir'],STRONG:[],EM:[],U:[],S:[],CODE:[],SUB:[],SUP:[],BLOCKQUOTE:['class'],UL:[],OL:[],
            LI:['data-list','class'],HR:[],BR:[],SPAN:['style'],DATA:['value'],
            A:['href','target','rel'],PRE:['data-language'],IMG:['src','alt','width','height','data-align'],
            VIDEO:['controls','src','width','height','poster','aria-label','data-align'],
            TABLE:['style'],TBODY:[],TR:[],TD:['data-row'],
          };
          const out=[]; const t=document.createElement('template'); t.innerHTML=html;
          const url=v=>/^(?:about:blank$|https?:|mailto:|tel:|sms:|[^:\/?#]*(?:[\/?#]|$))/i.test(v.trim());
          for (const el of t.content.querySelectorAll('*')) {
            const allowed=rules[el.tagName];
            if(!allowed){out.push('element '+el.tagName);continue}
            for (const a of el.attributes) {
              const w=`${el.tagName}[${a.name}=${a.value.slice(0,40)}]`;
              if(!allowed.includes(a.name)){out.push('attr '+w);continue}
              const v=a.value;
              if(a.name==='class'&&!v.split(' ').every(c=>/^ql-(?:align-(?:center|right|justify)|direction-rtl|indent-[1-8])$/.test(c)))out.push('class '+w);
              if(a.name==='dir'&&v!=='rtl')out.push(w);
              if(a.name==='style'&&el.tagName==='SPAN'&&!v.split(/;\s*/).filter(Boolean).every(d=>COLOR.test(d)))out.push('style '+w);
              if(a.name==='style'&&el.tagName==='TABLE'&&v!=='border: 1px solid #000;')out.push('style '+w);
              if(a.name==='data-list'&&!/^(?:checked|unchecked|bullet|ordered)$/.test(v))out.push(w);
              if(a.name==='data-language'&&!/^[A-Za-z0-9][A-Za-z0-9+#._-]{0,31}$/.test(v))out.push(w);
              if(a.name==='data-row'&&!/^(?:row-[a-z0-9]{1,16}|\d{1,6})$/.test(v))out.push(w);
              if(a.name==='data-align'&&!/^(?:start|end|center)$/.test(v))out.push(w);
              if((a.name==='width'||a.name==='height')&&!/^[1-9]\d{0,5}$/.test(v))out.push(w);
              if((a.name==='href'||a.name==='src'||a.name==='poster')&&!(url(v)||/^data:image\/(?:png|jpeg|gif|webp);base64,[A-Za-z0-9+\/=]+$/.test(v)))out.push(w);
              if(a.name==='target'&&v!=='_blank')out.push(w);
              if(a.name==='rel'&&v!=='noopener noreferrer')out.push(w);
            }
          }
          return out;
        }
        """;

    [Fact]
    public async Task Every_format_the_toolbar_offers_exports_only_what_it_writes_whatever_the_source_says()
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        var offences = await page.EvaluateAsync<string[]>($$"""
            async sources => {
                const offences = {{Offences}};
                const editor = await sednaUi.editor.get(document.getElementById('note'));
                const found = [];
                for (const [i, source] of sources.entries()) {
                    // As the app sets a document, and as a stored value arrives in the textarea.
                    editor.set(source);
                    found.push(...offences(editor.html()).map(o => `set #${i}: ${o}`));
                    editor.set('');
                    document.getElementById('note-value').value = source;
                    found.push(...offences(editor.html()).map(o => `stored #${i}: ${o}`));
                }
                return found;
            }
            """, Hostile);

        Assert.True(offences.Length == 0, "The exported HTML carries what no format writes:\n  " + string.Join("\n  ", offences));
    }

    [Fact]
    public async Task Everything_the_formats_write_for_themselves_passes_the_same_check()
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        // The check is only worth something if it lets the editor's own output through.
        var offences = await page.EvaluateAsync<string[]>($$"""
            async () => {
                const offences = {{Offences}};
                const editor = await sednaUi.editor.get(document.getElementById('note'));
                editor.set('<h2>Head</h2><p>a <strong>b</strong> <em>i</em> <u>u</u> <s>s</s> <code>c</code> x<sub>2</sub> y<sup>3</sup> <a href="https://example.com/a">link</a> <span style="color: #ff0000;">red</span> <span style="background-color: #00ff00;">bg</span></p><blockquote>q</blockquote><ul><li>one</li><li data-list="checked">two</li></ul><p class="ql-align-center">centre</p><p class="ql-direction-rtl ql-align-right" dir="rtl">rtl</p><p class="ql-indent-1">ind</p><pre data-language="c#">code</pre><hr><img src="https://example.com/a.png" alt="alt" width="10" height="20" data-align="center"><video controls src="https://example.com/a.mp4" width="10" height="20" poster="https://example.com/p.png" data-align="start"></video><table><tbody><tr><td data-row="row-1">a</td></tr></tbody></table>');
                const html = editor.html();
                const kept = ['<h2>', '<strong>', 'data-list="checked"', 'ql-align-center', 'ql-indent-1', 'data-language="c#"', '<hr>', 'width="10"', 'height="20"', 'data-align="center"', '<video', 'poster=', '<table', '<td data-row='];
                return [...offences(html), ...kept.filter(k => !html.includes(k)).map(k => 'missing ' + k)];
            }
            """);

        Assert.True(offences.Length == 0, string.Join("\n", offences));
    }

    [Theory]
    [InlineData("js", "js")]
    [InlineData("c#", "c#")]
    [InlineData("objective-c", "objective-c")]
    [InlineData("x\"><img src=x onerror=boom()>", "plain")]
    [InlineData("a b", "plain")]
    [InlineData("", "plain")]
    [InlineData("-x", "plain")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456789", "plain")]
    public async Task A_code_blocks_language_is_a_name_or_plain(string language, string expected)
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        var html = await page.EvaluateAsync<string>("""
            async language => {
                const editor = await sednaUi.editor.get(document.getElementById('note'));
                const pre = document.createElement('pre');
                pre.setAttribute('data-language', language);
                pre.textContent = 'a < b && "c"';
                editor.set(pre.outerHTML);
                return editor.html();
            }
            """, language);

        Assert.StartsWith($"<pre data-language=\"{expected}\">", html, StringComparison.Ordinal);
        Assert.Contains("a &lt; b &amp;&amp; &quot;c&quot;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("img", "width", "100%")]
    [InlineData("img", "height", "1e9")]
    [InlineData("img", "width", "-1")]
    [InlineData("img", "height", "0x10")]
    [InlineData("img", "width", "1.5")]
    [InlineData("img", "height", "99999999999999999999")]
    [InlineData("img", "width", "1000000")]
    [InlineData("video", "width", "100%")]
    [InlineData("video", "height", "a")]
    [InlineData("video", "width", "0")]
    public async Task A_size_that_is_not_a_whole_number_of_pixels_is_dropped(string tag, string attribute, string value)
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        var html = await page.EvaluateAsync<string>("""
            async ([tag, attribute, value]) => {
                const editor = await sednaUi.editor.get(document.getElementById('note'));
                const el = document.createElement(tag);
                el.setAttribute('src', tag === 'img' ? 'https://example.com/a.png' : 'https://example.com/a.mp4');
                el.setAttribute(attribute, value);
                editor.set(el.outerHTML);
                return editor.html();
            }
            """, new[] { tag, attribute, value });

        Assert.Contains("<" + tag, html, StringComparison.Ordinal);
        Assert.DoesNotContain(attribute + "=", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("12")]
    [InlineData("999999")]
    public async Task A_size_that_is_a_whole_number_of_pixels_is_kept(string size)
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        var html = await page.EvaluateAsync<string>("""
            async size => {
                const editor = await sednaUi.editor.get(document.getElementById('note'));
                editor.set(`<img src="https://example.com/a.png" width="${size}" height="${size}"><video src="https://example.com/a.mp4" width="${size}" height="${size}"></video>`);
                return editor.html();
            }
            """, size);

        Assert.Equal(4, System.Text.RegularExpressions.Regex.Matches(html, $"(?:width|height)=\"{size}\"").Count);
    }

    [Theory]
    [InlineData("row-ab12", "row-ab12")]
    [InlineData("3", "3")]
    public async Task A_table_cells_row_is_a_name_the_editor_wrote_or_a_number(string row, string expected)
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        var html = await page.EvaluateAsync<string>("""
            async row => {
                const editor = await sednaUi.editor.get(document.getElementById('note'));
                const td = document.createElement('td');
                td.setAttribute('data-row', row);
                td.textContent = 'c';
                editor.set('<table><tbody><tr>' + td.outerHTML + '</tr></tbody></table>');
                return editor.html();
            }
            """, row);

        Assert.Contains($"data-row=\"{expected}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_table_cells_row_that_is_not_a_name_becomes_one_the_editor_makes()
    {
        if (NoBrowser) return;
        var page = await OpenEditor();

        var rows = await page.EvaluateAsync<string[]>("""
            async () => {
                const editor = await sednaUi.editor.get(document.getElementById('note'));
                const td = document.createElement('td');
                td.setAttribute('data-row', '"><img src=x onerror=boom()>');
                td.textContent = 'c';
                editor.set('<table><tbody><tr>' + td.outerHTML + '</tr></tbody></table>');
                return [...new DOMParser().parseFromString(editor.html(), 'text/html').querySelectorAll('td')].map(c => c.getAttribute('data-row'));
            }
            """);

        // The one cell, still there: a cell the editor dropped would leave nothing to match.
        Assert.Matches("^(?:row-[A-Za-z0-9]{1,16}|[0-9]{1,6})$", Assert.Single(rows));
    }
}
