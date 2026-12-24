namespace Sedna.UI.Catalogue.Mcp;

/// <summary>What a selector of the stylesheet says about one class or id it names.</summary>
internal static class CssSelector
{
    /// <summary>How much a rule is about a name, the most first.</summary>
    public enum About
    {
        /// <summary><c>.card</c>: the name and nothing else.</summary>
        Alone,

        /// <summary><c>.card:hover</c>, <c>.card.card--flat</c>: the element, in a state or a variant.</summary>
        State,

        /// <summary><c>.page .card</c>: the element, in a place.</summary>
        Subject,

        /// <summary><c>.card .btn</c>: something else, inside or beside it.</summary>
        Context,

        /// <summary><c>a:not(.card)</c>: everything but it.</summary>
        Excluded,
    }

    /// <summary>The selectors of a list, split at the commas that are not inside brackets.</summary>
    public static List<string> Parts(string selector)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < selector.Length; i++)
        {
            if (selector[i] is '(' or '[') depth++;
            else if (selector[i] is ')' or ']') depth--;
            else if (selector[i] == ',' && depth == 0)
            {
                parts.Add(selector[start..i].Trim());
                start = i + 1;
            }
        }

        parts.Add(selector[start..].Trim());
        return parts;
    }

    public static About Of(string part, char sigil, string name)
    {
        var last = LastCompound(part);
        var about = About.Excluded;
        for (var at = part.IndexOf(name, StringComparison.Ordinal); at >= 0; at = part.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            if (at == 0 || part[at - 1] != sigil) continue;
            var end = at + name.Length;
            if (end < part.Length && (char.IsLetterOrDigit(part[end]) || part[end] is '-' or '_')) continue;
            if (InsideNot(part, at)) continue;

            var here = part.Length == name.Length + 1 ? About.Alone
                : at < last ? About.Context
                // Inside :has(), it is another element than the one the rule styles.
                : InsideHas(part, last, at) ? About.Context
                : last == 0 ? About.State : About.Subject;
            if (here < about) about = here;
        }

        return about;
    }

    /// <summary>Where the last compound begins: behind the last combinator outside brackets.</summary>
    private static int LastCompound(string part)
    {
        var depth = 0;
        for (var i = part.Length - 1; i >= 0; i--)
        {
            if (part[i] is ')' or ']') depth++;
            else if (part[i] is '(' or '[') depth--;
            else if (depth == 0 && part[i] is ' ' or '>' or '+' or '~' && depth == 0) return i + 1;
        }

        return 0;
    }

    private static bool InsideNot(string part, int at) => Inside(part, 0, at, ":not");

    private static bool InsideHas(string part, int from, int at) => Inside(part, from, at, ":has");

    private static bool Inside(string part, int from, int at, string function)
    {
        var depth = 0;
        for (var i = at; i > from; i--)
        {
            if (part[i] == ')') depth++;
            else if (part[i] == '(' && --depth < 0)
            {
                if (part.AsSpan(0, i).EndsWith(function)) return true;
                depth = 0;
            }
        }

        return false;
    }
}
