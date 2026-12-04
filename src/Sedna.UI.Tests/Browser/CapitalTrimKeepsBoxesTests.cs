using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Centring a word's capitals changes where the word is drawn and never the size of a box.
/// </summary>
/// <remarks>
/// The rule that trims a classless inline element to its capitals puts the trimmed half-leading back as
/// padding, at no specificity. A box an author gives padding of its own — a link set as a block, with
/// padding, a code tint that is a flex item — takes that padding instead, and the trim is then
/// not given back: the box loses the half-leading, and a page's links and code change height. Each element here
/// is measured beside the same element with a class of its own, which the rule does not match.
/// </remarks>
public class CapitalTrimKeepsBoxesTests : ScriptTestBase
{
    // Every tag the trim is given to in a library row, and so every tag a page may set anywhere else.
    private static readonly string[] Tags = ["span", "strong", "b", "em", "small", "time", "abbr", "cite", "data", "output", "q", "s", "u", "var", "a", "code", "kbd", "samp", "mark"];

    private static readonly string[] Styles =
    [
        "",
        "display:block; padding-block:10px",
        "display:block; padding:10px 0",
        "display:inline-block; padding:6px 12px",
    ];

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var tag in Tags) foreach (var style in Styles) data.Add(tag, style);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_box_an_author_pads_is_the_size_it_is_without_the_rule(string tag, string style)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($$"""
            <div style="padding:24px; width:480px">
              <div id="plain" style="display:flex; align-items:flex-start; gap:8px"><{{tag}} style="{{style}}">Capitals</{{tag}}></div>
              <div id="opted" style="display:flex; align-items:flex-start; gap:8px"><{{tag}} class="own" style="{{style}}">Capitals</{{tag}}></div>
              <div id="inline"><{{tag}} style="{{style}}">Capitals</{{tag}}> in a line</div>
              <div id="inline-own"><{{tag}} class="own" style="{{style}}">Capitals</{{tag}}> in a line</div>
            </div>
            """);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);

        async Task<double[]> Size(string parent)
        {
            var b = await page.Locator($"#{parent} > {tag}").BoundingBoxAsync();
            return [b!.Width, b.Height];
        }
        foreach (var (with, without) in new[] { ("plain", "opted"), ("inline", "inline-own") })
        {
            var (a, b) = (await Size(with), await Size(without));
            Assert.True(Math.Abs(a[1] - b[1]) < 0.05 && Math.Abs(a[0] - b[0]) < 0.05,
                $"<{tag} style=\"{style}\"> in #{with} is {a[0]:0.00} x {a[1]:0.00}px; the same box the rule does not match is {b[0]:0.00} x {b[1]:0.00}px.");
        }
        Assert.Empty(errors);
    }

    /// <summary>In a library row, where the trim is given, the box is the size it is without it.</summary>
    [Theory]
    [MemberData(nameof(RowTags))]
    public async Task A_label_in_a_library_row_is_trimmed_and_keeps_its_box(string tag)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($$"""
            <div style="padding:24px; width:480px">
              <div class="sedna-row" id="plain"><{{tag}}>Capitals</{{tag}}></div>
              <div class="sedna-row" id="opted"><{{tag}} class="own">Capitals</{{tag}}></div>
            </div>
            """);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        var trimmed = await page.EvaluateAsync<string>("t => getComputedStyle(document.querySelector('#plain > ' + t)).getPropertyValue('text-box-trim')", tag);
        Assert.True(trimmed.Contains("trim-both", StringComparison.Ordinal), $"text-box-trim of <{tag}> in a .sedna-row is \"{trimmed}\".");
        var a = await page.Locator($"#plain > {tag}").BoundingBoxAsync();
        var b = await page.Locator($"#opted > {tag}").BoundingBoxAsync();
        Assert.True(Math.Abs(a!.Height - b!.Height) < 0.05 && Math.Abs(a.Width - b.Width) < 0.05,
            $"<{tag}> in a .sedna-row is {a.Width:0.00} x {a.Height:0.00}px; with a class of its own, {b.Width:0.00} x {b.Height:0.00}px.");
        Assert.Empty(errors);
    }

    /// <summary>
    /// A label that hides its own overflow — the brand's name, an ellipsis — is a box whose edge cuts what is drawn. Its capitals
    /// sit on its middle, so it is trimmed to them and the half-leading the trim removes is padding inside the edge that cuts:
    /// a trim without that padding leaves the box as the capitals alone and cuts every ascender and descender. The capitals and
    /// ascenders of the same label with its overflow visible draw the same pixels, at any root size.
    /// </summary>
    [Theory]
    [InlineData("brand", 16)]
    [InlineData("brand", 32)]
    [InlineData("truncate-in-row", 16)]
    [InlineData("truncate-in-row", 32)]
    public async Task A_label_that_hides_its_overflow_keeps_the_padding_its_trim_gives_back(string case_, int root)
    {
        if (NoBrowser) return;
        // Capitals and ascenders only: a descender may pass the half-leading of any trimmed box by a fraction of a pixel at a
        // large root, in the same way before and after the trim was scoped.
        const string text = "ACHILLES Dell Tilt";
        var markup = case_ == "brand"
            ? $"""<div class="brand" style="width:360px"><span class="brand-text"><strong id="t">{text}</strong><span class="brand-sub">Northwind Retail</span></span></div>"""
            : $"""<div class="sedna-row" style="width:360px"><span class="text-truncate" id="t">{text}</span></div>""";
        var (page, errors) = await OpenStyled($"""<div style="padding:24px">{markup}</div>""");
        await Js.Run(page, "r => document.documentElement.style.fontSize = r + 'px'", root);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        var m = await page.EvaluateAsync<double[]>("""
            () => {
              const t = document.getElementById('t'), cs = getComputedStyle(t);
              const probe = document.createElement('i'); probe.style.cssText = 'position:absolute; block-size:1lh; inline-size:1cap';
              t.append(probe); const r = probe.getBoundingClientRect(); probe.remove();
              return [cs.getPropertyValue('text-box-trim').includes('trim-both') ? 1 : 0, parseFloat(cs.paddingTop), (r.height - r.width) / 2];
            }
            """);
        Assert.True(m[0] == 0 || m[1] >= m[2] - 0.05,
            $"The label '{case_}' at a {root}px root is trimmed to its capitals with {m[1]:0.00}px of padding, where {m[2]:0.00}px gives the half-leading back.");
        var box = await page.Locator("#t").BoundingBoxAsync();
        var clip = new Microsoft.Playwright.Clip { X = box!.X - 12, Y = box.Y - 12, Width = box.Width + 24, Height = box.Height + 24 };
        var cut = await page.ScreenshotAsync(new() { Clip = clip });
        await Js.Run(page, "() => { const t = document.getElementById('t'); t.style.overflow = 'visible'; t.style.textOverflow = 'clip'; }");
        var whole = await page.ScreenshotAsync(new() { Clip = clip });
        Assert.True(cut.SequenceEqual(whole), $"The label '{case_}' at a {root}px root has ink cut off by its own box ({box.Width:0.00} x {box.Height:0.00}px).");
        Assert.Empty(errors);
    }

    public static TheoryData<string> RowTags()
    {
        var data = new TheoryData<string>();
        foreach (var tag in Tags) data.Add(tag);
        return data;
    }
}
