using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// Whole artefacts, addressable by URI.
/// </summary>
/// <remarks>
/// <para>
/// The stylesheet is the case resources exist for: a large, verbatim file where
/// ranking and filtering are meaningless. As a <i>tool</i> it would let a model
/// decide to pull 200 KB into its own context; as a <i>resource</i> the user
/// attaches it deliberately, which is the right party to decide.
/// </para>
/// <para>
/// MCP clients vary widely in resource support and several ignore them entirely, so
/// what an app needs is in a tool as well: <c>get_tokens</c> and
/// <c>get_integration_guide</c> repeat it <b>on purpose</b>. The documents about the
/// library itself, such as architecture, are complete only here.
/// </para>
/// </remarks>
[McpServerResourceType]
internal sealed class CatalogueResources(CatalogueIndex index, VersionEnvelope versions)
{
    [McpServerResource(UriTemplate = "sednaui://stylesheet", Name = "stylesheet",
        MimeType = "text/css")]
    [Description("The whole shipped stylesheet, exactly as the package delivers it.")]
    public string Stylesheet() => index.RawStylesheet;

    [McpServerResource(UriTemplate = "sednaui://tokens", Name = "tokens",
        MimeType = "application/json")]
    [Description("The design-token export: an ordered array of blocks, media condition included.")]
    public string Tokens() => index.Tokens.RootElement.GetRawText();

    [McpServerResource(UriTemplate = "sednaui://version", Name = "version",
        MimeType = "application/json")]
    [Description("What this catalogue was built from, and the latest released version.")]
    public string Version() =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            source = "main",
            commit = versions.Commit,
            builtUtc = versions.BuiltUtc,
            latestRelease = versions.LatestRelease,
        }, McpJson.Options);

    [McpServerResource(UriTemplate = "sednaui://docs/{name}", Name = "docs",
        MimeType = "text/markdown")]
    [Description("Any documentation file in the repository's docs/, by name without .md — getting-started, " +
        "architecture, javascript, CLAUDE.consuming-app, graph, editor, surfaces, BRANDING, accessibility and the rest. " +
        "A wrong name is answered with the list.")]
    public string Doc(string name)
    {
        var file = name.EndsWith(".md", StringComparison.Ordinal) ? name : name + ".md";

        // Named rather than left to Docs.Read, whose InvalidOperationException
        // reaches the caller as a bare "An error occurred". A wrong name here is a
        // caller's typo, not a broken deployment.
        if (!Docs.Names.Contains(file, StringComparer.Ordinal))
            throw new McpProtocolException(
                $"There is no doc \"{name}\". Available: "
                + string.Join(", ", Docs.Names.Select(n => n[..^3])) + ".",
                McpErrorCode.InvalidParams);

        return Docs.Read(file);
    }
}
