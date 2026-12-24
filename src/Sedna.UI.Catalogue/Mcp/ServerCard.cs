using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// The MCP Server Card at <c>/mcp/server-card</c>: what a client or a directory reads to find
/// the server before connecting — its name, what it is, and where it answers.
/// </summary>
/// <remarks>
/// <para>
/// The shape is the server-card extension's (SEP-2127, <c>io.modelcontextprotocol/server-card</c>),
/// at the address it recommends: the Streamable HTTP endpoint followed by <c>/server-card</c>.
/// A card lists no tools or resources by design; a client reads them from the server.
/// </para>
/// <para>
/// The same fields are the official MCP Registry's <c>server.json</c>, with that schema's
/// address instead; <c>build/mcp-registry.sh</c> derives one from the other at publish time, so
/// no file in the repository records a version.
/// </para>
/// </remarks>
internal static class ServerCard
{
    public const string Path = "/mcp/server-card";

    public static string IconAddress => CatalogueLinks.Site + "brand/sedna-ui-tile-256.png";

    public const string MediaType = "application/mcp-server-card+json";

    public const string Schema = "https://static.modelcontextprotocol.io/schemas/v1/server-card.schema.json";

    /// <summary>The registry name: the GitHub namespace the repository's owner signs in to publish under.</summary>
    public const string Name = "io.github.dennisrahmen/sedna-ui";

    /// <summary>At most 100 characters, which both schemas require.</summary>
    public const string Description =
        "Exact markup, classes, tokens and design guidance for Blazor apps built with Sedna.UI.";

    /// <summary>The card, for the release the site reports as its latest.</summary>
    public static string Json(string version) => JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["$schema"] = Schema,
        ["name"] = Name,
        ["title"] = SiteMeta.Name,
        ["description"] = Description,
        ["version"] = version,
        ["websiteUrl"] = SiteMeta.Canonical("/mcp-server"),
        ["repository"] = new Dictionary<string, object>
        {
            ["url"] = CatalogueLinks.Repo,
            ["source"] = "github",
        },
        ["icons"] = new[]
        {
            new Dictionary<string, object>
            {
                ["src"] = IconAddress,
                ["mimeType"] = "image/png",
                ["sizes"] = new[] { "256x256" },
            },
        },
        ["remotes"] = new[]
        {
            new Dictionary<string, object>
            {
                ["type"] = "streamable-http",
                ["url"] = CatalogueLinks.Mcp,
            },
        },
    }, new JsonSerializerOptions { WriteIndented = true });

    /// <summary>
    /// Whether an <c>If-None-Match</c> header names <paramref name="etag"/>: a list, a weak
    /// tag — a proxy that recompresses weakens it — and <c>*</c> all count.
    /// </summary>
    public static bool Matches(StringValues ifNoneMatch, string etag) =>
        EntityTagHeaderValue.TryParseList(ifNoneMatch, out var tags)
        && tags.Any(t => t.Equals(EntityTagHeaderValue.Any) || t.Compare(new EntityTagHeaderValue(etag), useStrongComparison: false));

    /// <summary>A strong validator for the card's bytes.</summary>
    public static string ETag(string json) =>
        "\"" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16] + "\"";
}
