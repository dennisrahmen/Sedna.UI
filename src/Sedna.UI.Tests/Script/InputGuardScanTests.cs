using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Two rules every part that reads the keyboard or a pointer keeps, found by reading the
/// parts: a handler that moves with an arrow, Home, End or a page key leaves Alt, Ctrl and
/// Meta to the browser and the system, and a gesture follows the one pointer that began it.
/// </summary>
public partial class InputGuardScanTests
{
    internal static readonly string[] Directories =
        ["js-parts", "graph-parts", "chart-parts", "editor-parts", "orb-parts", "signature-parts", "qr-parts"];

    private static IEnumerable<(string File, string Text)> Parts() =>
        Directories.SelectMany(d => Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, d), "*.js"))
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => (Path.GetRelativePath(Assets.ProjectDir, f).Replace('\\', '/'), StripJsComments(File.ReadAllText(f))));

    private static string StripJsComments(string js) =>
        Regex.Replace(js, @"/\*.*?\*/|(?<![:'""\\])//[^\n]*", "", RegexOptions.Singleline);

    /// <summary>The text of the brace block that opens at or after <paramref name="from"/>.</summary>
    private static string Block(string text, int from)
    {
        var open = text.IndexOf('{', from);
        if (open < 0) return "";
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text[open..(i + 1)];
        }
        return text[open..];
    }

    [GeneratedRegex(@"(?:addEventListener\(\s*|\b(?:on|listen)\(\s*[\w.$]+\s*,\s*)'keydown'\s*,\s*(?<fn>function\b|\w+(?=\s*=>)|[\w.]+)")]
    private static partial Regex KeydownListener();

    [GeneratedRegex(@"\b(?:ArrowLeft|ArrowRight|ArrowUp|ArrowDown|Home|End|PageUp|PageDown)\b")]
    private static partial Regex MovingKey();

    /// <summary>
    /// Handlers that move with a key and take a chord on purpose, each with the chord: the
    /// platform's own for that control.
    /// </summary>
    private static readonly Dictionary<string, string> Chords = new(StringComparer.Ordinal)
    {
        ["js-parts/23-combo.js"] = "Alt+ArrowUp closes the list, as in the combobox pattern; Ctrl and Meta are left alone",
        ["js-parts/22-grid.js"] = "Ctrl or Meta with Home or End is the grid's first and last cell; arrows leave all three",
        ["js-parts/22-tree.js"] = "Ctrl or Meta with A selects all; every other chord returns first",
        ["js-parts/22-listbox.js"] = "Ctrl or Meta with A selects all; every other chord is left alone",
    };

    [Fact]
    public void A_handler_that_moves_with_a_key_leaves_Alt_Ctrl_and_Meta_alone()
    {
        var offenders = new List<string>();
        foreach (var (file, text) in Parts())
        {
            foreach (Match m in KeydownListener().Matches(text))
            {
                var fn = m.Groups["fn"].Value;
                string body;
                if (fn == "function" || Regex.IsMatch(text[(m.Index + m.Length)..], @"^\s*=>")) body = Block(text, m.Index);
                else
                {
                    var name = fn[(fn.LastIndexOf('.') + 1)..];
                    var def = Regex.Match(text, $@"(?:function\s+{Regex.Escape(name)}\s*\(|\b{Regex.Escape(name)}\s*[:=]\s*(?:function\s*)?\(?[\w, ]*\)?\s*(?:=>)?\s*\{{|\b{Regex.Escape(name)}\s*\([^)]*\)\s*\{{)");
                    // A handler held in a table or wrapped in an arrow is read where it is defined,
                    // else the whole part is read: a guard anywhere in it is a guard.
                    body = def.Success ? Block(text, def.Index) : text;
                }
                if (!MovingKey().IsMatch(body)) continue;
                var guarded = body.Contains("altKey", StringComparison.Ordinal)
                    && body.Contains("ctrlKey", StringComparison.Ordinal)
                    && body.Contains("metaKey", StringComparison.Ordinal);
                if (!guarded && !Chords.ContainsKey(file))
                    offenders.Add($"{file}:{text[..m.Index].Count(c => c == '\n') + 1}");
            }
        }
        Assert.True(offenders.Count == 0,
            "These key handlers move with an arrow, Home, End or a page key and do not state altKey, ctrlKey and metaKey; "
            + "a chord with one of them is the browser's, and a handler that takes it breaks Back, a tab switch or a caret jump. "
            + "Return on a modifier, or name the chord in Chords:\n  " + string.Join("\n  ", offenders));
    }

    /// <summary>
    /// Parts that listen for <c>pointermove</c> and are not a gesture a second pointer could
    /// join: a hover reads whichever pointer is over it.
    /// </summary>
    private static readonly Dictionary<string, string> Hovers = new(StringComparer.Ordinal)
    {
        ["js-parts/20-tips.js"] = "the hover hint follows whichever pointer is over its element",
    };

    [Fact]
    public void A_part_with_a_pointer_gesture_compares_the_pointer_it_follows()
    {
        var offenders = new List<string>();
        foreach (var (file, text) in Parts())
        {
            var gesture = text.Contains("pointermove", StringComparison.Ordinal)
                && (text.Contains("pointerup", StringComparison.Ordinal) || text.Contains("pointercancel", StringComparison.Ordinal));
            if (!gesture || Hovers.ContainsKey(file)) continue;
            if (!Regex.IsMatch(text, @"pointerId\s*[!=]==|[!=]==\s*[\w.]*pointerId|\.id\s*[!=]==\s*[\w.]*pointerId"))
                offenders.Add(file);
        }
        Assert.True(offenders.Count == 0,
            "These parts follow a pointer through pointermove and its release without comparing pointerId, so a second finger or "
            + "pen moves or ends the first one's gesture. Keep the id at pointerdown and compare it in move and up, or name the "
            + "part in Hovers:\n  " + string.Join("\n  ", offenders));
    }
}
