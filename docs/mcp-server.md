# The MCP server

`/mcp` on the catalogue application: Streamable HTTP, stateless, **public, unauthenticated and
read-only**. The tools below, and the resources `sednaui://stylesheet`, `sednaui://tokens`,
`sednaui://version` and `sednaui://docs/{name}`. There must never be a tool that writes: a client
honouring the read-only hint calls these without prompting.

| Tool | Returns |
| --- | --- |
| `search` | References only, never markup, across the design guide's goals, pages, examples, classes and tokens, and the icons when asked for. A query that is, or says, what the user should be able to do ranks its goal first. The words nobody writes in the catalogue — other libraries' names, German, and the subjects the library has no part for — are in `Data/search-words.txt`; `SearchQueryTests` holds the ranking to `Mcp/search-queries.txt`. A name an older release had comes back under `renamed`, with the hits for what replaced it. |
| `get_example` | The bytes the site renders for an example, valid in a `.razor` page and an `.html` file alike. |
| `describe_class` | What the shipped stylesheet declares for a class, the page that is about it (`ClassPages`), its layer, its parts, its family and variants, the attribute selectors and pseudo-classes written on it (`states`, from `build/class-states.sh`), and the examples using it. A class a release renamed comes back under `renamed`, with the classes that replace it. |
| `get_page` | Every example on one catalogue page and its design-guide entry, or the list of pages. |
| `get_guide` | The design guide in `docs/design-guide/`: a goal's primary page, its parts, how they combine and what to avoid; a page's entry — use it for, combine with, not for, its goals; the list of principles, or one section; or the list of goals. |
| `get_tokens` | The tokens of `:root` and the names of the other blocks, or with a filter every block that sets a token of that name. The whole export is `sednaui://tokens`. |
| `get_integration_guide` | This repository's own documentation, verbatim, one section per question and one per surface, and `upgrade`, every class each release renamed, from `docs/renames/`. A document longer than an answer comes in parts by its headings. |
| `check_markup` | For markup an agent wrote: every class, icon and token the library does not have, with the nearest; every class, token, attribute, id or member a release renamed or removed, judged against the installed version; a class completed at run time that may be old; every class newer than it; and what no example does — a variant without its base, a part outside its block, a class on the wrong element, a control without a name, an element left open, an id written twice. Those rules are derived from the examples on the first call, never listed, so a new component brings its own; `CheckMarkupTests` holds every example to them. |
| `get_changes` | What an upgrade asks of an app: the releases between the two, those with a breaking change marked; every name renamed or removed, with what to write now, from `docs/renames/`; how many classes, tokens and C# members were added, and which of them the app already uses. `build/class-history.sh` records the releases and what each added and removed. |
| `describe_api` | A C# type or member's signatures, XML documentation, release and the examples using it, read by reflection and from the documentation file the library's build writes; a `sednaUi` member's row of the table under **JavaScript** above. |

Nothing in the index is hand-listed. Examples come from the same embedded resources the pages render,
classes from the stylesheet the app serves, docs from `docs/`, and the guide from `docs/design-guide/`,
which the site's own design guide page and every page's guide panel render too.

## No output schema

A tool's payload is the JSON text of its response, read from `content[0].text`. **No tool declares an
`outputSchema`**, and a test fails on any schema a tool publishes that uses a boolean subschema.

The tools return anonymous objects, which the SDK describes only with the placeholder
`{"type":"object","properties":{"result":true}}`. That is legal JSON Schema, and the Zod validator in the MCP
TypeScript SDK rejects it: a client that validates the list drops every tool, while the server stays connected
and nothing reports an error.

## The version envelope

Every response carries `meta`: the branch, the latest release, and — when the caller passed one — its
`installedVersion` and a `warning` naming everything that version does not have. The commit and the
build time are in `sednaui://version`. Every class, token and example also carries `since`, which is `build/class-history.sh` data and
never a hand-kept list. `since` is the literal `"unreleased"` rather than a missing key, so
"in no release yet" cannot be read as "not reported".

Two copies of that data answer at runtime. The embedded one is generated when the image is built, so
a tag made after the last deploy still reads `null` there for everything the release shipped. The latest release's own copy — `release.yml` computes it at the tag and attaches it to the
GitHub release — is fetched at startup and every five minutes (`ReleasedHistory`) and asked only where the embedded
copy says `null`. It can therefore move an entry from "unreleased" to the release that shipped it and
nothing else; an entry merged after the tag is absent from it and stays unreleased, and a fetch that
fails leaves the embedded copy in charge. `ReleasedHistory:Url` empty turns the fetch off, which the
tests do.

An example's `since` is the newest release among everything its content needs: the CSS classes it is
about, and the public C# members it writes. A live example applies every class it is about; a code-only
snippet also names classes in prose, so those count too when the stylesheet declares them — a JS snippet
whose API is what puts the class on the page would otherwise be dated by the buttons in its markup.

An example with neither — a configuration snippet, a JavaScript one touching no class — falls back to
the release it has looked *exactly* like since, which `class-history.sh` derives by comparing each tag's
copy of the file byte for byte. It is deliberately not "when the file first appeared": an example
rewritten to demonstrate a new API keeps the path it has always had.

It is not `latestRelease` either: that would tell an agent on the previous version that a snippet it can use
is too new for it.

The C# history has two implementations on purpose. `build/api-inventory.sh` parses source, because
reflecting over an old tag's surface would mean building that tag once per CI run for ever; the
catalogue reflects over the assembly it actually references, which is exact but only for HEAD. Neither
alone is trustworthy, so `McpApiHistoryTests` holds the two against each other. There is still no
version history for the *script's* own surface; a JavaScript snippet is dated by its classes and its
file, and that is the gap.

The commit is baked at image build time from `-p:SourceRevisionId`, and falls back to `SOURCE_COMMIT`
or `RAILWAY_GIT_COMMIT_SHA` in the environment. Never a runtime `git` call — `.git` is excluded from the
Docker context. Both build arguments are declared in the Dockerfile, because a builder only passes a
variable it already holds to an `ARG` the Dockerfile names. An empty value counts as absent at every
step: a Railway variable set to `${{RAILWAY_GIT_COMMIT_SHA}}` renders empty where the platform has no
git variable to resolve, and an empty commit reads as a field nobody populated rather than one that
could not be. `"unknown"` is what it says when there is genuinely nothing to report.

## Errors name the limit or the values

**Every rejection is an `McpException`**, whose message the SDK propagates to the caller. Any other
exception type arrives as the bare `An error occurred invoking 'x'.`, which tells a model nothing and
leaves it retrying the same call. So a rejection states the limit it broke, lists the values the
argument accepts or names the nearest ones: an unknown `kind`, an unknown guide section, an unknown doc name, too many ids, and an
`installedVersion` that is not a version are errors rather than empty results.

An `installedVersion` this cannot parse is rejected rather than ignored, because it would otherwise
compare as `0.0.0` and produce a confident warning built from nonsense.

## Rate limiting

On `/mcp` alone: counting Blazor's SignalR upgrades and every static asset too would let one person
browsing the site trip a limit sized for MCP calls.

A **concurrency limiter** is the actual control — one partition for every caller, so there is nothing to
spoof your way around. It is ASP.NET Core's global limiter, which hands a limit only to an endpoint
carrying the MCP policy and none to any other. Not a second policy on the endpoint: an endpoint
carries one, and a second `RequireRateLimiting` replaces the first. One caller holds at most a share of
the places, so calls it keeps open leave room for the others. The per-caller **token bucket** is fairness only: behind a proxy whose address range we do not
control, per-IP limiting is not a security measure. A bucket rather than a fixed window because agent
traffic is bursty, and a fixed window punishes exactly that. Kestrel's request-body limit closes the
"POST a gigabyte at it" hole, and the stateless transport means a flood of `initialize` calls cannot
grow the heap.
