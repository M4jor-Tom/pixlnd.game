"""Restart entrypoints and fail-closed runner regression (no native children)."""

import contextlib
import io
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
import check_csharp as gate  # noqa: E402
from csharp_commands import GROUPS, commands  # noqa: E402


class CSharpGateTests(unittest.TestCase):
    def test_active_entrypoints_do_not_dispatch_legacy(self):
        paths = (".pre-commit-config.yaml", ".github/workflows/quality.yml", ".github/workflows/release.yml",
                 "scripts/check_csharp.sh", "scripts/check_csharp.py", "scripts/csharp_commands.py", "scripts/play_csharp.sh")
        forbidden = ("scripts/quality_gate.sh", "scripts/checks.sh", "scripts/gate.sh", "ontology_tests.sh", ".gd\"")
        for path in paths:
            text = (ROOT / path).read_text()
            for token in forbidden:
                self.assertNotIn(token, text, path)
        hook = (ROOT / ".pre-commit-config.yaml").read_text()
        self.assertIn("entry: bash scripts/check_csharp.sh", hook)
        self.assertIn("stages: [manual]", hook)
        workflow = (ROOT / ".github/workflows/quality.yml").read_text()
        self.assertIn("on:\n  push:", workflow)
        self.assertIn("bash scripts/check_csharp.sh --output", workflow)
        self.assertIn("godot-mono.unwrapped", (ROOT / "flake.nix").read_text())
        manifest = subprocess.check_output(["bash", "scripts/check_csharp.sh", "--list"], cwd=ROOT, text=True)
        for group in GROUPS:
            self.assertIn(group, manifest)
        self.assertIn("--locked-mode", manifest)
        self.assertIn('["dotnet", "format", "csharp/Pixlnd.sln", "--no-restore", "--verify-no-changes"]', manifest)
        self.assertIn("--check", manifest)
        self.assertIn("--resume", manifest)
        self.assertIn("store", manifest)

    def test_each_payload_is_bounded_and_failures_are_not_suppressed(self):
        for code, text in ((1, "test assertion failed"), (0, "ERROR: native failure"), (0, "WARNING: native warning")):
            with self.subTest(code=code, text=text), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)

                def execute(argv, **kwargs):
                    kwargs["stdout"].write(text)
                    self.assertIn("MemorySwapMax=0", argv)
                    self.assertIn("MemoryMax=2G", argv)
                    self.assertIn("RuntimeMaxSec=180", argv)
                    return subprocess.CompletedProcess(argv, code)

                with patch.object(gate, "available_memory", return_value=8 * 1024**3), \
                     patch.object(gate.subprocess, "run", side_effect=execute), \
                     patch.object(gate.subprocess, "check_output", return_value="ExecMainStatus=0\nResult=success\nActiveState=inactive\n"):
                    with self.assertRaises(RuntimeError), contextlib.redirect_stdout(io.StringIO()):
                        gate.run_command(["dotnet", "format"], directory)
                self.assertEqual(code, json.loads((directory / "exit.json").read_text())["wait_exit"])

    def test_ontology_shards_are_separately_bounded_payloads(self):
        manifest = commands("ontology", Path("/isolated/ontology"))
        shards = [command for command in manifest if "scripts/ontology_lint.py" in command]
        expected = sorted(path for path in (ROOT / "ontology/schema").rglob("*")
                          if path.suffix in (".yaml", ".yml") and not path.name.startswith("."))
        self.assertEqual(shards, [["bash", "scripts/csharp_python.sh", "scripts/ontology_lint.py", str(path)]
                                  for path in expected])
        self.assertEqual(len(shards), len({command[-1] for command in shards}))
        self.assertEqual(manifest[-1], ["bash", "scripts/ontology_mermaid.sh", "--check"])

    def test_all_groups_have_commands(self):
        for group in GROUPS:
            self.assertTrue(commands(group, Path("/isolated") / group))


if __name__ == "__main__":
    unittest.main()
