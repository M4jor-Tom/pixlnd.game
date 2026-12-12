"""Independent existing YAML binder/native-schema oracle for the C# whole-catalog checks."""
import argparse
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import ontology_bind as bind  # noqa: E402


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if not args.output.is_absolute() or args.output.exists():
        parser.error("--output must be a fresh absolute scratch directory")
    files = bind.bound_files()
    if set(files) != {p.name for p in bind.SOURCE.glob("*.json")}:
        raise AssertionError("Oracle did not qualify every real instance file")
    for name in files:
        if f"{Path(name).stem}-source" not in bind.contracts.source_view().all_classes():
            raise AssertionError(f"Raw-copy fallback forbidden: {name}")
    args.output.mkdir(parents=True)
    for name, text in files.items():
        (args.output / name).write_text(text, encoding="utf-8")
    print(json.dumps({"sources": sorted(files), "count": len(files),
                      "checks": ["native-json-schema", "existing-binding-inverse", "catalog-references"]}))


if __name__ == "__main__":
    main()
