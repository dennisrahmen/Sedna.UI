using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The legal notice, the privacy notice and the terms of use name whoever runs the deployment, from its settings. A copy
/// that names nobody has none of them, so it cannot claim the original operator.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class LegalPagesTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task With_an_operator_every_page_names_them_and_the_footer_leads_there()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var site = Operated(factory);
        using var client = site.CreateClient();

        foreach (var route in SiteOperator.Routes)
        {
            var html = await client.GetStringAsync(new Uri(route, UriKind.Relative));
            foreach (var detail in new[] { "Example Operator", "Example Street 1", "12345 Example", "mailto:contact@example.com" })
                Assert.Contains(detail, html, StringComparison.Ordinal);
            Assert.Contains("<meta name=\"robots\" content=\"noindex\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("rel=\"canonical\"", html, StringComparison.Ordinal);
            foreach (var link in SiteOperator.Routes) Assert.Contains($"href=\"{link}\"", html, StringComparison.Ordinal);
        }
    }

    private static WebApplicationFactory<Program> Operated(WebApplicationFactory<Program> factory) => factory.WithWebHostBuilder(b => b
        .UseSetting("ReleasedHistory:Url", "")
        .UseSetting("Operator:Name", "Example Operator")
        .UseSetting("Operator:Street", "Example Street 1")
        .UseSetting("Operator:City", "12345 Example")
        .UseSetting("Operator:Email", "contact@example.com"));

    /// <summary>
    /// Opened over HTTPS, as every visitor opens it: the antiforgery cookie, for one, is never set over HTTP,
    /// so a test over HTTP sees none whatever the site does.
    /// </summary>
    [Fact]
    public async Task The_privacy_notice_says_in_both_languages_which_cookies_the_site_sets()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var site = Operated(factory);
        using var client = site.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        var cookies = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var route in CataloguePages.All.Select(p => p.Route).Concat(SiteOperator.Routes).Append("/no-such-page"))
        {
            using var response = await client.GetAsync(new Uri(route, UriKind.Relative));
            if (response.Headers.TryGetValues("Set-Cookie", out var set)) cookies.UnionWith(set.Select(c => c.Split('=')[0]));
        }

        var notice = await client.GetStringAsync(new Uri(SiteOperator.PrivacyRoute, UriKind.Relative));
        var texts = new (string Heading, string NoCookies)[]
        {
            ("Cookies and storage in the browser</h2>", "it sets no cookies"),
            ("Cookies und Speicher im Browser</h2>", "die Seite setzt keine Cookies"),
        };
        foreach (var (heading, none) in texts)
        {
            var from = notice.IndexOf(heading, StringComparison.Ordinal);
            Assert.True(from > 0, $"The privacy notice has no section {heading}");
            var text = notice[from..notice.IndexOf("<h2", from, StringComparison.Ordinal)].ReplaceLineEndings(" ");
            if (cookies.Count == 0) Assert.Contains(none, text, StringComparison.Ordinal);
            else foreach (var cookie in cookies) Assert.Contains(cookie, text, StringComparison.Ordinal);
        }

        // The library's script writes a cookie for the language or the time zone only where the host page asks for it.
        var host = await client.GetStringAsync(new Uri("/", UriKind.Relative));
        Assert.DoesNotContain("data-lang-cookie", host, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tz-cookie", host, StringComparison.Ordinal);
        Assert.DoesNotContain("langCookie", await client.GetStringAsync(new Uri("/catalogue.js", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_terms_say_the_same_sections_in_both_languages()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(CatalogueAssets.PagesDir, "Terms.razor"));
        var languages = source.Split("<article ").Skip(1).ToList();
        Assert.Equal(2, languages.Count);
        Assert.Equal(Parts(languages[0]), Parts(languages[1]));

        static (int Headings, int Paragraphs, int Links) Parts(string text) =>
            (text.Split("<h2>").Length, text.Split("<p>").Length, text.Split("<CatLink ").Length);
    }

    [Fact]
    public async Task The_domain_check_answers_exactly_the_token_and_only_where_one_is_set()
    {
        var address = new Uri("/.well-known/openai-apps-challenge", UriKind.Relative);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Client.GetAsync(address)).StatusCode);

        await using var factory = new WebApplicationFactory<Program>();
        await using var site = factory.WithWebHostBuilder(b => b
            .UseSetting("ReleasedHistory:Url", "")
            .UseSetting("OpenAI:AppsChallenge", "example-token-1"));
        using var client = site.CreateClient();
        using var response = await client.GetAsync(address);

        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("example-token-1", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_form_posted_to_a_page_is_refused()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var site = Operated(factory);
        using var client = site.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        using var form = new FormUrlEncodedContent([new("name", "value")]);
        using var response = await client.PostAsync(new Uri("/form", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_privacy_notice_names_the_same_recipients_in_both_languages()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(CatalogueAssets.PagesDir, "Privacy.razor"));
        var languages = source.Split("<article ").Skip(1)
            .Select(text => System.Text.RegularExpressions.Regex.Matches(text, @"<li>\s*<strong>([^<]+)</strong>").Select(m => m.Groups[1].Value).ToList())
            .ToList();
        Assert.Equal(2, languages.Count);
        Assert.NotEmpty(languages[0]);
        Assert.Equal(languages[0], languages[1]);
    }

    [Fact]
    public async Task Without_an_operator_no_page_exists_and_nothing_links_to_them()
    {
        foreach (var route in SiteOperator.Routes)
            Assert.Equal(HttpStatusCode.NotFound, (await app.Client.GetAsync(new Uri(route, UriKind.Relative))).StatusCode);

        var home = await app.Html("/");
        foreach (var route in SiteOperator.Routes) Assert.DoesNotContain($"href=\"{route}\"", home, StringComparison.Ordinal);
    }

    [Fact]
    public void The_pages_are_in_no_navigation_group_and_no_sitemap()
    {
        foreach (var route in SiteOperator.Routes)
        {
            Assert.DoesNotContain(CataloguePages.All, p => p.Route == route);
            Assert.DoesNotContain(route, SiteMeta.SitemapXml(), StringComparison.Ordinal);
        }
    }
}
