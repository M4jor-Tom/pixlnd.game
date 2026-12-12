"""Restart precision declarations before whole-root generation (no legacy game writes)."""
import json
import unittest
from pathlib import Path

import yaml

ROOT = Path(__file__).resolve().parents[2]
SCHEMA = ROOT / "ontology/schema"


class AdmissionSchemaTests(unittest.TestCase):
    def test_restart_roots_imported(self):
        root = yaml.safe_load((SCHEMA / "pixlnd.yaml").read_text())
        for module in ("save-expedition", "session-expedition"):
            self.assertIn(module, root["imports"])
            self.assertLessEqual(len((SCHEMA / f"{module}.yaml").read_text().splitlines()), 150)

    def test_selected_climb_configuration(self):
        raw = json.loads((ROOT / "ontology/instances/generators.json").read_text())
        self.assertEqual(raw["design"]["movement"]["climb"], {
            "speed": 3, "reach": 0.75, "max-normal-y": 0.3,
            "stamina-per-s": 20, "drain-per-point": 0.05, "spikes-mult": 0.25,
        })

    def test_deposit_yield_ranges(self):
        logical = yaml.safe_load((SCHEMA / "world-catalog-flora-deposit.yaml").read_text())
        source = yaml.safe_load((SCHEMA / "structured-world-resource-sources.yaml").read_text())
        for slot in (logical["slots"]["deposit-yields"],
                     source["classes"]["deposit-source-row"]["attributes"]["yields"]):
            self.assertEqual({b["range"] for b in slot["any_of"]}, {"ingredient", "material"})


if __name__ == "__main__":
    unittest.main()
