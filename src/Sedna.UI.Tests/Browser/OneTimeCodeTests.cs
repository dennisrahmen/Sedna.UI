using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A one-time code is ONE input in a box of cells: the box is exactly its cells wide, a click anywhere in it is a click
/// in a cell, a full code does not scroll, each character sits in the middle of its cell in both engines, and the field
/// posts and validates by the platform.
/// </summary>
public class OneTimeCodeTests : ScriptTestBase
{
    private const string Fixture = """
        <form id="f" method="post" action="/x" style="padding:24px">
          <div class="sedna-col sedna-gap-12">
            <span class="form-code" id="md-box" style="--code-length: 6"><input class="form-code-input" id="md" name="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" pattern="[0-9]{6}" required aria-label="Sign-in code"></span>
            <span class="form-code form-code--sm" id="sm-box" style="--code-length: 4"><input class="form-code-input" id="sm" name="pin-sm" inputmode="numeric" maxlength="4" pattern="[0-9]{4}" aria-label="PIN, small"></span>
            <span class="form-code form-code--lg" id="lg-box" style="--code-length: 4"><input class="form-code-input" id="lg" name="pin-lg" inputmode="numeric" maxlength="4" pattern="[0-9]{4}" aria-label="PIN, large"></span>
            <span class="form-code" id="grp-box" style="--code-length: 8; --code-group: 4"><input class="form-code-input" id="grp" name="rec" maxlength="8" aria-label="Recovery code"></span>
            <span class="form-code" id="off-box" style="--code-length: 6"><input class="form-code-input" id="off" name="off" disabled aria-label="Disabled code"></span>
            <span class="form-code" id="bad-box" style="--code-length: 6"><input class="form-code-input" id="bad" name="bad" value="482913" aria-invalid="true" aria-label="Rejected code"></span>
            <span class="form-code" id="warn-box" style="--code-length: 6"><input class="form-code-input" id="warn" name="warn" data-state="warn" aria-label="Unusual code"></span>
          </div>
        </form>
        <div dir="rtl" style="padding:24px"><span class="form-code" id="rtl-box" style="--code-length: 6"><input class="form-code-input" id="rtl" name="r" maxlength="6" aria-label="Code, right to left"></span></div>
        """;

    // The box, and where the glyphs of a probe in the input's own type fall against it.
    private const string Measure = """
        id => {
          const input = document.getElementById(id), box = input.parentElement;
          const cs = getComputedStyle(input), bs = getComputedStyle(box);
          const n = Number(bs.getPropertyValue('--code-length'));
          const lengthPx = v => { const p = document.createElement('span'); p.style.cssText = 'position:absolute;visibility:hidden;inline-size:' + v; document.body.appendChild(p); const w = p.getBoundingClientRect().width; p.remove(); return w; };
          const cell = lengthPx(bs.getPropertyValue('--code-cell'));
          const probe = document.createElement('span');
          probe.style.cssText = 'position:absolute;visibility:hidden;white-space:pre;direction:ltr;padding:0;border:0;';
          for (const p of ['fontFamily','fontSize','fontWeight','fontVariantNumeric','letterSpacing']) probe.style[p] = cs[p];
          probe.textContent = '0'.repeat(n);
          document.body.appendChild(probe);
          const range = document.createRange(), text = probe.firstChild, left = probe.getBoundingClientRect().left;
          const advances = [];
          for (let i = 0; i < n; i++) { range.setStart(text, i); range.setEnd(text, i + 1); advances.push(range.getBoundingClientRect().left - left); }
          probe.textContent = '0'; probe.style.letterSpacing = '0';
          const ch = probe.getBoundingClientRect().width;
          probe.remove();
          const b = box.getBoundingClientRect(), i = input.getBoundingClientRect();
          return { n, cell, ch, width: b.width, height: b.height,
                   firstCentre: (i.left - b.left) + parseFloat(cs.paddingInlineStart) + ch / 2, advances };
        }
        """;

    private sealed record Metrics(int N, double Cell, double Ch, double Width, double Height, double FirstCentre, double[] Advances);

    private static async Task<Metrics> MeasureOf(IPage page, string id)
    {
        var m = await page.EvaluateAsync<System.Text.Json.JsonElement>(Measure, id);
        return new Metrics(m.GetProperty("n").GetInt32(), m.GetProperty("cell").GetDouble(), m.GetProperty("ch").GetDouble(),
            m.GetProperty("width").GetDouble(), m.GetProperty("height").GetDouble(), m.GetProperty("firstCentre").GetDouble(),
            m.GetProperty("advances").EnumerateArray().Select(e => e.GetDouble()).ToArray());
    }

    [Theory]
    [InlineData("md")]
    [InlineData("sm")]
    [InlineData("lg")]
    [InlineData("grp")]
    [InlineData("rtl")]
    public async Task The_box_is_exactly_its_cells_and_each_character_is_centred_in_its_cell(string id)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        var m = await MeasureOf(page, id);

        Assert.Equal(m.N * m.Cell, m.Width, 0.5);                 // nothing before the first cell or after the last
        Assert.Equal(m.Cell, m.Height, 0.5);
        for (var i = 1; i < m.N; i++) Assert.Equal(m.Cell, m.Advances[i] - m.Advances[i - 1], 0.25);
        Assert.Equal(m.Cell / 2, m.FirstCentre, 0.75);            // the middle of the first character is the middle of the first cell
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("md")]
    [InlineData("sm")]
    [InlineData("lg")]
    public async Task A_click_two_pixels_inside_either_end_lands_in_the_first_or_the_last_cell(string id)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        var m = await MeasureOf(page, id);
        var box = await page.Locator("#" + id + "-box").BoundingBoxAsync();
        var y = box!.Y + box.Height / 2;

        // Both points are the input, and the box ends where the cells do.
        foreach (var x in new[] { box.X + 2, box.X + box.Width - 2 })
            Assert.Equal(id, await page.EvaluateAsync<string>("p => { const [x, y] = p.split(',').map(Number); return document.elementFromPoint(x, y).id; }", FormattableString.Invariant($"{x},{y}")));
        Assert.Equal(m.N * m.Cell, box.Width, 0.5);

        // A click at the start puts the caret before the first character; at the end of a code one short of full, in the last cell.
        await page.Mouse.ClickAsync(box.X + box.Width - 2, y);
        await page.Keyboard.TypeAsync(new string('7', m.N - 1));
        await page.Mouse.ClickAsync(box.X + box.Width - 2, y);
        Assert.Equal(m.N - 1, await page.EvaluateAsync<int>("id => document.getElementById(id).selectionStart", id));
        await page.Keyboard.TypeAsync("9");
        Assert.Equal(new string('7', m.N - 1) + "9", await page.InputValueAsync("#" + id));
        await page.Mouse.ClickAsync(box.X + 2, y);
        Assert.Equal(0, await page.EvaluateAsync<int>("id => document.getElementById(id).selectionStart", id));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_full_code_does_not_scroll_the_field()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        await page.FocusAsync("#md");
        await page.Keyboard.TypeAsync("482913");
        Assert.Equal("482913", await page.InputValueAsync("#md"));
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('md').scrollLeft"));
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('md-box').scrollLeft"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_field_posts_and_validates_with_no_script_on_the_page()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture, head: StylesheetTag, withMainScript: false);
        var valid = "() => document.getElementById('md').checkValidity()";
        await page.FocusAsync("#md");
        Assert.False(await page.EvaluateAsync<bool>(valid));
        await page.Keyboard.TypeAsync("4829");
        Assert.False(await page.EvaluateAsync<bool>(valid));
        await page.Keyboard.TypeAsync("1377");
        Assert.Equal("482913", await page.InputValueAsync("#md"));
        Assert.True(await page.EvaluateAsync<bool>(valid));
        Assert.Equal("482913", await page.EvaluateAsync<string>("() => new FormData(document.getElementById('f')).get('code')"));
        await page.FillAsync("#md", "48291x");
        Assert.False(await page.EvaluateAsync<bool>(valid));
    }

    [Fact]
    public async Task The_box_takes_its_edge_ring_and_dividers_from_the_state_of_the_input_and_keeps_its_order_in_rtl()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        Assert.Equal("ltr", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('rtl-box')).direction"));

        var edges = await page.EvaluateAsync<string[]>("""
            () => ['md', 'bad', 'off', 'warn'].map(id => getComputedStyle(document.getElementById(id + '-box')).getPropertyValue('--code-edge').trim())
            """);
        var roles = await page.EvaluateAsync<string[]>("""
            () => ['--code-divider', '--field-border-danger', '--disabled-border', '--field-border-warn'].map(n => getComputedStyle(document.documentElement).getPropertyValue(n).trim())
            """);
        Assert.Equal(roles, edges);

        // The ring is the box's, and it hugs the cells: the box is no wider than they are while it shows.
        Assert.Equal("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('md-box')).outlineStyle"));
        await page.FocusAsync("#md");
        await page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('md-box')).outlineStyle !== 'none'");
        var w = await page.Locator("#md-box").BoundingBoxAsync();
        Assert.Equal(6 * 36, w!.Width, 1.5);
        Assert.Empty(errors);
    }
}

/// <summary>
/// The cells of a one-time code are painted, and every mode that replaces colours has to leave them visible: a divider
/// is a pixel that differs from the box's own ground, in light, dark, high contrast, forced colours and disabled.
/// </summary>
public class OneTimeCodeEdgeTests : ScriptTestBase
{
    private const string Field = """
        <div style="padding:24px">
          <span class="form-code" id="f-box" style="--code-length: 6"><input class="form-code-input" id="f" name="c" maxlength="6" aria-label="Code"></span>
          <br><br>
          <span class="form-code" id="d-box" style="--code-length: 6"><input class="form-code-input" id="d" name="d" maxlength="6" disabled aria-label="Disabled code"></span>
        </div>
        """;

    private const string Sample = """
        async ([id, b64]) => {
          const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob());
          const c = document.createElement('canvas'); c.width = img.width; c.height = img.height;
          const g = c.getContext('2d'); g.drawImage(img, 0, 0);
          const lengthPx = v => { const p = document.createElement('span'); p.style.cssText = 'position:absolute;visibility:hidden;inline-size:' + v; document.body.appendChild(p); const w = p.getBoundingClientRect().width; p.remove(); return w; };
          const cell = lengthPx(getComputedStyle(document.getElementById(id + '-box')).getPropertyValue('--code-cell'));
          const y = Math.floor(img.height / 2);
          const px = x => Array.from(g.getImageData(Math.round(x), y, 1, 1).data.slice(0, 3));
          const ground = px(cell / 2);
          const far = p => Math.abs(p[0] - ground[0]) + Math.abs(p[1] - ground[1]) + Math.abs(p[2] - ground[2]);
          const dividers = [];
          for (let k = 1; k <= 5; k++) {
            const x = k * cell;
            dividers.push([px(x - 2), px(x - 1), px(x), px(x + 1)].sort((a, b) => far(b) - far(a))[0]);
          }
          return { ground, dividers };
        }
        """;

    private static async Task AssertDividersShow(IPage page, string id)
    {
        var shot = await page.Locator("#" + id + "-box").ScreenshotAsync();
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

    [BrowserTheory]
    [InlineData(ColorScheme.Light, false)]
    [InlineData(ColorScheme.Dark, false)]
    [InlineData(ColorScheme.Light, true)]
    [InlineData(ColorScheme.Dark, true)]
    public async Task The_dividers_show_in_light_dark_and_high_contrast(ColorScheme scheme, bool contrast)
    {
        var page = await Open(Field, head: StylesheetTag, colorScheme: scheme);
        if (contrast) await page.EvaluateAsync<bool>("() => { document.documentElement.setAttribute('data-contrast', 'more'); return true; }");
        await AssertDividersShow(page, "f");
    }

    [BrowserTheory(Needs = Capability.ForcedColors)]
    [InlineData(ColorScheme.Dark)]
    [InlineData(ColorScheme.Light)]
    public async Task The_dividers_show_in_forced_colours(ColorScheme scheme)
    {
        var page = await Open(Field, head: StylesheetTag, colorScheme: scheme, forcedColors: ForcedColors.Active);
        await AssertDividersShow(page, "f");
    }

    [Fact]
    public async Task A_disabled_codes_dividers_still_show_in_forced_colours()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open(Field, head: StylesheetTag, forcedColors: ForcedColors.Active);
        await AssertDividersShow(page, "d");
    }

    [Fact]
    public async Task A_disabled_codes_dividers_show_outside_forced_colours()
    {
        if (NoBrowser) return;
        var page = await Open(Field, head: StylesheetTag);
        await AssertDividersShow(page, "d");
    }
}
