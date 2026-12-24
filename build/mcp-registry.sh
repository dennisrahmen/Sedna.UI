#!/usr/bin/env bash
# Publishes the catalogue's MCP server to the official MCP Registry
# (registry.modelcontextprotocol.io), under io.github.dennisrahmen/sedna-ui.
#
#     build/mcp-registry.sh                 write server.json and publish it
#     build/mcp-registry.sh --dry-run       write server.json and print it, publish nothing
#     build/mcp-registry.sh --site <url>    read the card from another deployment
#
# The record is the site's own server card (/mcp/server-card, Mcp/ServerCard.cs) with the
# registry's schema in place of the card's: the two share their fields, so the card is the
# one source and no file in the repository records a version. The version is the release
# the deployed site reports as its latest, so run this after a release has deployed. A
# version the registry already holds is refused by it; that is the registry saying this
# release is already listed.
#
# Needs mcp-publisher (brew install mcp-publisher) and a login as the repository's owner,
# which this script does not do: run `mcp-publisher login github` first.
#
set -euo pipefail

# shellcheck source=build/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
accept 0 "--dry-run --site=" "$@"

SITE="https://www.sedna-ui.com"
DRY_RUN=0
while [[ $# -gt 0 ]]; do
    case "$1" in
        --dry-run) DRY_RUN=1; shift ;;
        --site) SITE="${2%/}"; shift 2 ;;
        *) sed -n '2,17p' "$0" | sed 's/^# \{0,1\}//'; exit 2 ;;
    esac
done

REGISTRY_SCHEMA="https://static.modelcontextprotocol.io/schemas/2025-12-11/server.schema.json"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

curl -fsS -H "Accept: application/mcp-server-card+json" "$SITE/mcp/server-card" -o "$WORK/card.json"

# The card's fields are the registry's; only the schema differs, and a remote's
# supportedProtocolVersions is the card's alone.
python3 -I - "$WORK/card.json" "$REGISTRY_SCHEMA" > "$WORK/server.json" <<'PY'
import json, sys
card = json.load(open(sys.argv[1], encoding="utf-8"))
card["$schema"] = sys.argv[2]
for remote in card.get("remotes", []):
    remote.pop("supportedProtocolVersions", None)
json.dump(card, sys.stdout, indent=2)
print()
PY

if [[ "$DRY_RUN" == 1 ]]; then
    cat "$WORK/server.json"
    exit 0
fi

command -v mcp-publisher >/dev/null || { echo "::error::mcp-publisher is not installed: brew install mcp-publisher" >&2; exit 1; }
(cd "$WORK" && mcp-publisher publish)
