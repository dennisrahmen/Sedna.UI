using System.Text.Json;
using Sedna.UI.Tests.TestSupport;
using Sedna.UI.Tests.Css;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// Every control is as tall as its height token in every density and at every root size: the room above and
/// below its line is what the tier's height leaves round it, up to the tier's own, so a density that lowers the
/// token does not leave the padding behind to push the control past it.
/// </summary>
public class ControlHeightEveryDensityTests : ScriptTestBase
{
    private static string Controls()
    {
        var html = new System.Text.StringBuilder();
        foreach (var (tier, token) in new[] { ("", "--control-height"), ("--sm", "--control-height-sm"), ("--lg", "--control-height-lg") })
        {
            var b = tier.Length == 0 ? "" : "btn" + tier;
            var f = tier.Length == 0 ? "" : "form-input" + tier;
            var sel = tier.Length == 0 ? "" : "form-select" + tier;
            var seg = tier.Length == 0 ? "" : "segmented" + tier;
            html.Append($"""
                <button class="btn {b}" data-tok="{token}" data-n="button text {tier}">Save</button>
                <button class="btn {b}" data-tok="{token}" data-n="button span {tier}"><span>Save</span></button>
                <button class="btn {b}" data-tok="{token}" data-n="button icon and span {tier}"><i class="ri-save-line"></i> <span>Save</span></button>
                <button class="btn btn--icon {b}" data-tok="{token}" data-n="button icon {tier}" aria-label="Save"><i class="ri-save-line"></i></button>
                <button class="btn btn--pill {b}" data-tok="{token}" data-n="pill {tier}"><i class="ri-save-line"></i><span>Save</span></button>
                <button class="btn btn--pill btn--icon {b}" data-tok="{token}" data-n="pill icon {tier}" aria-label="Save"><i class="ri-save-line"></i></button>
                <input class="form-input {f}" data-tok="{token}" data-n="input {tier}" value="x" aria-label="x">
                <select class="form-select {sel}" data-tok="{token}" data-n="select {tier}" aria-label="x"><option>x</option></select>
                <div class="segmented {seg}" data-tok="{token}" data-n="segmented {tier}"><label class="segmented-option"><input type="radio" name="s{tier}" checked> One</label><label class="segmented-option"><input type="radio" name="s{tier}"> Two</label></div>
                <div class="input-group {(tier.Length == 0 ? "" : "input-group" + tier)}" data-tok="{token}" data-n="input group {tier}"><span class="input-affix">@</span><input class="form-input" value="x" aria-label="x"></div>
                <div class="form-combo {(tier.Length == 0 ? "" : "form-combo" + tier)}"><div class="form-combo-box" data-tok="{token}" data-n="combo {tier}"><input class="form-combo-input" value="x" aria-label="x"></div></div>
                <div class="form-value-display {(tier.Length == 0 ? "" : "form-value-display" + tier)}" data-tok="{token}" data-n="value display {tier}">x</div>
                <input class="search-input {(tier.Length == 0 ? "" : "search-input" + tier)}" data-tok="{token}" data-n="search {tier}" value="x" aria-label="x">
                """);
        }
        html.Append("""
            <span class="chip" data-tok="--control-height-sm" data-n="chip"><span class="chip-label">x</span></span>
            <span class="chip chip--lg" data-tok="--control-height" data-n="chip large"><span class="chip-label">x</span></span>
            <textarea class="form-input" rows="1" data-tok="--control-height" data-n="textarea" aria-label="x">x</textarea>
            """);
        return $"<div style=\"display:flex;flex-direction:column;align-items:flex-start;gap:4px\">{html}</div>";
    }

    public static TheoryData<string, int> Cases()
    {
        var data = new TheoryData<string, int>();
        foreach (var density in new[] { "", "compact", "touch" })
            foreach (var root in new[] { 16, 20, 24 })
                data.Add(density, root);
        return data;
    }

    [BrowserTheory]
    [MemberData(nameof(Cases))]
    public async Task Every_control_equals_its_height_token(string density, int root)
    {
        var (page, _) = await OpenStyled(Controls());
        await Js.Run(page, "([d, r]) => { const h = document.documentElement; if (d) h.setAttribute('data-density', d); h.style.fontSize = r + 'px'; }", new object[] { density, root });
        var rows = await page.EvaluateAsync<JsonElement>("""
            () => [...document.querySelectorAll('[data-tok]')].map(e => {
                const d = document.createElement('div'); d.style.cssText = 'position:absolute;width:var(' + e.dataset.tok + ')';
                document.body.append(d); const token = d.getBoundingClientRect().width; d.remove();
                return [e.dataset.n, e.getBoundingClientRect().height, token];
            })
            """);
        var off = rows.EnumerateArray()
            .Where(r => Math.Abs(r[1].GetDouble() - r[2].GetDouble()) > 0.2)
            .Select(r => $"{r[0].GetString()}: {r[1].GetDouble():0.##}px, token {r[2].GetDouble():0.##}px").ToList();
        Assert.True(off.Count == 0, $"{(density.Length == 0 ? "default" : density)} density, root {root}px:\n  " + string.Join("\n  ", off));
    }

    /// <summary>The tiers the fixture builds, and the ones that are not a field's height, with why.</summary>
    private static readonly Dictionary<string, string> Tiers = new(StringComparer.Ordinal)
    {
        [".btn--sm"] = "", [".btn--lg"] = "",
        [".form-input--sm"] = "", [".form-input--lg"] = "",
        [".form-select--sm"] = "", [".form-select--lg"] = "",
        [".input-group--sm"] = "", [".input-group--lg"] = "",
        [".segmented--sm"] = "", [".segmented--lg"] = "",
        [".form-combo--sm"] = "", [".form-combo--lg"] = "",
        [".form-value-display--sm"] = "", [".form-value-display--lg"] = "",
        [".search-input--sm"] = "", [".search-input--lg"] = "",
        [".chip--lg"] = "",
        [".chip--sm"] = "a step under the small tier on purpose, for a dense row",
        [".dropzone--sm"] = "a drop target, not a field",
        [".form-code--sm"] = "its cells are the tier; ControlHeightTests holds them",
        [".form-code--lg"] = "its cells are the tier; ControlHeightTests holds them",
        [".rating--sm:has(input)"] = "a row of stars with a floor; ControlHeightTests holds it",
        [".rating--lg:has(input)"] = "a row of stars with a floor; ControlHeightTests holds it",
        [".skeleton-control--sm"] = "a placeholder",
        [".skeleton-control--lg"] = "a placeholder",
    };

    /// <summary>A control family's tier modifier that takes a height from the tokens is either measured here or exempt, so a new tier cannot be missed.</summary>
    [Fact]
    public void Every_tier_modifier_that_takes_a_height_from_the_tokens_is_in_the_fixture_or_exempt()
    {
        var css = Assets.StripComments(Assets.Css);
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(css, @"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}"))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(m.Groups["body"].Value, @"(?:min-height|min-block-size|height|--btn-h|--code-cell)\s*:\s*[^;]*var\(--control-height(?:-sm|-lg)?\)")) continue;
            foreach (var sel in m.Groups["selector"].Value.Split(',').Select(Assets.Squash))
                if (System.Text.RegularExpressions.Regex.IsMatch(sel, @"^\.[a-z-]+--(?:sm|lg)(?::has\(input\))?$")) found.Add(sel);
        }
        Assert.True(found.Count >= 10, "The tier modifiers were not found in the stylesheet.");
        var missing = found.Where(n => !Tiers.ContainsKey(n)).ToList();
        Assert.True(missing.Count == 0, "A tier modifier takes a height from the tokens and the fixture neither builds it nor says why not:\n  " + string.Join("\n  ", missing));
        var stale = Tiers.Keys.Where(n => !found.Contains(n)).ToList();
        Assert.True(stale.Count == 0, "The fixture names a tier the stylesheet no longer has:\n  " + string.Join("\n  ", stale));
    }
}
