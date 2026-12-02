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

        new("Label on a brand button under the pointer", "--on-solid", "--brand-hover", Text),
        new("Label on a brand button pressed", "--on-solid", "--brand-active", Text),
        new("Label on a go button under the pointer", "--go-on-solid", "--go-hover", Text),
        new("Label on a go button pressed", "--go-on-solid", "--go-active", Text),
        new("Label on a warn button under the pointer", "--warn-on-solid", "--warn-hover", Text),
        new("Label on a warn button pressed", "--warn-on-solid", "--warn-active", Text),
        new("Label on a danger button under the pointer", "--danger-on-solid", "--danger-hover", Text),
        new("Label on a danger button pressed", "--danger-on-solid", "--danger-active", Text),
        new("Label on an info mark under the pointer", "--info-on-solid", "--info-hover", Text),
        new("Label on an info mark pressed", "--info-on-solid", "--info-active", Text),

        new("Go text on its tint under the pointer", "--go-fg", "--go-bg-hover", Text),
        new("Go text on its tint pressed", "--go-fg", "--go-bg-active", Text),
        new("Warn text on its tint under the pointer", "--warn-fg", "--warn-bg-hover", Text),
        new("Warn text on its tint pressed", "--warn-fg", "--warn-bg-active", Text),
        new("Danger text on its tint under the pointer", "--danger-fg", "--danger-bg-hover", Text),
        new("Danger text on its tint pressed", "--danger-fg", "--danger-bg-active", Text),
        new("Info text on its tint under the pointer", "--info-fg", "--info-bg-hover", Text),
        new("Info text on its tint pressed", "--info-fg", "--info-bg-active", Text),
        new("Secret text on its tint under the pointer", "--secret-fg", "--secret-bg-hover", Text),
        new("Secret text on its tint pressed", "--secret-fg", "--secret-bg-active", Text),
        new("Brand text on the stronger tint", "--brand-text", "--brand-tint-strong", Text),

        new("The mark on the one chosen, on a card", "--selected", "--card-bg", Edge),
        new("The line under the current tab, on the page", "--tab-indicator", "--bg", Edge),
        new("A checked control, on a card", "--control-on", "--card-bg", Edge),
        new("The tick on a checked control", "--on-control", "--control-on", Text),
        new("The first series, on a card", "--viz-1", "--card-bg", Edge),
        new("The initials on the first series", "--on-viz-1", "--viz-1", Text),
        new("The accent in a state illustration, on a card", "--state-accent", "--card-bg", Edge),
        new("The sidebar's mark of the current page", "--sidebar-active", "--sidebar-bg", Edge),

        new("A filled brand button's boundary on a card", "--brand-edge", "--card-bg", Edge, Alternative: "--brand-solid"),
        new("Focus ring on the page", "--focus-ring", "--bg", Edge),
        new("Focus ring on a card", "--focus-ring", "--card-bg", Edge),
        new("Checkbox, radio and switch edge", "--control-border", "--card-bg", Edge),
        new("The edge of a rejected field", "--field-border-danger", "--card-bg", Edge),
        new("The edge of an unusual field", "--field-border-warn", "--card-bg", Edge),
    ];
}
