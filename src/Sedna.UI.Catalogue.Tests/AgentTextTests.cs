using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// What an agent reads: every page as Markdown, at its <c>.md</c> address and to a request that
/// asks for it; <c>/llms.txt</c> and <c>/llms-full.txt</c>; and the MCP server card.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class AgentTextTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task Every_page_is_served_as_Markdown_with_every_code_block_it_shows()
    {
        var problems = new List<string>();
        foreach (var page in CataloguePages.All)
        {
            var response = await app.Client.GetAsync(new Uri(AgentText.MarkdownPath(page.Route), UriKind.Relative));
            var md = await response.Content.ReadAsStringAsync();
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != AgentText.MarkdownType)
            {
                problems.Add($"{page.Route}: {(int)response.StatusCode} {response.Content.Headers.ContentType}");
                continue;
            }

            // CatCode's blocks, which always carry data-lang, and not a <pre> inside a demo.
            var html = await app.Client.GetStringAsync(new Uri(page.Route, UriKind.Relative));
            var blocks = Regex.Count(html, """<pre [^>]*data-lang=""");
            var fences = Fences(md);

            if (!md.StartsWith("# ", StringComparison.Ordinal))
                problems.Add($"{page.Route}: does not open with the page's heading");
            if (!md.Contains($"Source: {SiteMeta.Canonical(page.Route)}", StringComparison.Ordinal))
                problems.Add($"{page.Route}: does not name its page");
            if (fences != blocks)
                problems.Add($"{page.Route}: shows {blocks} code blocks and its Markdown fences {fences}");
            if (md.Contains("<!--Blazor", StringComparison.Ordinal) || md.Contains("ex-demo", StringComparison.Ordinal))
                problems.Add($"{page.Route}: carries markup that is not the page's text");
            if (response.Headers.TryGetValues("Link", out var link) && !link.Single().Contains($"<{SiteMeta.Canonical(page.Route)}>; rel=\"canonical\"", StringComparison.Ordinal))
                problems.Add($"{page.Route}: names another canonical");
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public async Task Every_page_names_its_Markdown_in_its_head()
    {
        var html = await app.Client.GetStringAsync(new Uri("/nav", UriKind.Relative));

        Assert.Contains($"""<link rel="alternate" type="text/markdown" href="{AgentText.MarkdownUrl("/nav")}" />""", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("text/markdown", true)]
    [InlineData("text/markdown, text/html;q=0.9", true)]
    [InlineData("text/html, text/markdown;q=0.5", false)]
    [InlineData("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8", false)]
    [InlineData("*/*", false)]
    [InlineData("text/markdown;q=0", false)]
    [InlineData("", false)]
    public void Markdown_is_only_for_a_client_that_ranks_it_first(string accept, bool expected) =>
        Assert.Equal(expected, AgentText.PrefersMarkdown(accept));

    [Fact]
    public async Task A_page_asked_for_as_Markdown_answers_with_it_and_a_browser_still_gets_HTML()
    {
        using var markdown = new HttpRequestMessage(HttpMethod.Get, "/nav");
        markdown.Headers.Accept.ParseAdd(AgentText.MarkdownType);
        var asMarkdown = await app.Client.SendAsync(markdown);

        Assert.Equal(AgentText.MarkdownType, asMarkdown.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Accept", asMarkdown.Headers.Vary);
        Assert.StartsWith("# Sidebar and nav", await asMarkdown.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var browser = new HttpRequestMessage(HttpMethod.Get, "/nav");
        browser.Headers.Accept.ParseAdd("text/html,application/xhtml+xml,*/*;q=0.8");
        var asHtml = await app.Client.SendAsync(browser);

        Assert.Equal("text/html", asHtml.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Llms_txt_links_every_page_s_Markdown_under_its_group()
    {
        var response = await app.Client.GetAsync(new Uri("/llms.txt", UriKind.Relative));
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith($"# {SiteMeta.Name}\n\n> ", text, StringComparison.Ordinal);
        Assert.Contains(CatalogueLinks.Mcp, text, StringComparison.Ordinal);
        foreach (var group in CataloguePages.All.GroupBy(p => p.Group))
            Assert.Contains($"\n## {group.Key}\n", text, StringComparison.Ordinal);
        foreach (var page in CataloguePages.All)
            Assert.Contains($"- [{page.Label}]({AgentText.MarkdownUrl(page.Route)}): {page.Blurb}\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Llms_full_txt_holds_every_page()
    {
        var text = await app.Client.GetStringAsync(new Uri("/llms-full.txt", UriKind.Relative));

        var missing = CataloguePages.All
            .Where(p => !text.Contains($"Source: {SiteMeta.Canonical(p.Route)}\n", StringComparison.Ordinal))
            .Select(p => p.Route)
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public async Task The_server_card_describes_the_server_for_the_registry_and_any_origin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ServerCard.Path);
        request.Headers.Add("Origin", "https://example.org");
        var response = await app.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ServerCard.MediaType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains("public", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);

        using var card = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = card.RootElement;
        Assert.Equal(ServerCard.Schema, root.GetProperty("$schema").GetString());
        // The registry's and the card's own rules.
        Assert.Matches("^[a-zA-Z0-9.-]+/[a-zA-Z0-9._-]+$", root.GetProperty("name").GetString());
        Assert.InRange(root.GetProperty("description").GetString()!.Length, 1, 100);
        Assert.Matches(@"^\d+\.\d+\.\d+", root.GetProperty("version").GetString());
        var remote = Assert.Single(root.GetProperty("remotes").EnumerateArray());
        Assert.Equal("streamable-http", remote.GetProperty("type").GetString());
        Assert.Equal(CatalogueLinks.Mcp, remote.GetProperty("url").GetString());

        // Revalidated, not fetched again.
        using var again = new HttpRequestMessage(HttpMethod.Get, ServerCard.Path);
        again.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(response.Headers.ETag!.ToString()));
        Assert.Equal(HttpStatusCode.NotModified, (await app.Client.SendAsync(again)).StatusCode);
    }

    /// <summary>The fenced blocks at the top level: a fence inside one is its content.</summary>
    private static int Fences(string md)
    {
        var count = 0;
        string? open = null;
        foreach (var line in md.Split('\n'))
        {
            var ticks = Regex.Match(line, "^`{3,}").Value;
            if (ticks.Length == 0)
                continue;
            if (open is null)
            {
                open = ticks;
                count++;
            }
            else if (ticks.Length >= open.Length && line.TrimEnd() == ticks)
            {
                open = null;
            }
        }
        return count;
    }
}
