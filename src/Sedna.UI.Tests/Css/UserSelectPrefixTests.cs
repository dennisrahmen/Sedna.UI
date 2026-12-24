using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// WebKit answers <c>CSS.supports('user-select', 'none')</c> with true and still selects the text:
/// only <c>-webkit-user-select</c> stops a selection there. Every rule that sets one sets both.
/// </summary>
public class UserSelectPrefixTests
{
    [Fact]
    public void Every_rule_that_sets_user_select_sets_the_prefixed_property_too()
    {
        var css = Assets.StripComments(File.ReadAllText(Assets.CssPath));
        var bare = new List<string>();
        foreach (Match rule in Regex.Matches(css, @"(?<sel>[^{};]+)\{(?<body>[^{}]*)\}"))
        {
            var body = rule.Groups["body"].Value;
            var unprefixed = Regex.Matches(body, @"(?<![-\w])user-select\s*:\s*([^;}]+)");
            foreach (Match d in unprefixed)
            {
                var value = Regex.Escape(d.Groups[1].Value.Trim());
                if (!Regex.IsMatch(body, @"-webkit-user-select\s*:\s*" + value))
                    bare.Add(Assets.Squash(rule.Groups["sel"].Value) + " { user-select: " + d.Groups[1].Value.Trim() + " }");
            }
        }
        Assert.True(bare.Count == 0,
            "These rules set user-select with no matching -webkit-user-select in the same rule:\n" + string.Join('\n', bare));
    }
}
