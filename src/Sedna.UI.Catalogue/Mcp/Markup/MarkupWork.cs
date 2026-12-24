using ModelContextProtocol;

namespace Sedna.UI.Catalogue.Mcp.Markup;

/// <summary>
/// The work one reading of some markup may take, in characters looked at: in proportion to its length,
/// whatever the markup leaves open. The endpoint is public, so the bound is on the work and not on a clock.
/// </summary>
internal sealed class MarkupWork(int length)
{
    private const int StepsPerCharacter = 200;
    private const long StepsAtLeast = 200_000;

    private readonly long _most = Math.Max(StepsAtLeast, (long)length * StepsPerCharacter);

    public long Steps { get; private set; }

    public void Spend(int steps)
    {
        Steps += steps;
        if (Steps > _most)
            throw new McpException(
                "The markup could not be read: too much in it is opened and never closed, a bracket or a quote for example. "
                + "Nothing was checked. Close what is open, or check one component at a time.");
    }
}
