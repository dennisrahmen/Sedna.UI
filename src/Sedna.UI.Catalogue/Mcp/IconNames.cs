namespace Sedna.UI.Catalogue.Mcp;

/// <summary>Finds the icon somebody meant by a name the font does not have.</summary>
internal static class IconNames
{
    // What other icon sets call it, and what this font does.
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["trash"] = "delete-bin", ["remove"] = "delete-bin", ["bin"] = "delete-bin", ["edit"] = "pencil", ["pen"] = "pencil",
        ["cog"] = "settings-3", ["gear"] = "settings-3", ["settings"] = "settings-3", ["warning"] = "error-warning", ["exclamation"] = "error-warning",
        ["bell"] = "notification-3", ["envelope"] = "mail", ["email"] = "mail", ["person"] = "user", ["people"] = "group", ["users"] = "group",
        ["chevron-down"] = "arrow-down-s", ["chevron-up"] = "arrow-up-s", ["chevron-left"] = "arrow-left-s", ["chevron-right"] = "arrow-right-s",
        ["save"] = "save-3", ["refresh"] = "refresh", ["reload"] = "refresh", ["sync"] = "refresh", ["house"] = "home-4", ["home"] = "home-4",
        ["sort"] = "arrow-up-down", ["funnel"] = "filter-3", ["filter"] = "filter-3", ["ellipsis"] = "more", ["dots"] = "more", ["kebab"] = "more-2",
        ["paperclip"] = "attachment-2", ["clip"] = "attachment-2", ["cross"] = "close", ["times"] = "close", ["x"] = "close", ["tick"] = "check",
        ["checkmark"] = "check", ["plus"] = "add", ["minus"] = "subtract", ["login"] = "login-box", ["logout"] = "logout-box-r", ["sign-out"] = "logout-box-r",
        ["sign-in"] = "login-box", ["dashboard"] = "dashboard", ["copy"] = "file-copy", ["document"] = "file-text", ["printer"] = "printer",
        ["spinner"] = "loader-4", ["loading"] = "loader-4", ["help"] = "question", ["info"] = "information", ["photo"] = "image", ["picture"] = "image",
        ["clock"] = "time", ["phone"] = "phone", ["lock"] = "lock", ["unlock"] = "lock-unlock", ["external-link"] = "external-link", ["send"] = "send-plane",
    };

    /// <summary>The names closest to one the font does not have, in the outline style unless it asks for the filled.</summary>
    public static List<string> Nearest(string name, CatalogueIndex index, int count = 3)
    {
        var asked = name.StartsWith("ri-", StringComparison.Ordinal) ? name[3..] : name;
        var fill = asked.EndsWith("-fill", StringComparison.Ordinal);
        var bare = fill ? asked[..^5] : asked.EndsWith("-line", StringComparison.Ordinal) ? asked[..^5] : asked;
        var style = fill ? "-fill" : "-line";
        var found = new List<string>();

        void Add(string candidate)
        {
            if (index.Icons.Contains(candidate) && !found.Contains(candidate)) found.Add(candidate);
        }

        foreach (var stem in new[] { Aliases.GetValueOrDefault(bare), bare }.OfType<string>())
        {
            Add($"ri-{stem}{style}");
            Add($"ri-{stem}");
            foreach (var icon in index.IconNames.Where(i => i.AsSpan(3).StartsWith(stem + "-") && i.EndsWith(style, StringComparison.Ordinal)).Take(count)) Add(icon);
        }

        if (found.Count == 0)
        {
            var words = bare.Split('-', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            found.AddRange(index.IconNames
                .Where(i => i.EndsWith(style, StringComparison.Ordinal))
                .Select(i => (Name: i, Shared: i.Split('-').Count(words.Contains)))
                .Where(i => i.Shared > 0)
                .OrderByDescending(i => i.Shared).ThenBy(i => i.Name.Length).ThenBy(i => i.Name, StringComparer.Ordinal)
                .Take(count).Select(i => i.Name));
        }

        if (found.Count == 0) found = SearchText.Nearest("ri-" + bare + style, index.IconNames, count);
        return found.Take(count).ToList();
    }

    /// <summary>A query for an icon in the font's own words.</summary>
    public static string InFontWords(string query)
    {
        var bare = query.Trim().ToLowerInvariant();
        if (bare.StartsWith("ri-", StringComparison.Ordinal)) bare = bare[3..];
        return Aliases.GetValueOrDefault(bare.Replace(' ', '-'), bare);
    }
}
