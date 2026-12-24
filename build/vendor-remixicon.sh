#!/usr/bin/env bash
#
# Vendors the Remix Icon webfont into the package.
#
# Run this to add or update the icon font. The output is committed, so a build
# never needs network access and consuming apps get the icons from the package
# rather than a CDN.
#
#   build/vendor-remixicon.sh            # the pinned version below
#   build/vendor-remixicon.sh 4.9.2      # another version: fails and prints its hashes until
#                                        # the three pinned below are that version's
#   build/vendor-remixicon.sh --check    # vendor into a temporary folder and compare it with
#                                        # what is committed; writes nothing, fails on a difference
#
# What it produces in src/Sedna.UI/wwwroot/lib/remixicon/:
#   remixicon.css      upstream CSS with three changes, each stated in its header:
#                      the @font-face src reduced to woff2 only, font-display: block, and an
#                      empty alternative text on every glyph's content, so a screen reader
#                      does not read a private-use character as part of an accessible name
#   remixicon.woff2    the font
#   LICENSE            the Remix Icon License, as required when redistributing
#
# Only woff2 is shipped. Upstream also references eot, woff, ttf and svg for
# IE and iOS 4; requests for those would 404, and every browser that runs
# Blazor Server supports woff2. Shipping all formats would add ~1 MB to the
# package for files no supported browser fetches.
#
# Licensing: the icons stay under the Remix Icon License v1.0, not this
# repository's Apache-2.0. Section 9 of that licence permits integration into
# an Apache-2.0 project provided the icons remain under their own licence and
# the Section 3 restrictions carry through. Section 3.1 permits "design systems
# or UI kits where Icons are a minor component". See THIRD-PARTY-NOTICES.md.
#
set -euo pipefail

# shellcheck source=build/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
accept 1 "--check" "$@"

CHECK=0
if [[ "${1:-}" == "--check" ]]; then
    CHECK=1
    shift
fi

VERSION="${1:-4.9.1}"
DEST="src/Sedna.UI/wwwroot/lib/remixicon"
# The sha256 of each file as it is downloaded, checked before anything is written: the CDN
# serves a copy of the npm package, and a copy that differs stops the script. To move to
# another version, check its files against the tarball on registry.npmjs.org, whose sha512
# npm publishes, and change VERSION and these together.
CSS_SHA256="50be2f9339fa2de9ad9a0832100219a909fd5401c6c07612c02c937827f9319c"
FONT_SHA256="e92dc38bfb1d15dbb9d9ca9e645754f68e7c5b224e33c45a17048bd0cf2407a6"
LICENSE_SHA256="6f2f21c5f8db34635d31848e9ff831d5dc421bb83ffc9d37f82651364047ae58"
BASE="https://cdn.jsdelivr.net/npm/remixicon@${VERSION}"

if [[ ! -d src/Sedna.UI ]]; then
    echo "::error::Run this from the repository root." >&2
    exit 1
fi

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

echo "Vendoring Remix Icon ${VERSION}"

curl -fsSL "${BASE}/fonts/remixicon.css"   -o "$tmp/remixicon.css"
curl -fsSL "${BASE}/fonts/remixicon.woff2" -o "$tmp/remixicon.woff2"
curl -fsSL "${BASE}/License"               -o "$tmp/LICENSE"

python3 -I - "$tmp/remixicon.css" "$CSS_SHA256" "$tmp/remixicon.woff2" "$FONT_SHA256" "$tmp/LICENSE" "$LICENSE_SHA256" <<'PY'
import hashlib, os, sys

wrong = False
for path, pinned in zip(sys.argv[1::2], sys.argv[2::2]):
    with open(path, "rb") as f:
        served = hashlib.sha256(f.read()).hexdigest()
    if served != pinned:
        wrong = True
        print(f"::error::{os.path.basename(path)}: the sha256 served is {served}, not the pinned {pinned}.", file=sys.stderr)
if wrong:
    sys.exit("Nothing was written.")
PY

# Sanity-check what we downloaded before overwriting anything committed.
grep -q "Remix Icon v${VERSION}" "$tmp/remixicon.css" \
    || { echo "::error::CSS header does not say v${VERSION}. Aborting." >&2; exit 1; }
grep -q "Remix Icon License" "$tmp/LICENSE" \
    || { echo "::error::Downloaded LICENSE is not the Remix Icon License. Aborting." >&2; exit 1; }
[[ -s "$tmp/remixicon.woff2" ]] \
    || { echo "::error::Empty font file. Aborting." >&2; exit 1; }

# Replace the multi-format src list with woff2 only. The cache-busting query
# string goes too — the file is versioned by the package it ships in.
# The upstream copyright header above the @font-face block is left intact, as
# Section 5 of the licence requires.
python3 -I - "$tmp/remixicon.css" <<'PY'
import re, sys

path = sys.argv[1]
css = open(path, encoding="utf-8").read()

font_face = re.search(r"@font-face\s*\{.*?\}", css, re.S)
if not font_face:
    sys.exit("Could not find the @font-face block.")

# font-display: block, not swap. An icon drawn in a fallback font is a private-use
# character in a text face, which is a box or a missing glyph, so a swap shows the
# wrong picture first; block holds the glyph invisible for a moment and then draws it.
replacement = (
    '@font-face {\n'
    '  font-family: "remixicon";\n'
    '  src: url("remixicon.woff2") format("woff2");\n'
    '  font-display: block;\n'
    '}'
)
css = css[:font_face.start()] + replacement + css[font_face.end():]

# Every glyph's content gets an empty alternative text. Without it the private-use
# character becomes part of the accessible name of whatever holds the icon ("\uee1d Console").
# The declaration is `content: "\ea01";` in upstream's file, and nothing else in it
# declares content with a string.
css, glyphs = re.subn(r'content:\s*("\\[0-9a-fA-F]+")\s*;', r'content: \1 / "";', css)
if glyphs == 0:
    sys.exit("Found no glyph content rules to give an alternative text.")

# Record the changes next to the upstream header so they are not a mystery.
css = css.replace(
    "*/\n@font-face",
    "*\n* Vendored into Sedna.UI by build/vendor-remixicon.sh.\n"
    "* Unmodified except: the @font-face src list is reduced to woff2 only, its\n"
    "* font-display is block, and every glyph's content carries an empty alternative\n"
    "* text (content: \"\\ea01\" / \"\") so assistive technology does not read the glyph.\n*/\n@font-face",
    1,
)

open(path, "w", encoding="utf-8", newline="\n").write(css)
PY

# Assert the whole file now references exactly one asset, the woff2. Checking
# for leftover "remixicon.woff" by substring would false-match "remixicon.woff2".
urls="$(grep -o 'url([^)]*)' "$tmp/remixicon.css" | sort -u)"
if [[ "$urls" != 'url("remixicon.woff2")' ]]; then
    echo "::error::Expected exactly one font reference after the trim, found:" >&2
    printf '%s\n' "$urls" >&2
    exit 1
fi

if [[ $CHECK -eq 1 ]]; then
    status=0
    for f in remixicon.css remixicon.woff2 LICENSE; do
        if ! cmp -s "$tmp/$f" "$DEST/$f"; then
            echo "::error::$DEST/$f differs from a fresh vendor of Remix Icon ${VERSION}. Run build/vendor-remixicon.sh." >&2
            status=1
        fi
    done
    [[ $status -eq 0 ]] && echo "$DEST matches a fresh vendor of Remix Icon ${VERSION}."
    exit $status
fi

mkdir -p "$DEST"
cp "$tmp/remixicon.css" "$tmp/remixicon.woff2" "$tmp/LICENSE" "$DEST/"

echo
echo "Wrote to $DEST:"
ls -la "$DEST" | tail -n +2
echo
echo "Icon classes available: $(grep -c '^\.ri-' "$DEST/remixicon.css")"
echo
echo "Remember: THIRD-PARTY-NOTICES.md and the docs state the version. Update them if it changed."
