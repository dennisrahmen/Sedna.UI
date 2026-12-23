using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Two states on one element at once. A hover keeps what a selection, a range or a rejected value
/// shows, and a disabled control answers to no pointer.
/// </summary>
public class StateOnStateTests : ScriptTestBase
{
    private const string Fixtures = """
        <span id="tint" style="background: var(--brand-tint)"></span><span id="strong" style="background: var(--brand-tint-strong)"></span>
        <span id="solid" style="background: var(--brand-solid)"></span><span id="none"></span>
        <span id="weekend" style="background: var(--cal-weekend-bg)"></span><span id="disabled" style="background: var(--disabled-bg)"></span>
        <button class="list-row" type="button" id="row" aria-current="true">Fulfilment</button>
        <button class="palette-item" type="button" id="command" aria-selected="true">Open an order</button>
        <div class="cal-month cal-month--mini" style="inline-size: 20rem">
          <button class="cal-day cal-day--range-start" type="button" id="from">1</button>
          <button class="cal-day cal-day--in-range" type="button" id="within">2</button>
          <button class="cal-day cal-day--range-end" type="button" id="to">3</button></div>
        <div class="cal-month"><button class="cal-day cal-day--weekend" type="button" id="sat"><span class="cal-day-num">4</span></button></div>
        <div class="listbox" role="listbox" aria-disabled="true" aria-label="Teams"><div role="option" id="option">Network</div></div>
        <div class="input-group" id="group"><span class="input-affix">EUR</span><input class="form-input" aria-label="Price" disabled value="12"></div>
        <table class="table table--zebra"><tbody><tr><td>One</td></tr><tr class="tr-clickable" aria-selected="true"><td id="cell">Two</td></tr></tbody></table>
        """;

    private static Task<string> Background(IPage page, string id) =>
        page.EvaluateAsync<string>("id => getComputedStyle(document.getElementById(id)).backgroundColor", id);

    [Theory]
    [InlineData("row", "strong")]
    [InlineData("command", "strong")]
    [InlineData("from", "solid")]
    [InlineData("within", "strong")]
    [InlineData("to", "solid")]
    [InlineData("option", "none")]
    [InlineData("cell", "tint")]
    public async Task A_hover_keeps_what_the_other_state_shows(string id, string expected)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixtures);
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await page.Locator("#" + id).HoverAsync(new() { Force = true });
        Assert.Equal(await Background(page, expected), await Background(page, id));
    }

    [Theory]
    [InlineData("sat", "weekend")]
    [InlineData("group", "disabled")]
    public async Task A_state_shows_at_rest(string id, string expected)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixtures);
        Assert.Equal(await Background(page, expected), await Background(page, id));
    }

    [Theory]
    [InlineData("aria-invalid=\"true\"")]
    [InlineData("data-state=\"warn\"")]
    [InlineData("disabled")]
    public async Task A_form_trigger_keeps_its_edge_under_the_pointer(string state)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""<button class="form-trigger" type="button" id="t" {state}>Choose a team</button>""");
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        const string Edge = "() => getComputedStyle(document.getElementById('t')).borderTopColor";
        var rest = await page.EvaluateAsync<string>(Edge);
        await page.Locator("#t").HoverAsync(new() { Force = true });
        Assert.Equal(rest, await page.EvaluateAsync<string>(Edge));
    }

    /// <summary>The buttons beside the field overlap its edge by a pixel, so a field in a state stands above them.</summary>
    [Theory]
    [InlineData("aria-invalid=\"true\"")]
    [InlineData("data-state=\"warn\"")]
    public async Task A_stepper_field_draws_its_state_on_every_side(string state)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""<div class="stepper"><button class="btn" type="button" id="less">-</button><input class="form-input" id="n" aria-label="Pieces" value="3" {state}><button class="btn" type="button" id="moreof">+</button></div>""");
        var r = await page.EvaluateAsync<int[]>("() => ['n', 'less', 'moreof'].map(id => parseInt(getComputedStyle(document.getElementById(id)).zIndex) || 0)");
        Assert.True(r[0] > r[1] && r[0] > r[2], string.Join(", ", r));
    }
}
