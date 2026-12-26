namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// Sent once at the MCP handshake, and typically used as a system message.
/// </summary>
/// <remarks>
/// Phrased as rules rather than description, because a model acts on rules. At most
/// <see cref="Longest"/> characters: a client cuts longer instructions off at the end without
/// saying so, and the end is where the version rules would be.
/// </remarks>
internal static class McpInstructions
{
    /// <summary>What a client is sure to keep.</summary>
    public const int Longest = 2000;

    /// <summary>The description of <c>installedVersion</c>, the same on every tool.</summary>
    public const string InstalledVersion =
        "The Sedna.UI version in the app's .csproj, e.g. \"0.40.1\". Pass it always: the answer then warns about what that version lacks.";

    public const string Text = """
        Sedna.UI: CSS classes and design tokens for Blazor apps. Use these tools whenever you write, change, review or upgrade UI in an app that references the Sedna.UI NuGet package. Pages are plain HTML with library classes; there is no <DataTable>, <Card> or <AppShell> component.

        1. search first: what the user should be able to do ("let the user upload a file"), or a component, class or old class name. Start from the goal: a "goal" hit names the page to start from; get_guide with its id says which parts go together.
        2. get_example for the exact markup. Copy it, never write it from memory: an invented class does nothing, with no error.
        3. describe_class to choose a variant; describe_api for C# and the sednaUi script.
        4. check_markup on every page before you hand it over.

        Pass installedVersion (the version in the app's .csproj) to every tool that takes it. The catalogue can be ahead of that release: do not copy what meta.warning names, or whose since is newer or "unreleased".

        Upgrading: get_changes from the app's version marks the breaking releases and lists every old name with what to write now; get_integration_guide "upgrade" has the steps. Write all of what a name became, never replace a prefix.

        Rules:
        - Never write a CSS rule for a library class. Set a token, else use a variant, else add a class with the app's own prefix.
        - A small dialog in the page's own markup is <dialog class="modal" id="..."> awaited with ISednaUi.ShowModalAsync(id). One with its own .razor file opens with ISednaOverlays.ShowAsync<TComponent, TResult> and one <SednaOverlayHost /> in the layout, never through a @ref.
        - The library draws only its surfaces: toast, hover hint, Markdown preview, graph, rich-text editor, orb, chart, signature pad, picture crop, QR code, barcode, JSON viewer, Gantt chart. The controls, menus and legends around one are your markup.

        get_guide "principles": how to compose a page. get_integration_guide "rules": every rule for an app.
        """;
}
