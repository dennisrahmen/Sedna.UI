using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// The busy state is written once for every control and every surface (69-busy.css): each
/// family it names is one the sheet declares, every control that takes a focus ring and an
/// icon is in it or deliberately left out, and reduced motion stops what it animates.
/// </summary>
public class BusyStateTests
{
    private static string Part => File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", "69-busy.css"));

    private static IEnumerable<string> Classes(string selectors) =>
        Regex.Matches(selectors, @"\.(?<c>[a-z][a-z0-9-]+)").Select(m => m.Groups["c"].Value).Distinct(StringComparer.Ordinal);

    [Fact]
    public void Every_family_it_names_is_declared_elsewhere_in_the_sheet()
    {
        var css = Assets.StripComments(Assets.Css);
        var named = Classes(Assets.StripComments(Part)).ToList();
        Assert.NotEmpty(named);
        var missing = named.Where(c => Regex.Matches(css, $@"\.{Regex.Escape(c)}(?![\w-])").Count < 2).ToList();
        Assert.True(missing.Count == 0, "69-busy.css names classes nothing else declares: " + string.Join(", ", missing));
    }

    /// <summary>
    /// A control of the library, and whatever draws a focus ring of its own, is one a reader activates, and so one whose action
    /// can be running. These have no running action of their own, or show their busy
    /// state some other way, and are left out on purpose.
    /// </summary>
    private static readonly string[] NotBusy =
    [
        "btn",                                  // its own label-hiding busy state, 33-buttons.css
        "form-combo-btn", "input-clear",
        "dropzone", "form-file", "form-trigger", // fields: read-only, not busy
        "chip-dismiss", "tab-close", "modal-close", "th-sort", "th-filter", "swatch",
        "drag-handle", "value-trigger",
        "tree", "nav-area", "topbar-nav-link",
        "media-transcript-time", "lightbox-prev",
        "lightbox-next", "code-block-copy", "code-block-expand", "file-tile",
        "link-preview", "source-card", "gallery", "chat-reaction", "chat-emoji", "chat-jump",
        "cal-event", "cal-block", "cal-pick", "cal-day", "cal-weeknum", "datepicker-title",
        "graph", "stat", "gantt-bar", "card-resize",
        "tr-clickable",                         // rings for the link in it; a row that is loading is .tr-busy
        "form-combo-group-action",
        "choice-tile",                          // a choice, read-only not busy
        "cal-mark",                             // opens a list; nothing of its own runs
        "cal-more",                             // opens a day's list; nothing of its own runs
        "sticky-group-toggle",                  // folds a group; nothing of its own runs
        "badge-copy",                           // copies at once, as code-block-copy does
        "badge-more",                           // opens the labels it folds; nothing of its own runs
        "editor",                               // a field: read-only, not busy — the form it sits in is
        "input-reveal",                         // shows the field's text; nothing of its own runs
        "rating-star", "rating-half",           // a choice, as a radio is
        "inbox-item",                           // its ring is its title's, a link; nothing of its own runs
        "page-banner-dismiss",                  // removes the banner; nothing of its own runs
        "form-section--box",                    // a folding box's title opens what is already there
        "chart",                                // a figure; the app says it loads with aria-busy on it, 54-chart.css
        "chart-key",                            // hides a series at once; nothing of its own runs
        "app-switcher-item",                    // a link to another app
        "page-toc-link",                        // jumps within the page; nothing runs
        "back-to-top",                          // scrolls the page it is in; nothing runs
        "user-trigger", "user-signout",         // open the user's menu, and sign out; nothing of their own runs
        "nav-link-tool", "nav-status-card",     // beside a link, and a link itself; nothing of their own runs
        "toast-close", "status-bar-dismiss", "search-clear", "spotlight-tip-exit", // close or empty at once
        "md-tool",                              // formats the text at once
        "chat-replies", "chat-mention", "file-cell", // go somewhere, as a link does
        "search-item", "palette-item",          // go somewhere or run and close; the page shows what runs
        "workflow-node",                        // its data-state says running
        "citation",                             // a source marker: it goes somewhere
    ];

    [Fact]
    public void Every_control_with_a_focus_ring_has_a_busy_state_or_a_reason_not_to()
    {
        var css = Assets.StripComments(Tokens.WithoutMediaBlocks(Assets.Css));
        var busy = Classes(Assets.StripComments(Part)).ToHashSet(StringComparer.Ordinal);
        var rings = Regex.Matches(css, @"(?<s>[^{}]+)\{[^{}]*var\(--focus-ring\)[^{}]*\}")
            .SelectMany(m => m.Groups["s"].Value.Split(','))
            .Select(s => Regex.Match(s.Trim(), @"^[a-z]*\.(?<c>[a-z][a-z0-9-]*?)(?=[:.\[ >)]|$)").Groups["c"].Value)
            .Where(c => c.Length > 0 && !c.StartsWith("btn--", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        // The ring itself is one rule for everything, so the list of controls says what is pressed.
        var controls = ControlFamily.All.Select(c => c.Class).Where(c => !c.StartsWith("btn--", StringComparison.Ordinal));
        var missing = Exemptions.Apply(nameof(NotBusy), rings.Concat(controls).Where(c => !busy.Contains(c)), NotBusy);
        Assert.True(missing.Count == 0,
            "These controls take the focus ring and have no busy state in 69-busy.css, and no reason "
            + "in NotBusy: " + string.Join(", ", missing));
    }
}
