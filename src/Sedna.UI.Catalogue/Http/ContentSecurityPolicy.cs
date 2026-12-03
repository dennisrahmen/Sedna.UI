using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Http;

/// <summary>
/// The Content Security Policy the catalogue serves: the one <c>docs/getting-started.md</c>
/// documents for an app built with Sedna.UI, read out of that file, with a fresh nonce per response.
/// </summary>
/// <remarks>
/// <para>
/// Read from the documentation rather than retyped, so the policy an app copies is the policy the
/// site runs — and every page, example and script of the site is then held to it by
/// <c>ContentSecurityPolicyTests</c>, which fails on any <c>securitypolicyviolation</c>.
/// </para>
/// <para>
/// One difference, and it is the site's own: a photograph is the one thing the catalogue loads from
/// another host (<see cref="CatalogueLinks.PhotoHost"/>), so <c>img-src</c> names that host too.
/// </para>
/// </remarks>
internal static class ContentSecurityPolicy
{
    /// <summary>Where the response's nonce is kept for the host page, which gives it to the one inline element.</summary>
    public const string NonceKey = "sedna-csp-nonce";

    private static readonly Regex Block = new(
        @"A policy for a Blazor Web App on Sedna\.UI[^\r\n]*\r?\n\r?\n```text\r?\n(?<policy>.*?)\r?\n```",
        RegexOptions.Singleline | RegexOptions.Compiled);

    /// <summary>The documented policy, with <c>{nonce}</c> still in it.</summary>
    public static string Template { get; } = Read();

    /// <summary>The policy for a response whose nonce is <paramref name="nonce"/>.</summary>
    public static string For(string nonce) => Template.Replace("{nonce}", nonce, StringComparison.Ordinal);

    /// <summary>A nonce a browser accepts: sixteen random bytes, base64.</summary>
    public static string NewNonce() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

    /// <summary>The nonce of this response, or null where none was made — a request to <c>/mcp</c>.</summary>
    public static string? NonceOf(HttpContext? context) => context?.Items[NonceKey] as string;

    /// <summary>Makes the nonce and writes the header, before the response begins.</summary>
    public static void Apply(HttpContext context)
    {
        var nonce = NewNonce();
        context.Items[NonceKey] = nonce;
        context.Response.OnStarting(static state =>
        {
            var http = (HttpContext)state;
            http.Response.Headers.Append("Content-Security-Policy", For((string)http.Items[NonceKey]!));
            return Task.CompletedTask;
        }, context);
    }

    private static string Read() => Parse(Docs.Read("getting-started.md"));

    /// <summary>The policy the documentation text holds, with <c>{nonce}</c> still in it.</summary>
    internal static string Parse(string documentation)
    {
        var match = Block.Match(documentation);
        if (!match.Success)
            throw new InvalidOperationException(
                "docs/getting-started.md has no \"A policy for a Blazor Web App on Sedna.UI\" block to serve.");

        var directives = match.Groups["policy"].Value
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Regex.Replace(d, @"\s+", " "))
            // The site's own photographs, from the one host it may load them from.
            .Select(d => d.StartsWith("img-src ", StringComparison.Ordinal) ? $"{d} https://{CatalogueLinks.PhotoHost}" : d);

        return string.Join("; ", directives);
    }
}
