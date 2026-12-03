using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The Blazor initializer registers every event the library dispatches, and an event type the
/// app has already registered is left as it is rather than stopping the app from starting.
/// </summary>
public class InitializerTests : ScriptTestBase
{
    [Fact]
    public async Task An_event_the_app_registered_first_is_skipped_and_the_rest_are_registered()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("<p>App</p>");

        var registered = await page.EvaluateAsync<string[]>("""
            async () => {
              const names = [];
              const blazor = {
                registerCustomEventType(name) {
                  if (name === 'sedna-drop') throw new Error("The event 'sedna-drop' is already registered.");
                  names.push(name);
                }
              };
              (await import('/Sedna.UI.lib.module.js')).afterWebStarted(blazor);
              return names;
            }
            """);

        Assert.DoesNotContain("sedna-drop", registered);
        Assert.Contains("sedna-dragend", registered);
        Assert.Contains("sedna-resize", registered);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_page_without_the_library_script_starts_without_a_throw()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("<p>Sign in</p>");

        // A layout that does not load Sedna.UI.js, or a script that failed to load, still gets the
        // module from Blazor: every export must run with no window.sednaUi.
        var ran = await page.EvaluateAsync<string[]>("""
            async () => {
              const module = await import('/Sedna.UI.lib.module.js');
              window.sednaUi = undefined;
              const blazor = { registerCustomEventType() {} };
              const ran = [];
              for (const name of ['afterWebStarted', 'afterStarted', 'afterServerStarted', 'afterWebAssemblyStarted']) {
                module[name](blazor);
                ran.push(name);
              }
              return ran;
            }
            """);

        Assert.Equal(4, ran.Length);
        Assert.Empty(errors);
    }
}
