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

    /// <summary>
    /// A label in a library row that wraps is as tall as its lines, as it is without the trim: the trim takes the half-leading from the
    /// first line and the last, and what gives it back is the same whether there is one line or several.
    /// </summary>
    [Theory]
    [MemberData(nameof(RowTags))]
    public async Task A_label_in_a_library_row_that_wraps_keeps_its_box(string tag)
    {
        if (NoBrowser) return;
        const string words = "Capitals set over several lines of a narrow column so that they wrap more than once";
        var (page, errors) = await OpenStyled($$"""
            <div style="padding:24px; width:480px">
              <div class="sedna-row" id="plain" style="width:200px"><{{tag}} id="t">{{words}}</{{tag}}></div>
              <div class="sedna-row" id="opted" style="width:200px"><{{tag}} id="o" class="own">{{words}}</{{tag}}></div>
            </div>
            """);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        var a = await page.Locator("#t").BoundingBoxAsync();
        var b = await page.Locator("#o").BoundingBoxAsync();
        Assert.True(Math.Abs(a!.Height - b!.Height) < 0.05 && Math.Abs(a.Width - b.Width) < 0.05,
            $"<{tag}> that wraps in a .sedna-row is {a.Width:0.00} x {a.Height:0.00}px; with a class of its own, {b.Width:0.00} x {b.Height:0.00}px.");
        Assert.Empty(errors);
    }

    /// <summary>
    /// A component's own box is the size it is whatever utility follows its class: the label rule is for a tag with no class or a
    /// utility first, and a badge, an avatar or a stale note with <c>sedna-shrink-0</c> after its class is the component's.
    /// </summary>
    [Theory]
    [InlineData("span", "badge")]
    [InlineData("span", "badge badge--lg")]
    [InlineData("span", "avatar avatar--sm")]
    [InlineData("span", "stale")]
    [InlineData("span", "chip")]
    [InlineData("kbd", "kbd")]
    [InlineData("span", "text-truncate")]
    public async Task A_component_with_a_utility_after_its_class_keeps_the_box_it_has_without_it(string tag, string classes)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($$"""
            <div style="padding:24px; width:600px">
              <div class="sedna-row" id="plain"><{{tag}} id="t" class="{{classes}}">Capitals</{{tag}}></div>
              <div class="sedna-row" id="util"><{{tag}} id="o" class="{{classes}} sedna-shrink-0">Capitals</{{tag}}></div>
            </div>
            """);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        var a = await page.Locator("#t").BoundingBoxAsync();
        var b = await page.Locator("#o").BoundingBoxAsync();
        Assert.True(Math.Abs(a!.Height - b!.Height) < 0.05 && Math.Abs(a.Width - b.Width) < 0.05,
            $"<{tag} class=\"{classes}\"> is {a.Width:0.00} x {a.Height:0.00}px; with sedna-shrink-0 after its class, {b.Width:0.00} x {b.Height:0.00}px.");
        Assert.Empty(errors);
    }

    /// <summary>Every <c>text-*</c> utility, and the one that is not a <c>text-</c> one, a component can carry after its class.</summary>
    private static readonly string[] Utilities =
    [
        "", "text-start", "text-center", "text-end", "text-muted", "text-nums", "text-nowrap", "text-break", "text-sm", "text-lg", "text-mono",
        "text-truncate", "text-clamp-2", "text-clamp-3", "text-brand", "text-go", "text-warn", "text-danger", "text-info", "text-secret",
        "text-shimmer", "text-code", "sedna-shrink-0",
    ];

    public static TheoryData<string, string> Components()
    {
        var data = new TheoryData<string, string>();
        foreach (var tag in new[] { "span", "code" })
            foreach (var c in new[] { "badge", "badge badge--lg", "avatar avatar--sm", "stale", "chip", "file-meta", "card-head-right", "health-dot", "list-title", "text-truncate" })
                data.Add(tag, c);
        return data;
    }

    /// <summary>
    /// A library component's box is the size it is whether or not it sits in a <c>.sedna-row</c>, and whichever utility it carries
    /// after its class: <c>text-mono</c> and <c>code</c> are centred in a row, and neither may take the component's padding or size
    /// with it.
    /// </summary>
    [Theory]
    [MemberData(nameof(Components))]
    public async Task A_component_has_the_same_box_in_a_row_as_outside_it_whatever_utility_it_carries(string tag, string classes)
    {
        if (NoBrowser) return;
        var rows = string.Concat(Utilities.Select((u, i) =>
            $"<div class=\"sedna-row\"><{tag} id=\"i{i}\" class=\"{classes} {u}\">Capitals</{tag}></div>" +
            $"<div style=\"display:flex;align-items:center;gap:var(--space-4)\"><{tag} id=\"o{i}\" class=\"{classes} {u}\">Capitals</{tag}></div>"));
        var (page, errors) = await OpenStyled($"<div style=\"padding:24px; width:600px\">{rows}</div>");
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        var off = new List<string>();
        for (var i = 0; i < Utilities.Length; i++)
        {
            var a = await page.Locator($"#i{i}").BoundingBoxAsync();
            var b = await page.Locator($"#o{i}").BoundingBoxAsync();
            if (Math.Abs(a!.Height - b!.Height) >= 0.05 || Math.Abs(a.Width - b.Width) >= 0.05)
                off.Add($"\"{classes} {Utilities[i]}\" is {a.Width:0.00} x {a.Height:0.00}px in a row, {b.Width:0.00} x {b.Height:0.00}px outside one");
        }
        Assert.True(off.Count == 0, $"<{tag}>: {string.Join("; ", off)}.");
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
    /// A label that ends in an ellipsis is a box whose edge must cut the line sideways and nothing else: its height is its line,
    /// or its capitals and their half-leading, and a descender or an accent that passes that is ink the box has no right to cut.
    /// The same label with its overflow visible draws the same pixels, at any root size.
    /// </summary>
    [Theory]
    [InlineData("brand", 16)]
    [InlineData("brand", 32)]
    [InlineData("truncate-in-row", 16)]
    [InlineData("truncate-in-row", 32)]
    [InlineData("chip", 32)]
    [InlineData("nav-area-title", 32)]
    [InlineData("topbar-state", 32)]
    public async Task A_label_that_ends_in_an_ellipsis_loses_no_ink_to_its_box(string case_, int root)
    {
        if (NoBrowser) return;
        const string text = "Dispatch Console gjpqy";
        var markup = case_ switch
        {
            "brand" => $"""<div class="brand" style="width:360px"><span class="brand-text"><strong id="t">{text}</strong><span class="brand-sub">Northwind Retail Distribution Services</span></span></div>""",
            "chip" => $"""<span class="chip" style="max-width:700px"><span class="chip-label" id="t">{text}</span></span>""",
            "nav-area-title" => $"""<nav class="nav" style="width:360px"><div class="nav-area-title" id="t">{text}</div></nav>""",
            "topbar-state" => $"""<div class="topbar-section" style="width:360px"><span id="t">{text}</span></div>""",
            _ => $"""<div class="sedna-row" style="width:360px"><span class="text-truncate" id="t">{text}</span></div>""",
        };
        // A flex line, so that toggling the label's overflow below cannot move it by changing a baseline.
        var (page, errors) = await OpenStyled($"""<div style="padding:24px; display:flex; align-items:flex-start">{markup}</div>""");
        await Js.Run(page, "r => document.documentElement.style.fontSize = r + 'px'", root);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        // Only the label's own ink is compared: what is drawn round it — a chip's border, a bar's fill — is left out of both pictures.
        await Js.Run(page, "() => { for (let a = document.getElementById('t').parentElement; a && a !== document.body; a = a.parentElement) { a.style.transition = 'none'; a.style.background = 'none'; a.style.borderStyle = 'hidden'; a.style.boxShadow = 'none'; } }");
        var box = await page.Locator("#t").BoundingBoxAsync();
        var clip = new Microsoft.Playwright.Clip { X = box!.X - 12, Y = box.Y - 12, Width = box.Width + 24, Height = box.Height + 24 };
        var cut = await page.ScreenshotAsync(new() { Clip = clip });
        await Js.Run(page, "() => { const t = document.getElementById('t'); t.style.overflow = 'visible'; t.style.textOverflow = 'clip'; }");
        var whole = await page.ScreenshotAsync(new() { Clip = clip });
        var where = "";
        if (!cut.SequenceEqual(whole))
        {
            // A box whose edge falls inside a pixel clips that pixel by the part it does not cover, whatever is drawn there: the one column
            // an inline edge crosses is partly painted by definition, and what is wrong is ink gone from a column the box covers whole.
            var (a, b) = (Ink.Png.Decode(cut), Ink.Png.Decode(whole));
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            for (var y = 0; y < a.Height; y++)
                for (var x = 0; x < a.Width; x++)
                    if (a.Pixel(x, y) != b.Pixel(x, y) && !Straddles(x, 12, box.Width + 12))
                    { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            if (x1 >= 0) where = $" Differs at x {x0}..{x1}, y {y0}..{y1} of a {a.Width} x {a.Height} picture whose box is x 12..{12 + box.Width:0.0}, y 12..{12 + box.Height:0.0}.";
        }
        Assert.True(where.Length == 0, $"The label '{case_}' at a {root}px root has ink cut off by its own box ({box.Width:0.00} x {box.Height:0.00}px).{where}");
        Assert.Empty(errors);
    }

    /// <summary>Whether the pixel column <paramref name="x"/> is crossed by one of the box's inline edges, at <paramref name="start"/> and <paramref name="end"/>.</summary>
    private static bool Straddles(int x, double start, double end) =>
        (x < start && x + 1 > start) || (x < end && x + 1 > end);

    public static TheoryData<string> RowTags()
    {
        var data = new TheoryData<string>();
        foreach (var tag in Tags) data.Add(tag);
        return data;
    }
}
