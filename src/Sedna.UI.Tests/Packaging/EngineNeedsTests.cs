using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;
using Sedna.UI.Tests.Script;

namespace Sedna.UI.Tests.Packaging;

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
    private sealed record Need(string File, string Token, string Engine, string Reason, int Count = 1);

    private static readonly Need[] Needs =
    [
        new("js-parts/00-core.js", "currentCSSZoom", "WebKit (Linux build, the CI engine)",
            "Playwright's Linux WebKit has no currentCSSZoom, while macOS WebKit does; the zoom is reckoned from the ancestors there (CssZoomTests, SpotlightZoomTests)."),
        new("06-base-elements.css", "-webkit-box-decoration-break", "WebKit",
            "Safari draws a split inline box's edges only with the prefix; Chromium reads the unprefixed property.", 2),
        new("06-base-elements.css", "-webkit-text-size-adjust", "Safari on iOS",
            "iOS Safari rotates text size only through the prefixed property; not exercised by Playwright WebKit on macOS."),
        new("10-frame-shell.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("10-frame-shell.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("10-frame-shell.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("13-frame-topbar.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("13-frame-topbar.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("13-frame-topbar.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("15-frame-user-widget.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("15-frame-user-widget.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("15-frame-user-widget.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("17-frame-hover-hints.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS."),
        new("17-frame-hover-hints.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("58-gantt.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("47-form-crop.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("20-frame-layouts.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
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
        new("34-forms.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("36-modal.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("38-toasts.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("44-markdown.css", "-webkit-resizer", "Both",
            "The textarea grip has only a prefixed pseudo-element in Chromium and WebKit.", 2),
        new("45-colour-picker.css", "-webkit-slider-runnable-track", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit.", 2),
        new("45-colour-picker.css", "-webkit-slider-thumb", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit.", 2),
        new("45-form-controls.css", "-webkit-color-swatch", "Both",
            "The colour input's swatch has only prefixed pseudo-elements in Chromium and WebKit."),
        new("45-form-controls.css", "-webkit-color-swatch-wrapper", "Both",
            "The colour input's swatch has only prefixed pseudo-elements in Chromium and WebKit."),
        new("45-form-controls.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("46-form-layout.css", "-ms-reveal", "Edge",
            "Edge draws its own reveal button in password fields; not exercised by Playwright."),
        new("46-form-layout.css", "-webkit-search-cancel-button", "Both",
            "The search field's clear button has only a prefixed pseudo-element in Chromium and WebKit."),
        new("46-form-layout.css", "-webkit-text-security", "Both",
            "Masks a value drawn as text, the .secret-value, as discs the way a password field does; only the prefixed property exists."),
        new("46-form-layout.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("47-form-signature.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("48-form-numeric.css", "-webkit-calendar-picker-indicator", "Both",
            "Date input internals have only prefixed pseudo-elements in Chromium and WebKit.", 2),
        new("48-form-numeric.css", "-webkit-date-and-time-value", "Both",
            "Date input internals have only prefixed pseudo-elements in Chromium and WebKit.", 2),
        .. new[] { "", "-fields-wrapper", "-text", "-year-field", "-month-field", "-week-field", "-day-field", "-hour-field", "-minute-field", "-second-field", "-meridiem-field" }
            .Select(part => new Need("48-form-numeric.css", "-webkit-datetime-edit" + part, "Both",
                "Date input internals have only prefixed pseudo-elements in Chromium and WebKit.")),
        new("48-form-numeric.css", "-webkit-text-fill-color", "Both",
            "A disabled field's text is drawn in this property, which has no unprefixed form."),
        new("48-form-numeric.css", "-webkit-inner-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("48-form-numeric.css", "-webkit-outer-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("48-form-numeric.css", "-webkit-slider-runnable-track", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit.", 2),
        new("48-form-numeric.css", "-webkit-slider-thumb", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit.", 4),
        new("49-form-combo.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("51-segmented.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("52-avatar.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("54-chart.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("54-graph.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("54-stat.css", "-webkit-text-fill-color", "Both",
            "Gradient text needs the fill colour made transparent; no unprefixed property exists.", 4),
        new("56-diff.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests).", 2),
        new("57-navigation-aids.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests).", 2),
        new("58-menu.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS."),
        new("58-menu.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("59-table-extensions.css", "-webkit-inner-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("59-table-extensions.css", "-webkit-outer-spin-button", "Both",
            "Range track, thumb and number spin buttons have only prefixed pseudo-elements in Chromium and WebKit."),
        new("60-disclosure.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("60-listbox.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("60-lists.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("60-lists.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("60-lists.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("60-lists.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("62-media-and-prose.css", "-webkit-box", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("62-media-and-prose.css", "-webkit-box-orient", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("62-media-and-prose.css", "-webkit-line-clamp", "Both",
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit."),
        new("62-media-and-prose.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("63-drag.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS.", 2),
        new("63-drag.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests).", 2),
        new("63-drawer.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("64-media-player.css", "-webkit-media-controls-enclosure", "Both",
            "Native media controls are reached only through prefixed pseudo-elements in Chromium and WebKit."),
        new("64-media-player.css", "-webkit-media-controls-panel", "Both",
            "Native media controls are reached only through prefixed pseudo-elements in Chromium and WebKit."),
        new("65-popover.css", "-webkit-touch-callout", "Safari on iOS",
            "Suppresses the iOS long-press callout; no unprefixed form exists; not exercised by Playwright WebKit on macOS."),
        new("67-ghost-text.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
        new("67-output.css", "-webkit-user-select", "WebKit",
            "WebKit reports user-select as supported and still selects the text; only the prefixed property stops it (UserSelectTests)."),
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
            "Multi-line clamp: line-clamp is only implemented behind the -webkit- box layout in Chromium and WebKit.", 3),
        new("Sedna.UI.boot.js", "catch", "Both",
            "Blocked storage or cookies throw in either engine; first paint falls back to the default.", 3),
        new("Sedna.UI.lib.module.js", "catch", "App value",
            "Blazor throws on an event name the app registered first; the app's registration stays."),
        new("catalogue.js", "catch", "Both",
            "The search index could not be fetched: the next use of the search asks again."),
        new("chart-parts/10-model.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("chart-parts/20-scale.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 4),
        new("chart-parts/21-time.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("editor-parts/30-toolbar.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("editor-parts/40-link.js", "closest?.(", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("editor-parts/45-slash.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("editor-parts/50-media.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("editor-parts/50-media.js", "closest?.(", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector.", 2),
        new("editor-parts/50-media.js", "matches?.(", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector.", 2),
        new("editor-parts/65-mention.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("editor-parts/70-editor.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("graph-parts/21-icons.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("graph-parts/30-layouts.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 3),
        new("graph-parts/30-layouts.js", "typeof items.forEach === 'function'", "App value",
            "The app hands in an array or any iterable."),
        new("graph-parts/41-light.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("graph-parts/41-light.js", "typeof r.drawCachedElement !== 'function'", "Both",
            "Reads cytoscape renderer internals, which upstream may change; not a browser check."),
        new("graph-parts/41-light.js", "typeof r.getPixelRatio !== 'function'", "Both",
            "Reads cytoscape renderer internals, which upstream may change; not a browser check."),
        new("graph-parts/50-minimap.js", "catch", "WebKit",
            "WebKit throws a TypeError for ResizeObserver box device-pixel-content-box; the plain observe follows (probed in Playwright WebKit)."),
        new("graph-parts/55-controls.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("graph-parts/55-controls.js", "exitFullscreen?.(", "Safari on iOS",
            "iPhone Safari has no Fullscreen API for elements."),
        new("graph-parts/55-controls.js", "requestFullscreen?.(", "Safari on iOS",
            "iPhone Safari has no Fullscreen API for elements."),
        new("graph-parts/56-edge-tools.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("graph-parts/56-edge-tools.js", "closest?.(", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("graph-parts/61-plugins.js", "'bubbleSets' in scratch", "App value",
            "Tests whether the app's object names a key, not what the engine has."),
        new("graph-parts/61-plugins.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("graph-parts/70-graph.js", "'focus' in spec", "App value",
            "Tests whether the app's object names a key, not what the engine has."),
        new("graph-parts/70-graph.js", "catch", "Both",
            "Failed fetches, layout errors and vendored-engine teardown are reported or ignored; one catch is WebKit's missing device-pixel-content-box.", 13),
        new("js-parts/00-core.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/00-core.js", "keyCode", "Both",
            "keyCode 229 marks a key event inside IME composition in Chromium and WebKit."),
        new("js-parts/00-core.js", "navigator.platform", "Both",
            "Apple platforms bind Home and End differently; no feature query tells them apart."),
        new("js-parts/00-layer.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 3),
        new("js-parts/10-settings.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 5),
        new("js-parts/10-settings.js", "typeof fn !== 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/20-tips.js", "typeof api.gate === 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/22-grid.js", "'value' in editor", "App value",
            "Tests whether the app's object names a key, not what the engine has."),
        new("js-parts/22-grid.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/22-grid.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector.", 3),
        new("js-parts/22-listbox.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector.", 3),
        new("js-parts/22-menu.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("js-parts/22-popover.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/22-name-edit.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/22-row-select.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector.", 2),
        new("js-parts/22-scroll-edge.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/22-selection.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/22-selection.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector.", 2),
        new("js-parts/22-toolbar.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/22-tree.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/23-colour.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/23-combo.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/23-days.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/24-palette.js", "typeof c.run === 'function'", "App value",
            "A callback the app supplied may be absent.", 2),
        new("js-parts/25-search.js", "typeof item.run === 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/26-drag.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("js-parts/26-dropzone.js", "webkitGetAsEntry", "Both",
            "The only way to read a dropped folder: both engines have it under the prefixed name alone.", 2),
        new("js-parts/26-dropzone.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/26-move.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/26-resize.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("js-parts/27-output.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/27-workflow.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/29-fragment.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/29-fullscreen.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/29-sheet.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("js-parts/29-spy.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/29-time.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("js-parts/32-markdown-edit.js", "catch", "Both",
            "execCommand returns false or throws when the field has no history to step; the value is written instead.", 2),
        new("js-parts/32-markdown-edit.js", "execCommand", "Both",
            "The only API that keeps native undo for scripted edits in Chromium and WebKit.", 3),
        new("js-parts/32-markdown-edit.js", "navigator.platform", "Both",
            "Apple platforms bind Home and End differently; no feature query tells them apart."),
        new("js-parts/32-markdown-edit.js", "navigator.userAgent", "Both",
            "Apple platforms bind Home and End differently; no feature query tells them apart."),
        new("js-parts/40-interop.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 4),
        new("js-parts/41-spotlight.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/41-spotlight.js", "typeof previous === 'function'", "App value",
            "A callback the app supplied may be absent."),
        new("js-parts/41-spotlight.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/42-modal-exit.js", "CSS.supports(", "WebKit",
            "WebKit lacks the overlay property, so the closing dialog cannot be kept displayed through its exit."),
        new("js-parts/42-modal.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 3),
        new("js-parts/42-surfaces.js", "catch", "Both",
            "A surface module that fails to load is asked for again and then reported; a canvas that holds a picture from another origin cannot be read. The page stays usable.", 8),
        new("js-parts/43-chart.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/43-chart.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/43-graph.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("js-parts/43-graph.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/44-editor.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/48-qr.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/48-qr.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("js-parts/50-notify.js", "'Notification' in window", "Safari on iOS",
            "iPhone Safari has no Notification constructor outside an installed web app.", 2),
        new("js-parts/50-notify.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 3),
        new("js-parts/51-toast.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("js-parts/51-toast.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
        new("qr-parts/60-qr.js", "catch", "WebKit",
            "ResizeObserver refuses the box 'device-pixel-content-box' there; the element is watched by its own box instead."),
        new("qr-parts/70-export.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops.", 2),
        new("gantt-parts/10-days.js", "catch", "Both",
            "A language tag the page wrote may be none; the reader's own language is used then."),
        new("gantt-parts/50-edit.js", "catch", "Both",
            "setPointerCapture throws for a pointer that is already gone; the drag is followed without it."),
        new("json-view-parts/10-read.js", "catch", "Both",
            "The app's text may not be JSON; it is then shown as it was written."),
        new("crop-parts/50-crop.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("crop-parts/50-crop.js", "x.f ? x.f() : null", "Both",
            "The event target may be a document or text node, which has no closest."),
        new("signature-parts/50-pad.js", "catch", "Both",
            "A call that fails on the reader's or the app's input in either engine (storage, URL, JSON, Intl options, pointer capture, popover state); caught so nothing else stops."),
        new("signature-parts/50-pad.js", "x.f ? x.f() : null", "Both",
            "The event target or a lookup result may be a document or text node, which has no closest, matches or querySelector."),
    ];

    private static readonly string[] Engines = ["Both", "Chromium", "WebKit", "Safari on iOS", "Edge", "App value", "WebKit (Linux build, the CI engine)"];

    private static readonly Regex Css = new(@"@supports\b|(?<![\w-])-(?:webkit|moz|ms|o)-[a-z-]+", RegexOptions.Compiled);

    /// <summary>The shapes a script uses to ask what an engine has. A shape named here is the token;
    /// a shape that is the match itself (a feature name) leaves the name empty.</summary>
    private static readonly (string Name, Regex Pattern)[] JsShapes =
    [
        ("", new Regex(@"CSS\.supports\(|\bcurrentCSSZoom\b|\bexecCommand\b|\bkeyCode\b|\bwebkit[A-Z]\w*|\bmoz[A-Z]\w*|['""][A-Za-z]+['""]\s+in\s+(?:window|document|navigator|\w+)\b|typeof\s+[\w.]+\s*[!=]==?\s*['""](?:function|undefined)['""]|navigator\.(?:platform|userAgent)|\w+\?\.\(", RegexOptions.Compiled)),
        ("catch", new Regex(@"\bcatch\b", RegexOptions.Compiled)),
        ("window.X &&", new Regex(@"\bwindow\.\w+\s*&&", RegexOptions.Compiled)),
        ("(a || b)(", new Regex(@"\(\s*[\w.]+\s*\|\|\s*[\w.]+\s*\)\s*\(", RegexOptions.Compiled)),
        ("!CSS.", new Regex(@"!\s*CSS\.", RegexOptions.Compiled)),
        ("?. on the library", new Regex(@"\bwindow\.\w+\?\.|\bsednaUi\b[\w.]*\?\.", RegexOptions.Compiled)),
        ("x.f ? x.f() : null", new Regex(@"([\w.]+)\s*\?\s*\1\([^)]*\)\s*:\s*null", RegexOptions.Compiled)),
    ];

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
        yield return ("Sedna.UI.lib.module.js", StripJs(File.ReadAllText(Path.Combine(project, "wwwroot", "Sedna.UI.lib.module.js"))));
        var cat = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "wwwroot");
        yield return ("catalogue.js", StripJs(File.ReadAllText(Path.Combine(cat, "catalogue.js"))));
        yield return ("catalogue.css", StripCss(File.ReadAllText(Path.Combine(cat, "catalogue.css"))));
    }

    private static List<(string File, string Token, int Line)> Found()
    {
        var found = new List<(string, string, int)>();
        foreach (var (file, text) in Sources())
        {
            if (file.EndsWith(".css", StringComparison.Ordinal))
            {
                foreach (Match m in Css.Matches(text))
                    found.Add((file, Regex.Replace(m.Value, @"\s+", " "), text.AsSpan(0, m.Index).Count('\n') + 1));
                continue;
            }
            foreach (var (name, pattern) in JsShapes)
                foreach (Match m in pattern.Matches(text))
                    found.Add((file, name.Length > 0 ? name : Regex.Replace(m.Value, @"\s+", " "), text.AsSpan(0, m.Index).Count('\n') + 1));
        }
        return found;
    }

    private static List<string> Differences(bool unlisted)
    {
        var found = Found();
        var result = new List<string>();
        foreach (var g in found.GroupBy(f => (f.File, f.Token)))
        {
            var allowed = Needs.Where(n => n.File == g.Key.File && n.Token == g.Key.Token).Sum(n => n.Count);
            if (unlisted && g.Count() > allowed)
                result.AddRange(g.Skip(allowed).Select(f => $"{f.File}:{f.Line}: {f.Token}"));
            if (!unlisted && g.Count() < allowed)
                result.Add($"{g.Key.File}: {g.Key.Token} listed {allowed}, found {g.Count()}");
        }
        if (!unlisted)
            result.AddRange(Needs.Where(n => !found.Any(f => f.File == n.File && f.Token == n.Token))
                .Select(n => $"{n.File}: {n.Token} listed {n.Count}, found 0"));
        return result;
    }

    [Fact]
    public void Every_feature_query_prefix_and_platform_check_is_a_listed_engine_need()
    {
        var unlisted = Differences(unlisted: true);
        Assert.True(unlisted.Count == 0,
            "A floor engine has what these test for, or needs nothing here. Remove the code, or list it in Needs with the engine, the evidence and how many times it occurs:\n"
            + string.Join('\n', unlisted));
    }

    [Fact]
    public void Every_listed_need_still_occurs_as_often_as_listed()
    {
        var stale = Differences(unlisted: false);
        Assert.True(stale.Count == 0, "Listed as needed, but no longer in the source as often as listed:\n" + string.Join('\n', stale));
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
