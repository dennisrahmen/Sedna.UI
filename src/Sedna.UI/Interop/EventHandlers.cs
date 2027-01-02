using Microsoft.AspNetCore.Components;

namespace Sedna.UI;

/// <summary>
/// Makes the events <c>Sedna.UI.js</c> dispatches bindable from Razor, with their data:
/// drag and drop — <c>@onsedna-drop</c>, <c>@onsedna-dragstart</c>, <c>@onsedna-dragend</c> — and
/// the graph — <c>@onsedna-graph-select</c>, <c>-open</c>, <c>-hover</c>, <c>-context</c>,
/// <c>-connect</c>, <c>-edge</c>, <c>-expand</c>, <c>-collapse</c>, <c>-change</c> and <c>-ready</c> — and the
/// rich-text editor — <c>@onsedna-editor-change</c>, <c>-ready</c>, <c>-media</c>,
/// <c>-mention</c> and <c>-file</c> — a chart's point chosen, <c>@onsedna-chart-select</c> — a plan changed in a Gantt
/// chart, <c>@onsedna-gantt-change</c>, <c>-link</c> and <c>-select</c> — a pane or a diagram following what is newest,
/// <c>@onsedna-follow</c> — a tree, <c>@onsedna-tree-expand</c>, <c>-collapse</c>,
/// <c>-select</c> and <c>-check</c> — a handle that finished resizing, <c>@onsedna-resize</c> — an
/// option chosen in a listbox, <c>@onsedna-listbox-select</c> — items moved between two lists,
/// <c>@onsedna-transfer</c> — a <c>&lt;time data-countdown&gt;</c> reaching zero,
/// <c>@onsedna-countdown-end</c> — an action pressed in a selection toolbar,
/// <c>@onsedna-selection</c> — and a shared popover asking to be filled for its trigger,
/// <c>@onsedna-popover-fill</c> — and a file pasted or dropped on a Markdown editor,
/// <c>@onsedna-md-file</c> — and a QR code saved as a file, <c>@onsedna-qr-download</c>, or failing to
/// be, <c>@onsedna-qr-error</c> — rows picked and opened, <c>@onsedna-row-select</c>, <c>-open</c> and <c>-find</c>,
/// and the lines of a tile grid, <c>@onsedna-tile-columns</c> — a name edited in place, <c>@onsedna-name-save</c> and
/// <c>-cancel</c> — and files dropped on a dropzone, <c>@onsedna-dropzone</c>.
/// </summary>
/// <remarks>
/// <para>
/// The Razor compiler finds an event only through a class of exactly this name, and only in
/// a namespace the component imports — so <c>@using Sedna.UI</c> in <c>_Imports.razor</c>.
/// <c>Sedna.UI.lib.module.js</c>, which Blazor loads by itself, registers the same names in the
/// browser.
/// </para>
/// <para>
/// The script never moves an item and never adds a link. A drop, a link drawn or a record opened
/// is an event the app handles in its own data and re-renders; see <see cref="SednaDropEventArgs"/>
/// and <see cref="SednaGraphConnectEventArgs"/>.
/// </para>
/// </remarks>
[EventHandler("onsedna-dragstart", typeof(SednaDragEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-drop", typeof(SednaDropEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-dragend", typeof(SednaDragEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-ready", typeof(SednaGraphEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-change", typeof(SednaGraphEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-select", typeof(SednaGraphNodeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-open", typeof(SednaGraphNodeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-graph-hover", typeof(SednaGraphNodeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-context", typeof(SednaGraphContextEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-graph-connect", typeof(SednaGraphConnectEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-expand", typeof(SednaGraphNodeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-collapse", typeof(SednaGraphNodeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-graph-edge", typeof(SednaGraphEdgeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-chart-select", typeof(SednaChartEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-gantt-change", typeof(SednaGanttChangeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-gantt-link", typeof(SednaGanttLinkEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-gantt-select", typeof(SednaGanttSelectEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-editor-ready", typeof(SednaEditorEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-editor-change", typeof(SednaEditorEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-editor-media", typeof(SednaEditorMediaEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-editor-mention", typeof(SednaEditorMentionEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-editor-file", typeof(SednaEditorFileEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-follow", typeof(SednaFollowEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-resize", typeof(SednaResizeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-tree-expand", typeof(SednaTreeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-tree-collapse", typeof(SednaTreeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-tree-select", typeof(SednaTreeSelectEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-tree-check", typeof(SednaTreeSelectEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-countdown-end", typeof(SednaCountdownEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-selection", typeof(SednaSelectionEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-listbox-select", typeof(SednaListboxEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-transfer", typeof(SednaTransferEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-popover-fill", typeof(SednaPopoverEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-md-file", typeof(SednaMarkdownFileEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-qr-download", typeof(SednaQrDownloadEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-qr-error", typeof(SednaQrErrorEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-row-select", typeof(SednaRowSelectEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-row-open", typeof(SednaRowEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onsedna-row-find", typeof(SednaRowFindEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-tile-columns", typeof(SednaTileColumnsEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-name-save", typeof(SednaNameEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-name-cancel", typeof(SednaNameEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
[EventHandler("onsedna-dropzone", typeof(SednaDropzoneEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
public static class EventHandlers
{
}
