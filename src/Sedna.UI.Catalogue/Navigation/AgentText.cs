using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Net.Http.Headers;

namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// The site as text for an agent: <c>/llms.txt</c>, <c>/llms-full.txt</c>, and each page as
/// Markdown at <c>/&lt;route&gt;.md</c> or to a request that asks for <c>text/markdown</c>.
/// </summary>
/// <remarks>
/// <para>
/// A page's Markdown is its own prerendered HTML, converted by <see cref="HtmlMarkdown"/> — so
/// the prose, the guide panel and every code block come with it, and nothing is written twice.
/// The HTML is fetched from this server over the connection's own local address, the one the
/// request came in on, so it is the exact page a browser gets.
/// </para>
/// <para>
/// Kept for an hour: a page changes with a deploy, and <c>/llms-full.txt</c> is every page.
/// </para>
/// </remarks>
internal sealed class AgentText(IHttpClientFactory clients, ILogger<AgentText> log)
{
    public const string HttpClientName = "self";

    public const string MarkdownType = "text/markdown";

    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, (DateTimeOffset At, string Text)> _cache = new(StringComparer.Ordinal);

    // The work running now, by key. A second request for the same text waits for the first one's.
    private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> _running = new(StringComparer.Ordinal);

    /// <summary>The address of a page's Markdown: <c>/index.md</c> for the landing page.</summary>
    public static string MarkdownPath(string route) => route == "/" ? "/index.md" : route + ".md";

    /// <summary>
    /// True when <paramref name="accept"/> names <c>text/markdown</c> and ranks it no lower
    /// than <c>text/html</c>. A browser never sends it, so a browser always gets the page.
    /// </summary>
    public static bool PrefersMarkdown(string? accept)
    {
        if (string.IsNullOrEmpty(accept) || !MediaTypeHeaderValue.TryParseList([accept], out var types))
            return false;

        double? Quality(string type) => types
            .Where(t => t.MediaType.Equals(type, StringComparison.OrdinalIgnoreCase))
            .Select(t => (double?)(t.Quality ?? 1.0))
            .Max();

        var markdown = Quality(MarkdownType);
        return markdown > 0 && markdown >= (Quality("text/html") ?? 0);
    }

    /// <summary>The overview: what the library is, how an agent reaches it, and every page.</summary>
    public static string LlmsTxt()
    {
        var text = new StringBuilder();
        text.Append("# ").Append(SiteMeta.Name).Append("\n\n");
        text.Append("> ").Append(SiteMeta.Tagline).Append(' ').Append(SiteMeta.HomeDescription).Append("\n\n");
        text.Append(
            $"""
            Sedna.UI is a NuGet package for Blazor (.NET 10): a stylesheet of semantic CSS classes, a design-token
            contract, an icon set and a small script. An app writes plain HTML with the classes; there are no
            component wrappers for tables, forms or the page frame. The library itself draws only a few surfaces
            (a toast, a hover hint, a graph, a chart, a rich-text editor), and the app writes the markup around them.

            Every page below is also available as Markdown: the link given here, or the page's address with
            `Accept: {MarkdownType}`. Every page in one file, very large, for an index or a download and not for a
            context window: {CatalogueLinks.Site}llms-full.txt

            An agent writing Sedna.UI markup should use the MCP server rather than copy from memory. It is public,
            unauthenticated and read-only, over Streamable HTTP at {CatalogueLinks.Mcp}. It searches by what the
            user should be able to do, returns the exact markup of every example, and checks markup against
            the stylesheet and the examples.

            """);

        foreach (var group in CataloguePages.All.GroupBy(p => p.Group))
        {
            text.Append("\n## ").Append(group.Key).Append("\n\n");
            foreach (var page in group)
                text.Append($"- [{page.Label}]({MarkdownUrl(page.Route)}): {page.Blurb}\n");
        }

        text.Append(
            $"""

            ## Optional

            - [Rules for an app's CLAUDE.md]({CatalogueLinks.Repo}/blob/main/docs/CLAUDE.consuming-app.md): what an agent follows in an app that uses the library
            - [Agent skill]({CatalogueLinks.Repo}/tree/main/skills): the same, as a skill to install
            - [Source repository]({CatalogueLinks.Repo}): the library, the catalogue and the MCP server, Apache-2.0
            - [NuGet package]({CatalogueLinks.NuGet}): install with `dotnet add package Sedna.UI`
            - [Releases]({CatalogueLinks.Releases}): release notes, which list every class each release adds and removes

            """);
        return text.ToString();
    }

    /// <summary>The absolute address of a page's Markdown.</summary>
    public static string MarkdownUrl(string route) => CatalogueLinks.Site + MarkdownPath(route).TrimStart('/');

    /// <summary>One page as Markdown, or null when its HTML could not be fetched.</summary>
    public Task<string?> PageAsync(HttpContext context, CataloguePage page, CancellationToken cancel) =>
        PageAsync(Self(context), page, cancel);

    private Task<string?> PageAsync(Uri self, CataloguePage page, CancellationToken cancel) =>
        OnceAsync(page.Route, () => RenderAsync(self, page), cancel);

    private async Task<string?> RenderAsync(Uri self, CataloguePage page)
    {
        var html = await FetchAsync(self, page.Route);
        if (html is null || HtmlMarkdown.FromPage(html, CatalogueLinks.Site) is not { } body)
            return null;

        var text = body + $"\n---\n\nSource: {SiteMeta.Canonical(page.Route)}\n";
        Keep(page.Route, text);
        return text;
    }

    /// <summary>Every page as Markdown, in the order of the registry, under the overview's header.</summary>
    public async Task<string> FullAsync(HttpContext context, CancellationToken cancel)
    {
        var self = Self(context);
        return (await OnceAsync(FullKey, () => RenderFullAsync(self), cancel))!;
    }

    private async Task<string?> RenderFullAsync(Uri self)
    {
        var pages = new string?[CataloguePages.All.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, pages.Length),
            new ParallelOptions { MaxDegreeOfParallelism = 4 },
            async (i, token) => pages[i] = await PageAsync(self, CataloguePages.All[i], token));

        var text = new StringBuilder();
        text.Append("# ").Append(SiteMeta.Name).Append("\n\n");
        text.Append("> ").Append(SiteMeta.Tagline).Append(" Every page of the catalogue at ")
            .Append(CatalogueLinks.Site).Append(", as Markdown. The MCP server at ")
            .Append(CatalogueLinks.Mcp).Append(" answers the same content by search.\n");
        foreach (var page in pages.Where(p => p is not null))
            text.Append("\n\n").Append(page);
        var missing = CataloguePages.All.Where((_, i) => pages[i] is null).Select(p => MarkdownUrl(p.Route)).ToList();
        if (missing.Count > 0)
            text.Append("\n\n> Not in this file, because the page could not be read just now: ").AppendJoin(", ", missing).Append(".\n");

        var full = text.ToString();
        // A page that failed is not kept, so the next request tries it again.
        if (pages.All(p => p is not null))
            Keep(FullKey, full);
        return full;
    }

    private const string FullKey = "/llms-full.txt";

    /// <summary>
    /// The text kept for <paramref name="key"/>, or the one run of <paramref name="produce"/> every
    /// request that arrives meanwhile shares. The run belongs to none of them: a caller that goes
    /// away stops waiting and the others still get their answer.
    /// </summary>
    private async Task<string?> OnceAsync(string key, Func<Task<string?>> produce, CancellationToken cancel)
    {
        if (Cached(key) is { } cached)
            return cached;

        var run = _running.GetOrAdd(key, _ => new Lazy<Task<string?>>(async () =>
        {
            // Asked again inside the run: the one before may have finished since the look above.
            try { return Cached(key) ?? await produce(); }
            finally { _running.TryRemove(key, out var _); }
        }));
        return await run.Value.WaitAsync(cancel);
    }

    private void Keep(string key, string text) => _cache[key] = (DateTimeOffset.UtcNow, text);

    private string? Cached(string key) =>
        _cache.TryGetValue(key, out var entry) && DateTimeOffset.UtcNow - entry.At < Lifetime ? entry.Text : null;

    /// <summary>This server's own address, as the connection the request came in on names it.</summary>
    private static Uri Self(HttpContext context)
    {
        var address = context.Connection.LocalIpAddress ?? IPAddress.Loopback;
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (address.Equals(IPAddress.Any))
            address = IPAddress.Loopback;
        if (address.Equals(IPAddress.IPv6Any))
            address = IPAddress.IPv6Loopback;

        // The scheme of the connection itself, not of the request: behind a proxy that terminates
        // TLS the request says https and the socket it came in on is plain HTTP.
        var tls = context.Features.Get<Microsoft.AspNetCore.Http.Features.ITlsConnectionFeature>() is not null;
        return new UriBuilder(tls ? Uri.UriSchemeHttps : Uri.UriSchemeHttp, address.ToString(), context.Connection.LocalPort).Uri;
    }

    // Bounded by the client's own timeout, not by a caller's token: the run is shared.
    private async Task<string?> FetchAsync(Uri self, string route)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(self, route));
        request.Headers.Accept.ParseAdd("text/html");

        try
        {
            using var response = await clients.CreateClient(HttpClientName).SendAsync(request);
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadAsStringAsync();
            log.LogWarning("The page {Route} answered {Status} to its own Markdown request.", route, (int)response.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            log.LogWarning(e, "The page {Route} could not be fetched for its Markdown.", route);
        }
        return null;
    }
}
