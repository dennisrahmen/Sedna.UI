using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// The outcome of a copy is announced through a region the app writes; <c>copyText</c> uses the
/// Clipboard API alone and says false where there is none; <c>openTab</c> opens web and
/// <c>blob:</c> addresses and refuses the rest.
/// </summary>
[Collection(ClipboardCollection.Name)]
public partial class CopyAnnounceTests : ScriptTestBase
{
    private const string Body = """
        <button type="button" id="c" data-copy="orders-console-01" data-copy-live="say">Copy</button>
        <span id="say" role="status" data-copy-say-ok="Copied" data-copy-say-failed="Copy failed"></span>
        """;

    [BrowserFact]
    public async Task The_outcome_is_put_in_the_apps_region_and_a_repeat_is_told_apart()
    {
        var page = await Open(Body, clockPausedAt: new DateTime(2030, 1, 1));
        await page.Locator("#c").ClickAsync();
        await Assertions.Expect(page.Locator("#say")).ToHaveTextAsync("Copied");
        await page.Locator("#c").ClickAsync();
        await page.WaitForFunctionAsync("() => document.getElementById('say').textContent === 'Copied\\u00a0'");
        await page.Clock.RunForAsync(2000);
        await Assertions.Expect(page.Locator("#say")).ToHaveTextAsync("");
    }

    [BrowserFact]
    public async Task A_sentence_with_braces_is_said_and_the_flash_ends()
    {
        var page = await Open(Body.Replace("\"Copied\"", "\"Copied {item} now\"", StringComparison.Ordinal), clockPausedAt: new DateTime(2030, 1, 1));
        await page.Locator("#c").ClickAsync();
        await Assertions.Expect(page.Locator("#say")).ToHaveTextAsync("Copied  now");
        await page.Clock.RunForAsync(2000);
        Assert.Null(await page.GetAttributeAsync("#c", "data-copied"));
    }

    [BrowserFact]
    public async Task OpenTab_resolves_a_relative_address_against_the_documents_base_and_refuses_an_empty_one()
    {
        var page = await Open("<p>x</p>");
        // A base set after the scripts have loaded, as a Blazor app's is set before: openTab reads the document's own.
        await Js.Run(page, "() => { const b = document.createElement('base'); b.href = 'https://app.example.org/orders/'; document.head.appendChild(b); }");
        var result = await page.EvaluateAsync<string>("""
            () => { const seen = []; window.open = (u) => { seen.push(u); return null; };
                    return JSON.stringify({ rel: sednaUi.openTab('files/a.pdf'), empty: sednaUi.openTab(''), blank: sednaUi.openTab('   '), none: sednaUi.openTab(null), seen }); }
            """);
        Assert.Equal("{\"rel\":true,\"empty\":false,\"blank\":false,\"none\":false,\"seen\":[\"https://app.example.org/orders/files/a.pdf\"]}", result);
    }

    [BrowserFact]
    public async Task Copy_reports_failure_where_the_clipboard_api_is_not_available_and_tries_nothing_else()
    {
        var page = await Open(Body);
        var result = await page.EvaluateAsync<string>("""
            async () => {
                Object.defineProperty(window, 'isSecureContext', { value: false });
                let legacy = 0;
                document.execCommand = () => { legacy++; return true; };
                const ok = await sednaUi.copyText('x');
                return JSON.stringify({ ok, legacy });
            }
            """);
        Assert.Equal("{\"ok\":false,\"legacy\":0}", result);
        await page.Locator("#c").ClickAsync();
        await Assertions.Expect(page.Locator("#say")).ToHaveTextAsync("Copy failed");
    }

    [BrowserTheory]
    [InlineData("https://example.com/report", true)]
    [InlineData("http://example.com/report", true)]
    [InlineData("/files/report.pdf", true)]
    [InlineData("blob:https://sedna-ui.test/0a1b2c3d", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("JaVaScRiPt:alert(1)", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("file:///etc/hosts", false)]
    public async Task OpenTab_allows_web_and_blob_addresses_and_refuses_the_rest(string url, bool allowed)
    {
        var page = await Open("<p>x</p>");
        var opened = await page.EvaluateAsync<string>("""
            (url) => { let seen = null; window.open = (u) => { seen = u; return null; };
                       const r = sednaUi.openTab(url); return JSON.stringify({ r, seen }); }
            """, url);
        Assert.Contains(allowed ? "\"r\":true" : "\"r\":false", opened, StringComparison.Ordinal);
        Assert.Equal(allowed, !opened.Contains("\"seen\":null", StringComparison.Ordinal));
    }

    // Every copy button in the examples names a live region in the same file, and the region
    // says both outcomes, so no example copies in silence.
    [GeneratedRegex(@"<button\b[^>]*\bdata-copy(?:-target)?\b[^>]*>", RegexOptions.Singleline)]
    private static partial Regex CopyButton();

    [Fact]
    public void Every_copy_button_in_the_examples_is_announced()
    {
        var examples = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "Examples");
        var bad = new List<string>();
        foreach (var file in Directory.EnumerateFiles(examples, "*.razor", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in CopyButton().Matches(text))
            {
                var live = Regex.Match(m.Value, "data-copy-live=\"([^\"]+)\"");
                if (!live.Success) { bad.Add($"{Path.GetFileName(file)}: no data-copy-live"); continue; }
                var region = Regex.Match(text, "id=\"" + Regex.Escape(live.Groups[1].Value) + "\"[^>]*>", RegexOptions.Singleline);
                if (!region.Success || !region.Value.Contains("data-copy-say-ok", StringComparison.Ordinal) || !region.Value.Contains("data-copy-say-failed", StringComparison.Ordinal))
                    bad.Add($"{Path.GetFileName(file)}: region {live.Groups[1].Value} is missing or says one outcome");
            }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Distinct()));
    }
}
