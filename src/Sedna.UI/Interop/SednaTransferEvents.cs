namespace Sedna.UI;

/// <summary>
/// A press on a <c>data-transfer</c> container's Add or Remove, or a double-click on a row —
/// <c>sedna-transfer</c>, dispatched on the container.
/// </summary>
/// <remarks>
/// The script has moved nothing: the app moves the rows in its own state and renders them. The rows named
/// are no longer chosen when this arrives. The event is cancelable, and a handler that cancels it stops the move — the script's own, on a page
/// marked <c>data-transfer-managed</c> — and keeps it from being announced.
/// </remarks>
public sealed class SednaTransferEventArgs : EventArgs
{
    /// <summary><c>add</c> when rows go from the first list to the second, <c>remove</c> when they go back.</summary>
    public string Direction { get; set; } = "";

    /// <summary>The rows to move, by an option's <c>value</c>, a listbox row's <c>data-value</c> or else its text.</summary>
    public string[] Values { get; set; } = [];
}
