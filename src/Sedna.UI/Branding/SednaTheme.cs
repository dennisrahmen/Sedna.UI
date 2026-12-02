namespace Sedna.UI;

/// <summary>
/// A named theme — one palette, reachable at <c>[data-theme="&lt;name&gt;"]</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>One palette, not one per variant.</b> Tier 1 is invariant across variant by design:
/// <c>docs/BRANDING.md</c> §4.1 says a ramp step is "not remapped by variant, colour-vision or
/// contrast — a ramp step is a colour, not a decision", and
/// <c>TokenTierTests.The_palette_is_declared_once_and_never_remapped_by_a_variant</c> enforces
/// it. The dark/light difference lives in tier 2, where the semantic roles are, and that ships
/// in the stylesheet.
/// </para>
/// <para>
/// This type briefly took a palette per variant. Every correct call passed the same object
/// twice and the emitter read only one of them — an API whose right use is a duplicated
/// argument and whose wrong use is silent. What the requirement "every theme has a light and a
/// dark variant" actually means is that a theme's palette must supply every step the semantic
/// tier reaches for in <em>either</em> variant, and that is checkable:
/// <c>SednaThemeTests.A_theme_palette_covers_every_step_both_variants_reference</c> reads the
/// shipped light and dark blocks and asserts it. A theme that only chose dark-suitable anchors
/// fails there, which is the failure worth catching.
/// </para>
/// </remarks>
public sealed class SednaTheme
{
    /// <summary>The theme name, matched against <c>data-theme</c>.</summary>
    public string Name { get; }

    /// <summary>The ramps this theme supplies. Used by both variants.</summary>
    public SednaPalette Palette { get; }

    /// <summary>
    /// Semantic roles this theme sets in its dark variant, by token name — for a brand whose
    /// surfaces a ramp cannot express: <c>["--card-bg"] = "var(--navy-950)"</c>.
    /// </summary>
    /// <remarks>
    /// A value is a ramp step, <c>var(--&lt;ramp&gt;-&lt;step&gt;)</c>, or a hex colour. They are
    /// written after the stylesheet's own blocks and outrank them, except where the reader's own
    /// settings decide: in forced colours, and in high contrast — <c>data-contrast="more"</c>, or the
    /// system's <c>prefers-contrast: more</c> unless the app sets <c>data-contrast="off"</c> — whose
    /// roles stay the library's. A role moved here still has
    /// to clear the contrast its text or edge needs; the library measures only its own.
    /// </remarks>
    /// <exception cref="ArgumentException">A name is not a custom property, or a value is neither form.</exception>
    public IReadOnlyDictionary<string, string> DarkRoles
    {
        get => _darkRoles;
        init => _darkRoles = Validated(value, nameof(DarkRoles));
    }

    /// <summary>The same for the light variant.</summary>
    /// <exception cref="ArgumentException">A name is not a custom property, or a value is neither form.</exception>
    public IReadOnlyDictionary<string, string> LightRoles
    {
        get => _lightRoles;
        init => _lightRoles = Validated(value, nameof(LightRoles));
    }

    private readonly IReadOnlyDictionary<string, string> _darkRoles = new Dictionary<string, string>();
    private readonly IReadOnlyDictionary<string, string> _lightRoles = new Dictionary<string, string>();

    // Written into a <style> element, so a name and a value are held to the two shapes a role
    // can take and nothing that could end the declaration, the rule or the element.
    private static IReadOnlyDictionary<string, string> Validated(IReadOnlyDictionary<string, string>? roles, string parameter)
    {
        ArgumentNullException.ThrowIfNull(roles, parameter);
        foreach (var (name, value) in roles)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^--[a-z][a-z0-9-]*$"))
                throw new ArgumentException($"\"{name}\" is not a token name such as --card-bg.", parameter);
            if (!System.Text.RegularExpressions.Regex.IsMatch(value, "^(#[0-9A-Fa-f]{3,8}|var\\(--[a-z][a-z0-9-]*\\))$"))
                throw new ArgumentException(
                    $"{name}: \"{value}\" is neither a hex colour nor a ramp step such as var(--navy-950).", parameter);
        }
        return new Dictionary<string, string>(roles, StringComparer.Ordinal);
    }

    /// <summary>Builds a theme.</summary>
    /// <param name="name">The theme name, matched against <c>data-theme</c>.</param>
    /// <param name="palette">The ramps, used by both variants.</param>
    public SednaTheme(string name, SednaPalette palette)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        // Written into a selector inside a <style> block ([data-theme="…"]), so only what a
        // theme name needs: letters, digits, '-' and '_'. Anything else could end the
        // attribute selector, the rule or the style element.
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z0-9_-]+$"))
            throw new ArgumentException(
                $"A theme name may hold only letters, digits, '-' and '_'; \"{name}\" does not.", nameof(name));
        Name = name;
        Palette = palette ?? throw new ArgumentNullException(nameof(palette));
    }

    /// <summary>
    /// The built-in theme, built from the literal values in <c>00-palette.css</c>.
    /// </summary>
    /// <remarks>
    /// These values are retyped here rather than read from the CSS part at run time: the part
    /// file lives under <c>css-parts/</c>, which is not a shipped asset — a consuming app's
    /// restored package does not have it on disk, so a branding service that needs to work in
    /// that app cannot depend on reading it. C# is the single source instead, and
    /// <c>SednaThemeTests.Sedna_matches_the_shipped_palette</c> parses <c>00-palette.css</c> at
    /// test time and asserts every step here agrees with it byte-for-byte, so the two cannot
    /// silently drift apart.
    /// </remarks>
    public static SednaTheme Sedna { get; } = BuildSedna();

    private static SednaTheme BuildSedna()
    {
        var palette = new SednaPalette(
            slate: new SednaRamp(SednaSlate.Steps),
            coral: Ramp(
                (50, "#fff4f1"), (100, "#ffe9e3"), (200, "#ffd1c5"), (300, "#ffb4a0"),
                (400, "#ff8f74"), (500, "#ff6b4a"), (600, "#d73f1a"), (700, "#be2e06"),
                (800, "#a22000"), (900, "#7b1403"), (950, "#580000")),
            orbit: Ramp(
                (50, "#eff8ff"), (100, "#e0f1ff"), (200, "#bde3ff"), (300, "#90d2ff"),
                (400, "#59c3ff"), (500, "#3aa8e2"), (600, "#158fc6"), (700, "#0077a5"),
                (800, "#005e82"), (900, "#004661"), (950, "#002c3f")),
            navy: Ramp(
                (50, "#f4f7fc"), (100, "#e9eff9"), (200, "#d4def0"), (300, "#bacae7"),
                (400, "#9db4dd"), (500, "#809dd2"), (600, "#6484c2"), (700, "#4b6cab"),
                (800, "#35548f"), (900, "#17346e"), (950, "#0e2450")),
            green: Ramp(
                (200, "#a2f4b6"), (300, "#75e594"), (400, "#44d272"), (500, "#22c55e"),
                (600, "#00a043"), (700, "#008433"), (800, "#006924"), (900, "#004e16")),
            amber: Ramp(
                (200, "#ffd5a2"), (300, "#feba61"), (400, "#f09f24"), (500, "#f59e0b"),
                (600, "#b87300"), (700, "#995e00"), (800, "#7a4900"), (900, "#5d3400")),
            crimson: Ramp(
                (200, "#ffceda"), (300, "#ffafc4"), (400, "#ff87ab"), (500, "#f44588"),
                (600, "#d92b73"), (700, "#c72268"), (800, "#a60653"), (900, "#80003d")),
            violet: Ramp(
                (200, "#ded7ff"), (300, "#cbbfff"), (400, "#b6a2ff"), (500, "#a283ff"),
                (600, "#8e61f7"), (700, "#754bd3"), (800, "#5d37ad"), (900, "#452685")),
            cyan: Ramp(
                (200, "#9cecfc"), (300, "#6adcf1"), (400, "#22d3ee"), (500, "#00b0c8"),
                (600, "#0096aa"), (700, "#007b8d"), (800, "#00616f"), (900, "#004853")),
            orange: Ramp(
                (200, "#ffd4ae"), (300, "#feb979"), (400, "#f59e4b"), (500, "#da852e"),
                (600, "#bf6e10"), (700, "#a15800"), (800, "#814400"), (900, "#623000")),
            teal: Ramp(
                (200, "#a5eee1"), (300, "#79dfcf"), (400, "#47cbb9"), (500, "#14b8a6"),
                (600, "#009a8b"), (700, "#007f72"), (800, "#00645a"), (900, "#004b42")),
            indigo: Ramp(
                (200, "#d4dbff"), (300, "#bbc5ff"), (400, "#9fabff"), (500, "#8590fd"),
                (600, "#6f79e0"), (700, "#5a61bf"), (800, "#464b9b"), (900, "#323777")));

        return new SednaTheme("sedna", palette);
    }

    private static SednaRamp Ramp(params (int Step, string Hex)[] entries) =>
        new(entries.ToDictionary(e => e.Step, e => e.Hex));

    /// <summary>
    /// A demo theme with a green brand over a forest-floor base — proof that a theme is data,
    /// not a re-derivation, and that the brand and the base move together.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Ramp slots keep their names.</b> The twelve slots are ramp identities the semantic
    /// tier references by name — <c>--brand</c> always resolves to <c>var(--coral-600)</c> — so
    /// a theme changes the <i>colours</i> a slot holds, never the slot's name. Forest's
    /// <c>coral</c> ramp is green; that is the theme working as designed, not a bug.
    /// </para>
    /// <para>
    /// <b>Why <c>go</c> moves (docs/BRANDING.md §3.3).</b> A brand hue within ~15° of a
    /// semantic family must move that family. Forest's green brand anchor and Sedna's own
    /// <c>green</c> ramp (the <c>go</c> family) measure 0.53° apart at their closest referenced
    /// steps — the same colour twice over — so <c>go</c> is regenerated from a teal-cyan anchor
    /// instead, 44.88° from the brand at its closest referenced step and no closer than 36.94°
    /// to any other family. Every slot other than <c>coral</c>, <c>green</c> and <c>slate</c>
    /// is Sedna's own ramp, unchanged.
    /// See <c>SednaThemeCollisionTests</c> for the measurement this asserts on every build.
    /// </para>
    /// <para>
    /// <b>The base moves with it.</b> <c>slate</c> is a generated forest floor, not Sedna's
    /// blue-tinted greys, so every surface role follows: <c>--bg</c>, <c>--bg-elevated</c>,
    /// <c>--bg-hover</c>, <c>--card-bg</c>, <c>--sidebar-bg</c>, <c>--surface-app</c>,
    /// <c>--surface-chrome</c>, <c>--surface-content</c>, all three
    /// <c>--surface-raised-*</c> levels, the three border roles and the three text roles.
    /// A theme that recoloured its buttons and kept Deep Space behind them was showing a
    /// reader the smaller half of what theming reaches.
    /// </para>
    /// </remarks>
    public static SednaTheme Forest { get; } = BuildForest();

    private static SednaTheme BuildForest()
    {
        var sedna = Sedna.Palette;
        var palette = new SednaPalette(
            // the base: a forest floor. Step 900 is --bg in the dark variant, and the light
            // variant is derived from the same ramp by 02-theme-light.css, so one call settles
            // both. Deliberately a tinted neutral rather than a grey: the chroma an anchor
            // carries scales the whole ramp, so this is a green that stays green from the
            // canvas up to the off-white at the light end, warming toward yellow-green as it
            // lightens — bark and lichen rather than Sedna's blue-tinted greys.
            slate: SednaRamp.Surface("#101b0d"),
            // the brand: a forest green. Its 600 step — what --brand resolves to — is
            // contrast-solved against white rather than read off the shared lightness curve;
            // see BrandTextContrastFloor for why and by how much.
            coral: SednaRamp.FromAnchor("#16a34a", 500,
                contrastSolvedStep: new ContrastSolvedStep(600, OnSolidWhite, BrandTextContrastFloor)),
            orbit: sedna.Orbit,
            navy: sedna.Navy,
            green: SednaRamp.FromAnchor("#0a8c8c", 500, SupportSteps), // go, moved off the brand hue
            amber: sedna.Amber,
            crimson: sedna.Crimson,
            violet: sedna.Violet,
            cyan: sedna.Cyan,
            orange: sedna.Orange,
            teal: sedna.Teal,
            indigo: sedna.Indigo);

        return new SednaTheme("forest", palette);
    }

    /// <summary>
    /// A demo theme with a blue brand at roughly the pre-rebrand <c>#2563eb</c> — proof the
    /// architecture can reproduce the old appearance from data rather than a hand-written
    /// stylesheet.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Ramp slots keep their names</b> — see <see cref="Forest"/>'s remarks. Cobalt's
    /// <c>coral</c> ramp is blue; the slot is still called <c>coral</c>.
    /// </para>
    /// <para>
    /// <b>Why <c>orbit</c> moves (docs/BRANDING.md §3.3).</b> Comparing only the raw anchor's
    /// hue against Sedna's own Orbit Blue suggests plenty of room (~26–28°) — but that check
    /// is the assumption this class does not make. <see cref="SednaRamp.FromAnchor"/> clamps
    /// out-of-gamut steps into sRGB, and clamping does not preserve hue: measured across every
    /// step either family's tokens actually reference, the generated brand ramp's lightest
    /// steps drift toward Orbit Blue's hue and the two close to 4.96° apart — the same blue
    /// twice over, which is also the exact defect the pre-rebrand palette had (<c>--brand</c>
    /// and <c>--info-solid</c> were both <c>#2563eb</c>-adjacent). <c>orbit</c> — which carries
    /// both <c>--accent</c> and <c>--info-*</c> — is therefore regenerated from a teal-cyan
    /// anchor instead, 36.42° from the brand at its closest referenced step and no closer than
    /// 54.75° to any other family.
    /// See <c>SednaThemeCollisionTests</c> for the measurement this asserts on every build.
    /// </para>
    /// <para>
    /// <b>Why <c>indigo</c> moves.</b> The brand is <c>--viz-1</c>, the first series colour, and
    /// in the light variant it sat at indigo-600's lightness 14° from its hue — series 1 and
    /// series 6 read as one colour (OKLab ΔE 10.0). No hue near blue clears it, so indigo is
    /// regenerated at an orchid 315°, which also colours inline code in this theme.
    /// <c>SeriesSeparationTests</c> measures it. Every other slot is Sedna's own ramp, unchanged.
    /// </para>
    /// </remarks>
    public static SednaTheme Cobalt { get; } = BuildCobalt();

    private static SednaTheme BuildCobalt()
    {
        var sedna = Sedna.Palette;
        var palette = new SednaPalette(
            slate: sedna.Slate,
            // the brand: the pre-rebrand blue. Its 600 step is contrast-solved against white
            // for the same reason as Forest's — see BrandTextContrastFloor.
            coral: SednaRamp.FromAnchor("#2563eb", 500,
                contrastSolvedStep: new ContrastSolvedStep(600, OnSolidWhite, BrandTextContrastFloor)),
            orbit: SednaRamp.FromAnchor("#0ea5b7", 400), // accent/info, moved off the brand hue
            navy: sedna.Navy,
            green: sedna.Green,
            amber: sedna.Amber,
            crimson: sedna.Crimson,
            violet: sedna.Violet,
            cyan: sedna.Cyan,
            orange: sedna.Orange,
            teal: sedna.Teal,
            indigo: SednaRamp.FromAnchor("#c47ee2", 500, SupportSteps)); // series 6 and inline code, moved off the brand hue

        return new SednaTheme("cobalt", palette);
    }

    /// <summary>
    /// A demo theme that moves the <b>base</b> rather than the brand: a neutral graphite canvas
    /// under Sedna's own Sedna Red.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="Forest"/> moves its brand and its base together; this one moves the base
    /// alone, so the switch shows what a base change is on its own — Sedna Red exactly where it
    /// is, over a neutral graphite canvas. <see cref="Cobalt"/> is the remaining case, a brand
    /// move with Sedna's own base. The base is a ramp like any other and was always themeable in
    /// principle; what was missing was a way to generate one, because
    /// <see cref="SednaRamp.FromAnchor"/>'s curve is fit to brand hues and puts step 900 at more
    /// than half lightness. <see cref="SednaRamp.Surface"/> is that way, and these two themes are
    /// the proof it works end to end.
    /// </para>
    /// <para>
    /// The elevation ladder follows automatically. <c>--surface-raised-1/-2/-3</c> resolve
    /// through <c>--card-bg</c>, <c>--slate-750</c> and <c>--slate-700</c>, so a card inside a
    /// card inside a card is graphite here and Deep Space in Sedna, with no rule to change.
    /// </para>
    /// </remarks>
    public static SednaTheme Graphite { get; } = BuildGraphite();

    private static SednaTheme BuildGraphite()
    {
        var sedna = Sedna.Palette;
        var palette = new SednaPalette(
            // The canvas an app wants, at step 900. Near-neutral: what little chroma it carries
            // scales the whole ramp, so this is a grey that stays grey at every step rather
            // than a blue that fades.
            slate: SednaRamp.Surface("#18181b"),
            coral: sedna.Coral,
            orbit: sedna.Orbit,
            navy: sedna.Navy,
            green: sedna.Green,
            amber: sedna.Amber,
            crimson: sedna.Crimson,
            violet: sedna.Violet,
            cyan: sedna.Cyan,
            orange: sedna.Orange,
            teal: sedna.Teal,
            indigo: sedna.Indigo);

        return new SednaTheme("graphite", palette);
    }

    /// <summary>The eight steps a support ramp (green, amber, … ) covers — see <c>docs/BRANDING.md</c> §2.6.</summary>
    private static readonly IReadOnlyList<int> SupportSteps = [200, 300, 400, 500, 600, 700, 800, 900];

    /// <summary>What <c>--on-solid</c> always resolves to, in every theme — see <c>01-tokens.css</c>.</summary>
    private const string OnSolidWhite = "#ffffff";

    /// <summary>
    /// The white-text contrast floor a generated theme's brand step (<c>coral-600</c>, what
    /// <c>--brand</c> resolves to) is solved for — WCAG AA's 4.5:1 floor for
    /// <c>--on-solid</c> on <c>.btn--brand.btn--solid</c>, plus a margin.
    /// </summary>
    /// <remarks>
    /// 4.5 is a cliff, not a plateau, and Sedna's own hand-solved <c>coral-600</c> sits at 4.55
    /// (<c>docs/BRANDING.md</c> §3.1) — a margin of 0.05, which the manual does not describe as
    /// comfortable. This solves for 0.1 above the floor instead: enough that 8-bit sRGB rounding
    /// of the solved lightness and chroma, or a future change to the solver's own precision,
    /// cannot tip a passing result back under 4.5, while barely darkening past what AA actually
    /// requires.
    /// </remarks>
    private const double BrandTextContrastFloor = 4.6;
}
