# TODO — implementation work postponed by shipped slices

## C# restart

Whole typed source admission and independent M0 verification are accepted. Managed
simulation and pure gameplay checks exist; [native integration](../../csharp/Game/README.md)
now has focused world/controller/combat and windowed checks. Independent managed/native
implementation review and a complete earned six-site route remain pending in
[HANDOFF](../HANDOFF.md). Dedicated ENet/store/native-physics integration now has focused
Linux loopback/live/cold-reconnect checks, not complete M1/M2/M3 or desktop distribution acceptance.

- [ ] Execute the [domain-first C# restart plan](../csharp-restart-plan.md): whole typed
  schema generation/admission before gameplay, then native six-site cooperative expedition,
  multihero saves, C# quality checks and complete Windows/Linux distributions. Legacy checked
  boxes below are not C# acceptance. The plan's hybrid-coverage matrix retains approved
  launch systems beyond the first expedition; none is silently removed or marked complete.

Managed restart ceilings (not changes to approved hybrid requirements):
- [ ] Independently review and qualify the snapshot-only Solo/Host/Join frontend, private
  endpoint/world/hero reconnect records and native save/error UI; these now have focused
  Linux windowed live/cold checks, not complete M2/M3 acceptance. Qualify public-network
  transport security/admission and Windows credentials/storage. `RemoteView.UpdateView`'s
  `ponytail:` direct snapshot poses have no interpolation; add it when measured motion quality
  requires it. Complete human LAN, full combat/loot/skill/site route and contention/inn checks.
  Profile streamed JSON admission before raising
  `Storage/AtomicFile.cs`'s `ponytail:` 64 MiB payload ceiling (`save-data` / `expedition-checkpoint`).
  Implement a delivery queue before admitting nonempty undelivered `saved-reward` payloads;
  `Checkpoint.cs` currently fails closed outside its emitted metadata-only pending rewards.
- [ ] Profile `ServerSession.SendSnapshot`'s `ponytail:` full interested-land replication ceiling
  (`multiplayer-mode` / `expedition-session-snapshot`); use deltas when measured bandwidth warrants
  it. Stage `ServerPhysics.Synchronize`'s synchronous peer-region build if measured join stalls
  are unacceptable; keep authority collision complete before admitting actions. Full two-client
  combat/shared pickup/stock/inn/midnight scenarios and human viewports remain acceptance work.
- [ ] Replace `WorldGenerator.NaturalHeight`'s `ponytail:` heightfield ceiling with final
  volumetric caves/overhangs under `gen-terrain`; native heightfield voxel meshing/collision
  exists, not final volumetric terrain.
- [ ] Replace `EnemyAi`'s fallback `ponytail:` direct-steering ceiling for non-native hosts.
  The native adapter supplies capsule-checked local navigation under `ai-behavior` /
  `design.spawns.ai`; replace `NativePhysics.FindPath`'s `ponytail:` 1024-node search ceiling
  with streamed navigation meshes for long labyrinth routes. Verify final boss/door routing.
- [ ] Complete native appearance/head/hair/skin breadth, audio/full feel bundles, advanced
  settlement/art, remaining Tab/lamp/pet/crafting/chat controls, native world-edge/long-travel
  characterization and an earned fresh six-site route under the restart plan. Focused native
  fixture kills/pickup/point spending and viewport captures do not complete these requirements.
- [ ] Complete enemy combo/passive fidelity and non-healing consumables
  (elixirs/beverages/bombs); these are not satisfied by the checked healing channels,
  ambient `gen-spawns`, rolled gear stats or whole-domain admission.

Every slice ships the lazy version and lists here what it skipped. Each line names the ontology
class or generator that governs it (`ontology/domain/index.md`) and, where one exists, the `ponytail:` comment in
code. Pick an item → sync rule (ontology first) → `router`. Not listed: §3 sections no slice has
started yet (see the folder table in `game/README.md`) and the `Ω`/`X` themes in this folder.

Current gameplay rules and remaining uncertainties are indexed in `ontology/domain/index.md §7`.
Unchecked work requires separate implementation authority; Resistance's current rules are recorded
and indexed in §7. Historical A/S descriptions are not automatically hybrid targets. D4 exclusions
(regional gear power loss, `+` items and worn degradation) are not backlog features.

Owner clarification (2026-09-28, validation mapping item 4): the game is undeployed and no player
data exists to migrate. Require current rules directly (`ontology/domain/index.md §0/§5`); data-correction debt
below means replacing checked-in stale definitions when authorized, never migration code,
legacy-read fallbacks or obsolete-format compatibility. Unchecked debt remains separately unauthorized.

**Current attribution items 75–79 (2026-10-10):** Flight Master, free friend-flight UI/contextual
duration, potion movement/sitting-to-eat, shrine/flute and supplier/shop sourcing handled after
independent recording review and parent source/diff/Git/validator/boot acceptance.
Empty pending queue deleted. No new implementation debt or hybrid rule changes; remaining research
and next-scout parent gate: `docs/HANDOFF.md`. No implementation or publication authority.

**Previous attribution checkpoint (2026-10-09):** source items 70–74 recorded and parent-accepted
after independent recording review and source/diff/validator/boot checks.
Map/POI, qualitative pet behavior/riding and crafting-book reports create no new implementation
debt; existing controls, pet gates, crafting/knowledge and persistence rules stand. Empty queue
deleted; remaining source histories stay research. No implementation or publication authority.

**Previous attribution checkpoint (2026-10-09):** source items 57–69 recorded under standing
sourcing-only approval, independently reviewed with no issues and parent-accepted after actual-Git/
source/diff audit and bounded validator/boot checks. All selections handled; then-empty queue deleted.
Canonical: `ontology/domain/index.md §5` / §7; status: `docs/HANDOFF.md`.
Items 1–56 stand; no implementation, controls, labels or live-data changes. Historical utility/
attack-key reports add no slot behavior, Steam skill-tree inference or combat parameters.
Mouse Wheel dodge wording leaves click/scroll unresolved; D13/D23 dodge/zoom stand, no remap debt.
Steam R's broad 30-second report adds no universal-cooldown or remapping debt; individual values
and Assassin exception stand. Two Steam underwater-survival reports add no refill, infinite
survival or movement-mechanic debt; swimming/drowning/climbing/Spikes rules stand.
Steam emote examples and unscoped `/namepet` add no command/chat/naming implementation debt.
Alpha hydration/XP and Steam pet-scaling reports add no progression/persistence/scaling debt;
approved hybrid pet rules stand. Item 63's qualitative Deposit habitats/named unrefined gems add
no mining/refining debt. Item 64's Fist handedness/Dagger pairing attribution adds no equipment
or general-mixing debt; approved equipment model/Wand stand. Item 65's named Wraith reports add
no chase, immunity or pet-behavior debt; hybrid aggro/home-return rules stand. Item 66's Wolf reports
add no habitat/taming/mount debt; null tame-food, cut Apple Pie and F2 stand. Item 67's general
Alpaca-family wording adds no roster/abundance/biome/food debt; dark-Alpaca Desert exclusion stands.
Item 68's individual Snout Beetle habitat/ranged-hostility attribution adds no landscape or combat
debt; existing habitats/role stand and item 39's bug remains prohibited. Item 69's Cotton/Rogue/Loom
attribution adds no station/recipe debt or Linen/Silk inference; item 18's quantities stand.
Remaining histories/quantities stay research. Silk/Spinning Wheel HOLD. No whole-topic completion
or publication authority; closure-delta parent review remains separate. Existing implementation
debt below is unchanged; this batch creates none.

**Historical attribution checkpoint 53–54 (2026-10-05):** 53/54 approved without amendments, recorded,
independently reviewed and parent recording-verified. No unhandled selection or presented unanswered
proposal remains; empty pending queue deleted. Canonical: `ontology/domain/index.md §5` / §7.
Final handoff review and parent gates passed; commit/publication checkpoint: `docs/HANDOFF.md`
(pre-publication snapshot; inspect actual Git/receipts).
Silk/Spinning Wheel quantities stay HOLD, not refusal or new 27/36 ballots; other histories remain
research. No new implementation authority or whole-topic completion.

## World (§3.1, slice 475e72b)
- [x] World/reset item 1 (`ontology/domain/3_Classes.md#world`, `c-world-bounds`, `gen-world`):
  finite 1024×1024-land grid, coordinates −512..511 on each horizontal axis, without wrapping;
  active design scales, selected checker and bounded generation/streaming implemented.
- [x] World/reset item 2 (`ontology/domain/3_Classes.md#world`, `c-world-bounds`): fixed boundary/player overview and shared player travel guard are implemented; headless tests cover player paths/abilities, Teleport cost/cooldown/termination, live simulation and native gameplay-input gating, and desktop plus synthetic Android landscape/safe-area/DPI captures pass. Android hardware-specific rendering/touch acceptance remains unverified. The map deliberately omits terrain, exploration, pan/zoom, markers and map travel (`world_map.gd` ponytail); add a full map only when separately selected. Current player travel is bounded at all altitudes; no flight service exists. Preserve current Teleport costs/cooldowns, turn-back, and no special damage/death/forced teleport.
- [ ] World/reset item 3 (`ontology/domain/3_Classes.md#game-clock`, `c-midnight-reset`): daily return of defeated
  ordinary-dungeon/repeatable-daily enemies including bosses; completed one-time guards/boss stay
  cleared, artifact/book claims never renew, world improvements keep their existing reset rules.
  Initial sites and ambient dead incarnations now consume the saved clock; broader future dungeon/mission families remain outside this implementation.
- [ ] World/reset item 4 (`ontology/domain/3_Classes.md#game-clock`, `c-midnight-reset`): defer occupied dungeon/quest
  refresh until all players leave; coalesce missed midnights into one refresh using item 3's
  eligibility. No clock-triggered healing/replacement of survivors or ongoing-fight wipe; preserve
  threat/home-return rules and fresh genuine respawns. Closed-union occupancy and coalesced reset enforcement exist for the initial sites; future families must consume the same contract.
- [ ] Async natural terrain / optional guidance acceptance: private background zone data and measured
  lightweight shared-worker guides are implemented; main-thread mesh/collision publication remains.
  Independent source reviews, the full headless gate and affected regressions pass. Native shutdown,
  streaming-performance classification, further windowed checks and the HUD demonstration remain
  deferred; see `docs/HANDOFF.md`. No connection walkability guarantee.
  Guide publication currently scans saved ambient homes/positions per marker (`world.gd` ponytail);
  add a zone index only if profiling large visited-world saves shows this is costly.
- [ ] Heightfield only: no caves, overhangs, rivers/waterfalls, lakes, plateaus/mesas, roads with
  tunnels/bridges (`gen-terrain`, `terrain-features.json`). Needs a real voxel mesher — `zone_mesh.gd`.
- [ ] Beach and snow lines are global thresholds (`design.terrain.beach-above-sea|snow-above`);
  should follow `landscape.gen` (no snow line in deserts, snow at any height in snowlands).
- [ ] Water is a flat quad at sea level: no waves, no lava/toxic river variants, no
  `landscape.hazards` (cold-water slow, toxic poison, lava burn → `status-effect`).
- [ ] Horizon shows the sky's ground hemisphere past `view-zones` = 4; add distance fog or a
  coarse far-terrain LOD (`design.terrain.view-zones`).
- [ ] Artifact count per land (D11, `design.artifacts-per-land`) is not rolled at land generation
  yet — roll it in `WorldGen.land_at` when artifacts get a slice.
- [x] Settlements (D22, `world/settlement.gd`): one village per land, plateau, ring of box buildings, service NPCs. Still open
  (`settlement.gd` ponytail): no districts, procedural rooms / roofs, doors or interiors (buildings are solid boxes), villagers,
  animals, schedules (`gen-schedule`), lanterns, dens / sewers, watchtowers; the village node floats until its zones load;
  not visually checked beyond `--write-movie`. S settlements are hidden until discovered (reference).
  One settlement per land is the final hybrid target (approved settlement item 1), not backlog.
- [ ] Flora, deposits, dungeons, POIs, missions (`gen-flora`, `gen-dungeon`, `gen-poi`, `gen-missions`) — broader generation remains deferred beyond the initial encounter families.
  Future dungeon/mission placement/generation contracts and generated-route/runtime checks must verify
  [required-content solvability](../../ontology/domain/6_Generators.md#future-required-content-solvability)
  (`c-required-content-solvability`) against key acquisition, training, equipment and stamina
  dependencies, not merely key/lock presence.
- [ ] Temperature/humidity HUD (`design.climate.hud`) not shown; the land/village caption already runs (`hud-element`).

## Initial encounter contracts

- [ ] Complete acceptance of the [initial six-site contract](../../ontology/domain/encounter-contracts.md): joint geography/populations, safe renewal, boss specials/rubble, traps/furnishings, nonduplicating shared ordinary/boss/mission rewards, rescue completion and saved daily supplier-dependent vendor stock are implemented with focused checks. Full independent review, final packaged-source checks and genuine native HUD feature movie remain required; preserve the separately deferred collision issue.
- [x] Initial boss spirit collection/carrying is implemented. Bench attachment and numerical spirit effects remain a separate feature with existing restrictions, not a prerequisite for this initial slice or removed content.
- [ ] Place full-land artifact and one-time book sources through a later dedicated source contract,
  preserving [allocation and personal claims](../../ontology/domain/encounter-contracts.md#initial-permanent-source-scope).
  The six-site exclusion does not fulfill final coverage; historical Steam book/recipe quantities
  are not selected hybrid numbers. Apply [required-content solvability](../../ontology/domain/6_Generators.md#future-required-content-solvability)
  when those placement contracts are authorized, including generated-output/runtime checks.
  This later source work does not block the bounded initial slice.

## Player (§3.2 player-character, slice e33c991)
- [x] Spawn = the (0,0) village square (`world.spawn-rule`, D22). Default seed 26879 spawns in deadlands (undead village).
- [ ] Climb (semantic grab; wall-jump lifecycle unselected), glider, swim breath/drowning (`abilities.json` movement kind;
  `flags.drowning`, `diving-breath`) — `player.gd` ponytail. Approved traversal gates/debt are below.
- [x] Dodge roll (D23): cost, movement, i-frames and passive rewards run; see Combat for remaining passives.
- [x] Fall damage (D13 numbers) — applied on landing; D23 clears fall tracking while rolling.
- [x] `player.level` grows: XP per kill + level-up (D19, `game/progression/`); enemy levels follow it
  through `design.enemy-level`. Still open: see Progression below.
- [ ] Character-creation UI for race, gender, class, spec and appearance: player remains a human capsule;
  `-- --class=<id>` already selects the class and its starting spec (`races.json#_creation`, D8 skin colour).
- [ ] Rebinding UI + persistence (profile contract unselected) — `input_map.gd` builds defaults only
  ([controller profiles](../../ontology/domain/controller-profiles.md), `input-binding`, `save-systems`).
- [ ] Camera: no follow smoothing/deadzone, `design.camera.shoulder-offset` unused, sniper Aim
  zoom (`ui.json#camera.aim`).
- [ ] Menu: the `menu` action only toggles mouse capture; no pause/options screen (`option`).
- [x] HP/stamina/combo/land/coins/level+xp HUD (code-built `hud.gd`); damage numbers, stun stars and buff icons
  run since D25; still missing: portrait, minimap, enemy name colours (`hud-element`, `ui.json`).

## Traversal (approved documentation, implementation unauthorized)
- [ ] Riding item 1 (`ontology/domain/3_Classes.md#pet`, `c-riding`): enforce 5 Pet Master + ≥1 Riding point,
  global Reins and a rideable tamed pet; retain further-point speed benefits. Live-data and
  runtime changes are deferred; no new species permission, Reins route or slot is approved.
- [ ] Gliding item 2 (`ontology/domain/3_Classes.md#skill-tree-a`, `c-gliding`): 5 Climbing + ≥1 Hang Gliding point
  and a vendor-bought Hang Glider equipped in `special`; further points improve speed.
  Purchase alone does not unlock flight. Vendor/data/slot/runtime enforcement remains deferred.
- [ ] Sailing item 3 (`ontology/domain/3_Classes.md#skill-tree-a`, `c-sailing`): 5 Swimming + ≥1 Sailing point
  and a vendor-bought Boat equipped instead of the glider in `special`; further points improve
  speed. Vendor/data/slot/runtime enforcement remains deferred; no dual equip or new slot.
- [ ] Climbing item 4 (`ontology/domain/3_Classes.md#key-item`, `#skill-tree`, `c-climbing`): basic climbing without
  points/Spikes, skill drain reduction, global Spikes reducing consumption by 75%, not the S
  infinite-endurance behavior. Live data/runtime remain unchanged; do not infer a skill
  reduction curve/floor from the percentage.
- [ ] Climbing item 5 (`ontology/domain/3_Classes.md#key-item`, `c-climbing`): apply Spikes to the remaining
  skill-adjusted cost (×0.25), never additive percentage points. No artifact-combination rule
  or skill reduction curve/floor is chosen; implementation remains separately unauthorized.

## Creatures (§3.2 creature + ai-behavior, D14 + D26)
- [ ] Enforce approved [ordinary Lion untameability](../../ontology/domain/3_Classes.md#creature)
  when taming is implemented, preserving hostile jungle/savannah encounters. Existing null
  tame data agrees; Snow Lions, other cats, foods and riding are unchanged. Runtime/checker
  work requires separate authorization.
- [x] Basic melee attack both ways, death, neutral retaliation (combat slice); ranged / mage roles shooting back
  (D26, `design.creature-roles`). Canonical pair threat, pack awareness, timed taunt and protected-return
  foundation lives in `game/combat/targeting.gd` and is integrated with the initial sites.
  Pure stun now stops requested chase/wander/return motion while preserving actual knockback,
  collision-consumed residuals and gravity. Active boss cancellation preserves new external push.
  Focused normal-physics/status-order/wall/expiry and boss-special checks pass, as do creature-AI
  and role preservation checks; selected-group independent correction review passed.
  The supplemental F3 failure was a fixture synchronization defect, now resolved and independently
  reviewed; scoped integrated correction review passed (see the tracked game review).
  No new damping or persistent unstunned push behavior was introduced.
  Still missing: potions at low HP and enemy combos (`ai-behavior`, `creature.combat-role`).
- [ ] A ranged / mage creature aims where the target *is*: no lead on a moving one, so strafing walks out of a
  slow mage bolt — `creature.gd#_shoot` ponytail.
- [ ] Line of sight is one head-to-head ray (`entity.gd#head`, a flat 1.5 blocks up): a wall — or a body taller
  than that — cancels the shot and the shooter never strafes for a clear angle, while a wolf or any other small
  creature is simply shot over — `creature.gd#_los` ponytail.
- [ ] A creature notices a target at `design.spawns.ai.aggro-range` (12) whatever its role; the role's `range`
  (ranged 14) only applies once it is already chasing, so the last 2 blocks never open a fight. Reconcile the two
  keys in a tuning pass (lower `range`, or give `design.spawns.ai` a role-aware aggro range).
- [ ] The wizard "staff/wand laser" and witch "ray attack" fire a bolt like every other mage: no beam role
  (`design.creature-roles` has `kind: projectile` only; `design.movesets` has the player's beam runtime).
- [ ] An `any-class` humanoid's rolled role is the whole class: no spec, weapon, armor or appearance behind it
  (`gen-spawns.humanoid-class`, `gen-npc-appearance`) — `spawner.gd#plan` ponytail.
- [ ] Creature attacks still have no crit or combo — `creature.gd#_strike` ponytail; add only with approved creature-combat rules.
- [ ] Steering is straight-line: no A* with climbing (`ai-behavior.pathfinding`); creatures
  stall on cliffs > 1 block.
- [ ] Capsules coloured by hostility until species models exist (`appearance`, `.cub` models →
  `create-game-assets`); `design.spawns.size-by-category` is the placeholder scale.
- [ ] Spawns ignore `creature.habitats` (caves, rivers, dungeons) and the `caves` / `pyramids` /
  `forest-dungeon-rosters` tables; only `landscape-rosters` are used.
- [ ] Alpha `+1..+4` creature multipliers; boss-ification (`gen-boss`); farm animals near settlements;
  night lanterns; midnight reset; possession (S). Humanoid identity beyond the rolled combat role is deferred above.
- [ ] Creature-family implementation is deferred pending separate authorization (`ontology/domain/3_Classes.md#creature-family`,
  family items 1–9, `ontology/domain/index.md §3.2`). Live JSON still gives Skeleton Dog primary `skeletons`, not approved `dogs`;
  the 25 missing assignments, descriptive memberships and constraint support await direct data correction
  and model/loader/validator work. No runtime family scaling or family `hp-mult` data exists (`design.enemy-hp.family-mult`
  defaults to 1). No new numerical stat modifier is approved. Skeleton Dog's 1% dog-relative encounter
  chance is independent per individual dog wherever dogs already spawn, permitting mixed packs and
  preserving settlement safety. Item 7 selects Collie for ordinary outcomes in existing skeleton-only
  dog encounters, preserving dog frequency/pack sizes, and makes Skeleton Dog non-aggressive and
  tameable. Item 8 specifies normal dog behavior, including ordinary retaliation/pack/taming reactions,
  not a Skeleton-Dog-only passivity exemption. Item 9 shares Bubble Gum with Collie while retaining
  subtype 19 from Collie, not assigning Skeleton Dog that ID. Live rosters/traits and single-species
  `pet-food.tames` remain unchanged; shared-food model/loader/validator support awaits authorization.
  No runtime work, riding permission or extra unrestricted skeletal spawns is authorized here.
- [ ] Creatures never despawn except with their zone; no per-zone spawn cap or respawn timer.
  Zone-owned nodes currently disappear on unload; preserving logical threat/order across temporary
  unload/disconnect is approved but unimplemented (`ontology/domain/3_Classes.md#ai-behavior`, Aggro 11).
  Persistence item 9 additionally retains surviving-mob threat/order/provocation across restart.
- [ ] Creatures beyond `design.spawns.ai.sim-radius` (80 blocks, D16) are frozen mid-state, not LOD-ed: no
  slow tick, no catch-up when they wake. Elapsed-gameplay-time threat decay / taunt expiry is
  approved but unimplemented (Aggro 12, `ontology/domain/3_Classes.md#ai-behavior`); movement/attacks stay frozen and other status timers
  are outside that approval. Zone colliders are still trimeshes (`ConcavePolygonShape3D`); a
  `HeightMapShape3D` would cut the per-body cost if the radius ever grows — `creature.gd`, `world.gd`.
- [ ] Creatures spawned outside `sim-radius` sit 1 block above ground until they wake, then drop
  (`gen-spawns` positions = ground + 1) — settle them on spawn or snap on wake, `spawner.gd`.

<a id="persistence--authority-approved-documentation-implementation-unauthorized"></a>
## Persistence / authority

Canonical rules: `ontology/domain/3_Classes.md#save-data`, `#multiplayer-mode`, `#game-clock`, `#ai-behavior`.
`main.gd` has validated atomic save/load for currently implemented character progression/equipment,
per-world position/respawn (including legal independent hand occupancy), clock and logical ambient
pair/incarnation state. Generated land/site assignments, site content/reward delivery records,
supplier completion and remaining daily vendor gear are saved separately from current incarnations.
Load/write checks reject invalid current-rule data without replacing the original; they do not
prove earned progression. Restoring refills hero HP, not transient HP/status/cooldown state.
Lifecycle saves are not a guaranteed crash cadence; no migration or offline advancement exists.
Portable-world import UI, future character systems and networking remain unfinished;
the items below retain those boundaries.
- [ ] Item 1 — portable-world import UI and remaining character systems (recipes, artifacts, key-item acquisition, pets/progression); current level/XP, skills, coins, bag/equipment and carried spirits already save (`save-data`).
- [ ] Item 2 — personal travel unlocks and lore; per-character/world position/respawn and independent saved-world ID already save (`save-data`).
- [ ] Item 3 — world-shared terrain exploration, distinct from personal shrine/flight/lore unlocks (`world.discovered-zones`).
- [ ] Item 4 — remaining barriers/village curses under existing reset rules; initial supplier completion already persists (`save-data`).
- [ ] Item 5 — personal artifact/one-time-book source claims per saved world (`c-permanent-source-claim`), preserving duplicate recipes and ordinary loot.
- [ ] Item 6 — server validation of action requests and authoritative gameplay outcomes (`multiplayer-mode`), not Alpha client trust.
- [ ] Item 7 — rule-valid trusted-co-op imports; explain rejection without modifying the original save (`multiplayer-mode`); no provenance guarantee.
- [ ] Item 8 — running empty-server timers when networking exists, not full distant AI; current single-player clock already saves/resumes without downtime advance or catch-up (`game-clock`).
- [ ] Item 9 — extend saved logical-mob threat/order/provocation to future encounter families; current ambient/initial-site incarnations retain it across restart, preserving normal resets and taunt termination (`ai-behavior`, `c-threat-pair`).

<a id="device-independent-controls-documentation-only"></a>
## Device-independent controls

- [x] Android first-slice owner hardware trial. Device/OS details and individual checklist results
  are unrecorded, not inferred passes: three-finger movement/look/action, safe-area/DPI targets and
  ergonomics in both landscape rotations, panel scrolling/inside-release operations,
  background/focus/death/layout cleanup, duplicate mouse actions and native Back. Further detailed
  characterization is separate follow-up; no Android SDK/ADB/export setup is authorized here.
- [ ] Measure Android render cost of the UI-only full-size SubViewport composition
  (`android_touch.gd` ponytail); optimize only if actual profiling warrants it.
- [ ] Finish the deferred full [canonical action catalog](../../ontology/domain/controls.md) and
  broader profile/reference enforcement only with separate authority. The first-slice
  `controller-profiles.json#android` constants/actions have scoped required/malformed-data checks;
  that is not full `c-control-references` enforcement. Gamepad remains unselected.
- [ ] Keep Quick Item's first-stack approximation until its final consumable-selection/channel
  slice is selected. Traversal/pets/crafting/map, other menus, external Android keyboard/mouse,
  switching, rebinding/layout editing and persistence retain the
  [profile deferrals](../../ontology/domain/controller-profiles.md#android-device-scope).
  Desktop coupling/aliases and independent native panel semantics are unchanged.

<a id="validation-contract-documentation-approved-implementation-unauthorized"></a>
## Validation contract (bounded checks; remaining implementation deferred)

For the requirements, see [§5](../../ontology/domain/5_Constraints.md#validation-contract-mapping-owner-approved-2026-09-28).
For the bounded identity/tree, required-input/reference and finite source-envelope checks, see
[runtime and validation boundaries](../ontology/consumer-integration.md#runtime-and-validation-boundaries)
and the [check list](../../game/README.md#checks). The entries below are remaining work only.
Desert-ruins identity is unresolved, not a closed alias or new type. Historical Swamp Lands identity
also remains research; hybrid v1 landscape availability is settled. Passing finite checks does not
resolve unmapped histories or certify generated/runtime behavior.

- [ ] Align existing configuration/loader colour checks with
  [`c-design-color-syntax`](../../ontology/domain/5_Constraints.md#constraint-catalog).
  The existing role-colour check accepts additional shorthand/prefix-free forms; the schema
  contract is separate from consumer enforcement. No loader/parser/runtime change is selected
  by schema authoring; preserve existing source colour values and other colour representations.
- [ ] Source item 32 (`ontology/domain/3_Classes.md#pet-food`): the daily stocked-type report selects no purchase
  quantity or source-build attribution; daily amounts/food histories remain research. No stock,
  purchase or carrying rule changes, label inference or data/checker/runtime work authorized.
- [ ] Source item 33 (`ontology/domain/index.md §5`): Slime “Mountain Areas”/colour reports establish no
  named-Mountains scope, numerical rarity, universal colour distribution or release history;
  no encounters, family/roster declarations or source labels change.
- [ ] Source item 34 (`ontology/domain/index.md §5`): individual Runner habitat reports date no memberships
  or taming; Desert-only exclusivity does not extend to Snow/Leaf/family. No species or foods move.
- [ ] Source item 35 (`ontology/domain/index.md §5`): UI placement disagreement remains unresolved, not a
  HUD move; approximate messages select no exact cap, historical keys preserve Assassin’s exception.
  No screenshot/build verification, release ancestry or interface/control changes.
- [ ] Mapping item 1 (`ontology/domain/index.md §5`): embedded historical facts/source attribution,
  primary/descriptive-family behavior and generated/runtime enforcement remain pending beyond
  bounded family/style/building shape and reference checks.
- [ ] Mapping/source items 2/6/12–14/16/30–31 (`ontology/domain/3_Classes.md#pet-food`): finish individual food release histories
  beyond pinned cuwo names, conflicting/blank Koala reports, S-food pairs and the current
  Alpha-focused Kotaku guide's wiki-credited pairs (not an authenticated 2013 list); first
  obtainability, working original-build taming and Leaf/Candy chronology stay unresolved.
  Leaf 10086's unidentified-version unobtainability/cheat-acquisition report does not establish
  cheat-fed taming or date either bait; Candy stays Koala's bait and Leaf stays cut.
  Data correction and model/loader/validator work need separate authorization.
  The fabricated A+S food fallback is removed; all 48 untagged obtainable foods remain attribution
  holds (enumerated in perimeter-4 evidence), not guessed history. Shared-food pairings and source IDs remain unchanged.
- [ ] Mapping item 4 (`ontology/domain/index.md §5`): broader semantic/layer-specific checks beyond
  the bounded coverage above remain pending. Global c-versions-nonempty, per-food histories,
  embedded family/roster traits, affix prefixes, mixed recipes/shops/population/UI, unscoped
  audio/static behaviour/candles and dialogue/examples remain unresolved. Exact A-mod/hybrid
  context annotations stay raw (including historical A in the mixed skills record), not new
  source tags or blanket exemptions. Artifact definition/config enforcement and generated/runtime
  checks remain separate debt under Progression; corrected log config is not production enforcement.
  Source items 7–9/17 record bounded mixed-container/patch/encounter reports, not whole-file labels;
  per-membership fauna histories and other embedded traits remain research, not roster corrections.
  Item 18 attributes cotton quantities only; noncotton/weapon quantities and refining yields/ratios stay open.
  Item 19 does not complete stock/loot/probability or daily pet-food-amount research or change economy rules.
  Item 20 leaves original population censuses, undead exceptions, animal composition and accumulation cause open.
  Item 21 leaves shipped A*/daily routes/nightly lanterns and literal dialogue histories open; no hint rewards.
  No fauna history from landscape versions or invented tags/schemas/compatibility.
- [ ] Source item 15 (`ontology/domain/index.md §5`): three dated community-wiki UI patch reports do not
  complete UI/camera/static/candle/furniture/audio/dialogue histories or authorize interface work.
  Historical `+` equipment and regional gear power loss stay excluded; other research remains open.
- [ ] Source item 28 (`ontology/domain/index.md §5`): Golem/Troll named-species reports establish no
  family/boss-wide trait inheritance or confirmed original Alpha/Steam histories. Habitat/other
  traits remain research; no attacks, scaling, encounters or new behavior implementation authorized.
- [ ] Source item 27 (`ontology/domain/index.md §5`): qualitative refining chains establish no yields/ratios,
  input/output counts or original Alpha/Steam recipes; current input 1 values are not verified
  history. Silk-station history remains research; no recipe/station change or new quantity default.
- [ ] Source item 22 (`ontology/domain/index.md §5`): prefix-list attribution does not resolve exact possessive-name
  or original-prefix generation/release histories; keep the always-named Epic/Legendary guarantee.
  No names, naming frequency, prefixes or label changes are authorized.
- [ ] Source item 24 (`ontology/domain/index.md §5`): candle release/pickup/activation histories remain research;
  appearance/placement reports prove no exclusive locations and authorize no lighting/placement changes.
- [ ] Source item 25 (`ontology/domain/index.md §5`): campsite furniture/release histories remain research;
  no mandatory contents, exact stool/bench IDs, sitting-heal effect or cooking behavior selected.
- [ ] Source items 10–11/23/26/29 (`ontology/domain/index.md §5`): original Alpha/Steam furniture-sleep activation,
  healing, rate and baseline/units remain research. Pinned cuwo normal-clock code/definition-only
  sleep constant, community Sleep/Bedroll reports, archived 2013 Camp Bed and early Sleep 4042's
  paired approximate intervals do not resolve them; documentary timing is not introduction or
  demonstrated behavior. Retain “Requires Testing”
  and ambiguous inn wording; no inferred controls, healing/rate, bench/stool rule or hybrid inn change.

- Source item 54 (`ontology/domain/index.md §5`): exact NPC warning/context attribution establishes no shipped speaker, trigger, edition or release chronology, and is not dialogue delivery. Existing corpus remains; no potion requirement or new quest. Other dialogue histories stay research.

- Source item 53 (`ontology/domain/index.md §5`): generic arrow firing and Bows/Crossbows > Boomerangs report gives no numerical ranges, edition or first appearance. Unlimited arrows, MP costs, tags and D24 movesets stand; no new ammunition/range implementation debt is selected.

- Source item 36 (`ontology/domain/index.md §5`): cobweb/Spinning Wheel report names no output or counts; item 27's silk chain stands. Original recipes/yields remain research; no station or recipe change.

- Source item 37 (`ontology/domain/3_Classes.md#pet-food`): reported Lollipop/Emerald acquisition establishes no odds, first appearance or successful taming; Owl pairing stays, Lolly is distinct. No loot change.

- Source item 38 (`ontology/domain/3_Classes.md#pet-food`): candy identity, daily quantities and food histories stay research; six reported names are not universal/exhaustive stock. One-coin flask price selects no food prices.

- Source item 39 (`ontology/domain/index.md §5`): named Snout dodge/Intuition reports grant no exclusivity, family inheritance or new attacks. Charged-shot model-growth bug is historical only: **do not implement it**.

- Source item 40 (`ontology/domain/index.md §5`): Undead village report is not exclusive towns/census; cities-thread faction/Undead reply is speculation, with no tested build or biome exception. Populations/Skeleton Dog stand.

- Source item 41 (`ontology/domain/index.md §5`): some mobs bringing out lanterns gives no universal nightly schedule, activation/put-away timing or A* route. Shipped schedule/lantern histories remain research; no lighting change.

- Source item 42 (`ontology/domain/index.md §5`): individual dark-Alpaca list proves no exclusivity, new plains biome or whole-family Desert distribution. Per-membership history stays research; habitats/foods unchanged.

- Source item 43 (`ontology/domain/index.md §5`): three possessive examples recover no generation algorithm or release history. Preserve legendary/Exceptional disagreement, historical + spelling only and always-named guarantee; no naming change.

- Source item 44 (`ontology/domain/index.md §5`): retrieved 28-title catalog does not authenticate shipped soundtrack/completeness or Dungeon–Bgum/Maintheme–Explorers/Ocean–2017 identities. Audio histories remain research; declarations/assets/playback unchanged.

- Source item 45 (`ontology/domain/index.md §5`): vendor stock report keeps sometimes/unnamed treat; no universal stock, price, quantity or chronology, and no sugar-cube/candy mapping. Shop rules unchanged; stock histories remain research.

- Source item 46 (`ontology/domain/index.md §5`): questionable conversion report confirms neither exactly one nor 1–3 Heartflowers. Quantities/original-build behavior stay research; conversion unchanged.

- Source item 47 (`ontology/domain/index.md §5`): Deposit's 1–3 nuggets does not verify every gem, Ice Crystal or Sandstone yield. Per-kind counts/odds remain research; mining unchanged.

- Source item 48 (`ontology/domain/index.md §5`): Iron Cube/non-common gem report supplies no quantities/station or cotton-to-iron proof. Noncotton recipe histories stay research; hybrid recipes unchanged.

- Source item 49 (`ontology/domain/index.md §5`): Cotton Yarn/Iron Cube report verifies no current 2+5 bill, station or release history. Recipe gaps remain research; costs/materials unchanged.

- Source item 50 (`ontology/domain/index.md §5`): individual habitat/no-adult-grouping report proves no pack counts or Baby Elephant rule. Encounter histories stay research; no spawn change authorized.

- Source item 51 (`ontology/domain/index.md §5`): rapid swiping is attack-qualified/qualitative, not verified audio or unconditional ambience. Audio histories stay research; other Wraith traits unchanged.

- Source item 52 (`ontology/domain/index.md §5`): reported Steam absence supplies no census/first Alpha appearance or hybrid removal. Species histories remain research; roster/food/mount rules unchanged.

## Meta / tooling
- [ ] LinkML structural cutover: `ontology/schema/pixlnd.yaml` is a candidate only; canonical
  Markdown and the existing runtime remain authoritative. Resolve the remaining structural shapes
  in §3 (notably appearance parts, realm leader/capital, ability payloads, qualified raw catalog
  values and coordinate/storage layouts) and the three-weapon-family grouping in §4 before claiming
  complete representation. Logical relation declarations and nominal targets are not full record
  schemas. Full §5 heterogeneous config/save coverage, keyed-ID agreement, reference existence,
  inverse/compound/set integrity, conditional applicability and lifecycle enforcement still need
  qualification; bounded schema regressions do not supply a production loader or authorize C# work.
- [ ] Quality gate lint cleanup (`gdlintrc` ponytail): naming/design lint cleanup and refactoring existing violations need a separately selected cleanup. Hard caps of 600 lines/file, 100 lines/function and native gdmetrics-g4 cognitive complexity 15 are enforced without baselines or exemptions. Formatting, essential lint, sizes, complexity, ontology and headless checks share the local/CI runner.
- [ ] Ontology Mermaid name quoting (`scripts/ontology_mermaid.sh` ponytail): drop the `sed` once LinkML quotes class names ([linkml/linkml#4253](https://github.com/linkml/linkml/issues/4253)).
- [ ] Save-data (§3.7): implemented character/world/encounter/vendor state persists; future character systems, discovered-land exploration and portable-world import UI remain unfinished.
- [ ] Dedicated server (D5, `multiplayer-mode`): single-player only; `server.cfg` flags (pvp,
  player cap, level band X/Y) unread.
- [ ] Export templates missing from `flake.nix`: CI downloads its own
  (`.github/workflows/release.yml`), so only a *local* `--export-release` is blocked — add
  `godot_4-export-templates-bin` if that is ever wanted.
- [ ] Visual checks are manual (`--write-movie`); no reference-frame comparison in CI.
- [ ] Runtime profiling overlay (D17, `hud-element` debug-menu): add the Godot Debug Menu add-on
  (`addons/debug_menu`, MIT, Asset Library "Debug Menu"), map
  [debug-menu](../../ontology/domain/controls.md#debug-menu) through its controller profile to
  `cycle_debug_menu` in `input_map.gd`, keep it in release exports. It shows GPU + driver, so it also
  answers the untested XWayland-vs-native-Wayland question; `monitors/godot_threads.sh` becomes dev/CI only.
- [ ] `design.frame-budget` (D17) is not consumed yet: set `Engine.max_physics_steps_per_frame` and
  `Engine.physics_ticks_per_second` from it in `main.gd` (`c-frame-budget`).
- [ ] Remaining research uncertainties and unapproved implementation parameters: `ontology/domain/index.md §7`.
  The four selected gameplay choices are resolved, not backlog decisions; Resistance's five combat
  selections are approved and recorded. D13 hitboxes and D15 armor
  numbers are already designed; optional fields are not unanswered facts.
- [x] Inventory, skill-tree and shop panels keep player time running while gating gameplay input
  (item 10, `44ab0a1`); other menu policies remain outside that repair.

## Items (§3.4, slice abaded3)
- [x] [Fixed hybrid gear HP](../../ontology/domain/3_Classes.md#item): active inputs and validation,
  item generation and equipped maximum HP; swaps preserve absolute current HP capped down, without
  healing or revival. Initial, level-up, inn and respawn recovery include worn gear.
  `upgrade_count` is only a curve input; no cube acquisition/customization system is implemented.
  The disputed historical expression remains reference-only; other stats and artifacts are unchanged.
- [x] **Equipment legality (item 3 + Wand item 1):** live slot data uses canonical
  item-type IDs with lamp/special subtype restrictions and conditional pet-food placement; selected
  validator/equip enforcement and local non-stackable identity ownership are implemented.
  Wand is 2H with the existing 32-cube limit and its common recipe uses 20 wood cubes. Wrong-class gear remains
  carryable/red in the inventory list but cannot equip; two distinct rings reach both existing slots.
  This is placement legality, not new off-hand combat. No crafting, customization, taming or traversal
  runtime was added. Publication uses the normal committed-checkout pre-push and remote/CI checks.
<a id="game-review-f7"></a>
- [x] **F7 — item-power production and save checks** (`c-item-power`,
  [shared item-power units](../../ontology/domain/3_Classes.md#item)): implemented producers convert
  source level before power-point spread; coupled reward/table/vendor save checks use the same units.
  Source-level records, equations, RNG draws and rewards are preserved. Powered constructors stay
  bounded to 1…100 without reconversion; invalid serialized powers are rejected, not clamped.
  Current-rule cold roundtrips and invalid-load original-file protection are checked. Compatibility
  support remains [none](../worlds_retrocompatibility_state.md): no migration, deletion, silent reset,
  reroll or receipt removal. Recipe/formula production and learning remain separately deferred below.
<a id="game-review-f9"></a>
- [x] **F9 — Apple healing** (`consumable`, `gen-item-stats`): coefficient **20** is implemented
  and checked through selected Use, Quick Item and synthetic Android selected-stack activation.
  A common power-1 Apple heals 20 HP, capped by missing HP; power/rarity uses the existing curve.
  Stock/loot membership, prices and stack targeting are unchanged. This is selected hybrid balance,
  not source fidelity. Instant use remains; sitting/channeling is deferred. No general zero-heal
  rejection policy was added.
- [ ] Initial site ordinary/boss/mission rewards and spirit carrying exist; no dungeon chests, general NPC weapon drops or leftovers (`loot-rule`); species drops without an `ingredients.json` row (popcorn, jellies) are skipped.
- [ ] Ground items: coloured cubes, no item mesh; auto-pickup only coins; no middle-click drop for trading;
  lifetime is real seconds (`design.loot.ground.lifetime-s`), not tied to `game-clock`.
- [ ] Inventory panel: one list, no tabs / tooltips / drag / star rating (`screens.inventory`, `item-tooltip`);
  shared equip legality rejects wrong-class/material or invalid slot/hand items and colors wrong-class inventory rows red;
  no quick-select wheel (Q takes the first consumable, instant, no sit/channel).
- [x] Shops (D22, `items/shop.gd`): weapon / armor / item vendors, `design.prices` buy + sell. Still open: no buy-back tab,
  identifier, adapter, gem trader. Item 10's native panel capture checks rendering with empty stock;
  initial native vendor/purchase frames exist; the final feature/HUD movie remains required.
- [ ] No crafting, customization bench.
- [x] Wand item 1 (`ontology/domain/3_Classes.md#weapon-type`, `c-hands`): checked-in data is 2H with the common
  recipe at 20 wood cubes; shared equipment rejects any occupied off-hand item and retains the existing 32-cube
  limit, damage and attacks. Crafting/customization runtime and rarity-gem changes remain out of scope.
- [ ] Books/formulas item 1 (`ontology/domain/3_Classes.md#book-of-crafting`, `c-book-recipe-persistence`): persist
  book-learned recipes with the character across lands/sessions, without relearning on travel.
  Direct data correction and crafting/save-data implementation remain unauthorized; cross-world
  portability now follows persistence item 1 (`save-data`).
- [ ] Books/formulas item 2 (`ontology/domain/3_Classes.md#recipe`, `c-recipe-learning`): shared character recipe
  collection; books teach only unknown recipes without rerolls/compensation; known formula
  scrolls remain unconsumed. Data/learning/UI enforcement awaits separate authorization.
- [ ] Books/formulas item 3 (`ontology/domain/3_Classes.md#power-gate-a`, `c-power-gate`): record book recipes
  immediately but display/enforce above-power crafting locks until requirements are reached;
  preserve formula learning's power requirement. Known-but-locked duplicates grant no bypass
  or compensation and leave known formula scrolls unconsumed. Runtime/UI/data work is unauthorized.

## Progression (§3.5, slice D19)
- [ ] Artifact items 1–6 (`ontology/domain/3_Classes.md#artifact`, `c-artifact-stat`): implement the approved
  logarithmic total (initial z=0.1), equal additive shares and current artifact-free stat basis;
  matching-only traversal counts versus all-artifact attack/maximum-HP counts. No artifact levels,
  traversal-gate bypass, old decay/floor, replacement clamp or extension to ordinary gear.
  Checked-in artifact config/descriptions are corrected; `test_artifact_corrections.gd` is only
  bounded correction evidence, not production definition/config enforcement. Still pending:
  model/loader/validator enforcement of the seven-kind definition and logarithmic config;
  generated instances with exactly one traversal kind plus attack/max HP; collection and per-stat
  counts, equal-share/current-basis recalculation and actual consumers for all seven traversal
  effects plus attack/max HP; persistence/import and personal saved-world source claims.
  Later `ontology-resume-router-slice` must reconcile source/gameplay precision, including the
  unselected Spikes/artifact combination. Placement/solvability remains under the dedicated
  future source contract above, not this correction. These systems remain deferred and unauthorized.
- [x] Skill tree (D20, `game/progression/skill_tree.gd`, `skill_panel.gd` on X): spending, unlock rule, per-point multipliers.
  Class actives have runtimes since D21 (see Combat). Still open: shared skills other than Swimming do nothing until pets,
  mounts, climbing, glider and boat exist; spec change at the trainer (`npc-role` class-trainer, A fee) and the panel is a flat list
  (no columns drawn, no tooltips). Its native rendering was checked in item 10; narrow-window clipping remains.
- [x] Level-up plays its `design.feel` bundle (D25): the popping "LEVEL UP!" toast, camera trauma and a
  synthesised sound. Still open: no flash / particles, and no real audio asset (`audio.json`).
- [ ] HUD level/xp progression transitions still need visual checks; the static level/xp line is visible
  in item 10's windowed combo captures (see HANDOFF gotchas).
- [x] [Equipment power requirement](../../ontology/domain/3_Classes.md#power-gate-a), `c-power-gate`:
  shared new-equip admission compares item power with live character power before mutation.
  Focused equipment/HP/restore checks pass: thresholds, real progression, atomic rejection,
  no healing, structurally legal worn-save retention and restored-level admission. Existing
  class/hand/slot rules, carry/trade, consumables and spirits remain unchanged. Selected-group and
  integrated correction reviews passed.
- [ ] Item-power `+N` display remains absent; recipe power enforcement remains deferred above.
- [ ] XP from open-world and initial site kills goes to the finishing attacker; no extra mission-completion XP, no party share, no pet XP
  (`pet-xp` flag), no message-log "+N xp" toast (`hud-element` message-log).
- [ ] HUD shows level/xp as a text line; the portrait (head, name, class) is still missing (`hud-element` portrait).

## Settlements (§3.1 settlement, slice D22)
- [ ] Item 1's exact-one-settlement target (`ontology/domain/3_Classes.md#settlement`): correct the conflicting hybrid
  `settlements-per-land: "many"` flag and enforce the exact count; current config is 1 but validation
  allows ≥1 and placement can fail on all-sea land. No live-data, validator or generation changes authorized.
- [ ] Inn item 2 (`ontology/domain/3_Classes.md#game-clock`): implement separate paid timed sleep, preserving free recovery.
  Runtime has no clock/skip; the hybrid `inn-cost` flag lacks the service distinction.
  Direct data correction and implementation remain unauthorized.
- [ ] Inn item 3 (`c-midnight-reset`): apply ordinary resets once on a midnight-crossing skip,
  without sleep-specific shop refreshes/mission rerolls. S refresh records are reference, not hybrid
  targets. Cleared dungeon/quest enemy eligibility and occupied-site timing follow world/reset items 3–4 above.
- [ ] Inn item 4 (`game-clock`, `multiplayer-mode`): connected-player agreement and success-only
  initiator payment are unimplemented; free recovery needs no agreement. No vote timeout or
  disconnect protocol is specified; no networking/payment implementation authorized.
- [ ] NPCs never talk (`npc-role.dialogue`, speech bubbles); E resolves the service instantly.
- [ ] Villagers and animals inside town are absent, so `c-hostile-in-city` only keeps wild spawns 40 blocks away.

## Combat (§3.3, slices 457c947 + D21 + D23)
- [x] Resistance (`game/combat/combat.gd`, `player.gd`, `creature.gd`): magical attacks use the selected Resistance stage,
  physical attacks retain the existing armor formula, player gear contributes its selected Resistance stat,
  and unequipped creatures use innate 0. Resistance precedes block, damage-reduction and absorption; hit-derived
  DOT inherits the adjusted triggering hit once. Independent poison and environmental hazards remain unchanged.
- [x] Defence (D23, `player.gd` + `creature.gd` from `design.defence`): M3 dodge roll with i-frames and per-passive rewards,
  M2-held block (shield / guardian / cyclone) with block-power + MP, the stealth bar (sneak / aim fill, camouflage pins,
  decay, attack / crit / MP bonus, aggro range cut), creature hits rolling stun / knockback on the player.
  Stun now blocks requested jump start/sustain and ascent; dead/stunned players cannot request Talk,
  Pick Up or consumable Use through shared endpoints. Focused mapped-key/native-synthetic/panel checks
  pass with live timers, external push and passive coin pickup preserved; selected bag Use remains
  available while browsing when alive/unstunned. Panel-time, Android-controls and defence preservation
  pass; selected-group and integrated correction reviews passed.
  A spitter's poison application (D26) and scheduled ticks (item 10 repair, 2026-09-17) bypass dodge;
  ordinary hits and burning retain their existing dodge behavior. Still open: the ninja crit window (`elusiveness`),
  counter-strike and hit-series passives do nothing; stealth ignores darkness / lamps (no game clock);
  knockback fade is a constant (`player.gd#PUSH_DECAY`);
  nothing visually checked; every D23 number is untuned.
- [x] Class abilities (D21, `game/combat/abilities.gd`): class nodes/ultimates run dash / channel / burst / buff /
  heal / projectile runtimes with `design.abilities` numbers; basic hits give MP to non-mages, mages regenerate it;
  M2 charged / instant special, status application, HUD MP and hotbar cooldown line run. Fire-missiles, bubbles and
  shuriken-attack throw projectiles (D24); Aim/Sneak fill the stealth bar and Camouflage pins it (D23), while
  Ninjutsu buffs damage/swing speed. Heroic Shout/Bubbles healing now clips each update to its remaining
  lifetime; exact/crossing/large updates, staggered expiry, HP cap and reset/death pass focused checks,
  with class-combo/unarmed preservation. Selected-group and integrated correction reviews passed.
  Still open (`abilities.gd` ponytail): Shadow Shooter is a damage buff (no clone);
  Quicksand is a one-shot slow burst (no zone); no prone/aim zoom; Heroic Shout retargets by a zero-damage hit
  (no aggro table or timed taunt implementation; approved rules in `ontology/domain/3_Classes.md#ai-behavior`); Teleport is a 20-block dash (source distance unverified);
  no cast interruption (stun cancels only the M2 charge). Item 10's captures cover the HUD hit/miss counter and
  static hotbar, not every ability animation/effect; D21 numbers remain untuned.
<a id="game-review-f6"></a>
- [x] **F6 — directional Cyclone** (`ability`, `design.abilities.cyclone`): both warrior
  specializations turn clockwise once per game second, with front-only activation and ordered
  contacts at current activation-relative target azimuths, once per target per revolution.
  Duration/fuel clips progress including the reached endpoint; partial facing remains on stop.
  Body/attack facing is separate from normal camera-directed controls. Coarse/fragmented updates,
  moving-target entry/reentry, zero drain, cancellation and required finite configuration are checked;
  committed weapon, costs and whole-channel combo/miss behavior remain. Native ordinary-callback
  evidence complements synchronous regression checks, not continuous-motion reconstruction.
- [x] Class-strike combo handling (item 10, `44ab0a1`): damaging burst/dash hits and channel ticks build combo;
  only a wholly missed damaging channel resets on normal/early end. Zero-damage taunts do not change combo
  or refresh its inactivity timer. Damage, costs, cooldowns and existing combo caps/expiry are preserved.
- [x] Movesets + projectiles (D24, `combat/projectile.gd`, `player.gd#_attack` from `design.movesets`): every class weapon-type has an M1 / M2
  runtime (melee spin / lunge / finisher, arrows with gravity, bolts, piercing returning boomerangs, staff at-cursor bursts, wand beams,
  bracelet bolts + splash ball), fire-missiles / bubbles are projectile volleys, shuriken-attack throws 5 before the backflip, dagger
  ambush poisons. Ordinary shots now select one eligible contact before damage/status through both
  player and creature shooters; nonlethal/lethal props consume shots without combat rewards. Focused
  overlap/block/dodge/lethal/crit/defence/unequip and multi-target preservation checks pass;
  selected-group and integrated correction reviews passed. Still open: no animations or hit timing (a swing is instant; the longsword lunge is a `move_and_collide` jump), the
  boomerang is not camera-steerable, wand M2 is one thick beam (not a held 10-hit ray), bow dud shots do not build combo, projectiles are coloured spheres with a fading-sphere trail and an impact
  flash (D25) but still no model or particles (creatures shoot the same projectiles since D26), the main scene picks the class only from `-- --class=<id>`, nothing visually
  checked; every D24 number is untuned.
- [x] Item instances, equipment slots, armor stat (D18, `game/items/`). Still open: the modifier roll only
  seeds the name — stats.json gives no roll term for damage/armor; gear regen/tempo/crit remain
  unapplied (`gen-item-stats`) until their stat rules are selected for implementation. Fixed hybrid
  HP is applied (Items above); the other stat rules are unchanged. Rings/amulets never drop; no upgrade cubes
  (`item.upgrades`, `c-cube-cap`).
- [x] Two-handed weapon/shield conflicts are rejected atomically in either equip order (item 10).
  Equipment legality now also covers canonical slot/subtype, class/material, legal 1H placement and Wand 2H/no-off-hand;
  paired off-hand combat contribution and bracelet damage semantics remain intentionally unchanged.
- [ ] Combo only adds damage; armor piercing per combo and the per-weapon cap colours are missing
  (`combo-system`).
- [ ] Death: player respawns at the spawn point after 2 s; no revival statue / shrine, no enemy HP
  reset, no death screen; creatures drop loot (D18) and XP (D19) including initial site spirit rewards, but no corpse (`death`).
- [x] Game feel (D25, `game/combat/feel.gd` from `design.feel`): a feedback bundle per combat event — hit-stop on
  `Engine.time_scale` (up to 0.12 s on a kill), camera trauma shaking the Camera3D offsets + roll
  (`orbit_camera.gd`), a synthesised sound, floating damage numbers (crit / dot / hurt colours), impact flashes,
  projectile trails, stun stars over the head, the level-up toast pop and the HUD buff-icon row.
  Still open: **sounds are synthesised sine+noise blips** — no audio asset file exists in the repo, so every
  `audio.json#sfx-alpha-ids` id is a placeholder waveform (`feel.gd#sfx`); **no particles** — flashes, trails and
  impacts are fading spheres (`feel.gd#_sphere`); **shake / flash reduction is a design number only**
  (`design.feel.shake.shake-mult`), there is no accessibility option screen; **no hit animations or hit timing** —
  a swing still lands instantly and the feedback fires on the damage, not on a frame of an animation; **damage
  numbers are not depth-sorted** (`no_depth_test`, they draw over the world and overlap each other when several
  land at once); **buff icons are letter boxes**, no ability art, and the fill reads `left / duration-s` so a
  buff-duration multiplier makes it start above full. Dedicated visual checks of D25's effects remain;
  the recent static HUD captures do not cover them. Every D25 number is untuned.
- [ ] Remaining status coverage: taunt tint, dizzy, drowning, world/settlement effects and consumable/land buffs
  are not implemented. Stun / knockdown / knockback / burning / slow, independent combat poison/burning
  applications, class buffs, healing and the stealth bar already run. Combat DOT lifetime/scheduling
  and selected-input validation follow `c-combat-burning-applications` / `c-combat-poison-applications`;
  environmental hazards and additional DOT buff timing remain outside this implementation.
- [ ] Ontology reference check (`scripts/ontology_bind.py` `CATALOGS`): which instances file owns each referenced class's ids is a hand table; a schema annotation (e.g. `instances-catalog`) could replace it. Uncovered reference slots (pet-food `tames`, ability `owner`, item/dungeon/poi types, rosters) stay checked by `ontology/model*.gd`.
- [ ] Python lint (`ruff.toml`): E501, `ruff format --check` and the function-shape rules (PLR0911/0912/0913/0915/0917, C90) of the `starflake/design` gate are off; enabling them means reflowing ~50 files while keeping `scripts/check_python_bash.py`'s 600/100-line caps.
