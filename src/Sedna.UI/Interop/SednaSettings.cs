using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Sedna.UI;

/// <summary>
/// <see cref="ISednaSettings"/> over <c>sednaUi.settings</c>.
/// </summary>
/// <remarks>
/// The state here is a cache of what the browser applied, filled by
/// <see cref="SettingsChanged"/> — which JavaScript calls on every
/// <c>sednaUi.settings.apply()</c>, including the ones this class's own setters cause. That is
/// deliberate: one writer for the document, one path into the state, and a setter that fails in
/// the browser therefore cannot leave C# believing it succeeded.
/// </remarks>
internal sealed class SednaSettings : ISednaSettings, IAsyncDisposable, IDisposable
{
    private readonly ISednaUi _ui;
    private readonly IJSRuntime _js;
    private readonly ILogger<SednaSettings>? _log;

    private DotNetObjectReference<SednaSettings>? _self;
    private int _watcher;
    private Task? _starting;
    private bool _disposed;

    public SednaSettings(ISednaUi ui, IJSRuntime jsRuntime, SednaUiOptions options, ILogger<SednaSettings>? logger = null)
    {
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _js = jsRuntime ?? throw new ArgumentNullException(nameof(jsRuntime));
        ArgumentNullException.ThrowIfNull(options);
        _log = logger;

        // The theme with nothing stored is the app's default, not the built-in name: until
        // StartAsync this is what a settings UI draws from, and reporting "sedna" to an app
        // whose default is its own theme shows the wrong option selected for one frame.
        Current = new SednaUiSettings { Theme = options.Default };
    }

    public SednaUiSettings Current { get; private set; }

    public bool IsLive { get; private set; }

    public event Action<SednaUiSettings>? Changed;

    public Task StartAsync()
    {
        // Idempotent in both directions: already watching, or a second call arriving while the
        // first is still awaiting interop, which waits for that one — Current is loaded when
        // either returns. A component calling this from OnAfterRenderAsync and a layout doing
        // the same is the ordinary case, not a misuse. A start that failed is tried again.
        if (_watcher != 0) return Task.CompletedTask;
        if (_starting is { IsCompleted: false } or { IsCompletedSuccessfully: true }) return _starting;
        return _starting = StartOnceAsync();
    }

    private async Task StartOnceAsync()
    {
        // An app's component test answers a call it was not told about with null: the start goes
        // through all the same, with the settings there were.
        Current = await _ui.LoadSettingsAsync() ?? Current;
        IsLive = true;
        if (_disposed) return;

        var self = _self = DotNetObjectReference.Create(this);
        try
        {
            // The settings come with the number, so a change made since the read above is not missed.
            var watch = await _js.InvokeAsync<SettingsWatch?>("sednaUi.watchSettings", self);
            _watcher = watch?.Id ?? 0;
            Current = watch?.Settings ?? Current;
        }
        catch
        {
            self.Dispose();
            _self = null;
            throw;
        }

        // Disposed while the browser was answering: there was no number to stop it by then.
        if (Volatile.Read(ref _disposed))
        {
            await StopAsync();
            return;
        }

        // After the watcher, so a change arriving between the read and the subscription is
        // not announced as if it were the initial state — and announced at all, because a
        // component that subscribed before calling this has not yet seen a single value.
        Announce();
    }

    /// <summary>What <c>sednaUi.watchSettings</c> answers.</summary>
    internal sealed record SettingsWatch(int Id, SednaUiSettings? Settings);

    /// <summary>
    /// Tells every subscriber. One that throws is logged and the rest are still told: an exception
    /// answered to the browser would look like a listener that is gone.
    /// </summary>
    private void Announce()
    {
        if (Changed is not { } changed) return;
        foreach (var handler in changed.GetInvocationList().Cast<Action<SednaUiSettings>>())
        {
            try
            {
                handler(Current);
            }
#pragma warning disable CA1031 // The app's own handler: whatever it throws, the others are told.
            catch (Exception ex) when (ex is not OutOfMemoryException)
#pragma warning restore CA1031
            {
                if (_log is not null) HandlerFailed(_log, ex);
            }
        }
    }

    private static readonly Action<ILogger, Exception?> HandlerFailed = LoggerMessage.Define(
        LogLevel.Error, new EventId(1, nameof(HandlerFailed)),
        "A handler of ISednaSettings.Changed threw. The settings are applied and the other handlers were told.");

    /// <summary>Called from JavaScript whenever the applied settings change.</summary>
    /// <remarks>
    /// Public because <c>[JSInvokable]</c> requires it. Not part of
    /// <see cref="ISednaSettings"/>: an app has no reason to call this, and one that did would be
    /// announcing a change the browser has not made.
    /// </remarks>
    [JSInvokable]
    public void SettingsChanged(SednaUiSettings settings)
    {
        if (settings is null) return;

        Current = settings;
        IsLive = true;
        Announce();
    }

    public Task SetThemeAsync(string theme)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(theme);
        return _ui.SaveSettingAsync("theme", theme);
    }

    public Task SetVariantAsync(string variant)
    {
        // Rejected rather than coerced. A typo silently falling back to dark is the failure this
        // exists to prevent: the reader's stored choice would be overwritten by the mistake.
        if (variant is not ("dark" or "light" or "system"))
            throw new ArgumentException(
                $"\"{variant}\" is not a variant. Use \"dark\", \"light\" or \"system\".",
                nameof(variant));

        return _ui.SaveSettingAsync("variant", variant);
    }

    public Task SetDensityAsync(string density)
    {
        if (density is not ("comfortable" or "compact" or "touch"))
            throw new ArgumentException(
                $"\"{density}\" is not a density. Use \"comfortable\", \"compact\" or \"touch\".",
                nameof(density));

        return _ui.SaveSettingAsync("density", density);
    }

    public Task SetColourBlindAsync(bool colourBlind) =>
        _ui.SaveSettingAsync("cvd", colourBlind ? "1" : "0");

    public Task SetContrastAsync(string contrast)
    {
        if (contrast is not ("system" or "more" or "off"))
            throw new ArgumentException(
                $"\"{contrast}\" is not a contrast. Use \"system\", \"more\" or \"off\".", nameof(contrast));

        return _ui.SaveSettingAsync("contrast", contrast);
    }

    public Task SetLanguageAsync(string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        return _ui.SaveSettingAsync("lang", language);
    }

    public Task SetDirectionAsync(string direction)
    {
        if (direction is not ("ltr" or "rtl"))
            throw new ArgumentException(
                $"\"{direction}\" is not a direction. Use \"ltr\" or \"rtl\".", nameof(direction));

        return _ui.SaveSettingAsync("dir", direction);
    }

    /// <summary>Stops listening and releases the reference JavaScript holds.</summary>
    /// <remarks>
    /// Both halves are guarded: disposal runs when a circuit ends, and by then the browser may
    /// already be gone — a JSDisconnectedException there is the normal case, not a fault worth
    /// propagating out of a Dispose.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return StopAsync();
    }

    /// <summary>
    /// For a scope disposed with <c>using</c>. No call to the browser, which could not be awaited:
    /// the script drops a listener whose .NET object is gone at the next change.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        _watcher = 0;
        _self?.Dispose();
        _self = null;
    }

    private async ValueTask StopAsync()
    {
        if (_watcher != 0)
        {
            try
            {
                await _js.InvokeVoidAsync("sednaUi.unwatchSettings", _watcher);
            }
            catch (JSDisconnectedException) { /* the circuit is gone; so is the listener */ }
            catch (TaskCanceledException) { /* shutting down mid-call */ }

            _watcher = 0;
        }

        _self?.Dispose();
        _self = null;
    }
}
