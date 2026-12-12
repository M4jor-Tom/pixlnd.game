"""Export one self-contained candidate desktop archive; never publishes or accepts gameplay."""

import argparse
import json
import os
import re
import shutil
import subprocess
import zipfile
from pathlib import Path

from prepare_csharp_export import ROOT, digest


def verify_payload(output, target):
    extension = ".exe" if target == "win-x64" else ""
    required = (f"pixlnd{extension}", "pixlnd.pck", "Pixlnd.Game.dll", "Pixlnd.Domain.dll",
                "System.Private.CoreLib.dll", "hostfxr.dll" if extension else "libhostfxr.so")
    files = list(output.rglob("*"))
    for name in required:
        if not any(path.name == name and path.stat().st_size for path in files):
            raise ValueError(f"Incomplete self-contained export: missing {name}")
    for source in (ROOT / "ontology/instances").glob("*.json"):
        matches = [path for path in files if path.name == source.name and path.parent.name == "Data"]
        if len(matches) != 1 or digest(matches[0]) != digest(source):
            raise ValueError(f"Missing/changed canonical data: {source.name}")


def package(output, target):
    verify_payload(output, target)
    shutil.copyfile(ROOT / "docs/csharp-playing.md", output / "README.md")
    manifest = {
        "target": target, "candidate_only": True,
        "source_commit": subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(),
        "working_tree": "includes uncommitted restart delivery work; not an accepted release",
        "sdk": "8.0.427", "engine": "4.7.2.stable.mono",
        "domain_manifest_sha256": digest(ROOT / "csharp/Domain/Generated/domain-manifest.json"),
        "download_pins": json.loads((ROOT / "tools/csharp/desktop-pins.json").read_text()),
        "build_inputs": {name: digest(ROOT / name) for name in ("global.json", "flake.lock", "scripts/export_csharp.py",
                                                               "scripts/export_csharp.sh", "scripts/prepare_csharp_export.py")},
        "source_files": {str(p.relative_to(ROOT)): digest(p) for folder in ("csharp", "ontology/schema", "ontology/instances", "tools/csharp")
                         for p in sorted((ROOT / folder).rglob("*")) if p.is_file()
                         and p.suffix in (".cs", ".csproj", ".props", ".json", ".yaml", ".godot", ".cfg", ".py")
                         and not any(part in (".godot", "bin", "obj", ".venv", ".nuget", "vendor", "__pycache__") for part in p.parts)},
        "files": {p.relative_to(output).as_posix(): digest(p) for p in sorted(output.rglob("*")) if p.is_file()},
    }
    (output / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    checksums = "".join(f"{digest(p)}  {p.relative_to(output).as_posix()}\n"
                        for p in sorted(output.rglob("*")) if p.is_file())
    (output / "SHA256SUMS").write_text(checksums)
    archive = output.parent / f"pixlnd-{target}.zip"
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as zipped:
        for path in sorted(output.rglob("*")):
            if path.is_file():
                zipped.write(path, f"pixlnd-{target}/{path.relative_to(output).as_posix()}")
    archive.with_suffix(".zip.sha256").write_text(f"{digest(archive)}  {archive.name}\n")
    print(f"CANDIDATE {archive}: {digest(archive)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--target", required=True, choices=("linux-x64", "win-x64"))
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    output = args.output.resolve()
    if output.exists() and any(output.iterdir()):
        parser.error("--output must be fresh/empty; existing output is never deleted")
    engine = os.environ.get("GODOT_MONO", "godot-mono")
    version = subprocess.check_output([engine, "--version"], text=True).strip()
    if not version.startswith("4.7.2.stable.mono"):
        raise ValueError(f"Matching .NET editor required, got {version}")
    if subprocess.check_output(["dotnet", "--version"], cwd=ROOT, text=True).strip() != "8.0.427":
        raise ValueError("Pinned SDK 8.0.427 required")
    output.mkdir(parents=True, exist_ok=True)
    env = dict(os.environ, NUGET_PACKAGES=str(ROOT / "tools/csharp/.nuget/packages"),
               DOTNET_CLI_TELEMETRY_OPTOUT="1", MSBUILDDISABLENODEREUSE="1", RestoreLockedMode="true")
    env.pop("LD_LIBRARY_PATH", None)
    executable = output / ("pixlnd.exe" if args.target == "win-x64" else "pixlnd")
    result = subprocess.run([engine, "--headless", "--path", str(ROOT / "csharp/Game"),
                             "--export-release", args.target, str(executable)], env=env, cwd=ROOT,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, check=False)
    print(result.stdout, end="", flush=True)
    if result.returncode or re.search(r"ERROR:|SCRIPT ERROR|WARNING:|Unhandled exception", result.stdout):
        raise RuntimeError(f"Native export failed/diagnosed (exit {result.returncode}); retain output")
    package(output, args.target)


if __name__ == "__main__":
    main()
