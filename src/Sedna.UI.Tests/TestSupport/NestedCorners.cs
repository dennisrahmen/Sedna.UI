namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// One rounded part nested inside another's padding or border: the rules that read
/// <c>--radius-inner</c>, and a fixture that puts the part (<c>#t</c>) inside the parent that
/// declares <c>--outer-radius</c> and <c>--nest-gap</c> (<c>#par</c>), inside the box whose
/// corner it follows (<c>#outer</c>).
/// </summary>
/// <param name="Name">Names the row in a failure.</param>
/// <param name="Selectors">The selectors the stylesheet reads <c>--radius-inner</c> under, as it ships them.</param>
/// <param name="Html">The fixture. <c>#outer</c> and <c>#t</c> are required; <c>#par</c> defaults to <c>#outer</c>.</param>
/// <param name="Corner">The corner the part sits at: <c>top-left</c>, <c>bottom-left</c> or <c>bottom-right</c>.</param>
/// <param name="Direct">True when the part is a parent's direct child by design, so a wrapper between them is not a case: a group's ends, the menu's choice rows, a grip, the timeline's rows.</param>
/// <param name="Pseudo">The pseudo-element of <c>#t</c> that is rounded, or empty.</param>
internal sealed record NestedCorner(
    string Name, string[] Selectors, string Html, string Corner = "top-left", string Pseudo = "", bool Direct = false)
{
    public override string ToString() => Name;

    private const string Float = "position:static;inset:auto;margin:0;transform:none;";

    /// <summary>
    /// Every part in the library that nests a rounded part. A rule that reads
    /// <c>--radius-inner</c> and is not named here fails <c>ConcentricCornerScanTests</c>, and a row
    /// here fails <c>ConcentricCornerTests</c> unless its corner is <c>max(0, outer − gap)</c>.
    /// </summary>
    /// <summary>
    /// Which parts each parent's <c>@scope</c> may name. A parent that names a part the table does not give it fails
    /// <c>ConcentricCornerScanTests</c>, so one parent cannot take over another's part, and the table is kept
    /// with the fixtures that measure them.
    /// </summary>
    public static readonly Dictionary<string, string[]> NamedParts = new(StringComparer.Ordinal)
    {
        [".bottombar--card"] = [".bottombar-item"],
        [".modal"] = [".modal-header", ".modal-footer", ".modal-body"],
        [".list--cards > .list-item"] = [".list-row"],
        [".input-group"] = [":scope > :first-child", ":scope > :last-child"],
        [".segmented"] = [".segmented-option"],
        [".form-combo-panel"] = [".form-combo-option", ".form-combo-more"],
        [".choice-tile"] = [".choice-tile-art"],
        [".form-select"] = ["option"],
        [".listbox"] = ["[role=\"option\"]"],
        [".menu"] = [".menu-item", ".form-check"],
        [".palette"] = [".palette-item"],
        [".chat-bubble"] = ["pre", ".chat-quote"],
        [".cal-timeline"] = [".cal-timeline-corner", ".cal-timeline-label"],
    };

    public static readonly NestedCorner[] All =
    [
        new("segmented option", [".segmented-option"],
            """<div class="segmented" id="outer"><label class="segmented-option" id="t"><input type="radio" name="s" checked> One</label><label class="segmented-option"><input type="radio" name="s"> Two</label></div>"""),
        new("segmented option in a menu anchor", [],
            """<div class="segmented segmented--fill" id="outer" style="width:320px"><label class="segmented-option"><input type="radio" name="s2" checked> One</label><div class="menu-anchor"><label class="segmented-option" id="t"><input type="radio" name="s2"> Two</label></div></div>"""),
        new("choice tile art", [".choice-tile-art"],
            """<label class="choice-tile" id="outer" style="width:220px"><input type="radio" name="c"><div class="choice-tile-art" id="t">A</div><span class="choice-tile-title">Title</span></label>"""),
        new("input group start", [".input-group > :first-child"],
            """<div class="input-group" id="outer" style="width:300px"><span class="input-affix" id="t">https://</span><input class="form-input" aria-label="Host"></div>""", Direct: true),
        new("input group end", [".input-group > :last-child"],
            """<div class="input-group" id="outer" style="width:300px"><input class="form-input" aria-label="Host"><span class="input-affix" id="t">.example.com</span></div>""", "bottom-right", Direct: true),
        new("button at the start of an input group", [],
            """<div class="input-group" id="outer" style="width:300px"><button class="btn btn--icon" type="button" aria-label="Scan" id="t"><i class="ri-qr-scan-2-line"></i></button><input class="form-input" aria-label="Label"></div>""", Direct: true),
        new("button at the end of an input group", [],
            """<div class="input-group" id="outer" style="width:300px"><input class="form-input" aria-label="Label"><button class="btn" type="button" id="t">Look up</button></div>""", "bottom-right", Direct: true),
        new("colour input at the end of an input group", [],
            """<div class="input-group" id="outer" style="width:300px"><input class="form-input" aria-label="Name"><input type="color" class="form-color" id="t" aria-label="Colour"></div>""", "bottom-right", Direct: true),
        new("modal header", [".modal-header"],
            $"""<dialog class="modal" open id="outer" style="{Float}"><div class="modal-header" id="t"><h2>Title</h2></div><div class="modal-body">Body</div><div class="modal-footer"><button class="btn">Ok</button></div></dialog>"""),
        new("modal header in a form", [],
            $"""<dialog class="modal" open id="outer" style="{Float}"><form method="dialog"><div class="modal-header" id="t"><h2>Title</h2></div><div class="modal-body">Body</div><div class="modal-footer"><button class="btn">Ok</button></div></form></dialog>"""),
        new("modal footer", [".modal-footer"],
            $"""<dialog class="modal" open id="outer" style="{Float}"><div class="modal-header"><h2>Title</h2></div><div class="modal-body">Body</div><div class="modal-footer" id="t"><button class="btn">Ok</button></div></dialog>""", "bottom-left"),
        new("modal body without a header", [".modal-body:first-child"],
            $"""<dialog class="modal" open id="outer" style="{Float}"><div class="modal-body" id="t">Body</div><div class="modal-footer"><button class="btn">Ok</button></div></dialog>"""),
        new("modal body without a footer", [".modal-body:last-child"],
            $"""<dialog class="modal" open id="outer" style="{Float}"><div class="modal-header"><h2>Title</h2></div><div class="modal-body" id="t">Body</div></dialog>""", "bottom-left"),
        new("card row beside its actions", [".list--cards > li.list-item > .list-row", ".list--cards > .list-item > .list-row::before"],
            """<ul class="list list--cards" style="width:320px"><li class="list-item" id="outer"><a class="list-row" href="#" id="t"><span class="list-main"><span class="list-title">Reports</span></span></a><button class="btn btn--sm">More</button></li></ul>""", Direct: true),
        new("menu item", [".menu-item"],
            """<div class="menu" id="outer"><button class="menu-item" id="t" type="button">Export</button><button class="menu-item" type="button">Print</button></div>"""),
        new("menu check", [".menu > .form-check"],
            """<div class="menu" id="outer"><label class="form-check" id="t"><input type="checkbox"> Name</label></div>""", Direct: true),
        new("combo option", [".form-combo-option"],
            $"""<div class="form-combo-panel" id="outer" style="{Float}display:block;"><div class="form-combo-list" role="listbox" aria-label="People"><div class="form-combo-option" id="t" role="option">Alex</div><div class="form-combo-option" role="option">Sam</div></div></div>"""),
        new("combo more", [".form-combo-more"],
            $"""<div class="form-combo-panel" id="outer" style="{Float}display:block;"><div class="form-combo-list" role="listbox" aria-label="People"><div class="form-combo-option" role="option">Alex</div></div><button class="form-combo-more" id="t" type="button">More</button></div>""", "bottom-left"),
        new("listbox option", [".listbox [role=\"option\"]"],
            """<div class="listbox" id="outer" role="listbox" aria-label="Pick"><div role="option" id="t">Alex</div><div role="option">Sam</div></div>"""),
        new("palette item", [".palette-item"],
            """<div class="palette" id="outer" style="width:420px"><input class="palette-input" type="text" value="dis" readonly aria-label="Run a command"><ul class="palette-list" role="listbox" aria-label="Commands"><li role="presentation"><div class="palette-group">Orders</div></li><li role="presentation"><div class="palette-item" id="t" role="option" aria-selected="true"><i class="ri-send-plane-line"></i> <span>Dispatch this order</span></div></li><li role="presentation"><div class="palette-item" role="option" aria-selected="false"><span>Discard the draft</span></div></li></ul><div class="palette-footer"><span>Enter to run</span></div></div>"""),
        new("file selector button", [".form-input::file-selector-button"],
            """<input type="file" class="form-input" id="outer" aria-label="File">""", Pseudo: "::file-selector-button"),
        // Neither engine reports the colour swatch's computed corner, so it has no fixture;
        // `ConcentricCornerScanTests` holds the rule that rounds it to the pair its input declares.
        new("colour swatch", [".form-color::-webkit-color-swatch"], ""),
        // Measured in RoundnessTests: only Chromium draws the rows as boxes of the page.
        new("select option", [".form-select option"], ""),
        new("chat bubble code", [".chat-bubble pre"],
            """<div class="chat-bubble" id="outer" style="width:300px"><pre id="t">npm test</pre></div>"""),
        new("chat quote", [".chat-quote"],
            """<div class="chat-bubble" id="outer" style="width:300px"><span class="chat-quote" id="t"><strong>Sam</strong> Shall we ship?</span>Yes.</div>"""),
        new("card corner grip", [".card-resize--corner::before"],
            """<div class="card card--resizable" id="outer" style="width:300px;height:120px"><div class="card-body">Body</div><div class="card-resize card-resize--corner" id="t" role="separator" aria-label="Resize" tabindex="0"></div></div>""",
            "bottom-right", "::before", Direct: true),
        new("timeline corner", [".cal-timeline-corner"],
            """<div class="cal-timeline" id="outer" style="--cal-columns:3"><div class="cal-timeline-head"><span class="cal-timeline-corner" id="t">Dock</span><span class="cal-timeline-col">1</span><span class="cal-timeline-col">2</span><span class="cal-timeline-col">3</span></div><div class="cal-timeline-row"><span class="cal-timeline-label">Dock 1</span><div class="cal-timeline-cells" aria-hidden="true"><span></span><span></span><span></span></div></div></div>""", Direct: true),
        new("timeline label", [".cal-timeline-row:not(:has(~ .cal-timeline-row)) > .cal-timeline-label"],
            """<div class="cal-timeline" id="outer" style="--cal-columns:3"><div class="cal-timeline-head"><span class="cal-timeline-corner">Dock</span><span class="cal-timeline-col">1</span><span class="cal-timeline-col">2</span><span class="cal-timeline-col">3</span></div><div class="cal-timeline-row"><span class="cal-timeline-label" id="t">Dock 1</span><div class="cal-timeline-cells" aria-hidden="true"><span></span><span></span><span></span></div></div></div>""", "bottom-left", Direct: true),
        new("bottom bar item", [".bottombar--card .bottombar-item"],
            """<nav class="bottombar bottombar--card" style="position:static;width:320px" aria-label="Main"><div class="bottombar-items" id="outer"><a class="bottombar-item" id="t" href="#"><span class="bottombar-icon"><i class="ri-home-line"></i></span><span class="bottombar-label">Home</span></a><a class="bottombar-item" href="#"><span class="bottombar-icon"><i class="ri-user-line"></i></span><span class="bottombar-label">You</span></a></div></nav>"""),
        new("bottom bar start", [".bottombar--card .bottombar-item--start"],
            """<nav class="bottombar bottombar--card" style="position:static;width:320px" aria-label="Main"><div class="bottombar-items" id="outer"><a class="bottombar-item bottombar-item--start" id="t" href="#"><i class="ri-arrow-left-line"></i></a><a class="bottombar-item" href="#"><i class="ri-user-line"></i></a></div></nav>"""),
        new("bottom bar end", [".bottombar--card .bottombar-item--end"],
            """<nav class="bottombar bottombar--card" style="position:static;width:320px" aria-label="Main"><div class="bottombar-items" id="outer"><a class="bottombar-item" href="#"><i class="ri-user-line"></i></a><a class="bottombar-item bottombar-item--end" id="t" href="#"><i class="ri-arrow-right-line"></i></a></div></nav>""", "bottom-right"),
    ];
}
