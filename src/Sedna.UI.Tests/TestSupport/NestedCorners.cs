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
/// <param name="Pseudo">The pseudo-element of <c>#t</c> that is rounded, or empty.</param>
/// <param name="Slack">Pixels the real room may exceed the declared gap by, for a part a flex row centres in a taller box.</param>
/// <param name="Parent">True when the part declares <c>--outer-radius</c> for children of its own.</param>
internal sealed record NestedCorner(
    string Name, string[] Selectors, string Html, string Corner = "top-left", string Pseudo = "", bool Parent = false, double Slack = 0)
{
    public override string ToString() => Name;

    private const string Float = "position:static;inset:auto;margin:0;transform:none;";

    /// <summary>
    /// Every part in the library that nests a rounded part. A rule that reads
    /// <c>--radius-inner</c> and is not named here fails <c>ConcentricCornerScanTests</c>, and a row
    /// here fails <c>ConcentricCornerTests</c> unless its corner is <c>max(0, outer − gap)</c>.
    /// </summary>
    public static readonly NestedCorner[] All =
    [
        new("segmented option", [".segmented-option"],
            """<div class="segmented" id="outer"><label class="segmented-option" id="t"><input type="radio" name="s" checked> One</label><label class="segmented-option"><input type="radio" name="s"> Two</label></div>"""),
        new("choice tile art", [".choice-tile-art"],
            """<label class="choice-tile" id="outer" style="width:220px"><input type="radio" name="c"><div class="choice-tile-art" id="t">A</div><span class="choice-tile-title">Title</span></label>"""),
        new("input group start", [".input-group > :first-child"],
            """<div class="input-group" id="outer" style="width:300px"><span class="input-affix" id="t">https://</span><input class="form-input" aria-label="Host"></div>"""),
        new("input group end", [".input-group > :last-child"],
            """<div class="input-group" id="outer" style="width:300px"><input class="form-input" aria-label="Host"><span class="input-affix" id="t">.example.com</span></div>""", "bottom-right"),
        new("modal header", [".modal-header"],
            $"""<dialog class="modal" open id="outer" style="{Float}"><div class="modal-header" id="t"><h2>Title</h2></div><div class="modal-body">Body</div><div class="modal-footer"><button class="btn">Ok</button></div></dialog>"""),
        new("modal footer", [".modal-footer"],
            $"""<dialog class="modal" open id="outer" style="{Float}"><div class="modal-header"><h2>Title</h2></div><div class="modal-body">Body</div><div class="modal-footer" id="t"><button class="btn">Ok</button></div></dialog>""", "bottom-left"),
        new("menu item", [".menu-item"],
            """<div class="menu" id="outer"><button class="menu-item" id="t" type="button">Export</button><button class="menu-item" type="button">Print</button></div>"""),
        new("menu check", [".menu > .form-check"],
            """<div class="menu" id="outer"><label class="form-check" id="t"><input type="checkbox"> Name</label></div>"""),
        new("combo option", [".form-combo-option"],
            $"""<div class="form-combo-panel" id="outer" style="{Float}display:block;"><div class="form-combo-option" id="t" role="option">Alex</div></div>"""),
        new("combo more", [".form-combo-more"],
            $"""<div class="form-combo-panel" id="outer" style="{Float}display:block;"><div class="form-combo-option" role="option">Alex</div><button class="form-combo-more" id="t" type="button">More</button></div>""", "bottom-left"),
        new("combo chip", [".form-combo-box > .chip"],
            """<div class="form-combo-box" id="outer" style="width:300px"><span class="chip" id="t">Alex</span></div>""", Slack: 1.5),
        new("listbox option", [".listbox [role=\"option\"]"],
            """<div class="listbox" id="outer" role="listbox" aria-label="Pick"><div role="option" id="t">Alex</div><div role="option">Sam</div></div>"""),
        new("palette item", [".palette-item"],
            """<div class="palette" id="outer" style="width:420px"><ul class="palette-list"><li class="palette-item" id="t">Open orders</li></ul></div>"""),
        new("file selector button", [".form-input::file-selector-button"],
            """<input type="file" class="form-input" id="outer" aria-label="File">""", Pseudo: "::file-selector-button"),
        // Neither engine reports the colour swatch's computed corner, so it has no fixture;
        // `ConcentricCornerScanTests` holds the rule that rounds it to the pair its input declares.
        new("colour swatch", [".form-color::-webkit-color-swatch", ".form-color::-moz-color-swatch"], ""),
        new("chat bubble code", [".chat-bubble pre"],
            """<div class="chat-bubble" id="outer" style="width:300px"><pre id="t">npm test</pre></div>"""),
        new("chat quote", [".chat-quote"],
            """<div class="chat-bubble" id="outer" style="width:300px"><span class="chat-quote" id="t"><strong>Sam</strong> Shall we ship?</span>Yes.</div>"""),
        new("card corner grip", [".card-resize--corner::before"],
            """<div class="card card--resizable" id="outer" style="width:300px;height:120px"><div class="card-body">Body</div><button class="card-resize card-resize--corner" id="t" type="button" aria-label="Resize"></button></div>""",
            "bottom-right", "::before"),
        new("card body alert", [".card-body > :is(.alert, .callout, .code-block:not(.code-block--flush))"],
            """<div class="card" id="outer" style="width:360px"><div class="card-body" id="par"><div class="alert" id="t">Saved</div></div></div>"""),
        new("card body callout", [],
            """<div class="card" id="outer" style="width:360px"><div class="card-body" id="par"><div class="callout" id="t">Note</div></div></div>"""),
        new("card body code block", [],
            """<div class="card" id="outer" style="width:360px"><div class="card-body" id="par"><div class="code-block" id="t"><pre>x</pre></div></div></div>"""),
        new("card in card body", [".card-body > .card"],
            """<div class="card" id="outer" style="width:360px"><div class="card-body" id="par"><div class="card" id="t"><div class="card-body">Inner</div></div></div></div>""", Parent: true),
        new("flush card body alert", [],
            """<div class="card" id="outer" style="width:360px"><div class="card-body card-body--flush" id="par"><div class="alert" id="t">Saved</div></div></div>"""),
        new("timeline corner", [".cal-timeline-corner"],
            """<div class="cal-timeline" id="outer" style="--cal-columns:3"><div class="cal-timeline-head"><span class="cal-timeline-corner" id="t">Dock</span><span class="cal-timeline-col">1</span><span class="cal-timeline-col">2</span><span class="cal-timeline-col">3</span></div><div class="cal-timeline-row"><span class="cal-timeline-label">Dock 1</span><div class="cal-timeline-cells" aria-hidden="true"><span></span><span></span><span></span></div></div></div>"""),
        new("timeline label", [".cal-timeline-row:not(:has(~ .cal-timeline-row)) > .cal-timeline-label"],
            """<div class="cal-timeline" id="outer" style="--cal-columns:3"><div class="cal-timeline-head"><span class="cal-timeline-corner">Dock</span><span class="cal-timeline-col">1</span><span class="cal-timeline-col">2</span><span class="cal-timeline-col">3</span></div><div class="cal-timeline-row"><span class="cal-timeline-label" id="t">Dock 1</span><div class="cal-timeline-cells" aria-hidden="true"><span></span><span></span><span></span></div></div></div>""", "bottom-left"),
        new("bottom bar item", [".bottombar--card .bottombar-item"],
            """<nav class="bottombar bottombar--card" style="position:static;width:320px" aria-label="Main"><div class="bottombar-items" id="outer"><a class="bottombar-item" id="t" href="#"><span class="bottombar-icon"><i class="ri-home-line"></i></span><span class="bottombar-label">Home</span></a><a class="bottombar-item" href="#"><span class="bottombar-icon"><i class="ri-user-line"></i></span><span class="bottombar-label">You</span></a></div></nav>"""),
        new("bottom bar start", [".bottombar--card .bottombar-item--start"],
            """<nav class="bottombar bottombar--card" style="position:static;width:320px" aria-label="Main"><div class="bottombar-items" id="outer"><a class="bottombar-item bottombar-item--start" id="t" href="#"><i class="ri-arrow-left-line"></i></a><a class="bottombar-item" href="#"><i class="ri-user-line"></i></a></div></nav>"""),
        new("bottom bar end", [".bottombar--card .bottombar-item--end"],
            """<nav class="bottombar bottombar--card" style="position:static;width:320px" aria-label="Main"><div class="bottombar-items" id="outer"><a class="bottombar-item" href="#"><i class="ri-user-line"></i></a><a class="bottombar-item bottombar-item--end" id="t" href="#"><i class="ri-arrow-right-line"></i></a></div></nav>""", "bottom-right"),
        new("editor toolbar", [".editor-toolbar > :first-child"],
            """<div class="editor" id="outer" style="width:360px"><div class="editor-toolbar" id="par"><button class="btn btn--ghost btn--icon btn--sm" id="t" type="button" aria-label="Bold"><i class="ri-bold"></i></button><button class="btn btn--ghost btn--icon btn--sm" type="button" aria-label="Italic"><i class="ri-italic"></i></button></div><div class="editor-body"><p>Text</p></div></div>"""),
        new("markdown toolbar", [".md-toolbar > :first-child"],
            """<div class="md-editor" id="outer" style="width:360px"><div class="md-toolbar" id="par"><button class="md-tool" id="t" type="button" aria-label="Bold"><i class="ri-bold"></i></button><button class="md-tool" type="button" aria-label="Italic"><i class="ri-italic"></i></button></div></div>"""),
    ];
}
