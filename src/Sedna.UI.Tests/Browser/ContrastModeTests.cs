using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// High contrast has three states — the system's setting, <c>data-contrast="more"</c> and
/// <c>data-contrast="off"</c> — and the first gives the same tokens as the second.
/// </summary>
public class ContrastModeTests : ScriptTestBase
{
    /// <summary>Every custom property of the page as the browser computes it, for the tokens the sheet declares.</summary>
    private const string Snapshot = """
        (names) => {
          const cs = getComputedStyle(document.documentElement);
          const out = {};
          for (const n of names) out[n] = cs.getPropertyValue(n).trim();
          return out;
        }
        """;

    private static string[] TokenNames() =>
        [.. Assets.DeclaredCustomProperties(Assets.StripComments(Assets.Css))
            .Where(n => !n.StartsWith("--sedna-", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

    private async Task<Dictionary<string, string>> Tokens(IPage page, string variant, string? contrastAttribute, Contrast preference)
    {
        await page.EmulateMediaAsync(new() { Contrast = preference });
        await page.EvaluateAsync<object?>("""
            ([v, c]) => {
              const r = document.documentElement;
              r.setAttribute('data-variant', v);
              if (c) r.setAttribute('data-contrast', c); else r.removeAttribute('data-contrast');
            }
            """, new[] { variant, contrastAttribute! });
        return await page.EvaluateAsync<Dictionary<string, string>>(Snapshot, TokenNames());
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task The_system_setting_gives_the_tokens_of_the_attribute(string variant)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<p>x</p>");

        var normal = await Tokens(page, variant, null, Contrast.NoPreference);
        var attribute = await Tokens(page, variant, "more", Contrast.NoPreference);
        var system = await Tokens(page, variant, null, Contrast.More);

        // The mode has to change something, or the comparison below proves nothing.
        Assert.True(normal.Count(t => attribute[t.Key] != t.Value) > 20, "data-contrast=\"more\" changed almost no token.");

        var differ = attribute.Where(t => system[t.Key] != t.Value).Select(t => t.Key).ToList();
        Assert.True(differ.Count == 0,
            $"prefers-contrast: more and data-contrast=\"more\" differ in {variant}: {string.Join(", ", differ)}");
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task Off_keeps_the_normal_tokens_against_the_system_setting(string variant)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<p>x</p>");

        var normal = await Tokens(page, variant, null, Contrast.NoPreference);
        var off = await Tokens(page, variant, "off", Contrast.More);

        var differ = normal.Where(t => off[t.Key] != t.Value).Select(t => t.Key).ToList();
        Assert.True(differ.Count == 0,
            $"data-contrast=\"off\" under prefers-contrast: more changed {string.Join(", ", differ)} in {variant}");
    }

    private static string Css(SednaTheme theme) =>
        SednaUiBrand.ToCss(new SednaUiOptions { Themes = [SednaTheme.Sedna, theme], Default = "sedna" });

    [Theory]
    [InlineData("", "no-preference", "rgb(255, 240, 246)")]
    [InlineData("more", "no-preference", null)]
    [InlineData("", "more", null)]
    [InlineData("off", "more", "rgb(255, 240, 246)")]
    [InlineData("off", "no-preference", "rgb(255, 240, 246)")]
    public async Task A_themes_roles_stand_aside_for_the_system_setting_unless_the_app_turns_it_off(string attribute, string preference, string? expected)
    {
        if (NoBrowser) return;
        var theme = new SednaTheme("pink", SednaColours.Sedna)
        {
            LightRoles = new Dictionary<string, string> { ["--card-bg"] = "#fff0f6" },
        };
        var (page, errors) = await OpenStyled("""<div class="card" id="c">Card</div>""", extraHead: $"<style>{Css(theme)}</style>");
        await page.EmulateMediaAsync(new() { Contrast = preference == "more" ? Contrast.More : Contrast.NoPreference });

        var bg = await page.EvaluateAsync<string>("""
            (c) => {
              const r = document.documentElement;
              r.setAttribute('data-theme', 'pink'); r.setAttribute('data-variant', 'light');
              if (c) r.setAttribute('data-contrast', c); else r.removeAttribute('data-contrast');
              return getComputedStyle(document.getElementById('c')).backgroundColor;
            }
            """, attribute);

        if (expected is null) Assert.NotEqual("rgb(255, 240, 246)", await ColourReader.Rgb(page, bg));
        else Assert.Equal(expected, await ColourReader.Rgb(page, bg));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_themes_roles_stand_aside_in_forced_colours()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var theme = new SednaTheme("pink", SednaColours.Sedna)
        {
            DarkRoles = new Dictionary<string, string> { ["--card-bg"] = "#fff0f6", ["--brand-solid"] = "#d62828" },
        };
        var (page, _) = await OpenStyled("""<div class="card" id="c">Card</div><i id="p"></i>""", extraHead: $"<style>{Css(theme)}</style>");
        await page.EvaluateAsync<object?>("() => document.documentElement.setAttribute('data-theme', 'pink')");

        async Task<string> Brand() => await page.EvaluateAsync<string>("""
            () => { const p = document.getElementById('p'); p.style.cssText = 'forced-color-adjust:none;background-color:var(--brand-solid)';
                    return getComputedStyle(p).backgroundColor; }
            """);

        var normal = await Brand();
        Assert.Equal("rgb(214, 40, 40)", await ColourReader.Rgb(page, normal));

        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        var forced = await Brand();
        await page.EvaluateAsync<object?>("() => { const p = document.getElementById('p'); p.style.cssText = 'forced-color-adjust:none;background-color:Highlight'; }");
        var highlight = await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('p')).backgroundColor");
        Assert.Equal(highlight, forced);
    }

    [Theory]
    [InlineData("more", "more")]
    [InlineData("off", "off")]
    [InlineData("system", null)]
    [InlineData("loud", null)]
    public async Task The_boot_script_stamps_a_stored_choice_and_nothing_else(string stored, string? expected)
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>", head: BootTag, withMainScript: false,
            storage: new Dictionary<string, string> { ["sedna.contrast"] = stored });

        Assert.Equal(expected, await page.EvaluateAsync<string?>("() => document.documentElement.getAttribute('data-contrast')"));
    }

    [Fact]
    public async Task Nothing_stored_leaves_the_pages_own_attribute_alone()
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>", head: "<script>document.documentElement.setAttribute('data-contrast', 'more')</script>" + BootTag);

        Assert.Equal("more", await page.EvaluateAsync<string?>("() => document.documentElement.getAttribute('data-contrast')"));
        // A save of another setting rewrites the others and leaves this one: nothing was stored for it.
        await page.EvaluateAsync<object?>("() => sednaUi.settings.save('density', 'compact')");
        Assert.Equal("more", await page.EvaluateAsync<string?>("() => document.documentElement.getAttribute('data-contrast')"));
        Assert.Equal("more", await page.EvaluateAsync<string>("() => sednaUi.settings.load().contrast"));
    }

    [Fact]
    public async Task Saving_the_contrast_applies_it_and_system_takes_it_away()
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>", head: BootTag);
        string? Attribute() => page.EvaluateAsync<string?>("() => document.documentElement.getAttribute('data-contrast')").GetAwaiter().GetResult();

        Assert.Equal("system", await page.EvaluateAsync<string>("() => sednaUi.settings.load().contrast"));
        await page.EvaluateAsync<object?>("() => sednaUi.settings.save('contrast', 'off')");
        Assert.Equal("off", Attribute());
        Assert.Equal("off", await page.EvaluateAsync<string>("() => sednaUi.settings.load().contrast"));
        await page.EvaluateAsync<object?>("() => sednaUi.settings.save('contrast', 'more')");
        Assert.Equal("more", Attribute());
        await page.EvaluateAsync<object?>("() => sednaUi.settings.save('contrast', 'system')");
        Assert.Null(Attribute());
        Assert.Equal("system", await page.EvaluateAsync<string>("() => sednaUi.settings.load().contrast"));
    }
}
