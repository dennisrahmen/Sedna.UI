using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// A text literal drawn with <c>content</c> carries empty alternative text — <c>'/' / ''</c> —
/// unless what it draws says something a reader needs. A separator, a bullet and a required
/// star are decoration; left without it they become part of the name of the link or the field
/// they sit in ("/Orders", "Name*").
/// </summary>
public partial class GeneratedContentAltTests
{
    [GeneratedRegex(@"content\s*:\s*(?<value>[^;{}]+)")]
    private static partial Regex Content();

    [GeneratedRegex(@"^\s*(?:'[^']*'|""[^""]*"")\s*$")]
    private static partial Regex BareLiteral();

    /// <summary>
    /// Literals that mean something and keep being read: a diff's plus and minus, the editor's
    /// list marker and check, and the "+N more" count of a combo's chips, which carry a number.
    /// </summary>
    private static readonly string[] Informative = ["\"+\"", "\"\\2212\"", "\"\\2022\"", "\"\\2713\""];

    [Fact]
    public void A_text_literal_in_generated_content_has_empty_alternative_text_unless_it_says_something()
    {
        var css = Assets.StripComments(Assets.Css);
        var offenders = new List<string>();
        foreach (Match m in Content().Matches(css))
        {
            var value = m.Groups["value"].Value.Trim();
            if (!BareLiteral().IsMatch(value) || value is "''" or "\"\"") continue;
            if (Informative.Contains(value, StringComparer.Ordinal)) continue;
            offenders.Add($"content: {value}");
        }
        Assert.True(offenders.Count == 0,
            "These text literals are read as part of the name of what they sit in. Give each an empty alternative, "
            + "`content: '/' / ''`, or list it in Informative when it says something:\n  " + string.Join("\n  ", offenders.Distinct()));
    }
}
