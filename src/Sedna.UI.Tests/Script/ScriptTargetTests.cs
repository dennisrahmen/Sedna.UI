using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Every public member that takes an element takes its id as well, and one the page does not have is
/// no error: an exception would cross into the app's circuit and end it.
/// </summary>
public class ScriptTargetTests : ScriptTestBase
{
    private const string Body = """
        <div class="form-combo" data-combo id="combo"><div class="form-combo-box"><input class="form-combo-input" role="combobox" aria-expanded="false" aria-label="Fruit"></div>
          <div class="form-combo-panel"><div class="form-combo-list" role="listbox"><div class="form-combo-option" role="option">Apple</div></div></div></div>
        <div class="listbox" id="listbox" role="listbox" aria-label="Rows" tabindex="0"><div role="option" aria-selected="true" data-value="one">One</div></div>
        <button class="btn" id="opener" type="button">Open</button>
        <div class="popover" id="panel" popover>Panel</div>
        <div class="output" id="pane" data-follow style="height:60px;overflow:auto"><div style="height:300px">Lines</div></div>
        <table class="table"><tbody class="sticky-group-head"><tr><td><button id="group" type="button" data-group-toggle aria-expanded="true">Group</button></td></tr></tbody></table>
        <div class="code-block code-block--clamped" id="code"><pre>a</pre></div>
        <p class="text-clamp-2" id="text">Text</p><button type="button" id="clamp" data-clamp-toggle aria-expanded="false">More</button>
        <div id="card" style="height:100px"><div id="handle" data-resize="--card-height" role="separator" tabindex="0" aria-label="Height" aria-valuenow="100"></div></div>
        <div class="ghost-field"><textarea id="ghost" data-suggestion="hello"></textarea><div class="ghost-text"></div></div>
        <div class="md-editor" id="editor"><textarea id="md" data-md-input>word</textarea></div>
        <div class="workflow" id="flow" data-follow></div>
        <div class="tabs" data-tabs role="tablist" aria-label="Views"><button role="tab" id="tab-a" aria-controls="p-a" aria-selected="true">A</button><button role="tab" id="tab-b" aria-controls="p-b" aria-selected="false">B</button></div>
        <div id="p-a" role="tabpanel">A</div><div id="p-b" role="tabpanel" hidden>B</div>
        <div class="menu" id="menu" role="menu" popover="manual"><button class="menu-item" role="menuitem" type="button">Copy</button></div>
        """;

    /// <summary>A call that takes a target, with <c>@</c> where the target goes, and what a known one answers.</summary>
    public static TheoryData<string, string, string> Calls => new()
    {
        { "combo", "sednaUi.combo.open(@)", "combo.querySelector('input').getAttribute('aria-expanded') === 'true'" },
        { "combo", "sednaUi.combo.close(@)", "combo.querySelector('input').getAttribute('aria-expanded') === 'false'" },
        { "listbox", "sednaUi.listbox.values(@)", "answer[0] === 'one'" },
        { "panel", "sednaUi.popover.show(@, 'opener')", "panel.matches(':popover-open')" },
        { "panel", "sednaUi.popover.toggle(@)", "panel.matches(':popover-open')" },
        { "panel", "sednaUi.popover.hide(@)", "!panel.matches(':popover-open')" },
        { "panel", "sednaUi.popover.triggerOf(@)", "answer === null" },
        { "pane", "sednaUi.output.follow(@)", "pane.scrollTop > 0" },
        { "pane", "sednaUi.output.isFollowing(@)", "answer === true" },
        { "flow", "sednaUi.workflow.follow(@)", "true" },
        { "flow", "sednaUi.workflow.isFollowing(@)", "answer === true" },
        { "group", "sednaUi.groups.toggle(@)", "group.getAttribute('aria-expanded') === 'false'" },
        { "code", "sednaUi.codeBlock.toggle(@, true)", "!code.classList.contains('code-block--clamped')" },
        { "clamp", "sednaUi.clamp.toggle(@)", "answer === true" },
        { "card", "sednaUi.clamp.refresh(@)", "answer === 0" },
        { "handle", "sednaUi.resize.step(@, 1)", "answer === true" },
        { "handle", "sednaUi.resize.reset(@)", "handle.getAttribute('aria-valuenow') === '100'" },
        { "ghost", "sednaUi.ghost.refresh(@)", "true" },
        { "ghost", "sednaUi.ghost.accept(@)", "answer === false" },
        { "ghost", "sednaUi.ghost.dismiss(@)", "true" },
        { "md", "sednaUi.md.apply(@, 'bold')", "answer === true" },
        { "md", "sednaUi.md.insert(@, 'new ')", "md.value.includes('new ')" },
        { "editor", "sednaUi.md.init(@)", "editor.hasAttribute('data-md-ready')" },
        { "md", "sednaUi.md.file(@, 1)", "answer === null" },
        { "card", "sednaUi.fullscreen.isOn(@)", "answer === false" },
        { "tab-b", "sednaUi.tabs.select(@)", "!document.getElementById('p-b').hidden" },
        { "card", "sednaUi.scrollTo(@)", "answer === true" },
        { "menu", "sednaUi.menu.openAt(@, 10, 10)", "menu.matches(':popover-open')" },
        { "card", "sednaUi.grid.range(@)", "answer === null" },
        { "card", "sednaUi.grid.expanded(@)", "answer.length === 0" },
        { "card", "sednaUi.move.reset(@)", "answer === false" },
        { "card", "sednaUi.carousel.current(@)", "answer === -1" },
        { "card", "sednaUi.transfer.add(@)", "answer === 0" },
        { "card", "sednaUi.nav.showArea(@)", "true" },
        { "card", "sednaUi.nav.filter(@, 'a')", "answer === 0" },
    };

    [Theory]
    [MemberData(nameof(Calls))]
    public async Task A_member_takes_an_element_or_its_id_and_ignores_one_that_is_not_there(string id, string call, string holds)
    {
        if (NoBrowser) return;
        foreach (var target in new[] { $"document.getElementById('{id}')", $"'{id}'" })
        {
            var (page, _) = await OpenStyled(Body);
            // The gaps in the page first: nothing, an id it does not have, one no selector could hold.
            await Js.Run(page, $$"""
                () => { for (const none of [null, undefined, 'gone', 'a"b\\']) { {{(call.Contains("clamp.refresh", StringComparison.Ordinal) || call.Contains("md.init", StringComparison.Ordinal) ? "if (none == null) continue;" : "")}} {{call.Replace("@", "none", StringComparison.Ordinal)}}; } }
                """);
            Assert.True(await page.EvaluateAsync<bool>($"() => {{ const answer = {call.Replace("@", target, StringComparison.Ordinal)}; return {holds}; }}"),
                $"{call} with {target}");
        }
    }
}
