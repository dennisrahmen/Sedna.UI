using System.Text;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// Text as the search reads it: words in lower case, a name taken apart at its case changes and
/// its punctuation, and each word with the stem its forms share.
/// </summary>
internal static class SearchText
{
    /// <summary>
    /// The words of a text, in order: <c>.badge--go</c> is badge and go, <c>ShowModalAsync</c> is
    /// show, modal and async, <c>the user's</c> is the and user. Everything that is not a letter or
    /// a digit only separates.
    /// </summary>
    public static List<string> Words(string text)
    {
        var words = new List<string>();
        var word = new StringBuilder();

        void End()
        {
            if (word.Length > 0) words.Add(Spelling(word.ToString()));
            word.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            // A possessive is not a word of its own.
            if (c is '\'' or '’' && i + 1 < text.Length && text[i + 1] is 's' or 'S'
                && (i + 2 == text.Length || !char.IsLetterOrDigit(text[i + 2])))
            {
                End();
                i++;
                continue;
            }

            if (!char.IsLetterOrDigit(c))
            {
                End();
                continue;
            }

            if (char.IsUpper(c) && i > 0 && (char.IsLower(text[i - 1]) || char.IsDigit(text[i - 1])
                || (char.IsUpper(text[i - 1]) && i + 1 < text.Length && char.IsLower(text[i + 1]))))
                End();

            switch (char.ToLowerInvariant(c))
            {
                case 'ä': word.Append("ae"); break;
                case 'ö': word.Append("oe"); break;
                case 'ü': word.Append("ue"); break;
                case 'ß': word.Append("ss"); break;
                case var lower: word.Append(lower); break;
            }
        }

        End();
        return words;
    }

    // One spelling for the words British and American English write differently.
    private static string Spelling(string word) =>
        word.Contains("colour", StringComparison.Ordinal) ? word.Replace("colour", "color", StringComparison.Ordinal)
        : word.EndsWith("isation", StringComparison.Ordinal) ? word[..^7] + "ization"
        : word is "centre" ? "center" : word is "licence" ? "license" : word is "dialogue" ? "dialog" : word;

    /// <summary>
    /// What the forms of an English word share: sort for sorts, sorted, sorting and sortable. Only
    /// good enough to compare two words with; it is never shown.
    /// </summary>
    public static string Stem(string word)
    {
        if (word.Length < 4 || !char.IsAsciiLetterLower(word[^1])) return word;

        var stem = word;
        if (stem.EndsWith("ies", StringComparison.Ordinal) && stem.Length > 4) stem = stem[..^3] + "y";
        else if (stem.EndsWith("sses", StringComparison.Ordinal) || stem.EndsWith("shes", StringComparison.Ordinal)
                 || stem.EndsWith("ches", StringComparison.Ordinal) || stem.EndsWith("xes", StringComparison.Ordinal)) stem = stem[..^2];
        else if (stem[^1] == 's' && stem[^2] is not ('s' or 'u' or 'i')) stem = stem[..^1];

        foreach (var ending in Endings)
        {
            if (!stem.EndsWith(ending, StringComparison.Ordinal) || stem.Length - ending.Length < 4) continue;
            var rest = stem[..^ending.Length];
            if (!rest.AsSpan().ContainsAny("aeiouy")) continue;
            stem = rest[^1] == rest[^2] && rest[^1] is not ('l' or 's' or 'e' or 'o') ? rest[..^1] : rest;
            break;
        }

        return stem.Length > 3 && stem[^1] == 'e' ? stem[..^1] : stem;
    }

    private static readonly string[] Endings = ["able", "ing", "ed"];

    /// <summary>
    /// How many letters apart two words are, a swap of two neighbours counting as one, or more than
    /// <paramref name="limit"/> when they are further apart than that.
    /// </summary>
    public static int Distance(string a, string b, int limit = 1000)
    {
        if (Math.Abs(a.Length - b.Length) > limit) return limit + 1;

        var before = new int[b.Length + 1];
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) previous[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            var least = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    current[j] = Math.Min(current[j], before[j - 2] + 1);
                least = Math.Min(least, current[j]);
            }

            if (least > limit) return limit + 1;
            (before, previous, current) = (previous, current, before);
        }

        return previous[b.Length];
    }

    /// <summary>The names closest to one that does not exist, or none worth suggesting.</summary>
    public static List<string> Nearest(string name, IEnumerable<string> candidates, int count = 3)
    {
        var limit = name.Length <= 4 ? 1 : Math.Max(2, name.Length / 4);
        var asked = name.ToLowerInvariant();
        return candidates
            .Select(c => (Name: c, Distance: Distance(asked, c.ToLowerInvariant(), limit)))
            .Where(c => c.Distance <= limit)
            .OrderBy(c => c.Distance).ThenBy(c => c.Name, StringComparer.Ordinal)
            .Take(count)
            .Select(c => c.Name)
            .ToList();
    }
}
