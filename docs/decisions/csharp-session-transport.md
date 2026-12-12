# C# session transport and native authority

The isolated [C# expedition](../../csharp/Game/README.md#dedicated-authority-and-client-transport)
uses a standalone Godot `ENetMultiplayerPeer`, polled on the authority's main thread.
It is not attached to `SceneMultiplayer`: packets are bounded strict UTF-8 JSON with
known scalar envelopes and generated payloads. No RPC, Variant object decoding,
polymorphic type names, remote save paths or client checkpoint import is involved.
Gameplay authority and ownership meanings remain in
[the canonical multiplayer/save contract](../../ontology/domain/3_Classes.md#multiplayer-mode).

Each connected hero has an origin-relative `SubViewport` with its own native `World3D`.
Server-generated collision geometry covers its simulation halo; the shared authority's
sweep, wall, ray and navigation callbacks select the nearest connected hero's region.
This duplicates nearby peer geometry but keeps separated peers out of a single
large-coordinate float physics space. Region building and validated checkpoint IO
remain synchronous; this is not a join-latency or high-capacity performance claim.

Reconnect capabilities are server-minted random 256-bit bearer secrets. A resident's
server-issued ID contains the SHA-256 digest of its capability, so ownership survives
checkpoint replacement/restart without a second, non-atomic credential database.
Only possession of that capability can reconnect its disconnected resident; active
sessions have separate random bindings and ordered action sequences. New residents
are committed before issuing the capability. Losing the capability loses automatic
reconnect access; it is not portable progress or an account recovery service.

ENet is **not encrypted** here. Use trusted networks or a separately secured tunnel;
this stage does not qualify public-Internet credential secrecy or WAN admission.
Clients must retain capabilities privately before treating creation as recoverable.
The transport exposes the capability to its caller, not to logs or snapshots. The
interactive client atomically writes private reconnect records keyed by normalized
endpoint, world identity and hero identity. It checks the admitted world/hero against
the selected record, never silently enrolls a replacement on reconnect failure, and
retains originals on errors. These files are bearer secrets, not public save exports;
Windows filesystem protections remain a native validation obligation.

Snapshots use a separate reliable ENet channel with at most one outstanding snapshot
per peer and an explicit acknowledgement/readiness handshake. Full interested-land
snapshots avoid a second mutable replication model; their byte ceiling, consumer timeout
and input quotas fail closed. These operational limits are not gameplay formulas.
Delta replication, encryption, production admission and native Windows acceptance are
not established by the Linux loopback smoke checks.


Normal Solo/Host launches the same executable as a separate headless dedicated child.
Editor runs supply the isolated project path; exported runs do not depend on source
paths. A private per-launch stop-file routes owned-child shutdown to the server's
main-thread save/close path without PID-only signals. The client waits for durable
leave acknowledgement and owned-child exit before quitting; the host UI states that
leaving stops its guests' server. A stopped server adds no elapsed wall-clock time.

The native interactive view consumes detached snapshots only. A hero-free, never-
advanced Expedition supplies the existing deterministic procedural geometry cache;
compatibility requires the server's seed and admitted data hash. Mutable actors,
contents, drops, services, party, progress and transaction results always come from
ENet; there is no client physics callback or local hero/simulation authority. Camera
collision alone queries presentation geometry. This reuses the established mesher
without a second gameplay implementation; packaged binaries must carry the admitted
Data directory, and exports still require separate platform validation.
