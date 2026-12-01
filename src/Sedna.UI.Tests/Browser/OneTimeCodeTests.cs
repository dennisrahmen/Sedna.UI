using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A one-time code is ONE input painted as cells: it posts and validates by the platform, and each
/// character sits in the centre of its cell in both engines.
/// </summary>
public class OneTimeCodeTests : ScriptTestBase
{
    private const string Fixture = """
        <form id="f" method="post" action="/x" style="padding:24px">
          <div class="sedna-col sedna-gap-12">
            <input class="form-input form-code" id="md" name="code" style="--code-length: 6" inputmode="numeric" autocomplete="one-time-code" maxlength="6" pattern="[0-9]{6}" required aria-label="Sign-in code">
            <input class="form-input form-code form-code--sm" id="sm" name="pin-sm" style="--code-length: 4" inputmode="numeric" maxlength="4" pattern="[0-9]{4}" aria-label="PIN, small">
            <input class="form-input form-code form-code--lg" id="lg" name="pin-lg" style="--code-length: 4" inputmode="numeric" maxlength="4" pattern="[0-9]{4}" aria-label="PIN, large">
            <input class="form-input form-code" id="grp" name="rec" style="--code-length: 8; --code-group: 4" maxlength="8" aria-label="Recovery code">
            <input class="form-input form-code" id="off" name="off" style="--code-length: 6" disabled aria-label="Disabled code">
            <input class="form-input form-code" id="bad" name="bad" value="482913" style="--code-length: 6" aria-invalid="true" aria-label="Rejected code">
          </div>
        </form>
        <div dir="rtl" style="padding:24px"><input class="form-input form-code" id="rtl" name="r" style="--code-length: 6" maxlength="6" aria-label="Code, right to left"></div>
        """;

    /// <summary>
    /// Where each typed character sits against its cell: the centre of glyph i is measured on a probe that
    /// carries the input's computed type, and compared with the centre of cell i.
    /// </summary>
    private const string Measure = """
        id => {
          const input = document.getElementById(id);
          const cs = getComputedStyle(input);
          const n = Number(cs.getPropertyValue('--code-length'));
          const cell = parseFloat(cs.getPropertyValue('--code-cell')) || input.getBoundingClientRect().height;
          const probe = document.createElement('span');
          probe.style.cssText = 'position:absolute;visibility:hidden;white-space:pre;direction:ltr;padding:0;border:0;';
          for (const p of ['fontFamily','fontSize','fontWeight','fontVariantNumeric','letterSpacing'])
            probe.style[p] = cs[p];
          probe.textContent = '0'.repeat(n);
          document.body.appendChild(probe);
          const range = document.createRange();
          const text = probe.firstChild;
          const left = probe.getBoundingClientRect().left;
          const centres = [];
          for (let i = 0; i < n; i++) {
            range.setStart(text, i); range.setEnd(text, i + 1);
            const r = range.getBoundingClientRect();
            // The range box of a glyph includes its trailing letter-spacing in some engines; the glyph is the first 1ch of it.
            centres.push(r.left - left);
          }
          const ch = (() => { probe.textContent = '0'; probe.style.letterSpacing = '0'; return probe.getBoundingClientRect().width; })();
          probe.remove();
          const box = input.getBoundingClientRect();
          const padStart = parseFloat(cs.paddingInlineStart);
          const border = parseFloat(cs.borderInlineStartWidth);
          return {
            n, cell, ch, width: box.width, height: box.height, padStart, border,
            letterSpacing: parseFloat(cs.letterSpacing),
            advances: centres,
            scrollW: input.scrollWidth, clientW: input.clientWidth
          };
        }
        """;

    private sealed record Metrics(int N, double Cell, double Ch, double Width, double Height, double PadStart,
        double Border, double LetterSpacing, double[] Advances, double ScrollW, double ClientW);

    private static async Task<Metrics> MeasureOf(IPage page, string id)
    {
        var m = await page.EvaluateAsync<System.Text.Json.JsonElement>(Measure, id);
        return new Metrics(m.GetProperty("n").GetInt32(), m.GetProperty("cell").GetDouble(), m.GetProperty("ch").GetDouble(),
            m.GetProperty("width").GetDouble(), m.GetProperty("height").GetDouble(), m.GetProperty("padStart").GetDouble(),
            m.GetProperty("border").GetDouble(), m.GetProperty("letterSpacing").GetDouble(),
            m.GetProperty("advances").EnumerateArray().Select(e => e.GetDouble()).ToArray(),
            m.GetProperty("scrollW").GetDouble(), m.GetProperty("clientW").GetDouble());
    }

    [Theory]
    [InlineData("md")]
    [InlineData("sm")]
    [InlineData("lg")]
    [InlineData("grp")]
    public async Task Every_character_advances_exactly_one_cell_and_the_first_is_centred_in_its_cell(string id)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        var m = await MeasureOf(page, id);

        var inset = (m.Cell - m.Ch) / 2;
        // The field is its cells wide, the room a cell leaves round its character at each end, a pixel of edge either side and two pixels over for the caret.
        Assert.Equal(m.N * m.Cell + 2 * inset + 4, m.Width, 0.5);
        // A cell is as tall as the tier's control height, and as wide.
        Assert.Equal(m.Cell, m.Height, 0.5);
        // The advance of a character is its width plus the letter-spacing, and that is one cell.
        for (var i = 1; i < m.N; i++)
            Assert.Equal(m.Cell, m.Advances[i] - m.Advances[i - 1], 0.25);
        // The first character's middle is the middle of the first cell, which starts one inset in from the edge.
        Assert.Equal(inset + m.Cell / 2, m.PadStart + m.Ch / 2, 0.25);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_full_code_fits_without_the_field_scrolling_so_the_cells_stay_under_the_characters()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        await page.FocusAsync("#md");
        await page.Keyboard.TypeAsync("482913");
        Assert.Equal("482913", await page.InputValueAsync("#md"));
        // Any scroll shifts every character off its cell.
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('md').scrollLeft"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_field_posts_and_validates_with_no_script_on_the_page()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture, head: StylesheetTag, withMainScript: false);
        var posted = "() => new FormData(document.getElementById('f')).get('code')";
        var valid = "() => document.getElementById('md').checkValidity()";

        await page.FocusAsync("#md");
        Assert.False(await page.EvaluateAsync<bool>(valid));          // required, empty
        await page.Keyboard.TypeAsync("4829");
        Assert.False(await page.EvaluateAsync<bool>(valid));          // pattern wants six
        await page.Keyboard.TypeAsync("1377");
        Assert.Equal("482913", await page.InputValueAsync("#md"));    // maxlength cut the rest
        Assert.True(await page.EvaluateAsync<bool>(valid));
        Assert.Equal("482913", await page.EvaluateAsync<string>(posted));

        // A letter is a pattern mismatch, as it is on any field.
        await page.FillAsync("#md", "48291x");
        Assert.False(await page.EvaluateAsync<bool>(valid));
    }

    [Fact]
    public async Task A_code_keeps_its_order_on_a_right_to_left_page_and_its_states_colour_the_dividers()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);

        Assert.Equal("ltr", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('rtl')).direction"));
        var rtl = await MeasureOf(page, "rtl");
        Assert.Equal(rtl.Cell, rtl.Advances[1] - rtl.Advances[0], 0.25);

        var edges = await page.EvaluateAsync<string[]>("""
            () => ['md', 'bad', 'off'].map(id => getComputedStyle(document.getElementById(id)).getPropertyValue('--code-edge').trim())
            """);
        var roles = await page.EvaluateAsync<string[]>("""
            () => ['--field-border', '--field-border-danger', '--disabled-border'].map(n => getComputedStyle(document.documentElement).getPropertyValue(n).trim())
            """);
        Assert.Equal(roles, edges);
        Assert.Empty(errors);
    }
}

/// <summary>
/// The cells of a one-time code are painted, and every mode that replaces colours has to leave them visible: a divider
/// is a pixel that differs from the field's own ground, in light, dark, high contrast, forced colours and disabled.
/// </summary>
public class OneTimeCodeEdgeTests : ScriptTestBase
{
    private const string Field = """
        <div style="padding:24px">
          <input class="form-input form-code" id="f" name="c" style="--code-length: 6" maxlength="6" aria-label="Code">
          <input class="form-input form-code" id="d" name="d" style="--code-length: 6; margin-top:16px" maxlength="6" disabled aria-label="Disabled code">
        </div>
        """;

    // Pixel columns across the vertical middle of the field: the ground in the middle of the first cell, and the colour
    // at each divider, as the page paints them.
    private const string Sample = """
        async ([id, b64]) => {
          const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob());
          const c = document.createElement('canvas'); c.width = img.width; c.height = img.height;
          const g = c.getContext('2d'); g.drawImage(img, 0, 0);
          const el = document.getElementById(id), cs = getComputedStyle(el);
          const cell = parseFloat(cs.getPropertyValue('--code-cell'));
          const pad = parseFloat(cs.paddingInlineStart) / 2;
          const y = Math.floor(img.height / 2);
          const px = x => Array.from(g.getImageData(Math.round(x), y, 1, 1).data.slice(0, 3));
          const ground = px(1 + pad + cell / 2);
          const dividers = [];
          const far = p => Math.abs(p[0] - ground[0]) + Math.abs(p[1] - ground[1]) + Math.abs(p[2] - ground[2]);
          for (let k = 1; k <= 5; k++) {
            // The hairline is a pixel wide and may land on either side of the computed edge.
            const x = 1 + pad + k * cell;
            dividers.push([px(x - 2), px(x - 1), px(x), px(x + 1)].sort((a, b) => far(b) - far(a))[0]);
          }
          return { ground, dividers };
        }
        """;

    private static async Task AssertDividersShow(IPage page, string id)
    {
        var shot = await page.Locator("#" + id).ScreenshotAsync();
        var r = await page.EvaluateAsync<System.Text.Json.JsonElement>(Sample, new object[] { id, Convert.ToBase64String(shot) });
        var ground = r.GetProperty("ground").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var i = 0;
        foreach (var d in r.GetProperty("dividers").EnumerateArray())
        {
            i++;
            var rgb = d.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var delta = Math.Abs(rgb[0] - ground[0]) + Math.Abs(rgb[1] - ground[1]) + Math.Abs(rgb[2] - ground[2]);
            Assert.True(delta >= 60, $"#{id}: divider {i} is {string.Join(",", rgb)} on a ground of {string.Join(",", ground)}.");
        }
    }

    [Theory]
    [InlineData(ColorScheme.Light, false, false)]
    [InlineData(ColorScheme.Dark, false, false)]
    [InlineData(ColorScheme.Light, true, false)]
    [InlineData(ColorScheme.Dark, true, false)]
    [InlineData(ColorScheme.Dark, false, true)]
    [InlineData(ColorScheme.Light, false, true)]
    public async Task The_dividers_show_in_light_dark_high_contrast_and_forced_colours(ColorScheme scheme, bool contrast, bool forced)
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open(Field, head: StylesheetTag, colorScheme: scheme, forcedColors: forced ? ForcedColors.Active : null);
        if (contrast) await page.EvaluateAsync<bool>("() => { document.documentElement.setAttribute('data-contrast', 'more'); return true; }");
        await AssertDividersShow(page, "f");
    }

    [Fact]
    public async Task A_disabled_codes_dividers_still_show_in_forced_colours()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open(Field, head: StylesheetTag, forcedColors: ForcedColors.Active);
        await AssertDividersShow(page, "d");
    }
}
