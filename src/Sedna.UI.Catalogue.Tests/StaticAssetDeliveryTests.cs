using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The shipped assets are delivered by <c>MapStaticAssets</c>, which serves the
/// precompressed variants the publish already produced and gives each asset a
/// freshness lifetime.
/// </summary>
/// <remarks>
/// <para>
/// <c>UseStaticFiles</c> can do neither: an asset goes out raw, for the proxy in front to
/// compress on the fly to more bytes than the <c>.br</c> beside it in the same directory
/// has. It sets no <c>Cache-Control</c>, only an ETag, which leaves the lifetime to a
/// browser's own heuristic.
/// </para>
/// <para>
/// <b>This is a source guard, and it has to be.</b> The compressed variants are written
/// at <i>publish</i> time, not at build time, so the app a <c>WebApplicationFactory</c>
/// starts has no <c>.br</c> to serve however it is configured — an HTTP assertion here
/// would fail on a correct build and pass on nothing. What can be pinned is the
/// decision, and the decision is one word: reverting it breaks no test, serves every
/// byte correctly, and simply makes the site heavier.
/// </para>
/// <para>
/// The host page names every asset through <c>@Assets["…"]</c>, so the address a browser is
/// given carries a fingerprint of the file's bytes, and a published site serves it for a year as
/// <c>immutable</c>: a deploy changes the address, and nothing cached is out of date. The address
/// without a fingerprint is the same file, kept for a minute and then revalidated by ETag and answered
/// with a bodyless 304 — because a deploy changes the bytes behind it, which
/// is also why <see cref="HostPageTests"/> compares those bytes with the repository's file.
/// <c>SiteHeadersTests</c> holds the host page to fingerprinted addresses.
/// </para>
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class StaticAssetDeliveryTests(CatalogueAppFixture app)
{
    private static string Program =>
        File.ReadAllText(Path.Combine(CatalogueAssets.AppDir, "Program.cs"));

    [Fact]
    public void The_app_maps_static_assets() =>
        Assert.Contains("app.MapStaticAssets()", Program, StringComparison.Ordinal);

    [Fact]
    public void The_app_does_not_fall_back_to_UseStaticFiles() =>
        Assert.DoesNotContain("UseStaticFiles()", Program, StringComparison.Ordinal);

    /// <summary>
    /// A caller that asks for no encoding gets the file itself. This is what keeps
    /// <see cref="HostPageTests"/>' byte-for-byte comparison meaningful — it would
    /// otherwise be comparing the repo's stylesheet against a brotli stream.
    /// </summary>
    [Fact]
    public async Task An_asset_is_served_uncompressed_when_the_caller_asks_for_nothing()
    {
        using var response = await app.Client.GetAsync("_content/Sedna.UI/css/Sedna.UI.css");
        response.EnsureSuccessStatusCode();

        Assert.Empty(response.Content.Headers.ContentEncoding);
    }
}
