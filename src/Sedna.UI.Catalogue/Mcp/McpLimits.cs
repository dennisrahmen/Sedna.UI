namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// The input bounds of every tool. Each is declared on the parameter as
/// <c>[MaxLength]</c>, so it reaches the published schema, and <see cref="ArgumentGuard"/>
/// refuses a call that breaks it before any tool runs.
/// </summary>
/// <remarks>
/// Generous on purpose: <c>search</c> is how an agent finds everything, and a real query is a
/// sentence or two. The bounds stop the call that is not a query, not the one that is long.
/// </remarks>
internal static class McpLimits
{
    /// <summary>A search query, in characters.</summary>
    public const int Query = 500;

    /// <summary>The distinct words of a search query.</summary>
    public const int QueryTerms = 48;

    /// <summary>The markup <c>check_markup</c> reads, in characters.</summary>
    public const int Markup = 64 * 1024;

    /// <summary>The distinct classes <c>check_markup</c> compares with the stylesheet.</summary>
    public const int MarkupClasses = 1000;

    /// <summary>The unknown classes <c>check_markup</c> suggests a nearest name for; the rest are listed without one.</summary>
    public const int MarkupSuggestions = 100;

    /// <summary>A name, id, route, filter or topic, in characters.</summary>
    public const int Name = 200;

    /// <summary>A version or a kind, in characters.</summary>
    public const int Short = 64;
}
