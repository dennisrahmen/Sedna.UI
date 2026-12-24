using Microsoft.Playwright;

namespace Sedna.UI.Tests.TestSupport;

/// <summary>What the rich-text editor's tests share: a page with an editor whose id is <c>note</c>, and what that editor holds.</summary>
public abstract class EditorTestBase : ScriptTestBase
{
    /// <summary>Opens a page and waits until its editor is ready.</summary>
    protected async Task<IPage> OpenEditor(string body)
    {
        var page = await Open(body, head: StylesheetTag);
        await page.WaitForFunctionAsync("() => document.getElementById('note')?.dataset.editorState === 'ready'");
        return page;
    }

    /// <summary>The document as the editor's handle gives it.</summary>
    protected static Task<string> Html(IPage page) =>
        page.EvaluateAsync<string>("() => sednaUi.editor.get('note').then(e => e.html())");

    /// <summary>
    /// The field's value, read two frames on: the editor writes the field back when Quill reports a change, and
    /// Quill hears typing through a mutation observer that runs after the key has landed.
    /// </summary>
    protected static async Task<string> Value(IPage page)
    {
        await Js.Frames(page);
        return await page.EvaluateAsync<string>("() => document.getElementById('note-value').value");
    }
}
