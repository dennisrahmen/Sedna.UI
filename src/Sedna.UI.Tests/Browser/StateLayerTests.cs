using System.Text.Json;
using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Every control has every state: it answers the pointer, looks pressed while it is pressed, rings for the
/// keyboard, and disabled looks disabled and answers nothing.
/// </summary>
public class StateLayerTests : ScriptTestBase
{
    private static string Fixture(string attributes) =>
        "<style>.cell{padding:12px;position:relative;inline-size:260px}.cell [data-control]{position:relative!important;inset:auto!important}</style>"
        + "<div style=\"display:flex;flex-wrap:wrap\">"
        + string.Concat(ControlFamily.All.Select(c =>
            $"<div class=\"cell\" data-family=\"{c.Class}\">{c.Html.Replace(" @", " data-control " + attributes, StringComparison.Ordinal)}</div>"))
        + "</div>";

    private const string Look = """
        family => {
          const e = document.querySelector(`[data-family="${family}"] [data-control]`), s = getComputedStyle(e);
          return JSON.stringify({ image: s.backgroundImage, fill: s.backgroundColor, ink: s.color, edge: s.borderTopColor + s.borderBottomColor,
            shadow: s.boxShadow, line: s.textDecorationLine + [...e.children].map(c => getComputedStyle(c).textDecorationLine), opacity: s.opacity, scale: s.transform + s.scale, filter: s.filter, cursor: s.cursor, z: s.zIndex,
            outline: s.outlineStyle + ' ' + s.outlineWidth });
        }
        """;

    private static async Task<JsonElement> Read(Microsoft.Playwright.IPage page, string family) =>
        JsonDocument.Parse(await page.EvaluateAsync<string>(Look, family)).RootElement;

    private static Dictionary<string, string> Paint(JsonElement look) => look.EnumerateObject()
        .Where(p => p.Name is not ("outline" or "z" or "cursor")).ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);

    private static bool Same(JsonElement a, JsonElement b)
    {
        var x = Paint(a);
        var y = Paint(b);
        return x.All(p => y[p.Key] == p.Value);
    }

    private static async Task Still(Microsoft.Playwright.IPage page) =>
        await page.AddStyleTagAsync(new() { Content = "*,*::before,*::after{transition:none!important;animation:none!important}" });

    private static async Task<(float X, float Y)> Centre(Microsoft.Playwright.IPage page, string family)
    {
        var at = await page.EvaluateAsync<float[]>("""
            family => { const e = document.querySelector(`[data-family="${family}"] [data-control]`); e.scrollIntoView({ block: 'center' });
              const r = e.getClientRects()[0]; return [r.left + Math.min(r.width / 2, 40), r.top + r.height / 2]; }
            """, family);
        return (at[0], at[1]);
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task Every_control_looks_pressed_while_it_is_pressed(string variant)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture(""));
        await page.EvaluateAsync("v => { document.documentElement.setAttribute('data-variant', v); addEventListener('click', e => e.preventDefault(), true); }", variant);
        await Still(page);
        var flat = new List<string>();
        foreach (var family in ControlFamily.All)
        {
            await page.Mouse.MoveAsync(0, 0);
            var rest = await Read(page, family.Class);
            var (x, y) = await Centre(page, family.Class);
            await page.Mouse.MoveAsync(x, y);
            var hover = await Read(page, family.Class);
            await page.Mouse.DownAsync();
            var pressed = await Read(page, family.Class);
            await page.Mouse.MoveAsync(0, 0);
            await page.Mouse.UpAsync();
            if (Same(rest, hover)) flat.Add($".{family.Class}: under the pointer it looks as it does at rest");
            if (Same(hover, pressed)) flat.Add($".{family.Class}: pressed it looks as it does under the pointer");
        }
        Assert.True(flat.Count == 0, "Add these to 69-states.css, or their hover to their own part:\n  " + string.Join("\n  ", flat));
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("aria-disabled=\"true\"")]
    public async Task A_disabled_control_looks_disabled_and_answers_nothing(string attributes)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture(""));
        await Still(page);
        var able = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var family in ControlFamily.All) able[family.Class] = await Read(page, family.Class);
        await page.EvaluateAsync("""
            native => {
              addEventListener('click', e => e.preventDefault(), true);
              for (const e of document.querySelectorAll('[data-control]'))
                if (native && 'disabled' in e) e.disabled = true; else e.setAttribute('aria-disabled', 'true');
            }
            """, attributes == "disabled");
        var wrong = new List<string>();
        foreach (var family in ControlFamily.All.Where(f => f.Disables))
        {
            await page.Mouse.MoveAsync(0, 0);
            var rest = await Read(page, family.Class);
            var (x, y) = await Centre(page, family.Class);
            await page.Mouse.MoveAsync(x, y);
            var hover = await Read(page, family.Class);
            await page.Mouse.DownAsync();
            var pressed = await Read(page, family.Class);
            await page.Mouse.MoveAsync(0, 0);
            await page.Mouse.UpAsync();
            if (Same(able[family.Class], rest)) wrong.Add($".{family.Class}: disabled it looks as it does enabled");
            if (!Same(rest, hover)) wrong.Add($".{family.Class}: disabled it answers the pointer");
            if (!Same(rest, pressed)) wrong.Add($".{family.Class}: disabled it looks pressed");
            if (hover.GetProperty("cursor").GetString() != "not-allowed") wrong.Add($".{family.Class}: disabled its cursor is {hover.GetProperty("cursor").GetString()}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n  ", wrong));
    }

    [Fact]
    public async Task Every_control_rings_for_the_keyboard()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<button type=\"button\" id=\"first\">First</button>" + Fixture(""));
        await Still(page);
        // The browser rings for a scripted focus once the reader has used the keyboard.
        await page.Keyboard.PressAsync(Keys.Tab);
        var silent = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('[data-control]')].map(e => {
              const target = e.matches('label') ? e.querySelector('input') : e;
              target.focus({ focusVisible: true });
              const s = getComputedStyle(e);
              return s.outlineStyle === 'solid' && parseFloat(s.outlineWidth) >= 2 ? '' : e.closest('[data-family]').dataset.family + ': ' + s.outline;
            }).filter(Boolean)
            """);
        Assert.True(silent.Length == 0, "No ring on:\n  " + string.Join("\n  ", silent));
    }

    [Fact]
    public void Every_class_with_a_hover_is_a_control_or_says_why_not()
    {
        var css = Assets.StripComments(Assets.Css);
        var known = ControlFamily.All.Select(c => c.Class).ToHashSet(StringComparer.Ordinal);
        var hovered = new SortedSet<string>(StringComparer.Ordinal);
        foreach (Match rule in Regex.Matches(css, @"(?<=^|[{};])(?<s>[^{};]+)\{"))
            foreach (Match compound in Regex.Matches(rule.Groups["s"].Value, @"(?<own>[\w.\-]+)(?:\[[^\]]*\]|:(?!hover)[\w-]+(?:\((?:[^()]|\([^()]*\))*\))?)*:(?:hover|is\([^()]*:hover)"))
                if (Regex.Matches(compound.Groups["own"].Value, @"\.([\w-]+)") is [var first, ..]) hovered.Add(first.Groups[1].Value);
        Assert.Contains("btn", hovered);

        // A tone, a size or an emphasis is the family's own modifier.
        static string Family(string name) => name.Split("--")[0];
        var unknown = hovered.Where(c => !known.Contains(c) && !known.Contains(Family(c))
            && !ControlFamily.NotControls.ContainsKey(c) && !ControlFamily.NotControls.ContainsKey(Family(c))).ToList();
        Assert.True(unknown.Count == 0, "Add each to ControlFamilies.cs, as a control or with the reason why it is none: " + string.Join(", ", unknown));
    }

    [Fact]
    public void Every_control_of_the_state_layer_is_measured()
    {
        var css = Assets.StripComments(Assets.CssPart("69-states.css"));
        var known = ControlFamily.All.Select(c => c.Class).Concat(ControlFamily.NotControls.Keys).ToHashSet(StringComparer.Ordinal);
        // Classes that only stand round a control.
        var round = new HashSet<string>(StringComparer.Ordinal) { "nav-group", "accordion", "file-tile-open", "inbox-item-title", "chat-launcher" };
        var missing = Assets.ClassSelectors(css).Where(c => !known.Contains(c) && !round.Contains(c)).Order(StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0, "Add to ControlFamilies.cs: " + string.Join(", ", missing));
    }
}
