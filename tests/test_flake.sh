#!/usr/bin/env bash
# Nix is the Linux source launcher; platform artifacts have separate acceptance.
set -euo pipefail
cd "$(dirname "$0")/.."
nix eval --json .#apps --apply \
  'apps: builtins.mapAttrs (_: value: builtins.attrNames value) apps' |
  jq -e '. == {"x86_64-linux": ["default", "nvidia"]}' >/dev/null
nix eval --raw .#apps.x86_64-linux.default.program >/dev/null
printf 'C# flake launcher evaluation passed; native boot is a separate bounded receipt.\n'
