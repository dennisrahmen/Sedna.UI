using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The search's index is a file of its own: compressed, cached at an address that names its content,
/// and in no page, so a reader who does not search does not load it.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class SearchIndexFileTests(CatalogueAppFixture app)
{
    private string Address => app.Services.GetRequiredService<SearchIndexFile>().Address;

    private async Task<HttpResponseMessage> Get(string address, string? encoding = null, EntityTagHeaderValue? known = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.Relative));
        if (encoding is not null) request.Headers.TryAddWithoutValidation("Accept-Encoding", encoding);
        if (known is not null) request.Headers.IfNoneMatch.Add(known);
        return await app.Client.SendAsync(request);
    }

    [Theory]
    [InlineData("gzip, br", "br")]
    [InlineData("gzip", "gzip")]
    [InlineData("br;q=0, gzip", "gzip")]
    [InlineData(null, null)]
    public async Task It_answers_in_an_encoding_the_browser_takes(string? accept, string? expected)
    {
        using var response = await Get(Address, accept);
        Assert.Equal(expected, response.Content.Headers.ContentEncoding.SingleOrDefault());
        Assert.Contains("Accept-Encoding", response.Headers.Vary);

        await using var raw = await response.Content.ReadAsStreamAsync();
        await using var body = expected switch
        {
            "br" => new BrotliStream(raw, CompressionMode.Decompress),
            "gzip" => new GZipStream(raw, CompressionMode.Decompress),
            _ => raw,
        };
        using var index = await JsonDocument.ParseAsync(body);
        Assert.Equal(app.Services.GetRequiredService<CatalogueSearch>().Items.Count, index.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task Its_own_address_is_cached_for_a_year_and_any_other_is_asked_again()
    {
        using var current = await Get(Address);
        Assert.Equal("public, max-age=31536000, immutable", current.Headers.CacheControl!.ToString().Replace("immutable, ", "", StringComparison.Ordinal));

        using var older = await Get(SearchIndexFile.Path + "?v=older");
        Assert.True(older.Headers.CacheControl!.MustRevalidate);

        using var again = await Get(SearchIndexFile.Path, known: older.Headers.ETag);
        Assert.Equal(HttpStatusCode.NotModified, again.StatusCode);
    }

    [Fact]
    public async Task A_page_names_the_address_and_carries_none_of_the_index()
    {
        var html = await app.Html("/button");
        Assert.Contains($"data-cat-index=\"{Address}\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("\"tag\":\"goal\"", html, StringComparison.Ordinal);
    }
}
