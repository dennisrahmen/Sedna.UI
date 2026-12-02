namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// The pairs of colours the library draws one on top of the other and holds to a contrast floor:
/// the ones the theme builder shows, and the ones the property tests drive random main colours
/// through. A pair is text (4.5:1) or an edge, ring or boundary (3:1).
/// </summary>
internal static class ColourPairs
{
    /// <summary>The floor for text, WCAG AA.</summary>
    public const double Text = 4.5;

    /// <summary>The floor for an edge, a ring or a control's boundary, WCAG non-text contrast.</summary>
    public const double Edge = 3.0;

    /// <summary>
    /// One pair: <paramref name="Foreground"/> on <paramref name="Background"/>, the background
    /// painted over <paramref name="Under"/> when it is translucent. <paramref name="Alternative"/>
    /// is a second foreground whose higher contrast also makes the pair hold.
    /// </summary>
    internal sealed record Pair(
        string Title, string Foreground, string Background, double Floor,
        string Under = "--bg", string? Alternative = null);

    /// <summary>Every pair, in the order the theme builder shows them.</summary>
    public static IReadOnlyList<Pair> All { get; } =
    [
        new("Body text on the page", "--fg", "--bg", Text),
        new("Body text on a card", "--fg", "--card-bg", Text),
        new("Quiet text on the page", "--muted", "--bg", Text),
        new("Quiet text on a card", "--muted", "--card-bg", Text),
        new("Placeholder in an empty field", "--placeholder", "--bg", Text),
        new("Disabled label", "--disabled-fg", "--disabled-bg", Text, Under: "--card-bg"),
        new("Brand-coloured text on the page", "--brand-text", "--bg", Text),
        new("Brand-coloured text on a card", "--brand-text", "--card-bg", Text),
        new("Links on the page", "--accent-text", "--bg", Text),
        new("Links on a card", "--accent-text", "--card-bg", Text),

        new("Label on a filled brand button", "--on-solid", "--brand-solid", Text),
        new("Label on a filled go button", "--go-on-solid", "--go-solid", Text),
        new("Label on a filled warn button", "--warn-on-solid", "--warn-solid", Text),
        new("Label on a filled danger button", "--danger-on-solid", "--danger-solid", Text),
        new("Label on a filled info badge", "--info-on-solid", "--info-solid", Text),
        new("Label on a filled secret badge", "--bg", "--secret-fg", Text),

        new("Brand text on a brand tint", "--brand-text", "--brand-tint", Text),
        new("Go text on its tint", "--go-fg", "--go-bg", Text),
        new("Warn text on its tint", "--warn-fg", "--warn-bg", Text),
        new("Danger text on its tint", "--danger-fg", "--danger-bg", Text),
        new("Info text on its tint", "--info-fg", "--info-bg", Text),
        new("Secret text on its tint", "--secret-fg", "--secret-bg", Text),

        new("Go text on the page", "--go-fg", "--bg", Text),
        new("Warn text on the page", "--warn-fg", "--bg", Text),
        new("Danger text on the page", "--danger-fg", "--bg", Text),
        new("Info text on the page", "--info-fg", "--bg", Text),
        new("Secret text on the page", "--secret-fg", "--bg", Text),

        new("A filled brand button's boundary on a card", "--brand-edge", "--card-bg", Edge, Alternative: "--brand-solid"),
        new("Focus ring on the page", "--focus-ring", "--bg", Edge),
        new("Focus ring on a card", "--focus-ring", "--card-bg", Edge),
        new("Checkbox, radio and switch edge", "--control-border", "--card-bg", Edge),
        new("The edge of a rejected field", "--field-border-danger", "--card-bg", Edge),
        new("The edge of an unusual field", "--field-border-warn", "--card-bg", Edge),
    ];
}
