# Releasing

> **Maintainer documentation.** If you consume this package, you do not need any of this —
> see [CONTRIBUTING.md](../CONTRIBUTING.md) for how to request a change.

The git tag is the version. Tag `v1.2.3` publishes `1.2.3`. No file in the repo records the version.

Release notes come from the annotated tag message. There is no `CHANGELOG.md` — the
[Releases page](https://github.com/dennisrahmen/Sedna.UI/releases) is the changelog.

## Cutting a release

1. Run `build/outdated.sh`, which lists the NuGet packages, GitHub Actions and Docker images that have a
   newer version. An update worth taking is merged before the release; what is held back is listed with
   its reason. Then decide the version using the rules below.
2. Write the notes to a file outside the repo. List every CSS class the release adds, and every one it
   removes: a consuming app that already styles an added name sees its appearance change on upgrade with
   no error, so the list is what lets it grep first — and a removal is the breaking part of the release,
   which `build/release-inventory.sh` prints first for that reason, classes, tokens and public C# members.
   Put what breaks or changes on its own under a `## Breaking` heading: `get_changes` marks the release by it.
   A release that renames or removes a name an app writes also commits `docs/renames/<version>.json` before
   the tag, in the format of [`docs/renames/README.md`](renames/README.md): one line for every class, token,
   attribute, id, C# member and script member, with what to write now or what to use instead. `release.yml`
   attaches it to the release, and `RenameMapTests` holds it to the library and fails for a name that went
   without a line. The package carries every map under `tooling/renames/`, where the class check in each app's
   build and `rename-classes.py` read it.
3. Tag `main` and push. There is no release PR and nothing to prepare in the tree:

   ```bash
   git tag -a v0.2.0 -F /tmp/notes.md --cleanup=verbatim
   git push origin v0.2.0
   ```

   `--cleanup=verbatim` is required. Without it git deletes every line starting with `#`, so every
   Markdown heading disappears from the tag message and from the release body built from it.

4. Nothing follows the tag in the repo. `class-history.json` is never committed: CI, `release.yml`
   and the catalogue image each run `build/class-history.sh` where they build, `release.yml` attaches
   the copy computed at the tag to the GitHub release, and the running site fetches the latest
   release's copy every five minutes to date whatever its own copy still calls unreleased. A fetch that fails
   leaves the site's own copy in charge, which under-reports and never over-reports. Locally, run the
   script after cloning and after fetching a new tag; it needs bash 4 or later.

5. Once the catalogue reports the new release (its server card at `/mcp/server-card` carries the
   version), list it in the official MCP Registry:

   ```bash
   mcp-publisher login github
   build/mcp-registry.sh
   ```

   The script turns the deployed card into the registry's `server.json` and publishes it under
   `io.github.dennisrahmen/sedna-ui`; `--dry-run` prints the record instead. The registry refuses a
   version it already holds. `mcp-publisher` is `brew install mcp-publisher`.

Every change reaches `main` through a pull request, and every commit on `main` and every release runs
the same suite from one workflow, `.github/workflows/tests.yml`: every test project in every engine
(Chromium and WebKit) on Linux, in Microsoft's Playwright image. The catalogue's page scans (tests
marked `Kind=Scan`) are split into shards, and the count per engine is `shards` in the script of the
workflow's `plan` job. A slice also fails when one of its tests was skipped for any reason but what its
engine cannot do. A slice that fails never stops another; each failed test is listed with its
message on the run's summary page, and the TRX results are attached to the run.

A slice that stops answering is not left to the job's timeout. `build/run-watched.sh` runs the tests and,
when the log has been silent for seven minutes or the run is six minutes from the job's limit, writes the
process list with each process's state, the last output and a dump of the test host with its stacks to
`TestResults/stall`, stops the run and fails the slice; the results are attached. The log names a line
per finished test. A fixture's wait on the driver, the browser or the server goes through `Bounded.Within`,
which fails with the wait's name.

| Trigger | Runs |
|---|---|
| Pull request | `ci.yml`: `build` (generated files, build, tests that need no browser, package, catalogue image), `tests` (the full suite, website tests included) and `coverage` (the coverage gate over what the Chromium slices collected). `ready` succeeds only when all three did. |
| Pull request that changes prose alone | `build` and `ready`. `tests` is skipped. Prose is a Markdown file outside `docs/design-guide/`, `LICENSE` and `.github/ISSUE_TEMPLATE/**`. |
| Push to `main` | `main.yml`: the full suite, website tests included, and the whole-code coverage floor, per commit. A commit whose coverage job fails is not verified for a release. |
| Tag `v*` | `release.yml`: preflight, then the suite unless `main.yml` already passed it on this commit, then publish. |

The coverage checks are described in [coverage.md](coverage.md); a release's own run of the suite collects none.

A tag publishes only a commit that is on `main`. The preflight looks at the newest `main.yml` run on
branch `main` for exactly the tagged commit:

| That run | The release |
|---|---|
| succeeded | skips the suite and publishes |
| queued or in progress | waits for it, then follows its conclusion |
| absent, failed or cancelled | runs the suite itself, without the website tests (`Scope=Site`), and publishes only when every slice is green |

A tag may be pushed as soon as the merge lands: the release waits for `main`'s run instead of repeating
it. A run on another branch, or of another workflow, never verifies a release.

**If the tag's run is red**, nothing has been published and the version is still free. Delete
the tag, merge the fix, and tag the same version again:

```bash
git push --delete origin v0.2.0
git tag -d v0.2.0
```

The release body is the tag message plus an install snippet and a compare link to the
previous tag.

The first line of the tag message becomes the release title suffix; the rest becomes the body. A
lightweight tag (`git tag v0.2.0`) has no message, and the release falls back to the commit list.

A published nuget.org version cannot be replaced, reused or withdrawn.

## Before 1.0.0

**While the major version is 0, breaking changes go out in a MINOR bump.** That is what SemVer says
`0.x` means, and it is the whole point of not having reached 1.0.0 yet: the design is still being got
right, and a rename that makes the library better is worth more than a stable name that is wrong.

So during `0.x`:

- Classify the change with the rules below anyway — the classification is what the release notes have
  to state.
- A change classified **Major** ships as the next **minor** (`0.2.0` → `0.3.0`), with the breaks
  listed at the top of the notes.
- Do **not** avoid a breaking change to keep a version number small, and do not leave a compatibility
  shim behind to soften one. A fallback kept for an old caller is a second code path nobody tests, and
  it outlives the migration it was for. Change it properly and say so.
- Do **not** ship the same idea twice under two names because renaming the first would break someone.
  `.user-menu-*` was removed rather than left beside `.menu-*` for exactly this reason.

From 1.0.0 the levels below mean what they say, and a Major becomes a real major bump.

## Version rules

Judged by what a consuming app sees. Take the highest applicable level.

**Major** — an app breaks or changes appearance without editing anything:

- renaming or removing a token, class or modifier
- changing a frame component's markup, parameters or emitted classes
- renaming a shipped asset path or the JS global
- changing an existing rule's values enough to move layout or colour
- a change that makes an existing app override stop working
- **the inverse: a change that makes an app override start winning where it used to lose.** Easy to
  miss, because nothing in this repo breaks and the app's own CSS is what changes appearance. Two ways
  it happens: lowering a library rule's specificity, and moving a rule into a cascade layer — an
  unlayered app rule beats every layered one. Compact density is the worked example in
  [`architecture.md`](architecture.md#four-things-it-means-for-your-own-stylesheet).
- moving a part into a different cascade layer, or reordering the layers

**Minor** — additive and backwards compatible:

- a new token, class, variant, component or catalogue page
- a new optional parameter or JS function

**Patch** — no contract change:

- correcting a wrong value
- docs, tests, CI

When a change is arguable, use the higher level.

## Trusted publishing

The release job exchanges its GitHub OIDC token for a single-use NuGet API key valid for one hour. No
long-lived API key is stored in the repository.

### Setup

1. nuget.org → your username → **Trusted Publishing** → add a policy:

   | Field | Value |
   |---|---|
   | Repository Owner | `dennisrahmen` |
   | Repository | `Sedna.UI` |
   | Workflow File | `release.yml` |
   | Environment | *(empty)* |

2. Add a `NUGET_USER` repository secret containing your nuget.org profile name, not an email address.

### Constraints

- The policy matches on the workflow **file name**. Renaming `release.yml` breaks publishing until the
  policy is updated to match.
- The API key is requested immediately before the push. It expires an hour after issue.
- A policy on a private repository is temporarily active for 7 days and goes inactive if no publish
  happens in that window. Public repositories are unaffected.
- If **Trusted Publishing** is not in your nuget.org account menu, it is not yet enabled for your account.

## The hosted catalogue

The catalogue is an application, not a static site: `src/Sedna.UI.Catalogue`, containerised from
`src/Sedna.UI.Catalogue/Dockerfile` and deployed to Railway at
<https://www.sedna-ui.com/>. The build and deploy settings live on the Railway service `catalogue`,
not in the repository. They are:

| Setting | Value |
|---|---|
| Builder | Dockerfile, `src/Sedna.UI.Catalogue/Dockerfile`, repository root as the build context |
| Watch paths | `src/Sedna.UI/**`, `src/Sedna.UI.Catalogue/**`, `docs/**`, `global.json` |
| Healthcheck | `/health`, 120 s timeout |
| Restart policy | on failure, 5 retries |
| Replicas | 1 |
| Overlap | 20 s |
| Variables | `Operator__Name`, `Operator__Street`, `Operator__City`, `Operator__Email`, optionally `Operator__Country` and `Operator__TaxNote`: who runs the site, for `/impressum`, `/privacy` and `/terms`. Without them the three pages do not exist. |
| Variables | `OpenAI__AppsChallenge`, optional: the token the OpenAI plugin directory shows to verify the domain, served at `/.well-known/openai-apps-challenge`. Without it the address answers 404. |

A change to a path the build reads outside those four watch paths does not deploy until the next change
inside them; add it to the watch paths on the service.

**The site deploys from every push to `main`; the package ships from a `v*` tag.** That split is
deliberate. The hosted catalogue's whole contract is that it shows `main` — a class that exists on
`main` being visible is the most useful answer the MCP server can give, because it tells an agent that
the thing it wants exists and needs an upgrade. Holding the deploy back would not make it safer, only
silently wrong in the other direction. What makes it safe is the `since` field on every item.

Railway builds the image itself from the GitHub source, gated by its **Wait for CI** switch, so no
Railway credential exists in this repository and there is no deploy workflow to maintain. CI builds the
image too, but never pushes it — a broken Dockerfile should fail the pull request that broke it.

The `main` ruleset requires the `ready` check on a branch that is up to date with `main`, so a merge lands
exactly the tree that was tested. On `main` itself `main.yml` runs the full suite again, beside CodeQL.

Each page's `lastmod` in the sitemap and `dateModified` in its structured data come from
`build/page-dates.sh`, which the image runs against the deployed commit's history, fetched from GitHub
without file contents. Locally the script writes the same file from `HEAD`; without it no page carries
a date.

The custom domain needs **both** a CNAME and the TXT record Railway shows. A missing TXT record makes
the domain 404 even once the CNAME resolves, which reads as a broken deploy.
