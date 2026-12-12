# Godot .NET and generated C# domain

## Selected toolchain

Use **Godot 4.7.2 .NET**, `Godot.NET.Sdk/4.7.2`, C# 12 and `net8.0` for the
restart. Pin .NET SDK **8.0.427** in project-local `global.json` with roll-forward
disabled. The existing GDScript implementation, its root `project.godot`, generated
files and saves remain intact; it is not the source of the new gameplay implementation.
Default launch/build/check entry points will select the new project explicitly at
`csharp/Game/project.godot`. This is a technical cutover, not a change of
[hybrid rules](../../ontology/domain/1_Scope.md).

Use the read-only `~/repos/linkml-csharp` generator at
`aea76c127cb05bb5afc0aee1a09144b788795c6f` (package 0.1.0, LinkML 1.12.1).
Build a project-local locked environment from an immutable archive of that revision;
never install into or modify the sibling checkout. Generated domain classes form a
Godot-independent `csharp/Domain/Pixlnd.Domain.csproj` assembly. Generate the **entire**
`ontology/schema/pixlnd.yaml` imports closure, including design, literal source,
logical relationship and save classes, before introducing gameplay code.

## Generation and admission

A narrow project-local extension in `tools/csharp/pixlnd_csharp_generator.py` uses
that generator's API/templates. It must provide schema-driven identifier normalization,
lossless integer types, boolean-range representation and source/JSON metadata where
the upstream structural mapping cannot represent this schema faithfully. Normalize
hyphens only in C# names, never in canonical IDs, JSON names or references. Preserve
upstream collision failures after normalization. Use `System.Numerics.BigInteger` for
unbounded schema integers; bounded integer mappings must cover their induced type/slot
bounds without narrowing inherited fields. Mapping all schema integers to BigInteger is
also valid and avoids narrowing. Parse/write integers without a floating-point step.

A generation manifest maps every source class, enum, slot and declaration to its C#
representation and records input hashes and generator revision. Native schema validation,
reference resolution, source-map binding and domain semantics are distinct responsibilities:
the generator is not a LinkML runtime. A lossless boolean union carrier may use JsonElement
with branch metadata and validation; it must not stringify object/numeric payloads.
Generated bindings preserve aliases, keyed maps, ordered positional tuples, raw enums,
references by ID, optional absence and explicit null distinctions. Wire classes emit all
fully induced slots rather than writable CLR inheritance, which cannot preserve narrowed
collection types, child aliases and child requiredness. Keep ontology ancestry/mixins in
the manifest; CLR assignability is not promised. Flag polymorphic inline ranges for explicit
loader admission rather than silently erasing subtype fields. No manual generated edits,
subset export or parallel handwritten ontology models are permitted.

The runtime consumes generated types plus generated metadata, never arbitrary strings of
formula code or hand-copied balance constants. Implement approved formula semantics in
small C# functions, with typed configuration injected from the admitted catalog. The
[validation contract](../../ontology/domain/5_Constraints.md) remains authoritative;
JSON Schema's documented ceilings are not gameplay permission or a validation waiver.

## Runtime, storage and transport

- Use a separate Godot project under `csharp/Game/` so scans/imports cannot accidentally
  activate legacy autoloads or overwrite their cache/save paths. Mesh visible voxel faces
  by zone rather than allocating a Node per block. Use logical double-precision world
  positions and origin-relative native transforms for the large canonical world.
- Use Godot ENet/UDP with a dedicated authoritative server. Solo and Host launch the same
  headless server locally; clients send intentions and receive outcomes. Default port is
  12345, configurable. Reliable ordered control/transactions and sequenced movement/state
  use separate channels. Protocol/version and ontology-hash mismatch reject before import.
  No client-authored hits, money or authoritative transforms are accepted.
- Use schema-declared restart save envelopes, System.Text.Json and validation-before-write.
  A single server checkpoint atomically contains shared world and resident portable heroes,
  preventing cross-file reward/character divergence. Export portable characters separately
  only from committed state. File replacement stays on the same filesystem; single-writer
  locking and a retained previous-good checkpoint prevent concurrent overwrites/data loss.
  Store under a new `pixlnd-csharp` user directory, with explicit scratch save paths in tests;
  never read or rewrite legacy `world.json` or databases automatically. See
  [ownership and lifecycle](../../ontology/domain/3_Classes.md#save-data).
- A server-issued unguessable reconnect credential binds a resident hero ID to its returning
  client. Credentials are local private files, never gameplay imports or logs. This prevents
  accidental/unauthorized same-server identity takeover, not cheating by trusted portable
  imports. No central progression service, global concurrency guarantee or hostile-Internet
  encrypted-transport claim is made. Friends connect through reachable IP/DNS or their own
  existing private network; the game does not configure routers, firewalls or a relay.

## Checks and desktop packaging

Use SDK analyzers, warnings-as-errors, `.editorconfig` and `dotnet format --verify-no-changes`
for handwritten C#. Exclude generated formatting, not generated compilation/errors. Small
BCL-only executable checks cover the pure domain; Godot .NET scenes cover native behavior
and independent server/client processes. Keep Python/schema and data sanity checks where
applicable; replace GDScript-specific format/lint/headless requirements for the new project.
Never restart the unsafe legacy full local gate.

Export with matching **.NET** editor/templates for Windows x86-64 and Linux x86-64.
Distribute the complete self-contained export directories as ZIP/tar.gz, including .NET
assemblies/runtime and data, not just the executable or embedded PCK. Neither platform
requires an SDK installation. Artifact-only CI performs native smoke tests on both OSes;
no rolling-release publication, tag movement or push is part of this selection.

The [whole-domain generator and assembly](../../tools/csharp/README.md) and
[typed source admission](../csharp-domain-admission.md) are implemented and M0 source/model verification is accepted. Managed simulation consumes
the admitted model; native gameplay and build/export validation remain pending. The
[restart plan](../csharp-restart-plan.md) defines their gates. Structural generation alone does not unlock gameplay.
