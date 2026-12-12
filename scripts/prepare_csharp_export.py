"""Fetch integrity-pinned matching .NET desktop templates/editor into ignored build cache."""

import argparse
import hashlib
import json
import os
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / "build/csharp/cache"


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def fetch(asset, version):
    path = CACHE / asset["file"]
    if not path.exists():
        partial = path.with_suffix(".partial")
        url = f"https://github.com/godotengine/godot-builds/releases/download/{version}/{path.name}"
        urllib.request.urlretrieve(url, partial)
        partial.replace(path)
    if digest(path) != asset["sha256"]:
        raise ValueError(f"Integrity failure: {path}; preserve and investigate, do not use")
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor", choices=("linux-x64", "win-x64"))
    args = parser.parse_args()
    pins = json.loads((ROOT / "tools/csharp/desktop-pins.json").read_text())
    CACHE.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(fetch(pins["assets"]["templates"], pins["version"])) as archive:
        for name in ("version.txt", "linux_release.x86_64", "windows_release_x86_64.exe",
                     "windows_release_x86_64_console.exe"):
            archive.extract("templates/" + name, CACHE)
    if (CACHE / "templates/version.txt").read_text().strip() != "4.7.2.stable.mono":
        raise ValueError("Template version mismatch")
    if args.editor:
        with zipfile.ZipFile(fetch(pins["assets"][args.editor], pins["version"])) as archive:
            archive.extractall(CACHE / "editor" / args.editor)
        if os.name != "nt":
            for path in (CACHE / "editor" / args.editor).rglob("Godot*"):
                if path.is_file() and path.name.endswith(".x86_64"):
                    path.chmod(0o755)
    print(f"Verified matching .NET templates in {CACHE}")


if __name__ == "__main__":
    main()
