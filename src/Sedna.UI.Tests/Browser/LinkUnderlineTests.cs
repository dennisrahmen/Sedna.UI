using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// A link in running text is underlined whatever else its class says — no class, an empty one, a text utility, a
/// NavLink's <c>active</c> — and a link that is one of the library's link-like families stays plain.
/// </summary>
public class LinkUnderlineTests : ScriptTestBase
{
    private static readonly string[] Running = ["", "class=\"\"", "class=\"text-sm\"", "class=\"sedna-mt-12\"", "class=\"active\"", "class=\"sedna-push text-sm\""];
    private static readonly string[] Linklike = ["btn", "btn btn--sm", "tab", "nav-link", "nav-link active", "list-row", "card", "chip", "cal-event", "page-link", "menu-item", "page-toc-link", "bottombar-item", "back-link", "brand", "bare-brand", "list-title", "tr-title", "user-trigger"];

    [BrowserFact]
    public async Task Running_text_links_are_underlined_whatever_their_class_and_link_like_families_are_not()
    {
        var body = "<p>" + string.Concat(Running.Select((a, i) => $"<a href=\"#\" id=\"r{i}\" {a}>link</a> "))
            + string.Concat(Linklike.Select((c, i) => $"<a href=\"#\" id=\"k{i}\" class=\"{c}\">x</a> ")) + "</p>";
        var (page, errors) = await OpenStyled(body);
        var lines = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('a')].map(a => a.id + ':' + getComputedStyle(a).textDecorationLine)
            """);
        var running = lines.Where(l => l.StartsWith('r')).ToList();
        var plain = lines.Where(l => l.StartsWith('k')).ToList();
        Assert.All(running, l => Assert.EndsWith(":underline", l, StringComparison.Ordinal));
        Assert.All(plain, l => Assert.DoesNotContain("underline", l, StringComparison.Ordinal));
        Assert.Empty(errors);
    }

    /// <summary><c>TintedTextContrastTests</c> measures --fg on the banner's tint, which is what a link in its words inherits; this holds the link to it.</summary>
    [BrowserFact]
    public async Task A_link_in_a_page_banner_takes_the_words_ink_whatever_class_it_carries()
    {
        var (page, errors) = await OpenStyled("""
            <div class="page-banner page-banner--warn"><div class="page-banner-body">Words <a id="a" href="#">plain</a> <a id="b" class="text-sm" href="#">text</a></div></div>
            """);
        await page.EvaluateAsync<bool>("() => { document.documentElement.setAttribute('data-variant', 'light'); return true; }");
        var colours = await page.EvaluateAsync<string[]>("""
            () => ['a', 'b'].map(i => getComputedStyle(document.getElementById(i)).color).concat([getComputedStyle(document.querySelector('.page-banner-body')).color])
            """);
        Assert.Equal(colours[2], colours[0]);
        Assert.Equal(colours[2], colours[1]);
        Assert.Empty(errors);
    }
}
