namespace Sedna.UI;

/// <summary>
/// The attributes a tab and its panel need when the app keeps the selection — for a
/// <c>data-tabs="managed"</c> tablist.
/// </summary>
/// <remarks>
/// <para>
/// A state helper: pure functions over the app's own selected key, no interop and nothing
/// held. The script supplies the keyboard — arrows, Home and End move focus to a tab and
/// click it — and the app's click handler changes the key. These render what follows from
/// it, so the selection, the tab order and the visible panel cannot disagree:
/// </para>
/// <code>
/// &lt;div class="tabs" role="tablist" data-tabs="managed"&gt;
///     &lt;button class="tab" type="button" @attributes='SednaTabs.Tab("open", _tab)' @onclick='() =&gt; _tab = "open"'&gt;Open&lt;/button&gt;
///     &lt;button class="tab" type="button" @attributes='SednaTabs.Tab("all", _tab)' @onclick='() =&gt; _tab = "all"'&gt;All&lt;/button&gt;
/// &lt;/div&gt;
/// &lt;div class="tab-panel" @attributes='SednaTabs.Panel("open", _tab)'&gt;…&lt;/div&gt;
/// &lt;div class="tab-panel" @attributes='SednaTabs.Panel("all", _tab)'&gt;…&lt;/div&gt;
/// </code>
/// <para>
/// Ids are <c>{prefix}-tab-{key}</c> and <c>{prefix}-panel-{key}</c>, so a tab and its panel
/// name each other. Give each tablist on a page its own <c>prefix</c>. Neither may hold a space:
/// <c>aria-controls</c> reads one as the gap between two ids.
/// </para>
/// </remarks>
public static class SednaTabs
{
    private static void InAnId(string value, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameter);
        if (value.Any(char.IsWhiteSpace))
            throw new ArgumentException($"\"{value}\" becomes part of an id, which cannot hold a space.", parameter);
    }

    /// <summary>A tab's attributes: role, id, <c>aria-controls</c>, <c>aria-selected</c> and the roving <c>tabindex</c>.</summary>
    /// <param name="key">This tab's key.</param>
    /// <param name="selected">The app's selected key.</param>
    /// <param name="prefix">Keeps the ids of two tablists on one page apart.</param>
    /// <returns>The attributes, for <c>@attributes</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="key"/> or <paramref name="prefix"/> is empty or holds a space.</exception>
    /// <remarks>
    /// Only the selected tab is a tab stop (<c>tabindex="0"</c>), so <kbd>Tab</kbd> moves
    /// past the whole tablist; the arrows move within it.
    /// </remarks>
    public static IReadOnlyDictionary<string, object> Tab(string key, string? selected, string prefix = "tabs")
    {
        InAnId(key, nameof(key));
        InAnId(prefix, nameof(prefix));
        var isSelected = string.Equals(key, selected, StringComparison.Ordinal);
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["role"] = "tab",
            ["id"] = $"{prefix}-tab-{key}",
            ["aria-controls"] = $"{prefix}-panel-{key}",
            ["aria-selected"] = isSelected ? "true" : "false",
            ["tabindex"] = isSelected ? "0" : "-1",
        };
    }

    /// <summary>A panel's attributes: role, id, <c>aria-labelledby</c>, and <c>hidden="until-found"</c> unless it is selected.</summary>
    /// <param name="key">This panel's key — the same as its tab's.</param>
    /// <param name="selected">The app's selected key.</param>
    /// <param name="prefix">The same prefix its tab was given.</param>
    /// <param name="focusable">A panel of text only is a tab stop while it is shown (<c>tabindex</c> 0, and -1 when hidden), so the keyboard reaches its text.</param>
    /// <returns>The attributes, for <c>@attributes</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="key"/> or <paramref name="prefix"/> is empty or holds a space.</exception>
    public static IReadOnlyDictionary<string, object> Panel(string key, string? selected, string prefix = "tabs", bool focusable = false)
    {
        InAnId(key, nameof(key));
        InAnId(prefix, nameof(prefix));
        var shown = string.Equals(key, selected, StringComparison.Ordinal);
        var attributes = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["role"] = "tabpanel",
            ["id"] = $"{prefix}-panel-{key}",
            ["aria-labelledby"] = $"{prefix}-tab-{key}",
            // Unselected: `until-found`, so the browser's find-in-page still searches the panel
            // and shows it on a match, which selects its tab. An engine without that value
            // hides it as plain `hidden`. Selected: a false bool, which Blazor leaves out
            // entirely, where the string "false" would still hide the panel.
            ["hidden"] = shown ? false : "until-found",
        };
        // Hidden by `until-found`, a panel is still laid out and focusable: it is no tab stop then.
        if (focusable) attributes["tabindex"] = shown ? "0" : "-1";
        return attributes;
    }

    /// <summary>Which tab is selected once one has been closed: for tabs the reader can close.</summary>
    /// <param name="keys">The keys of the open tabs in their order, the closing one still among them.</param>
    /// <param name="closing">The key of the tab that closes.</param>
    /// <param name="selected">The app's selected key.</param>
    /// <returns>
    /// The selected key, unchanged when another tab closes; when the selected one does, the tab after it, or
    /// the one before it at the end of the strip; <c>null</c> when no tab is left.
    /// </returns>
    /// <remarks>Call it before the tab is removed. The script moves the focus to the tab this selects.</remarks>
    public static string? AfterClosing(IEnumerable<string> keys, string closing, string? selected)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (!string.Equals(closing, selected, StringComparison.Ordinal)) return selected;
        var all = keys.ToList();
        var at = all.IndexOf(closing);
        if (at < 0) return all.FirstOrDefault();
        return at + 1 < all.Count ? all[at + 1] : at > 0 ? all[at - 1] : null;
    }
}
