using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// A request the server cannot answer gets the site's own error page: the status stays 500, the page
/// has the site's navigation, says nothing about the cause, and leads back to the address that failed.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
public class ServerErrorTests
{
    [Fact]
    public async Task A_page_that_throws_answers_with_the_error_page_and_keeps_the_500()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var site = factory.WithWebHostBuilder(b => b
            .UseEnvironment("Production")
            .UseStaticWebAssets()
            .UseSetting("ReleasedHistory:Url", "")
            .ConfigureTestServices(services =>
                services.AddSingleton<AgentText>(_ => throw new InvalidOperationException("only for the log"))));
        using var client = site.CreateClient();

        using var response = await client.GetAsync(new Uri("/button.md", UriKind.Relative));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("This page could not be shown", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/button.md\"", html, StringComparison.Ordinal);
        Assert.Contains("class=\"cat-drawer\"", html, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"robots\" content=\"noindex\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("only for the log", html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_error_page_is_in_no_navigation_group_and_no_sitemap()
    {
        Assert.DoesNotContain(CataloguePages.All, p => p.Route == CataloguePages.ErrorRoute);
        Assert.DoesNotContain(CataloguePages.ErrorRoute + "<", SiteMeta.SitemapXml(), StringComparison.Ordinal);
    }
}
