# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

(`CLAUDE.md` is a symlink to `AGENTS.md` — edit `AGENTS.md`.)

## What this is

Cube World rebuild in Godot **4.7.2 .NET / C#**, SDK **8.0.427**, developed
**ontology-first**. `ontology/` is the source of truth; `csharp/` consumes it.
The root Godot project and `game/` are preserved legacy code, not the default launcher
or current gate. New C# storage never discovers or migrates legacy saves.

Three files describe the whole repo, read them in this order before doing anything:
1. `docs/HANDOFF.md` — pending continuation and active authority/blockers; empty when none remain.
2. `ontology/README.md` + `ontology/domain/index.md` — classes, relations, §5 constraints, §6 generators.
3. `csharp/Game/README.md` — normal Solo/Host/Join, durable saves, native checks and limits.
   Also read `docs/csharp-restart-plan.md` for current stage authority and resource ceilings.

## Sync rule (step 0 of any domain-touching task)

Land approved necessary domain changes in `ontology/` before engine code, then implement by
consuming it. For gameplay slices, require the repository-owned [resume workflow](skills/ontology-resume-router-slice/SKILL.md)
and its authority/precision gate. Follow the [recording workflow](skills/record-impactful-decision/SKILL.md)
for significant choices (technical records belong in `docs/decisions/`); reuse precise approved rules without inventing decisions or completed
backlog entries. Run the validator before coding. Skip ontology sync only for tasks that don't
touch the domain (build, tooling, debugging).

## Bugs found during other work

All agents must record newly discovered bugs promptly in `docs/HANDOFF.md`, even while
working on another task; do not wait until task completion. Include the affected scope,
observed behavior, evidence or reproduction, and the next action. Respect single-writer
ownership: read-only agents or agents without ownership of that file must notify the parent
or owning writer immediately so the finding is recorded there.

Recording a bug does not authorize fixing it. Incidental fixes during authorized work are
welcome; actively pursuing unrelated fixes is forbidden unless necessary to execute the
authorized workflow. Keep any necessary unblocker minimal, tested and disclosed. Keep
HANDOFF pending-only: remove a finding after its resolution is verified, retaining detailed
receipts in managed evidence rather than a completed-bug history.

## Commands

Use the locked default C# shell and [current quality gate](docs/quality-checks.md).
No global installation, sibling writes or legacy save migration. Do not run
`scripts/quality_gate.sh`, `scripts/gate.sh start`, `scripts/checks.sh`, the legacy
entire LinkML suite or `pre-commit run --all-files` on this host. Their retained
lifetime/OOM findings in HANDOFF are not cleared by the C# cutover.

```bash
nix develop --no-update-lock-file -c pre-commit install
nix run .                                                  # C# source launcher, from checkout
nix develop --no-update-lock-file -c bash scripts/check_csharp.sh --output /absolute/fresh/checks
nix develop --no-update-lock-file -c bash scripts/check_csharp.sh --group domain --output /absolute/fresh/domain
```

The heavyweight `csharp-quality` pre-commit hook is manual-only and does not run on
ordinary commits. `Quality` CI still runs the complete C# manifest, including formatting.
Each check runs serially in its own zero-swap cgroup: ordinary 2 GiB/180 s (170 s
payload), co-op and windowed clients aggregate 3 GiB/240 s (225 s payload), with
cleanup/owner margins. Do not wrap the entire multi-group gate in one 180-second service.
Explicit groups are focused receipts, never a full-gate pass. Actual exits, native
diagnostics, service peak memory and process completion matter; no retries/suppression
after an abort, timeout or memory kill. Engine processes remove host `LD_LIBRARY_PATH`;
only schema Python receives `PIXLND_SCHEMA_LIBRARY_PATH`. Keep the shell's explicit PATH.

The manual delivery workflow is an artifact-only prerequisite seam; Windows/Linux
packaging and native platform acceptance remain separate.

## Current architecture

`csharp/Domain/Generated/` consumes the **whole** schema import closure. Never hand-edit
or hand-format generated code; fix the generator and regenerate, then check drift.
`Pixlnd.Domain` admits all canonical source data. The dedicated Godot ENet authority
owns simulation and atomic checkpoints even for Solo/Host; normal native clients
consume snapshots, never authoritative client-authored outcomes. See `csharp/README.md`.
Treat the explicit native preview fixtures as unsaved test arrangements, not normal play.

## Legacy-only architecture (preserved, not the default)

- `OntologyDB` (autoload, `game/ontology_db.gd`) uses `game/domain/domain.gd` for raw configurations and bound catalogs;
  it aborts on load diagnostics or a missing default ruleset. Read-only for the whole run.
  `OntologyDB.design` = the owner-decided numbers, `OntologyDB.flag("…")` gates features by ruleset.
- Gameplay scripts never touch `OntologyDB`. `main.gd` injects the design dicts
  (`player.setup(...)`, `creature.setup(...)`, `world.design = …`) so `-s` tests can drive them.
- Consumer tests belong in `tests/ontology/`; `ontology/validate.gd` checks the local model independently.
- Mutable state (world, characters, inventory) belongs to save-data (§3.7), not to the autoload.
- `game/` folders mirror `ontology/domain/index.md §3`: `world/ entities/ combat/ items/ progression/ missions/ meta/`.

## Legacy-only gotchas beyond the two above

- `@onready` vars are null when `setup()` is called from a `SceneTree._init` test → use `$Node` inside `setup()`.
- `--headless --write-movie` crashes (exit 134); the movie writer needs the windowed form in `game/README.md`,
  and it drops CanvasLayer UI, so HUD checks need a viewport capture from `main.gd` in a windowed run.
- zsh here does not word-split `$var`: loops that build Godot arguments run under `nix develop -c bash -c '…'`.
- `Engine.time_scale` (hit-stop) also scales `physics_frame` waits and tweens — tests that must pass a
  hit-stop wait on a real-time timer, `create_timer(s, true, false, true)`.

## Style

Lazy version first (ponytail): shortest diff that works, no speculative abstraction. Every deliberate
cut gets a `ponytail:` comment naming the ceiling **and** a line in `docs/ROADMAP/todo_implement.md`.

## Changelogs

One per slice, its own commit (`docs: D<n> changelog`), written after the code commit so its hash is known:

`docs/changelogs/pre-v1/<yyyymmddhhmmss>_D<n>_<slice commit hash>.md`

**Written for players, not developers** — these get published on the game's page. Say what the player
can now do, grouped by weapon / skill / screen, in plain words. Short `#` title with the date, a few
`##` groups of bullets, and at most one closing `Coming next:` line.

Never in a changelog: file names, script names, constraint or design ids (`c-…`, `design.…`), commit
hashes in the body, D-numbers, engine terms, or a "deferred / known issues" section. That detail
belongs in the commit message, `docs/HANDOFF.md` and `docs/ROADMAP/todo_implement.md`. The hash in
the file name is provenance enough. Don't back-fill older slices unless asked.

See `docs/changelogs/pre-v1/20260911235517_D26_ce94c6d.md` for the shape.
