namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// One heading on the Tokens page and the tokens under it.
/// </summary>
/// <param name="Section">The topic it is listed under on the Tokens page; <see cref="TokenGroups.Sections"/> orders them.</param>
/// <param name="Name">The heading.</param>
/// <param name="Tokens">The token names, in the order they are declared.</param>
/// <param name="Swatch">
/// Whether a colour chip is meaningful. False for the typography and metric
/// groups, where a background swatch would just be an empty box.
/// </param>
/// <param name="Note">
/// One sentence under the heading, for a group whose printed values would otherwise
/// read as broken: the safe-area group, and the voice level, which is unset on purpose.
/// </param>
internal sealed record TokenGroup(
    string Section,
    string Name,
    IReadOnlyList<string> Tokens,
    bool Swatch = true,
    string? Note = null);

/// <summary>
/// The token page's grouping.
/// </summary>
/// <remarks>
/// <para>
/// Hand-kept, and deliberately so: the grouping is editorial. What is <i>not</i>
/// hand-kept is whether it is complete — <c>TokenPageTests</c> compares this against
/// the token export, in both directions, so a new token cannot be added without
/// appearing here and a removed one cannot linger. That test was described here long
/// before it existed, and 45 tokens were missing from the page by the time it did.
/// </para>
/// <para>
/// The values are not here at all. A token can be remapped by a theme, the
/// colour-blind palette, a contrast preference or an app override, and only the
/// browser knows which won — so the page reads them from the loaded stylesheet at
/// runtime.
/// </para>
/// </remarks>
internal static class TokenGroups
{
    /// <summary>The palette's section: the ramps every role resolves to.</summary>
    public const string Palette = "Palette";

    /// <summary>The Tokens page's topics, in the order it shows them; each group names one.</summary>
    public static IReadOnlyList<string> Sections { get; } =
        ["Colour roles", "Controls and chrome", "Status", "Data", "Agents", "Type, space and shape", Palette];

    public static IReadOnlyList<TokenGroup> All { get; } =
    [
        new("Type, space and shape", "Typography", ["--font-sans", "--font-mono"], Swatch: false),

        new("Colour roles", "Surfaces, text, lines", [
            "--bg", "--bg-elevated", "--bg-hover", "--fg", "--fg-soft", "--muted", "--placeholder",
            "--border", "--border-strong", "--border-hover", "--divider", "--card-bg",
            "--surface-soft", "--surface-strong", "--on-solid", "--on-control", "--on-viz-1", "--on-selected", "--on-media", "--on-viz", "--on-viz-2", "--redacted",
        ]),

        new("Colour roles", "Named surfaces and elevation", [
            "--surface-app", "--surface-chrome", "--surface-content",
            "--surface-raised-1", "--surface-raised-2", "--surface-raised-3",
        ]),

        new("Colour roles", "Brand", [
            "--brand-solid", "--brand-hover", "--brand-active", "--brand-soft", "--brand-text",
            "--brand-tint", "--brand-tint-strong", "--brand-tint-active",
            "--brand-glow", "--brand-edge", "--accent-text",
            // The deep shade of the brand a QR code is inked with: dark on every theme, because a camera reads dark on light.
            "--qr-brand-ink",
            // The accent inside a state illustration. It lives with the brand tokens
            // because that is what it points at by default; .empty-state--failed moves
            // it into the danger ramp for its own subtree.
            "--state-accent",
            // Whether a drawing's moving part moves: paused at :root, running from
            // .state-art--live and .empty-state--pending.
            "--state-motion",
        ]),

        // The mark on the one chosen, and the line under where you are. Both point at the
        // brand until an app separates them — a red ring on a red-brand status board reads
        // as "failed".
        new("Colour roles", "Selection", ["--selected", "--tab-indicator", "--row-hover-accent"]),

        // The edge of every box a reader types or picks into, at rest and focused, apart
        // from --border so fields can be firmed up without firming up every divider.
        new("Controls and chrome", "Fields", ["--field-border", "--field-border-focus", "--field-border-danger", "--field-border-warn", "--control-border", "--code-divider", "--control-on", "--switch-knob-off", "--rating-on", "--rating-off", "--focus-ring", "--field-ring"]),

        // A disabled control: its label, fill and edge — the label still at 4.5:1.
        new("Controls and chrome", "Disabled", ["--disabled-fg", "--disabled-bg", "--disabled-border"]),

        // What a pressed control lays over its own fill, and how far the content of a busy surface steps back.
        new("Controls and chrome", "Hover and pressed", ["--state-hover", "--state-pressed"], Swatch: false),

        // The one focus ring: how wide it is, and how far off the control it stands or how far inside.
        new("Controls and chrome", "Focus ring geometry", ["--focus-ring-width", "--focus-ring-offset", "--focus-ring-inset"], Swatch: false),

        // The caret that opens and closes: its shape, how large it is drawn and how strongly.
        new("Controls and chrome", "Caret", ["--caret-shape", "--caret-width", "--caret-height", "--caret-opacity"], Swatch: false),

        // How far a disabled control's graphic fades — the check, the switch, the range. A number.
        new("Controls and chrome", "Disabled graphics", ["--disabled-opacity"], Swatch: false),

        new("Controls and chrome", "Sidebar", [
            "--sidebar-bg", "--sidebar-border", "--sidebar-fg", "--sidebar-muted", "--sidebar-active",
            "--sidebar-hover", "--sidebar-rail",
        ]),

        // The header's surface and what is drawn straight on it. Aliases of the roles it
        // always used, so a brand-coloured header is four tokens and no rule.
        new("Controls and chrome", "Topbar", ["--topbar-bg", "--topbar-fg", "--topbar-muted", "--topbar-hover", "--topbar-border"]),
        new("Type, space and shape", "Sizes", ["--topbar-height", "--topbar-panel-gap", "--touch-target", "--touch-row", "--checker-size", "--row-height", "--choice-size", "--tick-size", "--dot-size", "--dot-size-sm"], Swatch: false),

        // A modal's header and footer and a card's head as bars of their own.
        new("Controls and chrome", "Panel bars", ["--modal-head-bg", "--modal-foot-bg", "--card-head-bg"]),

        new("Status", "Go (sends outward)", [
            "--go-solid", "--go-on-solid", "--go-mark", "--go-hover", "--go-active", "--go-bg", "--go-bg-hover", "--go-bg-active",
            "--go-border", "--go-fg", "--go-ring",
        ]),

        new("Status", "Warn (control changes)", [
            "--warn-solid", "--warn-on-solid", "--warn-mark", "--warn-hover", "--warn-active", "--warn-bg", "--warn-bg-hover",
            "--warn-bg-active", "--warn-border", "--warn-fg",
        ]),

        new("Status", "Danger", [
            "--danger-solid", "--danger-on-solid", "--danger-mark", "--danger-hover", "--danger-active", "--danger-bg", "--danger-bg-hover", "--danger-bg-active",
            "--danger-border", "--danger-border-strong", "--danger-fg",
        ]),

        new("Status", "Info and secret", [
            "--info-bg", "--info-bg-hover", "--info-bg-active", "--info-border", "--info-fg",
            "--info-solid", "--info-on-solid", "--info-mark", "--secret-mark", "--info-hover", "--info-active", "--info-ring",
            "--secret-bg", "--secret-bg-hover", "--secret-bg-active", "--secret-border", "--secret-fg",
            "--secret-solid", "--secret-on-solid", "--secret-hover", "--secret-active",
        ]),

        new("Status", "Severity ramp", [
            "--sev-1-solid", "--sev-1-bg", "--sev-1-border", "--sev-1-fg",
            "--sev-2-solid", "--sev-2-bg", "--sev-2-border", "--sev-2-fg",
            "--sev-3-solid", "--sev-3-bg", "--sev-3-border", "--sev-3-fg",
            "--sev-4-solid", "--sev-4-bg", "--sev-4-border", "--sev-4-fg",
            "--sev-5-solid", "--sev-5-bg", "--sev-5-border", "--sev-5-fg",
        ]),

        new("Status", "Categorical hues", [
            "--badge-cyan-bg", "--badge-cyan-border", "--badge-cyan-fg", "--badge-cyan-bg-hover", "--badge-cyan-bg-active", "--badge-cyan-hover", "--badge-cyan-active",
            "--badge-orange-bg", "--badge-orange-border", "--badge-orange-fg", "--badge-orange-bg-hover", "--badge-orange-bg-active", "--badge-orange-hover", "--badge-orange-active",
            "--badge-teal-bg", "--badge-teal-border", "--badge-teal-fg", "--badge-teal-bg-hover", "--badge-teal-bg-active", "--badge-teal-hover", "--badge-teal-active",
        ]),

        new("Controls and chrome", "Component surfaces", [
            "--badge-bg", "--table-head-bg", "--btn-active-bg", "--code-fg", "--code-bg",
            "--backdrop", "--overlay", "--spotlight-dim", "--media-bg", "--media-scrim", "--hero-scrim-strong", "--hero-scrim-soft", "--hero-text-bg", "--tip-bg", "--tip-border", "--tip-fg",
            "--scrollbar", "--scrollbar-track", "--scrollbar-width", "--scroll-shade",
            "--progress-track", "--skeleton-bg", "--skeleton-sheen", "--diff-word-edge",
            "--presence-out-of-office",
        ]),

        new("Colour roles", "Shadows", [
            "--shadow-topbar", "--shadow-bottombar", "--shadow-nav-tools", "--shadow-modal", "--shadow-tip",
            "--shadow-float", "--shadow-pop",
            "--shadow-edge-start", "--shadow-edge-end",
            "--hero-text-shadow",
        ], Swatch: false),

        new("Controls and chrome", "Calendar shades", [
            "--cal-weekend-bg", "--cal-holiday-bg",
            "--cal-weekend-tone-bg", "--cal-weekend-tone-fg", "--cal-holiday-tone-bg", "--cal-holiday-tone-fg", "--cal-solid-ink",
        ]),

        new("Controls and chrome", "Reconnect banner", [
            "--reconnect-warn-bg", "--reconnect-warn-border", "--reconnect-warn-fg",
            "--reconnect-fail-bg", "--reconnect-fail-border", "--reconnect-fail-fg",
        ]),

        new("Type, space and shape", "Spacing scale", [
            "--space-1", "--space-2", "--space-3", "--space-4", "--space-5", "--space-6",
            "--space-7", "--space-8", "--space-9", "--space-10", "--space-11",
        ], Swatch: false),

        new("Type, space and shape", "Type scale", [
            "--text-1", "--text-2", "--text-3", "--text-4", "--text-5", "--text-6",
            "--text-7", "--text-8", "--text-9", "--text-10", "--text-11", "--text-field-touch", "--label-tracking",
        ], Swatch: false),

        new("Type, space and shape", "Control height", [
            "--control-height-sm", "--control-height", "--control-height-lg", "--btn-gap",
        ], Swatch: false),

        new("Type, space and shape", "Choice inset", [
            "--choice-inset-check", "--choice-inset-switch",
        ], Swatch: false),

        new("Type, space and shape", "Corner rounding", [
            "--radius-control", "--radius-surface", "--radius-panel",
            "--radius-small", "--radius-pill", "--nav-radius",
        ], Swatch: false),

        new("Type, space and shape", "Motion", [
            "--motion-fast", "--motion-mid", "--motion-slow",
            "--spin-duration", "--progress-duration", "--skeleton-duration", "--pulse-duration",
            "--shimmer-duration", "--caret-duration", "--flow-duration", "--stagger-step", "--strip-fade-on", "--tip-delay", "--hover-delay", "--menu-sub-close-delay", "--roll-duration", "--motion-level",
        ], Swatch: false),

        new("Type, space and shape", "Density and metrics", [
            "--page-max", "--cell-pad-x", "--cell-pad-y", "--card-pad-block", "--card-pad-inline", "--card-head-line", "--auth-logo-width", "--auth-logo-height",
            "--list-pad-block", "--list-pad-inline", "--list-gap", "--list-lines", "--kv-key-width", "--code-clamp", "--form-grow-height", "--page-rhythm", "--page-pad", "--page-banner-pad-block",
            "--cap-gap",
        ], Swatch: false),

        // The page head with a picture: its size, its text column, its padding, the point the
        // picture is cropped around and where its scrim holds and ends.
        new("Type, space and shape", "Page head with a picture", [
            "--hero-height", "--hero-measure", "--hero-max", "--hero-radius",
            "--hero-pad-block", "--hero-pad-inline", "--hero-gap", "--hero-focus",
            "--hero-scrim-hold", "--hero-scrim-end", "--page-head-icon-size", "--page-head-icon-radius",
        ], Swatch: false),

        // Where a panel anchored to a trigger opens: a keyword, read with a style query.
        new("Type, space and shape", "Placement", ["--panel-placement"], Swatch: false),

        // How much of each viewport edge the device has taken — a home indicator, a
        // notch, a rounded corner. 0px on a desktop, a real value on a phone or a
        // tablet; `env()` is the device detection, so a rule that adds one is correct
        // everywhere without asking what it is running on.
        //
        // The Note exists because four zeros in a list where every other group shows
        // a real value read as a broken page on a desktop. It is the one group whose
        // printed value needs a sentence.
        new("Type, space and shape", "Safe area", [
            "--safe-block-start", "--safe-block-end", "--safe-inline-start", "--safe-inline-end",
        ], Swatch: false,
            Note: "What this device has taken from each edge: 0px on a desktop and wherever "
                + "nothing is in the way, the home indicator, notch or rounded corner on a phone "
                + "or a tablet. A rule that adds the token is right on both without asking what "
                + "it is running on; the host page needs viewport-fit=cover for the values to "
                + "arrive at all."),

        // The six series colours the charts read through .series-1 … .series-6: the
        // brand, then hues ordered so neighbours differ. Remapped two steps darker in
        // the light theme, where a 400 is a pastel.
        new("Data", "Data visualisation", ["--viz-1", "--viz-2", "--viz-3", "--viz-4", "--viz-5", "--viz-6", "--folder-mark", "--viz-previous", "--series-ink", "--series-gap"]),

        // A heatmap's intensity: step 0 is the empty track, 1–4 rise in strength.
        new("Data", "Heatmap steps", ["--heat-0", "--heat-1", "--heat-2", "--heat-3", "--heat-4"]),

        // A workflow's light: the streak running into the step at work, the line under
        // it, and the step's ring and glow — aliases of the info colours.
        new("Data", "Data in motion", ["--flow-light", "--flow-line", "--flow-tint", "--flow-glow"]),

        // The agent parts: the two bodies of the mark that the orb, the beam and the shimmer
        // draw with, then the roles derived from them.
        new("Agents", "Agent parts", [
            "--agent-from", "--agent-to", "--agent-trail", "--agent-tint", "--agent-edge",
            "--agent-glow", "--agent-glow-dim",
            "--agent-skeleton-cool", "--agent-skeleton-warm",
        ]),

        // An agent avatar's six tones, three lights and a glow each, and the glass over them.
        new("Agents", "Avatar tones", [
            "--agent-sedna-1", "--agent-sedna-2", "--agent-sedna-3",
            "--agent-aurora-1", "--agent-aurora-2", "--agent-aurora-3",
            "--agent-ember-1", "--agent-ember-2", "--agent-ember-3",
            "--agent-orbit-1", "--agent-orbit-2", "--agent-orbit-3",
            "--agent-nebula-1", "--agent-nebula-2", "--agent-nebula-3",
            "--agent-glacier-1", "--agent-glacier-2", "--agent-glacier-3",
            "--agent-sedna-glow", "--agent-aurora-glow", "--agent-ember-glow",
            "--agent-orbit-glow", "--agent-nebula-glow", "--agent-glacier-glow",
            "--agent-sphere-gloss", "--agent-sphere-shade", "--agent-sphere-rim",
            "--agent-sphere-ring",
        ]),

        // The number the app's audio code writes; declared only so it inherits.
        new("Agents", "Voice level", ["--level"], Swatch: false,
            Note: "Unset until the app writes one, from 0 to 1, on any element above the parts that follow it."),

        // Mochi keeps its own colours under every theme: a character that turned grey in
        // the light theme would be a different character.
        new("Agents", "Mochi tones", [
            "--mochi-pink", "--mochi-pink-limb", "--mochi-mint", "--mochi-mint-limb",
            "--mochi-sky", "--mochi-sky-limb", "--mochi-lemon", "--mochi-lemon-limb",
            "--mochi-lilac", "--mochi-lilac-limb", "--mochi-coral", "--mochi-coral-limb",
        ]),
        new("Agents", "Mochi details", [
            "--mochi-ink", "--mochi-band", "--mochi-leg-hi", "--mochi-leg-mid", "--mochi-leg-lo",
            "--mochi-blush", "--mochi-tongue", "--mochi-shade", "--mochi-light", "--mochi-dark",
            "--mochi-bubble", "--mochi-bubble-edge", "--mochi-sweat", "--mochi-zzz",
            "--mochi-deck", "--mochi-spark",
        ]),

        // Not a colour and not a size: a value the library needs because the browser
        // draws something we cannot reach. `--color-scheme` goes on <html> and is what
        // makes native scrollbars, a <select>'s option list and the date picker's panel
        // follow the theme.
        new("Controls and chrome", "Browser-drawn chrome", ["--color-scheme"], Swatch: false),

        // ── Tier 1: the palette ────────────────────────────────────────────────
        // The ramps every semantic token above resolves to. Listed here because the
        // token EXPORT contains them — they are `:root` declarations and a design tool
        // reading the export needs them — and because a reader comparing a role against
        // the ramp it points at should not have to open the stylesheet to do it.
        //
        // A palette token is never remapped by theme, variant, colour-vision or
        // contrast, so unlike every group above, what the page reads here is the same
        // in every state.
        new("Palette", "White and black", [
            "--white", "--black"
        ]),
        // The colours an app sets. Every other palette token and every role is worked out from them.
        new("Palette", "Main colours", [
            "--base", "--brand", "--accent", "--info", "--go", "--warn", "--danger", "--secret", "--indigo"
        ]),
        // The pieces of the ramps' formulas, held as text. They mean something only inside a relative
        // colour, and an app does not set them.
        new("Palette", "How the ramps are worked out", [
            "--base-in", "--brand-in", "--accent-in", "--info-in", "--go-in", "--warn-in", "--danger-in", "--secret-in", "--indigo-in", "--lum", "--lift-50", "--lift-100", "--lift-200", "--lift-300", "--lift-400", "--lift-500",
            "--spare", "--sink-base", "--sink-600", "--sink-700", "--sink-800", "--sink-900", "--sink-950",
            "--vivid-600", "--vivid-700", "--vivid-800", "--vivid-900", "--vivid-950", "--ink"
        ], Swatch: false, Note: "Not for an app to set: each holds a piece of the formula that works a ramp out of a main colour."),
        new("Palette", "Slate (the neutral spine)", [
            "--slate-50", "--slate-100", "--slate-200", "--slate-300", "--slate-400",
            "--slate-500", "--slate-600", "--slate-700", "--slate-750", "--slate-800",
            "--slate-850", "--slate-900", "--slate-925", "--slate-950"
        ]),
        new("Palette", "Coral (the brand ramp)", [
            "--coral-50", "--coral-100", "--coral-200", "--coral-300", "--coral-400", "--coral-500", "--coral-600", "--coral-700", "--coral-800", "--coral-900", "--coral-950"
        ]),
        new("Palette", "Orbit (accent)", [
            "--orbit-50", "--orbit-100", "--orbit-200", "--orbit-300", "--orbit-400", "--orbit-500", "--orbit-600", "--orbit-700", "--orbit-800", "--orbit-900", "--orbit-950"
        ]),
        new("Palette", "Sky (information)", [
            "--sky-50", "--sky-100", "--sky-200", "--sky-300", "--sky-400", "--sky-500", "--sky-600", "--sky-700", "--sky-800", "--sky-900", "--sky-950"
        ]),
        new("Palette", "Navy (mark and illustration only)", [
            "--navy-50", "--navy-100", "--navy-200", "--navy-300", "--navy-400", "--navy-500",
            "--navy-600", "--navy-700", "--navy-800", "--navy-900", "--navy-950"
        ]),
        new("Palette", "Green (go)", [
            "--green-50", "--green-100", "--green-200", "--green-300", "--green-400", "--green-500", "--green-600", "--green-700", "--green-800", "--green-900", "--green-950"
        ]),
        new("Palette", "Amber (warn)", [
            "--amber-50", "--amber-100", "--amber-200", "--amber-300", "--amber-400", "--amber-500", "--amber-600", "--amber-700", "--amber-800", "--amber-900", "--amber-950"
        ]),
        new("Palette", "Crimson (danger)", [
            "--crimson-50", "--crimson-100", "--crimson-200", "--crimson-300", "--crimson-400", "--crimson-500", "--crimson-600", "--crimson-700", "--crimson-800", "--crimson-900", "--crimson-950"
        ]),
        new("Palette", "Violet (secret)", [
            "--violet-50", "--violet-100", "--violet-200", "--violet-300", "--violet-400", "--violet-500", "--violet-600", "--violet-700", "--violet-800", "--violet-900", "--violet-950"
        ]),
        new("Palette", "Cyan", [
            "--cyan-200", "--cyan-300", "--cyan-400", "--cyan-500", "--cyan-600", "--cyan-700",
            "--cyan-800", "--cyan-900"
        ]),
        new("Palette", "Orange", [
            "--orange-200", "--orange-300", "--orange-400", "--orange-500", "--orange-600",
            "--orange-700", "--orange-800", "--orange-900"
        ]),
        new("Palette", "Teal", [
            "--teal-200", "--teal-300", "--teal-400", "--teal-500", "--teal-600", "--teal-700",
            "--teal-800", "--teal-900"
        ]),
        new("Palette", "Indigo (inline code)", [
            "--indigo-50", "--indigo-100", "--indigo-200", "--indigo-300", "--indigo-400", "--indigo-500", "--indigo-600", "--indigo-700", "--indigo-800", "--indigo-900", "--indigo-950"
        ]),
    ];

    /// <summary>The groups of each section, in the order the page shows them.</summary>
    public static IReadOnlyList<(string Section, IReadOnlyList<TokenGroup> Groups)> BySection { get; } =
        [.. Sections.Select(s => (s, InSection(s)))];

    private static IReadOnlyList<TokenGroup> InSection(string section) =>
        [.. All.Where(g => g.Section == section)];

    /// <summary>Every token named on the page, in display order.</summary>
    public static IReadOnlyList<string> AllTokens { get; } =
        All.SelectMany(g => g.Tokens).ToList();
}
