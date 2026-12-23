namespace Sedna.UI;

/// <summary>
/// The options <c>sednaUi.configure()</c> accepts, in C# form.
/// </summary>
/// <remarks>
/// Set these through <c>AddSednaUi</c>. They are pushed to the browser by
/// <see cref="ISednaUi.ConfigureAsync"/>, which an app calls once from
/// <c>OnAfterRenderAsync(firstRender)</c> — an interop call cannot run during
/// prerendering.
/// </remarks>
public sealed class SednaUiOptions
{
    /// <summary>Whether only <c>AddSednaUi()</c> without options has registered this, so a later call may still set it.</summary>
    internal bool Unconfigured { get; set; }

    /// <summary>
    /// The <c>localStorage</c> key prefix. Defaults to <c>sedna.</c>.
    /// </summary>
    /// <remarks>
    /// <c>localStorage</c> is origin-scoped, so apps on separate domains cannot
    /// collide and this needs no changing. Override it only when two apps share one
    /// origin under different paths — and then set the same value in
    /// <c>data-prefix</c> on the boot script, or the theme is not found on reload.
    /// </remarks>
    public string StoragePrefix { get; set; } = "sedna.";

    /// <summary>
    /// Icon for desktop notifications, as a URL. Null uses the browser's default.
    /// </summary>
    public string? NotifyIcon { get; set; }

    /// <summary>
    /// Also mirror the language into a <c>&lt;prefix&gt;lang</c> cookie, so a
    /// server-rendered app can prerender in the chosen language. Cookies are not
    /// origin-scoped the way <c>localStorage</c> is, so the prefix matters here
    /// even when it does not elsewhere.
    /// </summary>
    public bool LangCookie { get; set; }

    /// <summary>
    /// The accessible name of a toast's close button. Defaults to <c>Dismiss</c>.
    /// </summary>
    /// <remarks>
    /// The one word the library writes into the page itself — everything else on screen is the
    /// app's markup — so an app not written in English sets it once here. It reaches the script
    /// through <see cref="ISednaUi.ConfigureAsync"/>; a single toast can still override it with
    /// the <c>dismissLabel</c> argument of <see cref="ISednaUi.ToastAsync"/>.
    /// </remarks>
    public string ToastDismissLabel { get; set; } = "Dismiss";

    /// <summary>
    /// Lays the toast stack out as a pile: the newest toast in front and the ones before it
    /// peeking out behind, opened out while the pointer or the focus is on it. Defaults to
    /// <see langword="false"/>, a column of toasts.
    /// </summary>
    /// <remarks>
    /// While the pile is open every toast in it holds its timer, so none goes while it is
    /// being read. Sent to the script as <c>toastPile</c> by <see cref="ISednaUi.ConfigureAsync"/>.
    /// </remarks>
    public bool ToastPile { get; set; }

    /// <summary>
    /// How many toasts show at once. The oldest beyond it wait out of sight, their timers
    /// held, and show as the toasts in front of them go. Defaults to 0, which shows every one.
    /// </summary>
    /// <remarks>Sent to the script as <c>toastLimit</c> by <see cref="ISednaUi.ConfigureAsync"/>.</remarks>
    public int ToastLimit { get; set; }

    /// <summary>
    /// The registered themes. <see cref="SednaBrandStyle"/> and <see cref="SednaUiBrand.ToCss"/>
    /// emit palette CSS for every one of these, reachable at <c>[data-theme="&lt;name&gt;"]</c>.
    /// </summary>
    /// <remarks>
    /// Defaults to just <see cref="SednaTheme.Sedna"/>. A theme name appearing more than once is
    /// not rejected here; <see cref="SednaUiBrand.ToCss"/> matches <see cref="Default"/> against
    /// the first one found.
    /// </remarks>
    public IReadOnlyList<SednaTheme> Themes { get; set; } = [SednaTheme.Sedna];

    /// <summary>
    /// Which registered theme's palette is emitted at bare <c>:root</c>, so it applies with no
    /// <c>data-theme</c> attribute present. Must name a theme in <see cref="Themes"/>.
    /// </summary>
    /// <remarks>
    /// This is also the name the browser stamps on <c>&lt;html data-theme&gt;</c> when nothing is
    /// stored, so it has to reach the two scripts as well:
    /// <see cref="ISednaUi.ConfigureAsync"/> pushes it to <c>Sedna.UI.js</c>, and the boot
    /// script takes it from <c>data-theme-default</c> on its own tag — render that from here
    /// rather than retyping it. Left at <c>sedna</c> while this is an app's own theme, the
    /// first visit — the one with nothing stored — is stamped with a name that selects a
    /// different registered palette, or one no theme answers to.
    /// </remarks>
    public string Default { get; set; } = "sedna";
}
