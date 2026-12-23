using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>A panel the tabs hide takes no gap in the column it sits in, and the words in it can still be found.</summary>
public class TabPanelGapTests : ScriptTestBase
{
    [Theory]
    [InlineData("modal-body")]
    [InlineData("drawer-body")]
    [InlineData("sedna-col sedna-gap-20")]
    public async Task Every_tab_shows_its_panel_at_the_same_height(string column)
    {
        if (NoBrowser) return;
        const int count = 8;
        var tabs = string.Concat(Enumerable.Range(0, count).Select(i => $"""<button class="tab" type="button" role="tab" id="t{i}" aria-controls="p{i}" aria-selected="{(i == 0 ? "true" : "false")}">T{i}</button>"""));
        var panels = string.Concat(Enumerable.Range(0, count).Select(i => $"""<div class="tab-panel" role="tabpanel" id="p{i}" aria-labelledby="t{i}" {(i == 0 ? "" : "hidden=\"until-found\"")}><p>Panel {i}</p></div>"""));
        var (page, errors) = await OpenStyled($"""<div class="tabs" role="tablist" data-tabs aria-label="Order">{tabs}</div><div class="{column}" id="body">{panels}</div>""");
        var r = await page.EvaluateAsync<double[][]>("""
            () => [...document.querySelectorAll('.tab')].map((t, i) => {
              window.sednaUi.tabs.select(t.id);
              const body = document.getElementById('body').getBoundingClientRect(), p = document.getElementById('p' + i).getBoundingClientRect();
              return [p.top - body.top, body.height];
            })
            """);
        Assert.All(r, at => Assert.Equal(r[0][0], at[0], 1));
        Assert.All(r, at => Assert.Equal(r[0][1], at[1], 1));
        // Left to the browser's find-in-page: laid out, not display: none.
        Assert.NotEqual("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('p0')).display"));
        Assert.Empty(errors);
    }
}
