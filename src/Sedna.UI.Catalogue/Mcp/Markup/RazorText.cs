namespace Sedna.UI.Catalogue.Mcp.Markup;

/// <summary>Where a Razor expression, a block and a C# literal end.</summary>
internal static class RazorText
{
    // An expression longer than this is read as unclosed, which keeps the scan linear.
    private const int MaxExpression = 4096;

    /// <summary>Past <c>@name.Member(…)[…]</c> or <c>@(…)</c>, from its <c>@</c>. An <c>@@</c> is an
    /// escaped at sign.</summary>
    public static int AfterExpression(string text, int at)
    {
        var i = at + 1;
        if (i < text.Length && text[i] == '@') return i + 1;
        while (i < text.Length)
        {
            if (text[i] is '(' or '[')
            {
                var close = AfterBracket(text, i, MaxExpression);
                if (close < 0) return i + 1;
                var explicitExpression = i == at + 1;
                i = close;
                if (explicitExpression) return i;
            }
            else if (char.IsLetterOrDigit(text[i]) || text[i] == '_'
                || (text[i] is '.' or '?' or '!' && i + 1 < text.Length && (char.IsLetter(text[i + 1]) || text[i + 1] is '.' or '_')))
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

    /// <summary>Past the bracket that closes the one at <paramref name="open"/>, or -1. A bracket inside a
    /// C# string or character is text.</summary>
    public static int AfterBracket(string text, int open, int limit)
    {
        var depth = 0;
        var end = (int)Math.Min(text.Length, (long)open + limit);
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

    /// <summary>The string literals of an expression, with what stands before each: the text up to the
    /// one before it. A string inside another literal's hole is not reported.</summary>
    public static IEnumerable<(string Before, string Value, string After)> Literals(string expression)
    {
        var from = 0;
        for (var i = 0; i < expression.Length; i++)
        {
            if (expression[i] == '\'')
            {
                i = ClosingQuote(expression, i, expression.Length);
                continue;
            }

            if (expression[i] != '"') continue;
            var close = ClosingQuote(expression, i, expression.Length);
            if (close >= expression.Length) yield break;
            yield return (expression[from..i], expression[(i + 1)..close], expression[(close + 1)..]);
            i = close;
            from = close + 1;
        }
    }

    // Where the literal that starts at open closes, or end or later.
    private static int ClosingQuote(string text, int open, int end)
    {
        var at = open + 1;
        while (at < end && text[at] != text[open]) at += text[at] == '\\' ? 2 : 1;
        return at;
    }
}
