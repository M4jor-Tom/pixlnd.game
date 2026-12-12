#!/usr/bin/env bash
# Scope the native Python wheel runtime to schema tooling, never engine processes.
set -euo pipefail
if [[ -n ${PIXLND_SCHEMA_LIBRARY_PATH:-} ]]; then
  export LD_LIBRARY_PATH="$PIXLND_SCHEMA_LIBRARY_PATH"
fi
exec uv run --locked --project tools/csharp python "$@"
