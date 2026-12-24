using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A table straight in a card: it starts and ends in line with the card's title, the card's edge is
/// the line under its last row, and where it is wider than the card it scrolls there while the
/// card's own parts stay in place.
/// </summary>
public class CardTableTests : ScriptTestBase
{
    private static string Card(string table, string width = "800px", string attributes = "", string cells = "") => $$"""
        <div class="card" id="card" style="width:{{width}}">
          <div class="card-head" id="head"><h3 id="title"><span id="title-text">Orders</span></h3><span class="badge" id="count">2</span></div>
          <table class="{{table}}" id="table" {{attributes}}>
            <thead><tr><th scope="col" aria-sort="none" id="h1"><button class="th-sort" type="button"><span id="sort-text">Order</span></button></th><th scope="col">State</th><th scope="col" id="hn">Owner</th></tr></thead>
            <tbody>
              <tr aria-level="1"><td id="c1" {{cells}}><span id="cell-text">ORD-4209</span></td><td>Open</td><td>Alex Fischer</td></tr>
              <tr aria-level="1"><td id="l1" {{cells}}>ORD-4204</td><td>Open</td><td id="ln" style="text-align:end"><span id="last-text">Alex Fischer</span></td></tr>
            </tbody>
          </table>
          <div class="card-foot" id="foot"><button class="btn btn--sm" type="button">Refresh</button></div>
        </div>
        """;

    [Theory]
    [InlineData("table")]
    [InlineData("table table--sticky")]
    [InlineData("table table--zebra")]
    [InlineData("table table--fixed")]
    public async Task The_first_and_the_last_column_stand_in_line_with_the_cards_title(string table)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Card(table));
        var at = await page.EvaluateAsync<double[]>("""
            () => { const x = id => document.getElementById(id).getBoundingClientRect(); return [x('title-text').left, x('cell-text').left, x('sort-text').left, x('count').right, x('last-text').right]; }
            """);
        Assert.InRange(at[1] - at[0], -0.5, 0.5);
        Assert.InRange(at[2] - at[0], -0.5, 0.5);
        if (!table.Contains("fixed", StringComparison.Ordinal)) Assert.InRange(at[4] - at[3], -0.5, 0.5);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("table")]
    [InlineData("table table--sticky")]
    [InlineData("table table--fixed")]
    public async Task The_last_row_draws_no_line_on_the_cards_own(string table)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Card(table));
        var lines = await page.EvaluateAsync<string[]>("() => ['c1', 'l1', 'ln'].map(id => getComputedStyle(document.getElementById(id)).borderBottomWidth)");
        Assert.Equal(["1px", "0px", "0px"], lines);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("table", 900)]
    [InlineData("table", 380)]
    [InlineData("table table--sticky", 900)]
    [InlineData("table table--sticky", 380)]
    public async Task A_table_wider_than_its_card_scrolls_in_it_and_the_head_and_foot_stay(string table, int window)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Card(table, "300px", "style=\"width:600px\""));
        await page.SetViewportSizeAsync(window, 700);
        await Js.Frames(page, 3);
        var at = await page.EvaluateAsync<double[]>("""
            () => {
              const card = document.getElementById('card'), left = id => document.getElementById(id).getBoundingClientRect().left - card.getBoundingClientRect().left;
              const before = [left('head'), left('foot'), left('table')];
              card.scrollLeft = 1000;
              return [card.scrollLeft, ...before, left('head'), left('foot'), left('table'), document.getElementById('hn').getBoundingClientRect().right - card.getBoundingClientRect().right];
            }
            """);
        Assert.True(at[0] > 250, $"The card scrolled {at[0]}px.");
        Assert.Equal(at[1], at[4], 0.5);
        Assert.Equal(at[2], at[5], 0.5);
        Assert.True(at[6] < at[3] - 250, "The table did not move.");
        Assert.InRange(at[7], -2, 0.5);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_sticky_head_in_a_card_still_sticks_to_the_page_while_the_table_fits()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Card("table table--sticky"));
        await Js.Frames(page, 3);
        Assert.Equal("clip", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('card')).overflowX"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_stacked_table_puts_its_label_and_value_on_one_line_in_rows_of_one_height_and_takes_its_head_out_of_the_tab_order()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="card"><table class="table table--stack">
              <thead><tr><th scope="col" aria-sort="none"><button class="th-sort" type="button" id="sort">Order</button></th><th scope="col"><input type="checkbox" id="all" aria-label="Select all"></th></tr></thead>
              <tbody><tr><td data-label="Order" class="row">ORD-4209</td><td data-label="Customer" class="row">Northwind Retail</td><td data-label="Lines" class="row col-num">5</td><td data-label="Owner" class="row"><span>Alex Fischer</span></td></tr></tbody>
            </table><button type="button" id="after">After</button></div>
            """);
        await page.SetViewportSizeAsync(390, 700);
        var heights = await page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('.row')].slice(0, 3).map(c => { const r = document.createRange(); r.selectNodeContents(c); const t = r.getBoundingClientRect(), b = c.getBoundingClientRect(); return [b.height - parseFloat(getComputedStyle(c).borderBottomWidth), t.top - b.top, b.bottom - t.bottom]; }).flat()");
        for (var i = 0; i < 9; i += 3)
        {
            Assert.InRange(heights[i] - heights[0], -1, 1);
            Assert.True(Math.Abs(heights[i + 1] - heights[i + 2]) <= 3, $"The value stands {heights[i + 1]}px from the top and {heights[i + 2]}px from the foot.");
        }
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("after", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Empty(errors);
    }
}
