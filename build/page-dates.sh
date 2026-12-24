#!/usr/bin/env bash
# The day each catalogue page last changed, for the sitemap's <lastmod> and the
# structured data's dateModified.
#
#     build/page-dates.sh [<commit>]              write the data file, dating from <commit> (HEAD)
#     build/page-dates.sh --out <file> [<commit>] write it to <file> instead
#
# A page's date is that of the last commit, up to <commit>, that touched its .razor
# under Components/Pages/ or one of its examples: every file under Examples/<the page's
# file name>/, and every example file the page names by TExample, Name or Companion.
# Those are what the page shows; a stylesheet part that changes its look does not
# change what it says.
#
# THE FILE IS NOT COMMITTED, for the reason class-history.json is not: git history
# dates it, and a committed copy is wrong from the next commit on. The catalogue image
# writes it from the deployed commit's history (the Dockerfile); a build without it
# gives no dates, which a search engine handles, rather than wrong ones, which make it
# stop trusting the sitemap's dates.
#
# Written to src/Sedna.UI.Catalogue/Data/page-dates.json, which the catalogue embeds
# when it is there (PageDates).
#
set -euo pipefail

# shellcheck source=build/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
accept 1 "--out=" "$@"

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PAGES="src/Sedna.UI.Catalogue/Components/Pages"
EXAMPLES="src/Sedna.UI.Catalogue/Examples"
OUT="$ROOT/src/Sedna.UI.Catalogue/Data/page-dates.json"
REF="HEAD"
while [[ $# -gt 0 ]]; do
    case "$1" in
        --out) OUT="$2"; shift 2 ;;
        *) REF="$1"; shift ;;
    esac
done

cd "$ROOT"

if ! git rev-parse --verify -q "$REF^{commit}" >/dev/null; then
    echo "::error::page-dates: $REF is not a commit in this repository." >&2
    exit 1
fi

lines=""
while IFS= read -r page; do
    routes="$(sed -n 's/^@page "\([^"]*\)".*/\1/p' "$page")"
    [[ -n "$routes" ]] || continue

    stem="$(basename "$page" .razor)"
    files=("$page")
    [[ -d "$EXAMPLES/$stem" ]] && files+=("$EXAMPLES/$stem")

    # TExample="Examples.Folder.Name" is Examples/Folder/Name.razor.
    while IFS= read -r example; do
        [[ -n "$example" ]] || continue
        files+=("$EXAMPLES/${example//.//}.razor")
    done < <(grep -o 'TExample="Examples\.[A-Za-z0-9_]*\.[A-Za-z0-9_]*"' "$page" \
             | sed 's/^TExample="Examples\.//; s/"$//' || true)

    # Name="Folder/File.ext" and Companion="Folder/File.ext" are paths under Examples/.
    while IFS= read -r named; do
        [[ -n "$named" && -f "$EXAMPLES/$named" ]] && files+=("$EXAMPLES/$named")
    done < <(grep -oE '(Name|Companion)="[A-Za-z0-9_]+/[^"]+\.[a-z]+"' "$page" \
             | sed -E 's/^(Name|Companion)="//; s/"$//' || true)

    day="$(git log -1 --format=%cs "$REF" -- "${files[@]}")"
    [[ -n "$day" ]] || continue

    while IFS= read -r route; do
        lines+="$route $day"$'\n'
    done <<< "$routes"
done < <(find "$PAGES" -name '*.razor' | LC_ALL=C sort)

{
    echo "{"
    printf '%s' "$lines" | LC_ALL=C sort | awk 'NF == 2 { printf "%s  \"%s\": \"%s\"", (n++ ? ",\n" : ""), $1, $2 } END { print "" }'
    echo "}"
} > "$OUT"

echo "wrote   $(basename "$OUT") ($(printf '%s' "$lines" | grep -c . || true) pages, from $REF)"
