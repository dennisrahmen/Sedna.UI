using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The language setting is a language tag or it is not used, and a cookie the script writes
/// is for HTTPS only where the page is served over it.
/// </summary>
/// <remarks>
/// The language is written into <c>&lt;html lang&gt;</c> and into a cookie, and it is a language tag: a
/// value of any other shape is ignored. Both scripts apply the rule — the main script on save and load, the boot script on load — and the boot script is
/// standalone, so the two hold the same pattern and a test keeps them equal.
/// </remarks>
public class LanguageSettingTests : ScriptTestBase
{
    private const string Cookies = """<script src="/js/Sedna.UI.boot.js" data-lang-cookie="true" data-tz-cookie="tz"></script>""";

    [Theory]
    [InlineData("de")]
    [InlineData("pt-BR")]
    [InlineData("zh-Hant-TW")]
    [InlineData("en-u-ca-gregory")]
    public async Task A_language_tag_is_saved_and_its_cookie_is_secure(string tag)
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>", head: Cookies);

        await Js.Run(page, "t => { sednaUi.configure({ langCookie: true }); sednaUi.settings.save('lang', t); }", tag);

        Assert.Equal(tag, await page.EvaluateAsync<string>("() => document.documentElement.lang"));
        var cookie = (await page.Context.CookiesAsync()).Single(c => c.Name == "sedna.lang");
        Assert.Equal(tag, cookie.Value);
        Assert.True(cookie.Secure, "The language cookie must carry Secure on an HTTPS page.");
        Assert.Equal("/", cookie.Path);
    }

    [Theory]
    [InlineData("en_US")]
    [InlineData("de DE")]
    [InlineData("e")]
    [InlineData("english")]
    [InlineData("en-")]
    [InlineData("<b>")]
    [InlineData("12")]
    [InlineData("")]
    [InlineData("en-aaaaaaaaa")]
    public async Task A_value_that_is_not_a_language_tag_is_not_saved(string value)
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>", head: Cookies);

        await Js.Run(page, "v => { sednaUi.configure({ langCookie: true }); sednaUi.settings.save('lang', v); }", value);

        Assert.Equal("en", await page.EvaluateAsync<string>("() => document.documentElement.lang"));
        Assert.DoesNotContain(await page.Context.CookiesAsync(), c => c.Name == "sedna.lang");
        Assert.Null(await page.EvaluateAsync<string?>("() => localStorage.getItem('sedna.lang')"));
    }

    [Fact]
    public async Task A_stored_value_that_is_not_a_tag_is_ignored_by_the_boot_script_and_by_load()
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>", head: Cookies,
            storage: new Dictionary<string, string> { ["sedna.lang"] = "en_US" });

        Assert.Equal("en", await page.EvaluateAsync<string>("() => document.documentElement.lang"));
        Assert.Equal("en", await page.EvaluateAsync<string>("() => sednaUi.settings.load().lang"));
        Assert.DoesNotContain(await page.Context.CookiesAsync(), c => c.Name == "sedna.lang");
    }

    [Fact]
    public async Task The_boot_script_applies_a_stored_tag_and_writes_secure_cookies()
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>", head: Cookies, withMainScript: false,
            storage: new Dictionary<string, string> { ["sedna.lang"] = "de-AT" });

        Assert.Equal("de-AT", await page.EvaluateAsync<string>("() => document.documentElement.lang"));

        var cookies = await page.Context.CookiesAsync();
        foreach (var name in new[] { "sedna.lang", "tz" })
            Assert.True(cookies.Single(c => c.Name == name).Secure, $"The {name} cookie must carry Secure.");
    }

    [Fact]
    public void The_two_scripts_hold_the_same_language_pattern()
    {
        var core = Regex.Match(File.ReadAllText(Path.Combine(Assets.ProjectDir, "js-parts", "00-core.js")),
            @"var LANGUAGE = (?<re>/.+/);").Groups["re"].Value;
        var boot = Regex.Match(File.ReadAllText(Path.Combine(Assets.ProjectDir, "wwwroot", "js", "Sedna.UI.boot.js")),
            @"var language = (?<re>/.+/);").Groups["re"].Value;

        Assert.NotEmpty(core);
        Assert.Equal(core, boot);
    }

    [Fact]
    public void Every_cookie_the_scripts_write_takes_its_attributes_from_one_place()
    {
        // A write written out by hand is one that forgets Secure when the next one is added.
        var sources = Directory.GetFiles(Path.Combine(Assets.ProjectDir, "js-parts"), "*.js")
            .Append(Path.Combine(Assets.ProjectDir, "wwwroot", "js", "Sedna.UI.boot.js"));
        var offenders = new List<string>();

        foreach (var file in sources)
        {
            foreach (var line in File.ReadAllLines(file))
            {
                if (!Regex.IsMatch(line, @"document\.cookie\s*=")) continue;
                if (!line.Contains("cookieTail", StringComparison.Ordinal))
                    offenders.Add($"{Path.GetFileName(file)}: {line.Trim()}");
            }
        }

        Assert.True(offenders.Count == 0, "A cookie write names its own attributes:\n  " + string.Join("\n  ", offenders));
    }
}
