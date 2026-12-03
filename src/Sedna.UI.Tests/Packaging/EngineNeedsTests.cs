using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Shipped code carries no feature query, vendor prefix or platform feature check unless a current
/// floor engine needs it. Every one that stays is listed here with the engine and the evidence.
/// </summary>
/// <remarks>
/// The scan reads every stylesheet part, every script part, the boot script and the catalogue's own
/// script and stylesheet, comments removed. A construct that is not listed fails; a listed entry that
/// no longer occurs fails too, so the list shrinks when the engines catch up.
/// </remarks>
public class EngineNeedsTests
{
    private sealed record Need(string File, string Token, string Engine, string Reason);

    private static readonly Need[] Needs =
    [
        new("06-base-elements.css", "-webkit-box-decoration-break", "Both",
            "Chromium and WebKit implement box-decoration-break only with the prefix."),
        new("06-base-elements.css", "-webkit-text-size-adjust", "Safari on iOS",
            "iOS Safari rotates text size only through the prefixed property; not exercised by Playwright WebKit on macOS."),
        new("13-frame-topbar.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("13-frame-topbar.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("13-frame-topbar.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("17-frame-hover-hints.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS."),
        new("21-frame-search.css", "-webkit-search-cancel-button", "Both",
            "The search field's clear button has only a prefixed pseudo-element in Chromium and WebKit."),
        new("24-frame-bottombar.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("24-frame-bottombar.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("24-frame-bottombar.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("33-buttons.css", "-webkit-text-fill-color", "Both",
            "Gradient text needs the fill colour made transparent; no unprefixed property exists."),
        new("34-forms.css", "-webkit-resizer", "Both",
            "The textarea grip has only a prefixed pseudo-element in Chromium and WebKit."),
        new("44-markdown.css", "-webkit-resizer", "Both",
            "The textarea grip has only a prefixed pseudo-element in Chromium and WebKit."),
        new("45-colour-picker.css", "-webkit-slider-runnable-track", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("45-colour-picker.css", "-webkit-slider-thumb", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("45-form-controls.css", "-webkit-color-swatch", "Both",
            "The colour input's swatch has only prefixed pseudo-elements in Chromium and WebKit."),
        new("45-form-controls.css", "-webkit-color-swatch-wrapper", "Both",
            "The colour input's swatch has only prefixed pseudo-elements in Chromium and WebKit."),
        new("46-form-layout.css", "-ms-reveal", "Edge",
            "Edge draws its own reveal button in password fields; not exercised by Playwright."),
        new("46-form-layout.css", "-webkit-search-cancel-button", "Both",
            "The search field's clear button has only a prefixed pseudo-element in Chromium and WebKit."),
        new("46-form-layout.css", "-webkit-text-security", "Both",
            "Masks a text input as a password field without type=password; only the prefixed property exists."),
        new("48-form-numeric.css", "-webkit-calendar-picker-indicator", "Both",
            "Date input internals have only prefixed pseudo-elements in Chromium and WebKit."),
        new("48-form-numeric.css", "-webkit-date-and-time-value", "Both",
            "Date input internals have only prefixed pseudo-elements in Chromium and WebKit."),
        new("48-form-numeric.css", "-webkit-inner-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("48-form-numeric.css", "-webkit-outer-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("48-form-numeric.css", "-webkit-slider-runnable-track", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("48-form-numeric.css", "-webkit-slider-thumb", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("54-stat.css", "-webkit-text-fill-color", "Both",
            "Gradient text needs the fill colour made transparent; no unprefixed property exists."),
        new("58-menu.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS."),
        new("59-table-extensions.css", "-webkit-inner-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("59-table-extensions.css", "-webkit-outer-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("60-lists.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("60-lists.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("60-lists.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("62-media-and-prose.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("62-media-and-prose.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("62-media-and-prose.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("63-drag.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS."),
        new("64-media-player.css", "-webkit-media-controls-enclosure", "Both",
            "Native media controls are reached only through prefixed pseudo-elements in Chromium and WebKit."),
        new("64-media-player.css", "-webkit-media-controls-panel", "Both",
            "Native media controls are reached only through prefixed pseudo-elements in Chromium and WebKit."),
        new("65-popover.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS."),
        new("68-workflow.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("68-workflow.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("68-workflow.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("80-utilities.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("80-utilities.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("80-utilities.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("editor-parts/40-link.js", "closest?.(", "Both",
            "The event target may be a document or text node, which has no closest or matches."),
        new("editor-parts/50-media.js", "closest?.(", "Both",
            "The event target may be a document or text node, which has no closest or matches."),
        new("editor-parts/50-media.js", "matches?.(", "Both",
            "The event target may be a document or text node, which has no closest or matches."),
        new("graph-parts/20-tokens.js", "CSS.supports(", "App value",
            "Validates a colour string the app supplied; not a floor-engine check."),
        new("graph-parts/30-layouts.js", "typeof items.forEach === 'function'", "App value",
            "The app hands in an array or any iterable."),
        new("graph-parts/41-light.js", "typeof r.drawCachedElement !== 'function'", "Both",
            "Reads cytoscape renderer internals, which upstream may change; not a browser check."),
        new("graph-parts/41-light.js", "typeof r.getPixelRatio !== 'function'", "Both",
            "Reads cytoscape renderer internals, which upstream may change; not a browser check."),
        new("graph-parts/55-controls.js", "exitFullscreen?.(", "Safari on iOS",
            "iPhone Safari has no Fullscreen API for elements."),
        new("graph-parts/55-controls.js", "requestFullscreen?.(", "Safari on iOS",
            "iPhone Safari has no Fullscreen API for elements."),
        new("graph-parts/56-edge-tools.js", "closest?.(", "Both",
            "The event target may be a document or text node, which has no closest or matches."),
        new("graph-parts/61-plugins.js", "'bubbleSets' in scratch", "App value",
            "Tests whether the app's object names a key, not what the engine has."),
        new("graph-parts/70-graph.js", "'focus' in spec", "App value",
            "Tests whether the app's object names a key, not what the engine has."),
        new("js-parts/00-core.js", "keyCode", "Both",
            "keyCode 229 marks a key event inside IME composition in Chromium and WebKit."),
        new("js-parts/00-core.js", "navigator.platform", "Both",
            "Apple platforms bind Home and End differently; no feature query tells them apart."),
        new("js-parts/10-settings.js", "typeof fn !== 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/20-tips.js", "typeof api.gate === 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/22-grid.js", "'value' in editor", "App value",
            "Tests whether the app's object names a key, not what the engine has."),
        new("js-parts/24-palette.js", "typeof c.run === 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/25-search.js", "typeof item.run === 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/32-markdown-edit.js", "execCommand", "Both",
            "The only API that keeps native undo for scripted edits in Chromium and WebKit."),
        new("js-parts/32-markdown-edit.js", "navigator.platform", "Both",
            "Apple platforms bind Home and End differently; no feature query tells them apart."),
        new("js-parts/32-markdown-edit.js", "navigator.userAgent", "Both",
            "Apple platforms bind Home and End differently; no feature query tells them apart."),
        new("js-parts/41-spotlight.js", "typeof previous === 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/42-modal-exit.js", "CSS.supports(", "WebKit",
            "WebKit lacks the overlay property, so the closing dialog cannot be kept displayed through its exit."),
        new("js-parts/50-notify.js", "'Notification' in window", "Safari on iOS",
            "iPhone Safari has no Notification constructor outside an installed web app."),
        new("orb-parts/20-colour.js", "CSS.supports(", "App value",
            "Validates a colour string the app supplied; not a floor-engine check."),
    ];

    private static readonly string[] Engines = ["Both", "Chromium", "WebKit", "Safari on iOS", "Edge", "App value"];

    private static readonly Regex Css = new(@"@supports\b|(?<![\w-])-(?:webkit|moz|ms|o)-[a-z-]+", RegexOptions.Compiled);

    private static readonly Regex Js = new(
        @"CSS\.supports\(|\bexecCommand\b|\bkeyCode\b|\bwebkit[A-Z]\w*|\bmoz[A-Z]\w*|['""][A-Za-z]+['""]\s+in\s+(?:window|document|navigator|\w+)\b|typeof\s+[\w.]+\s*[!=]==?\s*['""](?:function|undefined)['""]|navigator\.(?:platform|userAgent)|\w+\?\.\(",
        RegexOptions.Compiled);

    private static string StripCss(string s) => Regex.Replace(s, @"/\*.*?\*/", m => Regex.Replace(m.Value, @"[^\n]", " "), RegexOptions.Singleline);

    private static string StripJs(string s)
    {
        s = StripCss(s);
        return Regex.Replace(s, @"(?m)(?<![:'""\\])//.*$", "");
    }

    private static IEnumerable<(string File, string Text)> Sources()
    {
        var project = Assets.ProjectDir;
        foreach (var f in Directory.EnumerateFiles(Path.Combine(project, "css-parts"), "*.css"))
            yield return (Path.GetFileName(f), StripCss(File.ReadAllText(f)));
        foreach (var dir in Directory.EnumerateDirectories(project, "*-parts").Where(d => !d.EndsWith("css-parts", StringComparison.Ordinal)))
            foreach (var f in Directory.EnumerateFiles(dir, "*.js"))
                yield return (Path.GetFileName(dir) + "/" + Path.GetFileName(f), StripJs(File.ReadAllText(f)));
        yield return ("Sedna.UI.boot.js", StripJs(File.ReadAllText(Path.Combine(project, "wwwroot", "js", "Sedna.UI.boot.js"))));
        var cat = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "wwwroot");
        yield return ("catalogue.js", StripJs(File.ReadAllText(Path.Combine(cat, "catalogue.js"))));
        yield return ("catalogue.css", StripCss(File.ReadAllText(Path.Combine(cat, "catalogue.css"))));
    }

    private static List<(string File, string Token, int Line)> Found()
    {
        var found = new List<(string, string, int)>();
        foreach (var (file, text) in Sources())
        {
            var regex = file.EndsWith(".css", StringComparison.Ordinal) ? Css : Js;
            foreach (Match m in regex.Matches(text))
            {
                var line = text.AsSpan(0, m.Index).Count('\n') + 1;
                found.Add((file, Regex.Replace(m.Value, @"\s+", " "), line));
            }
        }
        return found;
    }

    [Fact]
    public void Every_feature_query_prefix_and_platform_check_is_a_listed_engine_need()
    {
        var unlisted = Found()
            .Where(f => !Needs.Any(n => n.File == f.File && n.Token == f.Token))
            .Select(f => $"{f.File}:{f.Line}: {f.Token}")
            .ToList();
        Assert.True(unlisted.Count == 0,
            "A floor engine has what these test for, or needs nothing here. Remove the code, or list it in Needs with the engine and the evidence:\n"
            + string.Join('\n', unlisted));
    }

    [Fact]
    public void Every_listed_need_still_occurs()
    {
        var found = Found();
        var stale = Needs.Where(n => !found.Any(f => f.File == n.File && f.Token == n.Token))
            .Select(n => $"{n.File}: {n.Token}").ToList();
        Assert.True(stale.Count == 0, "Listed as needed, but no longer in the source:\n" + string.Join('\n', stale));
    }

    [Fact]
    public void Every_listed_need_names_an_engine_and_a_reason()
    {
        foreach (var n in Needs)
        {
            Assert.True(Engines.Contains(n.Engine), $"{n.File}: {n.Token} names the engine '{n.Engine}'; use one of {string.Join(", ", Engines)}.");
            Assert.True(n.Reason.Length >= 20, $"{n.File}: {n.Token} gives no evidence.");
        }
    }
}
