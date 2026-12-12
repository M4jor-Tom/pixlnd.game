# C# local and CI quality gate

The active default is `scripts/check_csharp.sh`, not the historical runner below.
Use the revision/hash-locked `csharp-nixpkgs` shell: .NET **8.0.427** and Godot
**4.7.2 .NET**, with project-local locked NuGet and schema Python environments.
Do not run the unsafe legacy full gate, old entire LinkML suite or
`pre-commit run --all-files` on this host. Existing lost-drain/OOM evidence is unchanged.

```sh
nix develop --no-update-lock-file -c pre-commit install
# Remove previously installed background/push hooks; no new post-commit/pre-push hook.
nix develop --no-update-lock-file -c pre-commit uninstall --hook-type post-commit --hook-type pre-push
nix develop --no-update-lock-file -c bash scripts/check_csharp.sh --output /absolute/fresh/checks
# Discovery only (no expensive work):
bash scripts/check_csharp.sh --list
```

The heavyweight `csharp-quality` pre-commit hook is manual-only; it does not run on
ordinary commits. Invoke it explicitly with `pre-commit run csharp-quality --hook-stage
manual` when desired. `Quality` CI still runs the complete serial manifest, including
`dotnet format csharp/Pixlnd.sln --no-restore --verify-no-changes`. CI uses Xvfb for
real windowed clients, retains all actual logs/captures even on failure, and has
read-only repository permissions. `release.yml` is manual/read-only and calls the
same prerequisite job; it no longer pushes a tag or publishes any rolling release.
The next packaging worker can add platform artifact jobs there without restoring publication.
It is not a packaged-game receipt or a substitute for clean Windows/Linux execution.

| Group | Checks |
|---|---|
| `tooling` | Existing repository ruff lint, Python/Bash size/complexity, 150-line schema cap; active-entrypoint/runner regressions |
| `build` | Four-project solution, locked serial restore; .NET 8 analyzers and compiler warnings-as-errors, no shared compiler |
| `format` | `dotnet format --no-restore --verify-no-changes`; whitespace and configured warning-level style diagnostics, not informational SDK refactoring suggestions |
| `generated` | Compile fresh whole-domain render and byte drift check, live schema/manifest/codegen contract, compiled generation checks |
| `ontology` | Native lint equivalence/fail-closed regressions, serial one-physical-root lint services (zero diagnostics), read-only complete canonical Mermaid drift |
| `schema` | Restart precision declarations and current binder/reference negatives |
| `domain` | Native JSON Schema and reversible all-source oracle, generated typed admission/roundtrips/negatives and save graph checks |
| `managed` | Simulation and fault-injected atomic store/cold-process/original-byte protection |
| `native` | World/geography/controls/combat, protocol/authority physics and private profile negatives |
| `coop` | Minimized late-join and full independent ENet clients, live/cold reconnect, durable save/original-byte protection |
| `frontend` | Real windowed Solo; Host/Join buttons, live Resume and subsequent cold Resume |

Use `--group NAME --output /absolute/fresh/group-receipts` for a focused receipt. Build
before formatting/tests; regenerate before drift verification after changing generator or
compilation policy. Each group fails immediately; omitted groups are **not run**, not green.
Generated output is never manually formatted; fix the generator and regenerate.
No `NoWarn`, diagnostic exclusion or success-on-error fallback is introduced.

The controller serializes this checkout and refuses any still-active C# service from an
interrupted invocation. Every payload runs under a unique `systemd --user` cgroup:
ordinary **2 GiB / zero swap / 180 s**, 170 s payload; co-op/frontend aggregate
**3 GiB / zero swap / 240 s**, 225 s payload. TasksMax=128; TimeoutStopSec=5;
KillMode=control-group. At least cap + 1 GiB available memory is required before each.
The owner allows another 30 s beyond the service deadline, retains command/PATH,
memory-before, output, actual wait exit and service Result/ExecMainStatus/MemoryPeak/
MemorySwapPeak/TasksCurrent. Nonzero status, timeout/OOM or ordinary native warning/error
blocks the check; no retry or error suppression. Child runners separately retain owned
process argv/exits/reaping. The gate does not clear unrelated historical lifetime blockers.

Run the controller on Linux with a functioning user systemd manager and explicit locked
PATH. A headless display is sufficient only for `native`/`coop`; `frontend` needs a real
rendering display or Xvfb, not `--headless`. Source-run regressions are not human/hardware
or physical-LAN acceptance. The controller removes `LD_LIBRARY_PATH` from services;
`csharp_python.sh` scopes `PIXLND_SCHEMA_LIBRARY_PATH` to schema Python only.

Bound GDScript instances, mutation suites and the old full LinkML test inventory are
not current C# consumers. Their tools/tests/evidence remain intact and unexecuted;
whole-domain drift/native source admission replace those generated-consumer checks.
Directory lint schedules every physical YAML root in sorted order, one root per bounded
service (currently 230 roots). Native discovery equivalence and exact-once coverage are
regression-checked, including nested/hidden directory and file behavior. Native imports,
pinned rules and warning/error exits are unchanged. Each root is a distinct manifest command,
not a wrapper inside one 170-second payload. The default gate and CI use the same manifest.

Canonical Mermaid and directory lint remain active shared-schema checks, independent
of the C# consumer; stale diagrams block that check without blocking artifact preparation.
Independent reviewer acceptance and current frontend/platform blockers remain in HANDOFF.

---

# Historical runner reference — inactive, do not execute during restart

The remainder preserves the old runner's recovery/protocol documentation. Its commands,
branch and hook/CI descriptions are historical, **not current default instructions**.

# Local and CI quality gate

## Install the local hook

From this checkout, run once (and again after cloning):

```sh
nix develop --no-update-lock-file -c pre-commit install
```

Only pre-commit is installed by default. In older checkouts, run `nix develop -c pre-commit uninstall --hook-type post-commit --hook-type pre-push` to remove both legacy hooks.

| Stage | Gates |
|---|---|
| pre-commit (short, blocks the commit) | `ruff check` (`ruff.toml`), 150-line cap per `ontology/schema/*.yaml` module, Mermaid diagrams, bound instances |
| post-commit (opt-in only) | the complete synchronous `scripts/quality_gate.sh` manifest, including short gates |
| pre-push | none by default; no local receipt required |
| CI | full manual manifest, flake launcher tests, boss mutation suite and its evidence guard |

The schema-module cap and the LinkML test run mirror the `starflake/design` gate; its ruff
rules are narrowed to what this repo passes (see `ruff.toml`). Short checks also run in
the complete background gate and CI; skipping a local hook cannot authorize a pass.

A module over the cap is split by topic into `<module>-<topic>.yaml` parts that it imports; the
module file stays as the name other modules import. A part's `id` nests under its module's
(`…/pixlnd/world/land` for `world-land.yaml`), which is how `load_module` and `copy_schema` in
`tests/test_ontology_schema.py` read or copy a module as one document for mutation tests.

A manually started gate (or opt-in post-commit hook) uses an exact detached commit in a clean Git worktree.
Use the checked-out branch with the intended changes committed (currently
`feat/linkml-schema-authoring`); uncommitted changes are not certified.

```sh
bash scripts/gate.sh start [rev]  # default HEAD; zero means queued/already claimed, NOT passed
bash scripts/gate.sh check [rev]  # zero only for a validated pass of this exact tree
```

If explicitly installed, the legacy pre-push hook checks `PRE_COMMIT_TO_REF`, not an unrelated checkout's HEAD. A different
commit with an identical tree reuses its pass; a different tree needs its own run. One gate
runs at a time across all worktrees; other live owners remain `queued`, not interrupted.
The suite enters the locked Nix environment itself, including outside `nix develop`.
The Linux host also needs an existing `python3` on PATH for the lifetime guardian
(stdlib subreaper and pidfd support); this does not change the pinned suite interpreter.
A missing interpreter fails with an actionable error before a new start is acknowledged.

Find receipts under `$(git rev-parse --path-format=absolute --git-common-dir)/pixlnd-gate/v4/`.
Each `<tree>/state` points to a unique `attempt.*/gate.log`; tail that log for progress.
The attempt's `status` records protocol, tree, owner PID/boot/start ticks, start/end,
actual outer command exit (distinct from a failing hook's exit), cleanup and outcome.
Nested `pixlnd-quality.*/` directories retain the synchronous runner's logs and status.
Old marker namespaces, including v3 passes, are neither changed nor accepted.

`check` fails promptly for queued/running, fail, timeout, interrupted, absent or unknown
ownership. `OK` text is not a pass: the outer command must exit zero, the exact tree must
still match, and owned checkout cleanup must succeed. A dead/zombie owner or a boot/start
identity mismatch is reconciled as interrupted without inventing an exit code. An unreadable
identity remains unknown and cannot authorize a pass or automatic retry.

A kernel subreaper guardian retains the global execution lock independently of the worker.
It owns the quality command and adopts orphan descendants, including ordinary hooks that
close inherited descriptors or create sessions. `lifetime/command.json` records the actual
direct-command status; only `waitpid` reporting no remaining children permits the separate,
attempt-bound `lifetime/drained.json` proof. Command exit zero or a free lock alone cannot
permit cleanup, pass or overlapping work. Registration in the common Git directory's
`pixlnd-gate/lifetime-v1.json` precedes command launch; unresolved registration cannot be
overwritten by another tree, even if its guardian has died and the lock is free.

After a failure/interruption, inspect the retained log and explicitly run `start <rev>`
again; a retry gets a new attempt and preserves earlier evidence. A killed worker's guardian
continues draining; until positive drain proof, its checkout remains and another tree queues.
After drain, queued work and explicit retry can proceed safely, with abandoned owned checkout
cleanup under the execution lock. TERM requests stop only the guardian's own direct command
through a pidfd; remaining descendants are allowed to finish, not sought by PID/SID scans.

If the guardian itself is lost before drain proof, cleanup and new expensive work fail closed,
including queued different trees. There is no automatic recovery or manual 'declare clean'
switch for that unresolved boundary: retain the checkout/evidence for separately approved
investigation; do not delete the registration or fabricate a drain record. Never signal a
PID from an old receipt without verified identity. `check` remains prompt and non-pass for
unknown ownership; the required GitHub **Quality** job remains the independent merge gate.
This Linux lifetime protocol is not a security boundary against malicious code.

On commits touching `ontology/schema/`, the pre-commit hook regenerates the
[ontology Mermaid diagrams](ontology/mermaid/overview.mmd). If they change, the commit fails:
`git add docs/ontology/mermaid` and commit again.

The overview shows the `world`, `entity`, `item`, `ability` and `generators-source` core
with one-hop references; complete per-class views remain unfiltered in `classes/`.
The existing generator runs `tests/test_ontology_mermaid.py` to enforce the 50,000-character
budget and core/detail coverage in normal hooks and CI.

The full suite can take many minutes, which is why it no longer runs inside `git push`
(a long pre-push hook held the SSH connection open until the server timed out).

## Run manually

This is the synchronous host/CI entry (also used by `.github/workflows/quality.yml`):

```sh
bash scripts/quality_gate.sh
```

It runs the complete manual manifest in the pinned Nix environment with no overall
command timeout, isolated caches and retained progress/status.
It rejects selectors, nonempty `SKIP`, inherited Git overrides and dirty inputs; changes
made by hooks also fail. Running `pre-commit run --all-files --hook-stage manual` directly
is useful diagnostically but does not publish a host pass receipt.

`.pre-commit-config.yaml` is the shared definition. Besides the short gates above, its hooks run:

1. `tests/test_checks.sh`: regression checks for the runner's pass/fail behavior,
   including size/complexity boundaries, class methods and bypass prevention.
2. `scripts/checks.sh`: GDScript formatting and lint, file/function size, Python/Bash limits,
   cognitive complexity, ontology validation, every
   `ontology/test_*.gd`, `tests/ontology/test_*.gd` and `game/*/test_*.gd`, then a headless main-scene boot.
   The map test also runs at fixed 1000 FPS to catch render/physics ordering races.
   Each Godot invocation prints its own wall-clock `Elapsed:` time, excluding Nix setup,
   lint, formatting and size checks. Hook output is visible on success locally and in CI.
3. `scripts/ontology_mermaid.sh` (pre-commit hook): regenerates `docs/ontology/mermaid/`
   with LinkML's `gen-erdiagram` and `gen-mermaid-class-diagram` from the `uv.lock`-pinned
   `tools/ontology` environment, failing on stale diagrams (e.g. committed with `--no-verify`).
4. Every `tests/test_ontology*.py` module runs under unittest discovery in its own Python
   process in the same `tools/ontology` environment, releasing memory between modules.
   This includes full-original-input/roundtrip, root, mapped-element/range-closure,
   native determinism and consumer-boundary checks; existing family/mutation/limitation
   tests remain included. Process boundaries do not bound memory inside a large module.
5. `ontology-schema-lint` runs `scripts/ontology_lint.py` once as an always-run
   manual-stage hook in the locked Python environment. Native `get_yaml_files`
   discovers every physical YAML root under `ontology/schema`, including the aggregate
   and unimported modules, with native suffix/dotfile/config-file inclusion rules.
   Exactly two worker processes use native `Linter.lint(path, fix=False)` with the
   unchanged `.linkmllint.yaml` recommended/naming policy, default metamodel validation
   and fresh root-specific views. Only scheduling changes; no merged-view/custom-rule
   cache replaces module-local import, recommended-metadata or PV-naming checks.
   Native formatters retain diagnostics; scheduled/completed root lines expose coverage.
   Errors exit2, otherwise warnings exit1, otherwise0. Empty/duplicate discovery,
   worker exceptions/crashes and missing/mismatched results fail closed. Ordinary native
   findings do not skip remaining roots. One unchanged **330s total** external timeout
   includes startup, scheduling, reporting and worker shutdown—not330s per root.
   `tests/test_ontology_lint.py` compares complete native sequential/parallel diagnostic
   Counters on tiny fixtures and checks discovery, zero-diagnostic admission, two-worker
   scheduling and failure propagation. This is not a whole-directory performance pass.

Task9's [scoped proof commands](ontology/phase-1-coverage.md#standalone-checks) retain
finite child/caller budgets for lint, focused two-raw-copy/full-output determinism and
the boundary check. The covering ontology checks use the current per-module process
route, with no overall suite cutoff; the old monolithic diagnostic is not that route.
They require a separately selected safe execution route while the host OOM/guardian-drain
boundary is unresolved. Actual Quality run45632372531 failed on completion checks,
sequential lint diagnostics/timeout and outer generated-UID dirt. Focused corrections
and tiny fixture equivalence do not close the corrected-tree full-directory,
full-schema/determinism/shared-Quality or independent CI gates.

The first two use the same `flake.lock`-pinned Godot, gdtoolkit and pre-commit packages.
`flake.nix` additionally pins gdmetrics-g4 v1.6.1 by source commit and content hash,
exposed only in the development shell as `GDMETRICS_G4`.
Nothing installs into the game's runtime. Tests use a temporary `PIXLND_TEST_DIR`
and the boot uses an explicit scratch save; your normal save is untouched.
Godot deadlines are `3 × ceil(1.25 × longest measured duration in the timeout group)`:
the factor of three retains the existing tripled margin; the ordinary-group measurement
refresh below does not change this formula.
The local pre-push calibration at `f383ef1` measured all 62 Godot invocations with
local deadlines disabled; by owner selection, CI execution times are not included yet.

| Timeout group | Slowest local invocation | Measured | Deadline |
|---|---|---:|---:|
| Ordinary validation/tests, including fixed-1000-FPS map | `ontology/test_required_inputs.gd` | 457.701s | 1719s |
| Both long capsule traversals | `game/world/test_local_frame_routes.gd` | 336.189s | 1263s |
| Headless main-scene boot | `--quit` | 3.072s | 12s |

On 20 November 2026, the unchanged full 1687-case `ontology/test_required_inputs.gd`
completed with zero failures in 457.701 seconds of Godot wall time. Refreshing only the
ordinary group's old 180.824s/681s basis gives `3 × ceil(1.25 × 457.701) = 1719s`.
The 501.032956208-second owned duration includes Nix/setup and is not the Godot measurement.
Other group measurements remain historical; this does not remeasure every current invocation
or include CI times. The diagnostic is not a normal full-gate pass. Measurement evidence:
`publication-20261120/required-input-diagnostic-2/` in the managed Task6 evidence root.
`tests/test_quality_deadlines.py`, invoked by the runner regressions, checks this calibration
against the three ordinary allocations and preserves the special and boot limits.

Cognitive analysis also uses the ordinary 1719-second deadline; it was not part of
that earlier calibration. These limits apply separately to each invocation, locally and in CI.
There is no local suite-wide cutoff. The live-logging fixture waits for the child to start
before checking whether output is visible while it is held. The CI workflow sets no
custom job deadline; the hosted runner's own limit still applies. Fixture handshakes
and cleanup checks retain their liveness bounds.
Nonzero exits, timeouts, `SCRIPT ERROR`, engine `ERROR` and `ontology INVALID`
output all fail the gate, including when Godot exits zero.

## Scope and limits

`gdformat --check` enforces the pinned formatter's default layout without changing
files during hooks or CI. `gdformatrc` explicitly enables parse-tree, comment and
formatting-stability safety checks. Apply formatting locally with:

```sh
nix develop --no-update-lock-file -c gdformat game ontology tests/ontology scripts
```

### File and function size

`scripts/check_sizes.py` uses the pinned gdtoolkit syntax tree to enforce hard
physical-line caps across every `.gd` file in `game/`, `ontology/`, `tests/ontology/` and `scripts/`,
including tests, hidden paths and symlinked sources:

| Metric | Maximum |
|---|---:|
| File length | 600 lines |
| Function or method length | 100 lines |

Files count all lines, including blanks and comments. Function spans run from the
declaration through the last syntax statement, including internal blank/comment
lines, but not following separators or trailing comments. Multiline expressions
include their closing delimiters. Static and inner-class methods, property getters/
setters, abstract declarations and lambdas use the same cap. A file of 600 lines or
function of 100 lines passes; 601/101 fails with its location and measured length.
There are no baselines or inline-lint exemptions; existing violations block the gate.
No new package is required.

### Python and Bash limits

`scripts/check_python_bash.py` applies the same hard caps to every `.py` and `.sh` file under
`scripts/`, `tests/`, `skills/`, `monitors/` and `tools/` (symlinks followed, `.venv` pruned):
600 lines per file, 100 lines per function, cognitive complexity 15 per function. 600/100/15
passes; 601/101/16 fails with the file, line, function and measured value. There is no baseline
or inline exemption. Python is parsed with `ast`; Bash with `shfmt -ln bash --to-json`, which
`flake.nix` adds to the development shell. A file that does not parse fails.

Function length runs from the declaration (decorators excluded) through the last statement.
Module-level and top-level shell code is not scored. Each nested function is scored on its own
and not added to its parent. Cognitive rules (our reading of Sonar's):

| Construct | Increment |
|---|---|
| `if`, loops (`for`, `while`, `until`), `match`/`case`, `except`, ternary | +1 plus nesting; body one level deeper |
| `elif`, `else` | +1, no nesting penalty |
| run of the same `and`/`or` (`&&`/`||`) | +1 per run |
| lambda | 0; body one level deeper |
| `with`, `try` body, comprehensions, pipes, subshells, blocks, recursion | 0 |

### Cognitive complexity

`scripts/check_complexity.gd` enforces a **maximum per-function C-COG of 15** using
[gdmetrics-g4](https://github.com/JaponBaligi/gdmetrics-g4/tree/v1.6.1)'s native tokenizer,
control-flow detector and cognitive-complexity calculator. A score of 15 passes;
16 or more fails, with the file, line, function and score printed. This is gdmetrics'
C-COG metric, not cyclomatic complexity or an interchangeable Sonar score.

Every `.gd` file under `game/`, `ontology/` and `tests/ontology/`, including tests, is analyzed in a
temporary project without game autoloads or normal saves. A complete `find` manifest
includes hidden paths and names containing `..`, which native discovery skips.
No result cache, baseline or default directory exclusion exempts existing code. Empty discovery
and analyzer errors fail the gate. One owner-approved test-only deferral is described below;
all unflagged functions and all other identities still fail above 15. Over-limit existing methods therefore block the
gate until separately refactored; installing the check does not establish a green
repository.

### One owner-approved pending test deferral

Only `game/entities/test_android_controls.gd::_competing_request` may carry the exact root-level
comment `# @cognitive-defer arrival-resource-recheck`, immediately before its declaration.
The checker still calculates and visibly reports its actual score as `DEFERRED`, with a deferred
count and `docs/HANDOFF.md` reference. Reducing this one cohesive arrival-resource case to 15 is
pending, not completed; its original scenarios and independent stamina expectations 0 / 75 remain.
Test equivalence follows the real Player / `Abilities.busy() -> bool` interface; production
behavior and native-error ownership are not relaxed.

Unknown, malformed, duplicate, misplaced, wrong-identity, nested, missing-callable and stale
(15-or-less) flags fail. Marker text inside string literals is not an annotation. Without the
flag even this exact function fails above 15. No whole-file/run/production exemption, CLI or
environment bypass exists. Size 600/100, lint, formatting, discovery, analyzer errors, runtime
checks and deadlines remain independent. `tests/test_cognitive_defer.sh`, also called by the
runner regressions, covers these boundaries. The pending HANDOFF task requires removing both
flag and narrow exception after the deferred refactor is verified. A passing final gate therefore
uses this disclosed single-exception policy, not unconditional native-15 compliance.

The adapter supplies only leading whitespace to the native function-boundary detector:
v1.6.1 otherwise mistakes inline spaces for dedents in class methods. Each detected
function is scored separately so repeated method names cannot overwrite one another.
The native control-flow nodes and C-COG formula are unchanged.

`gdlintrc` still defers naming/design style cleanup; hard sizes are enforced by
`check_sizes.py` rather than gdlint's suppressible file-size rule. Syntax and the
remaining lint checks are enforced; one existing side-effectful conditional test
assertion has a scoped gdtoolkit false-positive suppression. These checks do not
establish full ontology consistency or resolve the native collision issue retained
in `docs/HANDOFF.md`.

Run pushes from the checked-out branch with the intended changes committed:
pre-commit checks the local checkout/index, not an isolated archive of arbitrary
pushed refs. CI checks its own checkout (the pushed commit, or PR merge commit).
A hook is a convenience, not a security boundary; Git permits bypassing it.

The **Quality** GitHub Actions workflow runs on pushes and pull requests. To prevent
merging after a bypass or failure, require its `quality` job in GitHub branch
protection/rulesets. This setup does not change remote rulesets or the existing
independent release workflow. Windowed visual checks, exports and host-dependent
NVIDIA launcher checks remain separate.
