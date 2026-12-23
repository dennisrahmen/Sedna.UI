using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A transfer list names the move and the app makes it: the script dispatches <c>sedna-transfer</c> and moves no
/// element, unless the page is static markup (<c>data-transfer-managed</c>), where it moves the rows and posts the
/// whole destination. Either way the move is said aloud in the app's own words.
/// </summary>
public class TransferTests : ScriptTestBase
{
    private const string Live = """
        <p class="visually-hidden" aria-live="polite" data-transfer-live id="live"
           data-transfer-added="{count} added to {to}: {items}."
           data-transfer-removed="{count} removed from {from}: {items}."
           data-transfer-none="Nothing is chosen."></p>
        """;

    private static string Boxes(string managed) => $$"""
        <form id="f" class="transfer" data-transfer {{managed}}>
          <div class="listbox" role="listbox" id="from" aria-multiselectable="true" aria-label="Available" tabindex="0" data-transfer-from>
            <div role="option" data-value="g">Gamma</div><div role="option" data-value="k">Kilo</div><div role="option" data-value="l">Lima</div></div>
          <div class="transfer-actions"><button type="button" data-transfer-add aria-label="Add">+</button>
            <button type="button" data-transfer-remove aria-label="Remove">-</button></div>
          <div class="listbox" role="listbox" id="to" aria-multiselectable="true" aria-label="Notified" tabindex="0" data-transfer-to data-transfer-name="notified">
            <div role="option" data-value="h">Hotel</div></div>
          {{Live}}
        </form>
        """;

    private static string Selects(string managed) => $$"""
        <form id="f" class="transfer" data-transfer {{managed}}>
          <label for="sf">Available</label>
          <select id="sf" multiple size="4" data-transfer-from><option value="g">Gamma</option><option value="k">Kilo</option><option value="l">Lima</option></select>
          <div class="transfer-actions"><button type="button" data-transfer-add aria-label="Add">+</button>
            <button type="button" data-transfer-remove aria-label="Remove">-</button></div>
          <label for="st">Notified</label>
          <select id="st" name="notified" multiple size="4" data-transfer-to><option value="h">Hotel</option></select>
          {{Live}}
        </form>
        """;

    private const string Record = """
        () => { window.__moves = []; document.addEventListener('sedna-transfer', e => window.__moves.push(JSON.stringify(e.detail) + ':' + e.target.id)); }
        """;

    private static Task<string[]> Rows(IPage page, string id) =>
        page.EvaluateAsync<string[]>("id => [...document.querySelectorAll('#' + id + ' [role=option], #' + id + ' option')].map(o => o.textContent.trim())", id);

    private static Task<string> Said(IPage page) => page.EvaluateAsync<string>("() => document.getElementById('live').textContent");

    private static Task<string[]> Posted(IPage page) =>
        page.EvaluateAsync<string[]>("() => new FormData(document.getElementById('f')).getAll('notified')");

    private static async Task ChooseKilo(IPage page, bool select)
    {
        if (select) await page.SelectOptionAsync("#sf", "k");
        else await page.Locator("#from [role=option]:text('Kilo')").ClickAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_press_names_the_rows_and_the_way_and_moves_nothing_unless_the_page_is_managed_markup(bool select)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(select ? Selects("") : Boxes(""));
        await Js.Run(page, Record);
        var from = select ? "sf" : "from";
        var to = select ? "st" : "to";

        await ChooseKilo(page, select);
        await page.Locator("[data-transfer-add]").ClickAsync();

        Assert.Equal(["{\"direction\":\"add\",\"values\":[\"k\"]}:f"], await page.EvaluateAsync<string[]>("() => window.__moves"));
        Assert.Equal(["Gamma", "Kilo", "Lima"], await Rows(page, from));
        Assert.Equal(["Hotel"], await Rows(page, to));
        // The row named is no longer chosen, so wherever the app puts it, it does not arrive chosen.
        Assert.Equal(0, await page.Locator(select ? "#sf option:checked" : "#from [aria-selected=true]").CountAsync());
        Assert.Equal("1 added to Notified: Kilo.", await Said(page));

        // Nothing chosen: said, and no event.
        await page.Locator("[data-transfer-remove]").ClickAsync();
        Assert.Equal("Nothing is chosen.", await Said(page));
        Assert.Single(await page.EvaluateAsync<string[]>("() => window.__moves"));

        // A double-click names one row, in the direction of the list it is in.
        // An <option> is not a target a driver can double-click in every engine, so the event is sent to it.
        await page.Locator(select ? "#st option" : "#to [role=option]")
            .DispatchEventAsync("dblclick", new { bubbles = true, cancelable = true });
        Assert.Equal("{\"direction\":\"remove\",\"values\":[\"h\"]}:f", (await page.EvaluateAsync<string[]>("() => window.__moves"))[1]);
        Assert.Equal("1 removed from Notified: Hotel.", await Said(page));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_handler_that_cancels_the_event_keeps_the_move_from_being_said_and_the_same_sentence_is_said_again()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Boxes(""));
        await Js.Run(page, "() => document.addEventListener('sedna-transfer', e => { if (window.__cancel) e.preventDefault(); })");

        await ChooseKilo(page, false);
        await Js.Run(page, "() => { window.__cancel = true; }");
        await page.Locator("[data-transfer-add]").ClickAsync();
        Assert.Equal("", await Said(page));

        await Js.Run(page, "() => { window.__cancel = false; }");
        await ChooseKilo(page, false);
        await page.Locator("[data-transfer-add]").ClickAsync();
        var first = await Said(page);
        await ChooseKilo(page, false);
        await page.Locator("[data-transfer-add]").ClickAsync();
        var second = await Said(page);
        Assert.Equal("1 added to Notified: Kilo.", first);
        Assert.NotEqual(first, second);
        Assert.Equal(first, second.TrimEnd());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_managed_page_has_its_rows_moved_and_the_whole_destination_posted_without_touching_the_markup(bool select)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(select ? Selects("data-transfer-managed") : Boxes("data-transfer-managed"));
        await Js.Run(page, Record);
        var from = select ? "sf" : "from";
        var to = select ? "st" : "to";
        await ChooseKilo(page, select);
        await Js.Run(page, "() => { window.__changes = 0; document.getElementById('f').addEventListener('change', () => window.__changes++); }");
        await page.Locator("[data-transfer-add]").ClickAsync();

        Assert.Equal(["Gamma", "Lima"], await Rows(page, from));
        Assert.Equal(["Hotel", "Kilo"], await Rows(page, to));
        Assert.Equal(2, await page.EvaluateAsync<int>("() => window.__changes"));   // both lists were told
        Assert.Equal("1 added to Notified: Kilo.", await Said(page));
        Assert.Single(await page.EvaluateAsync<string[]>("() => window.__moves"));

        // A select posts only what is chosen and a listbox posts nothing; the whole destination is posted.
        var before = await page.EvaluateAsync<string>("() => document.getElementById('f').outerHTML");
        Assert.Equal(["h", "k"], await Posted(page));
        Assert.Equal(before, await page.EvaluateAsync<string>("() => document.getElementById('f').outerHTML"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_page_that_is_not_managed_posts_what_the_platform_posts()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Selects(""));
        Assert.Empty(await Posted(page));   // nothing chosen in the destination: a select posts only chosen options
        await page.SelectOptionAsync("#st", "h");
        Assert.Equal(["h"], await Posted(page));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_handler_that_cancels_the_event_stops_a_managed_move_and_its_announcement(bool select)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(select ? Selects("data-transfer-managed") : Boxes("data-transfer-managed"));
        await Js.Run(page, "() => document.addEventListener('sedna-transfer', e => e.preventDefault())");
        await ChooseKilo(page, select);
        await page.Locator("[data-transfer-add]").ClickAsync();
        Assert.Equal(["Gamma", "Kilo", "Lima"], await Rows(page, select ? "sf" : "from"));
        Assert.Equal(["Hotel"], await Rows(page, select ? "st" : "to"));
        Assert.Equal("", await Said(page));
    }

    [Fact]
    public async Task A_disabled_select_posts_nothing()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Selects("data-transfer-managed"));
        Assert.Equal(["h"], await Posted(page));
        await Js.Run(page, "() => { document.getElementById('st').disabled = true; }");
        Assert.Empty(await Posted(page));
        Assert.Empty(errors);
    }
}
