#!/usr/bin/env bash
# Canonical diagrams use the existing pinned native LinkML generators, serially.
set -euo pipefail
cd "$(dirname "$0")/.."
if (($# > 1)) || [[ ${1:-} != '' && ${1:-} != --check ]]; then
  echo 'Usage: ontology_mermaid.sh [--check]' >&2
  exit 2
fi
committed=docs/ontology/mermaid
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
out="$scratch/mermaid"
mkdir -p "$out/classes"
gen() {
  env LD_LIBRARY_PATH="${PIXLND_SCHEMA_LIBRARY_PATH:-${LD_LIBRARY_PATH:-}}" \
    uv run --locked --project tools/ontology "$@" ontology/schema/pixlnd.yaml
}
# ponytail: LinkML 1.12.1 leaves capitalized class names unquoted; remove this
# projection when upstream quotes names (it depends on the native token format).
quote() { sed -E "s/(^| )([A-Z][A-Za-z0-9-]*)/\1$1\2$1/g" "${@:2}"; }
gen gen-erdiagram --exclude-attributes -f mermaid \
  --classes world --classes entity --classes item --classes ability --classes generators-source \
  --follow-references --max-hops 1 | quote '"' >"$out/overview.mmd"
gen gen-mermaid-class-diagram -d "$out/classes"
for f in "$out"/classes/*.md; do sed -E '/^```|^\s*$/d' "$f" | quote '`' >"${f%.md}.mmd"; done
rm "$out"/classes/*.md
PIXLND_MERMAID_DIR="$out" python3 tests/test_ontology_mermaid.py
if [[ ${1:-} == --check ]]; then
  # Recursive comparison includes missing/extra files, not only changed content.
  diff -ru "$committed" "$out"
else
  rm -rf "$committed"
  mkdir -p "$committed"
  cp -R "$out/." "$committed/"
fi
