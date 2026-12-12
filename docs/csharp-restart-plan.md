# C# restart requirements and implementation plan

**Goal:** a playable ontology-based 3-D voxel cooperative RPG expedition, durable saves,
and independently runnable Windows/Linux desktop distributions.

**Architecture:** generate the entire canonical schema into a pure C# assembly first.
The new Godot .NET project consumes admitted generated types; a dedicated server owns
simulation and persistence, including in solo/Host play. Preserve the legacy project.

**Tech stack:** [selected toolchain and mapping](decisions/engine-choice.md);
[canonical expedition](../ontology/domain/expedition.md); [existing encounter contract](../ontology/domain/encounter-contracts.md).
This is a requirements/acceptance plan, not a passing-game receipt. The
[whole-schema generator and assembly](../tools/csharp/README.md) and
[typed source admission](csharp-domain-admission.md) are implemented and have focused
receipts and independent M0 source/model verification is accepted. The
[managed simulation](../csharp/README.md) now has pure gameplay checks; native, storage,
network and export milestones remain unaccepted.

## Global constraints

- Root schema: `ontology/schema/pixlnd.yaml`, full imports; no class-family whitelist.
- Canonical IDs, source qualifications and hybrid exclusions survive unchanged.
- Whole-domain generation/compile/coverage admission precedes writing gameplay.
- New project `csharp/Game/project.godot`; old `game/`, root project and all old saves remain.
- No sibling edits, global installs, firewall changes, pushes, releases or nested agents.
- No unsafe legacy full gate, mutation batch, expensive retry, cleanup of old gate evidence,
  or inference that a free lock proves old processes drained.
- Run expensive checks serially in bounded cgroups with zero swap; retain actual failures.
  A memory/time limit is a blocker for that check, never permission to increase it silently.
- Test-first per unit: negative/failing check, minimal change, green check, independent review.
  No commits during this assignment; later commits require explicit safe hook handling.
- Gameplay numbers/config live in ontology, not duplicated in C# or this plan. Unknown
  historical source facts are not guessed and do not prevent implementing precise hybrid rules.

## Requirements trace

All rows retain **pending end-to-end acceptance**. R-DOM/R-VAL now have focused model,
source-admission and wire/graph receipts, and independent M0 source/model verification is accepted.
Existing GDScript receipts are not C# proof.

| ID | Requirement and canonical inputs | Exact proposed implementation / evidence paths | Acceptance |
|---|---|---|---|
| R-DOM | WHOLE domain, including design: `schema/pixlnd.yaml` and all imports, `instances/*.json`; §5 | `tools/csharp/`, `scripts/generate_csharp.sh`, `csharp/Domain/Generated/`, `csharp/Domain/Generated/domain-manifest.json`, `tests/csharp/test_codegen.py` | Set equality of schema class/enum/induced-slot coverage and manifest, deterministic regeneration, complete compile; all source files bind/unbind losslessly. No raw-copy fallback. |
| R-VAL | Required inputs, provenance, references, conditional payloads, distinct definition/runtime/save boundaries: §5 | `csharp/Domain/{Catalog,DomainJson,Validation}.cs`, `csharp/Checks/{DomainChecks,SaveChecks}.cs` | Missing whole catalogs/design, malformed entries, unresolved IDs, wrong branch/cardinality, illegal equipment and invalid saves produce accumulated located errors/nonzero exit. Earlier errors never disappear. |
| R-WORLD | `gen-world/climate/terrain/settlement/spawns`, world bounds, exact-one village, `design.terrain/climate/names/settlement/spawns` | `csharp/Game/World/{WorldGenerator,VoxelMesher,WorldView}.cs`; `csharp/Checks/WorldChecks.cs`; `csharp/Game/Tests/WorldSceneChecks.cs` | Seeded sparse generation, multiple visited lands, shared mutable identity independent of seed, RGB voxel terrain/solid faces, native collision, streaming and all-axis outer boundary. No node per voxel, no full-world allocation, no guaranteed connecting road. |
| R-HERO | Race/class/spec/appearance, D13 movement, climbing runtime, death; `design.movement/camera/combat.death` | `csharp/Game/Entities/{PlayerBody,PlayerView,OrbitCamera}.cs`; `csharp/Game/Tests/PlayerSceneChecks.cs` | Creation supports all eight playable races and four classes; default spec index 0. Real third-person movement/jump/swim/climb, visible voxel body/weapon, death/respawn, preserved possessions; no debug teleport as normal progression. |
| R-FIGHT | §3.2 AI + §3.3; `design.combat/movesets/abilities/resources/special-attack/defence/status-effects/creature-roles/feel` | `csharp/Domain/Combat/`; `csharp/Game/Combat/`; `csharp/Checks/CombatChecks.cs`; `csharp/Game/Tests/CombatSceneChecks.cs` | Actual melee/projectile/mage enemies and all class/spec runtime entries; costs, cooldowns, directional Cyclone, DOT schedules, Resistance order, block exhaustion, dodge, threat/taunt/return and visible warnings/feedback. Native damage, not scripted success messages. |
| R-SITES | Six-site geometry/population/special/trap/prop/reward contracts; `design.initial-encounters` | `csharp/Domain/Missions/`; `csharp/Game/Missions/`; `csharp/Checks/EncounterChecks.cs`; `csharp/Game/Tests/EncounterSceneChecks.cs` | Per generated land: one ruins + one camp + four rescues, 46 skeletons including seven bosses and four captives; fixed roles/locations; required geography failure fails atomically; optional guidance can fail without blocking gameplay. |
| R-LOOP | Item power, loot, equipment, XP, skill tree, vendors, inn, rescue ceilings; `design.loot/prices/progression/skill-point/starting-inventory/settlement/gear-hp`, stats/materials/slots | `csharp/Domain/{Items,Progression}/`; `csharp/Game/UI/{InventoryPanel,SkillPanel,ShopPanel}.cs`; `csharp/Checks/ProgressionChecks.cs` | Kill→shared pickup→XP/level→skill spend→legal equip changes actual play; power conversion precedes spread; rejection is atomic; buy/sell/respec/recovery and once-only mission/boss rewards work. |
| R-COOP | §3.7 authority, configurable default-four dedicated server, IP/DNS, PvP default off, consent lifecycle | `csharp/Game/Meta/{ServerSession,ClientSession,SessionProtocol}.cs`; `tests/csharp/run_coop.sh`; `csharp/Game/Tests/CoopScenario.cs` | Separate server + two independent clients; join/late join/separate/reunite/disconnect/reconnect; shared enemies/stock/clock, one pickup winner, no client money/hit/position injection, capacity/version/data mismatch diagnostics; no friendly damage with PvP off. |
| R-SAVE | §3.7 portable vs character/world vs shared ownership; current saves and logical claims | `ontology/schema/save-expedition*.yaml` imported by root; `csharp/Domain/Meta/{SaveStore,SaveValidation}.cs`; `csharp/Checks/SaveChecks.cs` | Multihero atomic cold roundtrip, >2^31 and >2^53 exact integers where admitted, invalid-import original-byte protection, no shutdown catch-up, occupied-midnight deferral, survivor threat/state retained, independent same-seed histories. |
| R-UX | Canonical controls/profile, HUD/panels/map/debug overlay; `keybinds.json#hybrid`, `ui.json`, `audio.json`, `design.feel` | `csharp/Game/Meta/InputAdapter.cs`; `csharp/Game/UI/{MainMenu,Hud,SessionPanel}.cs`; `csharp/Game/Tests/InputSceneChecks.cs` | Create/Solo/Host/Join, endpoint/errors, own/party state, resource bars/XP/coins/hotbar/target feedback, explicit item operations, live panels, tutorial/help, lossless focus handling; two-player windowed capture includes actual HUD. |
| R-GATE | Replace GDScript-only gates for restart, retain applicable schema/Python/shell checks | `global.json`, `.editorconfig`, `csharp/Directory.Build.props`, `scripts/check_csharp.sh`, `.pre-commit-config.yaml`, `.github/workflows/{quality,csharp}.yml`, `flake.nix`, `docs/quality-checks.md` | Locked restore, formatting/analyzers with warnings-as-errors, generated drift, data validation, pure/native/network tests. No active default C# entry point invokes the legacy full gate. No unsafe existing suite replay disguised as cutover. |
| R-DIST | Windows/Linux x86-64 self-contained desktop/server artifacts | `csharp/Game/export_presets.cfg`; `scripts/export_csharp.sh`; `.github/workflows/csharp.yml`; `docs/csharp-playing.md`; `build/csharp/` | Matching Mono editor/templates, complete archives/checksums/manifests, clean extraction and native boots on both OSes without SDK; two-player expedition and cold saves from packaged binaries. No publish/upload to a release. |

## Domain-first precision and alignment

The selected schema/data alignment is now authored. The rows retain their canonical
contracts; [M0 coverage](csharp-domain-admission.md) distinguishes checked inputs from
still-unimplemented runtime behavior.

| Behavior/dependency | Exact rule/config owner | Timing/edges/units | Current drift | Acceptance | Verdict |
|---|---|---|---|---|---|
| Existing expedition | `ontology/domain/encounter-contracts.md`, `instances/generators.json#design.initial-encounters` and named schema children | Blocks/seconds/tier indices; closed occupancy; completion before refresh; no offline time | Complete authored inputs, no C# consumer | R-SITES, R-COOP, R-SAVE | Design ready; implementation absent |
| Basic climbing | `3_Classes.md#skill-tree-a`; `controls.md#climb`; `design.movement.climb` | 3 blocks/s, reach 0.75 beyond capsule, abs normal Y≤0.3; attached drain `20/(1+0.05*points)`/s, ×0.25 after Spikes; stun/death/exhaustion/detach ends synchronously | Schema/data aligned; no movement consumer | Surface/boundary/stamina partitions, zero/5/20 points, Spikes order, ordinary jumping vs no wall flip | Schema/data aligned; runtime pending |
| Desktop contextual routing | `controller-profiles.md#desktop-expedition-routing`; unchanged `keybinds.json#hybrid` | One E outcome: shop-close → NPC → pickup → detach → grab; nearest then stable-ID ties; modal/focus cancel charge without release-to-fire | Source metadata aligned; no C# adapter | Competing E targets, live UI damage, focus-loss-held-key/charge cancellation | Metadata aligned; adapter pending |
| Inn consent | `3_Classes.md#game-clock` | Explicit unanimous proposal; membership changes/refusal/cancel reject without fee; recheck hours/funds at commit | Typed proposal and separate sleep config authored; no transaction runtime | Two accept, refusal, newcomer, disconnect, insufficient coins at commit | Wire/config aligned; runtime pending |
| Deposit source integrity | `3_Classes.md#deposit`; current `world-catalog*.yaml`, `structured-world-resource*.yaml`, `scripts/ontology_bind.py` | Yield 1–3 existing ingredient OR material; sandstone remains material | Ingredient-or-material range aligned; exception removed and focused negatives pass | Sandstone accepted as material; unknown target, wrong resource kind and bad quantity reject; remove exception only after verified alignment | Source admission checked |
| Multihero persistence | `3_Classes.md#save-data`, existing `save-*` plus logical player/claims/world-state declarations | Portable progress vs per-world positions/unlocks/lore vs shared improvements; no transient player HP/status/cooldowns | Legacy single-hero envelope preserved; separate restart roots authored and wire/graph checked | Generated restart wire shapes, two heroes, independent world IDs, cold-save/original protection | Wire/graph checked; storage lifecycle pending |
| Runtime load admission | §5 required-input/design tables | Accumulated errors, no silent default/copy/skip; generation≠validation | Typed source admission and selected predicates implemented; runtime constraints remain separate | Whole-directory source roundtrips and fail-closed negatives; explicit active constraint coverage | M0 independently verified; runtime constraints remain separate |

### New save wire seam

Preserve `save-data` v1 and its legacy files. Add `save-expedition.yaml` with
`expedition-checkpoint` (format version 1, checkpoint ID, `world-state`, list of resident
`portable-character-save` records, shared exploration and per-character-world records).
`portable-character-save` composes `character-state` with race/name/gender/appearance,
known recipes, acquired key items, artifacts and pet state/progression; it does not duplicate
the inventory/XP wire structures. Declare separate personal-world travel/lore/claim records
using the existing logical associations' meanings and existing position record. Require
unique hero IDs and matching world/hero/source references; reject partial graphs.
Use dedicated wire classes for required missing lifecycle fields, not free-form JSON.
Add restart protocol state declarations under `session-expedition.yaml` for intents,
acknowledgements, snapshots and inn proposals; preserve historical `network-alpha` inertness.
Complete these authored roots and regenerate the whole closure for final M0 admission.
M0 source/model verification is accepted; later runtime/storage gates remain separate. No transient player
combat state becomes portable merely to make a snapshot serializer convenient.

## Checkbox execution plan

Each unit starts red, implements the smallest compliant behavior, passes its named checks,
and receives independent spec/quality review before its dependent unit begins.
M0 interfaces documented in [tools/csharp](../tools/csharp/README.md) exist; broader
gameplay/storage/export interfaces below remain planned, not availability claims.

### M0 — Whole typed domain; hard gameplay barrier (R-DOM, R-VAL)

Whole-schema generation, typed source admission and focused wire/graph checks are
implemented and independently verified; [coverage and caller interfaces](csharp-domain-admission.md)
distinguish M0 from later runtime/lifecycle obligations. The corrected independent drift
check retained actual waiter exit 0 with all 745 types and an unchanged manifest. Earlier
failed/missing-exit attempts remain retained, not retroactively passed. See [HANDOFF](HANDOFF.md)
for the evidence and current later-stage continuation.

- [x] Add failing `tests/csharp/test_codegen.py` checks for hyphenated names, inherited slots,
  case-insensitive collisions, enum labels, unions, numeric widths and full class/enum set equality.
  Include literal integer witnesses 2147483648, 4294967295, 9007199254740993 and admitted int64 limits.
- [x] Align the precision rows above in canonical YAML/data first. Keep modules ≤150 lines;
  update current-rule tests and remove only the now-resolved sandstone exception.
- [x] Pin the read-only generator revision in `tools/csharp/`; create its project-local locked
  tool environment from a scratch `git archive` of the exact sibling revision (never run a
  sync/install inside the sibling). Record archive/source hashes; provide the same immutable
  source to artifact-only CI without depending on an absolute home-directory path.
- [x] Implement the narrow generator subclass/manifest and `scripts/generate_csharp.sh`.
  Generate into a fresh sibling temporary output; validate manifest and compile before
  replacing only `csharp/Domain/Generated/`. `--check` compares read-only, including stale files.
- [x] Add pure `Pixlnd.Domain.csproj` and BCL executable `Pixlnd.Checks.csproj`; generate and
  compile EVERY class/enum, including design, save, reference-only and relationship classes.
- [x] Add generated source/JSON metadata and typed binding/admission. Assert all 41 current
  raw source files survive raw→bound→generated model→bound→raw recursive equality; no
  reference expansion, stringification of unions, lost keys, null/absence conflation or float integers.
- [x] Add missing-catalog/design, wrong union/enum/shape, unresolved-reference and semantic
  negatives. Validate original data and generated objects at their distinct boundaries.
- [x] Record the passing full-domain manifest, generated diff, compiler output and checks.
  Qualify the final drift exit and pass independent review. This M0 writing barrier is
  satisfied; later native/storage/network/platform acceptance is not implied.

### M1 — Native solo expedition (R-WORLD, R-HERO, R-FIGHT, R-SITES, R-LOOP, R-UX)

The [new Godot .NET project](../csharp/Game/README.md) has focused native world,
negative-coordinate ocean, controller/creation and wall/combat/reward fixture checks,
including actual windowed captures. Those explicitly selected fixtures remain unsaved.
Normal play now uses a snapshot-only client with dedicated Solo/Host/Join launching,
private world-bound reconnect profiles and native save/error status. Independent native review, full fresh-player six-site
route and remaining presentation/control breadth are still required; no whole M1 checkbox
or downstream multiplayer/storage/distribution acceptance follows from those fixtures.

- [x] Write literal formula/input tests first (`WorldChecks`, `CombatChecks`, `ProgressionChecks`,
  `EncounterChecks`): power(1/10/100/1981)=1/32/84/100; 100 magical vs R30 gives70 before block;
  independent DOT ticks; distinct threat pairs; exact six-site counts; occupied reset deferral.
- [ ] Build only the new .NET Godot project and real native failing test scenes. Create voxel
  face-mesh terrain, land/zone streaming, protected village and seeded sites. Two adjacent
  voxels expose ten faces, no seam faces on chunk borders; test real camera/capsule collision.
- [ ] Implement configured movement/camera/climbing, visible original voxel heroes/enemies,
  real attacks/projectiles/defences/AI and complete encounter lifecycle. No old `.gd` dependencies,
  copied GDScript implementations, flat arena substitution or faked encounter completions.
- [ ] Implement native creation/HUD/help and inventory/skills/services with actual legal-state
  transactions; test wrong-class/above-power/2H conflicts leave bytes/resources unchanged.
- [ ] Run native seed26879 + ocean fallback + world-edge checks. Complete a fresh solo route
  without debug rewards/teleports; inspect windowed terrain, actors, combat and HUD captures.
  Native import errors/abort/timeout block the unit; do not suppress/retry the parked engine bug.

### M2 — Authoritative friends co-op (R-COOP; M0 still prerequisite)

The [dedicated mode and real client transport](../csharp/Game/README.md#dedicated-authority-and-client-transport)
now wire ENet, server-native peer-local physics and the atomic store. Focused Linux loopback
checks cover independent clients, movement/progress, admission/session/replay/capacity,
live reconnect and cross-process same-world resume. Interactive UI/view binding now has
focused Linux live/cold viewport checks. Complete cooperative combat/contention/inn
scenarios, human usability, secured public networking and native Windows acceptance
remain pending; these checks do not complete the M2 rows below.

- [ ] First add protocol validation/spoof/replay/capacity negatives and a failing separate-process
  two-client scenario; use loopback only in tests, owned temporary ports/save directories.
- [ ] Implement dedicated server, Solo/Host launcher and Join by IP/DNS. The same authoritative
  rules own movement, resources, hits, drops, vendor stock and progression; local host gets no bypass.
- [ ] Use per-session IDs/sequences and server-bound hero credentials; reject spoofed actor IDs,
  replayed transactions, nonfinite/out-of-bounds inputs and version/ontology mismatch before mutation.
  Never enable Godot RPC object deserialization. Give errors without logging secrets.
- [ ] Verify two independent peers fighting one mob, simultaneous pickup/buy with one winner,
  party-band spawning without survivor rescale, late join state, separated players, reconnect
  threat retention and unanimous inn proposal cancellation/commit.
- [ ] Inspect a windowed two-player expedition with real separate viewports/processes. Synthetic
  clients are regression evidence, not proof of WAN NAT traversal or human usability.

### M3 — Durable portable and shared state (R-SAVE)

The [managed checkpoint-store API](../csharp/README.md#atomic-checkpoint-and-portable-transfer-api)
now supplies exclusive new-root locking, validated atomic current/previous checkpoints,
explicit committed portable export/import and focused Linux cold-process/fault/original-byte
checks. Dedicated server integration now commits transaction/reward/lifecycle progress and
supplies capability-bound reconnect plus last-commit/pending/error transport status. Normal
interactive play consumes it and stores private endpoint/world/hero reconnect records;
explicit native preview fixtures remain unsaved. Independent store/server/frontend review,
full credential recovery/Windows UX and native Windows cold storage remain unaccepted;
focused Linux checks do not complete M3.

- [ ] First add cold-process roundtrip tests, concurrent-save rejection and fault points before
  write/flush/replace. Invalid import/checkpoint must leave original bytes and last-good state intact.
- [ ] Implement new isolated save directory, single-writer atomic checkpoint, explicit portable
  import/export, resident-hero reconnect binding and save-status/error UI. Commit shared reward
  receipt and recipient inventory in the same checkpoint; never reissue on reload.
- [ ] Persist both heroes, positions/respawns, saved geography/incarnations/threat, purchases,
  pending rewards, rescue progress, clock and future approved portable/world records when present.
  Preserve strict current-rule rejection and no offline progression; do not migrate old saves.
- [ ] Cold-restart server, reconnect both clients, verify exact progression/state; clear a rescue,
  restart, check no duplicate rewards or guards, then cross midnight occupied/unoccupied.
  Compare independent same-seed worlds and portable transfer without equipment weakening.

### M4 — C# gates and desktop delivery (R-GATE, R-DIST)

Default source launcher, locked C# shell, strict format/build and serial C# gate/hook/CI
manifest are now implemented; see [quality checks](quality-checks.md). Focused receipts
include actual formatter/test/data-validation rejection probes, whole-domain drift,
schema/source admission, managed store and native world. The full co-op cold-phase
reconnect assertion and bounded shared directory-lint timeout block complete gate
acceptance; the remaining native/frontend groups and independent review are not waived.
Canonical diagrams are regenerated with the pinned native renderer; post-timeout read-only
drift remains unrun. Self-contained Windows/Linux candidate archives, pinned matching
.NET templates, per-export locked restore and a manual artifact-only CI now exist.
Both archives pass extraction/payload hashing; extracted Linux authority and profile
checks pass. Release stdout readiness now flushes correctly. Linux windowed vendor
interaction and native Windows/no-SDK-machine acceptance remain pending/blocked;
see HANDOFF and `docs/csharp-playing.md`. No distribution/publication acceptance or
whole M4 checkbox is completed.

- [ ] Add a test proving new default checks never dispatch the old full gate or `.gd` test scripts.
  Introduce C# dev shell/pins, format/analyzers, strict logs and bounded serial check entry point.
  Retain legacy tooling separately; don't delete old gameplay/check evidence.
- [ ] Create Mono Windows/Linux presets and artifact-only CI jobs with exact editor/template/SDK
  versions, lock files and download hashes. Zip/tar the entire self-contained output directories.
  Disable automatic legacy release/tag-push behavior for this restart; no publication is authorized.
- [ ] Test archives for the executable, data, .NET assemblies/runtime, README and checksums;
  extract and run on clean native Linux AND Windows runners without an SDK. Headless boot alone
  is not graphics/input acceptance. Exercise server+clients and cold saves from those binaries.
- [ ] Make `nix run .`/normal docs select the C# project; retain explicit legacy instructions and
  original root project. Record source/schema/generator/build hashes and native test receipts.
- [ ] Independent acceptance review covers actual diffs, full model barrier, playable loop,
  multiplayer authority, save-original protection, both distributions and actual captures.
  Report missing platform/native evidence as BLOCKED, never as a successful build substitute.

## Planned command interfaces

Generation and the focused checks in [tools/csharp](../tools/csharp/README.md) now exist;
the broader solution/game/export interfaces below remain planned.
Run from the repository root in the project-local C# shell, with `LD_LIBRARY_PATH` removed
from engine processes. Never invoke `scripts/quality_gate.sh`, `scripts/gate.sh start`,
`pre-commit run --all-files` or the legacy entire LinkML suite on this host.
Use a fresh absolute `$PIXLND_TEST_DIR` and explicit `--save-dir` for every test.

```sh
# M0; the wrapper verifies the sibling revision and uses an isolated locked tool environment.
PIXLND_CSHARP_GENERATOR=/home/theta/repos/linkml-csharp bash scripts/generate_csharp.sh
PIXLND_CSHARP_GENERATOR=/home/theta/repos/linkml-csharp bash scripts/generate_csharp.sh --check
# Required wrapper payload (not the incompatible stock CLI):
# uv run --locked --project tools/csharp python tools/csharp/generate.py \
#   ontology/schema/pixlnd.yaml -d csharp/Domain/Generated --namespace Pixlnd.Domain.Generated

dotnet restore csharp/Pixlnd.sln --locked-mode --disable-parallel
dotnet build csharp/Pixlnd.sln --no-restore -m:1 /nodeReuse:false -warnaserror
dotnet format csharp/Pixlnd.sln --no-restore --verify-no-changes
dotnet run --no-build --project csharp/Checks/Pixlnd.Checks.csproj -- domain
dotnet run --no-build --project csharp/Checks/Pixlnd.Checks.csproj -- saves
# Native CLI cases are implemented by TestRunner; they must quit nonzero on any assertion/error.
godot-mono --path csharp/Game --headless -- --test=world --save-dir="$PIXLND_TEST_DIR/world"
godot-mono --path csharp/Game --headless -- --test=combat --save-dir="$PIXLND_TEST_DIR/combat"
bash tests/csharp/run_coop.sh --output "$PIXLND_TEST_DIR/coop"
bash scripts/check_csharp.sh --output "$PIXLND_TEST_DIR/gate"
bash scripts/export_csharp.sh --target linux-x64 --output build/csharp/linux-x64
bash scripts/export_csharp.sh --target win-x64 --output build/csharp/win-x64
# Export helper uses matching Mono templates, not the current stock release.yml URLs:
godot-mono --path csharp/Game --headless --export-release linux-x64 "$PWD/build/csharp/linux-x64/pixlnd"
godot-mono --path csharp/Game --headless --export-release win-x64 "$PWD/build/csharp/win-x64/pixlnd.exe"
```

Each expensive command above is wrapped, for example, in a uniquely named transient service:

```sh
systemd-run --user --wait --collect --unit="pixlnd-csharp-${RUN_ID:?set unique run id}" \
  --working-directory="$PWD" -p MemoryMax=2G -p MemorySwapMax=0 \
  -p TasksMax=128 -p RuntimeMaxSec=180 -p TimeoutStopSec=5 -p KillMode=control-group \
  env -u LD_LIBRARY_PATH timeout -k 5 170 bash scripts/check_csharp.sh --group domain \
  --output "${PIXLND_TEST_DIR:?set isolated absolute scratch directory}/domain"
```

Generation/compile/pure groups each get at most 2 GiB and 180 s; the owned server+two-client
native scenario gets one aggregate 3 GiB/240 s group, not 3 GiB per child. Exports get one
2 GiB/240 s group each. Check the host's available memory before each group; never run groups
concurrently. Capture command, exit, peak cgroup memory, child completion and logs. A killed
service is a failed check; preserve evidence and stop. No local full-suite green claim follows.

## Hybrid coverage

The accepted-first milestone is the six-site expedition **plus** R-DOM/VAL/COOP/SAVE/GATE/DIST,
not the whole approved hybrid. A single demonstrated camp does not excuse missing the other
five generated sites. None of the following approved launch systems becomes historical,
removed or automatically complete because the first milestone works:

| Approved system / source | First expedition relationship | Remaining final-hybrid evidence |
|---|---|---|
| Four classes/eight specs, weapons, skills, defence/DOT/AI | All configured class/spec runtimes in R-FIGHT; creation begins at spec0 | Trainer specialization changes and broader native ability fidelity where existing slices approximate it; explicit per-runtime acceptance inventory |
| Pets/taming/hydration/riding; `pet`, `pet-food`, traversal gates | Definitions fully generated/admitted; no unearned mount granted | Acquisition, one-active-pet, per-dog variant, food/rideability, training+Reins, pet progression across worlds; unresolved numeric tuning must be selected canonically before code |
| Glider/boat/Spikes/other keys; `key-item`, `skill-tree` | Basic climbing selected now; advanced gates retained | Lawful key routes, vendor purchases, single-special-slot equip, skills, costs, native traversal and current-stat artifacts; no invented infinite stamina |
| Crafting/refining/formulas/books/customization/leftovers/adaptation | All models/data admitted; initial sites only carry spirits | Full recipe/output identity/quantity/source contracts, learning/power/duplicate behavior, stations and material/placed-cube/spirit restrictions; source HOLD quantities remain unresolved, not guessed |
| Artifacts, one-time book sources, lore/realms | Initial six sites explicitly have no permanent sources | Dedicated placement/solvability contracts; 1–3 artifacts/land, logarithmic recalculation, personal per-world claims, portable records, lore revelation; no false six-site full-land completion |
| Portals/shrines/flight masters, exploration/travel | World identity/ownership retained; boundary overview unchanged | Acquisition/activation, character-world unlocks, shared exploration not personal travel knowledge, lawful destinations and native travel; no automatic full-map expansion |
| Arenas, factions/events, broader dungeons/POIs/hazards | Models/data generated; first families only at M1 | Explicit family-specific placement/objective/reward/reset and native tests; approved hybrid flags are not permission to enable every historical alternative |
| Final terrain/settlement/UI breadth | Actual voxel mesher/settlement/services at M1 | Caves/overhangs/rivers, district/interior/schedule scope, broader presentation and access checks; existing retained debt is not C# acceptance |
| Android profile, gamepad, macOS | Existing definitions preserved | Desktop request requires Windows/Linux only; no Android hardware/macOS build claim, no invented gamepad mapping |
| X/cut, Ω-only, Steam backend/original engine/protocol | Whole-domain representation only | Not selected launch runtime; no implementation obligation implied by generation |
| Regional power loss, regional inventory/plus/worn travel mechanics | Permanently excluded | Must remain absent, not a future feature |

Keep this matrix current with named tests/artifacts and unmet requirements as the team proceeds.
Use **"expedition milestone verified"** only for demonstrated milestone coverage and
**"full hybrid"** only when all approved launch-system requirements have their own acceptance.
