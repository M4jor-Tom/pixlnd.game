# Whole-schema C# generation and source admission

`bash scripts/generate_csharp.sh` renders the entire imports closure of
`ontology/schema/pixlnd.yaml` into `csharp/Domain/Generated/`. There is no family
whitelist. `--check` generates and compiles a fresh candidate, then compares every
file byte-for-byte, including unexpected stale files, without rewriting the output.
A failed render/compile never replaces the existing output. No generated file is
edited by hand. The legacy generated tree is not involved.

The [typed admission interfaces and coverage](../../docs/csharp-domain-admission.md)
now include restart wire/config declarations and all-41-source roundtrips against the
existing Python binder/native schema. The original M0 source/model barrier is independently accepted; the managed-stage config
extension and runtime remain subject to stage review; see [HANDOFF](../../docs/HANDOFF.md).
`JsonElement` branches are lossless carriers validated at admission, not validation waivers.

## Locked inputs

- `generator-pin.json` pins upstream revision, source-tar and compressed archive hashes.
- `vendor/linkml-csharp-aea76c1.tar.gz` is the complete, unmodified `git archive` of
  that revision, compressed with `gzip -n` (including upstream MIT license).
- `uv.lock` locks the archive and all Python dependencies, including LinkML 1.12.1.
  The environment is project-local; no sibling environment is modified or used.
- `global.json` selects .NET SDK 8.0.427 without roll-forward. Compilation targets
  net8.0/C#12, enables nullable/analyzers, treats warnings as errors, and disables
  shared compiler processes. No NuGet packages are needed for this assembly.
- `PIXLND_CSHARP_GENERATOR=/path/to/linkml-csharp` optionally verifies that sibling's
  HEAD and `git archive` against the immutable input. Generation always uses the
  vendored archive, so artifact-only CI has no home-directory dependency.
- Installed upstream Python/template bytes are checked against the archive before
  generation. The manifest hashes schema inputs, exact declarations, local generator
  sources/templates, lock files and compilation policy, without timestamps/absolute paths.

## Commands

Use the selected .NET SDK on PATH (or set `PIXLND_DOTNET` to its executable), uv,
Python 3.12 and the Python native wheel's C++ runtime.
The root locked C# Nix shell supplies Python 3.12.15; the standalone version-file hint
remains 3.12.14. Both use the same locked dependency set. On Nix, select the existing
wrapped schema Python with `UV_PYTHON`; do not leak its `LD_LIBRARY_PATH` into engine
processes. The generator removes that variable before invoking dotnet.

Run each expensive command **serially in its own bounded cgroup** as specified in the
[plan](../../docs/csharp-restart-plan.md#planned-command-interfaces): MemoryMax=2G,
MemorySwapMax=0, TasksMax=128, RuntimeMaxSec=180. Preserve command/exit/peak-memory
logs and verify child completion. Do not invoke the legacy full gate.

```sh
bash scripts/generate_csharp.sh
bash scripts/generate_csharp.sh --check
uv run --locked --project tools/csharp python tests/csharp/test_codegen.py
dotnet restore csharp/GenerationChecks/Pixlnd.GenerationChecks.csproj \
  --locked-mode --disable-parallel --configfile tools/csharp/NuGet.Config -warnaserror
dotnet build csharp/GenerationChecks/Pixlnd.GenerationChecks.csproj \
  --no-restore -m:1 /nodeReuse:false -warnaserror -p:UseSharedCompilation=false
dotnet run --no-build --no-restore --project csharp/GenerationChecks/Pixlnd.GenerationChecks.csproj
# Separate bounded groups; the oracle output must be a fresh absolute scratch directory.
uv run --locked --project tools/csharp python tests/csharp/source_oracle.py --output /absolute/fresh/oracle
dotnet restore csharp/Checks/Pixlnd.Checks.csproj --locked-mode --disable-parallel \
  --configfile tools/csharp/NuGet.Config -warnaserror
dotnet build csharp/Checks/Pixlnd.Checks.csproj --no-restore -m:1 /nodeReuse:false \
  -warnaserror -p:UseSharedCompilation=false
dotnet run --no-build --no-restore --project csharp/Checks/Pixlnd.Checks.csproj \
  -- domain "$PWD" /absolute/fresh/oracle
dotnet run --no-build --no-restore --project csharp/Checks/Pixlnd.Checks.csproj -- saves
```

The Python tests compare class/enum/type/global-slot/schema and every induced-slot
set against the **live** SchemaView, not fixed counts. The BCL executable checks
compiled properties against the embedded manifest, every enum label, actual typed
integer literals beyond int32/int64/2^53, presence/null, unions, keyed maps, reference
IDs and ordered collections. It does not read or write any old save.

## Mapping contract

- Canonical names and explicit aliases remain unchanged in JSON/metadata. Only C#
  identifiers are normalized. Missing aliases do not introduce implicit underscore
  JSON names. Normalized collisions fail, including case-insensitive type/file names.
- Every schema integer maps to `BigInteger`, including identifiers and inherited
  fields. `DomainJson.CreateOptions()` parses/writes numeric tokens directly without
  a float step and rejects strings, fractional and exponent tokens for integers.
- Boolean slot expressions map to `JsonElement` with complete induced branch metadata.
  No object/numeric branch is stringified. Branch/reference/conditional validation
  is a separate admission responsibility.
- Each class emits **all fully induced slots**, including mixin/inherited fields.
  There is no mutable CLR inheritance: writable narrowing, child aliases and child
  requiredness cannot be represented faithfully by inherited C# properties. Ontology
  ancestry/mixins remain in the manifest; CLR assignability is not promised.
- `inlineRangeDescendants` flags polymorphic inline ranges, represented by `JsonElement`
  carriers rather than narrowed base instances. Admission checks the declared base/descendant
  shapes; callers can explicitly load the chosen generated type. Unknown fields fail rather
  than silently erasing subtype payloads. Branch declarations retain their own ranges as well.
- Class references with a declared identifier/key remain typed IDs, never expanded
  objects. Inline keyed collections are `Dictionary<string, T>`; explicit inline
  lists and other multivalues are ordered `List<T>`. Keys and bodies remain separate
  until validated. Source-map and positional-tuple annotations drive `SourceBinding`;
  structural serialization alone is not source binding or admission.
- Required properties use C# `required`; optional properties use `Optional<T?>` so
  absence differs from explicit null, zero, false and empty lists/maps. Requiredness
  is structural, not a claim that non-null/reference/semantic rules are enforced.
- `DomainJson.CreateOptions()` provides exact raw enum labels, integer/presence
  converters and unknown-field rejection. Dates/URIs retain lexical strings for
  subsequent admission; schema float/double/decimal retain upstream numeric mappings.

The current closure has 706 classes, 40 enums, 25 types and 1,888 global slots over
231 schemas. All 197 `generator-*` classes are present: 123 `generator-design*`, 36
`generator-source*`, 38 other generator helpers/selected components. Six classes have
typed `extra_slots` dictionaries; declared rectangular arrays retain their dimensions.
These are receipts, not a cap: coverage tests compare exact sets to the live schema.

The default C# gate uses `scripts/csharp_python.sh`: it sets the shell-provided
`PIXLND_SCHEMA_LIBRARY_PATH` only around locked schema Python, including existing
virtual environments. Engine services remove `LD_LIBRARY_PATH`; candidate dotnet
compilation also removes it. No global or sibling environment is modified.
