using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// <c>.tr-title</c> opens its row: in a <c>.tr-clickable</c> row a press anywhere lands on it but for the row's other
/// controls, wherever in the row the name stands, and nowhere outside the row.
/// </summary>
public class RowTitleTests : ScriptTestBase
{
    private static string Row(string cls, string attributes, int name) => $"<tr class='{cls}' {attributes}>"
        + string.Concat(Enumerable.Range(0, 4).Select(i => i == name ? "<th scope='row'><input type='checkbox' aria-label='Pick'> <a class='tr-title' href='#'>ORD-4211</a></th>"
            : i == 3 ? "<td><button class='btn btn--sm' type='button'>Pin</button></td>" : "<td data-cell>Northwind Retail</td>")) + "</tr>";

    [BrowserTheory]
    [InlineData("table", "")]
    [InlineData("table table--zebra", "")]
    [InlineData("table table--stack", "")]
    [InlineData("table table--pin-end", "")]
    [InlineData("table table--pin-end", "aria-selected='true'")]
    [InlineData("table", "aria-selected='true'")]
    public async Task A_press_anywhere_in_a_clickable_row_lands_on_its_name(string table, string attributes)
    {
        var (page, errors) = await OpenStyled($"""
            <div class="card"><table class="{table}"><thead><tr><th>A</th><th>B</th><th>C</th><th>D</th></tr></thead>
            <tbody>{Row("tr-clickable", attributes, 0)}{Row("tr-clickable", attributes, 1)}{Row("", "", 0)}</tbody></table></div>
            """);
        foreach (var width in new[] { 900, 380 })
        {
            await page.SetViewportSizeAsync(width, 900);
            await Js.Settle(page);
            var wrong = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('tbody tr')].flatMap((row, i) => {
                  const hit = e => { const r = e.getBoundingClientRect(); return document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2); };
                  const name = row.querySelector('.tr-title'), open = row.classList.contains('tr-clickable'), out = [];
                  if (hit(name) !== name) out.push(`row ${i}: its name is covered`);
                  for (const c of row.querySelectorAll('input, button')) if (hit(c) !== c) out.push(`row ${i}: ${c.tagName} is covered`);
                  for (const c of row.querySelectorAll('[data-cell]')) if ((hit(c) === name) !== open) out.push(`row ${i}: a press on a cell lands on ${hit(c).outerHTML.slice(0, 60)}`);
                  return out;
                })
                """);
            Assert.True(wrong.Length == 0, $"{table} at {width}px:{Environment.NewLine}{string.Join(Environment.NewLine, wrong)}");
        }
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_name_is_underlined_under_the_pointer_and_the_row_takes_the_focus_ring()
    {
        var (page, _) = await OpenStyled($"<table class='table'><tbody>{Row("tr-clickable", "", 0)}{Row("", "", 0)}</tbody></table>");
        const string Line = "e => getComputedStyle(e).textDecorationLine";
        var name = page.Locator(".tr-title").Nth(1);
        Assert.Equal("none", await name.EvaluateAsync<string>(Line));
        await name.HoverAsync();
        Assert.Equal("underline", await name.EvaluateAsync<string>(Line));

        // Focused by a key, so the ring shows.
        await page.Keyboard.PressAsync("Shift");
        await page.Locator(".tr-title").First.FocusAsync();
        Assert.Equal("solid", await page.Locator("tr").First.EvaluateAsync<string>("e => getComputedStyle(e).outlineStyle"));
    }
}
