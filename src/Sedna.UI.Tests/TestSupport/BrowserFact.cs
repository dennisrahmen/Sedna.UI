using Xunit.Abstractions;
using Xunit.Sdk;

namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// What a browser test needs from the engine beyond a page. Each value is one entry of
/// <see cref="BrowserEngine"/>'s list of what Playwright can drive in one engine and not in the other.
/// </summary>
[Flags]
public enum Capability
{
    None = 0,

    /// <summary><see cref="BrowserEngine.HasRawTouch"/>.</summary>
    RawTouch = 1,

    /// <summary><see cref="BrowserEngine.EmulatesForcedColors"/>.</summary>
    ForcedColors = 2,

    /// <summary><see cref="BrowserEngine.ReadsClipboard"/>.</summary>
    ClipboardRead = 4,

    /// <summary><see cref="BrowserEngine.ShowsRoutedCookies"/>.</summary>
    RoutedCookies = 8,

    /// <summary><see cref="BrowserEngine.ScrollsWithArrowKeys"/>.</summary>
    ArrowKeyScroll = 16,
}

/// <summary>
/// A test that drives a browser. It is reported as skipped, with the reason, when the run has no
/// browser (<c>SEDNA_UI_BROWSER_TESTS=0</c>) or the engine cannot do what the test <see cref="Needs"/>.
/// </summary>
/// <remarks>
/// A test that returned early instead would be reported as passed while asserting nothing. Every
/// test carrying this has the trait <c>Needs=Browser</c>, which is how the workflow selects the
/// tests that a second engine can tell apart.
/// </remarks>
[TraitDiscoverer(BrowserTraitDiscoverer.TypeName, TestAssembly.Name)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class BrowserFactAttribute : FactAttribute, ITraitAttribute
{
    /// <summary>What the engine must be able to do for this test.</summary>
    public Capability Needs { get; set; }

    public override string? Skip
    {
        get => base.Skip ?? BrowserSkip.Reason(Needs);
        set => base.Skip = value;
    }
}

/// <summary><see cref="BrowserFactAttribute"/> for a test with data.</summary>
[TraitDiscoverer(BrowserTraitDiscoverer.TypeName, TestAssembly.Name)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class BrowserTheoryAttribute : TheoryAttribute, ITraitAttribute
{
    /// <inheritdoc cref="BrowserFactAttribute.Needs"/>
    public Capability Needs { get; set; }

    public override string? Skip
    {
        get => base.Skip ?? BrowserSkip.Reason(Needs);
        set => base.Skip = value;
    }
}

/// <summary>Why a browser test does not run, in the words <c>build/test-results.py</c> reads.</summary>
internal static class BrowserSkip
{
    public const string OptOutEnvVar = "SEDNA_UI_BROWSER_TESTS";

    /// <summary>True when the run deliberately has no browser.</summary>
    public static bool OptedOut => Environment.GetEnvironmentVariable(OptOutEnvVar) == "0";

    /// <summary>Null when the test runs.</summary>
    public static string? Reason(Capability needs)
    {
        if (OptedOut) return $"{OptOutEnvVar}=0";
        var missing = Enum.GetValues<Capability>().Where(c => c != Capability.None && needs.HasFlag(c) && !Has(c)).ToList();
        return missing.Count == 0 ? null : $"{BrowserEngine.Name} cannot: {string.Join(", ", missing)}";
    }

    public static bool Has(Capability capability) => capability switch
    {
        Capability.None => true,
        Capability.RawTouch => BrowserEngine.HasRawTouch,
        Capability.ForcedColors => BrowserEngine.EmulatesForcedColors,
        Capability.ClipboardRead => BrowserEngine.ReadsClipboard,
        Capability.RoutedCookies => BrowserEngine.ShowsRoutedCookies,
        Capability.ArrowKeyScroll => BrowserEngine.ScrollsWithArrowKeys,
        _ => throw new ArgumentOutOfRangeException(nameof(capability), capability, "Name the BrowserEngine member that answers for it."),
    };

    /// <summary>What a test that asks for a browser is told when there is none.</summary>
    public static string NoBrowser(string? unavailable) => unavailable is null
        ? "No browser is started yet."
        : OptedOut
            ? $"{OptOutEnvVar}=0, and this test asks for a browser. Mark it [BrowserFact] or [BrowserTheory], so that it is skipped."
            : $"No browser could be launched. Run `pwsh src/Sedna.UI.Tests/bin/Debug/net10.0/playwright.ps1 install {BrowserEngine.Name}`, "
              + $"or set {OptOutEnvVar}=0 to run only the tests that need none. Playwright said: {unavailable}";
}

/// <summary>Gives every browser test the trait <c>Needs=Browser</c>.</summary>
public sealed class BrowserTraitDiscoverer : ITraitDiscoverer
{
    public const string TypeName = "Sedna.UI.Tests.TestSupport." + nameof(BrowserTraitDiscoverer);

    public IEnumerable<KeyValuePair<string, string>> GetTraits(IAttributeInfo traitAttribute) =>
        [new("Needs", "Browser")];
}
