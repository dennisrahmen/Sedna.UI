using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;

namespace Sedna.UI;

/// <summary>
/// Typed access to the <c>sednaUi</c> browser API from C#.
/// </summary>
/// <remarks>
/// <para>
/// Register it with <c>AddSednaUi</c> and inject it. Every member is a
/// JavaScript interop call, so <b>none of them can run during prerendering</b> —
/// call them from an event handler, or from
/// <c>OnAfterRenderAsync(firstRender: true)</c>. They deliberately do not swallow
/// the <see cref="InvalidOperationException"/> that prerendering raises: a call
/// that silently did nothing would be far harder to find than one that threw.
/// </para>
/// <para>
/// A function does not cross the interop boundary, so where the JavaScript surface
/// hands one over, the member here hands over data naming the same thing:
/// <see cref="ToastAsync"/> returns a <see cref="SednaToast"/> handle where
/// <c>toast()</c> returns a remover, and <see cref="SetTipsEnabledAsync"/> is a
/// boolean where <c>tips.gate</c> is a predicate.
/// </para>
/// </remarks>
public interface ISednaUi
{
    /// <summary>
    /// Shows a toast: a short line confirming something that already happened.
    /// </summary>
    /// <param name="message">The line to show. Inserted as text, never as markup.</param>
    /// <param name="kind">The semantic family, which chooses the icon and colour.</param>
    /// <param name="title">An optional bold first line.</param>
    /// <param name="timeoutMs">
    /// How long it stays, in milliseconds. <c>0</c> stays until dismissed, which is
    /// usually right for a failure.
    /// </param>
    /// <param name="dismissible">Whether to render the close button.</param>
    /// <param name="dismissLabel">
    /// The close button's accessible name for this toast. Unset uses
    /// <see cref="SednaUiOptions.ToastDismissLabel"/>.
    /// </param>
    /// <returns>
    /// The toast, once it is on the page: dismiss it early or replace what it says with the
    /// handle. An app with nothing more to say about it can ignore the result.
    /// </returns>
    /// <remarks>
    /// Anything the user must act on is an <c>.alert</c>, not a toast — a toast
    /// carrying a required action is an action nobody performs.
    /// </remarks>
    Task<SednaToast> ToastAsync(
        string message,
        ToastKind kind = ToastKind.Info,
        string? title = null,
        int timeoutMs = 4000,
        bool dismissible = true,
        string? dismissLabel = null);

    /// <summary>
    /// Shows a toast the app wrote in a <c>&lt;template&gt;</c> — a notification card whose body
    /// opens the record it is about, with buttons of its own — in the library's one toast stack.
    /// </summary>
    /// <param name="templateId">
    /// The <c>id</c> of the <c>&lt;template&gt;</c>. Its first element is the toast: a
    /// <c>.toast</c> with the app's own icon, words and controls.
    /// </param>
    /// <param name="data">
    /// Text for the template's <c>data-*</c> slots, by slot name: <c>title</c> fills every
    /// <c>[data-title]</c>, as text, never as markup. A slot with no text is removed. <c>href</c>
    /// is the <c>href</c> of the <c>[data-href]</c> link instead.
    /// </param>
    /// <param name="timeoutMs">How long it stays, in milliseconds. <c>0</c> stays until the reader deals with it.</param>
    /// <returns>
    /// The toast, once it is on the page — await <see cref="SednaToast.ResultAsync"/> for the control
    /// the reader pressed — or <see langword="null"/> when no <c>&lt;template&gt;</c> has that id.
    /// </returns>
    /// <remarks>
    /// <para>
    /// A presenter: every element and every word on screen is the app's. The stack is the
    /// library's, so the toast has what every toast has — the top layer above an open modal, the
    /// hold on its timer while the pointer or the focus is on it, and one corner shared with
    /// every other toast — and never collides with a second stack.
    /// </para>
    /// <para>
    /// A control with <c>data-toast-value</c> ends the toast with that value, and a
    /// <c>.toast-close</c> ends it with none. A link keeps navigating.
    /// </para>
    /// </remarks>
    Task<SednaToast?> PresentToastAsync(string templateId, IReadOnlyDictionary<string, string?>? data = null, int timeoutMs = 4000);

    /// <summary>
    /// Opens a <c>&lt;dialog&gt;</c> the app wrote — a <c>.modal</c>, a <c>.drawer</c> or a
    /// <c>.sheet</c> — with the platform's own <c>showModal()</c>, and waits for it to close.
    /// </summary>
    /// <param name="elementId">The <c>id</c> of the <c>&lt;dialog&gt;</c>.</param>
    /// <param name="cancellationToken">
    /// Stops the wait and closes the dialog. Passed through to the interop call, which is
    /// what exempts it from Blazor's one-minute interop timeout — without a token, a dialog
    /// the reader left open for a minute would throw into the caller.
    /// </param>
    /// <returns>
    /// The dialog's <c>returnValue</c> once it closes — the <c>value</c> of the
    /// <c>&lt;form method="dialog"&gt;</c> button that closed it, or what
    /// <see cref="CloseModalAsync"/> passed — or <see langword="null"/> when it closed
    /// without one: <kbd>Escape</kbd>, a close with no value, or a button whose value is
    /// empty.
    /// </returns>
    /// <remarks>
    /// <para>
    /// This is what makes a dialog a dialog: the top layer, a focus trap,
    /// Escape-to-close and inert content behind it, all four from the browser. A
    /// panel behind an <c>@if</c> has none of them.
    /// </para>
    /// <para>
    /// The markup, the classes, the wording and the styling are the app's; this only
    /// presents it. A confirmation is therefore a <c>.modal--sm</c> the app writes, with a
    /// <c>&lt;form method="dialog"&gt;</c> whose buttons carry values, and one comparison
    /// on the result. For a dialog that is its own component and hands back a typed
    /// result, use <see cref="ISednaOverlays"/>.
    /// </para>
    /// <para>
    /// A <c>.drawer</c> or <c>.sheet</c> that carries <c>data-modeless</c> is opened with
    /// <c>show()</c> instead: no backdrop and no focus trap, and the page behind it stays
    /// usable. It is awaited the same way, and <kbd>Escape</kbd> with the focus inside it
    /// closes it.
    /// </para>
    /// <para>
    /// A second call on a dialog that is already open joins the first wait. An id that is
    /// not a <c>&lt;dialog&gt;</c> completes with <see langword="null"/> and a console
    /// warning rather than an exception, because an exception crossing the interop
    /// boundary from a Blazor handler tears down the circuit.
    /// </para>
    /// </remarks>
    Task<string?> ShowModalAsync(string elementId, CancellationToken cancellationToken = default);

    /// <summary>Closes a <c>&lt;dialog&gt;</c> opened with <see cref="ShowModalAsync"/>.</summary>
    /// <param name="elementId">The <c>id</c> of the <c>&lt;dialog&gt;</c>.</param>
    /// <param name="returnValue">
    /// Optional value to set as the dialog's <c>returnValue</c>, which is what the
    /// waiting <see cref="ShowModalAsync"/> completes with — the same place a
    /// <c>&lt;form method="dialog"&gt;</c> puts its submitter's value.
    /// </param>
    /// <returns>A task that completes once it is closed.</returns>
    /// <remarks>
    /// Not needed for Escape or for a <c>&lt;form method="dialog"&gt;</c> submit: the
    /// platform closes the dialog itself in both cases. This is for a Close button
    /// that is not a dialog-method submitter, and for closing from C# after work
    /// completes.
    /// </remarks>
    Task CloseModalAsync(string elementId, string? returnValue = null);

    /// <summary>
    /// Starts a spotlight step: the app's <c>.spotlight-hole</c> and bubble follow the target
    /// while the page scrolls, resizes and re-renders.
    /// </summary>
    /// <param name="hole">The app's <c>.spotlight-hole</c>, as a CSS selector.</param>
    /// <param name="target">What to highlight, as a CSS selector. Several matches are unioned.</param>
    /// <param name="options">Padding, the bubble and its placement, and the lock.</param>
    /// <returns>
    /// The live step. Call <see cref="SednaSpotlight.UpdateAsync"/> after every render, and
    /// dispose it when the step ends.
    /// </returns>
    /// <remarks>
    /// A presenter: the hole, the bubble, its words and the sequence of steps are all the
    /// app's markup and state. This measures and positions them, which is the only part the
    /// browser alone knows. The hole is placed against its offset parent, which has to be
    /// positioned.
    /// </remarks>
    Task<SednaSpotlight> FollowSpotlightAsync(string hole, string target, SpotlightOptions? options = null);

    /// <summary>
    /// Turns hover hints on or off for the whole page — for a reader who switched them off in
    /// the app's settings, or while a tour owns their attention.
    /// </summary>
    /// <param name="enabled">False hides any hint showing and shows no more until set true.</param>
    /// <returns>A task that completes once the setting is applied.</returns>
    /// <remarks>
    /// The C# form of <c>sednaUi.tips.gate</c>. The gate is a predicate, and a function does
    /// not cross the interop boundary; the common reason to gate hints is a boolean the app
    /// already holds, and this is that boolean. Both apply: a hint shows only when enabled
    /// and when the gate, if any, allows it.
    /// </remarks>
    Task SetTipsEnabledAsync(bool enabled);

    /// <summary>Copies text to the clipboard.</summary>
    /// <remarks>
    /// Uses the asynchronous Clipboard API, which needs a secure context: https or localhost.
    /// Elsewhere, or when the page is not focused or the reader refused, the answer is false.
    /// </remarks>
    /// <param name="text">The text to copy.</param>
    /// <returns><see langword="true"/> if the browser allowed it.</returns>
    Task<bool> CopyTextAsync(string text);

    /// <summary>
    /// Wires every <c>.md-editor</c> in the document that is not wired yet.
    /// </summary>
    /// <returns>A task that completes once they are.</returns>
    /// <remarks>
    /// <para>
    /// The toolbar, the live preview and the Write/Preview switch are all behaviour, so
    /// an editor that nothing has called this for renders correctly and does nothing.
    /// Call it from <c>OnAfterRenderAsync</c>; it is idempotent per editor, so calling
    /// it again after a re-render only picks up editors that are new.
    /// </para>
    /// <para>
    /// It takes no element, because an app should not have to hold a reference to each
    /// editor to make it work. The textarea keeps its own value through
    /// <c>@bind:event="oninput"</c> — toolbar edits mutate it and dispatch a bubbling
    /// <c>input</c> event, which Blazor's own binding picks up.
    /// </para>
    /// </remarks>
    Task InitMarkdownAsync();

    /// <summary>
    /// Replaces the selection in a <c>.md-editor</c>'s textarea with <paramref name="text"/>
    /// and leaves the caret right after it.
    /// </summary>
    /// <param name="textarea">The editor's <c>[data-md-input]</c> textarea, captured with <c>@ref</c>.</param>
    /// <param name="text">
    /// The text to insert, exactly as given — a Markdown link the app built from its own
    /// picker, a snippet, a signature. Nothing is wrapped or escaped.
    /// </param>
    /// <returns>A task that completes once the text is in the field.</returns>
    /// <remarks>
    /// <para>
    /// What a binding cannot do: assigning the bound field replaces the whole value and
    /// puts the caret at the end, where this types at the reader's caret. The edit then
    /// reaches the field the way a toolbar command does — a bubbling <c>input</c> event,
    /// which <c>@bind:event="oninput"</c> picks up — and focus returns to the textarea.
    /// </para>
    /// <para>
    /// Call it after a dialog opened from the editor's toolbar closes: a textarea keeps its
    /// selection while focus is elsewhere, so the text lands where the caret was rather than
    /// at the end. With no selection it inserts at the caret.
    /// </para>
    /// </remarks>
    Task InsertMarkdownAsync(ElementReference textarea, string text);

    /// <summary>
    /// Opens a file pasted or dropped on a <c>.md-editor</c>'s textarea, by the id its
    /// <c>sedna-md-file</c> event named, for the app to upload.
    /// </summary>
    /// <param name="textarea">The editor's <c>[data-md-input]</c> textarea, captured with <c>@ref</c>.</param>
    /// <param name="fileId">An id from <see cref="SednaMarkdownFileEventArgs.Files"/>.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>
    /// The file's bytes as a stream reference — <c>OpenReadStream(maxAllowedSize)</c> reads them —
    /// or null when the editor has let the file go; it keeps the last few that arrived.
    /// </returns>
    /// <remarks>
    /// The app takes the files by cancelling the event (<c>@onsedna-md-file:preventDefault</c>),
    /// uploads each and answers with <see cref="InsertMarkdownAsync"/> and the Markdown for the
    /// address it uploaded to — <c>![description](address)</c> for a picture.
    /// </remarks>
    Task<IJSStreamReference?> OpenMarkdownFileAsync(ElementReference textarea, string fileId, CancellationToken cancellationToken = default);

    /// <summary>Reads the stored theme, variant, colour-blind, contrast, density, direction and language settings.</summary>
    /// <returns>The settings currently applied.</returns>
    Task<SednaUiSettings> LoadSettingsAsync();

    /// <summary>
    /// Stores one setting and applies it immediately.
    /// </summary>
    /// <param name="key">
    /// One of <c>theme</c>, <c>variant</c>, <c>cvd</c>, <c>contrast</c>, <c>density</c>,
    /// <c>dir</c>, <c>lang</c>, or a name listed in the boot script's <c>data-app-attrs</c>.
    /// </param>
    /// <param name="value">
    /// <c>theme</c> takes a theme name (nothing stored falls back to
    /// <see cref="SednaUiOptions.Default"/>);
    /// <c>variant</c> takes <c>dark</c>, <c>light</c>, or <c>system</c> to follow
    /// <c>prefers-color-scheme</c> live; <c>cvd</c> takes <c>1</c> or anything else
    /// for off; <c>contrast</c> takes <c>more</c>, <c>off</c>, or <c>system</c> to follow the
    /// reader's device; <c>density</c> takes <c>compact</c>, <c>touch</c> or anything else for the
    /// default; <c>dir</c> takes <c>ltr</c> or <c>rtl</c>; <c>lang</c> takes a two-letter code.
    /// A name the boot script's <c>data-app-attrs</c> lists is the app's own preference: it is
    /// stored under the same prefix and mirrored to <c>&lt;html data-app-&lt;name&gt;&gt;</c>.
    /// <see langword="null"/> forgets the reader's choice: the stored value is removed and the
    /// setting is the app's default again.
    /// </param>
    /// <returns>A task that completes once the setting is stored and applied.</returns>
    Task SaveSettingAsync(string key, string? value);

    /// <summary>Pushes the configured options to the browser.</summary>
    /// <returns>A task that completes once the options are applied.</returns>
    /// <remarks>
    /// One of them is <see cref="SednaUiOptions.Default"/>, the theme that applies with nothing
    /// stored. The boot script runs long before this and reads its own copy from
    /// <c>data-theme-default</c>, so an app whose default is not <c>sedna</c> sets that attribute
    /// too — otherwise the first paint of a first visit carries the wrong theme name.
    /// </remarks>
    Task ConfigureAsync();

    /// <summary>Replaces the command palette's whole command list.</summary>
    /// <param name="commands">
    /// The commands now available. Call this whenever that changes — after a
    /// permission check, or on navigation.
    /// </param>
    /// <returns>A task that completes once the list is registered.</returns>
    /// <remarks>
    /// Until at least one command is registered, Ctrl/Cmd-K is left to the browser, unless the
    /// palette is one whose rows the app renders (<c>data-palette-source="server"</c>).
    /// </remarks>
    Task RegisterCommandsAsync(IReadOnlyList<PaletteCommand> commands);

    /// <summary>Ranks the commands registered on the root page against a query, best first.</summary>
    /// <param name="query">The search text. Empty returns every root command in registration order.</param>
    /// <returns>The matching commands.</returns>
    /// <remarks>For an app that wants the palette's ranking in its own UI.</remarks>
    Task<IReadOnlyList<PaletteCommand>> RankCommandsAsync(string query);

    /// <summary>Opens the command palette.</summary>
    /// <returns>A task that completes once it is open.</returns>
    Task OpenPaletteAsync();

    /// <summary>Closes the command palette.</summary>
    /// <returns>A task that completes once it is closed.</returns>
    Task ClosePaletteAsync();

    /// <summary>Replaces the header search's whole index.</summary>
    /// <param name="items">Everything the search can find. Call this whenever that changes.</param>
    /// <returns>A task that completes once the index is registered.</returns>
    /// <remarks>
    /// Until at least one item is registered, an input marked <c>data-search</c>
    /// behaves as a plain text box. An app rendering its own results with the
    /// <c>.search-*</c> classes registers none and adds <c>data-search-source="server"</c>.
    /// </remarks>
    Task RegisterSearchAsync(IReadOnlyList<SearchItem> items);

    /// <summary>Ranks the registered search index against a query, best first.</summary>
    /// <param name="query">The search text. Empty returns nothing.</param>
    /// <returns>Every match, best first. The dropdown's own cut is not applied.</returns>
    Task<IReadOnlyList<SearchItem>> RankSearchAsync(string query);

    /// <summary>Closes the header search's result panel.</summary>
    /// <returns>A task that completes once it is closed.</returns>
    /// <remarks>
    /// Call after navigating: the panel is anchored to a box the router may have
    /// just moved, and a result list for the previous page is worse than none.
    /// </remarks>
    Task CloseSearchAsync();

    /// <summary>Hides the hover hint, if one is showing.</summary>
    /// <returns>A task that completes once it is hidden.</returns>
    /// <remarks>Call after navigating, so a hint does not outlive the element it described.</remarks>
    Task HideTipsAsync();

    /// <summary>Closes every open dropdown menu.</summary>
    /// <returns>A task that completes once they are closed.</returns>
    /// <remarks>Call after navigating: a menu can otherwise survive a back-navigation.</remarks>
    Task CloseMenusAsync();

    /// <summary>
    /// Opens a <c>.menu[popover]</c> the app wrote at a point on screen — where the reader
    /// right-clicked — as <c>data-menu-context</c> does, for a menu the app decides to open
    /// after checks of its own.
    /// </summary>
    /// <param name="menuId">The <c>id</c> of the <c>.menu</c>, which carries <c>popover</c>.</param>
    /// <param name="clientX">The point's x in viewport pixels: <c>MouseEventArgs.ClientX</c>.</param>
    /// <param name="clientY">The point's y in viewport pixels: <c>MouseEventArgs.ClientY</c>.</param>
    /// <param name="targetId">
    /// The <c>id</c> of the element the menu is about, which carries
    /// <c>data-menu-context-target</c> while it is open. A scroll that moves it closes the menu;
    /// without one, any scroll outside the menu does.
    /// </param>
    /// <returns>
    /// <see langword="true"/> once the menu is opening; <see langword="false"/> when no
    /// <c>popover</c> element has that id.
    /// </returns>
    /// <remarks>
    /// The panel flips at the screen's edges in CSS, the focus moves to its first item, and an
    /// outside click and <kbd>Escape</kbd> close it — the platform's own popover behaviour.
    /// Call it from an <c>@oncontextmenu</c> handler with <c>@oncontextmenu:preventDefault</c>.
    /// </remarks>
    Task<bool> OpenMenuAtAsync(string menuId, double clientX, double clientY, string? targetId = null);

    /// <summary>
    /// Moves a draggable item to a place in a zone the way a drop would, for a button the app
    /// writes where dragging is not the only way to reorder.
    /// </summary>
    /// <param name="item">The item's <c>data-drag-item</c>.</param>
    /// <param name="zone">The <c>data-drag-zone</c> it goes to; the zone it is in to reorder.</param>
    /// <param name="index">
    /// Where it goes in <paramref name="zone"/> once it has left the zone it is in, as
    /// <c>index</c> in <c>sedna-drop</c>; null for the end.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the item moved; <see langword="false"/> when it did not —
    /// the item or the zone is not there, the zone does not take it, a
    /// <c>sedna-dragstart</c> handler cancelled it, or it is already in that place.
    /// </returns>
    /// <remarks>
    /// The same <c>sedna-dragstart</c>, <c>sedna-drop</c> and <c>sedna-dragend</c> a drag sends
    /// arrive, with <c>keyboard</c> false, and the app moves the item in its own list as it
    /// does for a drag. The script moves no node. A panel grid is arranged by dragging or by
    /// its own keys and is not moved this way.
    /// </remarks>
    Task<bool> MoveDragItemAsync(string item, string zone, int? index = null);

    /// <summary>
    /// Grows or shrinks what a <c>[data-resize]</c> handle resizes by steps, as a button the app
    /// writes would, where dragging is not the only way to resize.
    /// </summary>
    /// <param name="handle">The handle's element.</param>
    /// <param name="steps">
    /// Steps of the handle's <c>data-resize-step</c> — cells on a panel grid — to grow it by;
    /// negative to shrink it.
    /// </param>
    /// <returns><see langword="true"/> when the handle could move.</returns>
    /// <remarks>
    /// Within the handle's bounds, and the same <c>sedna-resize</c> a drag that ended there
    /// sends, folding included where the handle folds.
    /// </remarks>
    Task<bool> ResizeByStepsAsync(ElementReference handle, double steps);

    /// <summary>
    /// Goes to a row of a <c>data-row-select</c> grid by its number in the whole list and picks it
    /// alone, as an arrow key does: the answer to <c>sedna-row-find</c>.
    /// </summary>
    /// <param name="gridId">The grid's <c>id</c>.</param>
    /// <param name="index">The row, from 0. One that is not in the page is scrolled to.</param>
    Task GoToRowAsync(string gridId, int index);

    /// <summary>
    /// Moves an open <c>dialog.modal</c> that carries <c>data-movable</c>, as a button the app writes
    /// would, where dragging its header is not the only way to move it.
    /// </summary>
    /// <param name="id">The dialog's id.</param>
    /// <param name="x">Pixels to the right; negative to the left.</param>
    /// <param name="y">Pixels down; negative up.</param>
    /// <returns><see langword="true"/> when the dialog moved.</returns>
    /// <remarks>Within the same bounds as a drag: the header never leaves the window.</remarks>
    Task<bool> MoveDialogAsync(string id, double x, double y);

    /// <summary>Puts a dialog moved by the reader or by <see cref="MoveDialogAsync"/> back where it opens.</summary>
    /// <param name="id">The dialog's id.</param>
    /// <returns><see langword="true"/> when the dialog had been moved.</returns>
    Task<bool> ResetDialogPositionAsync(string id);

    /// <summary>Scrolls the frame's page column back to the top.</summary>
    /// <returns>A task that completes once it is scrolled.</returns>
    /// <remarks>
    /// <c>.page</c> is the only scroll container in the frame, so the window's own
    /// scroll position never moves and nothing the router does resets it. Without this,
    /// navigating leaves the new page at the offset the previous one was scrolled to.
    /// Call it from a <c>LocationChanged</c> handler. After Back or Forward it puts the page where
    /// the reader left it instead, as the browser does for a page that scrolls in the window.
    /// </remarks>
    Task ScrollPageTopAsync();

    /// <summary>Scrolls an element to the upper third of what scrolls round it, and leaves focus where it is.</summary>
    /// <param name="element">The element to show: a passage, a row, a message.</param>
    /// <param name="scrollPage">
    /// <see langword="true"/> to scroll what is further out as well, up to the page. By default only the
    /// nearest scroller moves, and nothing does where that is the page itself.
    /// </param>
    /// <returns><see langword="false"/> when the element is not on the page or is not drawn.</returns>
    /// <remarks>
    /// For what a reader looks at without leaving where they are: the passage a citation refers to, the
    /// match "next" stopped at. Sticky heads, <c>scroll-padding</c> and <c>scroll-margin</c> are kept clear;
    /// an element that already stands in the upper third is not moved, and one taller than it starts at the
    /// top. It glides, or jumps for a reader who asked for less motion. Mark the passage with
    /// <c>&lt;mark aria-current="true"&gt;</c>. To take the reader along, link to a fragment instead.
    /// Call it once the element is rendered.
    /// </remarks>
    Task<bool> ScrollToAsync(ElementReference element, bool scrollPage = false);

    /// <summary>Scrolls the element with an id to the upper third of what scrolls round it, and leaves focus where it is.</summary>
    /// <param name="elementId">The element's id.</param>
    /// <param name="scrollPage">
    /// <see langword="true"/> to scroll what is further out as well, up to the page. By default only the
    /// nearest scroller moves, and nothing does where that is the page itself.
    /// </param>
    /// <returns><see langword="false"/> when no element has that id, or it is not drawn.</returns>
    /// <remarks>As <see cref="ScrollToAsync(ElementReference, bool)"/>.</remarks>
    Task<bool> ScrollToAsync(string elementId, bool scrollPage = false);

    /// <summary>Selects a tab by its own id or by the id of the panel it controls.</summary>
    /// <param name="tabOrPanelId">The tab's id, or its <c>aria-controls</c> target.</param>
    /// <returns>A task that completes once the tab is selected.</returns>
    Task SelectTabAsync(string tabOrPanelId);

    /// <summary>Opens a URL in a new tab, with <c>noopener</c>.</summary>
    /// <remarks>
    /// A web address (http, https or relative) or a <c>blob:</c> address, which is how a file the
    /// page generated is opened. Any other scheme, <c>javascript:</c> above all, and an empty
    /// address are refused and no tab is opened. A relative address resolves against the document's base.
    /// </remarks>
    /// <param name="url">Where to go.</param>
    /// <returns><see langword="true"/> if a tab was asked for, <see langword="false"/> if the address was refused.</returns>
    Task<bool> OpenTabAsync(string url);

    /// <summary>Reads the viewport width in CSS pixels.</summary>
    /// <returns>The width.</returns>
    /// <remarks>
    /// For a decision the server has to make. Do not use it to reimplement a media
    /// query — the stylesheet's breakpoints are the only ones that stay in step. The
    /// stylesheet's breakpoints are in rem, so to compare the width with one, divide it by
    /// the size of a rem in the browser's own settings, 16 CSS pixels unless the reader
    /// changed it; a page that sets its own <c>html</c> font size does not move a media
    /// query, so the root size of the page is not that divisor.
    /// </remarks>
    Task<int> ViewportWidthAsync();

    /// <summary>Reads the browser's time zone as an IANA id, such as <c>Europe/Lisbon</c>.</summary>
    /// <returns>The id, or <see langword="null"/> where the browser does not report one.</returns>
    /// <remarks>
    /// <para>
    /// An id, never an offset: an offset is only true until that zone's next
    /// transition. Turn it into a <see cref="TimeZoneInfo"/> with
    /// <c>TimeZoneInfo.TryFindSystemTimeZoneById</c>, which takes IANA ids on every
    /// platform, and render stored UTC instants through it.
    /// </para>
    /// <para>
    /// This and <c>data-tz-cookie</c> on the boot script answer the same question at
    /// two different moments, and an app that renders instants wants both: the cookie
    /// is what the <b>first server render</b> reads, and this is what a <b>circuit</b>
    /// reads. A first visit carries no cookie at all, and a navigation in Blazor
    /// Server is not an HTTP request — so without this a new browser stays on the
    /// fallback zone until the reader reloads.
    /// </para>
    /// <para>
    /// It is read from <c>Intl</c> at call time and stored nowhere, so a reader who
    /// travels is answered correctly on the next call.
    /// </para>
    /// </remarks>
    Task<string?> GetTimeZoneAsync();

    /// <summary>Reads a <c>localStorage</c> value.</summary>
    /// <param name="key">The raw key. The library's storage prefix is <b>not</b> applied.</param>
    /// <returns>The value, or null when absent or when storage is blocked.</returns>
    Task<string?> GetItemAsync(string key);

    /// <summary>Writes a <c>localStorage</c> value.</summary>
    /// <param name="key">The raw key. The library's storage prefix is <b>not</b> applied.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the key.</param>
    /// <returns>A task that completes once the write is attempted.</returns>
    Task SetItemAsync(string key, string? value);

    /// <summary>Asks the browser for permission to show desktop notifications.</summary>
    /// <param name="cancellationToken">
    /// Stops waiting for the reader's answer. The prompt can stay open for as long as the
    /// reader leaves it, so the call is not subject to Blazor's one-minute interop timeout.
    /// </param>
    /// <returns><see langword="true"/> if permission was granted.</returns>
    /// <remarks>Must be called from a user gesture, or browsers refuse it outright.</remarks>
    Task<bool> RequestNotifyAsync(CancellationToken cancellationToken = default);

    /// <summary>Shows a desktop notification, if permission was granted.</summary>
    /// <param name="title">The notification's title.</param>
    /// <param name="body">Optional detail.</param>
    /// <returns>A task that completes once it is requested. Best effort.</returns>
    Task NotifyAsync(string title, string? body = null);

    /// <summary>Plays a short attention tone.</summary>
    /// <returns>A task that completes once it is requested. Best effort; ships no asset.</returns>
    Task PingAsync();
}
