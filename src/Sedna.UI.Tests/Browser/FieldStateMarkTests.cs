using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What says a field has the keyboard, a combo's match is found, a tile is chosen and a word changed
/// is not a colour alone: the ring is the focus ring and an app can set it in one token, the match is
/// underlined, the chosen tile carries a tick, and a changed word has an edge in a contrast mode.
/// </summary>
public class FieldStateMarkTests : ScriptTestBase
{
    [Theory]
    [InlineData("--bg")]
    [InlineData("--card-bg")]
    public void The_field_ring_holds_three_to_one_against_the_page_and_a_card_in_every_palette(string surface)
    {
        var failures = Tokens.Palettes
            .Select(p => (Palette: p, Ratio: Tokens.Contrast(Tokens.Resolved(p), "--field-ring", surface)))
            .Where(m => m.Ratio < 3.0)
            .Select(m => $"{m.Palette}: {m.Ratio:0.00}:1")
            .ToList();

        Assert.True(failures.Count == 0, $"--field-ring against {surface} is under 3:1 in " + string.Join(", ", failures));
    }

    private const string Fields = """
        <div style="padding:30px;display:grid;gap:30px;max-width:420px">
          <input class="form-input" id="input" aria-label="Name">
          <select class="form-input form-select" id="select" aria-label="Kind"><option>One</option></select>
          <div class="input-group" id="group"><input class="form-input" id="group-input" aria-label="Amount"></div>
          <div class="form-combo-box" id="combo"><input class="form-combo-input" id="combo-input" aria-label="Pick"></div>
          <div class="listbox" id="listbox" tabindex="0" role="listbox" aria-label="Choices"><div role="option" aria-selected="false">A</div></div>
          <div class="editor" id="editor"><div class="editor-body" contenteditable="true" id="editor-body" aria-label="Text"></div></div>
          <input class="form-color" id="colour" type="color" aria-label="Colour">
        </div>
        """;

    [Theory]
    [InlineData("input", "input")]
    [InlineData("select", "select")]
    [InlineData("group", "group-input")]
    [InlineData("combo", "combo-input")]
    [InlineData("listbox", "listbox")]
    [InlineData("editor", "editor-body")]
    [InlineData("colour", "colour")]
    public async Task Every_field_family_rings_in_the_one_field_ring_token(string box, string focus)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fields, extraHead: "<style>*, *::before, *::after { transition: none !important; }</style>");
        await page.EvaluateAsync<object?>("() => document.documentElement.style.setProperty('--field-ring', 'rgb(1, 2, 3)')");
        // A key first, so what the script focuses next is focused the way the keyboard does.
        await page.Keyboard.PressAsync(Keys.Tab);
        await page.EvaluateAsync<object?>("id => document.getElementById(id).focus()", focus);

        var shadow = await page.EvaluateAsync<string>("id => getComputedStyle(document.getElementById(id)).boxShadow", box);
        Assert.Contains("rgb(1, 2, 3)", shadow, StringComparison.Ordinal);
    }

    [Fact]
    public void The_combo_match_is_underlined_as_well_as_tinted()
    {
        var css = Assets.StripComments(Assets.Css);
        var rule = System.Text.RegularExpressions.Regex.Match(css, @"::highlight\(sedna-combo-match\)\s*\{(?<body>[^}]*)\}");
        Assert.True(rule.Success, "No ::highlight(sedna-combo-match) rule.");
        Assert.Matches(@"text-decoration\s*:\s*underline", rule.Groups["body"].Value);
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task A_chosen_tile_carries_a_tick_and_a_plain_one_does_not(string variant)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="choice-tiles" role="radiogroup" aria-label="Layout">
              <label class="choice-tile" id="a"><input type="radio" name="l" checked><span class="choice-tile-title">Stage</span></label>
              <label class="choice-tile" id="b"><input type="radio" name="l"><span class="choice-tile-title">Grid</span></label>
            </div>
            """);
        await page.EvaluateAsync<object?>("v => document.documentElement.setAttribute('data-variant', v)", variant);

        string After(string id) => page.EvaluateAsync<string>("id => getComputedStyle(document.getElementById(id), '::after').content", id).GetAwaiter().GetResult();
        Assert.Contains("✓", After("a"), StringComparison.Ordinal);
        Assert.DoesNotContain("✓", After("b"), StringComparison.Ordinal);

        // Chosen is a mark and not only a colour: it stays in a forced palette, where the tile's edge is one pixel.
        if (!BrowserEngine.EmulatesForcedColors) return;
        await page.EmulateMediaAsync(new() { ForcedColors = Microsoft.Playwright.ForcedColors.Active });
        Assert.Contains("✓", After("a"), StringComparison.Ordinal);
        Assert.Equal("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('a'), '::after').forcedColorAdjust"));
    }

    [Theory]
    [InlineData("dark", "more")]
    [InlineData("light", "more")]
    [InlineData("dark", "")]
    public async Task A_changed_word_has_an_edge_in_a_contrast_mode_only(string variant, string contrast)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <table class="table diff"><tr class="diff-add"><td class="diff-code">image: orders:<ins id="ins">1.5</ins></td></tr>
            <tr class="diff-del"><td class="diff-code">image: orders:<del id="del">1.4</del></td></tr></table>
            """);
        await page.EvaluateAsync<object?>("""
            ([v, c]) => { const r = document.documentElement; r.setAttribute('data-variant', v); if (c) r.setAttribute('data-contrast', c); }
            """, new[] { variant, contrast });

        foreach (var id in new[] { "ins", "del" })
        {
            var shadow = await page.EvaluateAsync<string>("id => getComputedStyle(document.getElementById(id)).boxShadow", id);
            if (contrast.Length > 0) Assert.Contains("inset", shadow, StringComparison.Ordinal);
            else Assert.True(shadow == "none" || shadow.Contains(" 0px 0px 0px ", StringComparison.Ordinal) || !shadow.Contains("1px", StringComparison.Ordinal), shadow);
        }
    }
}
