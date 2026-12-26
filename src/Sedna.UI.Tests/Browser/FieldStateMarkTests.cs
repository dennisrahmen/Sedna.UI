using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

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
          <span class="form-code" id="code" style="--code-length: 4"><input class="form-code-input" id="code-input" aria-label="Code"></span>
          <div class="search" id="search-box"><input class="search-input" id="search" type="search" aria-label="Search"></div>
          <div class="palette" id="palette-box"><input class="palette-input" id="palette" aria-label="Command"></div>
        </div>
        """;

    [BrowserTheory]
    [InlineData("input", "input")]
    [InlineData("select", "select")]
    [InlineData("group", "group-input")]
    [InlineData("combo", "combo-input")]
    [InlineData("listbox", "listbox")]
    [InlineData("editor", "editor-body")]
    [InlineData("colour", "colour")]
    [InlineData("code", "code-input")]
    [InlineData("search", "search")]
    [InlineData("palette", "palette")]
    public async Task Every_field_family_rings_in_the_one_field_ring_token(string box, string focus)
    {
        var (page, _) = await OpenStyled(Fields, extraHead: "<style>*, *::before, *::after { transition: none !important; }</style>");
        await page.EvaluateAsync<object?>("() => document.documentElement.style.setProperty('--field-ring', 'rgb(1, 2, 3)')");
        // A key first, so what the script focuses next is focused the way the keyboard does.
        await page.Keyboard.PressAsync(Keys.Tab);
        await page.EvaluateAsync<object?>("id => document.getElementById(id).focus()", focus);

        var ring = await page.EvaluateAsync<string[]>("id => { const s = getComputedStyle(document.getElementById(id)); return [s.outlineStyle, s.outlineColor]; }", box);
        Assert.Equal("solid", ring[0]);
        Assert.Contains("rgb(1, 2, 3)", await ColourReader.Colours(page, ring[1]));
    }

    /// <summary>
    /// The families that have a ring of the field's own, found in the stylesheet: every class that is the subject of a focus
    /// rule and is a field — named for one, or drawing the field's focused edge. Each must ring in <c>--field-ring</c> in at
    /// least one of those rules (the rejected and unusual states ring in <c>--focus-ring</c>), and each must be one the
    /// fixture above rings, so a new family is held to the token the moment it exists.
    /// </summary>
    private static readonly Dictionary<string, string> Fixtured = new(StringComparer.Ordinal)
    {
        ["form-input"] = "input", ["form-select"] = "select", ["input-group"] = "group", ["form-combo-box"] = "combo",
        ["listbox"] = "listbox", ["editor"] = "editor", ["form-color"] = "colour", ["form-code-input"] = "code",
        ["search-input"] = "search", ["palette-input"] = "palette",
        // Rung by the box that holds them, which the same fixtures cover.
        ["md-input"] = "", ["nav-filter-input"] = "", ["chat-composer--prompt"] = "",
        // A cell edits inside its own cell: its inset ring is the focus ring, by design.
        ["cell-editor"] = "",
    };

    [Fact]
    public void Every_field_family_the_stylesheet_rings_uses_the_field_ring_and_has_a_fixture()
    {
        var css = Assets.StripComments(Assets.Css);
        var families = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (System.Text.RegularExpressions.Match rule in System.Text.RegularExpressions.Regex.Matches(css, @"(?<sel>[^{}]+)\{(?<body>[^{}]*)\}"))
        {
            var body = rule.Groups["body"].Value;
            // A box that rings for the field in it says which fields: `:has(:is(…):focus)`.
            var selector = System.Text.RegularExpressions.Regex.Replace(rule.Groups["sel"].Value, @":has\(:is\([^()]*\):focus\)", ":focus-within");
            foreach (var part in selector.Split(','))
            {
                var m = System.Text.RegularExpressions.Regex.Match(Assets.Squash(part),
                    @"\.(?<c>[a-z][a-z0-9-]*)(?:\[[^\]]*\])*:(?:focus|focus-within|focus-visible)(?![\w-])\)?\s*$");
                if (!m.Success) continue;
                var c = m.Groups["c"].Value;
                var field = body.Contains("--field-border-focus", StringComparison.Ordinal)
                    || System.Text.RegularExpressions.Regex.IsMatch(c, "(input|select|combo-box|editor|listbox|code|color|textarea)$");
                if (!field) continue;
                families[c] = families.GetValueOrDefault(c) || body.Contains("--field-ring", StringComparison.Ordinal);
            }
        }

        Assert.True(families.Count >= 10, "The scan found too few families to be looking at the field rules.");
        var plain = families.Where(f => !f.Value && f.Key != "cell-editor").Select(f => f.Key).ToList();
        var unfixtured = Exemptions.Apply(nameof(Fixtured), families.Keys, Fixtured.Keys);
        Assert.True(plain.Count == 0, "These field families do not ring in --field-ring when focused: " + string.Join(", ", plain));
        Assert.True(unfixtured.Count == 0, "These field families have no fixture in Every_field_family_rings_in_the_one_field_ring_token: " + string.Join(", ", unfixtured));
    }

    [Fact]
    public void The_combo_match_is_underlined_as_well_as_tinted()
    {
        var css = Assets.StripComments(Assets.Css);
        var rule = System.Text.RegularExpressions.Regex.Match(css, @"::highlight\(sedna-combo-match\)\s*\{(?<body>[^}]*)\}");
        Assert.True(rule.Success, "No ::highlight(sedna-combo-match) rule.");
        Assert.Matches(@"text-decoration\s*:\s*underline", rule.Groups["body"].Value);
    }

    private const string Tiles = """
        <div class="choice-tiles" role="radiogroup" aria-label="Layout">
          <label class="choice-tile" id="a"><input type="radio" name="l" checked><span class="choice-tile-title">Stage</span></label>
          <label class="choice-tile" id="b"><input type="radio" name="l"><span class="choice-tile-title">Grid</span></label>
        </div>
        """;

    private const string TileMark = "id => getComputedStyle(document.getElementById(id), '::after').content";

    [BrowserTheory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task A_chosen_tile_carries_a_tick_and_a_plain_one_does_not(string variant)
    {
        var (page, _) = await OpenStyled(Tiles);
        await page.EvaluateAsync<object?>("v => document.documentElement.setAttribute('data-variant', v)", variant);

        Assert.Contains("✓", await page.EvaluateAsync<string>(TileMark, "a"), StringComparison.Ordinal);
        Assert.DoesNotContain("✓", await page.EvaluateAsync<string>(TileMark, "b"), StringComparison.Ordinal);
    }

    /// <summary>Chosen is a mark and not only a colour: it stays in a forced palette, where the tile's edge is one pixel.</summary>
    [BrowserTheory(Needs = Capability.ForcedColors)]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task A_chosen_tile_keeps_its_tick_in_forced_colours(string variant)
    {
        var (page, _) = await OpenStyled(Tiles);
        await page.EvaluateAsync<object?>("v => document.documentElement.setAttribute('data-variant', v)", variant);
        await page.EmulateMediaAsync(new() { ForcedColors = Microsoft.Playwright.ForcedColors.Active });
        Assert.Contains("✓", await page.EvaluateAsync<string>(TileMark, "a"), StringComparison.Ordinal);
        Assert.Equal("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('a'), '::after').forcedColorAdjust"));
    }

    [BrowserTheory]
    [InlineData("dark", "more")]
    [InlineData("light", "more")]
    [InlineData("dark", "")]
    public async Task A_changed_word_has_an_edge_in_a_contrast_mode_only(string variant, string contrast)
    {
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
