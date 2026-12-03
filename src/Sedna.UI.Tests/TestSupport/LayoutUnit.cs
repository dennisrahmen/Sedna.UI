namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// The smallest length a layout engine keeps: WebKit lays a box out in whole 1/64 pixels, so a box that is
/// 15 px by construction can measure 15.015625, and two boxes the stylesheet makes equal can differ by that.
/// A test that compares layout lengths allows this much, and never more than it.
/// </summary>
internal static class LayoutUnit
{
    /// <summary>One WebKit layout unit, in pixels.</summary>
    public const double WebKit = 1.0 / 64;

    /// <summary>What a comparison of layout lengths allows: one unit, and a tiny epsilon so a difference of exactly one passes.</summary>
    public const double Tolerance = WebKit + 1e-9;
}
