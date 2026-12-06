using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A field, a tone or a filter named like a member every object has — <c>constructor</c>,
/// <c>toString</c>, <c>__proto__</c> — is a field the record does not have.
/// </summary>
public class GraphNameKeyTests : GraphTestBase
{
    private const string Tip = """
        <div class="graph-tip" data-graph-tip hidden id="tip">
          <span data-graph-field="label" id="tip-label"></span>
          <span data-graph-field="constructor" id="tip-constructor"></span>
          <span data-graph-field="toString" id="tip-to-string"></span>
          <span data-graph-field="hasOwnProperty" id="tip-has-own"></span>
          <span data-graph-field="__proto__" id="tip-proto"></span>
          <span data-graph-field="owner" id="tip-owner"></span>
          <span data-graph-if="constructor" id="tip-if">only with a constructor</span>
        </div>
        """;

    [Fact]
    public async Task A_slot_named_like_an_object_member_stays_empty_and_hidden_for_a_record_without_it()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tip));
        await Ready(page);

        var (x, y) = await PointOf(page, "api");
        await page.Mouse.MoveAsync(x - 30, y - 30);
        await page.Mouse.MoveAsync(x, y, new() { Steps = 4 });
        await page.WaitForFunctionAsync("() => !document.getElementById('tip').hidden");

        Assert.Equal("Orders API", await page.Locator("#tip-label").TextContentAsync());
        foreach (var id in new[] { "tip-constructor", "tip-to-string", "tip-has-own", "tip-proto" })
        {
            Assert.Equal("", await page.Locator("#" + id).TextContentAsync());
            Assert.True(await page.Locator("#" + id).EvaluateAsync<bool>("el => el.hidden"), id + " is shown");
        }
        Assert.True(await page.Locator("#tip-if").EvaluateAsync<bool>("el => el.hidden"), "the label written beside a constructor is shown");
    }

    [Fact]
    public async Task A_filter_or_a_colouring_named_like_an_object_member_does_not_stop_the_drawing()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services, attrs: "data-graph-eager data-graph-colour=\"constructor\""));
        await Ready(page);
        var all = await Shown(page);

        // A record has no field called "constructor" or "toString", so a switch that names the
        // function a plain object would answer with hides nothing.
        var after = await Eval<string[]>(page, """
            async () => { const g = await sednaUi.graph.get('g');
                          const f = o => String(o);
                          await g.filter({ except: { constructor: [f(Object)], toString: [f(Object.prototype.toString)], valueOf: [f(Object.prototype.valueOf)] },
                                           edgesExcept: { constructor: [f(Object)] } });
                          return [...cyOf('g').nodes().not('.hidden').map(n => n.id()).sort()]; }
            """);
        var tones = await Eval<string[]>(page, """
            () => [...new Set(cyOf('g').nodes().map(n => n.style('background-color')))]
            """);

        Assert.Empty(Errors);
        Assert.NotEmpty(all);
        Assert.Equal(all, after);
        Assert.NotEmpty(tones);
    }
}
