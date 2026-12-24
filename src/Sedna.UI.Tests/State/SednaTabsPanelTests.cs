namespace Sedna.UI.Tests.State;

/// <summary><c>SednaTabs.Panel</c>: a focusable panel is a tab stop only while it is shown.</summary>
public class SednaTabsPanelTests
{
    [Fact]
    public void A_focusable_panel_is_a_stop_when_shown_and_not_when_hidden_and_an_ordinary_one_has_none()
    {
        Assert.Equal("0", SednaTabs.Panel("a", "a", focusable: true)["tabindex"]);
        Assert.Equal("-1", SednaTabs.Panel("b", "a", focusable: true)["tabindex"]);
        Assert.Equal("until-found", SednaTabs.Panel("b", "a", focusable: true)["hidden"]);
        Assert.DoesNotContain("tabindex", SednaTabs.Panel("a", "a").Keys);
        Assert.DoesNotContain("tabindex", SednaTabs.Panel("b", "a").Keys);
    }
}
