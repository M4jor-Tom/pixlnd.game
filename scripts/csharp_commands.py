"""The serial restart gate manifest; each tuple is one separately bounded command."""

from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOLUTION = "csharp/Pixlnd.sln"
CHECKS = "csharp/Checks/Pixlnd.Checks.csproj"
GENERATION = "csharp/GenerationChecks/Pixlnd.GenerationChecks.csproj"
GROUPS = ("tooling", "build", "format", "generated", "ontology", "schema", "domain", "managed", "native", "coop", "frontend")


def managed(project, *args):
    return ["dotnet", "run", "--no-build", "--no-restore", "--project", project, "--", *map(str, args)]


def commands(group, output):
    uv = ["bash", "scripts/csharp_python.sh"]
    if group == "tooling":
        return [["python3", "scripts/csharp_tooling.py"], ["python3", "tests/test_csharp_gate.py"], ["bash", "tests/test_flake.sh"]]
    if group == "build":
        return [
            ["dotnet", "restore", SOLUTION, "--locked-mode", "--disable-parallel", "--configfile", "csharp/Game/NuGet.Config", "-warnaserror"],
            ["dotnet", "build", SOLUTION, "--no-restore", "-m:1", "/nodeReuse:false", "-p:UseSharedCompilation=false", "-warnaserror"],
        ]
    if group == "format":
        return [["dotnet", "format", SOLUTION, "--no-restore", "--verify-no-changes"]]
    if group == "generated":
        return [["bash", "scripts/generate_csharp.sh", "--check"], uv + ["tests/csharp/test_codegen.py"], managed(GENERATION)]
    if group == "ontology":
        # One physical root per service; native lint still follows that root's imports.
        paths = sorted(path for path in (ROOT / "ontology/schema").rglob("*")
                       if path.suffix in (".yaml", ".yml") and not path.name.startswith("."))
        if not paths:
            raise ValueError("Empty native lint manifest")
        shards = [uv + ["scripts/ontology_lint.py", str(path)] for path in paths]
        return [uv + ["tests/test_ontology_lint.py"], *shards, ["bash", "scripts/ontology_mermaid.sh", "--check"]]
    if group == "schema":
        return [uv + ["tests/csharp/test_admission_schema.py"],
                uv + ["-m", "unittest", "discover", "-s", "tests", "-p", "test_ontology_bind.py"]]
    if group == "domain":
        return [uv + ["tests/csharp/source_oracle.py", "--output", str(output / "oracle")],
                managed(CHECKS, "domain", ROOT, output / "oracle"), managed(CHECKS, "saves")]
    if group == "managed":
        return [managed(CHECKS, "simulation"), managed(CHECKS, "store", ROOT, output)]
    if group == "native":
        return [["godot-mono", "--headless", "--path", "csharp/Game", "--", f"--test={case}", f"--save-dir={output / case}"]
                for case in ("world", "geography", "controls", "combat", "protocol", "server-physics", "client-profiles")]
    if group == "coop":
        return [["python3", "tests/csharp/run_coop.py", "--output", str(output / case), *extra]
                for case, extra in (("party", ["--party-only"]), ("cold", []))]
    if group == "frontend":
        return [["python3", "tests/csharp/run_interactive.py", "--output", str(output / case), *extra]
                for case, extra in (("solo", ["--solo"]), ("peers", []), ("peers", ["--resume"]))]
    raise ValueError(f"Unknown group: {group}")
