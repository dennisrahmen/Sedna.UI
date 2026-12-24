using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// The search's index as a file the browser asks for when a reader first uses the search:
/// written and compressed once, and cached for a year at an address that names its content.
/// </summary>
/// <remarks>
/// The same list for everyone, so nothing about it belongs in a circuit. The search box carries
/// <see cref="Address"/>, and <c>catalogue.js</c> fetches it and hands it to <c>sednaUi.search</c>.
/// </remarks>
internal sealed class SearchIndexFile
{
    public const string Path = "/search-index.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record Entry(string Title, string? Href, string? Code, string? Meta, string? Tag, string? Keywords, string? Icon, string? Group);

    private readonly byte[] _plain;
    private readonly byte[] _brotli;
    private readonly byte[] _gzip;
    private readonly string _version;

    public SearchIndexFile(CatalogueSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);
        var pages = CataloguePages.All.ToDictionary(p => p.Route, StringComparer.Ordinal);
        _plain = JsonSerializer.SerializeToUtf8Bytes(search.Items.Select(item =>
        {
            // A page's icon and group, for the palette, which lists the pages before anything is typed.
            var page = item.Tag is null ? pages.GetValueOrDefault(item.Href ?? "") : null;
            return new Entry(item.Title, item.Href, item.Code, item.Meta, item.Tag, item.Keywords, page?.Icon, page?.Group);
        }), Options);
        _version = Convert.ToHexStringLower(SHA256.HashData(_plain))[..12];
        _brotli = Compressed(s => new BrotliStream(s, CompressionLevel.SmallestSize));
        _gzip = Compressed(s => new GZipStream(s, CompressionLevel.SmallestSize));
    }

    /// <summary>The address with the content's hash, so a new index is a new address.</summary>
    public string Address => $"{Path}?v={_version}";

    public IResult Answer(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var headers = context.Response.Headers;
        headers.Vary = "Accept-Encoding";
        // The address of another version still answers, with the index there is now: revalidated.
        headers.CacheControl = context.Request.Query["v"] == _version
            ? "public, max-age=31536000, immutable"
            : "no-cache";

        var (body, encoding) = Accepted(context.Request.Headers.AcceptEncoding.ToString());
        if (encoding is not null) headers.ContentEncoding = encoding;
        return Results.Bytes(body, "application/json; charset=utf-8",
            entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{_version}-{encoding ?? "plain"}\""));
    }

    private (byte[] Body, string? Encoding) Accepted(string accept)
    {
        bool Takes(string name) => accept.Split(',').Select(part => part.Split(';'))
            .Any(part => part[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase)
                         && !part.Skip(1).Any(p => p.Trim() is "q=0" or "q=0.0"));
        return Takes("br") ? (_brotli, "br") : Takes("gzip") ? (_gzip, "gzip") : (_plain, null);
    }

    private byte[] Compressed(Func<Stream, Stream> open)
    {
        using var output = new MemoryStream();
        using (var stream = open(output)) stream.Write(_plain);
        return output.ToArray();
    }
}
