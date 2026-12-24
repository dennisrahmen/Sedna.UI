using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// On a phone a combo field's list is a sheet on the bottom edge. The field is never under it: it goes to
/// the top of what scrolls round it, or the list hangs off the field where nothing can scroll it there.
/// </summary>
public class PhoneComboTests : ScriptTestBase
{
    private static string Field(string id) => $"""
        <div class="form-combo" data-combo id="{id}">
          <div class="form-combo-box"><input class="form-combo-input" role="combobox" aria-expanded="false" aria-controls="{id}-l" aria-label="Fruit"></div>
          <div class="form-combo-panel"><div class="form-combo-list" id="{id}-l" role="listbox" aria-label="Fruit">
            {string.Concat(Enumerable.Range(1, 40).Select(i => $"<div class=\"form-combo-option\" role=\"option\">Fruit {i}</div>"))}
          </div></div>
        </div>
        """;

    private const string Clear = """
        id => { const b = document.querySelector('#' + id + ' .form-combo-box').getBoundingClientRect(), p = document.querySelector('#' + id + ' .form-combo-panel').getBoundingClientRect();
                return p.height > 0 && b.top >= 0 && (b.bottom <= p.top + 1 || b.top >= p.bottom - 1); }
        """;

    [Theory]
    [InlineData("2000px")]
    [InlineData("0px")]
    public async Task The_field_is_clear_of_its_list(string below)
    {
        if (NoBrowser) return;
        var page = await Open($"""<div style="height:560px"></div>{Field("c")}<div style="height:{below}"></div>""", head: StylesheetTag, hasTouch: true);
        await page.SetViewportSizeAsync(390, 740);
        await page.TapAsync("#c input");
        await page.WaitForFunctionAsync(Clear, "c");
        // And still, once the page has come to rest.
        await Js.Run(page, "() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
        Assert.Equal("true", await page.GetAttributeAsync("#c input", "aria-expanded"));
        Assert.True(await page.EvaluateAsync<bool>(Clear, "c"));
    }

    [Fact]
    public async Task Home_End_and_the_page_keys_walk_the_list_and_every_row_has_a_name()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Field("c"));
        Task<string> Active() => page.EvaluateAsync<string>("() => { const a = document.querySelector('#c input').getAttribute('aria-activedescendant'); return a ? document.getElementById(a).textContent : ''; }");

        await page.ClickAsync("#c input");
        Assert.Equal("Fruit 1", await Active());
        await page.Keyboard.PressAsync("PageDown");
        var paged = await Active();
        Assert.NotEqual("Fruit 1", paged);
        await page.Keyboard.PressAsync("End");
        Assert.Equal("Fruit 40", await Active());
        await page.Keyboard.PressAsync("PageUp");
        Assert.NotEqual("Fruit 40", await Active());
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("Fruit 1", await Active());
        Assert.Empty(errors);
    }
}
