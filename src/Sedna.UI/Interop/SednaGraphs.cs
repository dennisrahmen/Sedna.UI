using Microsoft.JSInterop;

namespace Sedna.UI;

/// <summary>
/// The default <see cref="ISednaGraphs"/>, calling <c>sednaUi.graph.invoke</c> through
/// <see cref="IJSRuntime"/>.
/// </summary>
/// <remarks>
/// Registered by <c>AddSednaUi</c>. Every method is one call to the bridge with the graph's id, a
/// method name and its arguments: the browser is the single implementation of every behaviour,
/// and a graph that is not there answers null rather than throwing into the circuit.
/// </remarks>
internal sealed class SednaGraphs : ISednaGraphs
{
    private const string Bridge = "sednaUi.graph.invoke";
    private readonly IJSRuntime _js;

    /// <summary>Creates the service.</summary>
    /// <param name="jsRuntime">The app's JavaScript runtime.</param>
    /// <exception cref="ArgumentNullException"><paramref name="jsRuntime"/> is null.</exception>
    public SednaGraphs(IJSRuntime jsRuntime)
    {
        ArgumentNullException.ThrowIfNull(jsRuntime);
        _js = jsRuntime;
    }

    // No token: Blazor's own limit on a call applies. See "The interop boundary" in docs/architecture.md.
    private ValueTask<T> Call<T>(string graphId, string method, params object?[] args)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(graphId);
        return _js.InvokeAsync<T>(Bridge, [graphId, method, args]);
    }

    private ValueTask<T> Wait<T>(string graphId, string method, CancellationToken cancellationToken, params object?[] args)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(graphId);
        return _js.InvokeAsync<T>(Bridge, cancellationToken, [graphId, method, args]);
    }

    /// <inheritdoc />
    public async Task<SednaGraphStats?> SetDataAsync(string graphId, SednaGraphData data, bool relayout = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        return await Wait<SednaGraphStats?>(graphId, "set", cancellationToken, data, new { relayout });
    }

    /// <inheritdoc />
    public async Task<SednaGraphStats?> FilterAsync(string graphId, SednaGraphFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return await Wait<SednaGraphStats?>(graphId, "filter", cancellationToken, filter);
    }

    /// <inheritdoc />
    public async Task<SednaGraphStats?> SearchAsync(string graphId, string? text, CancellationToken cancellationToken = default)
        => await Wait<SednaGraphStats?>(graphId, "search", cancellationToken, text ?? string.Empty);

    /// <inheritdoc />
    public async Task SelectAsync(string graphId, string? nodeId)
        => await Call<SednaGraphStats?>(graphId, "select", nodeId);

    /// <inheritdoc />
    public async Task<SednaGraphStats?> FocusAsync(string graphId, string? nodeId, int depth = 1,
        CancellationToken cancellationToken = default)
        => await Wait<SednaGraphStats?>(graphId, "focus", cancellationToken, nodeId, Math.Clamp(depth, 1, 6));

    /// <inheritdoc />
    public async Task LayoutAsync(string graphId, string? layout = null, string? direction = null,
        CancellationToken cancellationToken = default)
        => await Wait<SednaGraphStats?>(graphId, "layout", cancellationToken, layout, new { direction });

    /// <inheritdoc />
    public async Task SetOptionAsync(string graphId, string option, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(option);
        await Call<SednaGraphStats?>(graphId, "option", option, value);
    }

    /// <inheritdoc />
    public async Task FitAsync(string graphId)
        => await Call<object?>(graphId, "fit");

    /// <inheritdoc />
    public async Task ZoomAsync(string graphId, double factor)
    {
        // NaN compares false with everything, so it is refused by name rather than by `<= 0`.
        if (!double.IsFinite(factor) || factor <= 0)
            throw new ArgumentOutOfRangeException(nameof(factor), factor, "A zoom factor is a positive number.");
        await Call<object?>(graphId, "zoom", factor);
    }

    /// <inheritdoc />
    public async Task<byte[]?> ExportAsync(string graphId, SednaGraphExport format = SednaGraphExport.Svg,
        long maxBytes = 50_000_000, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

        // A stream rather than a return value: a picture of a few records is already past a
        // Blazor Server circuit's default message size, and a call over it never completes.
        var reference = await Wait<IJSStreamReference?>(graphId, "export", cancellationToken, Name(format));
        if (reference is null) return null;
        await using (reference)
        {
            if (reference.Length == 0) return null;
            await using var stream = await reference.OpenReadStreamAsync(maxBytes, cancellationToken);
            using var bytes = new MemoryStream((int)Math.Min(reference.Length, int.MaxValue));
            await stream.CopyToAsync(bytes, cancellationToken);
            return bytes.ToArray();
        }
    }

    /// <inheritdoc />
    public async Task DownloadAsync(string graphId, SednaGraphExport format = SednaGraphExport.Svg, string? fileName = null,
        CancellationToken cancellationToken = default)
        => await Wait<object?>(graphId, "download", cancellationToken, Name(format), fileName);

    /// <inheritdoc />
    public async Task<SednaGraphStats?> CollapseAsync(string graphId, string? groupId = null,
        CancellationToken cancellationToken = default)
        => await Wait<SednaGraphStats?>(graphId, "collapse", cancellationToken, groupId);

    /// <inheritdoc />
    public async Task<SednaGraphStats?> ExpandAsync(string graphId, string? groupId = null,
        CancellationToken cancellationToken = default)
        => await Wait<SednaGraphStats?>(graphId, "expand", cancellationToken, groupId);

    /// <inheritdoc />
    public async Task SetDrawingAsync(string graphId, bool enabled)
        => await Call<object?>(graphId, "connect", enabled);

    /// <inheritdoc />
    public async Task SetHullsAsync(string graphId, bool enabled)
        => await Call<object?>(graphId, "hulls", enabled);

    /// <inheritdoc />
    public async Task<SednaGraphStats?> ReloadAsync(string graphId, CancellationToken cancellationToken = default)
        => await Wait<SednaGraphStats?>(graphId, "reload", cancellationToken);

    /// <inheritdoc />
    public async Task<SednaGraphStats?> StatsAsync(string graphId)
        => await Call<SednaGraphStats?>(graphId, "stats");

    private static string Name(SednaGraphExport format) => format == SednaGraphExport.Png ? "png" : "svg";
}
