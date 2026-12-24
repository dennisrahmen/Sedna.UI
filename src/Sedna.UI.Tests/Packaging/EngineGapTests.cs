using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// A test that uses a tool Playwright offers for Chromium only says so through the named
/// capability: <c>Needs</c> on its mark, or the member of <c>BrowserEngine</c> where only part of
/// the test uses it. In both test projects.
/// </summary>
/// <remarks>
/// Without the gate the test fails in WebKit for a reason that is not the library's. With the
/// capability on its mark it is reported as skipped there, with the reason.
/// </remarks>
public class EngineGapTests
{
    private static readonly (string Tool, Regex Use, string Gate, Capability Needs)[] Gaps =
    [
        ("a CDP session", new(@"NewCDPSessionAsync"), "BrowserEngine.HasRawTouch", Capability.RawTouch),
        ("forced-colours emulation", new(@"ForcedColors\.Active"), "BrowserEngine.EmulatesForcedColors", Capability.ForcedColors),
        ("reading the clipboard", new(@"clipboard\.readText"), "BrowserEngine.ReadsClipboard", Capability.ClipboardRead),
        ("a routed request's cookie", new(@"TryGetValue\(""cookie"""), "BrowserEngine.ShowsRoutedCookies", Capability.RoutedCookies),
    ];

    private static readonly Regex TestStart = new(@"\[(?:Browser)?(?:Fact|Theory)\b", RegexOptions.Compiled);

    [Fact]
    public void Every_chromium_only_tool_is_behind_its_capability()
    {
        var offenders = new List<string>();

        foreach (var file in TestSources.All()
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}TestSupport{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                 && Path.GetFileName(f) != nameof(EngineGapTests) + ".cs"))
        {
            var source = File.ReadAllText(file);
            var starts = TestStart.Matches(source).Select(m => m.Index).Append(source.Length).ToList();

            for (var i = 0; i < starts.Count - 1; i++)
            {
                var test = source[starts[i]..starts[i + 1]];
                var name = Regex.Match(test, @"Task\s+(\w+)\(").Groups[1].Value;
                var mark = test.Split('\n')[0];

                foreach (var (tool, use, gate, needs) in Gaps)
                    if (use.IsMatch(test) && !test.Contains(gate, StringComparison.Ordinal) && !mark.Contains($"Capability.{needs}", StringComparison.Ordinal))
                        offenders.Add($"{Path.GetFileName(file)} {name}: uses {tool} without Needs = Capability.{needs} on its mark");
            }
        }

        Assert.True(offenders.Count == 0, string.Join('\n', offenders));
    }
}
