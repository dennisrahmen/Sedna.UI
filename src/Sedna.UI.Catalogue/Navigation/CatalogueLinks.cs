namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// The outbound links the catalogue points at, in one place so a moved repository
/// or a renamed package is a one-line change.
/// </summary>
internal static class CatalogueLinks
{
    public const string Site = "https://www.sedna-ui.com/";
    public const string Mcp = "https://www.sedna-ui.com/mcp";
    public const string Repo = "https://github.com/dennisrahmen/Sedna.UI";
    public const string BrandingDoc = Repo + "/blob/main/docs/BRANDING.md";
    public const string Issues = Repo + "/issues";

    /// <summary>A file of the repository's <c>docs/</c> on GitHub.</summary>
    public static string Docs(string file) => Repo + "/blob/main/docs/" + file;

    public const string NuGet = "https://www.nuget.org/packages/Sedna.UI/";
    public const string Releases = "https://github.com/dennisrahmen/Sedna.UI/releases";
    public const string Icons = "https://remixicon.com";
    public const string Licence = "https://www.apache.org/licenses/LICENSE-2.0";
}
