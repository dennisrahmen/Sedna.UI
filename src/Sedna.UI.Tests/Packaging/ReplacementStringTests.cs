using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// Text from the page or the reader is never a replacement <em>string</em>: <c>$&amp;</c>, <c>$1</c> and <c>$'</c> in it would expand.
/// A pattern's replacement that is not a literal is a function.
/// </summary>
public class ReplacementStringTests
{
    private static readonly Regex Replace = new(@"\.replace\(\s*/(?:[^/\\\n]|\\.)+/[a-z]*\s*,\s*(?<arg>[^,;\n]*?)\s*\)\s*[;):,]?", RegexOptions.Compiled);

    [Fact]
    public void A_replacement_that_is_not_a_literal_is_a_function()
    {
        var offenders = new List<string>();
        foreach (var dir in Directory.EnumerateDirectories(Assets.ProjectDir, "*-parts"))
            foreach (var file in Directory.EnumerateFiles(dir, "*.js"))
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var t = lines[i].TrimStart();
                    if (t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith('*')) continue;
                    foreach (Match m in Replace.Matches(lines[i]))
                    {
                        var arg = m.Groups["arg"].Value;
                        var literal = arg.StartsWith('\'') || arg.StartsWith('"') || arg.StartsWith('`') || arg.StartsWith("function", StringComparison.Ordinal) || arg.StartsWith("String(", StringComparison.Ordinal) || arg.Contains("=>", StringComparison.Ordinal);
                        if (!literal) offenders.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
                    }
                }
            }

        Assert.True(offenders.Count == 0, "A variable is a replacement string, so a `$&` in it expands. Return it from a function:\n" + string.Join("\n", offenders));
    }
}
