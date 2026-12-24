using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The What changed page lists what lies between two versions, from the history and the rename maps,
/// and its address holds the two.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class ReleaseChangesTests(CatalogueAppFixture app)
{
    private ReleaseChanges Changes => app.Services.GetRequiredService<ReleaseChanges>();

    [Fact]
    public void A_range_leaves_out_its_first_version_and_has_its_last()
    {
        var versions = Changes.Between("0.33.0", "0.35.0").Select(c => c.Version);
        Assert.Equal(["0.35.0", "0.34.0"], versions);
    }

    [Fact]
    public void Main_adds_what_no_release_has()
    {
        var range = Changes.Between(Changes.Latest, ReleaseChanges.Main);
        Assert.Null(Assert.Single(range).Version);
    }

    [Fact]
    public void A_renamed_class_names_its_new_one_and_is_not_listed_as_removed_too()
    {
        var release = Assert.Single(Changes.Between("0.33.0", "0.34.0"));
        var renamed = Assert.Single(release.Renamed, n => n.Old == "inbox-bell");
        Assert.Equal(["count-host"], renamed.New);
        Assert.DoesNotContain(release.Removed, n => n.Old == "inbox-bell");
        Assert.Contains(release.Added, n => n is { Kind: ReleaseChanges.Classes, Name: "count-host" });
    }

    [Fact]
    public void A_map_of_every_kind_is_read_as_well_as_one_of_classes()
    {
        using var map = JsonDocument.Parse("""
            { "release": "9.9.9", "changes": [
              { "kind": "class", "old": "old-card", "new": ["card"] },
              { "kind": "token", "old": "--old-shadow", "new": ["--shadow-float"] },
              { "kind": "csharp", "old": "Old.Member", "new": [], "removed": "Nothing takes its place." } ] }
            """);
        var (release, names) = ReleaseChanges.ReadMap(map.RootElement)!.Value;

        Assert.Equal("9.9.9", release);
        Assert.Equal([ReleaseChanges.Classes, ReleaseChanges.Tokens, "csharp"], names.Select(n => n.Kind));
        Assert.Equal("Nothing takes its place.", names[2].Note);
        Assert.Empty(names[2].New);
    }

    [Fact]
    public async Task The_address_holds_the_range_and_the_page_gives_its_rename_command()
    {
        var html = WebUtility.HtmlDecode(await app.Html("/changes?from=0.33.0&to=0.34.0"));
        Assert.Contains("rename-classes.py --from 0.33.0 --to 0.34.0 --dry-run", html, StringComparison.Ordinal);
        Assert.Contains($"{CatalogueLinks.Releases}/tag/v0.34.0", html, StringComparison.Ordinal);
        Assert.DoesNotContain("/tag/v0.33.0", html, StringComparison.Ordinal);
    }

    /// <summary>An app can be on a release that changed no name, and an address can hold anything.</summary>
    [Theory]
    [InlineData("0.30.0", "<option value=\"0.30.0\" selected")]
    [InlineData("\"><script>", "<option value=\"")]
    public async Task Any_version_can_be_the_first(string from, string expected)
    {
        var html = await app.Html("/changes?from=" + Uri.EscapeDataString(from));
        Assert.Contains(expected, html, StringComparison.Ordinal);
        Assert.DoesNotContain("\"><script>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_site_leads_to_it_from_the_version_and_from_the_upgrade_tools()
    {
        Assert.Contains("href=\"/changes\"", await app.Html("/button"), StringComparison.Ordinal);
        Assert.Contains("href=\"/changes\"", await app.Html("/tooling"), StringComparison.Ordinal);
    }
}
