using Microsoft.JSInterop;

namespace Sedna.UI;

/// <summary>
/// The default <see cref="ISednaEditors"/>, calling <c>sednaUi.editor.invoke</c> through
/// <see cref="IJSRuntime"/>.
/// </summary>
/// <remarks>
/// Registered by <c>AddSednaUi</c>. Every method is one call to the bridge with the editor's id, a
/// method name and its arguments: the browser is the single implementation of every behaviour,
/// and an editor that is not there answers null rather than throwing into the circuit.
/// </remarks>
internal sealed class SednaEditors : ISednaEditors
{
    private const string Bridge = "sednaUi.editor.invoke";
    private readonly IJSRuntime _js;

    /// <summary>Creates the service.</summary>
    /// <param name="jsRuntime">The app's JavaScript runtime.</param>
    /// <exception cref="ArgumentNullException"><paramref name="jsRuntime"/> is null.</exception>
    public SednaEditors(IJSRuntime jsRuntime)
    {
        ArgumentNullException.ThrowIfNull(jsRuntime);
        _js = jsRuntime;
    }

    // No token: Blazor's own limit on a call applies. See "The interop boundary" in docs/architecture.md.
    private ValueTask<T> Call<T>(string editorId, string method, params object?[] args)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(editorId);
        return _js.InvokeAsync<T>(Bridge, [editorId, method, args]);
    }

    /// <inheritdoc />
    public async Task<SednaEditorState?> GetStateAsync(string editorId)
        => await Call<SednaEditorState?>(editorId, "state");

    /// <inheritdoc />
    public async Task<SednaEditorState?> SetHtmlAsync(string editorId, string? html)
        => await Call<SednaEditorState?>(editorId, "set", html ?? string.Empty);

    /// <inheritdoc />
    public async Task<SednaEditorState?> InsertTextAsync(string editorId, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return await Call<SednaEditorState?>(editorId, "insert", text);
    }

    /// <inheritdoc />
    public async Task<SednaEditorState?> InsertImageAsync(string editorId, string url, string? alt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return await Call<SednaEditorState?>(editorId, "image", url, alt ?? string.Empty);
    }

    /// <inheritdoc />
    public async Task<SednaEditorState?> InsertImageAsync(string editorId, string url, string? alt, int? width, int? height = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return await Call<SednaEditorState?>(editorId, "image", url, alt ?? string.Empty, width, height);
    }

    /// <inheritdoc />
    public async Task<SednaEditorState?> InsertVideoAsync(string editorId, string url, string? label = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return await Call<SednaEditorState?>(editorId, "video", url, label ?? string.Empty);
    }

    /// <inheritdoc />
    public async Task<SednaEditorState?> InsertVideoAsync(string editorId, string url, string? label, int? width, int? height = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return await Call<SednaEditorState?>(editorId, "video", url, label ?? string.Empty, width, height);
    }

    /// <inheritdoc />
    public async Task<IJSStreamReference?> OpenFileAsync(string editorId, string fileId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(editorId);
        return await _js.InvokeAsync<IJSStreamReference?>(Bridge, cancellationToken, [editorId, "file", new object?[] { fileId }]);
    }

    /// <inheritdoc />
    public async Task<int?> SetMentionsAsync(string editorId, IEnumerable<SednaMention> mentions)
    {
        ArgumentNullException.ThrowIfNull(mentions);
        return await Call<int?>(editorId, "mentions", new object?[] { mentions.ToArray() });
    }

    /// <inheritdoc />
    public async Task FocusAsync(string editorId)
        => await Call<object?>(editorId, "focus");

    /// <inheritdoc />
    public async Task SetEnabledAsync(string editorId, bool enabled)
        => await Call<object?>(editorId, "enable", enabled);
}
