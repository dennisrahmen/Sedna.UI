namespace Sedna.UI.Catalogue.Theming;

/// <summary>
/// One pair of colours the library draws one on top of the other, and the contrast floor it is held to:
/// the theme builder shows it, and the property tests drive random main colours through it. Written once.
/// </summary>
/// <param name="Title">What the pair is.</param>
/// <param name="Rule">Why it has the floor it has.</param>
/// <param name="Foreground">The token drawn on top.</param>
/// <param name="Background">The token it is drawn on; translucent ones are painted over <paramref name="Under"/>.</param>
/// <param name="Floor">The ratio it needs, <see cref="ColourPairs.Text"/> or <see cref="ColourPairs.Edge"/>.</param>
/// <param name="Fix">What to change when it fails.</param>
/// <param name="AlternativeForeground">A second foreground whose higher contrast also makes the pair hold.</param>
/// <param name="Under">The ground a translucent background is painted over.</param>
internal sealed record Pair(
    string Title, string Rule, string Foreground, string Background, double Floor, string Fix,
    string? AlternativeForeground = null, string Under = "--bg");

internal static class ColourPairs
{
    /// <summary>The floor for text, WCAG AA.</summary>
    public const double Text = 4.5;

    /// <summary>The floor for an edge, a ring or a control's boundary, WCAG non-text contrast.</summary>
    public const double Edge = 3.0;

    private const string MoveApart = "Move one of the two further from the other in lightness: lighter text on a dark ground, darker on a light one.";

    /// <summary>Every pair, in the order the theme builder shows them.</summary>
    public static IReadOnlyList<Pair> All { get; } =
    [
        new("Body text on the page", "Running text has to be readable by someone with low vision: at least 4.5:1 (WCAG AA).",
            "--fg", "--bg", Text, MoveApart),
        new("Body text on a card", "The same rule on a card, which is a step lighter than the page in dark.",
            "--fg", "--card-bg", Text, MoveApart),
        new("Quiet text on the page", "Hints, timestamps and a table's secondary column are still text: 4.5:1.",
            "--muted", "--bg", Text, MoveApart),
        new("Quiet text on a card", "The same quiet text on a card.",
            "--muted", "--card-bg", Text, MoveApart),
        new("Placeholder in an empty field", "The words in an empty field are read, so they are text: 4.5:1 on the field.",
            "--placeholder", "--bg", Text, "Point --placeholder at --muted, or at a step further from the field's background."),
        new("Disabled label", "A disabled control is still read, to know what it is: 4.5:1 on its own fill.",
            "--disabled-fg", "--disabled-bg", Text, "Take --disabled-fg a step further from --disabled-bg.", Under: "--card-bg"),
        new("Brand-coloured text on the page", "Text in the brand colour, a link-like label or a selected tab's name: 4.5:1.",
            "--brand-text", "--bg", Text, "Take --brand-text a ramp step further from the canvas: lighter in dark, darker in light."),
        new("Brand-coloured text on a card", "The same text on a card.",
            "--brand-text", "--card-bg", Text, "Take --brand-text a ramp step further from the card: lighter in dark, darker in light."),
        new("Links on the page", "Links are drawn in the accent: 4.5:1 against the page.",
            "--accent-text", "--bg", Text, "Choose a lighter accent for dark and a darker one for light."),
        new("Links on a card", "The same links on a card.",
            "--accent-text", "--card-bg", Text, "Choose a lighter accent for dark and a darker one for light."),

        new("Label on a filled brand button", "The primary button's label sits on the brand colour itself: 4.5:1.",
            "--on-solid", "--brand-solid", Text, "Take --brand-solid a step darker: it is the fill the label has to read on."),
        new("Label on a filled go button", "A go (sends outward) button filled: its label on the fill, 4.5:1.",
            "--go-on-solid", "--go-solid", Text, "Move --go-on-solid or --go-solid apart."),
        new("Label on a filled warn button", "A warn (control changes) button filled: its label on the fill, 4.5:1.",
            "--warn-on-solid", "--warn-solid", Text, "Move --warn-on-solid or --warn-solid apart."),
        new("Label on a filled danger button", "A danger button filled, the confirm in a destructive modal: 4.5:1.",
            "--danger-on-solid", "--danger-solid", Text, "Move --danger-on-solid or --danger-solid apart."),
        new("Label on a filled info badge", "The info family's solid has a label colour of its own: 4.5:1.",
            "--info-on-solid", "--info-solid", Text, "Move --info-on-solid or --info-solid apart."),
        new("Label on a filled secret badge", "Secret fills with its own text colour and labels it in the page colour: 4.5:1.",
            "--bg", "--secret-fg", Text, "Move --secret-fg further from --bg."),

        new("Brand text on a brand tint", "A brand badge or alert: brand text on its translucent tint over the page, 4.5:1.",
            "--brand-text", "--brand-tint", Text, "Take --brand-text further from the canvas, or lower --brand-tint's alpha."),
        new("Go text on its tint", "A go badge, alert or row: its text on its tint over the page, 4.5:1.",
            "--go-fg", "--go-bg", Text, "Take --go-fg further from the canvas, or lower --go-bg's alpha."),
        new("Warn text on its tint", "A warn badge, alert or row: its text on its tint over the page, 4.5:1.",
            "--warn-fg", "--warn-bg", Text, "Take --warn-fg further from the canvas, or lower --warn-bg's alpha."),
        new("Danger text on its tint", "A danger badge, alert or row: its text on its tint over the page, 4.5:1.",
            "--danger-fg", "--danger-bg", Text, "Take --danger-fg further from the canvas, or lower --danger-bg's alpha."),
        new("Info text on its tint", "An info badge, alert or row: its text on its tint over the page, 4.5:1.",
            "--info-fg", "--info-bg", Text, "Take --info-fg further from the canvas, or lower --info-bg's alpha."),
        new("Go text on the page", "A go word or icon on the page, not on a tint: 4.5:1.",
            "--go-fg", "--bg", Text, "Take --go-fg further from the canvas."),
        new("Warn text on the page", "A warn word or icon on the page: 4.5:1.",
            "--warn-fg", "--bg", Text, "Take --warn-fg further from the canvas."),
        new("Danger text on the page", "A danger word or icon on the page: 4.5:1.",
            "--danger-fg", "--bg", Text, "Take --danger-fg further from the canvas."),
        new("Info text on the page", "An info word or icon on the page: 4.5:1.",
            "--info-fg", "--bg", Text, "Take --info-fg further from the canvas."),
        new("Secret text on the page", "A secret word or icon on the page: 4.5:1.",
            "--secret-fg", "--bg", Text, "Take --secret-fg further from the canvas."),
        new("Secret text on its tint", "A secret badge or alert: its text on its tint over the page, 4.5:1.",
            "--secret-fg", "--secret-bg", Text, "Take --secret-fg further from the canvas, or lower --secret-bg's alpha."),

        new("A filled brand button's boundary on a card", "Not text, so 3:1 — but the button has to be seen as a button: its fill or its edge, whichever stands out more.",
            "--brand-edge", "--card-bg", Edge, "Point --brand-edge at a lighter brand step in dark, or a darker one in light.",
            AlternativeForeground: "--brand-solid"),
        new("Focus ring on the page", "The ring a focused control draws is how a keyboard user knows where they are: 3:1.",
            "--focus-ring", "--bg", Edge, "Point --focus-ring at a brand step further from the canvas."),
        new("Focus ring on a card", "The same ring on a card.",
            "--focus-ring", "--card-bg", Edge, "Point --focus-ring at a brand step further from the card."),
        new("Checkbox, radio and switch edge", "The edge is all that shows an unchecked box is there: 3:1.",
            "--control-border", "--card-bg", Edge, "Take --control-border a step further from the card."),
        new("Label on a brand button under the pointer", "Label on a brand button under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--on-solid", "--brand-hover", Text, "Move --on-solid or --brand-hover further apart in lightness."),
        new("Label on a brand button pressed", "Label on a brand button pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--on-solid", "--brand-active", Text, "Move --on-solid or --brand-active further apart in lightness."),
        new("Label on a go button under the pointer", "Label on a go button under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--go-on-solid", "--go-hover", Text, "Move --go-on-solid or --go-hover further apart in lightness."),
        new("Label on a go button pressed", "Label on a go button pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--go-on-solid", "--go-active", Text, "Move --go-on-solid or --go-active further apart in lightness."),
        new("Label on a warn button under the pointer", "Label on a warn button under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--warn-on-solid", "--warn-hover", Text, "Move --warn-on-solid or --warn-hover further apart in lightness."),
        new("Label on a warn button pressed", "Label on a warn button pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--warn-on-solid", "--warn-active", Text, "Move --warn-on-solid or --warn-active further apart in lightness."),
        new("Label on a danger button under the pointer", "Label on a danger button under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--danger-on-solid", "--danger-hover", Text, "Move --danger-on-solid or --danger-hover further apart in lightness."),
        new("Label on a danger button pressed", "Label on a danger button pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--danger-on-solid", "--danger-active", Text, "Move --danger-on-solid or --danger-active further apart in lightness."),
        new("Label on an info mark under the pointer", "Label on an info mark under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--info-on-solid", "--info-hover", Text, "Move --info-on-solid or --info-hover further apart in lightness."),
        new("Label on an info mark pressed", "Label on an info mark pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--info-on-solid", "--info-active", Text, "Move --info-on-solid or --info-active further apart in lightness."),
        new("Go text on its tint under the pointer", "Go text on its tint under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--go-fg", "--go-bg-hover", Text, "Move --go-fg or --go-bg-hover further apart in lightness."),
        new("Go text on its tint pressed", "Go text on its tint pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--go-fg", "--go-bg-active", Text, "Move --go-fg or --go-bg-active further apart in lightness."),
        new("Warn text on its tint under the pointer", "Warn text on its tint under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--warn-fg", "--warn-bg-hover", Text, "Move --warn-fg or --warn-bg-hover further apart in lightness."),
        new("Warn text on its tint pressed", "Warn text on its tint pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--warn-fg", "--warn-bg-active", Text, "Move --warn-fg or --warn-bg-active further apart in lightness."),
        new("Danger text on its tint under the pointer", "Danger text on its tint under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--danger-fg", "--danger-bg-hover", Text, "Move --danger-fg or --danger-bg-hover further apart in lightness."),
        new("Danger text on its tint pressed", "Danger text on its tint pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--danger-fg", "--danger-bg-active", Text, "Move --danger-fg or --danger-bg-active further apart in lightness."),
        new("Info text on its tint under the pointer", "Info text on its tint under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--info-fg", "--info-bg-hover", Text, "Move --info-fg or --info-bg-hover further apart in lightness."),
        new("Info text on its tint pressed", "Info text on its tint pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--info-fg", "--info-bg-active", Text, "Move --info-fg or --info-bg-active further apart in lightness."),
        new("Secret text on its tint under the pointer", "Secret text on its tint under the pointer: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--secret-fg", "--secret-bg-hover", Text, "Move --secret-fg or --secret-bg-hover further apart in lightness."),
        new("Secret text on its tint pressed", "Secret text on its tint pressed: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--secret-fg", "--secret-bg-active", Text, "Move --secret-fg or --secret-bg-active further apart in lightness."),
        new("Brand text on the stronger tint", "Brand text on the stronger tint: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--brand-text", "--brand-tint-strong", Text, "Move --brand-text or --brand-tint-strong further apart in lightness."),
        new("The mark on the one chosen, on a card", "The mark on the one chosen, on a card: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--selected", "--card-bg", Edge, "Move --selected or --card-bg further apart in lightness."),
        new("The line under the current tab, on the page", "The line under the current tab, on the page: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--tab-indicator", "--bg", Edge, "Move --tab-indicator or --bg further apart in lightness."),
        new("A checked control, on a card", "A checked control, on a card: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--control-on", "--card-bg", Edge, "Move --control-on or --card-bg further apart in lightness."),
        new("The tick on a checked control", "The tick on a checked control: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--on-control", "--control-on", Text, "Move --on-control or --control-on further apart in lightness."),
        new("The mark on a chosen tile", "The tick on a chosen tile: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--on-selected", "--selected", Text, "Move --on-selected or --selected further apart in lightness."),
        new("The first series, on a card", "The first series, on a card: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--viz-1", "--card-bg", Edge, "Move --viz-1 or --card-bg further apart in lightness."),
        new("The initials on the first series", "The initials on the first series: its two colours, one on the other, held to 4.5:1, WCAG AA text.",
            "--on-viz-1", "--viz-1", Text, "Move --on-viz-1 or --viz-1 further apart in lightness."),
        new("The accent in a state illustration, on a card", "The accent in a state illustration, on a card: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--state-accent", "--card-bg", Edge, "Move --state-accent or --card-bg further apart in lightness."),
        new("The sidebar's mark of the current page", "The sidebar's mark of the current page: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--sidebar-active", "--sidebar-bg", Edge, "Move --sidebar-active or --sidebar-bg further apart in lightness."),
        new("The edge of a rejected field", "The edge of a rejected field: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--field-border-danger", "--card-bg", Edge, "Move --field-border-danger or --card-bg further apart in lightness."),
        new("The edge of an unusual field", "The edge of an unusual field: its two colours, one on the other, held to 3:1, the floor for an edge, a ring or a mark.",
            "--field-border-warn", "--card-bg", Edge, "Move --field-border-warn or --card-bg further apart in lightness."),
    ];
}
