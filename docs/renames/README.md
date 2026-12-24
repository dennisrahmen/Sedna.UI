# Rename maps

One file for each release that renames or removes a name an app writes: `<version>.json`, committed before
the tag. An app converts by it, so it says for every old name what to write now.

Four tools read these files, and each says the same about a name:

- the class check in an app's build (`SEDNAUI001` to `SEDNAUI003`),
- `rename-classes.py`, which changes an app's files,
- the Stylelint config, which reports an old class or token in an app's stylesheet,
- the MCP server: `get_changes`, `describe_class`, `describe_api`, `check_markup` and the `upgrade` guide.

The package carries the maps under `tooling/renames/`, and `release.yml` attaches a release's own map to it.

## The format

```json
{
  "release": "0.41.0",
  "from": "0.40.1",
  "about": "One or two sentences on what changed and why.",
  "changes": [
    { "kind": "class", "old": "btn-go", "new": ["btn--go", "btn--solid"] },
    { "kind": "class", "old": "tab--active", "attribute": "aria-selected=true" },
    { "kind": "class", "old": "active", "on": ["nav-link"], "attribute": "aria-current=page" },
    { "kind": "class", "old": "tree-leaf", "removed": "Write a .tree-row, as on /tree." },
    { "kind": "token", "old": "--shadow-flyout", "new": ["--shadow-float"] },
    { "kind": "attribute", "old": "data-output-follow", "new": ["data-follow-resume"] },
    { "kind": "attribute", "old": "data-state=ok", "on": ["step"], "new": ["data-state=done"] },
    { "kind": "attribute", "old": "data-copy-live", "changed": "It takes an id, not a selector: write it without the #." },
    { "kind": "id", "old": "nothing-yet", "new": ["sedna-state-nothing-yet"] },
    { "kind": "csharp", "old": "ISednaUi.RevealAsync", "new": ["ISednaUi.ScrollToAsync"] },
    { "kind": "csharp", "old": "ActiveLink.CssClass", "extends": "NavigationManager", "removed": "Write class=\"nav-link\" yourself." },
    { "kind": "script", "old": "sednaUi.reveal", "new": ["sednaUi.scrollTo"] }
  ]
}
```

`kind` is what the name is, and `old` is the name as an app writes it:

| `kind` | `old` |
|---|---|
| `class` | without its dot |
| `token` | with its dashes |
| `attribute` | `name`, or `name=value` when one value alone changed; `name=#*` is every value that begins with a `#`, and `name=*` in `new` the same without it |
| `id` | an id the library writes into the page, without `#`: the symbols of the state illustrations |
| `csharp` | `Type.Member`, or `Type` for a whole type |
| `script` | the path from the global: `sednaUi.graph.release` |

Each line has one answer:

| Key | Says | The script | The build |
|---|---|---|---|
| `new` | The names to write now. A class may become several, which together look the same; anything else becomes one. | changes it, C# members apart | `SEDNAUI001` |
| `attribute` | The attribute that replaces a class, `name` or `name=value`. It may stand beside `new`. | changes it in a class attribute and a selector, where it writes the component with it, and reports it in code | `SEDNAUI001` |
| `removed` | Nothing replaces it by name. One sentence on what to use. | reports it | `SEDNAUI002` |
| `changed` | The name stays and means something else. One sentence on what to write. | reports it | nothing: a build cannot tell a changed use from an old one |

Three keys may stand beside the answer. `note` is one sentence the reader has to know as well. `on` is the classes one of
which the same element has to carry: a word an app also uses for itself, such as `active`, needs it. `extends` is the type an
extension method was called on.

## Rules

- A name is the old name of one line in one map. With `on` it may have a line for each component: `active` on `.nav-link`
  and `active` on `.tab` can lead to different attributes.
- Each map says what its own release did. A name renamed again later gets a line in the later map, and the tools follow
  the chain to its end; the earlier map is not edited.
- No name is old and new in one map: a second run of the script would change it again.
- A name the library removes gets a line, always. A name given up is not used again for something else.

`RenameMapTests` holds the maps to the format, to the library as it is and to the class history.
`RenameFixtureTests` runs the script and the check over `src/Sedna.UI.Tests/Packaging/RenameFixture/`, a small app with every
place a name can stand. `cases.txt` beside it says what an old name means case by case, and holds the script, the check and
`check_markup` to one answer: a new reading of a name is a case there first.

## Where a name is written

The script and the check read `.razor`, `.cshtml`, `.html`, `.htm`, `.css`, `.scss`, `.less`, `.cs`, `.js`, `.mjs` and `.ts`,
and skip `bin`, `obj`, `node_modules`, `.git`, `wwwroot/lib`, minified and generated files. They act on

- a `class` attribute, and an attribute or property whose name ends in `Class`, with the strings inside its expressions;
- a selector in a stylesheet, a `<style>` and a script's `querySelector`;
- a string in C# or JavaScript that is assigned to such a name, handed to a class call (`classList.add`, `AddAttribute(1, "class", …)`)
  or holds several words of which another is a class of the library;
- a token, an attribute, a `sednaUi` path, and a state illustration's `<use href="#…">`.

`on` is judged by everything that is known of the element: all words of its `class` attribute, those inside an expression
with them; the other strings of the statement; the whole compound of a selector, with what is around an `:is()` or a `:not()`
and the rule an `&` stands for. An expression beside such a class that shows nothing (`class="nav-link @Active()"`) is reported:
by the script always, by the build and `check_markup` where its name or the file says that it writes the old class.

A C# member counts after a dot in a file that names its type. An extension method counts on its own type, on what the file
declares with the type it extends, and, where the file declares nothing, on a receiver named after that type (`Nav` for
`NavigationManager`, injected in `_Imports.razor`). On what the file declares with another type it is the app's own method;
on any other receiver only the script lists it, under what it left as it is.

A class completed at run time is always listed by the script. The build and `check_markup` report it when a string of its
expression, or one of the file, completes an old name, or when the library has fewer names that begin so than it had old
ones; a scale such as `--sev-1` to `--sev-5` counts as one. An expression whose strings complete names of today is right,
and so is the id of a state illustration whose page writes the prefix, `href="#sedna-state-@Name"`.

Two tokens can become one. Where a block would then declare it more than once, the script leaves those lines and lists them.

A class or an illustration's id completed at run time (`badge-@tone`, `#@art`), a lone string that may be a class and two values
for one attribute are reported and left alone. An id, an
address, a key, a comparison, a comment and a sentence are never changed. A class put together by SCSS nesting (`&-go`) is not seen.
