"""Focused generation contract; run with tools/csharp's locked Python environment."""
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/csharp"))
from generate import compare_output, main  # noqa: E402
from pixlnd_csharp_generator import PixlndCSharpGenerator  # noqa: E402
from verify_pin import verify_installed, verify_pin  # noqa: E402

SCHEMA = """id: https://example.org/test
name: test
prefixes:
  linkml: https://w3id.org/linkml/
  test: https://example.org/test/
default_prefix: test
imports: [linkml:types]
classes:
  base-record:
    attributes:
      record-id: {alias: id, range: string, identifier: true, required: true}
      base-value: {alias: original, range: string}
  child-record:
    is_a: base-record
    slot_usage:
      base-value: {alias: child-name, required: true}
    attributes:
      huge-count: {alias: count, range: integer}
      reference: {range: base-record}
      references: {range: base-record, multivalued: true}
      objects: {range: base-record, multivalued: true, inlined: true}
      ordered: {range: base-record, multivalued: true, inlined_as_list: true}
      choice:
        any_of: [{range: integer}, {range: base-record}]
      raw-enum: {range: test-enum}
enums:
  test-enum:
    permissible_values:
      dash-label:
      '0':
"""


class CodegenTests(unittest.TestCase):
    def generator(self, text=SCHEMA):
        scratch = tempfile.TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        schema = Path(scratch.name) / "test.yaml"
        schema.write_text(text)
        return PixlndCSharpGenerator(str(schema), package="Pixlnd.Domain.Generated")

    def test_names_aliases_inherited_slots_and_raw_enums(self):
        files = self.generator().render()
        self.assertIn("ChildRecord.cs", files)
        self.assertIn('JsonPropertyName("count")', files["ChildRecord.cs"])
        self.assertIn('JsonPropertyName("raw-enum")', files["ChildRecord.cs"])
        self.assertIn('EnumMember(Value = "dash-label")', files["TestEnum.cs"])
        manifest = json.loads(files["domain-manifest.json"])
        child = manifest["classes"]["child-record"]
        self.assertEqual({"record-id", "base-value", "huge-count", "reference", "references", "objects", "ordered", "choice", "raw-enum"}, set(child["slots"]))

    def test_induced_child_wire_refinements_are_emitted(self):
        code = self.generator().render()["ChildRecord.cs"]
        self.assertIn('JsonPropertyName("child-name")', code)
        self.assertIn('public required string ChildName', code)
        self.assertNotIn(': BaseRecord', code)
        self.assertEqual(1, code.count('JsonPropertyName("id")'))

    def test_integer_union_collection_reference_mappings(self):
        slots = json.loads(self.generator().render()["domain-manifest.json"])["classes"]["child-record"]["slots"]
        self.assertIn("BigInteger", slots["huge-count"]["csharpType"])
        self.assertIn("JsonElement", slots["choice"]["csharpType"])
        self.assertEqual("string", slots["reference"]["csharpType"])
        self.assertIn("List<string>", slots["references"]["csharpType"])
        self.assertIn("Dictionary<string, global::System.Text.Json.JsonElement>", slots["objects"]["csharpType"])
        self.assertIn("List<global::System.Text.Json.JsonElement>", slots["ordered"]["csharpType"])
        self.assertIn("child-record", slots["objects"]["inlineRangeDescendants"])

    def test_array_dimensions_and_typed_extra_slots(self):
        text = SCHEMA.replace("      choice:",
                              "      matrix: {range: double, array: {dimensions: [{minimum_cardinality: 1}, {exact_cardinality: 3}]}}\n      choice:")
        text = text.replace("  child-record:\n", "  child-record:\n    extra_slots: {range_expression: {range: integer}}\n")
        files = self.generator(text).render()
        code = files["ChildRecord.cs"]
        self.assertIn("List<global::System.Collections.Generic.List<double>>", code)
        self.assertIn("Dictionary<string, global::System.Numerics.BigInteger> AdditionalProperties", code)
        manifest = json.loads(files["domain-manifest.json"])
        self.assertEqual("global::System.Numerics.BigInteger", manifest["classes"]["child-record"]["extraSlots"]["csharpType"])

    def test_case_insensitive_type_collision_rejected(self):
        with self.assertRaisesRegex(ValueError, "[Dd]uplicate"):
            self.generator(SCHEMA + "\n  TEST_ENUM:\n    permissible_values: {yes: {}}\n").render()

    def test_normalized_property_collision_rejected(self):
        text = SCHEMA.replace("      huge-count:", "      other: {alias: count, range: string}\n      huge-count:")
        with self.assertRaisesRegex(ValueError, "[Dd]uplicate"):
            self.generator(text).render()

    def test_deterministic(self):
        self.assertEqual(self.generator().render(), self.generator().render())


class ArtifactTests(unittest.TestCase):
    def test_pinned_installed_source_matches_immutable_archive(self):
        verify_installed()

    def test_modified_pinned_archive_is_rejected(self):
        with tempfile.TemporaryDirectory() as temp:
            tools = Path(temp)
            (tools / "generator-pin.json").write_text(json.dumps({
                "archive": "changed.tar.gz", "archiveSha256": "not-the-hash",
            }))
            (tools / "changed.tar.gz").write_bytes(b"corrupt")
            with patch("verify_pin.TOOLS", tools), self.assertRaisesRegex(ValueError, "archive hash mismatch"):
                verify_pin()

    def test_stale_missing_changed_and_symlink_outputs_rejected_read_only(self):
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp)
            target = output / "A.cs"
            target.write_text("original")
            compare_output(output, {"A.cs": "original"})
            for files in ({}, {"A.cs": "changed"}, {"A.cs": "original", "B.cs": "new"}):
                with self.assertRaisesRegex(ValueError, "stale"):
                    compare_output(output, files)
                self.assertEqual("original", target.read_text())
            target.rename(output / "real")
            target.symlink_to(output / "real")
            with self.assertRaisesRegex(ValueError, "stale"):
                compare_output(output, {"A.cs": "original", "real": "original"})

    def test_failed_candidate_compile_does_not_replace_existing_output(self):
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp) / "csharp/Domain/Generated"
            output.mkdir(parents=True)
            (output / "old.cs").write_text("original")
            with patch("sys.argv", ["generate.py", "-d", str(output)]), \
                    patch("generate.ROOT", Path(temp)), \
                    patch("generate.PixlndCSharpGenerator") as generator, \
                    patch("generate.compile_candidate", side_effect=RuntimeError("compiler failed")):
                generator.return_value.render.return_value = {"New.cs": "candidate"}
                with self.assertRaisesRegex(RuntimeError, "compiler failed"):
                    main()
            self.assertEqual(["old.cs"], [p.name for p in output.iterdir()])
            self.assertEqual("original", (output / "old.cs").read_text())


class FullSchemaTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.generator = PixlndCSharpGenerator(str(ROOT / "ontology/schema/pixlnd.yaml"),
                                            package="Pixlnd.Domain.Generated")
        cls.files = cls.generator.render()
        cls.manifest = json.loads(cls.files["domain-manifest.json"])

    def test_whole_live_import_closure_and_induced_slot_set_equality(self):
        sv, manifest = self.generator.schemaview, self.manifest
        self.assertEqual(set(sv.all_classes()), set(manifest["classes"]))
        self.assertEqual(set(sv.all_enums()), set(manifest["enums"]))
        self.assertEqual(set(sv.all_slots()), set(manifest["slots"]))
        self.assertEqual(set(sv.all_types()), set(manifest["types"]))
        self.assertEqual({s.id for s in sv.all_schema()}, set(manifest["inputs"]))
        for name, metadata in manifest["classes"].items():
            self.assertEqual(set(sv.class_slots(name)), set(metadata["slots"]), name)
            self.assertIn(metadata["file"], self.files)
            for slot in metadata["slots"].values():
                self.assertTrue(slot["emittedHere"])
        self.assertEqual(len(manifest["classes"]) + len(manifest["enums"]) + 1, len(self.files))

    def test_real_child_refinements_and_branch_tuple_metadata(self):
        classes = self.manifest["classes"]
        rooms = classes["initial-populated-ruins-assembly"]["slots"]["rooms"]
        self.assertEqual("global::System.Collections.Generic.List<InitialPopulatedRuinsRoom>", rooms["csharpType"])
        hero = classes["player-character"]["slots"]
        self.assertEqual("race", hero["entity-species"]["jsonName"])
        self.assertEqual("spec", hero["entity-specialization"]["jsonName"])
        self.assertTrue(hero["entity-name"]["required"])
        self.assertTrue(classes["initial-populated-ruins-assembly"]["ancestors"])
        branch = classes["generator-moveset-entry"]["slots"]["value"]["induced"]["exactly_one_of"]
        self.assertEqual({"generator-moveset-plain", "generator-moveset-alias"}, {b["range"] for b in branch})
        tuple_slots = [s for c in classes.values() for s in c["slots"].values()
                       if "source-tuple-positions" in s["induced"].get("annotations", {})]
        self.assertTrue(tuple_slots, "Tuple source-binding metadata was lost")
        self.assertTrue(any(s["inlineRangeDescendants"] for c in classes.values() for s in c["slots"].values()))


if __name__ == "__main__":
    unittest.main()
