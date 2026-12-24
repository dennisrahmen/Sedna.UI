using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The legal notice and the privacy notice name whoever runs the deployment, from its settings. A copy
/// that names nobody has neither page, so it cannot claim the original operator.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class LegalPagesTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task With_an_operator_both_pages_name_them_and_the_footer_leads_there()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var site = factory.WithWebHostBuilder(b => b
            .UseSetting("ReleasedHistory:Url", "")
            .UseSetting("Operator:Name", "Example Operator")
            .UseSetting("Operator:Street", "Example Street 1")
            .UseSetting("Operator:City", "12345 Example")
            .UseSetting("Operator:Email", "contact@example.com"));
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
    public async Task Without_an_operator_neither_page_exists_and_nothing_links_to_them()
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
