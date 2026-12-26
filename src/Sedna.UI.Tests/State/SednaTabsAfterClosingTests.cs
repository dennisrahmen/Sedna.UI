namespace Sedna.UI.Tests.State;

/// <summary><c>SednaTabs.AfterClosing</c>: the tab selected once one has been closed.</summary>
public class SednaTabsAfterClosingTests
{
    [Theory]
    [InlineData("a", "a", "b")]
    [InlineData("b", "b", "c")]
    [InlineData("c", "c", "b")]
    [InlineData("a", "c", "c")]
    [InlineData("a", null, null)]
    [InlineData("gone", "gone", "a")]
    public void The_next_tab_or_the_one_before_it_is_selected(string closing, string? selected, string? expected) =>
        Assert.Equal(expected, SednaTabs.AfterClosing(["a", "b", "c"], closing, selected));

    [Fact]
    public void With_no_tab_left_nothing_is_selected() => Assert.Null(SednaTabs.AfterClosing(["a"], "a", "a"));
}
