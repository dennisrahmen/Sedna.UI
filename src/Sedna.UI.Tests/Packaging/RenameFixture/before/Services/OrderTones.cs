namespace Orders;

/// <summary>btn-go in a comment.</summary>
public static class OrderTones
{
    public static string Badge(string text) => $"<span class=\"badge badge-warn\">{text}</span>";
    public static string Button(bool late) => "btn " + (late ? "btn-warn" : "btn-go");
    public static string Classes(string tone) => $"badge badge-{tone} badge-warn";
    public static string Joined(string tone) => "badge-" + tone;
    public static string Raw => """
        <button class="btn btn-go" id="btn-go">Send</button>
        """;
    public static string Verbatim => @"<i class=""badge badge-warn""></i>";
    public static string Shadow => "var(--shadow-flyout)";
    public static string App => "myapp-late badge-warn";
    public const string File = "btn-go";
    public static bool Is(string css) => css is "btn-go" or "btn-warn";
    public static void Write(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "btn-go");
        builder.AddAttribute(2, "id", "btn-go");
        builder.AddAttribute(3, "data-output-follow", true);
    }
    public static Task Compact(ISednaSettings settings) => settings.SetCompactAsync(true);
    public static Task Other(IScroller scroller) => scroller.RevealAsync("orders");
}
