using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// What grows round a fold for a finger never takes its caret's place: every fold with a hit area of its own, combined
/// with every family that draws a caret on the summary, keeps the caret as a mouse sees it.
/// </summary>
public class TouchCaretTests : ScriptTestBase
{
    private static readonly string[] Folds = ["", "form-section", "agent-step", "reasoning", "output-details", "output-frames-fold"];
    private static readonly string[] Carets = ["disclosure", "accordion"];

    private static string Body => string.Concat(Carets.SelectMany(c => Folds.Select(f => c == "accordion"
        ? $"<div class='accordion' data-name='{c} {f}'><details class='{f}'><summary><span>Details</span></summary><p>Text</p></details></div>"
        : $"<div data-name='{c} {f}'><details class='{f} {c}'><summary><span>Details</span></summary><p>Text</p></details></div>")));

    private const string Caret = """
        () => [...document.querySelectorAll('[data-name]')].map(box => {
          const summary = box.querySelector('summary'), s = getComputedStyle(summary, box.dataset.name.startsWith('accordion') ? '::after' : '::before');
          return `${box.dataset.name}: ${[s.content, s.position, s.width, s.height, s.rotate, s.maskImage].join(' ')}`;
        })
        """;

    [BrowserFact]
    public async Task A_folds_caret_is_the_same_for_a_finger_and_a_mouse()
    {
        var mouse = await Open(Body, head: StylesheetTag);
        var expected = await mouse.EvaluateAsync<string[]>(Caret);
        Assert.All(expected, caret => Assert.DoesNotContain(": none", caret, StringComparison.Ordinal));

        var finger = await Open(Body, head: StylesheetTag, hasTouch: true);
        Assert.True(await finger.EvaluateAsync<bool>("() => matchMedia('(pointer: coarse)').matches"), "This page has no coarse pointer.");
        Assert.Equal(expected, await finger.EvaluateAsync<string[]>(Caret));
    }
}
