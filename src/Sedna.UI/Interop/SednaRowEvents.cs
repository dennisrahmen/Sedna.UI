namespace Sedna.UI;

/// <summary>
/// The choice in a <c>data-row-select</c> grid changed: <c>sedna-row-select</c>, dispatched on the grid.
/// </summary>
/// <remarks>
/// The event is the whole change, in row numbers, so a range may run over rows that a virtualized list
/// has not rendered: clear the app's choice if <see cref="Reset"/>, then set every row from
/// <see cref="From"/> to <see cref="To"/>, both included, to <see cref="Selected"/>.
/// </remarks>
public sealed class SednaRowSelectEventArgs : EventArgs
{
    /// <summary>The <c>data-value</c> of the row it came from, or null for every row and for none.</summary>
    public string? Item { get; set; }

    /// <summary>True when what was picked before is dropped first.</summary>
    public bool Reset { get; set; }

    /// <summary>The first row that changes, from 0 and without the header.</summary>
    public int From { get; set; }

    /// <summary>The last row that changes. Less than <see cref="From"/> when none does.</summary>
    public int To { get; set; }

    /// <summary>Whether those rows are picked now, or taken out.</summary>
    public bool Selected { get; set; }

    /// <summary>
    /// The picked rows that are in the page, by <c>data-value</c>: the whole choice in a list that is not virtualized.
    /// </summary>
    public string[] Items { get; set; } = [];
}

/// <summary>
/// A row was opened, by Enter, a double-click or a tap: <c>sedna-row-open</c>, dispatched on the grid. A
/// link marked <c>data-row-open</c> in the row is followed after it.
/// </summary>
public sealed class SednaRowEventArgs : EventArgs
{
    /// <summary>The row's <c>data-value</c>.</summary>
    public string Item { get; set; } = "";

    /// <summary>The row's number, from 0 and without the header.</summary>
    public int Index { get; set; }
}

/// <summary>
/// Letters were typed that begin no row in the page, in a list that has more rows than are in it:
/// <c>sedna-row-find</c>, dispatched on the grid. Look in the app's own data and call
/// <see cref="ISednaUi.GoToRowAsync"/>.
/// </summary>
public sealed class SednaRowFindEventArgs : EventArgs
{
    /// <summary>What was typed, in lower case.</summary>
    public string Text { get; set; } = "";

    /// <summary>The row the reader is on, from 0: look from here on, and from the start after the last.</summary>
    public int Index { get; set; }
}

/// <summary>
/// A <c>.file-grid</c> with <c>data-tile-columns</c> has room for another number of tiles in a line:
/// <c>sedna-tile-columns</c>, dispatched on the grid. Render its lines again with this many.
/// </summary>
public sealed class SednaTileColumnsEventArgs : EventArgs
{
    /// <summary>How many tiles stand in a line.</summary>
    public int Columns { get; set; }
}

/// <summary>
/// A name edited in place was kept or given up: <c>sedna-name-save</c> and <c>sedna-name-cancel</c>, dispatched
/// on the field.
/// </summary>
public sealed class SednaNameEventArgs : EventArgs
{
    /// <summary>What is renamed: the field's <c>data-name-edit</c>.</summary>
    public string Item { get; set; } = "";

    /// <summary>The name as typed. Empty for <c>sedna-name-cancel</c>.</summary>
    public string Value { get; set; } = "";
}

/// <summary>
/// Files were dropped on a <c>data-dropzone</c>: <c>sedna-dropzone</c>, dispatched on it or on the
/// <c>data-dropzone-target</c> they landed on, before the input's <c>change</c>.
/// </summary>
public sealed class SednaDropzoneEventArgs : EventArgs
{
    /// <summary>The <c>data-dropzone-target</c> it landed on, or null.</summary>
    public string? Target { get; set; }

    /// <summary>The path of each file delivered, in the input's order: <c>week-38/labels.pdf</c> for one in a folder.</summary>
    public string[] Paths { get; set; } = [];

    /// <summary>The names of the folders that were dropped.</summary>
    public string[] Folders { get; set; } = [];

    /// <summary>False when the folders were left out, because the zone has no <c>data-dropzone-folders</c>.</summary>
    public bool Taken { get; set; }
}
