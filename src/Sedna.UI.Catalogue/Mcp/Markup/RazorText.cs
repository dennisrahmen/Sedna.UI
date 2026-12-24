namespace Sedna.UI.Catalogue.Mcp.Markup;

/// <summary>Where a Razor expression, a block and a C# literal end.</summary>
internal static class RazorText
{
    // An expression longer than this is read as unclosed.
    private const int MaxExpression = 4096;

    /// <summary>Past <c>@name.Member(…)[…]</c> or <c>@(…)</c>, from its <c>@</c>. An <c>@@</c> is an
    /// escaped at sign.</summary>
    public static int AfterExpression(string text, int at, MarkupWork work)
    {
        var i = at + 1;
        if (i < text.Length && text[i] == '@') return i + 1;
        while (i < text.Length)
        {
            if (text[i] is '(' or '[')
            {
                var close = AfterBracket(text, i, MaxExpression, work);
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
    /// C# string, a character or a comment is text.</summary>
    public static int AfterBracket(string text, int open, int limit, MarkupWork work)
    {
        var depth = 0;
        var end = (int)Math.Min(text.Length, (long)open + limit);
        var i = open;
        for (; i < end; i++)
        {
            switch (text[i])
            {
                case '(' or '[' or '{':
                    depth++;
                    break;
                case ')' or ']' or '}':
                    if (--depth > 0) break;
                    work.Spend(i - open + 1);
                    return i + 1;
                case '"':
                    i = ClosingQuote(text, i, end);
                    break;
                case '\'':
                    // An apostrophe in the text of a fragment opens nothing.
                    var close = ClosingQuote(text, i, Math.Min(end, i + LongestCharacter));
                    if (close < Math.Min(end, i + LongestCharacter)) i = close;
                    break;
                case '/' when i + 1 < end && text[i + 1] is '/' or '*':
                    var after = text[i + 1] == '/' ? text.IndexOf('\n', i, end - i) : text.IndexOf("*/", i + 2, end - i - 2, StringComparison.Ordinal);
                    i = after < 0 ? end : text[i + 1] == '/' ? after : after + 1;
                    break;
            }
        }
        work.Spend(i - open + 1);
        return -1;
    }

    /// <summary>The string literals of an expression, and the operator beside each: what stands before it up to
    /// the one before, and what follows. A string inside another literal's hole is not reported.</summary>
    public static IEnumerable<(string Value, Range Before, Range After)> Literals(string expression)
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
            yield return (expression[(i + 1)..close], from..i, (close + 1)..);
            i = close;
            from = close + 1;
        }
    }

    // The longest character literal, '\U0001F600'.
    private const int LongestCharacter = 13;

    // Where the literal that starts at open closes, or end or later.
    private static int ClosingQuote(string text, int open, int end)
    {
        var at = open + 1;
        while (at < end && text[at] != text[open]) at += text[at] == '\\' ? 2 : 1;
        return at;
    }
}
