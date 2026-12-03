using System.Net;

namespace Sedna.UI.Catalogue.Http;

/// <summary>
/// The response headers every answer carries, and the redirect from the bare domain to the
/// main address.
/// </summary>
/// <remarks>
/// <para>
/// Railway terminates TLS in front of the app, so whether a request was HTTPS is read from the
/// forwarded scheme (<c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>); the headers here that depend on
/// it, <c>Strict-Transport-Security</c> and nothing else, are written only when it was.
/// </para>
/// <para>
/// <c>Strict-Transport-Security</c> starts with a short lifetime and no <c>includeSubDomains</c>:
/// a browser holds the value for as long as it says, so a lifetime too long for a mistake is not
/// one to begin with. Raise <see cref="HstsMaxAge"/> in steps once nothing has needed undoing.
/// </para>
/// </remarks>
internal static class SiteHeaders
{
    /// <summary>How long a browser keeps to HTTPS after it has seen the header.</summary>
    public static readonly TimeSpan HstsMaxAge = TimeSpan.FromHours(1);

    /// <summary>
    /// Features the catalogue never uses, switched off for the page and every frame in it.
    /// The clipboard and fullscreen stay as they are: examples copy and enlarge.
    /// </summary>
    public const string PermissionsPolicy = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";

    /// <summary>
    /// How long a browser may use an asset at its plain address without asking: a minute. The same files at a
    /// fingerprinted address are cached for a year, because a deploy changes that address; at the plain one a
    /// deploy changes the bytes, so the lifetime is short and the ETag settles the rest.
    /// </summary>
    public static readonly TimeSpan PlainAssetMaxAge = TimeSpan.FromMinutes(1);

    /// <summary>Writes the headers that apply to every response, before its body is started.</summary>
    public static void Apply(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var http = (HttpContext)state;
            var headers = http.Response.Headers;

            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = PermissionsPolicy;
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            // A static asset answered "check every time" gets a short lifetime in front of that check.
            if (headers.ETag.Count > 0
                && string.Equals(headers.CacheControl.ToString(), "no-cache", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(http.Response.ContentType?.Split(';')[0], "text/html", StringComparison.OrdinalIgnoreCase))
                headers.CacheControl = $"public, max-age={(long)PlainAssetMaxAge.TotalSeconds}, must-revalidate";

            if (http.Request.IsHttps && !IsLoopback(http.Request.Host.Host))
                headers.StrictTransportSecurity = $"max-age={(long)HstsMaxAge.TotalSeconds}";

            return Task.CompletedTask;
        }, context);
    }

    /// <summary>
    /// Where the bare domain's request goes, or null when the request is not for it. The path and
    /// the query are kept, and the method too, which is why the status is a 308: the endpoint at
    /// <c>/mcp</c> takes a POST, and a client that follows a 301 turns it into a GET.
    /// </summary>
    public static string? ApexRedirect(HttpRequest request, string canonicalHost)
    {
        var host = request.Host.Host;
        var apex = canonicalHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? canonicalHost[4..] : null;

        if (apex is null || !string.Equals(host, apex, StringComparison.OrdinalIgnoreCase)) return null;

        return $"https://{canonicalHost}{request.PathBase}{request.Path}{request.QueryString}";
    }

    private static bool IsLoopback(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
}
