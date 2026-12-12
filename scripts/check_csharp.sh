#!/usr/bin/env bash
# Default checks never enter the historical GDScript/full-LinkML gate.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
exec python3 scripts/check_csharp.py "$@"
