# Managed expedition authority

`Domain/Simulation/` is Godot-independent C# consuming the admitted generated model.
M0 source/model verification is accepted. Pure gameplay checks are not a native playable,
network or distribution acceptance receipt. The separate atomic store below has focused Linux
cold-process checks; [dedicated ENet/native server wiring](Game/README.md#dedicated-authority-and-client-transport)
now exists with Linux loopback/live/cold-reconnect checks. The snapshot-only interactive
Solo/Host/Join client binds native views and save/error UI with focused Linux windowed checks;
independent review, broader gameplay and Windows storage acceptance remain pending. The legacy project/saves are unused.

## Run the checks

From the repository root with the pinned SDK (8.0.427) on PATH:

```sh
dotnet restore csharp/Checks/Pixlnd.Checks.csproj --locked-mode --disable-parallel --configfile tools/csharp/NuGet.Config
dotnet build csharp/Checks/Pixlnd.Checks.csproj --no-restore -m:1 /nodeReuse:false -p:UseSharedCompilation=false -warnaserror
dotnet run --no-build --project csharp/Checks/Pixlnd.Checks.csproj -- simulation
dotnet run --no-build --project csharp/Checks/Pixlnd.Checks.csproj -- saves
# Existing fresh absolute artifact directory; no legacy user directory is discovered.
dotnet run --no-build --project csharp/Checks/Pixlnd.Checks.csproj -- store "$PWD" /absolute/fresh/output
```

Run each restore/build/check separately using the restart plan's **2 GiB / zero swap /
180 s** user-service wrapper and an outer timeout allowing cleanup. On this host the pinned
SDK is `/nix/store/lzya0qfd42l8rfqh9r27pc9hqwfc9pa5-dotnet-sdk-wrapped-8.0.427/bin/dotnet`.
No command here dispatches the legacy full gate. `simulation` comprises `world`, `movement`,
`progression`, `combat`, `encounters`, `ambient`, and `consumables`; those groups can also run individually.

## Host and native view seam

```csharp
var catalog = Catalog.LoadDirectory("ontology/instances");
var authority = new Expedition(catalog, seed: 26879);
var hero = authority.CreateHero("hero-id", "human", "warrior", "Alice");
authority.Move(hero.Id, new MovementIntent(1, 0));
authority.Advance(1.0 / 60);
ExpeditionCheckpoint detached = authority.CaptureCheckpoint();
var resumed = Expedition.FromCheckpoint(catalog, detached);
resumed.SetConnected(hero.Id, true);
```

Use `Pixlnd.Domain.Simulation` and `Pixlnd.Domain.Generated`. The authority is single-writer;
network/UI callers enqueue intentions on that writer, never mutate generated portable records.
All logical positions are double-precision **feet positions**, Y-up; views subtract their
local origin. `HeightAt` is the authoritative half-open unit-column query: evaluate the
existing blend at `(floor(x),floor(z))` and floor the final top, shared by movement, mesh
and native collision. `Position.ToString()` emits scalar coordinates only. `Portable`, `Plan`, `Geometry`, `Item`, and checkpoint outputs are detached copies.
Read-only dictionaries expose runtime actors with internal-only state setters.

- Geography: `EnsureLand(x,z)`, `Generator.LandAt`, `HeightAt`, `Generator.SurfaceColor`,
  finite-world bounds and `Generator.Constrain`. Sampling does not allocate lands; visited
  lands publish the whole village/six-site plan atomically. Occupancy volumes are closed
  `[minimum X,Y,Z,width,height,depth]`; components are `[minimum X,Z,width,depth]`.
- Bodies: `Move`, `Face`/`Aim`, `Climb`, `Block`, `Dodge`; inspect hero position, velocity,
  facing, resources, life state and cooldowns. `ProbeWall` accepts server-owned native face
  normals and distance beyond the capsule. `SweepBody` and `SightBlocked` accept server-owned
  collision/sight queries, **not client-authored transforms or results**. `SweepBody(actorId,from,to)`
  and `ProbeWall(actorId,feet,facing,reach)` identify the exact capsule; `Capsule(actorId)`
  supplies its dimensions. `Navigate(from,target,maximumStep)` may propose a local detour,
  but the authority still enforces the step budget, sweep and line of sight. `Raycast` supplies
  native beam/cursor contact points. Without these adapters,
  pure checks use heightfield movement and clear sight, not native scene collision.
- Fight: `Charge(id,true)` begins a server-timed charge; `Attack(id,true)` releases it;
  `Charge(id,false)` cancels without firing. `Attack(id)` is basic, `UseAbility` requires a
  purchased belonging skill. Enemy `Target`, `Warning`, `WarningUntil`, HP and threat are public;
  projectile views include source/position/type. No player damage path is exposed to clients.
- Loop: `Pickup`, `Equip`, `Unequip`, `SpendSkill`, `UseConsumable`, `CancelConsumable`; rejected transactions preserve ownership
  and money. `Services` returns actual configured village NPC locations. `Shop`, `Buy`, `Sell`,
  `Recover`, `Respec`, `ProposeSleep`, `ConsentSleep` require proximity/ownership as applicable.
  Every proposal member must explicitly accept; membership changes cancel without charge.
- Sites: `Sites`, `ContentObjects`, `SiteContents`, `FreeCaptive`, `SupplierCeiling`,
  `RewardReceipts`. Shared rewards have one pickup winner; designated deaths and mission
  completion issue once per source/cycle. Completed rescues never renew. Midnight waits for
  every connected hero, including dead heroes, to leave all closed volumes; survivors retain HP/threat.
- Storage seam: `CaptureCheckpoint` emits a validated generated graph; `FromCheckpoint` builds
  a new authority or throws, checks current generated geography/populations/stats/contents, and
  restores residents disconnected. Player transient combat state is not portable. The host
  can use `Storage.CheckpointStore` below to persist reward/recipient ownership together. Delivered
  loose ground pickups retire on reload; receipts prevent their reissuance. No offline advancement.

## Atomic checkpoint and portable transfer API

`Pixlnd.Domain.Storage.CheckpointStore` is a Godot-independent, synchronous server API.
Use an explicit **new** save root under the application's `pixlnd-csharp` directory (or an
isolated scratch root in tests); its parent must exist. No default-path discovery, legacy
read/migration or automatic recovery occurs. Nonempty unmarked roots, unknown markers,
symlink/reparse paths and malformed/current-rule-invalid originals reject without replacement.
Hold the store open for the entire server lifetime: an OS file-sharing lock rejects other
cooperating processes, including readers. Calls within one instance serialize; simulation
mutation/capture still belongs on the server's one writer.

```csharp
using Pixlnd.Domain.Storage;
using var store = CheckpointStore.Open(catalog, absoluteNewSaveDirectory);
var authority = store.Load(); // null only before any checkpoint was published
if (authority is null)
{
    authority = new Expedition(catalog, 26879);
    authority.CreateHero("hero-id", "human", "warrior", "Alice");
    store.Save(authority.CaptureCheckpoint());
}
// After an accepted transaction, commit shared receipts and all resident ownership together.
store.Save(authority.CaptureCheckpoint());
store.ExportHero("hero-id", absoluteNewPortableFile); // committed resident only; no overwrite
// For explicit trusted transfer of a different hero; save live progress first.
authority = store.ImportHero(absoluteOtherPortableFile);
// Rebind native physics/session adapters; restored/imported residents are disconnected.
```

The main `checkpoint.json` and retained `previous.json` are generated version-1 graphs.
Unfreed rescues retain their death-time mission class in an undelivered metadata-only
reward record, not an issued package. Delivered loose pickups retire on reload as before.
Nonempty undelivered reward payloads are currently unsupported and explicitly reject;
they are never silently discarded or treated as issued.
Every candidate and existing original undergoes both schema/graph and current runtime
geography/population/stat admission before any backup/temp write. Same-seed different-world
replacement rejects. Same-directory unique temporaries flush to disk before publication:
Linux uses atomic rename plus directory `fsync`; Windows uses write-through `MoveFileExW`.
The prior checkpoint is durably published to `previous.json` first. Unknown/malformed previous
files are not overwritten. Load never silently falls back; explicit recovery must preserve
originals. Crash-left temporaries are ignored, never used as implicit saves or deleted at open.
Local filesystems must support the OS locking/atomic/durability operations; no network-share,
hostile-local-filesystem-race or physical power-cut certification is claimed.

Validation and IO failures throw located exceptions, never report successful saves. On an IO
publication failure, stop mutation and reload before deciding what committed: rename may have
succeeded before a directory flush failed. Never blindly replay a reward. No live authority
is mutated by load/import failure, but post-publication failure can leave a newly visible disk
checkpoint. The dedicated server supplies capability-bound resident reconnect and
last-commit/pending/error transport status. Normal interactive play consumes it; explicit
in-process preview fixtures remain unsaved.

Portable files contain only the generated `PortableCharacterSave` (strict UTF-8 JSON).
Export uses committed state and refuses existing destinations. Import validates current rules,
rejects resident-ID replacement, and commits a new disconnected resident at the target origin
village with empty target-world knowledge/claims. It preserves exact portable gear, progression,
recipes, keys, artifact origins and pet/cage records; it never copies another world's mutable
progress or weakens equipment. Imports are trusted progress, not evidence that it was earned;
server transport authentication/capacity is a separate boundary. The dedicated server's
capability-derived resident IDs are created through its own enrollment; a trusted imported
resident does not automatically gain a reconnect credential. JSON files have an explicit
64 MiB operational admission ceiling, not a gameplay capacity rule.

`StoreChecks` covers two heroes, exact large coins, real shared camp reward pickup and purchase,
survivor HP/threat/provocation, occupied-midnight/exit renewal, completed/unfreed rescues, full
portable and retained future-record graphs, a separate cold reader, second-process lock rejection,
three write-fault exceptions and three abrupt child exits, previous-good retention, originals,
unknown formats, oversize and symlink rejection. Arranged fixtures are not an earned route or
power-cut/Windows acceptance. Run under the bounded service policy above; child processes inherit
its aggregate cap and use explicit output roots.

## Checked coverage and remaining limits

The seven pure check files exercise eight races/four classes/spec0, sparse adjacent lands and
ocean fallback, all-altitude bounds, movement/climbing partitions, literal formulas, real melee,
arrow and mage projectile damage, directional Cyclone, independent DOT, 31 class/spec runtime
activations, costs/cooldowns, XP/skills/equipment, props/traps, real designated camp/rescue kills,
shared pickup/stock, respawn, inn consent, midnight deferral, ambient zone wandering/obstacle
seams, healing consumables, exact rolled-stat persistence and generated checkpoint continuity.
Test-only fixtures arrange positions/progression through internal setters; this is **not** a fresh
player's traversal/earned-progression or visual route receipt.

The isolated [Godot .NET integration](Game/README.md) now implements voxel meshing/collision,
controller/camera/avatars, live HUD/panels, real combat views and native local obstacle detours.
Its focused native checks do not establish complete M1 or a fresh earned six-site route;
independent review remains required. The interactive host/client now uses ENet snapshots.
Audio/full feel, wider cooperative scenarios and Windows/Linux exports remain downstream gates. The managed fallback still uses a
heightfield and collision-checked direct AI steering; native hosts bind the navigation seam. Enemy
combo/passive breadth, non-healing consumables (elixirs/beverages/bombs), final volumetric terrain
and broader hybrid systems remain separate fidelity work; source admission alone does not provide them.
No complete R-WORLD/HERO/FIGHT/SITES/LOOP or M1 end-to-end acceptance is claimed. See the
[restart plan](../docs/csharp-restart-plan.md) and [implementation backlog](../docs/ROADMAP/todo_implement.md).

### Required native obstacle check

In the new Godot project, put an enemy and hero on opposite sides of a collision-bearing
wall inside the simulation radius. Bind sweep/LOS queries to actual PhysicsServer3D geometry.
Over several windup/cooldown periods, assert neither body nor projectile crosses the wall and
hero HP remains unchanged. Move the hero around an open end (ordinary movement), then assert
pursuit/projectile damage resumes. With `Navigate` installed, separately assert a proposed local
detour stays within the configured speed and passes through the opening, not through the wall.
Repeat with a large boss capsule and a small race. The pure wall-lambda test is not this receipt.
