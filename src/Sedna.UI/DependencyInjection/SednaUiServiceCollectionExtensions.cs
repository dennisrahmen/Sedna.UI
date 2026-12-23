using Sedna.UI;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers Sedna.UI's services.
/// </summary>
/// <remarks>
/// In the <c>Microsoft.Extensions.DependencyInjection</c> namespace by convention,
/// so <c>AddSednaUi()</c> is reachable in <c>Program.cs</c> without a using
/// directive.
/// </remarks>
public static class SednaUiServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="ISednaUi"/>, the typed wrapper over the browser API,
    /// <see cref="ISednaSettings"/>, the applied appearance settings as bindable state,
    /// <see cref="ISednaOverlays"/>, the presenter for app components shown as overlays,
    /// <see cref="ISednaGraphs"/>, typed access to the graphs on a page, and
    /// <see cref="ISednaEditors"/>, typed access to its rich-text editors.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional: the options to push with <see cref="ISednaUi.ConfigureAsync"/>.</param>
    /// <returns>The same collection, so calls chain.</returns>
    /// <remarks>
    /// <para>
    /// The service is <b>scoped</b>, because <see cref="Microsoft.JSInterop.IJSRuntime"/>
    /// is: in Blazor Server one scope is one circuit, and a singleton would call
    /// into whichever browser connected first.
    /// </para>
    /// <para>
    /// Calling this more than once is harmless: the services are registered once, and the
    /// options are those of the first call that passes <paramref name="configure"/>. So a
    /// library can call <c>AddSednaUi()</c> before or after the app does and the app's
    /// options stand; a library should pass none of its own.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is null.</exception>
    public static IServiceCollection AddSednaUi(
        this IServiceCollection services,
        Action<SednaUiOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var registered = services.LastOrDefault(d => d.ServiceType == typeof(SednaUiOptions) && !d.IsKeyedService);
        if (registered is null)
        {
            var options = new SednaUiOptions { Unconfigured = configure is null };
            configure?.Invoke(options);
            services.AddSingleton(options);
        }
        else if (configure is not null && registered.ImplementationInstance is SednaUiOptions { Unconfigured: true } defaults)
        {
            // Registered by a call that set nothing: this is the first one with something to say.
            configure(defaults);
            defaults.Unconfigured = false;
        }

        services.TryAddScoped<ISednaUi, SednaUi>();
        services.TryAddScoped<ISednaSettings, SednaSettings>();
        services.TryAddScoped<ISednaOverlays, SednaOverlays>();
        services.TryAddScoped<ISednaGraphs, SednaGraphs>();
        services.TryAddScoped<ISednaEditors, SednaEditors>();

        return services;
    }
}
