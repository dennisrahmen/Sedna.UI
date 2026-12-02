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
            .Where(q => !DeviceQueries.Any(d => q.EndsWith(d, StringComparison.Ordinal)))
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
        ".bottombar--icons .bottombar-item.active::after, .bottombar--icons .bottombar-item[aria-current=\"page\"]::after",
        ".btn[aria-busy=\"true\"]::after",
        ".cal-day--marked::after",
        ".cal-now::before",
        ".card-resize::before",
        ".choice-tile:has(> input:checked)::after",
        ".count-badge:empty",
        ".form-check input[type=\"radio\"]:checked::after",
        ".form-combo-option::before",
        ".form-combo-option[aria-selected=\"true\"]::after",
        ".form-select::picker-icon",
        ".inbox-item--unread .inbox-item-time::before",
        ".listbox [role=\"option\"][aria-selected=\"true\"]::after",
        ".menu-item[aria-current]:not([aria-current=\"false\"])::after",
        ".sticky-group-toggle::before",
        ".switch input[type=\"checkbox\"]::after",
        ".th-filter--active::after",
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
        ".chart-tip-swatch",
        ".chat-feedback-sep",
        ".chat-typing > i",
        ".chip--lg .chip-dot",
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
}
