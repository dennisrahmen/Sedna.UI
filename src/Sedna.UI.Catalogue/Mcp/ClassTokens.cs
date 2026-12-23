namespace Sedna.UI.Catalogue.Mcp;

/// <summary>The tokens of every <c>class</c> attribute in HTML or Razor markup.</summary>
/// <remarks>
/// A Razor expression is one token, quotes and spaces included:
/// <c>class="btn @(active ? "btn--go" : null)"</c> holds <c>btn</c> and the expression, because the
/// attribute does not end at a quote inside the brackets. <c>data-class</c> is another attribute.
/// </remarks>
internal static class ClassTokens
{
    // An expression longer than this is read as unclosed, which keeps the scan linear.
    private const int MaxExpression = 4096;

    public static IEnumerable<string> In(string markup)
    {
        var at = 0;
        while ((at = markup.IndexOf("class", at, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var own = at == 0 || !(char.IsLetterOrDigit(markup[at - 1]) || markup[at - 1] is '-' or '_' or '.' or ':' or '@');
            at += "class".Length;
            if (!own) continue;

            var i = Skip(markup, at);
            if (i >= markup.Length || markup[i] != '=') continue;
            i = Skip(markup, i + 1);
            if (i >= markup.Length || markup[i] is not ('"' or '\'')) continue;

            var quote = markup[i++];
            var tokens = new List<string>();
            var start = i;
            while (i < markup.Length && markup[i] != quote)
            {
                if (char.IsWhiteSpace(markup[i]))
                {
                    if (i > start) tokens.Add(markup[start..i]);
                    start = ++i;
                }
                else
                {
                    i = markup[i] == '@' ? AfterExpression(markup, i) : i + 1;
                }
            }

            // No closing quote: nothing here is an attribute.
            if (i >= markup.Length) continue;
            if (i > start) tokens.Add(markup[start..i]);
            at = i + 1;
            foreach (var token in tokens) yield return token;
        }
    }

    private static int Skip(string text, int at)
    {
        while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
        return at;
    }

    // Past "@name.Member(…)[…]" or "@(…)", from its @.
    private static int AfterExpression(string text, int at)
    {
        var i = at + 1;
        while (i < text.Length)
        {
            if (text[i] is '(' or '[')
            {
                var close = AfterBracket(text, i);
                if (close < 0) return i + 1;
                var explicitExpression = i == at + 1;
                i = close;
                if (explicitExpression) return i;
            }
            else if (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '.')
            {
                i++;
            }
            else
            {
                break;
            }
        }
        return i;
    }

    // Past the bracket that closes the one at <paramref name="open"/>, or -1. A bracket inside a
    // C# string or character is text.
    private static int AfterBracket(string text, int open)
    {
        var depth = 0;
        var end = Math.Min(text.Length, open + MaxExpression);
        for (var i = open; i < end; i++)
        {
            switch (text[i])
            {
                case '(' or '[' or '{':
                    depth++;
                    break;
                case ')' or ']' or '}':
                    if (--depth == 0) return i + 1;
                    break;
                case '"' or '\'':
                    i = ClosingQuote(text, i, end);
                    break;
            }
        }
        return -1;
    }

    // Where the literal that starts at <paramref name="open"/> closes, or <paramref name="end"/> or later.
    private static int ClosingQuote(string text, int open, int end)
    {
        var at = open + 1;
        while (at < end && text[at] != text[open]) at += text[at] == '\\' ? 2 : 1;
        return at;
    }
}
