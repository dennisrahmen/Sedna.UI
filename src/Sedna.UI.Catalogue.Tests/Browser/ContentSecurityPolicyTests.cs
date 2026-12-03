using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Catalogue.Http;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The catalogue serves the Content Security Policy <c>docs/getting-started.md</c> documents, and nothing on
/// any page breaks it.
/// </summary>
/// <remarks>
/// <para>
/// The policy is read out of the documentation, with a nonce of its own for each page, so what an app copies
/// is what the site runs. The scan loads every page the run is asked to scan with a
/// <c>securitypolicyviolation</c> listener in place before the page's first script, and fails on one.
/// </para>
/// <para>
/// An inline handler breaks the policy only when it is clicked, which a load does not do. So an example holds no
/// handler attribute at all — <c>ExampleHandlers</c> below — and its dialogs open and close with
/// <c>command</c> and <c>commandfor</c>.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class ContentSecurityPolicyTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Listen = """
        window.__csp = [];
        document.addEventListener('securitypolicyviolation', e => window.__csp.push(
            e.effectiveDirective + ' blocked ' + (e.blockedURI || 'inline') + ' at ' + (e.sourceFile || 'the page') + ':' + e.lineNumber
            + (e.sample ? ' [' + e.sample.slice(0, 60) + ']' : '')));
        """;

    private static string Documented
    {
        get
        {
            var docs = File.ReadAllText(Path.Combine(Sedna.UI.Tests.TestSupport.Assets.RepoRoot, "docs", "getting-started.md"));
            var block = Regex.Match(docs, @"A policy for a Blazor Web App on Sedna\.UI[^\n]*\n\n```text\n(?<p>.*?)\n```", RegexOptions.Singleline).Groups["p"].Value;
            return string.Join("; ", block.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(d => Regex.Replace(d, @"\s+", " ")));
        }
    }

    [Fact]
    public async Task The_site_serves_the_documented_policy_with_a_nonce_of_its_own_for_each_response()
    {
        using var client = app.Client;
        var policies = new List<string>();
        foreach (var _ in new[] { 1, 2 })
        {
            using var response = await client.GetAsync("/");
            // Blazor adds its own frame-ancestors header beside it; the policy is the one that holds a nonce.
            policies.Add(response.Headers.GetValues("Content-Security-Policy").Single(h => h.Contains("nonce-", StringComparison.Ordinal)));
        }

        var nonces = policies.Select(p => Regex.Match(p, @"'nonce-([^']+)'").Groups[1].Value).ToList();
        Assert.All(nonces, n => Assert.True(n.Length >= 22));
        Assert.NotEqual(nonces[0], nonces[1]);

        // The documented block, as a site: its nonce filled in and its one difference — the photograph host.
        var expected = Documented.Replace("{nonce}", nonces[0], StringComparison.Ordinal)
            .Replace("img-src 'self' data: blob:", $"img-src 'self' data: blob: https://{CatalogueAssets.PhotoHost}", StringComparison.Ordinal);
        Assert.Equal(expected, policies[0]);
        Assert.Contains("script-src 'self' 'nonce-", policies[0], StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline'", policies[0].Replace("style-src-attr 'unsafe-inline'", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("'unsafe-eval'", policies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_endpoint_for_agents_carries_no_page_policy()
    {
        using var client = app.Client;
        using var response = await client.GetAsync("/mcp");

        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task A_page_breaks_no_part_of_the_policy(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var context = await app.Browser!.NewContextAsync();
        try
        {
            var page = await context.NewPageAsync();
            await page.AddInitScriptAsync(Listen);
            await app.GotoInteractiveAsync(page, route);
            await Js.Frames(page, 4);

            var violations = await page.EvaluateAsync<string[]>("() => window.__csp");
            Assert.True(violations.Length == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, violations.Distinct())}");
        }
        finally { await context.CloseAsync(); }
    }

    [Fact]
    public async Task A_dialog_opens_and_closes_with_the_browsers_own_commands_under_the_policy()
    {
        if (app.NoBrowser) return;
        var context = await app.Browser!.NewContextAsync();
        try
        {
            var page = await context.NewPageAsync();
            await page.AddInitScriptAsync(Listen);
            await app.GotoInteractiveAsync(page, "/modal");

            var opener = page.Locator("button[command='show-modal'][commandfor='takeover']");
            await opener.First.ClickAsync();
            Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('takeover').open"));

            // The dialog's own form closes it; the drawers' buttons use command="close", asserted below.
            await page.Locator("#takeover .modal-close").ClickAsync();
            Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('takeover').open"));

            await app.GotoInteractiveAsync(page, "/drawer");
            await page.Locator("button[command='show-modal'][commandfor='filters']").First.ClickAsync();
            Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('filters').open"));
            await page.Locator("#filters button[command='close']").First.ClickAsync();
            Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('filters').open"));
            Assert.Empty(await page.EvaluateAsync<string[]>("() => window.__csp"));
        }
        finally { await context.CloseAsync(); }
    }

    [Fact]
    public async Task A_button_that_calls_the_library_from_csharp_works_under_the_policy()
    {
        if (app.NoBrowser) return;
        var context = await app.Browser!.NewContextAsync();
        try
        {
            var page = await context.NewPageAsync();
            await page.AddInitScriptAsync(Listen);
            await app.GotoInteractiveAsync(page, "/toast");

            await page.Locator("button:has-text('Dispatch')").First.ClickAsync();

            await Assertions.Expect(page.Locator(".toast-stack .toast").First).ToContainTextAsync("on its way to EU-West");
            Assert.Empty(await page.EvaluateAsync<string[]>("() => window.__csp"));
        }
        finally { await context.CloseAsync(); }
    }

    /// <summary>
    /// With Trusted Types in report-only mode on a Blazor page, the library's own scripts report no sink: the
    /// Markdown preview goes through its named policy and nothing else the library does writes markup.
    /// </summary>
    /// <remarks>
    /// Enforcing on a Blazor Web App page is not possible: <c>blazor.web.js</c> writes the server-rendered document
    /// into the page with <c>innerHTML</c> and a string, the circuit fails on the first batch, and no policy name an
    /// app lists can fix that. Report-only mode is what such a page can use, and it is what this holds the library to.
    /// </remarks>
    [Fact]
    public async Task In_report_only_mode_the_library_reports_no_trusted_types_sink_on_a_blazor_page()
    {
        if (app.NoBrowser) return;
        var context = await app.Browser!.NewContextAsync();
        try
        {
            await context.RouteAsync("**/markdown", async route =>
            {
                var response = await route.FetchAsync();
                var headers = new Dictionary<string, string>(response.Headers)
                {
                    ["content-security-policy-report-only"] = "require-trusted-types-for 'script'; trusted-types sedna-ui-markdown",
                };
                await route.FulfillAsync(new() { Response = response, Headers = headers });
            });
            var page = await context.NewPageAsync();
            await page.AddInitScriptAsync(Listen);
            await app.GotoInteractiveAsync(page, "/markdown");
            await page.Locator("input[data-md-tab='split']").First.CheckAsync(new() { Force = true });
            await page.Locator("[data-md-input]").First.FillAsync("# Heading\n\nSome *text*.");
            await Js.Frames(page, 4);

            Assert.Contains("<h1>", await page.Locator("[data-md-preview]").First.InnerHTMLAsync(), StringComparison.Ordinal);
            var seen = await page.EvaluateAsync<string[]>("() => window.__csp");
            Assert.True(!seen.Any(v => v.Contains("_content/Sedna.UI/", StringComparison.Ordinal)), string.Join("\n", seen.Where(v => v.Contains("_content/Sedna.UI/", StringComparison.Ordinal)).Distinct()));
        }
        finally { await context.CloseAsync(); }
    }

    [Fact]
    public async Task The_theme_builders_live_style_carries_the_nonce_whichever_way_the_page_is_reached()
    {
        if (app.NoBrowser) return;
        var context = await app.Browser!.NewContextAsync();
        try
        {
            // Straight to it: prerendered with the request's nonce, carried to the circuit.
            var page = await context.NewPageAsync();
            await page.AddInitScriptAsync(Listen);
            await app.GotoInteractiveAsync(page, "/theme-builder");
            await Js.Frames(page, 4);
            Assert.True(await page.EvaluateAsync<bool>("() => document.querySelectorAll('style[nonce]').length >= 2"));
            Assert.Empty(await page.EvaluateAsync<string[]>("() => window.__csp"));

            // Through the router, inside the circuit, with no request of its own.
            await app.GotoInteractiveAsync(page, "/");
            await page.Locator("a[href='theme-builder'], a[href='/theme-builder']").First.ClickAsync();
            await page.WaitForURLAsync("**/theme-builder");
            await Js.Frames(page, 6);
            Assert.True(await page.EvaluateAsync<bool>("() => document.querySelectorAll('style[nonce]').length >= 2"));
            Assert.Empty(await page.EvaluateAsync<string[]>("() => window.__csp"));
        }
        finally { await context.CloseAsync(); }
    }
}

/// <summary>An example holds no handler attribute: the documented policy blocks it.</summary>
public class ExampleHandlers
{
    [Fact]
    public void No_example_and_no_page_writes_an_inline_event_handler()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(CatalogueAssets.AppDir, "*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".razor", StringComparison.Ordinal) || f.EndsWith(".html", StringComparison.Ordinal)
                                  || f.EndsWith(".txt", StringComparison.Ordinal))
                                 && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                                 && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
        {
            var source = Regex.Replace(File.ReadAllText(file), @"<!--.*?-->|@\*.*?\*@", " ", RegexOptions.Singleline);
            // `onclick="…"` as markup; a Razor `@onclick` is the circuit's own and is not this.
            foreach (Match m in Regex.Matches(source, @"(?<![@\w-])on[a-z]+\s*=\s*""[^""]*"""))
                offenders.Add($"{Path.GetRelativePath(CatalogueAssets.AppDir, file)}: {m.Value[..Math.Min(70, m.Value.Length)]}");
        }

        Assert.True(offenders.Count == 0,
            "An inline handler is blocked by the policy the catalogue serves. Open and close a dialog with command and commandfor, call the library from C# (an Interop example), or use data-status-action:"
            + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }
}
