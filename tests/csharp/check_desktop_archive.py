"""Check every archive payload hash after fresh extraction, including canonical data/runtime."""

import argparse
import json
import sys
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from export_csharp import verify_payload  # noqa: E402
from prepare_csharp_export import digest  # noqa: E402


def extract(archive, output, target):
    if output.exists() and any(output.iterdir()):
        raise ValueError("Extraction output must be fresh")
    expected = archive.with_suffix(".zip.sha256").read_text().split()[0]
    if digest(archive) != expected:
        raise ValueError("Archive SHA256 mismatch")
    with zipfile.ZipFile(archive) as zipped:
        if zipped.testzip():
            raise ValueError("Archive CRC failure")
        prefix = f"pixlnd-{target}/"
        if any(not name.startswith(prefix) or ".." in Path(name).parts for name in zipped.namelist()):
            raise ValueError("Unexpected archive path")
        zipped.extractall(output)
    payload = output / f"pixlnd-{target}"
    for line in (payload / "SHA256SUMS").read_text().splitlines():
        expected, name = line.split("  ", 1)
        if digest(payload / name) != expected:
            raise ValueError(f"Extracted payload mismatch: {name}")
    manifest = json.loads((payload / "manifest.json").read_text())
    if manifest["target"] != target or not manifest["candidate_only"]:
        raise ValueError("Incorrect target/candidate manifest")
    verify_payload(payload, target)
    executable = payload / ("pixlnd.exe" if target == "win-x64" else "pixlnd")
    executable.chmod(0o755)
    print(f"PASS extracted {target}: all payload SHA256, canonical data, assemblies and runtime")
    return executable


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--target", choices=("linux-x64", "win-x64"), required=True)
    args = parser.parse_args()
    extract(args.archive, args.output, args.target)


if __name__ == "__main__":
    main()
