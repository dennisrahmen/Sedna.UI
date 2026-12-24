using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>A title too long for its card's head breaks beside what leads it, never under it.</summary>
public class CardHeadLeadTests : ScriptTestBase
{
    private const string Icon = "<i class='ri-draggable' aria-hidden='true'></i>";
    private const string Button = "<button class='btn btn--ghost btn--icon btn--sm' type='button' aria-label='Fold'><i class='ri-arrow-up-s-line'></i></button>";
    private const string Right = "<div class='card-head-right'><button class='btn btn--sm' type='button'>Refresh</button></div>";

    [Theory]
    [InlineData(Icon, "")]
    [InlineData(Icon, Right)]
    [InlineData(Button, "")]
    [InlineData(Icon + Button, Right)]
    [InlineData(Icon + Button + Button, "")]
    public async Task A_long_title_breaks_beside_the_lead(string lead, string right)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($"""
            <div class="card" style="width:20rem"><div class="card-head" id="head"><span class="card-head-lead" id="lead">{lead}</span>
              <h3 id="title">Returned orders that wait for an inspection at the northern depot</h3>{right}</div></div>
            <div class="card" style="width:20rem"><div class="card-head"><span class="card-head-lead">{lead}</span>
              <h3 id="short">Orders</h3>{right}</div></div>
            """);
        var r = await page.EvaluateAsync<double[]>("""
            () => {
                const box = id => document.getElementById(id).getBoundingClientRect();
                const lead = box('lead'), title = box('title'), head = box('head');
                return [title.left - lead.right, (lead.top + lead.bottom) / 2 - (title.top + title.bottom) / 2, head.right - title.right, title.height, box('short').height];
            }
            """);
        Assert.InRange(r[0], -0.5, 1);
        Assert.InRange(r[1], -1, 1);
        Assert.True(r[2] >= 0, $"The title ends {-r[2]}px past the head.");
        Assert.True(r[3] > r[4] * 1.5, "The title was to break, or this proves nothing.");
        Assert.Empty(errors);
    }
}
