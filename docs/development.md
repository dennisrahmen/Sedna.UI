# Development

Requires the .NET 10 SDK, pinned in `global.json`.

```bash
dotnet build Sedna.UI.slnx
dotnet test  Sedna.UI.slnx
dotnet pack  src/Sedna.UI/Sedna.UI.csproj -c Release -o artifacts
bash build/verify-package.sh artifacts/Sedna.UI.*.nupkg
```

The `build/*.sh` generators need bash 4 or later, which macOS does not ship: install one and put it first on
`PATH`.

## Layout

```
src/
  Sedna.UI/
    css-parts/                        the stylesheet, one short file per component
    js-parts/                         the script, one short file per behaviour
    graph-parts/                      the graph module, one file per concern
    editor-parts/                     the rich-text editor module, one file per concern
    orb-parts/, chart-parts/,         the other surfaces' modules, one file per concern
      signature-parts/, qr-parts/
    wwwroot/css/Sedna.UI.css      GENERATED from css-parts/ — do not edit
    wwwroot/js/Sedna.UI.js        GENERATED from js-parts/ — do not edit
    wwwroot/js/Sedna.UI.graph.js  GENERATED from graph-parts/ — do not edit
    wwwroot/js/Sedna.UI.editor.js GENERATED from editor-parts/ — do not edit
    wwwroot/js/Sedna.UI.chart.js  GENERATED from chart-parts/ — do not edit
    wwwroot/js/Sedna.UI.orb.js, .signature.js, .qr.js
                                      GENERATED from the parts of the same name — do not edit
    wwwroot/lib/cytoscape/            VENDORED by build/vendor-cytoscape.sh — the graph engine
    wwwroot/lib/quill/                VENDORED by build/vendor-quill.sh — the editor's engine
    wwwroot/js/Sedna.UI.boot.js   pre-paint theme, loaded in <head>; standalone
    wwwroot/tokens/…tokens*.json      GENERATED from the token parts — do not edit
    Navigation/ActiveLink.cs          which link is the current page
    Interop/                          ISednaUi, ISednaGraphs, ISednaEditors — typed access to the browser API
    Tooling/                          the class check's targets, and the map reader and scanner the check shares with the catalogue
  Sedna.UI.Tooling/               the class check's MSBuild task; its assembly is packed under tasks/
  Sedna.UI.Catalogue/             the hosted catalogue and the MCP server
  Sedna.UI.Catalogue.Tests/       WebApplicationFactory + Kestrel + Playwright
  Sedna.UI.Tests/                 xUnit + bUnit
assets/brand/                         icon, logo, favicon, social preview
build/verify-package.sh               unpacks the .nupkg and asserts its contents
build/release-inventory.sh            lists the classes, tokens and C# members a release adds and removes
build/css-path.sh                     where the stylesheet lived at a given git ref
build/outdated.sh                     lists the packages, actions and images that have a newer version
docs/
```

No file count is stated here on purpose. `bundle-css.sh --check` and `bundle-js.sh --check` hold the
bundles to whatever the directories contain, so a count in prose could only ever be a second version of
the truth going stale on its own.

## Tests

One concern per file, grouped by what it protects. Add a new guard to the file that already covers its
area rather than to a general one:

```
src/Sedna.UI.Tests/
  TestSupport/       Assets (paths + the CSS parsing), and the browser/script base classes
  Css/               the token, layer, scale, RTL and override contracts — source scans
  Utilities/         ActiveLink, the interop wrappers and the DI registration
  State/             the C# state helpers behind tabs and panels
  Branding/          the brand options, the ramps and themes made from them, and their contrast
  Packaging/         shipped paths, csproj, the generated artefacts, the workflows, brand assets, icons
  Browser/           what a CSS engine computes
  Script/            the sednaUi behaviour, one file per feature
src/Sedna.UI.Catalogue.Tests/
  Guide/             the design guide's entries, goals and stamps
  Mcp/               the MCP server's tools and answers
  Browser/           axe and the page scans, over every page of the running site
  *.cs               pages vs navigation, one source of CSS, class coverage, the examples
```

A test class of the library is in the namespace of its folder. CI cuts the library's tests into slices
by that namespace, and a test checks that each one is in exactly one slice.

The layers catch different things:

| Layer | Catches |
|---|---|
| Source scans (`Css/`, `Packaging/`, the catalogue's own) | A convention broken in the text of a file |
| bUnit and plain C# (`Utilities/`, `State/`, `Branding/`) | The C# surface: address matching, the state helpers and the interop call shapes |
| Browser (`Browser/`) | A rule that parses fine and silently loses to a more specific one |
| Browser (`Script/`) | Behaviour only the platform decides — focus, promises, the tab order |

The guards, and what each is for:

| Guard | Enforces |
|---|---|
| No colour literals outside the token blocks | Apps can rebrand by redefining tokens |
| Every `var(--x)` is declared | An undeclared token resolves to nothing |
| Token blocks declare only custom properties | Token blocks define values, not styles |
| Theme blocks only remap tokens | CSS load order stays irrelevant |
| Appearance media queries only remap tokens | Same, for `prefers-color-scheme` / `prefers-contrast` / `forced-colors` |
| Every rule that sets the label of a solid opts out of forced colours | The mode keeps the label's system colour and flattens the fill, so the words would be painted on Canvas (`ForcedColorsInkTests`) |
| Every colour role is the reader's palette in forced colours | A token that still ends at a ramp step paints the library's colour on every element that opts out (`ForcedColorsTokenTests`) |
| Every focus ring is the one outline, inside where the box is clipped | Forced colours paint no shadow, and an outline at the default offset is cut by the box that clips it (`FocusRingTests`) |
| Every example keeps its words and marks in forced colours, and every control rings whole | Measured from screenshots in a dark and a light palette (`ForcedColorsScanTests`, `FocusRingScanTests`) |
| The system's contrast setting remaps the tokens the attribute does | The two lists are copies of one; a token in one only gives a reader half the mode (`ThemeRemapTests`, `ContrastModeTests`) |
| The documented `brand.css` is the main colours, plain at `:root`, and values that are no colour, and nothing else | A role in it would be unlayered and replace the reader's palette or the high-contrast roles (`HostPageTests`) |
| Layout media queries only change geometry | A colour set inside a breakpoint is invisible to a rebrand and to a theme remap. Token-valued properties are allowed |
| The responsive rail mirrors the collapsed rail | CSS cannot alias a selector, so the two are duplicated; this catches the drift |
| Every class a component emits exists in the stylesheet | A misspelt class name renders unstyled with no error |
| The catalogue does not ship in the package | `verify-package.sh` fails on any `staticwebassets/catalogue/` entry |
| Every MCP tool response carries the version envelope | An agent has to be able to see what its installed version lacks |
| Every block the MCP host-page guide answers with is in `getting-started.md` | The server serves the documentation, never a retyped copy |
| Every class an example writes is declared by a shipped stylesheet | A class no stylesheet declares does nothing, silently, in every app that copies it (`ExampleClassTests`) |
| The package takes no third-party dependency | `Microsoft.AspNetCore.Components.Web` is the one allowed reference; a stray `ProjectReference` would become a NuGet dependency in every app (`PackageConfigTests`) |
| Spacing, type and motion ride their scales | A literal is invisible to the token layer, so one hard-coded `14px` means "make this app denser" cannot reach that rule |
| No physical direction properties without a justification | The layout mirrors from `dir="rtl"` on its own; exceptions carry an `/* rtl-ok: why */` marker |
| Every rule is inside a cascade layer | An unlayered library rule outranks the whole library *and* is unreachable from an app |
| The layer order is declared up front | An undeclared layer sorts after every declared one |
| The token export matches the stylesheet | The JSON is generated and committed, so it can drift |
| Every class is shown somewhere in the catalogue | A class nobody can find is a class nobody uses |
| The documented host page loads the assets in the right order | Every app copies that block; boot.js out of `<head>` flashes the wrong theme, and `brand.css` before the library never wins |
| The `sednaUi` surface is pinned, and each member behaves | Removing or renaming a member is a Major change |
| No `!important` | An app can always win an override |
| Nothing is loaded or inlined | No runtime fetch, and no `data:` URI smuggling a colour past the colour guard |
| Every `z-index` is on the documented scale | Overlay ordering stays reviewable |
| `font-family` rides a token | Apps can change typeface |
| Nothing real is named | No real ticket, host, address or company, in code or in a comment — matched by shape, never by a deny-list |
| Every catalogue page links the shipped stylesheet | Examples match the shipped CSS |
| Every catalogue page is reachable from the nav | No orphaned pages |
| `catalogue.css` only styles `.cat-*` / `.ex-*` | Examples render as an app would get them |
| Shipped asset paths are pinned | Apps hard-code these paths |
| No changelog file | Release notes live on the Releases page |
| Brand assets exist; hero URL is absolute | The nuget.org listing renders |
| No pre-rebrand brand markers in the shipped files, the library's `.cs` sources or the scripts in `build/` | `src/Sedna.UI.Tests/Packaging/BrandNamingTests.cs` |
| No pre-rebrand brand markers in the catalogue's content files, `Mcp/`, `Program.cs` or `catalogue.js` | `src/Sedna.UI.Catalogue.Tests/BrandNamingTests.cs` |
| Every action in a workflow is pinned to a commit, and no checkout keeps its token | A tag can be moved to other code; `build/outdated.sh` lists the ones with a newer version (`WorkflowPinTests`) |
| A script in `build/` refuses an option it does not know | A mistyped `--check` would write the files it was asked to compare (`BuildScriptTests`) |

New guards should be made to fail once before being relied on.

A guard that allows exceptions keeps them in a list beside it, each with its reason, and applies the list
through `TestSupport/Exemptions.cs`. That fails on an entry that exempts nothing, so a list cannot hide the
next defect of the same name.

## Browser tests

A source scan cannot see the one failure mode this library really suffers: a rule that parses fine, is
reported by nothing, and silently does nothing because a more specific rule already set the property.
Reading `getComputedStyle` in a real browser is what catches them.

```bash
pwsh src/Sedna.UI.Tests/bin/Debug/net10.0/playwright.ps1 install chromium webkit
```

The browser binaries are not restored with the package, and a test that passes without asserting anything
is worse than one that fails — so **a missing browser fails every browser test**, with the command above in
the message. `SEDNA_UI_BROWSER_TESTS=0` is the deliberate opt-out, for a machine that genuinely cannot host
a browser; the browser tests are then reported as skipped:

```bash
SEDNA_UI_BROWSER_TESTS=0 dotnet test Sedna.UI.slnx   # source scans only
```

A test that opens a page is marked `[BrowserFact]` or `[BrowserTheory]` (`TestSupport/BrowserFact.cs`) in
place of `[Fact]` and `[Theory]`. Where an engine cannot do what the test is about, the mark names it:
`[BrowserFact(Needs = Capability.RawTouch)]` is skipped in WebKit, with that as the reason. No test returns
early (`BrowserMarkTests`); a theory of which only some rows apply is given only those rows. The mark also
carries the trait `Needs=Browser`, so `--filter "Needs!=Browser"` is every test that opens no page.

In CI each slice's results are read after the run, and `build/test-results.py check` fails the slice when a
test was skipped for any reason but what its engine cannot do, or when nothing ran.

The opt-out is for a local run and for `build` in `ci.yml`. The full suite runs on Linux, in both
engines, from `.github/workflows/tests.yml` on every pull request that changes more than prose, so a
Linux-only failure is found before the merge. To run one slice as the workflow does:

```bash
SEDNA_UI_BROWSER=webkit SEDNA_UI_SHARD=2/4 dotnet test src/Sedna.UI.Catalogue.Tests --filter "Kind=Scan"
```

Coverage is collected by the Chromium slices of a pull request and of `main`, and checked by the `coverage` job; how to run it locally, and the checks it applies, are in [coverage.md](coverage.md).

`Kind!=Scan` is the rest of the catalogue's tests; `Scope=Site` marks the website's own tests, which
the release leaves out and `main.yml` runs.

The page scans are dealt out to the shards by how long each page takes in that engine, from
`src/Sedna.UI.Catalogue.Tests/TestSupport/scan-seconds.json`. The times only balance the shards: a page
without one counts as a page of middling length and is scanned all the same. When the shards drift apart,
write them again from the log of a run:

```bash
gh run view <run> --log > run.log
python3 build/test-results.py seconds --write run.log
```

They assert computed values. Where only the painted pixels show the fault — forced colours, focus rings,
alignment — a test measures a screenshot; none compares against a stored picture. See the decision note in
[`architecture.md`](architecture.md#decisions-with-a-measurement-behind-them).

### Waiting

A test never waits on the test runner's clock: no `WaitForTimeoutAsync`, `Task.Delay` or `Thread.Sleep`,
and `WaitTests` fails on one. Under load the page receives commands late and paints fewer frames, so a
wait in milliseconds is too short on a slow runner and proves nothing on a fast one. Wait on what the
test is about:

| Waiting for | Use |
|---|---|
| a result | `WaitForFunctionAsync`, an `Expect`, a load state |
| the library's own timer — a hold, a delay, a timeout, a debounce, a drawing settling | the page clock: `clockPausedAt` and `page.Clock.ResumeAsync()`, or `context.Clock.InstallAsync()`, then `page.Clock.RunForAsync(ms)` |
| nothing to happen after a change | `Js.Frames(page)` — not on a page whose clock is paused |
| an animation's middle or end | pause and seek it, or `Js.Settle(page)` |
| a scroll to land | `Js.ScrollAtRest(page, selector, from)` |

The same holds inside a page script: `setTimeout(r, 300)` races the page's work against the wall clock
just as `Task.Delay` does. A timer with a delay stays only where it is the scenario — an app that acts a
moment later — and its line says so with `page-timer:` and why. A zero delay is a task yield and is fine.

No wait is given a limit below the suite's patience. An expectation keeps trying for fifteen seconds
(`TestSupport/Expectations.cs`) and Playwright's own waits for thirty, so a result still has to come true
but is not cut off on a slow runner. What a test proves did not happen, it proves with the page clock or
its frames, never with a timeout. `WaitTests` fails on all three, on a page script that counts `performance.now()`
to a deadline, and on a `page-timer:` outside the list it keeps with the reason for each.

### Reading a colour

An engine serialises a computed colour as `rgb()`, `color(srgb …)`, `color(srgb-linear …)`, `oklab()` or `oklch()`,
and Linux's browsers choose differently from the Mac's. A test reads one through `sednaColour` in the page
(`TestSupport/ColourReader.cs`: `rgba`, `rgb`, `luminance`, `ratio`, `find`, `strip`) or `ColourReader` in C# (`Alpha`,
`Rgb`, `Colours`). "Nothing is painted" is an alpha of 0 through the reader, never the text `rgba(0, 0, 0, 0)`.
`ColourReaderGuardTests` fails on a line of a test that takes a colour's text apart (a pattern for `rgb(`, `color(`,
`oklab(` or `oklch(`, a match for digits, a split on commas to the alpha, `startsWith('rgb`, `fillStyle`) or that
compares anything with a colour written as text (`rgb(…)`, `rgba(…)`, `color(…)`, `transparent`) without the line naming
the reader. A value that is not a computed colour says so on its line with `colour-literal:` and why. Two computed values
compared with each other are not read, and are not checked.

`Script/` uses the same browser for the `sednaUi` behaviour, over a fake HTTPS origin served by request
interception rather than `file://`: `localStorage` needs a real origin, which `boot.js` depends on
entirely, and the scripts have to be genuine `<script src>` tags because `boot.js` reads its options off
`document.currentScript`.

## The generated files

These are generated and committed, so each can drift from its source. Each has a `--check` mode, and
CI runs every one before the build:

```bash
build/bundle-css.sh          # wwwroot/css/Sedna.UI.css   from css-parts/
build/bundle-js.sh           # wwwroot/js/Sedna.UI.js     from js-parts/, and each surface module from its parts
build/export-tokens.sh       # wwwroot/tokens/…tokens.json    from the token parts, and the …tokens.dtcg*.json files from it
build/class-states.sh        # the catalogue's Data/class-states.json   from the shipped stylesheet
build/app-tooling.sh         # tooling/stylelint/…stylelintrc.json from the shipped stylesheet, skills/sedna-ui/SKILL.md from docs/CLAUDE.consuming-app.md
```

`bundle-css.sh` runs `class-states.sh` and `app-tooling.sh` after it writes the stylesheet. After editing
`docs/CLAUDE.consuming-app.md`, run `app-tooling.sh` yourself: the agent skill is that file after its first rule.

`GuideStampTests` runs `build/guide-stamp.sh --check`, which is not a generator but a review gate: each
design-guide entry is stamped against its page's sources, and a change to a page, an example or a part
behind it fails until the entry has been read again and restamped with `build/guide-stamp.sh <route>`.
`docs/design-guide/README.md` has the workflow.

One is generated and never committed, because the release tags date it. Run it after cloning and after
fetching a new tag; CI, the release and the catalogue image run it themselves:

```bash
build/class-history.sh       # which release first shipped each class, token, C# member and example
```

Counts are calculated, never typed. `build/css-inventory.sh` is the single implementation of "what does
this stylesheet declare", and `build/release-inventory.sh` uses it to derive the class and token lists a
release adds:

```bash
build/release-inventory.sh v0.2.0 --notes
```

Both extractions in `css-inventory.sh` are subtle — read its header before writing a third one.

`build/api-inventory.sh` is the same thing for the public C# surface — one `Type` or `Type.Member` per
line — and `class-history.sh` runs it over every tag. It parses source rather than reflecting, because
reflecting over an old tag means building that tag; `McpApiHistoryTests` pins the parse against
reflection over the built assembly at HEAD, so a parser that drifts from the compiler's view is reported
instead of quietly attributing a member to the wrong release.

`build/css-path.sh` is the single implementation of "where did the stylesheet live at this git ref".
`build/class-history.sh` and `build/release-inventory.sh` both call it rather than hard-coding the path
themselves, so a future rename of the shipped path only has to change one place.

`axe-core` runs over the same pages for the WCAG rules that only exist in the accessibility tree. The
catalogue's examples are the library's own markup, so a violation there is one every app inherits by
copying — which makes it the cheapest place in the project to catch one, and the reason it catches
library defects rather than only catalogue ones.

`ContrastScanTests` asks axe for the contrast of every text on every page, dark and light, each with the
colour-blind palette and with high contrast, in a viewport as tall as the page, because axe passes over what
is scrolled out of view. A failure names the selector, both colours, the ratio and the themes it fails in. The
scan also fails when axe could judge too little of a page, or stopped on an error of its own.

**One trap.** Nearly everything interactive here has a `transition`, and
`getComputedStyle` read immediately after a class or checkedness change returns the value at t=0 — the
one being transitioned *away* from. That reads exactly like a broken selector.
`Interactive_states_repaint_when_the_state_changes` switches transitions off before measuring and keeps
a `.sidebar.collapsed` sentinel: if a plain class toggle appears not to work, the measurement is wrong,
not the CSS.

## Package verification

`build/verify-package.sh` unpacks the `.nupkg` and asserts:

- the DLL, stylesheet, both scripts, the package icon, README and LICENSE are present
- the packed stylesheet still contains the token layer
- a scoped-CSS bundle is present if any `.razor.css` exists
- the app tooling is packed: the class check as `build/` and `buildTransitive/Sedna.UI.targets` with its task
  under `tasks/`, and under
  `tooling/` every rename map, the class history, `rename-classes.py`, the Stylelint config and the agent skill

Static web assets can be dropped from a package without failing the build, and the result is a runtime
404. CI runs this on every pull request, and the release on the package it publishes.

## Editing the CSS and the JS

Both shipped assets are authored as a directory of small files and generated into the single file
that ships:

```bash
build/bundle-css.sh            # regenerate wwwroot/css/Sedna.UI.css from css-parts/
build/bundle-js.sh             # regenerate wwwroot/js/Sedna.UI.js  from js-parts/, and every surface module from its parts
build/export-tokens.sh         # regenerate wwwroot/tokens/Sedna.UI.tokens.json and the Design Tokens files
build/bundle-css.sh --check    # fail if it is out of date
build/bundle-js.sh  --check
build/export-tokens.sh --check
```

The token export is the design contract for consumers that are not CSS — a Figma import, a report
generator picking chart colours, a contrast audit. It is an ordered array of blocks with their media
conditions rather than a map of themes, because `:root` is the selector of more than one block (base and
forced colours) and a map would silently lose one. `build/export-tokens-dtcg.py` writes the
same blocks in the Design Tokens format, one file per block; `docs/architecture.md` says how to load them.

`Sedna.UI.boot.js` is deliberately outside this: it is a standalone file loaded in
`<head>` to apply the stored theme before first paint, and bundling it would defeat its purpose.

Edit the part, then run the script. `The_shipped_stylesheet_matches_its_parts` fails the build if the
two disagree, so a forgotten regeneration cannot ship.

**Parts are discovered, not listed.** The generator reads every `*.css` in the directory, so adding a
file is the whole job — there is no manifest to keep in step, which is the one thing a hand-kept index
is guaranteed to get wrong eventually. Cascade order is the byte-ordinal filename order, which is why
each part carries a numeric prefix and why the build fails on a part without one: `0x` tokens, themes
and base elements, `1x` the tier-1 frame, `3x`–`4x` tier-2 classes, `9x` density last.

The generated file opens with a contents block listing the parts in order and introduces each one with
a `── <file> ──` marker, so the single shipped stylesheet still reads as one section per component.

The JS works the same way, with one extra rule the generator enforces: every part must end with a
terminated IIFE (`})(window.sednaUi);`), because without the semicolon automatic semicolon insertion
can splice a part into the next one. Each part extends the one global and is therefore a valid script
on its own; `00-core.js` must come first, since it creates the global and the internals the others read.

The graph module is one ES module cut into files instead: its parts share the module's scope, so only
the `00-` part may `import` and only the `99-` part may `export`, and the generator refuses any other.
`Sedna.UI.js` imports it, relative to itself, the first time a page shows a graph.

Conventions live next to the files themselves, one `CLAUDE.md` per directory:
[`css-parts/`](../src/Sedna.UI/css-parts/CLAUDE.md),
[`js-parts/`](../src/Sedna.UI/js-parts/CLAUDE.md),
[`graph-parts/`](../src/Sedna.UI/graph-parts/CLAUDE.md),
[`editor-parts/`](../src/Sedna.UI/editor-parts/CLAUDE.md),
[`chart-parts/`](../src/Sedna.UI/chart-parts/CLAUDE.md),
[`orb-parts/`](../src/Sedna.UI/orb-parts/CLAUDE.md),
[`signature-parts/`](../src/Sedna.UI/signature-parts/CLAUDE.md),
[`qr-parts/`](../src/Sedna.UI/qr-parts/CLAUDE.md),
and [`Sedna.UI.Catalogue/`](../src/Sedna.UI.Catalogue/CLAUDE.md).

Two things deliberately not done:

- **The parts are not static web assets.** They live outside `wwwroot`, so they are not in the
  package and there is exactly one supported stylesheet path. To reuse one part on its own, take the
  tokens part plus that part from the repo.
- **The parts are not loaded individually at runtime.** A JS loader would leave content unstyled
  until scripts run and make the CSS depend on JS; `@import` serialises the requests, because the
  browser cannot discover an import until the parent sheet has parsed. The .NET SDK cannot bundle
  this for us either — its only CSS bundling is scoped `.razor.css`, which rewrites selectors to add
  a `b-{hash}` attribute and would scope tier-2 classes to markup the library renders rather than
  markup the app writes.

## Updating the icon font

```bash
build/vendor-remixicon.sh          # the pinned version
build/vendor-remixicon.sh 4.9.2    # a specific version
build/vendor-remixicon.sh --check  # compare a fresh vendor with what is committed; writes nothing
```

Writes `wwwroot/lib/remixicon/`. The output is committed. Afterwards, update the version in
`THIRD-PARTY-NOTICES.md` and in `docs/getting-started.md` and `docs/architecture.md` — a test fails if
the notice and the vendored CSS header disagree.

## Updating a vendored engine

```bash
build/vendor-cytoscape.sh           # the pinned versions
build/vendor-cytoscape.sh --check   # fail if the committed files differ from a fresh vendor
build/vendor-quill.sh               # the same, for the editor's engine
build/vendor-quill.sh --check
```

Writes `wwwroot/lib/cytoscape/` — cytoscape.js and each plugin, their licences and `VENDORED.txt`. A
version is changed in the script's pin list together with the tarball's sha512, which the script checks
before it writes anything. Afterwards, update `THIRD-PARTY-NOTICES.md` — `GraphEngineTests` fails if it
and `VENDORED.txt` disagree — and run the graph's browser tests.

## Adding a catalogue page

1. Create `Components/Pages/<Name>.razor` in `src/Sedna.UI.Catalogue/`, with a `@page` route.
2. Put each example's markup in its own file under `Examples/<Name>/`, and render it with
   `<CatExample TExample="Examples.<Name>.<Example>" Title="…">`.
3. Add the page to `CataloguePages`.
4. Add the page's entry to `docs/design-guide/components/<group>.json`, and a goal it answers to
   `goals/<group>.json` ([schema](design-guide/README.md)).
5. Run `build/guide-stamp.sh /<route>`.

Write each example once, as a file under `Examples/`. The page renders it and prints it from the
same embedded bytes, so the demo and the snippet cannot drift.

For code that is not live HTML on that page — a CSS snippet, the host page's `<script>` tags — write a `.css`,
`.html` or `.txt` file and use `<CatSnippet Name="…">`.

## The hosted catalogue

```bash
git fetch --tags            # once: the class history is read from the release tags
build/class-history.sh      # after cloning, and after a new tag
dotnet run --project src/Sedna.UI.Catalogue
```

The build stops with a message when `src/Sedna.UI/Contract/class-history.json` is missing. The file is never committed.

Then <http://localhost:5199/>. It project-references the library, so `build/bundle-css.sh` plus a
rebuild of the library is the whole edit loop — no pack, no restore.

Deployed to Railway from every push to `main`, built from `src/Sedna.UI.Catalogue/Dockerfile`
with the **repository root** as the build context. The deploy settings live on the Railway service;
`docs/releasing.md` lists them. CI builds the image on every run but never pushes it.

## The MCP server

`/mcp` on the same app, Streamable HTTP. Point a client at `http://localhost:5199/mcp` — add it to this
repository's own `.mcp.json` — and the loop an agent runs is `search` → `get_example` →
`describe_class` → `check_markup`.

Every tool is read-only. **There must never be one that writes**, because the endpoint is public
and unauthenticated and a client honouring the read-only hint calls these without prompting.

Abuse controls, all on `/mcp` alone:

| Control | Value |
|---|---|
| Concurrency limiter (the actual control — not partitioned, so not spoofable) | 64 permits, 32 queued |
| Calls one caller has running (fairness only) | 16 permits, 32 queued |
| Per-caller token bucket (fairness only) | 240 tokens, 120/minute, no queue |
| `search` results | 25 an answer; `offset` goes on from there |
| `get_example` ids / `describe_class` names / `describe_api` names | 5 / 10 / 10 per call |
| `check_markup` markup / `get_changes` usedNames | 64 KB |
| `get_example` markup | 64 K characters an answer; one that no longer fits is cut at 8 K, on a tag boundary |
| Request body | 256 KB |

Behind a proxy whose address range we do not control, per-IP limiting is a fairness measure and not a
security control. The concurrency limiter is the security control, because it cannot be partitioned
around.

## Conventions

[`CLAUDE.md`](../CLAUDE.md) in the repo root is the full convention document.
