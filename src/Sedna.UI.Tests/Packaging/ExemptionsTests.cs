using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary><see cref="Exemptions"/> takes out what is exempt and refuses an entry that exempts nothing.</summary>
public class ExemptionsTests
{
    [Fact]
    public void What_is_not_exempt_is_left()
        => Assert.Equal(["b"], Exemptions.Apply("List", ["a", "b", "b"], ["a"]));

    [Fact]
    public void An_entry_that_exempts_nothing_fails_and_is_named()
    {
        var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => Exemptions.Apply("List", ["a"], ["a", "gone"]));
        Assert.Contains("Remove from List", failure.Message, StringComparison.Ordinal);
        Assert.Contains("gone", failure.Message, StringComparison.Ordinal);
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => Exemptions.Apply("List", ["a"], ["a", "a"]));
    }

    [Fact]
    public void A_list_can_say_what_an_entry_matches()
        => Assert.Equal([".b"], Exemptions.Apply("List", [".a > img", ".b"], ["a"], (f, e) => f.Contains(e, StringComparison.Ordinal)));
}
