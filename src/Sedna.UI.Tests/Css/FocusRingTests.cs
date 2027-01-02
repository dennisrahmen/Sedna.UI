using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// There is one focus ring: an outline from the ring tokens, given to every element by one rule. An outline
/// is painted in forced colours, follows the corner of its box and never fights the shadow a control already
/// casts, so no control restates it for any of the three.
/// </summary>
public class FocusRingTests
{
    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);

    private static List<(string Selector, string Body)> Rules() =>
        [.. Rule.Matches(Assets.StripComments(Assets.Css))
            .Select(m => (Assets.Squash(m.Groups["selector"].Value), Assets.Squash(m.Groups["body"].Value)))];

    [Fact]
    public void Every_element_rings_from_one_rule()
    {
        var shared = Rules().Single(r => r.Selector == ":focus-visible");
        Assert.Contains("outline: var(--focus-ring-width) solid var(--focus-ring)", shared.Body, StringComparison.Ordinal);
        Assert.Contains("outline-offset: var(--focus-ring-offset)", shared.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void No_focus_ring_is_a_shadow()
    {
        var offenders = Rules()
            .Where(r => Regex.IsMatch(r.Body, @"box-shadow\s*:[^;]*var\(--(?:focus|field)-ring\)"))
            .Select(r => r.Selector).ToList();
        Assert.True(offenders.Count == 0,
            "Forced colours paint no shadow, and a shadow ring replaces the one the control casts. Draw the ring as an outline:\n  "
            + string.Join("\n  ", offenders));
    }

    [Fact]
    public void Every_ring_takes_its_width_from_the_token()
    {
        var offenders = Rules()
            .Where(r => Regex.IsMatch(r.Body, @"outline\s*:[^;]*var\(--(?:focus|field)-ring\)")
                        && !r.Body.Contains("outline: var(--focus-ring-width) solid", StringComparison.Ordinal))
            .Select(r => r.Selector).ToList();
        Assert.True(offenders.Count == 0, "A ring is --focus-ring-width wide and solid:\n  " + string.Join("\n  ", offenders));
    }

    /// <summary>Where a rule takes an outline away, the rule that shows the focus instead.</summary>
    private static readonly Dictionary<string, string> RungInstead = new(StringComparer.Ordinal)
    {
        // The pointer, and a region that only a script focuses.
        [":focus:not(:focus-visible)"] = ":focus-visible",
        ["[tabindex=\"-1\"]:not(a, area, button, input, select, textarea, summary, [contenteditable], [role]):focus-visible"] = ":focus-visible",
        // A box that is no control, and whatever a press or the script after it focused.
        ["[tabindex=\"-1\"]:is([role=\"alert\"], [role=\"alertdialog\"], [role=\"banner\"], [role=\"complementary\"], [role=\"contentinfo\"], [role=\"dialog\"], [role=\"document\"], [role=\"form\"], [role=\"group\"], [role=\"heading\"], [role=\"log\"], [role=\"main\"], [role=\"navigation\"], [role=\"note\"], [role=\"region\"], [role=\"search\"], [role=\"status\"], [role=\"tabpanel\"]):focus-visible, dialog:focus-visible, [popover]:not([tabindex]):focus-visible"] = ":focus-visible",
        // The box round the input rings.
        [".search-input"] = ".search-input:focus",
        [".editor-body [contenteditable]:focus, .editor-body[contenteditable]:focus"] = ".editor:focus-within",
        [".editor .ql-editor"] = ".editor:focus-within",
        [".form-code-input"] = ".form-code:has(> .form-code-input:focus)",
        [".input-group .form-input:focus, .input-group .form-select:focus"] = ".input-group:has(:is(input, textarea, select, .form-input, .form-select):focus)",
        [".chat-composer--prompt .chat-composer-row > .form-input, .chat-composer--prompt .chat-composer-row > .form-input:focus, .chat-composer--prompt .chat-composer-row > .ghost-field > .form-input, .chat-composer--prompt .chat-composer-row > .ghost-field > .form-input:focus"]
            = ".chat-composer--prompt:has(:is(input, textarea, [contenteditable]):focus)",
        [".form-combo-input"] = ".form-combo-box:focus-within",
        // The row the link covers rings.
        [".tr-clickable .tr-title:focus-visible"] = ".tr-clickable:has(.tr-title:focus-visible)",
        // A part of the control rings.
        [".form-section--box > summary:focus-visible"] = ".form-section--box > summary:focus-visible > .form-section-legend",
        [".card-resize:focus-visible"] = ".card-resize:focus-visible::before",
        [".form-range:focus-visible"] = ".form-range:focus-visible::-webkit-slider-thumb",
        [".chart:focus"] = ".chart:focus-visible:not([data-chart-pointer])::after",
        [".graph:focus"] = ".graph:focus-visible:not([data-graph-pointer])::after",
        ["[role=\"treeitem\"][data-dropzone-over]"] = ".tree [role=\"treeitem\"]:focus-visible > .tree-row",
        ["[role=\"treeitem\"][data-drag-axis=\"into\"][data-drop-over]"] = ".tree [role=\"treeitem\"]:focus-visible > .tree-row",
        [".tree [role=\"treeitem\"]"] = ".tree [role=\"treeitem\"]:focus-visible > .tree-row",
        [".gallery > *:has(.media-frame):focus-visible"] = ".gallery > *:focus-visible .media-frame",
        [".file-tile-open:focus-visible"] = ".file-tile:has(.file-tile-open:focus-visible), .file-tile:focus-visible",
        [":is(a, button).inbox-item-title:focus-visible"] = ".inbox-item:has(.inbox-item-title:focus-visible)",
        // Not a focus outline: the outline that marks a drop target, and a selected row's in forced colours.
        [".cal-day[data-drop-state], .cal-slot[data-drop-state]"] = ":focus-visible",
        [".cal-row-events[data-drop-state], .cal-day-col[data-drop-state]"] = ":focus-visible",
        [".list-item > .list-row:is([aria-current=\"true\"], [aria-selected=\"true\"]):not(:focus-visible)"] = ":focus-visible",
    };

    [Fact]
    public void An_outline_that_is_taken_away_is_drawn_somewhere_else()
    {
        var rules = Rules();
        var removed = rules.Where(r => Regex.IsMatch(r.Body, @"(?<![-\w])outline\s*:\s*(?:none|0)\b"))
            .Select(r => r.Selector).Where(s => !s.StartsWith(PointerFocusTests.Root, StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(removed);

        var unexplained = removed.Where(s => !RungInstead.ContainsKey(s)).ToList();
        Assert.True(unexplained.Count == 0,
            "These take the focus outline away. Name the rule that draws the ring instead in RungInstead, or leave the outline:\n  "
            + string.Join("\n  ", unexplained));

        var rings = rules.Where(r => Regex.IsMatch(r.Body, @"outline\s*:\s*var\(--focus-ring-width\) solid var\(--(?:focus|field)-ring\)"))
            .Select(r => r.Selector).ToHashSet(StringComparer.Ordinal);
        var lost = RungInstead.Where(p => !rings.Contains(p.Value)).Select(p => $"{p.Key} → {p.Value}").ToList();
        Assert.True(lost.Count == 0, "The rule that should draw the ring instead draws none:\n  " + string.Join("\n  ", lost));

        var stale = RungInstead.Keys.Except(removed, StringComparer.Ordinal).ToList();
        Assert.True(stale.Count == 0, "No rule takes an outline away here any more:\n  " + string.Join("\n  ", stale));
    }
}
