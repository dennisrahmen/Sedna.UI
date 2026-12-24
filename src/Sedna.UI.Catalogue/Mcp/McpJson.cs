using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>How the answers are written: the SDK's own options, with markup left readable.</summary>
internal static class McpJson
{
    public static JsonSerializerOptions Options { get; } = new(McpJsonUtilities.DefaultOptions)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // What an answer has nothing to say about is not in it.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}

/// <summary>
/// What the server says it is at the handshake: the same name, version and icon as its
/// <see cref="ServerCard"/>.
/// </summary>
internal sealed class McpIdentity(VersionEnvelope versions) : IConfigureOptions<McpServerOptions>
{
    public void Configure(McpServerOptions options)
    {
        options.ServerInfo = new Implementation
        {
            Name = "sedna-ui",
            Title = SiteMeta.Name,
            Version = versions.LatestRelease,
            Description = ServerCard.Description,
            WebsiteUrl = SiteMeta.Canonical("/mcp-server"),
            Icons = [new Icon { Source = ServerCard.IconAddress, MimeType = "image/png", Sizes = ["256x256"] }],
        };
    }
}
