"""Retain applicable repository lint/size constraints without invoking legacy gameplay."""

import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DIRECTORIES = ("scripts", "tests", "skills", "monitors", "tools")


def main():
    paths = sorted(str(path.relative_to(ROOT)) for name in DIRECTORIES
                   for path in (ROOT / name).rglob("*")
                   if path.suffix in (".py", ".sh") and not any(part.startswith(".") for part in path.relative_to(ROOT).parts))
    subprocess.run(["ruff", "check", "--output-format", "concise", *(p for p in paths if p.endswith(".py"))], check=True)
    subprocess.run(["python3", "scripts/check_python_bash.py", *paths], check=True)
    for path in sorted((ROOT / "ontology/schema").glob("*.yaml")):
        if len(path.read_text().splitlines()) > 150:
            raise ValueError(f"{path}: exceeds 150 lines")
    print("PASS repository Python/Bash lint/limits and schema module sizes")


if __name__ == "__main__":
    main()
