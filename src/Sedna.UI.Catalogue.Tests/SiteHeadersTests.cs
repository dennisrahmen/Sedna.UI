using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Sedna.UI.Catalogue.Http;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// What every response carries, where the bare domain goes, and how a page is delivered.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class SiteHeadersTests(CatalogueAppFixture app)
{
    private HttpClient NoRedirects() => new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = app.BaseAddress,
    };

    private static HttpRequestMessage Get(string path, string? host = null, string? acceptEncoding = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (host is not null) request.Headers.Host = host;
        if (acceptEncoding is not null) request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(acceptEncoding));
        return request;
    }

    [Fact]
    public async Task Every_response_says_what_it_is_and_what_it_may_do()
    {
        using var client = NoRedirects();

        foreach (var path in new[] { "/", "/health", "/robots.txt", "/no-such-page" })
        {
            using var response = await client.SendAsync(Get(path));

            Assert.Equal("nosniff", Single(response, "X-Content-Type-Options"));
            Assert.Equal("strict-origin-when-cross-origin", Single(response, "Referrer-Policy"));
            Assert.Equal(SiteHeaders.PermissionsPolicy, Single(response, "Permissions-Policy"));
            Assert.Equal("same-origin", Single(response, "Cross-Origin-Opener-Policy"));
        }
    }

    [Fact]
    public void Strict_transport_security_is_written_for_https_only_and_starts_short()
    {
        string? Hsts(string scheme, string host)
        {
            var context = new DefaultHttpContext();
            context.Request.Scheme = scheme;
            context.Request.Host = new HostString(host);
            return RunOnStarting(context).StrictTransportSecurity.ToString() is { Length: > 0 } value ? value : null;
        }

        Assert.Equal("max-age=86400", Hsts("https", "www.sedna-ui.com"));
        Assert.Null(Hsts("http", "www.sedna-ui.com"));
        Assert.Null(Hsts("https", "localhost"));
        Assert.Null(Hsts("https", "127.0.0.1"));
        Assert.True(SiteHeaders.HstsMaxAge <= TimeSpan.FromDays(1),
            "Raise the lifetime in steps, after a short one has been live without a problem.");
    }

    [Fact]
    public async Task The_bare_domain_redirects_to_the_main_address_keeping_path_query_and_method()
    {
        using var client = NoRedirects();

        using var page = await client.SendAsync(Get("/button?x=1&y=2", host: "sedna-ui.com"));
        Assert.Equal(HttpStatusCode.PermanentRedirect, page.StatusCode);
        Assert.Equal("https://www.sedna-ui.com/button?x=1&y=2", page.Headers.Location!.ToString());
        // The redirect carries the same headers every answer does.
        Assert.Equal("nosniff", Single(page, "X-Content-Type-Options"));
        Assert.Equal(SiteHeaders.PermissionsPolicy, Single(page, "Permissions-Policy"));

        // A POST to /mcp must stay a POST, which a 301 or 302 does not promise.
        using var post = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = new StringContent("{}") };
        post.Headers.Host = "sedna-ui.com";
        using var posted = await client.SendAsync(post);
        Assert.Equal(HttpStatusCode.PermanentRedirect, posted.StatusCode);
        Assert.Equal("https://www.sedna-ui.com/mcp", posted.Headers.Location!.ToString());
    }

    [Fact]
    public async Task The_main_address_answers_mcp_itself_and_never_redirects()
    {
        using var client = NoRedirects();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}""",
                System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Host = "www.sedna-ui.com";
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);

        using var page = await client.SendAsync(Get("/", host: "www.sedna-ui.com"));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
    }

    [Fact]
    public async Task A_page_is_compressed_for_a_caller_that_accepts_it()
    {
        using var client = NoRedirects();

        using var plain = await client.SendAsync(Get("/"));
        Assert.Empty(plain.Content.Headers.ContentEncoding);

        using var brotli = await client.SendAsync(Get("/", acceptEncoding: "br"));
        Assert.Contains("br", brotli.Content.Headers.ContentEncoding);
        Assert.Contains("Accept-Encoding", brotli.Headers.Vary);
    }

    [Fact]
    public void The_antiforgery_cookie_is_sent_over_https_only()
    {
        var options = app.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value;

        Assert.Equal(CookieSecurePolicy.Always, options.Cookie.SecurePolicy);
    }

    [Fact]
    public async Task An_asset_at_its_plain_address_has_a_short_lifetime_and_an_etag()
    {
        using var client = NoRedirects();
        using var response = await client.SendAsync(Get("_content/Sedna.UI/js/Sedna.UI.graph.js"));

        Assert.True(response.IsSuccessStatusCode);
        Assert.NotNull(response.Headers.ETag);
        Assert.Equal(SiteHeaders.PlainAssetMaxAge, response.Headers.CacheControl?.MaxAge);
        Assert.True(response.Headers.CacheControl?.MustRevalidate);

        // A page is never stored.
        using var page = await client.SendAsync(Get("/"));
        Assert.True(page.Headers.CacheControl?.NoStore == true);
    }

    [Fact]
    public async Task The_host_page_loads_every_asset_by_its_fingerprinted_address()
    {
        using var client = NoRedirects();
        var html = await client.GetStringAsync("/");

        // The scripts and stylesheets: what a cached copy of would be served stale after a deploy.
        var local = Regex.Matches(html, @"<(?:script[^>]*\ssrc|link[^>]*rel=""stylesheet""[^>]*\shref)=""(?<path>[^""]+)""")
            .Select(m => m.Groups["path"].Value)
            .Where(p => !p.StartsWith("http", StringComparison.OrdinalIgnoreCase) && p != "/")
            .Distinct().ToList();

        Assert.NotEmpty(local);
        foreach (var path in local)
        {
            // name.<fingerprint>.ext
            Assert.Matches(@"\.[a-z0-9]{10}\.[a-z0-9]+$", path);
            using var response = await client.SendAsync(Get(path));
            Assert.True(response.IsSuccessStatusCode, $"{path} answered {(int)response.StatusCode}.");
        }
    }

    private static string Single(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? values.Single() : $"(no {name})";

    private static IHeaderDictionary RunOnStarting(HttpContext context)
    {
        var feature = new StartingFeature();
        context.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpResponseFeature>(feature);
        SiteHeaders.Apply(context);
        feature.Start().GetAwaiter().GetResult();
        return context.Response.Headers;
    }

    private sealed class StartingFeature : Microsoft.AspNetCore.Http.Features.IHttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _starting = [];

        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = Stream.Null;
        public bool HasStarted => false;
        public void OnStarting(Func<object, Task> callback, object state) => _starting.Add((callback, state));
        public void OnCompleted(Func<object, Task> callback, object state) { }

        public async Task Start()
        {
            foreach (var (callback, state) in _starting) await callback(state);
        }
    }
}
