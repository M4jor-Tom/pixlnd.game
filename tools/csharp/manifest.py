"""Deterministic whole-closure coverage and exact source declarations."""
import ast
import hashlib
import json
import sys
from pathlib import Path

import yaml
from linkml_runtime.dumpers import json_dumper

TOOLS = Path(__file__).parent


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def model_dict(element):
    return json.loads(json_dumper.dumps(element))


def expression_literal(slot):
    if slot.equals_expression:
        try:
            return {"expressionLiteral": ast.literal_eval(slot.equals_expression)}
        except (ValueError, SyntaxError):
            pass
    return {}


def inline_range_descendants(gen, slot):
    if gen.schemaview.get_class(slot.range) and (slot.inlined or slot.inlined_as_list or not gen.keys(slot.range)):
        return gen.schemaview.class_descendants(slot.range, reflexive=False)
    return []


def source_bindings(gen, classes, enums):
    root = TOOLS.resolve().parents[1]
    sys.path.insert(0, str(root / "scripts"))
    from ontology_bind import SENTINELS, catalog_definitions

    paths = (root / "ontology/instances").glob("*.json") if Path(gen.schemaview.schema.source_file).resolve() == root / "ontology/schema/pixlnd.yaml" else []
    sources = {p.stem: {"class": p.stem + "-source", "sha256": digest(p)} for p in sorted(paths)}
    if any(source["class"] not in classes for source in sources.values()):
        raise ValueError("Every real source must have a generated root; no raw-copy fallback")
    return {
        "sources": sources,
        "referenceCatalogs": {name: [{"source": source, "path": path, "idPath": id_path}
                                     for source, path, id_path in definitions]
                              for name, definitions in catalog_definitions().items()},
        "referenceEnums": {name: slot.range for name in classes for slot in gen.keys(name) if slot.range in enums},
        "referenceSentinels": [{"class": owner, "slot": slot, "values": sorted(values)}
                               for (owner, slot), values in sorted(SENTINELS.items())],
    }


def build_manifest(gen, docs):
    sv = gen.schemaview
    classes, enums = {}, {}
    for doc in docs:
        for cls in doc.classes:
            classes[cls.source_class.name] = {
                "csharpName": cls.name, "file": f"{doc.name}.cs",
                "declaration": model_dict(cls.source_class),
                "ancestors": sv.class_ancestors(cls.source_class.name, reflexive=False),
                "extraSlots": ({"property": "AdditionalProperties", "csharpType": gen.extra_slots_type(cls.source_class.name),
                                "induced": model_dict(gen.extra_slots(cls.source_class.name))}
                               if gen.extra_slots(cls.source_class.name) else None),
                "slots": {
                    f.source_slot.name: {
                        "property": f.name, "jsonName": f.annotations[0],
                        "csharpType": f.range, "required": bool(f.source_slot.required),
                        "emittedHere": f in cls.fields,
                        "inlineRangeDescendants": inline_range_descendants(gen, f.source_slot),
                        "induced": model_dict(f.source_slot),
                        **expression_literal(f.source_slot),
                    } for f in cls.all_fields
                },
            }
        for enum in doc.enums:
            name = next(n for n in sv.all_enums() if gen.get_class_name(n) == enum.name)
            enums[name] = {
                "csharpName": enum.name, "file": f"{doc.name}.cs",
                "declaration": model_dict(sv.get_enum(name)),
                "values": {v.text: v.label for v in enum.values},
            }
    if set(classes) != set(sv.all_classes()) or set(enums) != set(sv.all_enums()):
        raise ValueError("Whole-schema coverage mismatch")
    for name in classes:
        if set(classes[name]["slots"]) != set(sv.class_slots(name)):
            raise ValueError(f"Induced-slot coverage mismatch: {name}")
    inputs = {}
    for schema in sv.all_schema():
        path = Path(schema.source_file)
        inputs[schema.id] = {
            "sha256": digest(path), "declarations": yaml.safe_load(path.read_text()),
        }
    return {
        "formatVersion": 1,
        **source_bindings(gen, classes, enums),
        "namespace": gen.package,
        "generator": json.loads((TOOLS / "generator-pin.json").read_text()),
        "extensionSources": {
            str(p.relative_to(TOOLS)): digest(p)
            for p in (sorted(TOOLS.glob("*.py")) + sorted(TOOLS.glob("templates/*.jinja2"))
                      + [TOOLS / name for name in ("uv.lock", "pyproject.toml", "generator-pin.json",
                                                   "NuGet.Config", ".python-version")])
        },
        "compilePolicy": {
            name: digest(TOOLS.parents[1] / name)
            for name in ("global.json", "csharp/Directory.Build.props", "scripts/generate_csharp.sh")
        },
        "inputs": inputs,
        "counts": {"classes": len(classes), "enums": len(enums),
                   "generatorClasses": sum(n.startswith("generator-") for n in classes),
                   "designClasses": sum(n.startswith("generator-design") for n in classes),
                   "sourceGeneratorClasses": sum(n.startswith("generator-source") for n in classes),
                   "otherGeneratorClasses": sum(n.startswith("generator-")
                                                and not n.startswith(("generator-design", "generator-source"))
                                                for n in classes),
                   "slots": len(sv.all_slots()), "types": len(sv.all_types()),
                   "schemas": len(inputs)},
        "classes": classes, "enums": enums,
        "slots": {n: model_dict(s) for n, s in sv.all_slots().items()},
        "types": {n: {"declaration": model_dict(t), "csharpType": gen.map_type(t)}
                  for n, t in sv.all_types().items()},
        "boundaries": [
            "Structural generation is not schema, reference or semantic admission.",
            "Source annotations describe reversible binding; raw source binding is a separate stage.",
            "Boolean expressions use lossless JsonElement with induced branch metadata; validate before use.",
            "Fully induced wire classes do not promise CLR ancestry; polymorphic inline ranges require explicit admission.",
        ],
    }
