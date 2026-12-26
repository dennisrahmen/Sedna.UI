#!/usr/bin/env bash
#
# Verifies that a built .nupkg contains the CSS, the JS, the icons, the tokens and
# the engines of the surfaces that ship one and the app tooling — and that it contains no catalogue.
#
# This exists because static web assets have historically been dropped from
# packages under some build configurations, and the failure is silent: the
# package restores, the app builds, and every stylesheet link 404s at runtime.
# So we do not assume — we unpack and assert.
#
# Usage:  build/verify-package.sh artifacts/Sedna.UI.*.nupkg
#
set -euo pipefail

# shellcheck source=build/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
accept 999 "" "$@"

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PACKAGE="${1:-}"
[[ -n "$PACKAGE" ]] || refuse "$0" "no package given"

# Only $1 is read, so a glob matching several packages would silently verify one
# of them — most likely a stale build left in artifacts/ — and report success for
# a package nobody is shipping. Refuse instead.
if [[ $# -gt 1 ]]; then
    echo "::error::Expected exactly one package, got $#: $*"
    echo "Clear artifacts/ so the glob matches only the build under test."
    exit 1
fi

if [[ ! -f "$PACKAGE" ]]; then
    echo "::error::Package not found: $PACKAGE"
    exit 1
fi

echo "Verifying $(basename "$PACKAGE")"
echo

CONTENTS="$(unzip -Z1 "$PACKAGE")"

# Static web assets are packed under staticwebassets/ and served to a consuming
# app from _content/Sedna.UI/ at runtime.
REQUIRED=(
    "lib/net10.0/Sedna.UI.dll"
    # GenerateDocumentationFile is on. Without this the C# surface ships
    # with no IntelliSense, which nothing else would notice.
    "lib/net10.0/Sedna.UI.xml"
    "staticwebassets/css/Sedna.UI.css"
    "staticwebassets/js/Sedna.UI.js"
    "staticwebassets/js/Sedna.UI.boot.js"
    # The token export. A design tool reads this path out of the restored package,
    # so it is as much a shipped contract as the stylesheet.
    "staticwebassets/tokens/Sedna.UI.tokens.json"
    # The same tokens for design tools that read the Design Tokens format: the default file,
    # which lists the others, and the light variant beside it.
    "staticwebassets/tokens/Sedna.UI.tokens.dtcg.json"
    "staticwebassets/tokens/Sedna.UI.tokens.dtcg.variant-light.json"
    "staticwebassets/lib/remixicon/remixicon.css"
    "staticwebassets/lib/remixicon/remixicon.woff2"
    "staticwebassets/lib/remixicon/LICENSE"
    # The graph: the module Sedna.UI.js imports on demand, the engine it imports, one plugin
    # and a licence. Neither is referenced by any app, so a missing one is only noticed when a
    # page with a graph never draws.
    "staticwebassets/js/Sedna.UI.graph.js"
    "staticwebassets/lib/cytoscape/cytoscape.js"
    "staticwebassets/lib/cytoscape/cytoscape-dagre.js"
    "staticwebassets/lib/cytoscape/licenses/cytoscape.txt"
    "staticwebassets/lib/cytoscape/VENDORED.txt"
    # The rich-text editor: its module, the engine it imports, and the engine's licences.
    "staticwebassets/js/Sedna.UI.editor.js"
    "staticwebassets/lib/quill/quill.js"
    "staticwebassets/lib/quill/licenses/quill.txt"
    "staticwebassets/lib/quill/VENDORED.txt"
    # The orb: its module, which Sedna.UI.js imports the first time a page shows one.
    "staticwebassets/js/Sedna.UI.orb.js"
    # The chart: its module, which Sedna.UI.js imports the first time a page shows one.
    "staticwebassets/js/Sedna.UI.chart.js"
    # The signature pad, the picture crop, the barcode, the JSON viewer, the Gantt chart and the QR code: their modules, imported the same way.
    "staticwebassets/js/Sedna.UI.signature.js"
    "staticwebassets/js/Sedna.UI.crop.js"
    "staticwebassets/js/Sedna.UI.barcode.js"
    "staticwebassets/js/Sedna.UI.json-view.js"
    "staticwebassets/js/Sedna.UI.gantt.js"
    "staticwebassets/js/Sedna.UI.qr.js"
    # The commented copies of the generated bundles: packed, never served.
    "readable/Sedna.UI.css"
    "readable/Sedna.UI.js"
    "readable/Sedna.UI.graph.js"
    "readable/Sedna.UI.editor.js"
    "readable/Sedna.UI.orb.js"
    "readable/Sedna.UI.chart.js"
    "readable/Sedna.UI.signature.js"
    "readable/Sedna.UI.crop.js"
    "readable/Sedna.UI.barcode.js"
    "readable/Sedna.UI.json-view.js"
    "readable/Sedna.UI.gantt.js"
    "readable/Sedna.UI.qr.js"
    # The app's own tooling. NuGet imports the class check into every app that references the
    # package, by this exact name; the rest is read from the restored package by path.
    "build/Sedna.UI.targets"
    "buildTransitive/Sedna.UI.targets"
    # The class check's task, which the targets load; without it every build of every app fails.
    "tasks/netstandard2.0/Sedna.UI.Tooling.dll"
    "tooling/class-history.json"
    "tooling/rename-classes.py"
    "tooling/stylelint/sedna-ui.stylelintrc.json"
    "tooling/skills/sedna-ui/SKILL.md"
    "README.md"
    "LICENSE"
    "THIRD-PARTY-NOTICES.md"
    "icon.png"
)

# Every rename map, so the class check and rename-classes.py know every release's renames.
for map in "$ROOT"/docs/renames/*.json; do
    REQUIRED+=("tooling/renames/$(basename "$map")")
done

failed=0
for entry in "${REQUIRED[@]}"; do
    if grep -Fxq "$entry" <<<"$CONTENTS"; then
        printf '  ok      %s\n' "$entry"
    else
        printf '  MISSING %s\n' "$entry"
        failed=1
    fi
done

# The Blazor JavaScript initializer that gives the drag-and-drop events their data. The
# SDK fingerprints a JS module's file name in the package and maps the plain name to it,
# so this is a pattern rather than a literal entry. Without it, @onsedna-drop in every
# consuming app receives empty event arguments, and nothing errors.
if grep -Eq '^staticwebassets/Sedna\.UI\.([a-z0-9]+\.)?lib\.module\.js$' <<<"$CONTENTS"; then
    printf '  ok      %s\n' "staticwebassets/Sedna.UI.lib.module.js (fingerprinted)"
else
    printf '  MISSING %s\n' "staticwebassets/Sedna.UI.lib.module.js"
    failed=1
fi

echo

# The stylesheet must be the real one, not an empty placeholder, and must still
# carry the token block the whole contract rests on.
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
unzip -q -o "$PACKAGE" 'staticwebassets/css/Sedna.UI.css' -d "$tmp"
css="$tmp/staticwebassets/css/Sedna.UI.css"

if [[ ! -s "$css" ]]; then
    echo "::error::The packed stylesheet is empty."
    failed=1
elif ! grep -q -- '--brand:' "$css"; then
    echo "::error::The packed stylesheet has no --brand token — the token layer did not ship."
    failed=1
else
    echo "  ok      packed stylesheet carries the token layer ($(wc -c <"$css" | tr -d ' ') bytes)"
fi

# SednaContract answers from the class history embedded in the assembly; a package built
# without it would compile and throw in every app test that asks.
tmpdll="$(mktemp -d)"
unzip -q -o "$PACKAGE" 'lib/*/Sedna.UI.dll' -d "$tmpdll"
if grep -aq 'Sedna.UI.class-history.json' "$tmpdll"/lib/*/Sedna.UI.dll; then
    echo "  ok      the assembly carries its class history"
else
    echo "::error::Sedna.UI.dll has no embedded class history. Run build/class-history.sh before building."
    failed=1
fi
rm -rf "$tmpdll"

# The commented copies are for reading, and must never become a second path an app
# could link: nothing of readable/ may land under staticwebassets/.
if grep -q '^staticwebassets/readable/' <<<"$CONTENTS"; then
    echo "::error::readable/ was packed as a static web asset. It must sit outside wwwroot."
    failed=1
else
    echo "  ok      readable copies are not static web assets"
fi

# "The catalogue ships in the package" used to be a test-enforced rule. Its inverse
# needs the same enforcement, or a stray wwwroot/catalogue/ quietly puts it back —
# most plausibly by someone restoring a deleted file.
if grep -q '^staticwebassets/catalogue/' <<<"$CONTENTS"; then
    echo "::error::The package contains catalogue files. The catalogue is a hosted app now,"
    echo "         src/Sedna.UI.Catalogue — see CLAUDE.md."
    failed=1
else
    echo "  ok      no catalogue in the package"
fi

# NuGet adds a contentFiles/ entry to the consuming app's own project. The package has none
# to add; the Razor SDK packs every .json that way unless told otherwise.
if grep -Eq '^(content|contentFiles)/' <<<"$CONTENTS"; then
    echo "::error::The package carries content files, which NuGet adds to every consuming project:"
    grep -E '^(content|contentFiles)/' <<<"$CONTENTS" | sed 's/^/         /'
    failed=1
else
    echo "  ok      no content files for the consuming project"
fi

# And the app itself must never be packed with the library.
if grep -qi 'Sedna\.UI\.Catalogue' <<<"$CONTENTS"; then
    echo "::error::The catalogue application leaked into the package."
    failed=1
else
    echo "  ok      the catalogue application is not in the package"
fi

# One package, one dependency. With a second project in the repository a stray
# ProjectReference would become a NuGet dependency in every consuming app — and the
# catalogue app deliberately takes a third-party package the library may not.
unzip -q -o "$PACKAGE" '*.nuspec' -d "$tmp"
# No dependency at all is a finding to report below, not a grep that ends the script.
deps=$({ grep -ohE '<dependency id="[^"]+"' "$tmp"/*.nuspec || true; } \
       | sed 's/.*id="//; s/"//' | sort -u | tr '\n' ' ' | sed 's/ $//')
if [[ "$deps" == "Microsoft.AspNetCore.Components.Web" ]]; then
    echo "  ok      exactly one package dependency ($deps)"
else
    echo "::error::Unexpected package dependencies: ${deps:-<none>}"
    failed=1
fi

# Blazor CSS isolation: the library ships no components, so no scoped CSS exists.
# If one ever appears its bundle must be packed too, or those styles vanish.
if grep -q '^staticwebassets/Sedna\.UI\.bundle\.scp\.css$' <<<"$CONTENTS"; then
    echo "  ok      scoped-CSS bundle packed"
elif [[ -n "$(find "$ROOT/src/Sedna.UI" -name '*.razor.css')" ]]; then
    echo "::error::Scoped CSS files exist in the project but no .bundle.scp.css was packed."
    failed=1
else
    echo "  ok      no scoped CSS in use, none expected"
fi

echo
if [[ "$failed" -ne 0 ]]; then
    echo "Package verification FAILED."
    exit 1
fi
echo "Package verification passed."
