using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Every size is in the unit that suits what it holds (<c>css-parts/CLAUDE.md</c>, "Units"): text
/// follows the root font size, and a box that holds text can grow with it.
/// </summary>
public class UnitsTests
{
    private static readonly Regex Px = new(@"(?<![\w.-])(\d*\.?\d+)px", RegexOptions.Compiled);

    private static List<(string Selector, string Property, string Value)> Declarations()
    {
        var css = Assets.StripComments(Assets.Css);
        var stack = new Stack<string>();
        var buffer = new System.Text.StringBuilder();
        var found = new List<(string, string, string)>();
        void Take()
        {
            var text = buffer.ToString().Trim();
            buffer.Clear();
            if (stack.Count == 0 || stack.Peek().StartsWith('@')) return;
            var colon = text.IndexOf(':', StringComparison.Ordinal);
            if (colon > 0) found.Add((Regex.Replace(stack.Peek(), @"\s+", " "), text[..colon].Trim(), text[(colon + 1)..].Trim()));
        }
        foreach (var c in css)
        {
            switch (c)
            {
                case '{': stack.Push(buffer.ToString().Trim()); buffer.Clear(); break;
                case '}': Take(); stack.Pop(); break;
                case ';': Take(); break;
                default: buffer.Append(c); break;
            }
        }
        return found;
    }

    [Fact]
    public void No_font_size_and_no_type_token_is_in_pixels()
    {
        // The one pixel in a type value is the floor of a text field on a coarse pointer, inside max().
        var offenders = Declarations()
            .Where(d => d.Property == "font-size" || Regex.IsMatch(d.Property, @"^--text-\d+$"))
            .Where(d => Px.IsMatch(d.Value))
            .Select(d => $"{d.Selector} {{ {d.Property}: {d.Value} }}")
            .ToList();

        Assert.True(offenders.Count == 0,
            "A font size is in rem, or in em where it is relative to its context, so a larger root size " +
            $"reaches it:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void No_line_height_is_in_pixels()
    {
        // A line of text is as tall as its text: em, round() of em, a unitless number, or rem for a line
        // that sits in a box sized in rem.
        var offenders = Declarations()
            .Where(d => d.Property is "line-height" or "--timeline-lead" || Regex.IsMatch(d.Property, @"line-height|-lead$"))
            .Where(d => !d.Value.Contains("em", StringComparison.Ordinal))
            .Where(d => Px.Matches(Regex.Replace(d.Value, @"round\([^;]*?, ?\d+px\)", "")).Any(m => m.Groups[1].Value != "0"))
            .Select(d => $"{d.Selector} {{ {d.Property}: {d.Value} }}")
            .Distinct()
            .ToList();

        Assert.True(offenders.Count == 0,
            $"A line height in pixels does not follow the text:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void The_field_floor_on_a_coarse_pointer_is_a_floor()
    {
        var token = Declarations().Single(d => d.Property == "--text-field-touch").Value;
        Assert.Equal("max(16px, 1rem)", token);
    }

    // A media query of the device, not of the text: a kiosk's pixel count, and the phone and portrait
    // tablet widths at which a dropdown becomes a bottom sheet for a thumb.
    private static readonly string[] DeviceQueries =
    [
        "(min-width: 1366px)", "(min-width: 1920px)", "(min-width: 2560px)", "(min-width: 3840px)",
        "(max-width: 767px)",
    ];

    [Fact]
    public void A_media_or_container_query_in_pixels_is_a_device_query()
    {
        var css = Assets.StripComments(Assets.Css);
        var offenders = Regex.Matches(css, @"@(?:media|container)[^{]*")
            .Select(m => Regex.Replace(m.Value, @"\s+", " ").Trim())
            .Where(q => Px.IsMatch(q))
            .Where(q => !DeviceQueries.Any(d => q == "@media " + d))
            .Distinct()
            .ToList();

        Assert.True(offenders.Count == 0,
            "A query decided by how much text fits is in rem, so the layout gives way sooner when the text " +
            "is larger. A query of the device goes on the list of device queries in this test, with the " +
            $"reason:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    private static readonly string[] DrawnMarks =
    [
        // A dot, a tick, a bar or a chevron drawn on a pseudo-element or an empty element. No text sits in it.
        ".bottombar--icons .bottombar-item[aria-current]:not([aria-current=\"false\"])::after",
        ".btn[aria-busy=\"true\"]::after",
        ".cal-day--marked::after",
        ".cal-now::before",
        ".card-resize::before",
        ".choice-tile:has(> input:checked)::after",
        ".count-badge:empty",
        ".form-check input[type=\"radio\"]:checked::after",
        ".form-combo-option[aria-selected=\"true\"]::after",
        ".form-select::picker-icon",
        ".inbox-item--unread .inbox-item-time::before",
        ".listbox [role=\"option\"][aria-selected=\"true\"]::after",
        ".menu-item[aria-current]:not([aria-current=\"false\"])::after",
        ".sticky-group-toggle::before",
        ".switch input[type=\"checkbox\"]::after",
        ".th-filter[data-filtered]::after",
        ".tree [aria-busy=\"true\"] > .tree-row > .tree-toggle::before, .table[role=\"treegrid\"] tr[aria-busy=\"true\"] > * > .tree-toggle::before",
        ".tree [aria-checked=\"mixed\"] > .tree-row > .tree-check::after",
        ".workflow-fork--decision::after",
        ":is(.btn-bare, .menu-item, .tab, button.chip, .page-link, :is(a, button).list-row, .segmented-option, .topbar-btn, .bottombar-item, .nav-link, .fab)[aria-busy=\"true\"] > i:first-of-type::after",
    ];

    private static readonly string[] DrawnGraphics =
    [
        // A dot, a swatch, a bar, a track, a meter, a sparkline or a separator: drawn in pixels, with no text in it.
        ".audio-wave-bars",
        ".bar-list-track",
        ".cal-event-dot",
        ".cal-now",
        ".chart-swatch",
        ".chart-swatch--line",
        "[data-chart-patterned] .chart-swatch--block",
        ".chart-tip-swatch",
        ".chat-feedback-sep",
        ".chat-typing > i",
        ".chip--sm .chip-dot",
        ".chip-dot",
        ".confidence-bars",
        ".confidence-bars > i:nth-child(1)",
        ".confidence-bars > i:nth-child(2)",
        ".confidence-bars > i:nth-child(3)",
        ".deck-dot",
        ".file-batch > .progress",
        ".file-item-main > .progress",
        ".form-check-skeleton > .skeleton:first-child",
        ".form-check-skeleton > .skeleton:not(:first-child)",
        ".graph-swatch",
        ".graph-swatch--group",
        ".health-dot",
        ".heatmap-cell",
        ".layout--responsive .sidebar .nav-status-dot",
        ".meter",
        ".meter--lg",
        ".meter--sm",
        ".nav-status-dot",
        ".progress",
        ".progress--route",
        ".selection-toolbar-sep",
        ".sheet-handle",
        ".sidebar.collapsed .nav-status-dot",
        ".sparkline",
        ".sparkline--lg",
        ".sparkline--sm",
        ".stack-bar",
        ".stack-bar--lg",
        ".stack-bar--sm",
        ".stack-bar-swatch",
        ".table td > .sparkline",
        ".voice-bars",
        ".voice-bars > i",
        ".voice-stage",
        ".workflow-decision > li > .meter",
    ];

    private static readonly string[] ControlGlyphs =
    [
        // A checkbox, a radio, a switch or a range track: the control's own drawing, not its label.
        ".form-check input[type=\"checkbox\"]",
        ".form-check input[type=\"radio\"]",
        ".form-range",
        ".form-range-box--vertical > .form-range",
        ".listbox",
        ".switch input[type=\"checkbox\"]",
        ".tree-check",
        // A round icon button inside another control: as tall as that control's text tier less a hairline gap,
        // in rem with it, and there is an icon in it and no text.
        ".chip--lg .chip-dismiss",
        ".chip-dismiss",
        ".search-clear",
        ".th-filter",
    ];

    private static readonly string[] Images =
    [
        // A logo and an illustration: an image has a size of its own.
        ".auth-brand img",
        ".bare-brand .brand-logo",
        ".brand-logo",
        ".state-art",
        ".state-art--lg",
        ".state-art--sm",
    ];

    private static readonly string[] Derived =
    [
        // A height computed from the line or the font (1lh, 1em), with pixels only as a hairline added to it.
        ".badge-ai--icon",
        ".empty-state--page.empty-state--pending > .spinner, .empty-state--page.empty-state--pending > .spinner--lg",
        ".empty-state--pending > .spinner, .empty-state--pending > .spinner--lg",
        ".spinner",
        ".spinner--lg",
        ".spinner--sm",
    ];

    private static readonly string[] Panels =
    [
        // A floating panel with a height of its own and a scroller inside, capped by the viewport.
        ".chat-flyover",
    ];

    [Fact]
    public void A_fixed_height_in_pixels_is_a_drawn_graphic_and_nothing_that_holds_text()
    {
        var allowed = DrawnMarks.Concat(DrawnGraphics).Concat(ControlGlyphs).Concat(Images).Concat(Derived).Concat(Panels)
            .ToHashSet(StringComparer.Ordinal);

        // A hairline is a pixel or less. Anything taller that holds text is a min-height in rem.
        var offenders = Declarations()
            .Where(d => d.Property is "height" or "block-size")
            .Where(d => Px.Matches(d.Value).Any(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) >= 2))
            .Where(d => !allowed.Contains(d.Selector))
            .Select(d => $"{d.Selector} {{ {d.Property}: {d.Value} }}")
            .Distinct()
            .ToList();

        Assert.True(offenders.Count == 0,
            "A box that holds text has a min-height or min-block-size in rem, so the text can grow. A drawn " +
            $"graphic goes on one of the lists in this test, with the reason:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    private static readonly string[] DrawnSizes =
    [
        // Fixed pixel sizes of a drawn graphic, by "selector|property": an avatar, an orb, an illustration, a
        // sparkline, a bar, a swatch, a mark inside a control, a dial or a page frame. None holds text. A
        // size that does hold text is rem, whichever property or custom property carries it.
        ".agent-avatar--2xl|--size",
        ".agent-avatar--hero|--size",
        ".agent-avatar--lg|--size",
        ".agent-avatar--sm|--size",
        ".agent-avatar--xl|--size",
        ".agent-avatar--xs|--size",
        ".agent-avatar|--size",
        ".audio-wave-bars|height",
        ".auth-brand img|height",
        ".auth-brand img|width",
        ".avatar-presence:has(> .avatar--lg)|--presence-size",
        ".bare-brand .brand-logo|height",
        ".bare-brand .brand-logo|width",
        ".bottombar--icons .bottombar-item[aria-current]:not([aria-current=\"false\"])::after|width",
        ".bottombar-item|min-width",
        ".bottombar-meter|flex",
        ".brand-logo|height",
        ".brand-logo|width",
        ".cal-resize::after|inline-size",
        ".chart-swatch--line|width",
        "[data-chart-patterned] .chart-swatch--block|height",
        "[data-chart-patterned] .chart-swatch--block|width",
        ".chat-feedback-sep|block-size",
        ".chat-message--agent > .agent-avatar|--size",
        ".choice-tile:has(> input:checked)::after|block-size",
        ".choice-tile:has(> input:checked)::after|inline-size",
        ".confidence-bars > i:nth-child(3)|block-size",
        ".confidence-bars|block-size",
        ".deck-dot[aria-current]:not([aria-current=\"false\"])|width",
        ".empty-state--page.empty-state--pending > .spinner, .empty-state--page.empty-state--pending > .spinner--lg|height",
        ".empty-state--page.empty-state--pending > .spinner, .empty-state--page.empty-state--pending > .spinner--lg|width",
        ".empty-state--pending > .spinner, .empty-state--pending > .spinner--lg|height",
        ".empty-state--pending > .spinner, .empty-state--pending > .spinner--lg|width",
        ".form-check input[type=\"checkbox\"]|height",
        ".form-check input[type=\"checkbox\"]|width",
        ".form-check input[type=\"radio\"]|height",
        ".form-check input[type=\"radio\"]|width",
        ".form-check-skeleton > .skeleton:first-child|block-size",
        ".form-check-skeleton > .skeleton:first-child|inline-size",
        ".form-check-skeleton > .skeleton:not(:first-child)|block-size",
        ".form-color-picker|--picker-area",
        ".form-combo-option::before|height",
        ".form-combo-option::before|width",
        ".form-combo-option[aria-selected=\"true\"]::after|height",
        ".form-combo-option[aria-selected=\"true\"]::after|width",
        ".form-range-box--vertical > .form-range|block-size",
        ".gauge--lg|--gauge-width",
        ".gauge|--gauge-width",
        ".graph-line|width",
        ".graph-swatch--group|width",
        ".heatmap--lg|--heatmap-cell",
        ".heatmap-cell|block-size",
        ".heatmap-cell|inline-size",
        ".heatmap-legend|--heatmap-cell",
        ".heatmap|--heatmap-cell",
        ".heatmap-plot|--heatmap-cell",
        ".heatmap-plot:has(> .heatmap--lg)|--heatmap-cell",
        ".link-preview > img|width",
        ".listbox [role=\"option\"][aria-selected=\"true\"]::after|height",
        ".listbox [role=\"option\"][aria-selected=\"true\"]::after|width",
        ".menu-item[aria-current]:not([aria-current=\"false\"])::after|height",
        ".menu-item[aria-current]:not([aria-current=\"false\"])::after|width",
        ".meter--lg|height",
        ".mochi--lg|--size",
        ".mochi--md|--size",
        ".mochi--sm|--size",
        ".mochi--xl|--size",
        ".mochi-host--room:has(> .mochi--lg)|--size",
        ".mochi-host--room:has(> .mochi--md)|--size",
        ".mochi-host--room:has(> .mochi--sm)|--size",
        ".mochi-host--room:has(> .mochi--xl)|--size",
        ".mochi-host--room|--size",
        ".mochi|--size",
        ".orb--hero|--orb-size",
        ".orb--lg|--orb-size",
        ".orb--md|--orb-size",
        ".orb--sm|--orb-size",
        ".orb--xl|--orb-size",
        ".orb--xs|--orb-size",
        ".orb|--orb-size",
        ".pdf-frame|--pdf-height",
        ".selection-toolbar-sep|block-size",
        ".sheet-handle|width",
        ".skeleton-avatar|--skeleton-size",
        ".skeleton-badge|--skeleton-height",
        ".skeleton-circle|--skeleton-size",
        ".skeleton-text|--skeleton-height",
        ".skeleton-title|--skeleton-height",
        ".sparkline--lg|height",
        ".sparkline--sm|height",
        ".sparkline|height",
        ".spinner--lg|height",
        ".spinner--lg|width",
        ".stack-bar--lg|height",
        ".state-art--lg|height",
        ".state-art--lg|width",
        ".state-art--sm|height",
        ".state-art--sm|width",
        ".state-art|height",
        ".state-art|width",
        ".switch input[type=\"checkbox\"]::after|height",
        ".switch input[type=\"checkbox\"]::after|width",
        ".switch input[type=\"checkbox\"]|height",
        ".switch input[type=\"checkbox\"]|width",
        ".table td > .sparkline|height",
        ".table td > .sparkline|width",
        ".tree-check|height",
        ".tree-check|width",
        ".voice-bars|block-size",
        ".voice-stage|block-size",
        ".voice-stage|inline-size",
        ".workflow-fork--decision::after|block-size",
        ".workflow-fork--decision::after|inline-size",
        // Half of what is left of a row beside the switch's track, which is drawn.
        ".switch:has(> .choice-text)|--choice-shift",
        // The least a target may be, whatever the text size.
        ".topbar > .topbar-btn:not(.topbar-btn--start)|min-width",
        ":root|--choice-size",
        ":root|--tick-size",
        ":root|--touch-target",
    ];

    [Fact]
    public void A_size_in_pixels_through_any_property_is_a_drawn_graphic_and_nothing_that_holds_text()
    {
        var excluded = new Regex(@"radius|shadow|border|outline|space|padding|margin|gap|inset|translate|transform|background|clip|mask|stroke|filter|scroll-|^(top|left|right|bottom)$|letter|text-indent|rotate|perspective|offset|blur|glow|ring|-pad|-gap|leader|dot|swatch|thumb|track|wire|curve|comet|slot|^--(drag|look|py|px|br-|fr-|bl-|fl-|m-|e-|a-|finger|clip|pivot|lean|prot|safe|spectrum|sticky|page-sticky|page-reach|toolbar-sticky|table-sticky|strip|toast-swipe|resize|cal-edge|cal-day-min|workflow-lead|workflow-stream|carousel-peek)", RegexOptions.Compiled);
        var floor = new Regex(@"^max\(\d+px, [\d.]+rem\)$", RegexOptions.Compiled);

        var found = Declarations()
            .Where(d => !excluded.IsMatch(d.Property))
            .Where(d => !floor.IsMatch(d.Value))
            .Where(d => Px.Matches(Regex.Replace(d.Value, @"100(?:vw|dvh)[^)]*\)?", "")).Any(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) >= 12))
            .ToList();
        var open = Exemptions.Apply(nameof(DrawnSizes), found.Select(d => d.Selector + "|" + d.Property), DrawnSizes);
        var offenders = found.Where(d => open.Contains(d.Selector + "|" + d.Property))
            .Select(d => $"{d.Selector} {{ {d.Property}: {d.Value} }}")
            .Distinct()
            .ToList();

        Assert.True(offenders.Count == 0,
            "A width, height or size that holds text is in rem, as a property or as a custom property. A drawn " +
            $"graphic goes on DrawnSizes, with the reason:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void Every_listed_fixed_height_is_still_in_the_stylesheet()
    {
        var present = Declarations()
            .Where(d => d.Property is "height" or "block-size")
            .Select(d => d.Selector)
            .ToHashSet(StringComparer.Ordinal);
        var stale = DrawnMarks.Concat(DrawnGraphics).Concat(ControlGlyphs).Concat(Images).Concat(Derived).Concat(Panels)
            .Where(s => !present.Contains(s))
            .ToList();

        Assert.True(stale.Count == 0, $"Remove from the lists:{Environment.NewLine}{string.Join(Environment.NewLine, stale)}");
    }

    [Fact]
    public void Code_beside_text_keeps_the_x_height_of_the_text()
    {
        var code = Declarations().Single(d => d.Selector == "code" && d.Property == "font-size-adjust");
        Assert.Equal("0.52", code.Value);
        Assert.Contains(Declarations(), d => d.Selector == "pre code" && d.Property == "font-size-adjust" && d.Value == "none");
    }

    /// <summary>
    /// Monospace set in a block of its own: a code block, a pane of output, a diff, a field of code. Its
    /// columns are the font's own and nothing sits beside it in a sentence.
    /// </summary>
    [Fact]
    public void Every_monospace_part_that_sits_beside_text_carries_the_same_x_height()
    {
        var rules = Declarations()
            .GroupBy(d => d.Selector)
            .Where(g => g.Any(d => d.Property == "font-family" && d.Value == "var(--font-mono)"))
            .ToList();
        Assert.NotEmpty(rules);

        var block = new Regex(@"(^|[\s>,])(pre|textarea|input|\.code-block|\.form-code|\.output|\.diff|\.md-editor|\.editor-body|\.ql-editor|\.test-case-detail)\b|\.output-|\.diff-|\.test-time|\.test-caret|\.workflow|\.chat-code", RegexOptions.Compiled);
        var missing = rules
            .Where(g => !block.IsMatch(g.Key))
            .Where(g => !g.Key.EndsWith(" code", StringComparison.Ordinal))
            .Where(g => !g.Any(d => d.Property == "font-size-adjust" && (d.Value == "0.52" || d.Value == "none")))
            .Select(g => g.Key)
            .ToList();

        Assert.True(missing.Count == 0,
            "A monospace part beside running text carries `font-size-adjust: 0.52`, so it keeps the text's x-height. " +
            $"Monospace in a block of its own is told apart by the guard's list of blocks:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    [Theory]
    [InlineData(".text-mono")]
    [InlineData(".kbd")]
    [InlineData(".badge--mono")]
    [InlineData(".kv--mono .v")]
    [InlineData(".agent-tool-name")]
    [InlineData(".topbar-version")]
    public void Every_monospace_part_set_beside_text_carries_the_same_x_height(string selector)
    {
        // `.text-code` is a display of code, a line of its own, and is covered by the derived guard above.
        Assert.Contains(Declarations(), d => d.Selector == selector && d.Property == "font-size-adjust" && d.Value == "0.52");
    }
}
