namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// Every control the library draws, once: the element a reader presses, by the class that makes it a control.
/// The state tests read this list, and <c>StateLayerTests</c> fails on a class with a <c>:hover</c> that is neither
/// here nor in <see cref="NotControls"/>, so a new control cannot be missed.
/// </summary>
/// <param name="Class">The class, without its dot.</param>
/// <param name="Html">Its markup, with <c>@</c> where the test puts the control's own attributes.</param>
/// <param name="Disables">False for a control that is never disabled: a disclosure, a link in the frame.</param>
internal sealed record ControlFamily(string Class, string Html, bool Disables = true)
{
    private static ControlFamily Button(string name, string text = "Text", bool disables = true) =>
        new(name, $"""<button type="button" class="{name}" @>{text}</button>""", disables);

    private static ControlFamily Icon(string name) =>
        new(name, $"""<button type="button" class="{name}" aria-label="Label" @><i class="ri-close-line"></i></button>""");

    private static ControlFamily Link(string name, bool disables = true) => new(name, $"""<a href="#x" class="{name}" @>Text</a>""", disables);

    public static readonly ControlFamily[] All =
    [
        Button("btn"), Button("btn-bare"), Icon("fab"), Button("chip"), Button("tab"), Button("page-link"), Button("menu-item"),
        Link("nav-link"), Link("nav-area"),
        // Their ink at rest is the disabled ink; the cursor and the missing answer tell the two apart.
        Link("topbar-nav-link", disables: false),
        new("bottombar-item", """<div class="layout layout--bottombar"><nav class="bottombar" style="display:flex"><a href="#x" class="bottombar-item" @>Text</a></nav></div>""", false), Link("app-switcher-item"),
        Icon("topbar-btn"), Icon("nav-link-tool"), Icon("user-signout"), Button("user-trigger"), Link("nav-status-card"),
        Icon("modal-close"), Icon("toast-close"), Icon("page-banner-dismiss"), Icon("status-bar-dismiss"), Button("status-bar-action"),
        Icon("search-clear"), Icon("input-clear"), Icon("input-reveal"), Icon("chip-dismiss"), Icon("tab-close"), Icon("form-combo-btn"), Icon("md-tool"),
        Button("form-combo-more"), Button("form-combo-group-action"), Button("form-trigger"), Button("value-trigger"),
        new("th-sort", """<table class="table"><thead><tr><th><button type="button" class="th-sort" @>Text</button></th></tr></thead></table>"""),
        new("th-filter", """<table class="table"><thead><tr><th><button type="button" class="th-filter" aria-label="Filter" @><i class="ri-filter-line"></i></button></th></tr></thead></table>"""),
        new("segmented-option", """<div class="segmented"><label class="segmented-option" @><input type="radio" name="r">Text</label></div>""", false),
        Link("page-toc-link"), Button("badge-more"), Icon("badge-copy"), Button("chart-key"), Icon("code-block-copy"), Button("code-block-expand"),
        Button("cal-pick"), Button("cal-mark"), Button("cal-more"), Button("cal-weeknum"), Button("cal-day"), Button("cal-event"), Button("cal-block"),
        Button("datepicker-title"), Button("chat-reaction"), Button("chat-replies", "<strong>Text</strong>"), Button("chat-mention"), Button("chat-emoji"), Button("chat-jump"),
        Button("citation"), Button("media-transcript-time"), Button("spotlight-tip-exit"), new("file-cell", """<a href="#x" class="file-cell" @><span class="file-name">Text</span></a>"""), Icon("drag-handle"),
        new("sticky-group-toggle", """<table class="table"><tbody><tr class="tr-group"><th style="color:var(--muted)"><button type="button" class="sticky-group-toggle" @>Text</button></th></tr></tbody></table>"""), Link("search-item"), Link("palette-item"), Button("source-card"), Link("link-preview"),
        Button("workflow-node"), new("back-to-top", """<a href="#x" class="back-to-top" style="visibility:visible;opacity:1;animation:none" aria-label="Label" @><i class="ri-arrow-up-line"></i></a>"""), Icon("lightbox-prev"), Icon("lightbox-next"), Icon("swatch"), Link("card"), Link("stat"),
        new("choice-tile", """<label class="choice-tile" @><input type="radio" name="t"><span class="choice-tile-title">Text</span></label>""", false),
    ];

    /// <summary>Classes with a <c>:hover</c> that are not pressed themselves, or whose states are another test's.</summary>
    public static readonly Dictionary<string, string> NotControls = new(StringComparer.Ordinal)
    {
        // Fields: a field is typed into, not pressed. FieldStateTests has their states.
        ["form-input"] = "a field", ["form-select"] = "a field", ["search-input"] = "a field", ["input-group"] = "a field",
        ["form-combo-box"] = "a field", ["listbox"] = "a field", ["editor"] = "a field", ["md-editor"] = "a field",
        ["form-signature-pad"] = "a field", ["dropzone"] = "a field", ["form-color"] = "a field", ["btn-mic"] = "a .btn", ["file-tile-menu"] = "a .btn", ["badge-ai"] = "a badge that opens its explanation",
        ["chat-launcher"] = "a .fab", ["file-tile-open"] = "the link over a tile", ["inbox-item-title"] = "the link over a row", ["tr-title"] = "the link that names a row", ["form-code"] = "a field",
        ["form-check"] = "a box and its label", ["switch"] = "a track and its label", ["rating-star"] = "a radio", ["rating-half"] = "a radio",
        // Rows: many under one pointer, tinted and not faded; the row tests of tables, lists and trees have them.
        ["list-row"] = "a row", ["list-item"] = "a row", ["tree-row"] = "a row", ["tr-clickable"] = "a row", ["tr-empty"] = "a row",
        ["tr-busy"] = "a row", ["form-combo-option"] = "a row", ["output-line"] = "a row", ["chat-message"] = "a row", ["file-item"] = "a row",
        ["inbox-item"] = "a row", ["table"] = "a row", ["file-tile"] = "a tile whose link and box are the controls",
        // Grips: dragged, not pressed.
        ["card-resize"] = "a grip", ["card-resize--corner"] = "a grip", ["col-resize"] = "a grip", ["split-resize"] = "a grip",
        ["cal-resize"] = "a grip",
        // Something else shows on hover, or a link in text underlines.
        ["code-block"] = "shows its button", ["toast-body"] = "a link in text", ["toast-stack--pile"] = "opens the pile", ["beam"] = "a light",
        ["heatmap-cell"] = "a mark with a tip", ["tracker-block"] = "a mark with a tip", ["menu-sub-anchor"] = "opens a submenu",
        ["page-toc--rail"] = "opens the rail", ["bare-brand"] = "the product's name", ["brand"] = "the product's name",
        ["back-link"] = "a link in text", ["cal-agenda-title"] = "a link in text", ["topbar-version"] = "a link in text",
        ["page-toc-title"] = "a disclosure", ["task-tray-head"] = "a disclosure", ["avatar"] = "a picture", ["deck-dot"] = "a dot that a script draws",
        ["gantt-bar"] = "a bar that a script draws: it lifts under the pointer and further while held",
        ["breadcrumb-item"] = "a link in text", ["gallery"] = "a frame round a picture", ["media-frame"] = "a picture",
    };
}
