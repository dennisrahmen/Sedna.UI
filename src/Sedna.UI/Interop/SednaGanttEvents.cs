namespace Sedna.UI;

/// <summary>
/// The reader moved, resized or progressed a task of a <c>[data-gantt]</c>: <c>sedna-gantt-change</c>,
/// dispatched on the chart's element.
/// </summary>
/// <remarks>
/// The event carries all of the task's values, changed or not. The chart shows them for a few seconds while
/// the app stores them; render the row with the values it is to keep, which may be others.
/// </remarks>
public sealed class SednaGanttChangeEventArgs : EventArgs
{
    /// <summary>The row's <c>data-gantt-task</c>.</summary>
    public string Task { get; set; } = "";

    /// <summary>The first day.</summary>
    public DateOnly Start { get; set; }

    /// <summary>The last day, the same as <see cref="Start"/> for a milestone.</summary>
    public DateOnly End { get; set; }

    /// <summary>How much is done, 0 to 100, or null for a task whose row states none.</summary>
    public int? Progress { get; set; }
}

/// <summary>
/// The reader drew a link between two tasks, or drew one that was there again to take it away:
/// <c>sedna-gantt-link</c>, dispatched on the chart's element.
/// </summary>
/// <remarks>A link that would close a circle is refused by the chart and sends nothing.</remarks>
public sealed class SednaGanttLinkEventArgs : EventArgs
{
    /// <summary>The task that comes first.</summary>
    public string From { get; set; } = "";

    /// <summary>The task that waits for it: its <c>data-gantt-after</c> gains or loses <see cref="From"/>.</summary>
    public string To { get; set; } = "";

    /// <summary>True for a new link, false for one taken away.</summary>
    public bool Linked { get; set; }
}

/// <summary>The reader pressed a task's bar: <c>sedna-gantt-select</c>, dispatched on the chart's element.</summary>
public sealed class SednaGanttSelectEventArgs : EventArgs
{
    /// <summary>The row's <c>data-gantt-task</c>.</summary>
    public string Task { get; set; } = "";
}
