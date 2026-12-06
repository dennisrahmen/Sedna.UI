using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Whether a label in a row is trimmed is a fact about the label, not about how its class attribute is written: the order of the
/// classes and the whitespace round them — which a Blazor render of a conditional class produces — change nothing about the box.
/// </summary>
public class RowTrimOrderTests : ScriptTestBase
{
    // The tokens of a class attribute: a utility and a component's class, a utility and a class of the app's own.
    public static TheoryData<string> Tokens() => new()
    {
        { "text-sm stale" },
        { "sedna-shrink-0 stale" },
        { "text-muted file-meta" },
        { "text-muted output-source" },
        { "text-sm nav-link-ext" },
        { "text-muted card-head-right" },
        { "text-sm badge-text" },
        { "text-muted app-tag" },
        { "text-mono app-tag" },
        { "text-mono stale" },
        { "text-sm" },
        { "sedna-shrink-0" },
    };

    private static IEnumerable<string> Written(string tokens)
    {
        var parts = tokens.Split(' ');
        var orders = parts.Length == 1
            ? [parts]
            : new[] { parts, parts.Reverse().ToArray() };
        foreach (var order in orders)
        {
            var joined = string.Join(' ', order);
            yield return joined;
            yield return " " + joined;
            yield return joined + " ";
            yield return " " + joined + " ";
            yield return string.Join("  ", order);
            yield return string.Join("\n\t", order);
        }
    }

    private async Task<string> Measure(string classAttribute)
    {
        var (page, errors) = await OpenStyled($$"""
            <style>.app-tag { padding-block: 3px }</style>
            <div class="sedna-row" style="width:420px"><span class="{{classAttribute}}" id="t">Updated 2 min ago</span></div>
            """);
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        Assert.Empty(errors);
        return await page.EvaluateAsync<string>("""
            () => { const el = document.getElementById('t'), cs = getComputedStyle(el), r = el.getBoundingClientRect();
                    return [r.height.toFixed(2), cs.paddingTop, cs.paddingBottom, cs.textBoxTrim].join(' '); }
            """);
    }

    [Theory]
    [MemberData(nameof(Tokens))]
    public async Task A_classed_label_in_a_row_is_the_same_box_in_every_order_and_with_any_whitespace(string tokens)
    {
        if (NoBrowser) return;
        var results = new Dictionary<string, string>();
        foreach (var written in Written(tokens)) results[written] = await Measure(written);

        var first = results.First();
        var apart = results.Where(r => r.Value != first.Value).ToList();
        Assert.True(apart.Count == 0,
            $"class={System.Text.Json.JsonSerializer.Serialize(first.Key)} is {first.Value}; but " +
            string.Join("; ", apart.Select(r => $"class={System.Text.Json.JsonSerializer.Serialize(r.Key)} is {r.Value}")));
    }

    [Fact]
    public async Task A_label_with_no_class_is_trimmed_and_one_with_a_class_of_the_apps_own_keeps_its_padding()
    {
        if (NoBrowser) return;
        Assert.True((await Measure("")).Contains("trim-both", StringComparison.Ordinal));
        Assert.True((await MeasureWithoutAttribute()).Contains("trim-both", StringComparison.Ordinal));
        Assert.Equal("3px 3px", string.Join(' ', (await Measure(" text-muted app-tag ")).Split(' ').Skip(1).Take(2)));
    }

    [Theory]
    [InlineData("span", "text-mono", true)]
    [InlineData("span", "text-mono app-tag", false)]
    [InlineData("span", "app-tag text-mono", false)]
    [InlineData("span", "stale text-mono", false)]
    [InlineData("code", "", true)]
    [InlineData("code", "text-mono", true)]
    [InlineData("code", "stale", false)]
    [InlineData("code", "stale text-mono", false)]
    public async Task Monospace_is_trimmed_in_a_row_when_nothing_else_is_on_the_label(string tag, string classes, bool trimmed)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($$"""
            <div class="sedna-row" style="width:420px"><{{tag}} id="t" class="{{classes}}">Updated 2 min ago</{{tag}}></div>
            """);
        await Js.Settle(page);
        Assert.Empty(errors);
        var trim = await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('t')).textBoxTrim");
        Assert.True(trim.Contains("trim-both", StringComparison.Ordinal) == trimmed, $"<{tag} class=\"{classes}\"> has text-box-trim {trim}.");
    }

    private async Task<string> MeasureWithoutAttribute()
    {
        var (page, _) = await OpenStyled("""<div class="sedna-row" style="width:420px"><span id="t">Updated 2 min ago</span></div>""");
        await Js.Settle(page);
        return await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('t')).textBoxTrim");
    }
}
