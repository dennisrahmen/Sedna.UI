namespace Sedna.UI.Catalogue.Mcp;

/// <summary>One thing the search can answer with.</summary>
/// <param name="Kind">goal, page, example, class, token, icon or absent.</param>
/// <param name="Ref">What the tool for its kind takes: a goal's id, a route, an example's id, a class.</param>
/// <param name="Page">The page it is on, with the section when there is one.</param>
internal sealed record SearchEntry(string Kind, string Ref, string Title, string Blurb, string Page)
{
    /// <summary>What it is called, its own name first. A query is compared with each as a whole.</summary>
    public IReadOnlyList<string> Names { get; init; } = [];

    /// <summary>The words that describe it: a page's keywords, an example's classes and attributes.</summary>
    public string Tags { get; init; } = string.Empty;

    /// <summary>The prose about it.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Its markup or its CSS rules, where a word counts least.</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>The classes it is about, for the answer.</summary>
    public IReadOnlyList<string> Classes { get; init; } = [];
}

/// <summary>A hit, and how well it fits: 1000 is a query that is its name.</summary>
internal readonly record struct SearchHit(SearchEntry Entry, int Score);

/// <summary>
/// What a query found. <see cref="CorrectedTo"/> is the query as it was read when a word was
/// misspelt, <see cref="Unmatched"/> the words the best hit does not carry, and
/// <see cref="Close"/> whether the first hit answers the query rather than sharing a word with it.
/// </summary>
internal sealed record SearchResult(
    IReadOnlyList<SearchHit> Hits, string? CorrectedTo, IReadOnlyList<string> Unmatched, bool Close);

/// <summary>
/// Ranks the catalogue against a query. The MCP server's <c>search</c> and the box in the site's
/// header ask this one, so the two answer alike.
/// </summary>
/// <remarks>
/// <para>
/// A query is words, and each word weighs what it tells: "sort" more than "table", and "the" or
/// "let the user" next to nothing, so a sentence and a name are both good queries. An entry's score
/// has two halves. One is how close the query comes to one of the entry's names, as a whole: a
/// page's title, a goal's phrase, a class. The other is where each word of the query stands in the
/// entry: in a name, among its keywords, in its prose, in its markup.
/// </para>
/// <para>
/// A word matches a word: the same one, another form of it, one it begins, or for a longer one,
/// one it stands in. Letters scattered through a text match nothing, so a query about something the
/// library does not have finds nothing, and says so. A word that is found nowhere is read as the
/// nearest one that is, and the answer names the correction.
/// </para>
/// <para>
/// Everything but the query is taken apart once, at startup. Ties keep the entries' order, so two
/// identical calls return identical answers.
/// </para>
/// </remarks>
internal sealed class CatalogueRanker
{
    // Where a word stands, and what that is worth.
    private const float InName = 1f, InTags = 0.62f, InText = 0.4f, InSource = 0.12f;

    // How a word of the query is the word that stands there.
    private const float SameStem = 0.92f, Joined = 0.95f, Begins = 0.8f, Within = 0.55f;

    /// <summary>The share of the query's weight an entry has to carry to be a hit at all.</summary>
    private const double Carried = 0.55;

    /// <summary>
    /// The words that share is asked of. In a longer query, several things are asked for at once,
    /// and what answers one of them is a hit.
    /// </summary>
    private const int OneThing = 6;

    /// <summary>What an entry is worth whose whole name stands in a query about more than it.</summary>
    private const double Named = 0.72;

    /// <summary>The same for a goal and a phrase of one word.</summary>
    private const double NamedByAWord = 0.5;

    /// <summary>The score from which the first hit answers the query.</summary>
    private const int CloseScore = 430;

    /// <summary>The same for a sentence of several things at once, which no single entry is named after.</summary>
    private const int CloseSentence = 300;

    // What "the" or "let the user" weigh: enough to tell two phrases apart that share everything else.
    private const float Filler = 0.12f;

    private readonly record struct Name(int[] Words, float Weight);

    private readonly record struct Posting(int Entry, float Place);

    private readonly SearchEntry[] _entries;
    private readonly Name[][] _names;
    private readonly SearchWords _words;

    // Every word of every entry, and for each the entries it stands in with the best place there.
    private readonly Dictionary<string, int> _ids = new(StringComparer.Ordinal);
    private readonly List<string> _vocabulary = [];
    private readonly List<List<Posting>> _postings = [];
    private readonly Dictionary<string, List<int>> _stems = new(StringComparer.Ordinal);
    private readonly float[] _weights;
    // The words a misspelt one may have meant: those in a name or a keyword.
    private readonly HashSet<int> _nameWords = [];

    public CatalogueRanker(IEnumerable<SearchEntry> entries, SearchWords words)
    {
        _words = words;
        _entries = entries.ToArray();
        _names = new Name[_entries.Length][];

        var places = new Dictionary<int, float>();
        void Put(int word, float place)
        {
            if (!places.TryGetValue(word, out var held) || held < place) places[word] = place;
        }

        for (var e = 0; e < _entries.Length; e++)
        {
            var entry = _entries[e];
            places.Clear();

            _names[e] = entry.Names.Select(n => new Name(SearchText.Words(n).Select(Id).ToArray(), 0)).ToArray();
            foreach (var name in _names[e])
            {
                for (var i = 0; i < name.Words.Length; i++)
                {
                    Put(name.Words[i], InName);
                    // "data grid" is also asked for as "datagrid".
                    if (i > 0 && !SearchWords.IsFiller(_vocabulary[name.Words[i - 1]]) && !SearchWords.IsFiller(_vocabulary[name.Words[i]]))
                        Put(Id(_vocabulary[name.Words[i - 1]] + _vocabulary[name.Words[i]]), InName * Joined);
                }
            }

            foreach (var tag in entry.Tags.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = SearchText.Words(tag);
                foreach (var word in parts) Put(Id(word), InTags);
                // data-copied-show whole, for a query that writes it whole.
                if (parts.Count > 1) Put(Id(string.Concat(parts)), InName);
            }

            if (entry.Kind is not ("class" or "token" or "icon")) _nameWords.UnionWith(places.Keys);
            foreach (var word in SearchText.Words(entry.Text)) Put(Id(word), InText);
            foreach (var word in SearchText.Words(entry.Source)) Put(Id(word), InSource);
            foreach (var (word, place) in places) _postings[word].Add(new Posting(e, place));
        }

        // A word weighs by how few goals, pages and examples are about it. Classes and tokens are left
        // out of the count: every part of a family would make the family's own name worth less.
        var counted = _entries.Select(e => e.Kind is "goal" or "page" or "example").ToArray();
        var total = (double)Math.Max(1, counted.Count(c => c));
        _weights = new float[_vocabulary.Count];
        for (var word = 0; word < _weights.Length; word++)
        {
            var about = 0;
            foreach (var posting in _postings[word])
                if (counted[posting.Entry] && posting.Place > InText) about++;
            _weights[word] = SearchWords.IsFiller(_vocabulary[word]) ? Filler : (float)Math.Log(1 + total / (1 + about));
        }

        for (var e = 0; e < _names.Length; e++)
            _names[e] = _names[e].Select(n => n with { Weight = n.Words.Distinct().Sum(w => _weights[w]) })
                .Where(n => n.Weight > 0).ToArray();
    }

    private int Id(string word)
    {
        if (_ids.TryGetValue(word, out var id)) return id;
        id = _vocabulary.Count;
        _ids[word] = id;
        _vocabulary.Add(word);
        _postings.Add([]);
        var stem = SearchText.Stem(word);
        if (!_stems.TryGetValue(stem, out var forms)) _stems[stem] = forms = [];
        forms.Add(id);
        return id;
    }

    /// <summary>The distinct words of a query, for the limit the caller sets.</summary>
    public static int CountWords(string query) => SearchText.Words(query).Distinct(StringComparer.Ordinal).Count();

    /// <summary>Every entry of the kinds asked for that answers the query, best first.</summary>
    /// <param name="query">What was typed.</param>
    /// <param name="includes">Which entries to look among, or null for all of them.</param>
    public SearchResult Find(string query, Func<SearchEntry, bool>? includes = null)
    {
        var typed = SearchText.Words(query);
        if (typed.Count == 0) return new SearchResult([], null, [], false);

        // A sigil says which kind is meant: .badge is the class and --brand the token.
        var asked = query.AsSpan().TrimStart();
        var meant = asked[0] == '.' ? "class" : asked.StartsWith("--") ? "token" : asked[0] == '/' ? "page"
            : asked.StartsWith("ri-") ? "icon" : null;

        var terms = new List<Term>();
        var corrected = false;
        foreach (var word in _words.InEnglish(typed).Distinct(StringComparer.Ordinal))
        {
            var term = Match(word);
            if (!term.Known && !SearchWords.IsFiller(word) && Nearest(word) is { } meantWord)
            {
                corrected = true;
                term = Match(meantWord);
            }

            terms.Add(term);
        }

        // "pop up" is "popup" where the catalogue writes it as one word.
        for (var i = 0; i + 1 < terms.Count; i++)
        {
            if (!_ids.TryGetValue(terms[i].Word + terms[i + 1].Word, out var one) || !_nameWords.Contains(one)) continue;
            terms[i].Matches[one] = Joined;
            terms[i + 1].Matches[one] = Joined;
        }

        // data-copied-show written whole is that attribute, not whatever shares a word with it.
        var whole = typed.Count > 1 && !asked.TrimEnd().ContainsAny(' ', '\t', '\n') && _ids.TryGetValue(string.Concat(typed), out var id)
            ? id : -1;
        var hits = Score(query, terms, includes, meant, whole, out var best);
        var unmatched = terms
            .Where(t => !SearchWords.IsFiller(t.Word) && (best < 0
                || !t.Matches.Keys.Any(w => _postings[w].Exists(p => p.Entry == best))))
            .Select(t => t.Word).ToList();
        if (hits.Count == 0) return new SearchResult([], null, unmatched, false);

        var close = terms.Count(t => !SearchWords.IsFiller(t.Word)) >= 5 ? CloseSentence : CloseScore;
        return new SearchResult(hits, corrected ? string.Join(' ', terms.Select(t => t.Word)) : null, unmatched, hits[0].Score >= close);
    }

    private sealed record Term(string Word, float Weight, Dictionary<int, float> Matches, bool Known);

    /// <summary>The words of the catalogue a word of the query stands for, and how well.</summary>
    private Term Match(string word)
    {
        var matches = new Dictionary<int, float>();
        if (_stems.TryGetValue(SearchText.Stem(word), out var forms))
            foreach (var form in forms) matches[form] = SameStem;
        if (_ids.TryGetValue(word, out var same)) matches[same] = 1f;

        var known = matches.Count > 0;
        // Another form of a common word is common too.
        var weight = known ? matches.Keys.Min(m => _weights[m]) : (float)Math.Log(1 + _entries.Length);

        if (!SearchWords.IsFiller(word) && word.Length >= 2)
        {
            for (var id = 0; id < _vocabulary.Count; id++)
            {
                var other = _vocabulary[id];
                if (other.Length <= word.Length || matches.ContainsKey(id)) continue;
                if (other.StartsWith(word, StringComparison.Ordinal))
                {
                    // "butt" begins "button"; the more of the word is there, the better.
                    matches[id] = Begins * (0.75f + 0.25f * word.Length / other.Length);
                    known |= word.Length >= 3 && _nameWords.Contains(id);
                }
                else if (word.Length >= 4 && other.Contains(word, StringComparison.Ordinal))
                {
                    matches[id] = Within * (0.6f + 0.4f * word.Length / other.Length);
                }
            }
        }

        return new Term(word, weight, matches, known);
    }

    /// <summary>The word a misspelt one was meant to be, or null when none is near.</summary>
    private string? Nearest(string word)
    {
        if (word.Length < 4 || word.Any(char.IsDigit)) return null;
        var limit = Math.Max(1, word.Length / 4);
        return _nameWords.Select(id => _vocabulary[id])
            .Where(w => w.Length >= 4 && !SearchWords.IsFiller(w))
            .Select(w => (Word: w, Distance: SearchText.Distance(word, w, limit)))
            .Where(w => w.Distance <= limit)
            .OrderBy(w => w.Distance)
            .ThenByDescending(w => w.Word[0] == word[0])
            // A swap of two letters before a wrong one, then the word more of the catalogue uses.
            .ThenBy(w => Math.Abs(w.Word.Length - word.Length))
            .ThenBy(w => _weights[_ids[w.Word]])
            .ThenBy(w => w.Word, StringComparer.Ordinal)
            .Select(w => w.Word)
            .FirstOrDefault();
    }

    private List<SearchHit> Score(string query, List<Term> terms, Func<SearchEntry, bool>? includes, string? meant, int whole, out int best)
    {
        var sum = terms.Sum(t => t.Weight);
        var placed = new float[_entries.Length];
        var carried = new float[_entries.Length];
        var place = new float[_entries.Length];
        var touched = new List<int>();

        foreach (var term in terms)
        {
            touched.Clear();
            foreach (var (word, factor) in term.Matches)
            {
                foreach (var posting in _postings[word])
                {
                    if (place[posting.Entry] <= 0) touched.Add(posting.Entry);
                    place[posting.Entry] = Math.Max(place[posting.Entry], posting.Place * factor);
                }
            }

            foreach (var entry in touched)
            {
                placed[entry] += term.Weight * place[entry];
                carried[entry] += term.Weight;
                place[entry] = 0;
            }
        }

        // A sentence about what somebody wants to do, rather than the name of a part.
        var telling = terms.Count(t => !SearchWords.IsFiller(t.Word));
        var sentence = telling >= 3;
        var enough = Carried * sum * Math.Min(1, (double)OneThing / Math.Max(1, telling));
        var written = whole < 0 ? [] : _postings[whole].Where(p => p.Place > InTags).Select(p => p.Entry).ToHashSet();
        var found = new List<(int Entry, int Score)>();
        for (var e = 0; e < _entries.Length; e++)
        {
            if (carried[e] <= 0) continue;
            var entry = _entries[e];
            if (includes is not null && !includes(entry)) continue;

            var (likeness, isName, own, exact, named) = Likeness(e, terms, sum);
            if (carried[e] < enough && likeness < 0.6 && !named) continue;

            var score = 1000 * (0.55 * likeness + 0.45 * placed[e] / sum);
            if (isName) score += own ? 250 : 200;
            score += entry.Kind switch
            {
                "absent" => isName ? 200 : 0,
                "goal" => exact ? 120 : sentence ? 90 : 40,
                "page" => isName && own ? 130 : 50,
                "example" => 0,
                _ => isName ? 0 : -60,
            };
            if (meant == entry.Kind && isName) score += 400;
            // The one that explains it before the many that use it.
            if (written.Contains(e)) score += entry.Text.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase) ? 300 : 200;
            found.Add((e, (int)score));
        }

        found.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Entry.CompareTo(b.Entry));
        best = found.Count == 0 ? -1 : found[0].Entry;
        return found.ConvertAll(f => new SearchHit(_entries[f.Entry], f.Score));
    }

    /// <summary>
    /// How close the query comes to the nearest of an entry's names: the weight of what the two share
    /// over the weight of both. 1 is the same words; a query that holds the name and more, or half of
    /// it, is in between. <c>Exact</c> is a name written to the letter, and
    /// <c>Named</c> a page or a goal whose whole name stands in the query.
    /// </summary>
    private (double Likeness, bool IsName, bool Own, bool Exact, bool Named) Likeness(int entry, List<Term> terms, float sum)
    {
        var best = 0d;
        var isName = false;
        var own = false;
        var exact = false;
        var named = false;
        var names = _names[entry];
        // .page is not what "paging" asks for: a class, a token or an icon is its name to the letter.
        var threshold = _entries[entry].Kind is "class" or "token" or "icon" ? Joined : SameStem;
        for (var n = 0; n < names.Length; n++)
        {
            var name = names[n];
            var both = 0d;
            var whole = 0;
            var same = 0;
            int first = int.MaxValue, last = 0;
            for (var t = 0; t < terms.Count; t++)
            {
                var term = terms[t];
                var factor = 0f;
                foreach (var word in name.Words)
                    if (term.Matches.TryGetValue(word, out var f) && f > factor) factor = f;
                if (factor <= 0) continue;
                both += term.Weight * factor;
                if (factor >= threshold) whole++;
                if (factor < 1) continue;
                same++;
                first = Math.Min(first, t);
                last = t;
            }

            if (both <= 0) continue;
            // Another form of a word may weigh differently on the two sides.
            var likeness = Math.Min(1, 2 * both / (sum + name.Weight));
            var letter = same == terms.Count && name.Words.Length == terms.Count;
            exact |= letter;
            // The whole name stands in the query, its words together as a name is written: the query asks
            // for this among other things. A single word says less, except where it is a page or a goal.
            var stands = same == name.Words.Length && last - first == same - 1;
            if (stands && same >= 2) likeness = Math.Max(likeness, Named * Math.Min(1, 0.6 + both / sum));
            if (stands && same == 1 && _entries[entry].Kind == "goal") likeness = Math.Max(likeness, NamedByAWord);
            named |= (stands || (n == 0 && whole == name.Words.Length)) && _entries[entry].Kind is "page" or "goal";
            if (whole == terms.Count && (letter || name.Weight <= sum * 1.05) && !isName)
            {
                isName = true;
                // A page's own name is its title and its route.
                own = n == 0 || (n == 1 && _entries[entry].Kind == "page");
            }

            best = Math.Max(best, likeness);
        }

        return (best, isName, own, exact, named);
    }
}
