# Pixlnd Expedition

An ontology-first cooperative voxel RPG in **Godot 4.7.2 .NET**, **C# / .NET SDK 8.0.427**.
The whole generated domain is consumed by a dedicated authority, including Solo play.
Windows/Linux desktop delivery is the target, not a current packaged-platform acceptance claim.

## Play from source (Linux)

From this checkout, with Nix:

```sh
nix run .
# Or enter the same locked toolchain:
nix develop --no-update-lock-file
bash scripts/play_csharp.sh
```

The source launcher requires this writable checkout (or `PIXLND_ROOT` pointing to it),
performs a bounded locked restore/build and opens `csharp/Game`. It does not import the
root legacy project. Without Nix, use the exact SDK/Mono editor on PATH and follow the
[build and player guide](csharp/Game/README.md#build-and-play).

Choose **Solo**, **Host** or **Join**; resume an existing hero using its saved endpoint/world
record, not NEW hero. Save/Leave waits for durable server acknowledgement. Back up new C#
worlds and private reconnect profiles together. **Trusted LAN or secure tunnel only:**
ENet is unencrypted. No legacy save discovery or migration.

## Validate

```sh
nix develop --no-update-lock-file -c bash scripts/check_csharp.sh --output /absolute/fresh/checks
```

See [quality checks](docs/quality-checks.md) for per-command limits, focused groups and CI.
The active hooks/CI use C# format, analyzers/warnings-as-errors, locked builds, generated drift,
schema/source admission, managed/native gameplay, co-op and cold-save checks. Native frontend
checks are assertions, not a waiver of known failures. No unsafe legacy full-gate replay.

[HANDOFF](docs/HANDOFF.md) retains current blockers, including the latest two-peer post-Resume
leave-menu failure and historical sync UNKNOWN. Human LAN play, complete expedition routes,
packaged Windows/Linux execution and independent review remain required. No release is published.

## Sources and preserved legacy

- [Ontology](ontology/README.md): canonical schema/data and domain rules.
- [Restart plan](docs/csharp-restart-plan.md), [managed domain](csharp/README.md), [generator](tools/csharp/README.md).
- Original root `project.godot`, `game/`, legacy saves and historical evidence are preserved.
  [Legacy game documentation](game/README.md) applies only to explicit legacy work; legacy
  tools remain available via `nix develop .#legacy`. Do not dispatch its full gate on this host.
