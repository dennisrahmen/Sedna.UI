using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// Brand files wired into things that fail quietly if renamed: the package icon, the README hero, and the catalogue's own copies.
/// </summary>
public class BrandAssetTests
{
    [Fact]
    public void The_brand_assets_the_package_and_readme_depend_on_exist()
    {
        // The icon is packed as the NuGet package icon, and the social preview is
        // the README hero — which doubles as the nuget.org readme, loaded from a
        // raw.githubusercontent URL. Deleting or renaming either leaves a broken
        // image on the package listing, which nothing else would catch.
        string[] required =
        [
            // The tile, not the bare mark: it carries its own Deep Space field, and a
            // transparent mark is invisible on the wrong background. nuget.org, GitHub
            // and an IDE's package pane are not all the same shade.
            Path.Combine("assets", "brand", "sedna-ui-tile-128.png"),
            Path.Combine("assets", "brand", "sedna-ui-social-preview.png"),
            Path.Combine("assets", "brand", "sedna-ui-icon.svg")
        ];

        var missing = required
            .Where(rel => !File.Exists(Path.Combine(Assets.RepoRoot, rel)))
            .ToList();

        Assert.True(missing.Count == 0, "Missing brand assets: " + string.Join(", ", missing));
    }

    [Fact]
    public void The_catalogues_brand_copies_match_their_source_in_assets_brand()
    {
        // assets/brand/ is the documented home of the brand, but the catalogue app
        // serves its own favicon and nav logo from its own wwwroot. That makes them
        // copies, and a copy drifts silently: update the icon in its documented home
        // and the site keeps serving the old one.
        //
        // These are no longer static web assets travelling inside the package — the
        // catalogue does not ship — but the drift hazard is identical.
        (string Source, string Copy)[] pairs =
        [
            (Path.Combine("assets", "brand", "favicon.ico"),
             Path.Combine("src", "Sedna.UI.Catalogue", "wwwroot", "favicon.ico")),
            // The tile again, for the same reason: the catalogue sidebar is navy in
            // dark theme and white in light, and one fixed-colour mark cannot read on
            // both. The tile brings its own field.
            (Path.Combine("assets", "brand", "sedna-ui-tile-64.png"),
             Path.Combine("src", "Sedna.UI.Catalogue", "wwwroot", "logo.png")),
        ];

        var offenders = new List<string>();
        foreach (var (source, copy) in pairs)
        {
            var sourcePath = Path.Combine(Assets.RepoRoot, source);
            var copyPath = Path.Combine(Assets.RepoRoot, copy);

            if (!File.Exists(sourcePath)) { offenders.Add($"{source} is missing"); continue; }
            if (!File.Exists(copyPath)) { offenders.Add($"{copy} is missing"); continue; }

            if (!File.ReadAllBytes(sourcePath).SequenceEqual(File.ReadAllBytes(copyPath)))
                offenders.Add($"{copy} differs from {source}");
        }

        Assert.True(offenders.Count == 0,
            "Re-copy the brand asset so the catalogue serves the current one: " +
            string.Join("; ", offenders));
    }

    [Fact]
    public void The_catalogues_branding_page_images_match_their_source_in_assets_brand()
    {
        // The Branding page's own copies, under wwwroot/brand/ rather than hand-listed
        // pairs like the two above — there are more of them, and a name-for-name match
        // against assets/brand/ is the whole check, so walking the directory cannot miss
        // one the way a literal list eventually would.
        var copyDir = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "wwwroot", "brand");
        var offenders = new List<string>();

        foreach (var copyPath in Directory.EnumerateFiles(copyDir))
        {
            var name = Path.GetFileName(copyPath);
            var sourcePath = Path.Combine(Assets.RepoRoot, "assets", "brand", name);

            if (!File.Exists(sourcePath)) { offenders.Add($"assets/brand/{name} is missing"); continue; }

            if (!File.ReadAllBytes(sourcePath).SequenceEqual(File.ReadAllBytes(copyPath)))
                offenders.Add($"wwwroot/brand/{name} differs from assets/brand/{name}");
        }

        Assert.True(offenders.Count == 0,
            "Re-copy the brand asset so the Branding page shows the current one: " +
            string.Join("; ", offenders));
    }
}
