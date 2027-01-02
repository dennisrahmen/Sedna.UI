namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// Who runs this copy of the catalogue, for the legal notice, the privacy notice and the terms of use. Read from the
/// <c>Operator</c> settings of the deployment and never written in the repository: the source is
/// public, and a copy somebody else runs must not name its original operator.
/// </summary>
/// <remarks>Without a name, an address and an email these pages answer 404 and the footer has no link to them.</remarks>
internal sealed record SiteOperator(string? Name, string? Street, string? City, string? Country, string? Email, string? TaxNote)
{
    public const string ImprintRoute = "/impressum";
    public const string PrivacyRoute = "/privacy";
    public const string TermsRoute = "/terms";

    /// <summary>The three pages: routed, and in no navigation group, index or search. They carry a postal address, so they are noindex.</summary>
    public static IReadOnlyList<string> Routes { get; } = [ImprintRoute, PrivacyRoute, TermsRoute];

    /// <summary>True when everything the pages have to state is set.</summary>
    public bool IsKnown => new[] { Name, Street, City, Email }.All(value => !string.IsNullOrWhiteSpace(value));

    public static SiteOperator From(IConfiguration configuration)
    {
        var section = configuration.GetSection("Operator");
        return new(section["Name"], section["Street"], section["City"], section["Country"], section["Email"], section["TaxNote"]);
    }
}
