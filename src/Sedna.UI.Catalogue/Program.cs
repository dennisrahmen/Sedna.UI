using System.IO.Compression;
using System.Threading.RateLimiting;
using Sedna.UI;
using Sedna.UI.Catalogue.Components;
using Sedna.UI.Catalogue.Guide;
using Sedna.UI.Catalogue.Health;
using Sedna.UI.Catalogue.Http;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Mcp.Markup;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Theming;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// The pages are server-rendered HTML of 100KB and more, and nothing in front of the app
// compresses them. Only text the app renders: MapStaticAssets serves the static assets
// precompressed, and the search index is compressed once. The MCP endpoint's answers are not
// compressed: its transport marks each one `Content-Encoding: identity`, which this leaves alone.
// Over HTTPS as well, since that is the only way the site is reached.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    // HTML, and the text an agent reads: llms-full.txt is every page.
    options.MimeTypes = ["text/html", "text/plain", AgentText.MarkdownType];
});
// The default level is the fastest one, which leaves a page more than a third larger.
builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);

// The site takes no posted form, so no page has a token or sets its cookie: the privacy notice says that
// opening a page stores nothing. A form added later needs the token again, and its cookie is then never
// sent over plain HTTP.
builder.Services.AddScoped<AntiforgeryStateProvider, NoAntiforgeryToken>();
builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.Always);

// Forest, Cobalt and Graphite exist so the Theme builder's live switcher has more
// than one palette to move between — proof the architecture generates a theme from
// one anchor colour rather than hand-tuning a second stylesheet. Cobalt moves the
// brand, Graphite moves the BASE, and Forest moves both — the base being the half
// that used to be impossible to generate and is why every app looked faintly blue.
// SednaBrandStyle
// in App.razor's <head> is what actually emits their [data-theme="…"] blocks; every
// other page keeps rendering Sedna's own palette, since nothing outside that
// page's switch ever sets the attribute.
builder.Services.AddSednaUi(o =>
{
    o.Themes = [SednaTheme.Sedna, SednaTheme.Forest, SednaTheme.Cobalt, SednaTheme.Graphite];
    o.Default = "sedna";
});

// Built once from the embedded examples, the embedded pages and the stylesheet the
// app serves — so the MCP server and the site cannot describe different bytes.
builder.Services.AddSingleton<CatalogueIndex>();
builder.Services.AddSingleton<ApiReference>();
builder.Services.AddSingleton<SearchWords>();
// What the catalogue can be asked for, taken apart once: the MCP server's search and the header's
// box share it.
builder.Services.AddSingleton(services => new CatalogueRanker(
    SearchEntries.All(services.GetRequiredService<CatalogueIndex>(), services.GetRequiredService<DesignGuide>(),
        services.GetRequiredService<SearchWords>()),
    services.GetRequiredService<SearchWords>()));
builder.Services.AddSingleton<MarkupRules>();
builder.Services.AddSingleton<VersionEnvelope>();
// The latest release's own class history, read at runtime so the site is right
// between a tag and the next deploy. ReleasedHistory:Url empty turns it off.
builder.Services.AddSingleton<ReleasedHistory>();
builder.Services.AddHostedService<ReleasedHistoryFetcher>();

// The topbar search's index, derived from the same two sources, and the file the browser
// fetches it as.
builder.Services.AddSingleton<CatalogueSearch>();
builder.Services.AddSingleton<SearchIndexFile>();
builder.Services.AddSingleton<PageContents>();

// What each release changed, for the What changed page.
builder.Services.AddSingleton<ReleaseChanges>();

// Who runs this copy of the site, for the legal notice and the privacy notice: from the
// deployment's settings, never from the public source.
builder.Services.AddSingleton(services => SiteOperator.From(services.GetRequiredService<IConfiguration>()));

// Each page as Markdown and the llms.txt pair, converted from the page's own HTML, which is
// fetched from this server. No redirect is followed: the address is this server's own.
builder.Services.AddHttpClient(AgentText.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<AgentText>();

// docs/design-guide/, embedded: the design guide page, each page's guide panel, the topbar
// search's goals and the MCP server's get_guide all read the one parse.
builder.Services.AddSingleton(_ => DesignGuide.Embedded);

// The theme builder's tokens, read from the token export the index already holds.
builder.Services.AddSingleton(services => ThemeTokens.From(services.GetRequiredService<CatalogueIndex>().Tokens));

// Markup is answered as markup: the default encoder would write every < and " of it as \u003C and
// \u0022, which an agent then reads and pays for. The text goes into JSON and never into HTML.
var mcpJson = McpJson.Options;
builder.Services
    .AddMcpServer(options => options.ServerInstructions = McpInstructions.Text)
    // Stateless: no per-session state, so a flood of `initialize` calls cannot grow
    // the heap. That is an abuse-control property, not only a scaling one.
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<CatalogueTools>(mcpJson)
    .WithTools<MarkupTools>(mcpJson)
    .WithTools<ReferenceTools>(mcpJson)
    // Every call's arguments are checked against the tool's own schema first, so a
    // mistake is answered in words rather than "An error occurred invoking …".
    .WithRequestFilters(filters => filters.AddCallToolFilter(ArgumentGuard.Wrap))
    .WithResources<CatalogueResources>();
builder.Services.AddSingleton<Microsoft.Extensions.Options.IConfigureOptions<ModelContextProtocol.Server.McpServerOptions>, McpIdentity>();

// The one rate-limiting policy, carried by the MCP endpoint alone.
const string McpCallerPolicy = "mcp-caller";
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // The ceiling over every caller together: one partition, whoever calls. It is the global
    // limiter because an endpoint carries one policy only — a second RequireRateLimiting
    // replaces the first — while the global limiter and the endpoint's policy both apply. An
    // endpoint without the MCP policy gets no limiter, so pages, assets and Blazor's own
    // requests are never counted.
    // One caller holds a share of the places, so calls it keeps open leave room for the others.
    // Its own limit comes first in the chain: what waits there holds no place.
    static bool IsMcp(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == McpCallerPolicy;
    RateLimitPartition<string> Running(string partition, string setting, int permits) =>
        RateLimitPartition.GetConcurrencyLimiter(partition, _ => new ConcurrencyLimiterOptions
        {
            // Configurable only so a test can fill it.
            PermitLimit = builder.Configuration.GetValue(setting, permits),
            QueueLimit = builder.Configuration.GetValue("Mcp:QueuedCalls", 32),
        });
    options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<HttpContext, string>(context => IsMcp(context)
            ? Running(CallerKey(context), "Mcp:CallerConcurrentCalls", 16)
            : RateLimitPartition.GetNoLimiter("other")),
        PartitionedRateLimiter.Create<HttpContext, string>(context => IsMcp(context)
            ? Running("mcp", "Mcp:ConcurrentCalls", 64)
            : RateLimitPartition.GetNoLimiter("other")));

    // Fairness between callers. Behind a proxy whose address range we do not
    // control this is spoofable, so it is a fairness measure and never the control.
    // A token bucket rather than a fixed window because legitimate agent traffic is
    // bursty — six get_example calls, then nothing for a minute — and a fixed
    // window punishes exactly that.
    options.AddPolicy(McpCallerPolicy, context =>
        RateLimitPartition.GetTokenBucketLimiter(CallerKey(context),
            _ => new TokenBucketRateLimiterOptions
            {
                // Configurable only so the test suite, which calls every tool many times
                // from one address, does not run into it; production keeps 240. Sized for
                // several agent sessions on one developer machine, which share an address.
                TokenLimit = builder.Configuration.GetValue("Mcp:CallerTokenLimit", 240),
                TokensPerPeriod = builder.Configuration.GetValue("Mcp:CallerTokensPerMinute", 120),
                ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));

    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "rate_limited", retryAfterSeconds = 60 }, token);
    };
});

// Named, and applied to /mcp only. Not AddDefaultPolicy, which would also cover the
// Blazor app. The endpoint is public and unauthenticated, so there is nothing for a
// cross-origin caller to escalate to — and browser-based MCP clients need this.
builder.Services.AddCors(options =>
{
    options.AddPolicy("mcp", policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
    // What the server-card extension requires of the card: any origin may read it.
    options.AddPolicy("server-card", policy => policy.AllowAnyOrigin().WithMethods("GET")
        .WithHeaders("Content-Type", "If-None-Match").WithExposedHeaders("ETag"));
});

// The largest request is a check_markup call with a page in it. This closes the "POST a
// gigabyte at it" hole.
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 256 * 1024);

var app = builder.Build();

// HEAD answers as GET does, with the server leaving the body out. The pages and the text addresses
// are mapped for GET alone, and a link checker's HEAD would read as a page that does not exist.
// Before routing, which picks the endpoint by method.
app.Use((context, next) =>
{
    if (HttpMethods.IsHead(context.Request.Method)
        && !context.Request.Path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase))
        context.Request.Method = HttpMethods.Get;
    return next(context);
});
app.UseRouting();

// The bare domain answers with a permanent redirect to the main address, keeping path and query
// and the method (308), so a client that posts to the bare domain's /mcp still posts. The main
// address answers /mcp itself. First, before anything is rendered for an address nobody
// should be reading.
app.Use((context, next) =>
{
    SiteHeaders.Apply(context);

    if (SiteHeaders.ApexRedirect(context.Request, new Uri(CatalogueLinks.Site).Host) is { } target)
    {
        context.Response.StatusCode = StatusCodes.Status308PermanentRedirect;
        context.Response.Headers.Location = target;
        return Task.CompletedTask;
    }

    // The policy of docs/getting-started.md, with a nonce of its own for each page. Not for the MCP
    // endpoint: its answers are JSON, and a policy on them says nothing.
    if (!context.Request.Path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase))
        ContentSecurityPolicy.Apply(context);
    return next(context);
});

// The MCP endpoint keeps no session and sends nothing on its own, so POST is its only method, and
// the protocol has a client told that with 405: a 404 reads as no server at all.
app.Use((context, next) =>
{
    var method = context.Request.Method;
    if (!string.Equals(context.Request.Path.Value?.TrimEnd('/'), "/mcp", StringComparison.OrdinalIgnoreCase)
        || HttpMethods.IsPost(method) || HttpMethods.IsOptions(method)) return next(context);

    context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
    context.Response.Headers.Allow = "POST";
    return Task.CompletedTask;
});

app.UseResponseCompression();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(CataloguePages.ErrorRoute, createScopeForErrors: true);
}

// An address with no endpoint renders the catalogue's own page, in the layout, and
// keeps its 404. Without it the response is the server's empty 404 and the browser
// shows its own error page.
//
// Never under /mcp, where a JSON-RPC client must not be answered with HTML. Switched
// off per request by path: a GET there matches no endpoint, so metadata on the MCP
// endpoint never reaches it, and a UseWhen branch loses the route builder the
// re-execution needs to find the not-found page at all.
app.UseStatusCodePagesWithReExecute(CataloguePages.NotFoundRoute, createScopeForStatusCodePages: true);
app.Use((context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase)
        && context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>() is { } statusPages)
    {
        statusPages.Enabled = false;
    }

    return next(context);
});

// A page asked for as Markdown — an agent that sends Accept: text/markdown — gets the text the
// page's .md address answers with, at the page's own address. A browser never asks for it.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method)
        && AgentText.PrefersMarkdown(context.Request.Headers.Accept)
        && SiteMeta.PageAt(context.Request.Path.Value ?? "") is { } page)
    {
        context.Response.Headers.Vary = "Accept";
        await WriteMarkdown(context, page);
        return;
    }

    await next(context);
});

// No UseHttpsRedirection. Railway terminates TLS and always sends
// X-Forwarded-Proto: https, so the app sees plain HTTP — with redirection on and
// forwarded headers off, every request becomes an infinite redirect. The service
// variable ASPNETCORE_FORWARDEDHEADERS_ENABLED=true handles the headers; it also
// clears KnownProxies, which is why the rate limiter above does not rest on the
// remote address.
// Before the endpoint middleware, or an endpoint carrying CORS metadata throws at
// request time rather than at startup — the 500 reads as a broken tool, not a
// missing middleware.
app.UseCors();
app.UseRateLimiter();
app.UseAntiforgery();

// Railway's healthcheck. Must return 200 or the deploy never goes live, which is
// what makes it the right place to assert the host page's own assets are being
// served: a publish that drops one then never replaces a working deployment. The
// endpoint used to answer 200 unconditionally, and a container shipped with no
// _framework/blazor.web.js — every page 200, healthcheck green, nothing on the site
// interactive.
app.MapGet("/health", (IWebHostEnvironment environment) =>
{
    var missing = HostPageAssets.Missing(environment.WebRootFileProvider);

    return missing.Count == 0
        ? Results.Ok("healthy")
        : Results.Json(new { status = "unhealthy", missing },
            statusCode: StatusCodes.Status503ServiceUnavailable);
});

// DisableAntiforgery is belt and braces: UseAntiforgery only validates endpoints
// carrying antiforgery metadata, so /mcp should be unaffected — but if POSTs here
// ever start returning bare 400s, this is the cause.
// The policy is the per-caller limit, and it is also what puts the endpoint under the
// concurrency limit above.
app.MapMcp("/mcp")
    .RequireRateLimiting(McpCallerPolicy)
    .RequireCors("mcp")
    .DisableAntiforgery();

// For crawlers, both derived from the page registry: a new page is listed the moment
// it is registered, and the canonical host is written in one place.
app.MapGet("/sitemap.xml", () => Results.Text(SiteMeta.SitemapXml(), "application/xml"));
app.MapGet("/robots.txt", () => Results.Text(SiteMeta.RobotsTxt(), "text/plain"));

// How the OpenAI plugin directory checks that whoever submits the MCP server runs this domain: the
// token it hands out, and nothing else in the answer. A deployment that sets none has no such address.
app.MapGet("/.well-known/openai-apps-challenge", (IConfiguration configuration) =>
    configuration["OpenAI:AppsChallenge"]?.Trim() is { Length: > 0 } token ? Results.Text(token, "text/plain") : Results.NotFound());

// What the topbar search finds, fetched by the first search on a page.
app.MapGet(SearchIndexFile.Path, (HttpContext context, SearchIndexFile index) => index.Answer(context));

// For agents, from the same registry: the overview, every page in one file, and each page as
// Markdown. The Link header names the HTML page as canonical, so a search engine indexes that
// and not its copy.
app.MapGet("/llms.txt", () => Results.Text(AgentText.LlmsTxt(), "text/plain; charset=utf-8"));
app.MapGet("/llms-full.txt", async (HttpContext context, AgentText text) =>
    Results.Text(await text.FullAsync(context, context.RequestAborted), "text/plain; charset=utf-8"));
foreach (var page in CataloguePages.All)
{
    var target = page;
    app.MapGet(AgentText.MarkdownPath(page.Route), (HttpContext context) => WriteMarkdown(context, target));
}

// The MCP Server Card, where the server-card extension says a client looks for it: the
// Streamable HTTP endpoint's address followed by /server-card.
app.MapGet(ServerCard.Path, (HttpContext context, VersionEnvelope versions) =>
{
    var json = ServerCard.Json(versions.LatestRelease);
    var etag = ServerCard.ETag(json);
    context.Response.Headers.ETag = etag;
    context.Response.Headers.CacheControl = "public, max-age=3600";
    return ServerCard.Matches(context.Request.Headers.IfNoneMatch, etag)
        ? Results.StatusCode(StatusCodes.Status304NotModified)
        : Results.Text(json, ServerCard.MediaType, System.Text.Encoding.UTF8);
}).RequireCors("server-card");

// The static catalogue's URLs, kept alive because published links outlive a site's
// structure: nuget.org, the README and the docs all point at /catalogue/*.html.
// Driven from the registry, so a new page cannot forget its redirect.
foreach (var page in CataloguePages.All)
{
    var route = page.Route;
    // 301, not 302: these paths are being retired rather than moved again, so
    // spending them permanently is correct.
    app.MapGet($"/catalogue/{page.LegacyFile}", () => Results.Redirect(route, permanent: true));
}

app.MapFallback("/catalogue/{**rest}", () => Results.Redirect("/", permanent: true));

// Routes that existed before a page was split. The site is public and linked from the
// README, nuget.org and the docs, so an old address redirects instead of 404ing.
foreach (var (from, to) in CataloguePages.Moved)
{
    var target = to;
    app.MapGet(from, () => Results.Redirect(target, permanent: true));
}

// MapStaticAssets, not UseStaticFiles, and the difference is measured rather than
// stylistic. The publish already writes a `.br` and a `.gz` beside every compressible
// asset, a fraction of its size, and UseStaticFiles cannot serve
// one, so every visitor downloaded the raw bytes and the proxy in front re-gzipped
// them on the fly to a worse ratio. It also sets no `Cache-Control` at all, only an
// ETag, which is a freshness lifetime of zero: every full page load revalidated all
// thirteen requests before anything could render.
//
// This serves the precompressed variant the build already made and gives each asset a
// lifetime from the same manifest the SDK emits: an address with a fingerprint, which the host
// page writes through @Assets["…"], is cached for a year as immutable, because a deploy
// changes it; the same file at its plain address is kept for a minute and then revalidated by ETag. It is an endpoint
// rather than middleware, which is why it sits here and not where UseStaticFiles used to.
app.MapStaticAssets();

// The render mode writes a policy of its own for frame-ancestors, as a second header, unless told
// not to; ContentSecurityPolicy already says who may frame a page.
app.MapRazorComponents<App>().AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null);

// Built before the first request rather than by it. The search reads the index, so both are.
app.Services.GetRequiredService<SearchIndexFile>();
app.Services.GetRequiredService<PageContents>();

app.Run();

// Railway sets X-Real-IP at its edge. Failing that, the RIGHTMOST X-Forwarded-For
// entry is the one the edge appended and therefore the only one a caller cannot
// write themselves.
static string CallerKey(HttpContext context)
{
    var real = context.Request.Headers["X-Real-IP"].ToString();
    if (!string.IsNullOrEmpty(real)) return real;

    var forwarded = context.Request.Headers["X-Forwarded-For"].ToString();
    if (!string.IsNullOrEmpty(forwarded)) return forwarded.Split(',')[^1].Trim();

    return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

// One page as Markdown: 503 when its HTML could not be read, so a client retries rather than
// keeping an empty page.
static async Task WriteMarkdown(HttpContext context, CataloguePage page)
{
    var text = await context.RequestServices.GetRequiredService<AgentText>().PageAsync(context, page, context.RequestAborted);
    if (text is null)
    {
        // Plain text, not the not-found page the status-code pages would render as HTML.
        if (context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>() is { } statusPages)
            statusPages.Enabled = false;
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.RetryAfter = "5";
        await context.Response.WriteAsync("This page's Markdown could not be produced. Try again shortly.", context.RequestAborted);
        return;
    }

    context.Response.ContentType = AgentText.MarkdownType + "; charset=utf-8";
    context.Response.Headers.Link = $"<{SiteMeta.Canonical(page.Route)}>; rel=\"canonical\"";
    await context.Response.WriteAsync(text, context.RequestAborted);
}

/// <summary>
/// Named so <c>WebApplicationFactory&lt;Program&gt;</c> in the test project can
/// find the entry point. Top-level statements otherwise generate an internal
/// class the test assembly cannot name.
/// </summary>
public partial class Program;
