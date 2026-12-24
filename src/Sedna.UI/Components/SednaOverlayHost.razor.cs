using Microsoft.AspNetCore.Components;

namespace Sedna.UI;

/// <summary>
/// Renders the app components <see cref="ISednaOverlays"/> is presenting.
/// </summary>
/// <remarks>
/// <para>
/// Place it once, in the layout, inside the interactive render tree:
/// <code>
/// &lt;div class="layout"&gt;
///     …
/// &lt;/div&gt;
/// &lt;SednaOverlayHost /&gt;
/// </code>
/// </para>
/// <para>
/// A presenter, in the root <c>CLAUDE.md</c>'s sense: it renders no element of its own, only
/// each app component in turn, and every <c>&lt;dialog&gt;</c> on screen is the one that
/// component wrote. Where it sits in the layout does not matter for stacking — an open modal
/// dialog is in the top layer, which ignores the DOM position entirely.
/// </para>
/// <para>
/// Of two hosts in the same circuit the first renders, so a layout nested in another cannot
/// show every overlay twice. When it goes, the other one takes over.
/// </para>
/// </remarks>
public partial class SednaOverlayHost
{
    private SednaOverlays? _service;

    [Inject] private ISednaOverlays Overlays { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        // A replaced ISednaOverlays — a test double — has no list to render.
        if (Overlays is not SednaOverlays service) return;

        _service = service;
        service.Attach(this);
        service.Changed += OnChanged;
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        if (_service?.IsActive(this) != true) return;
        foreach (var entry in _service.Open) SednaOverlays.MarkRendered(entry);
    }

    private Task OnChanged() => InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_service is null) return;
        _service.Changed -= OnChanged;
        _service.Detach(this);
        _service = null;
    }
}
