using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A scroller clips and scrolls what is positioned inside it only while it is that element's containing block, so
/// every scroller the stylesheet declares is positioned. Otherwise a <c>.visually-hidden</c> label at the far end of
/// a wide table is laid out against the page, and the page scrolls sideways into nothing.
/// </summary>
public partial class ScrollerContainmentTests : ScriptTestBase
{
    /// <summary>Form controls and embedded documents: they hold no element of the page.</summary>
    private static readonly string[] HoldNothing = [".form-select[multiple]", ".form-select[size]:not([size=\"1\"])", ".pdf-frame > :is(object, iframe, embed)"];

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)] private static partial Regex Comments();
    [GeneratedRegex(@"([^{};]+)\{([^{}]*)\}")] private static partial Regex Rules();
    [GeneratedRegex(@"(?<![\w-])overflow(-[xy]|-inline|-block)?\s*:[^;]*\b(auto|scroll)\b")] private static partial Regex Scrolls();
    [GeneratedRegex(@"(?<![\w-])position\s*:\s*(relative|absolute|fixed|sticky)")] private static partial Regex Positioned();

    [Fact]
    public void Every_scroller_in_the_stylesheet_is_a_containing_block()
    {
        var css = Comments().Replace(Assets.Css, "");
        var scrollers = new HashSet<string>();
        var positioned = new HashSet<string>();
        foreach (Match rule in Rules().Matches(css))
        {
            var selectors = Split(rule.Groups[1].Value);
            if (Scrolls().IsMatch(rule.Groups[2].Value)) scrollers.UnionWith(selectors);
            if (Positioned().IsMatch(rule.Groups[2].Value)) positioned.UnionWith(selectors);
        }
        Assert.NotEmpty(scrollers);
        // `.md-editor .md-preview` is held by `.md-preview`: the last compound is the element.
        var missing = Exemptions.Apply(nameof(HoldNothing),
            scrollers.Where(s => !positioned.Contains(s) && !positioned.Contains(s.Split(' ')[^1])), HoldNothing);
        Assert.True(missing.Count == 0, "Scrollers with no position, to add in 16-frame-page-scroll.css: " + string.Join(", ", missing));
    }

    [GeneratedRegex(@"(?<![\w-])overflow(-y|-block)?\s*:[^;]*\b(auto|scroll)\b")] private static partial Regex ScrollsDown();
    [GeneratedRegex(@"^(\.[\w-]+)( > \.[\w-]+)?(\[[\w-]+\])?$")] private static partial Regex Plain();

    [Fact]
    public async Task Every_scroller_that_is_a_column_keeps_its_childrens_height()
    {
        if (NoBrowser) return;
        var scrollers = Rules().Matches(Comments().Replace(Assets.Css, ""))
            .Where(r => ScrollsDown().IsMatch(r.Groups[2].Value)).SelectMany(r => Split(r.Groups[1].Value))
            .Where(s => Plain().IsMatch(s)).Except(HoldNothing).Distinct().ToArray();
        Assert.Contains(".modal-body", scrollers);
        Assert.Contains(".sedna-scroll", scrollers);
        var (page, _) = await OpenStyled("<div id=\"host\"></div>");
        var shrinks = await page.EvaluateAsync<string[]>("""
            selectors => selectors.filter(selector => {
              const host = document.getElementById('host');
              host.replaceChildren();
              let at = host;
              for (const part of selector.split(' > ')) {
                const box = document.createElement('div');
                box.className = part.replace(/\[.*/, '').slice(1);
                const attribute = part.match(/\[([\w-]+)\]/);
                if (attribute) box.setAttribute(attribute[1], '');
                at.append(box);
                at = box;
              }
              at.classList.add('sedna-col');
              const card = document.createElement('div');
              card.className = 'card';
              at.append(card);
              return getComputedStyle(card).flexShrink !== '0';
            })
            """, scrollers);
        Assert.True(shrinks.Length == 0, "Scrollers whose children shrink in a column, to add in 16-frame-page-scroll.css: " + string.Join(", ", shrinks));
    }

    [Theory]
    [InlineData("modal-body")]
    [InlineData("drawer-body sedna-col")]
    [InlineData("sedna-scroll sedna-col")]
    public async Task A_card_in_a_low_scrolling_column_keeps_its_height_and_the_column_scrolls(string column)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div style="display: flex; flex-direction: column; block-size: 200px">
              <div class="{column}" id="column" tabindex="0" role="group" aria-label="Settings">
                <div class="card" id="card"><div class="card-head"><h3>Retention</h3><button class="btn" type="button">Edit</button></div><div class="card-body"><div style="block-size: 240px"></div></div></div>
                <pre class="code-block" id="code"><code>one</code></pre>
              </div>
            </div>
            """);
        var r = await page.EvaluateAsync<double[]>("() => { const q = id => document.getElementById(id), c = q('card'), s = q('column'); return [c.getBoundingClientRect().height, c.scrollHeight, s.scrollHeight, s.clientHeight]; }");
        Assert.True(r[0] >= r[1], $"the card is {r[0]}px high and holds {r[1]}px.");
        Assert.True(r[2] > r[3], "the column does not scroll.");
    }

    private static IEnumerable<string> Split(string selector)
    {
        var text = string.Join(' ', selector.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.StartsWith(":where(", StringComparison.Ordinal) && text.EndsWith(')')) text = text[7..^1];
        int depth = 0, from = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '(' or '[') depth++;
            else if (text[i] is ')' or ']') depth--;
            else if (text[i] == ',' && depth == 0) { yield return text[from..i].Trim(); from = i + 1; }
        }
        yield return text[from..].Trim();
    }

    [Theory]
    [InlineData("sedna-scroll-x")]
    [InlineData("sedna-scroll-fit")]
    [InlineData("sedna-scroll")]
    public async Task A_hidden_column_head_in_a_wide_table_does_not_widen_the_page(string scroller)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div class="{scroller}" id="frame" tabindex="0" role="group" aria-label="Orders" style="inline-size: 300px">
              <table class="table" style="min-inline-size: 3000px"><thead><tr><th>Order</th><th class="col-fit"><span class="visually-hidden">Delete</span></th></tr></thead>
              <tbody><tr><td>ORD-4212</td><td><button class="btn btn--icon" type="button"><i class="ri-delete-bin-line"></i><span class="visually-hidden">Delete</span></button></td></tr></tbody></table>
            </div>
            """);
        await Js.Frames(page, 3);
        var r = await page.EvaluateAsync<double[]>("() => { const d = document.scrollingElement, f = document.getElementById('frame'); return [d.scrollWidth - d.clientWidth, f.scrollWidth]; }");
        Assert.Equal(0, r[0]);
        Assert.True(r[1] >= 3000);
    }
}
