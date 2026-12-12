"""Check isolated-display command ownership without launching native processes."""

import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from run_interactive import start_client


class InteractiveRunnerTests(unittest.TestCase):
    def test_isolated_display_wraps_exact_extracted_binary(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            with patch("run_interactive.subprocess.Popen") as launch:
                launch.return_value.pid = 123
                child, streams = start_client("/extracted/pixlnd", root, 12345, "live", "Alice", [], False, True)
                for stream in streams:
                    stream.close()
                command = launch.call_args.args[0]
                self.assertIs(child, launch.return_value)
                self.assertEqual(command[:2], ["xvfb-run", "-a"])
                self.assertIn("-screen 0 1920x1080x24 -nolisten tcp", command)
                self.assertIn("/extracted/pixlnd", command)
                self.assertNotIn("--path", command)
                self.assertIn("--client-dir=" + str(root / "Alice-private"), command)
                self.assertTrue((root / "Alice-live.command.json").exists())


if __name__ == "__main__":
    unittest.main()
