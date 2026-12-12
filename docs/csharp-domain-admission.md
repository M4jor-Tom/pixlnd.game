# C# domain admission

M0 source/model verification, final drift exit qualification and independent review are
accepted. No native gameplay, save-store, network or platform acceptance is claimed.
Current pending work is in [HANDOFF](HANDOFF.md); the [restart plan](csharp-restart-plan.md)
retains the later acceptance gates. Legacy gameplay, generated GDScript and saves are untouched.

## Caller interfaces

```csharp
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;

Catalog catalog = Catalog.LoadDirectory("ontology/instances");
RacesSource races = catalog.Get<RacesSource>("races");
GeneratorsSource generators = catalog.Generators;
double climbReach = generators.Design.Movement.Climb.Reach;
string admittedDataHash = catalog.DataHash;

ExpeditionCheckpoint checkpoint = catalog.ReadBound<ExpeditionCheckpoint>(
    "expedition-checkpoint", checkpointJson);
IReadOnlyList<string> errors = catalog.ValidateBound("expedition-checkpoint", checkpoint);
```

- `LoadDirectory` / `LoadSources` require every manifest-declared source; unknown source
  files cannot fall back to raw copies. Admission accumulates located errors and throws
  `DomainAdmissionException.Errors`; no partially admitted catalog is returned.
- `Get<T>` requires the exact generated source-root type and returns a fresh typed copy.
  Caller mutation cannot change the admitted input. `ExportSource` reconstructs source JSON
  from the generated objects, not a retained raw document. `DataHash` covers the embedded
  manifest and admitted source content; changed admitted data changes the hash.
- `ReadBound<T>` / `ValidateBound<T>` check the schema-class/type pairing, declared wire
  constraints, available references and the implemented root-specific predicates. Reference
  contexts for portable/checkpoint graphs are built separately from source definitions.
  Missing contexts and unsupported executable expressions reject rather than silently pass.
- `DomainJson.CreateOptions()` is the structural serializer, **not an admission API**.
  `SourceBinding.Bind/Unbind` are reversible transformations, likewise not admission by themselves.

## Source conventions and generated shapes

`tests/ontology_source_contracts.py` remains the independent source-map oracle. C# follows
its YAML annotations: keyed entries, nested map paths, ordered tuples, literal reference
prefixes, map unions and explicit-null markers. The catalog-reference inventory is generated
from the existing `scripts/ontology_bind.py` utilities, including body-ID paths, combined
source tables and identifier-enum catalogs. There is no parallel handwritten ontology model.

The full live closure currently contains **706 classes, 40 enums, 25 types and 1,888 global
slots across 231 schemas**, including all 197 generator-prefixed classes. The manifest maps
all fully induced slots and hashes inputs; counts are receipts, not an export whitelist.
The generator emits typed additional-property dictionaries for the six `extra_slots` classes
and nested lists for declared array dimensions. All generated files remain generator-owned.

C# integers are `BigInteger`, parsed/written without a floating-point intermediary. Optional
presence distinguishes absence, explicit null, zero, false and empty containers. JSON aliases
and raw enum labels remain exact. Boolean-range and polymorphic-inline carriers use
`JsonElement` with generated branch metadata; loaders validate those branches before use.
Polymorphic payloads can be explicitly loaded with `ReadBound<T>` for the chosen schema class.
No CLR inheritance/assignability is promised by the fully induced wire classes.

LinkML keyed bodies may omit their implied identifier. The keyed-map converter supplies the
typed key and remembers only its presence, not a raw payload; unchanged implied keys are
omitted on output, explicit keys remain explicit, and changed/mismatched keys are rejected.

## Focused coverage

| Requirement / boundary | Runnable evidence |
|---|---|
| Whole live class/enum/type/global-slot and induced-slot coverage, naming collisions, deterministic generation, aliases, integer/union/array/extra-slot mapping | `tests/csharp/test_codegen.py` (13 passing tests retained); `csharp/GenerationChecks/Program.cs` checks all compiled types/properties/enums |
| Every real source raw→bound→generated object→bound→raw, without ID expansion or raw-copy fallback | `tests/csharp/source_oracle.py` uses the existing binder/native JSON Schema; `csharp/Checks/DomainChecks.cs` compares all 41 retained bound files, source sets and recursive values |
| Required source/design, unknown fields, wrong containers/unions/conditional payloads, tuples, collection membership, ranges, patterns and enums | `DomainChecks`, `SaveChecks`; manifest-driven `Validation.cs` |
| Located unresolved IDs and missing contexts; sandstone remains a material, resource kind and quantity 1–3 | Shared Python catalog utilities and `tests/test_ontology_bind.py`; `DomainChecks`; `SaveChecks` deposit-harvest cases |
| Definition semantics | Hybrid default, pet-food reciprocity/source subtype, required movesets, named cross-config predicates; malformed semantic inputs and earlier-error retention are negative-tested |
| Actual generated objects | `ValidateBound` rejects mutated typed config/keyed identities; admitted catalog copies remain isolated |
| Exact numeric/presence shapes | Integer literals 2147483648, 4294967295, 9007199254740993, save upper bound 9223372036854775295, signed-int64 limits and wider unbounded witnesses; fraction/exponent integer negatives; null/absence, aliases, ordered tuples, keyed bodies and rectangular matrices |
| Portable/checkpoint wire ownership | Two resident heroes, exact seed/coins, foreign-world artifact provenance, matching locations, unique IDs, personal world/source/travel/lore references, owned active pet; partial graphs/transient portable HP reject |
| Saved equipment boundary | Wrong spec/class, illegal slots/key-body/handedness, two-handed conflicts and cube capacity; independently empty hands remain legal |
| Session wire boundary | Closed intent kinds and conditional payloads, version/hash shape, explicit proposal membership/consent subsets; no client-authored hit intent |

Use the bounded commands in [tools/csharp](../tools/csharp/README.md), separately and serially.
The source oracle writes only to an explicit fresh absolute scratch directory. Pure checks
use source JSON and in-memory restart fixtures; they never read or write legacy saves.

## Remaining boundaries

These are source-definition and selected wire/graph admission checks, not an implementation
of every runtime/generator constraint in §5. Logical executable predicates without an
implemented evaluator fail closed. Concrete known-recipe admission uses named refining and
consumable recipes; source family descriptions are not fabricated concrete recipe identities.

The [managed simulation](../csharp/README.md) now implements and checks logical
geography/populations, movement/climbing, combat, transactions and generated checkpoint
graphs. Those pure checks are not native M1 acceptance. Protocol authentication/replay/capacity, actual shared-clock consent
and server authority remain M2. Cold checkpoint IO, locking/atomic replacement, previous-good
protection, generated-world/current-rule lifecycle validation and reward/reset continuity remain
M3. Save wire acceptance does not prove earned progression or valid procedural geography.
C# default-gate cutover and native Windows/Linux packaging remain M4. None of these later
obligations is silently marked complete by the passing pure-domain checks.
