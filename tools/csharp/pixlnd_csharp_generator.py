"""Project-local wire mapping over the pinned linkml-csharp API and templates."""
import json
import re
from copy import copy
from pathlib import Path

from jinja2 import Environment, FileSystemLoader, StrictUndefined
from linkml_csharp.generator import ENV, CSharpGenerator, check_unique, validate_names
from linkml_runtime.linkml_model.meta import SlotDefinition
from linkml_runtime.utils.formatutils import camelcase
from manifest import build_manifest

TEMPLATES = Environment(
    loader=FileSystemLoader(Path(__file__).parent / "templates"),
    undefined=StrictUndefined, keep_trailing_newline=True, trim_blocks=True, lstrip_blocks=True,
)
TEMPLATES.filters.update(ENV.filters)


def identifier(name):
    """Normalize spelling only, never canonical names or JSON keys."""
    result = camelcase(re.sub(r"[^\w]+", "_", name))
    if result and result[0].isdigit():
        result = "Number" + result
    if not result or not result.isidentifier():
        raise ValueError(f"Invalid C# identifier: {name!r}")
    return result


class PixlndCSharpGenerator(CSharpGenerator):
    def get_class_name(self, name):
        return identifier(name)

    def get_slot_name(self, name):
        return identifier(name)

    def map_name(self, name):
        return identifier(name)

    def map_type(self, typ, required=False):
        if typ.uri == "xsd:integer":
            return "global::System.Numerics.BigInteger"
        if typ.uri in {"linkml:DateOrDatetime", "shex:iri", "shex:nonLiteral", "xsd:anyURI",
                       "xsd:date", "xsd:time", "xsd:dateTime"}:
            return "string"  # Preserve wire spelling; lexical validation belongs to admission.
        return super().map_type(typ, required)

    def generate_enum_label(self, value):
        return identifier(super().generate_enum_label(value))

    def generate_enum_objects(self, enums):
        result = super().generate_enum_objects(enums)
        for name, enum in result.items():
            enum.name = identifier(name)
        return result

    def keys(self, name):
        return [s for s in self.schemaview.class_induced_slots(name) if s.identifier or s.key]

    def _scalar_range(self, slot):
        if any((slot.any_of, slot.exactly_one_of, slot.all_of, slot.none_of)):
            return "global::System.Text.Json.JsonElement"
        name = slot.range or self.schemaview.schema.default_range or "string"
        cls = self.schemaview.get_class(name)
        if cls:
            if (slot.inlined or slot.inlined_as_list or not self.keys(name)) and self.schemaview.class_descendants(name, reflexive=False):
                return "global::System.Text.Json.JsonElement"
            keys = self.keys(name)
            if keys and not (slot.inlined or slot.inlined_as_list):
                if len(keys) != 1:
                    raise ValueError(f"Ambiguous reference key: {name}")
                return self._scalar_range(keys[0])
            return self.get_class_name(name)
        if self.schemaview.get_enum(name):
            return identifier(name)
        scalar = copy(slot)
        scalar.multivalued = False
        return super()._get_range(scalar)

    def _get_range(self, slot):
        scalar = self._scalar_range(slot)
        if slot.array:
            for _ in slot.array.dimensions:
                scalar = self.make_multivalued(scalar)
            return scalar
        if not slot.multivalued:
            return scalar
        cls = self.schemaview.get_class(slot.range)
        if cls and slot.inlined and not slot.inlined_as_list and self.keys(cls.name):
            return f"global::System.Collections.Generic.Dictionary<string, {scalar}>"
        return self.make_multivalued(scalar)

    def wire_name(self, cls, slot):
        declarations = [self.schemaview.get_slot(slot.name)]
        for name in self.schemaview.class_ancestors(cls):
            ancestor = self.schemaview.get_class(name)
            declarations.extend([ancestor.slot_usage.get(slot.name), ancestor.attributes.get(slot.name)])
        explicit_alias = any(d and d.alias for d in declarations)
        return slot.alias if explicit_alias else slot.name

    def extra_slots(self, cls):
        declaration = self.schemaview.get_class(cls)
        if declaration.extra_slots:
            return declaration.extra_slots.range_expression
        return None

    def extra_slots_type(self, cls):
        expression = self.extra_slots(cls)
        return self._get_range(SlotDefinition(name="extra", **{
            key: getattr(expression, key) for key in
            ("range", "multivalued", "inlined", "inlined_as_list", "any_of", "exactly_one_of", "all_of", "none_of")
        }))

    def create_documents(self):
        self.use_aliases = True
        docs = super().create_documents()
        for doc in docs:
            for cls in doc.classes:
                # Writable CLR inheritance cannot express induced range/required/alias refinements.
                # LinkML ancestry remains in the manifest; these are concrete wire shapes, not a CLR hierarchy.
                cls.is_a = None
                cls.fields = list(cls.all_fields)
                for field in cls.all_fields:
                    wire = self.wire_name(cls.source_class.name, field.source_slot)
                    field.name = self.get_slot_name(wire)
                    field.annotations = [wire]
                check_unique([f.annotations[0] for f in cls.fields], f"JSON properties of {cls.name!r}")
                if self.extra_slots(cls.source_class.name) and any(f.name == "AdditionalProperties" for f in cls.fields):
                    raise ValueError(f"Extra-slot property collision in {cls.name}")
        return docs

    def render(self):
        docs = self.create_documents()
        validate_names(docs)
        files = {}
        for doc in docs:
            template = TEMPLATES if doc.classes else ENV
            name = "class.jinja2" if doc.classes else "enum.jinja2"
            files[f"{doc.name}.cs"] = template.get_template(name).render(
                doc=doc, cls=doc.classes[0] if doc.classes else None,
                enum=doc.enums[0] if doc.enums else None, gen=self,
            )
        files["domain-manifest.json"] = json.dumps(build_manifest(self, docs), indent=2, sort_keys=True) + "\n"
        return dict(sorted(files.items()))
