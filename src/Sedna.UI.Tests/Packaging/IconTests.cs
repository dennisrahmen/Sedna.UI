using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// The vendored icon font: its licence, the one font file it may reference, and the version the notice claims.
/// </summary>
public class IconTests
{
    [Fact]
    public void The_bundled_icon_font_ships_its_licence_and_copyright()
    {
        // Section 5 of the Remix Icon License: when redistributing the complete
        // library, retain the copyright notices and include a copy of the licence.
        // Both are conditions of being allowed to ship the font at all.
        var dir = Path.Combine(Assets.ProjectDir, "wwwroot", "lib", "remixicon");

        var licence = File.ReadAllText(Path.Combine(dir, "LICENSE"));
        Assert.Contains("Remix Icon License", licence, StringComparison.Ordinal);
        Assert.Contains("Remix Design", licence, StringComparison.Ordinal);

        // The upstream header must survive vendoring.
        var css = File.ReadAllText(Path.Combine(dir, "remixicon.css"));
        Assert.Contains("Copyright RemixIcon.com", css, StringComparison.Ordinal);
        Assert.Contains("remixicon.com", css, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_bundled_icon_font_references_only_the_woff2_that_ships()
    {
        // vendor-remixicon.sh trims the src list to woff2. If a full upstream CSS
        // is dropped in by hand, the browser requests .eot/.woff/.ttf/.svg files
        // that were never packed — four 404s per page load.
        var css = File.ReadAllText(Path.Combine(
            Assets.ProjectDir, "wwwroot", "lib", "remixicon", "remixicon.css"));

        var urls = Regex.Matches(css, @"url\(([^)]*)\)")
            .Select(m => m.Groups[1].Value.Trim('"', '\''))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(["remixicon.woff2"], urls);
    }

    [Fact]
    public void Every_glyph_has_an_empty_alternative_text_so_no_icon_enters_an_accessible_name()
    {
        // A glyph is a private-use character. Without the alternative text a browser puts it
        // in the name of whatever holds the icon, and a screen reader reads a box or a symbol.
        // vendor-remixicon.sh writes it on every rule; a stylesheet dropped in by hand fails here.
        var css = File.ReadAllText(Path.Combine(
            Assets.ProjectDir, "wwwroot", "lib", "remixicon", "remixicon.css"));
        var body = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);

        var glyphs = Regex.Matches(body, @"content:\s*""\\[0-9a-fA-F]+""[^;]*;").Select(m => m.Value).ToList();

        Assert.True(glyphs.Count > 1000, "Found too few glyph rules to be the icon font.");
        var bare = glyphs.Where(g => !Regex.IsMatch(g, @"/\s*""""\s*;$")).Take(5).ToList();
        Assert.True(bare.Count == 0, "A glyph has no alternative text: " + string.Join(" ", bare));
        Assert.Equal(glyphs.Count, Regex.Matches(body, @"content:").Count);
    }

    [Fact]
    public void The_icon_font_is_declared_with_font_display_block()
    {
        // swap draws the first frame in a text face, where an icon is a box.
        var css = File.ReadAllText(Path.Combine(
            Assets.ProjectDir, "wwwroot", "lib", "remixicon", "remixicon.css"));

        Assert.Matches(@"@font-face\s*\{[^}]*font-display:\s*block;", css);
    }

    [Fact]
    public void The_third_party_notice_states_the_version_that_is_actually_vendored()
    {
        // Guards the drift that attribution documents always suffer: the font gets
        // updated and the notice keeps claiming the old version.
        var notices = File.ReadAllText(Path.Combine(Assets.RepoRoot, "THIRD-PARTY-NOTICES.md"));
        Assert.Contains("Remix Icon", notices, StringComparison.Ordinal);

        var css = File.ReadAllText(Path.Combine(
            Assets.ProjectDir, "wwwroot", "lib", "remixicon", "remixicon.css"));

        var vendored = Regex.Match(css, @"Remix Icon v(?<v>\d+\.\d+\.\d+)").Groups["v"].Value;
        Assert.False(string.IsNullOrEmpty(vendored), "Could not read the version from the vendored CSS header.");

        Assert.True(notices.Contains(vendored, StringComparison.Ordinal),
            $"THIRD-PARTY-NOTICES.md does not mention the vendored version {vendored}. " +
            "Update it, and the version in the docs, after running build/vendor-remixicon.sh.");
    }
}
