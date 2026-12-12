# Native expedition view

Godot **4.7.2 .NET**, SDK **8.0.427** (`global.json`), generated/admitted whole-domain
`Pixlnd.Domain` and its simulation. This isolated project never loads the root Godot
project, GDScript or legacy saves. All 41 source JSON files are copied to the assembly's
`Data/` directory by the build and admitted before creating a world. Native tick rate and
catch-up ceiling come from admitted `design.frame-budget`, not copied engine defaults.

Normal play now uses a **snapshot-only interactive client** and a separate dedicated
ENet authority for Solo, Host and Join. No unsaved embedded hero is created by the
normal entry point. The old in-process preview remains only for explicitly selected
native fixture checks below. This is scoped Linux frontend integration, not complete
M1/M2/M3, full-route, Windows or exported-distribution acceptance. The historical
party-snapshot cause remains UNKNOWN in [HANDOFF](../../docs/HANDOFF.md).

## Build and play

Put the pinned SDK and matching .NET Godot on PATH; verify `dotnet --version` and
`godot-mono --version`. Use the real Mono package executable on Nix, not a wrapper that
prepends another SDK. Remove the host's incompatible `LD_LIBRARY_PATH` from engine runs.
Keep NuGet packages project-local (ignored); `Game/NuGet.Config` permits only the public
feed and the checked lock pins the three engine packages. The Godot SDK version is
explicit in the project file.

```sh
export NUGET_PACKAGES="$PWD/tools/csharp/.nuget/packages"
# Run restore and build as separate bounded commands, per the restart plan.
dotnet restore csharp/Game/Pixlnd.Game.csproj --locked-mode --disable-parallel \
  --configfile csharp/Game/NuGet.Config
dotnet build csharp/Game/Pixlnd.Game.csproj --no-restore -m:1 /nodeReuse:false \
  -p:UseSharedCompilation=false -warnaserror
env -u LD_LIBRARY_PATH godot-mono --path csharp/Game
```

### Player steps

1. Open `csharp/Game/project.godot` in the matching .NET editor and Run, or use the
   command above. Self-contained Windows/Linux candidate archives now live under
   `build/csharp/`; see [player/extraction instructions](../../docs/csharp-playing.md).
   Their executable uses the same launcher without a source-project path. Linux
   extracted authority/data/profile checks pass, but the windowed vendor interaction
   and native Windows acceptance remain blocked/unverified; these are not releases.
2. Pick race/class/gender/name/hair and a seed. Scroll the launcher to its buttons.
   **Solo · NEW hero** starts a loopback-only dedicated child and durably enrolls the
   selected hero. **Host · NEW hero** does the same on the entered bind address.
   The default bind is loopback; for friends select your trusted LAN interface or a
   secure tunnel. Give friends your reachable IP/DNS and the separate UDP port.
   **Join · NEW hero** creates a resident at that address, not a local preview hero.
3. **Resume at saved address** selects the displayed exact endpoint/world/hero.
   **Start local world + Resume selected hero** restarts the selected local world
   folder before reconnecting. Use the same folder, bind address and saved port; seed does not
   identify a world. A wrong world, unavailable server, busy hero or invalid profile
   is an error, never permission to silently create a replacement. Multiple saved
   heroes/worlds at one endpoint remain separate dropdown entries.
4. Escape → **Save now** waits for the server acknowledgement. The always-visible
   SAVE strip distinguishes the last committed revision from newer pending state.
   **Save + Leave** / **Save + Quit** wait for durable leave and owned-server shutdown.
   Closing the window uses the same path. Leaving an owned Host stops its guests too.
5. Restart the application and Resume. New C# worlds live in the custom application
   user directory's `worlds/<local-name>/checkpoint.json`; private capabilities live
   in `profiles/`, with per-launch server logs below `profiles/server-logs/`.
   Both actual directories appear in the launcher. Back them up privately together.
   Linux profile files are created mode0600 (directory0700); losing the capability
   loses automatic reconnect access. Do not edit/share capability JSON or logs publicly.
   Corrupt/inaccessible profiles show a visible error and preserve original bytes;
   restore a trusted private backup rather than resetting the hero.

ENet is unencrypted: **trusted LAN or secure tunnel only**. Do not expose bare bearer
credentials publicly. This does not configure firewalls, secure WAN admission or NAT.
`--client-dir=/absolute/fresh/path` isolates profiles, local worlds and launcher logs
for tests; it never discovers/migrates old runtime saves.

Creation uses all eight admitted playable races/four classes, initial specialization
zero, gender, ASCII name and hair RGB. Full appearance/animation remains incomplete.

- WASD moves relative to mouse orbit; Shift sprints; Space jumps/swims up; wheel zooms
  through third person to first person. E resolves service, pickup, detach or native wall
  grab exactly once. W/S climbs vertically; A/D moves along the face. Stamina/collision
  and all attack costs are authority-owned.
- M1 basic attack; M2 held eligible block + special charge/release; M3 moving dodge;
  purchased class abilities on 1–4/R; Q uses the selected bag consumable.
- B inventory, X skills, M boundary/player-only overview, F1 help, Escape closes the
  active panel or opens the live menu, F3 cycles profiling. Focus/modal entry cancels
  held movement/block/charge; closing requires fresh input. Map preserves committed
  movement while blocking new requests. Item/skill selection never transacts;
  explicit Equip/Use/Spend/Buy/Sell buttons do.
- Explore the generated village, ruins, camp and four rescue sites. Enemy warnings,
  native terrain/ruin/rubble/prop collision, projectiles, trap phases, shared drops,
  captive goals, inn recovery/consent and vendor/trainer transactions consume real
  authority state. Goals/captives is an explicit pointer panel, not a new E binding.

Tab quick-selector, lamp/pets/crafting/chat and broader hybrid controls are not implemented;
no historical key fallback is implied. Audio/complete feel bundles, full appearance,
advanced terrain/settlement art and an earned fresh six-site route remain pending.

## Separate native checks

Use one fresh absolute artifact directory per command. Each expensive command runs
serially under the restart plan's **2 GiB / zero swap / 180 s** service cap, 170 s payload
and cleanup/outer margin. Never dispatch the legacy gate. Assertions/exceptions quit
nonzero; ordinary headless tests never await a render signal. Explicit
`--headless -- --test=windowed` rejects immediately rather than pretending to capture.

```sh
# Substitute an existing absolute isolated directory for each invocation.
godot-mono --path csharp/Game --headless -- --test=world --save-dir=/absolute/fresh/world
godot-mono --path csharp/Game --headless -- --test=geography --save-dir=/absolute/fresh/geography
godot-mono --path csharp/Game --headless -- --test=controls --save-dir=/absolute/fresh/controls
godot-mono --path csharp/Game --headless -- --test=combat --save-dir=/absolute/fresh/combat
# Real rendering + native viewport controls, not headless rendering:
godot-mono --path csharp/Game -- --test=creation --save-dir=/absolute/fresh/creation
godot-mono --path csharp/Game -- --test=windowed --save-dir=/absolute/fresh/windowed
godot-mono --path csharp/Game -- --test=combat --save-dir=/absolute/fresh/fight
```

`WorldSceneChecks` uses the real production mesher (two voxels expose ten faces), ray
hits across a chunk seam, capsule movement/jump/climb/drain/detach and camera collision.
`GeographySceneChecks` uses the negative million-block ocean fallback, dry native top,
large-race real physics-tick jump/descent/contact, and a distinct long-sweep non-crossing
check. The observed 8 m sweep gap is retained separately, not called penetration or
assigned a diagnosed cause. `InputSceneChecks` checks live panels/map/focus and F3.
`CreationSceneChecks` clicks the actual native Create button with generated selections.
`CombatSceneChecks` binds real wall/sweep/LOS and tests small/boss capsules, arrows stopped
by the wall, a speed-bounded native detour, ordinary open-end movement, resumed damage,
actual kill XP/shared pickup and explicit earned point spending.

The combat fixture removes other enemies through an admitted generated checkpoint; it
is labelled **ARRANGED NATIVE TEST FIXTURE**. It is not an earned six-site expedition.
Inputs are native viewport events, not human/hardware usability or WAN evidence.
Windowed checks save actual viewport PNGs including HUD; headless checks save no image.

## Dedicated authority and client transport

```sh
# Parent directory exists; explicit new/marked C# root only, never a legacy save path.
# --listen defaults to all interfaces; select the appropriate trusted interface explicitly.
env -u LD_LIBRARY_PATH godot-mono --headless --path csharp/Game -- --server \
  --listen=127.0.0.1 --port=12345 --max-players=4 --seed=26879 \
  --save-dir=/absolute/pixlnd-csharp/world-one
# Separate aggregate 3 GiB / zero swap / 240 s service, pinned tools on PATH:
python3 tests/csharp/run_coop.py --output /absolute/existing-empty/coop
# Same aggregate cap; minimized late join with only valid movement/save/leave:
python3 tests/csharp/run_coop.py --party-only --output /absolute/existing-empty/party
# Focused valid-action save/both-depart/both-rejoin regression (no negative protocol probes):
python3 tests/csharp/run_coop.py --lifecycle-only --output /absolute/existing-empty/lifecycle
# Separate 2 GiB / zero swap / 180 s services:
godot-mono --headless --path csharp/Game -- --test=protocol --save-dir=/absolute/test-artifacts
godot-mono --headless --path csharp/Game -- --test=server-physics --save-dir=/absolute/test-artifacts
```

`ServerSession` owns one store and one simulation for its lifetime. It validates/adopts
all residents before listening; malformed saves abort without fallback or replacement.
Each connected hero has an independent origin-relative native physics world and a
complete server-built simulation collision halo, including settlement/ruins and live
props/rubble. Sweep, wall, LOS/ray and local navigation remain server-owned. Disconnected
regions retire; shared geography, enemies, drops, stock, clock and progression do not
become separate worlds. Default capacity follows the canonical four, configurable up to
the ENet operational limit; this is not a large-capacity performance qualification.
PvP remains off; requesting `--pvp=true` rejects rather than pretending it is supported.

`ClientSession.Connect(host, port, catalog, credential?, race, classId, name)` supports
ENet's IP/DNS endpoint interface. It exposes `Welcome`, detached `Latest`, save status,
acknowledgements and `Received`; after `Close`, the same node can connect with a fresh
binding/sequence. An accepted `leave` closes after its durable acknowledgement. Creation hello can additionally supply generated gender
and three hair RGB components through the typed greeting overload. `Request(ClientMessage)`
binds the server session and next sequence automatically. Actions cover `move` (X/Z,
Vertical, Sprint, Jump, JumpHeld), `aim` (unit components), `dodge`, held `block/charge/climb`,
`attack/special_attack/ability`, `pick_up/free_captive`, `equip/unequip/spend_skill`,
`consume/cancel_consumable`, `shop/buy/sell/recover/respec`, inn propose/accept/refuse/cancel,
explicit `save` and graceful `leave`. Slots, bag indices, service/offer/drop/ability/site
IDs are selectors, never ownership assertions or client-authored outcomes. No client
actor ID, position, money, hit, inventory, checkpoint or filesystem path is admitted.

The strict version-one envelope is defined by `SessionProtocol.cs` (case-sensitive JSON
property names); generated payloads retain their generated wire names and exact integer
converters. `hello` carries protocol/data compatibility and either creation selection or
a reconnect credential. `welcome` returns server-assigned hero/world/session/seed and, for
creation only, its reconnect capability. Action replies bind sequence, acceptance and
diagnostics; shop replies include authoritative offers. Runtime snapshots include party
appearance/weapons/capsules, interested enemies/warnings, own portable progress/resources/
cooldowns, local site geometry/contents, drops/projectiles/services and unanimous inn state.
They are read-only presentation data, not a portable save or client simulation authority.

Reliable control and reliable, one-in-flight snapshot channels avoid unreliable oversized
fragmentation and unbounded per-peer snapshot queues. Client readiness/snapshot acks are
transport messages, separate from gameplay action sequence. Input packets are at most
4 KiB, snapshots 8 MiB, inputs 120 packets/second; hello/readiness/snapshot consumption
have 10-second deadlines. Clients diagnose connection/admission waits after 10/30 seconds.
Movement/held-defence requests need refreshing within 750 ms;
a UI adapter should submit current movement/aim at no more than 30 Hz each and explicit releases
on focus/modal entry. Ordered reliable delivery is used; prediction/delta replication is
not implemented. Native region construction and store validation still block the one
writer during joins/checkpoints; throughput/latency acceptance remains pending.

The server persists accepted progress/service transactions before acknowledgement,
new/reconnected residents and departures, shared reward receipt changes, a two-simulation-
second progress checkpoint and graceful shutdown. `SaveRevision` identifies this process's
last successful commit; snapshots report `pending` when newer simulation state exists,
not falsely `saved`. A publication/simulation error stops mutation and exits nonzero without
retrying a possibly published reward. `Stop()` is available to the launcher; window-close,
console cancellation and Linux SIGTERM request that same main-thread save/close path.
The server keeps running its configured world clock while empty; stopped time is never added.
A never-enrolled root has no resident checkpoint yet (and reports that on stop); the first
resident enrollment establishes the durable world identity rather than inventing a placeholder hero.

**Credential/security boundary:** capabilities are secret bearer credentials, not portable
characters. Preserve `Welcome.Credential` privately for the next connect; the transport
never sends another peer's capability. The interactive launcher privately stores world-bound capabilities; loss recovery requires a private backup, not automatic reenrollment. ENet here is unencrypted: use only trusted networks
or a secured tunnel, not an assertion of public-Internet secrecy/NAT traversal. See the
[technical record](../../docs/decisions/csharp-session-transport.md).

The smoke runner owns a loopback server and two separate Godot client processes, then
cold-restarts the same saved world, verifies exact progress/feet/ownership, live reconnect,
version/data/capacity/session/replay negatives, and invalid-save original protection. All
children are reaped and their argv/exits/logs retained. The separate dual-region native
fixture tests both terrain rays/capsules and movement at million-block separation. These
are not a human expedition, a full shared combat/inn/loot-contention scenario, Windows
storage/runtime acceptance, WAN qualification or complete M2/M3 acceptance. The minimized
`--party-only` mode starts Bob only after Alice's one-player snapshot; both must observe two
players before normal movement/save, and both must receive a fresh two-player snapshot
before leaving. The full scenario's original waits remain unchanged. Both modes retain
safe per-client JSONL receive timelines (snapshot/action sequences, elapsed, party count,
diagnostics; no credentials), timestamped checks and harness startup/barrier times.
UI/view binding and the Solo/Host launcher now use this transport; their focused checks are below. Independent
review labels one earlier expanded party-snapshot wait's historical cause UNKNOWN: its
Alice diagnostic and packet/ACK timeline were not retained. The current minimized and full
Linux loopback regressions pass separately; no transport behavior repair is claimed. See
[HANDOFF](../../docs/HANDOFF.md#c-party-snapshot-wait--historical-cause-unknown).
Do not treat current passes as historical resolution or human/physical-LAN acceptance.

## Host seam and remaining acceptance

`Main.Install(Expedition, heroId)` replaces an explicit in-process fixture session and resets
its HUD/deadlines; it is not the normal play entry point.
`NativePhysics` binds authoritative sweep, wall, ray/LOS and navigation delegates; only
server-owned geometry may provide these in a network host. Native enemy bodies follow the
configured simulation radius, independently of the larger rendering radius. Immutable view
definitions are cached; content visibility/trap phase use read-only scalar authority queries,
and unchanged native transforms are not rewritten every tick. `Coordinates` keeps logical
doubles and origin-relative native transforms. Terrain tops use `Expedition.HeightAt`
without reimplementing its rounding; zone mesh queries include a neighbour halo, avoiding
internal seam faces. Zones/scenery/actor/prop views unload outside their local view.

Local navigation has a documented 1024-node ceiling; final volumetric terrain and long
labyrinth navigation remain backlog. Native world-edge/long-travel characterization,
complete real-device controls/accessibility, full skill/weapon/goal route coverage and
independent native review remain required. Dedicated transport/store integration now exists
above with interactive binding; broader cooperative scenarios, full C# gate acceptance and
Windows/Linux packaging still require separate acceptance. No full RPG acceptance follows
from these focused checks or the in-process preview.


## Snapshot client checks

Use one aggregate **3 GiB / zero swap / 240 s** service per invocation (225 s payload),
explicit pinned PATH and a fresh absolute output root. No legacy full gate.

```sh
python3 tests/csharp/run_interactive.py --output /absolute/fresh/viewports
python3 tests/csharp/run_interactive.py --output /absolute/fresh/viewports --resume
# Focused menu/save/leave/live Resume/owned-child-shutdown, without the vendor expedition:
python3 tests/csharp/run_interactive.py --output /absolute/fresh/lifecycle --lifecycle-only
# Separate fresh root; real Solo button and its dedicated child:
python3 tests/csharp/run_interactive.py --output /absolute/fresh/solo --solo
# Separate ordinary 2 GiB/180 s service with an existing fresh output directory:
godot-mono --path csharp/Game --headless -- --test=client-profiles --save-dir=/absolute/fresh/profiles
```

The windowed regression drives actual Host/Join/Resume buttons and viewport controls.
Two independent processes bind the real server-created identity, render remote avatars,
open inventory/skills, unequip an actual starter weapon, walk to a real vendor, explicitly
sell it for coins, show saved/pending status and save/leave. The guest reconnects to the
still-live host. A separate cold run restarts the owned dedicated child and compares exact
hero/world/portable progress and feet before further actions. Native pointer/key/mouse
injection is **not human/hardware/physical-LAN acceptance**. The store is not arranged and
there are no fixture rewards, teleports or local progress edits. This is an equipment/sale
loop, not an earned kill/loot/skill-point or complete six-site expedition demonstration.
Profiles checks reject wrong-world/hero bindings and credential derivation, retain original
bytes, check Linux permissions and exercise visible malformed-profile errors. Process argv,
exits/reaping, safe receive timelines, actual HUD captures and server logs are retained.

Direct snapshot poses currently have no prediction/interpolation. Complete appearance,
audio/feel, broader controls, full combat/loot/skill/site route and cooperative contention/
inn coverage, human LAN use, Windows credentials/storage and exported binary tests remain
pending. Current passes do not resolve the historical sync UNKNOWN or grant release acceptance.

## Current default checks

The root launcher and hooks/CI now select this .NET project. From the checkout use
`nix run .` or enter `nix develop --no-update-lock-file`; the source launcher builds
with locked SDK/engine versions before opening this project. The explicit `legacy`
shell/root project remain separate. See [quality checks](../../docs/quality-checks.md)
for the serial bounded `scripts/check_csharp.sh` groups and retained failures.
The retained full co-op cold-phase reconnect assertion and shared directory-lint timeout
are blockers, not suppressed or retroactively accepted; a later instrumented co-op pass
without transport repair does not establish their cause. The focused frontend lifecycle
completes after the async child-drain fix, but strict native focus/V-Sync diagnostics and
active vendor-approach failure still block acceptance; see HANDOFF. Artifact preparation has a
manual read-only CI seam; packaged Windows/Linux/native acceptance is still separate.
