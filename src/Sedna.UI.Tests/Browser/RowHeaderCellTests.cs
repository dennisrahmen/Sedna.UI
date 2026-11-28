using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A row header — <c>&lt;th scope="row"&gt;</c>, the cell that names its record — is a body
/// cell. Every table state is drawn twice, once with a <c>td</c> in the first and last place
/// of the body rows and once with a <c>th</c> there, and the two cells must compute the same:
/// pinned, striped, selected, hovered, toned, edited, grouped, fixed and stacked alike, and
/// in the body's look rather than a column head's.
/// </summary>
public class RowHeaderCellTests : ScriptTestBase
{
    private static readonly string[] Properties =
    [
        "position", "z-index", "inset-inline-start", "inset-inline-end", "background-color", "background-image",
        "box-shadow", "font-weight", "color", "font-size", "text-transform", "letter-spacing", "text-align",
        "display", "max-inline-size", "min-inline-size", "padding-block-start", "padding-inline-start",
        "border-bottom-width", "border-bottom-color",
    ];

    /// <summary>The table's classes, the attributes on the measured row, and the width the page is drawn at.</summary>
    public static IEnumerable<object[]> States =>
    [
        ["table", "", 1024],
        ["table table--pin-start", "", 1024],
        ["table table--pin-end", "", 1024],
        ["table table--pin-start table--pin-end table--zebra", "", 1024],
        ["table table--zebra", "", 1024],
        ["table table--pin-start", "aria-selected=\"true\"", 1024],
        ["table", "aria-selected=\"true\"", 1024],
        ["table table--stack", "aria-selected=\"true\"", 1024],
        ["table", "class=\"tr-clickable\"", 1024],
        ["table", "class=\"tr--warn\"", 1024],
        ["table", "data-editing", 1024],
        ["table table--sticky table--pin-start", "", 1024],
        ["table table--fixed", "", 1024],
        ["table table--stack", "", 375],
        ["table table--stack table--pin-start", "aria-selected=\"true\"", 375],
    ];

    private static string Table(string classes, string rowAttributes, string cell) => $"""
        <div class="sedna-scroll sedna-scroll-x" style="--scroll-max: 400px; width: 340px" tabindex="0" role="group" aria-label="Register">
          <table class="{classes}">
            <thead><tr><th>Staff ID</th><th>Surname</th><th>Location</th><th>Department</th><th>Card</th></tr></thead>
            <tbody>
              <tr class="tr-group"><th colspan="5" scope="rowgroup"><div class="tr-group-body">Field service</div></th></tr>
              <tr><td>10020001</td><td>Fischer</td><td>Bern</td><td>Infrastructure</td><td>8840</td></tr>
              <tr data-measured {rowAttributes}><{cell} data-label="Staff ID" data-first>10020266</{cell}><td data-label="Surname">Nair</td><td data-label="Location">Zürich</td><td data-label="Department">Field Service</td><{cell} data-label="Card" data-last>8841</{cell}></tr>
            </tbody>
          </table>
        </div>
        """;

    private static async Task<Dictionary<string, string>> Measure(Microsoft.Playwright.IPage page, string[] properties) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(await page.EvaluateAsync<string>("""
            props => {
              const out = {};
              for (const which of ['first', 'last']) {
                const el = document.querySelector('[data-' + which + ']');
                const row = el.closest('tr');
                if (row.classList.contains('tr-clickable')) row.dispatchEvent(new MouseEvent('mouseover', { bubbles: true }));
                for (const pseudo of [null, '::before', '::after']) {
                  const cs = getComputedStyle(el, pseudo);
                  for (const p of props) out[which + (pseudo ?? '') + ' ' + p] = cs.getPropertyValue(p);
                  out[which + (pseudo ?? '') + ' content'] = cs.content;
                }
              }
              return JSON.stringify(out);
            }
            """, properties))!;

    [Theory]
    [MemberData(nameof(States))]
    public async Task A_row_header_computes_as_the_body_cell_in_its_place(string classes, string rowAttributes, int width)
    {
        if (NoBrowser) return;
        var results = new List<Dictionary<string, string>>();
        foreach (var cell in new[] { "td", "th scope=\"row\"" })
        {
            var tag = cell.Split(' ')[0];
            var markup = Table(classes, rowAttributes, tag).Replace($"<{tag} data-label", $"<{cell} data-label", StringComparison.Ordinal);
            var (page, errors) = await OpenStyled(markup);
            await page.SetViewportSizeAsync(width, 700);
            // Transitions off, so a hover or a selection is read at its end and not at t=0.
            await page.AddStyleTagAsync(new() { Content = "*, *::before, *::after { transition: none; animation: none; }" });
            if (rowAttributes.Contains("tr-clickable", StringComparison.Ordinal)) await page.HoverAsync("[data-first]");
            await Js.Frames(page);
            results.Add(await Measure(page, Properties));
            Assert.Empty(errors);
        }

        var differ = results[0].Keys
            .Where(k => results[0][k] != results[1][k])
            .Select(k => $"{k}: td {results[0][k]} / th {results[1][k]}")
            .ToList();
        Assert.True(differ.Count == 0,
            $"A row header is drawn unlike a body cell in <table class=\"{classes}\"> with <tr {rowAttributes}> at {width}px:\n" + string.Join("\n", differ));
    }

    // A group row's heading is a th in the body too, and keeps the look it has of its own.
    [Fact]
    public async Task A_group_row_keeps_its_own_heading()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Table("table table--zebra", "", "td"));
        var weight = await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.tr-group > th')).fontWeight");
        Assert.Equal("600", weight);
    }
}
