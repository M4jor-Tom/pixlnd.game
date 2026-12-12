#!/usr/bin/env bash
set -euo pipefail
cd "${PIXLND_ROOT:-$(dirname "${BASH_SOURCE[0]}")/..}"
if [[ ! -f csharp/Game/project.godot ]]; then
  echo 'Run from the pixlnd checkout or set PIXLND_ROOT to it.' >&2
  exit 2
fi
bash scripts/check_csharp.sh --group build
exec env -u LD_LIBRARY_PATH godot-mono --path "$PWD/csharp/Game" "$@"
