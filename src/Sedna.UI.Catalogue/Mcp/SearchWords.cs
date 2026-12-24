using System.Collections.Frozen;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// The words people search with that the catalogue does not use, from
/// <c>Data/search-words.txt</c>: German ones, other libraries' names for a part, and the
/// subjects the library has no part for.
/// </summary>
internal sealed class SearchWords
{
    /// <summary>A subject the library deliberately has no part for, and what comes closest.</summary>
    public sealed record Absent(string Id, string Title, string Page, string Note, IReadOnlyList<string> Names);

    private const int LongestPhrase = 3;

    private readonly Dictionary<string, string[]> _english = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _names = new(StringComparer.Ordinal);
    private readonly List<Absent> _absent = [];

    public SearchWords()
    {
        var assembly = typeof(SearchWords).Assembly;
        var resource = assembly.GetManifestResourceNames().First(n => n.EndsWith("search-words.txt", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);

        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var colon = line.IndexOf(": ", StringComparison.Ordinal);
            if (colon > 0 && line[0] != '!' && line.AsSpan(0, colon).Contains('/'))
            {
                _names.Add(line[..colon].Trim(), List(line[(colon + 1)..]));
            }
            else if (line[0] == '!')
            {
                // !id | Title | /page | names | note
                var parts = line[1..].Split('|', StringSplitOptions.TrimEntries);
                _absent.Add(new Absent(parts[0], parts[1], parts[2], parts[4], List(parts[3])));
            }
            else
            {
                var equals = line.IndexOf('=', StringComparison.Ordinal);
                var english = SearchText.Words(line[(equals + 1)..]).ToArray();
                foreach (var word in List(line[..equals]))
                    _english.TryAdd(string.Join(' ', SearchText.Words(word)), english);
            }
        }
    }

    private static List<string> List(string names) =>
        names.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

    /// <summary>What else a page or an example is called, by its route or its id.</summary>
    public IReadOnlyDictionary<string, List<string>> OtherNames => _names;

    public IReadOnlyList<Absent> Subjects => _absent;

    /// <summary>The words that are not the catalogue's, each with what it is read as.</summary>
    public IEnumerable<(string Word, string English)> Translations =>
        _english.Select(e => (e.Key, string.Join(' ', e.Value)));

    /// <summary>The query with each word the list knows replaced by the catalogue's.</summary>
    public List<string> InEnglish(IReadOnlyList<string> words)
    {
        var read = new List<string>();
        for (var i = 0; i < words.Count;)
        {
            var taken = 0;
            for (var length = Math.Min(LongestPhrase, words.Count - i); length > 0 && taken == 0; length--)
            {
                if (!_english.TryGetValue(string.Join(' ', words.Skip(i).Take(length)), out var english)) continue;
                read.AddRange(english);
                taken = length;
            }

            if (taken == 0) read.Add(words[i]);
            i += Math.Max(1, taken);
        }

        return read;
    }

    /// <summary>A word that says how something is asked, not what for.</summary>
    public static bool IsFiller(string word) => word.Length == 1 && !char.IsDigit(word[0]) || Fillers.Contains(word);

    private static readonly FrozenSet<string> Fillers = (
        "the an blazor and or of to in on at by for with without from into as is are be it its this that these those there "
        + "their they them his her my your our we you me do does did done how what which when where who why while "
        + "can could should would will shall may must might able let lets user users person somebody someone app "
        + "i want wants need needs make makes create build show shows display use using have has get gets give "
        + "some any each every all one so if then than but not no yes please like via per about "
        + "der die das den dem des ein eine einen einem einer und oder mit ohne fuer von im zu zum zur auf wie ich nutzer benutzer soll kann")
        .Split(' ').ToFrozenSet(StringComparer.Ordinal);
}
