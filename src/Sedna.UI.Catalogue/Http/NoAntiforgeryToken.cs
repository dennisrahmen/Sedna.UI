using Microsoft.AspNetCore.Components.Forms;

namespace Sedna.UI.Catalogue.Http;

/// <summary>
/// No page of the site carries an antiforgery token, so no page sets the cookie that belongs to one.
/// </summary>
/// <remarks>
/// Blazor writes a token into the state of every prerendered page, whether the page has a form or not, and
/// the cookie with it. The site takes no posted form. A form posted to a page is still refused, because the
/// antiforgery middleware asks for the token that no page has.
/// </remarks>
internal sealed class NoAntiforgeryToken : AntiforgeryStateProvider
{
    public override AntiforgeryRequestToken? GetAntiforgeryToken() => null;
}
