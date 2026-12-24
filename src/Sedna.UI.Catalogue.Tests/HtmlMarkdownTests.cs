using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The conversion every page's Markdown is made with: what a page's <c>&lt;main&gt;</c> holds
/// comes out as Markdown, and the demos and chrome around it do not.
/// </summary>
public class HtmlMarkdownTests
{
    private const string Site = "https://www.example.com/";

    private static string Convert(string main) =>
        HtmlMarkdown.FromPage($"<html><body><nav>Sidebar</nav><main class=\"cat-main\">{main}</main><aside>Contents</aside></body></html>", Site)!;

    [Fact]
    public void Only_the_main_element_is_read()
    {
        var md = Convert("<h1>Title</h1>");

        Assert.Equal("# Title\n", md);
        Assert.Null(HtmlMarkdown.FromPage("<html><body><p>No main</p></body></html>", Site));
    }

    [Fact]
    public void A_demo_is_left_out_and_its_code_block_kept_verbatim_in_its_language()
    {
        var md = Convert("""
            <section class="cat-ex"><h2 id="a">Badge<a class="cat-anchor" href="badge#a" aria-label="Link"><i class="ri-links-line"></i></a></h2>
            <p>Say what it is <strong>for</strong>.</p>
            <div class="ex-demo"><span class="badge">Rendered</span></div>
            <div class="code-block"><pre tabindex="0" data-lang="html"><code>&lt;span class=&quot;badge&quot;&gt;Open&lt;/span&gt;
            &lt;!-- kept --&gt;</code></pre><button type="button">Copy</button></div></section>
            """);

        Assert.Equal("""
            ## Badge

            Say what it is **for**.

            ```html
            <span class="badge">Open</span>
            <!-- kept -->
            ```

            """, md);
    }

    [Fact]
    public void A_fence_is_longer_than_any_run_of_backticks_in_the_code()
    {
        var md = Convert("<pre data-lang=\"txt\">a ``` b</pre>");

        Assert.StartsWith("````txt\na ``` b\n````", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Links_become_absolute_and_a_placeholder_link_is_text()
    {
        var md = Convert("""<p><a href="nav#items">Nav</a>, <a href="/table">Table</a>, <a href="https://example.org/x">X</a>, <a href="#">Here</a></p>""");

        Assert.Equal("[Nav](https://www.example.com/nav#items), [Table](https://www.example.com/table), [X](https://example.org/x), Here\n", md);
    }

    [Fact]
    public void Lists_tables_and_inline_code_keep_their_shape()
    {
        var md = Convert("""
            <ul><li>One <code>.card</code></li><li>Two</li></ul>
            <ol><li>First</li><li>Second</li></ol>
            <table class="table"><thead><tr><th>Name</th><th>Use</th></tr></thead>
            <tbody><tr><td><code>.a|b</code></td><td>Pipes</td></tr></tbody></table>
            """);

        Assert.Equal("""
            - One `.card`
            - Two

            1. First
            2. Second

            | Name | Use |
            | --- | --- |
            | `.a\|b` | Pipes |

            """, md);
    }

    [Fact]
    public void A_link_that_holds_blocks_is_one_item_of_a_list()
    {
        var md = Convert("""
            <div class="cat-tiles"><a class="cat-tile" href="/frame"><div><strong>Shell</strong> <span>The frame.</span></div></a>
            <a class="cat-tile" href="/topbar"><div><strong>Topbar</strong> <span>The header.</span></div></a></div>
            """);

        Assert.Equal("""
            - [**Shell** The frame.](https://www.example.com/frame)
            - [**Topbar** The header.](https://www.example.com/topbar)

            """, md);
    }

    [Fact]
    public void Links_with_nothing_between_them_are_a_list()
    {
        var md = Convert("""
            <div><a class="cat-tile" href="/frame"><strong>Shell</strong> <span>The frame.</span></a><a class="cat-tile" href="/topbar"><strong>Topbar</strong></a></div>
            <p>See <a href="/a">A</a> <a href="/b">B</a></p>
            """);

        Assert.Equal("""
            - [**Shell** The frame.](https://www.example.com/frame)
            - [**Topbar**](https://www.example.com/topbar)

            See [A](https://www.example.com/a) [B](https://www.example.com/b)

            """, md);
    }

    [Fact]
    public void Interface_hidden_content_and_scripts_are_left_out()
    {
        var md = Convert("""
            <p>Kept</p><button type="button">Press</button><div hidden><p>Hidden</p></div>
            <div aria-hidden="true">Decor</div><script>var x = "<p>";</script><svg><text>Art</text></svg>
            <div role="tablist"><span>Tab</span></div><div hidden="until-found"><p>Found</p></div>
            """);

        Assert.Equal("Kept\n\nFound\n", md);
    }
}
