using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// What a search engine and a link preview read: every registered page is described,
/// canonical and previewed in its prerendered HTML, listed in the sitemap, and open to
/// crawlers — and an address that is no page is marked noindex.
/// </summary>
/// <remarks>
/// Against the served HTML, because a crawler and a preview fetcher read exactly that
/// and never wait for the circuit.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class SiteMetaTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task Every_page_carries_its_description_canonical_and_preview()
    {
        var problems = new List<string>();
        foreach (var route in RoutedPages.All)
        {
            try
            {
                var page = Assert.Single(CataloguePages.All, p => p.Route == route);
                var html = await app.Client.GetStringAsync(new Uri(route, UriKind.Relative));
                var canonical = SiteMeta.Canonical(route);

                Assert.Equal([canonical], Links(html, "canonical"));
                Assert.Equal([SiteMeta.Description(page)], Metas(html, "name", "description"));
                Assert.Equal([canonical], Metas(html, "property", "og:url"));
                Assert.Equal([SiteMeta.Image], Metas(html, "property", "og:image"));
                Assert.Equal(["summary_large_image"], Metas(html, "name", "twitter:card"));
                Assert.Empty(Metas(html, "name", "robots"));

                // One block, and valid JSON: a parse error drops the page's rich result silently.
                var ld = Assert.Single(JsonLd.Matches(html)).Groups["json"].Value;
                using var doc = JsonDocument.Parse(ld);
                Assert.Equal("https://schema.org", doc.RootElement.GetProperty("@context").GetString());
            }
            catch (Exception e) when (e is Xunit.Sdk.XunitException or JsonException or HttpRequestException)
            {
                problems.Add($"{route}: {e.Message}");
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n\n", problems));
    }

    [Fact]
    public void Every_description_fits_a_search_result()
    {
        // Past about 160 characters a result truncates it mid-sentence.
        var tooLong = CataloguePages.All
            .Select(p => (p.Route, Length: SiteMeta.Description(p).Length))
            .Where(p => p.Length > 160)
            .ToList();

        Assert.True(tooLong.Count == 0,
            "Shorten the blurb, which is the page's search description: " +
            string.Join(", ", tooLong.Select(p => $"{p.Route} ({p.Length})")));
    }

    [Fact]
    public async Task An_address_that_is_no_page_is_not_indexed()
    {
        var response = await app.Client.GetAsync(new Uri("/no-such-page", UriKind.Relative));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(["noindex"], Metas(html, "name", "robots"));
        Assert.Empty(Links(html, "canonical"));
    }

    [Fact]
    public async Task The_sitemap_lists_every_page_once_at_its_canonical_address()
    {
        var response = await app.Client.GetAsync(new Uri("/sitemap.xml", UriKind.Relative));
        Assert.Equal("application/xml", response.Content.Headers.ContentType?.MediaType);

        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var locs = XDocument.Parse(await response.Content.ReadAsStringAsync())
            .Descendants(ns + "loc").Select(l => l.Value).ToList();

        Assert.Equal(CataloguePages.All.Select(p => SiteMeta.Canonical(p.Route)), locs);
        Assert.Equal(locs.Count, locs.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Robots_names_the_sitemap_and_hides_only_program_endpoints()
    {
        var robots = await app.Client.GetStringAsync(new Uri("/robots.txt", UriKind.Relative));

        Assert.Contains($"Sitemap: {CatalogueLinks.Site}sitemap.xml", robots, StringComparison.Ordinal);

        // A Disallow is a prefix. Anchoring /mcp is what keeps /mcp-server indexable, and
        // no registered page may start with any other rule.
        var rules = robots.Split('\n')
            .Where(l => l.StartsWith("Disallow:", StringComparison.Ordinal))
            .Select(l => l["Disallow:".Length..].Trim())
            .ToList();
        Assert.NotEmpty(rules);

        var hidden = CataloguePages.All.Where(p => rules.Any(r => r.EndsWith('$')
            ? p.Route == r.TrimEnd('$')
            : p.Route.StartsWith(r, StringComparison.Ordinal))).Select(p => p.Route).ToList();
        Assert.Empty(hidden);
    }

    [Fact]
    public async Task Robots_allows_every_crawler_and_names_each_AI_crawler_under_the_same_rules()
    {
        var robots = await app.Client.GetStringAsync(new Uri("/robots.txt", UriKind.Relative));

        // A group is its User-agent lines and the rules under them; a crawler reads only the
        // most specific group that names it, so every group must say the same thing.
        var groups = robots.Split("\n\n")
            .Select(g => g.Split('\n').Where(l => l.Length > 0 && !l.StartsWith('#')).ToList())
            .Where(g => g.Any(l => l.StartsWith("User-agent:", StringComparison.Ordinal)))
            .Select(g => (
                Agents: g.Where(l => l.StartsWith("User-agent:", StringComparison.Ordinal)).Select(l => l["User-agent:".Length..].Trim()).ToList(),
                Rules: string.Join("\n", g.Where(l => !l.StartsWith("User-agent:", StringComparison.Ordinal)))))
            .ToList();

        Assert.Contains(groups, g => g.Agents.SequenceEqual(["*"]));
        Assert.Single(groups.Select(g => g.Rules).Distinct());
        Assert.Contains("Allow: /", groups[0].Rules, StringComparison.Ordinal);
        Assert.Equal(SiteMeta.AiCrawlers.Order(), groups.SelectMany(g => g.Agents).Where(a => a != "*").Order());
    }

    [Fact]
    public void A_page_carries_its_date_in_the_sitemap_and_structured_data_only_when_it_is_known()
    {
        var dates = new Dictionary<string, string> { ["/nav"] = "2026-12-02" };
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = XDocument.Parse(SiteMeta.SitemapXml(dates)).Descendants(ns + "url")
            .ToDictionary(u => u.Element(ns + "loc")!.Value, u => u.Element(ns + "lastmod")?.Value);

        Assert.Equal("2026-12-02", urls[SiteMeta.Canonical("/nav")]);
        Assert.Null(urls[SiteMeta.Canonical("/table")]);

        string? Modified(string route)
        {
            using var doc = JsonDocument.Parse(SiteMeta.StructuredData(CataloguePages.All.Single(p => p.Route == route), dates));
            var article = doc.RootElement.GetProperty("@graph")[0];
            return article.TryGetProperty("dateModified", out var d) ? d.GetString() : null;
        }

        Assert.Equal("2026-12-02", Modified("/nav"));
        Assert.Null(Modified("/table"));
    }

    [Theory]
    [InlineData(SiteMeta.ImagePath)]
    [InlineData("brand/sedna-ui-tile-256.png")]
    [InlineData("brand/sedna-ui-tile-512.png")]
    [InlineData("site.webmanifest")]
    public async Task The_preview_image_icons_and_manifest_are_served(string path)
    {
        var response = await app.Client.GetAsync(new Uri("/" + path, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static List<string> Metas(string html, string attribute, string name) =>
        MetaTag.Matches(html)
            .Where(m => m.Groups["attr"].Value == attribute && m.Groups["name"].Value == name)
            .Select(m => WebUtility.HtmlDecode(m.Groups["content"].Value))
            .ToList();

    private static List<string> Links(string html, string rel) =>
        LinkTag.Matches(html)
            .Where(m => m.Groups["rel"].Value == rel)
            .Select(m => WebUtility.HtmlDecode(m.Groups["href"].Value))
            .ToList();

    private static readonly Regex MetaTag = new(""""<meta (?<attr>name|property)="(?<name>[^"]+)" content="(?<content>[^"]*)"""");

    private static readonly Regex LinkTag = new(""""<link rel="(?<rel>[^"]+)" href="(?<href>[^"]*)"""");

    private static readonly Regex JsonLd = new("""<script type="application/ld\+json">(?<json>.*?)</script>""", RegexOptions.Singleline);
}
