"""Generate and strictly compile a fresh candidate before publishing or checking it."""
import argparse
import os
import shutil
import subprocess
import tempfile
from pathlib import Path

from pixlnd_csharp_generator import PixlndCSharpGenerator
from verify_pin import verify_installed

ROOT = Path(__file__).resolve().parents[2]


def compile_candidate(candidate, scratch):
    domain = ROOT / "csharp/Domain"
    # Explicit includes prevent the existing generated tree from masking a missing candidate type.
    project = scratch / "Candidate.csproj"
    project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
  {(ROOT / 'csharp/Directory.Build.props').read_text().removeprefix('<Project>').rstrip().removesuffix('</Project>')}
  <PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>
  <ItemGroup>
    <Compile Include="{candidate}/*.cs" />
    <Compile Include="{domain}/*.cs" />
    <Compile Include="{domain}/Serialization/*.cs" />
  </ItemGroup>
</Project>
''')
    shutil.copyfile(domain / "packages.lock.json", scratch / "packages.lock.json")
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    env.pop("LD_LIBRARY_PATH", None)
    dotnet = os.environ.get("PIXLND_DOTNET", "dotnet")
    subprocess.run([dotnet, "restore", str(project), "--locked-mode", "--disable-parallel", "-warnaserror",
                    "--configfile", str(ROOT / "tools/csharp/NuGet.Config")], cwd=ROOT, env=env, check=True)
    subprocess.run([dotnet, "build", str(project), "--no-restore", "-m:1", "/nodeReuse:false",
                    "-warnaserror", "-p:UseSharedCompilation=false"], cwd=ROOT, env=env, check=True)


def compare_output(output, files):
    actual = {str(p.relative_to(output)) for p in output.rglob("*") if p.is_file() or p.is_symlink()}
    expected = set(files)
    changed = sorted(name for name in actual & expected
                     if (output / name).is_symlink() or (output / name).read_bytes() != files[name].encode())
    missing, stale = sorted(expected - actual), sorted(actual - expected)
    if changed or missing or stale:
        raise ValueError(f"Generated output is stale: changed={changed}, missing={missing}, extra={stale}")


def publish(output, candidate, scratch):
    backup = scratch / "previous"
    if output.exists():
        output.rename(backup)
    try:
        candidate.rename(output)
    except BaseException:
        if backup.exists():
            backup.rename(output)
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("schema", nargs="?", default="ontology/schema/pixlnd.yaml")
    parser.add_argument("-d", "--directory", default="csharp/Domain/Generated")
    parser.add_argument("--namespace", default="Pixlnd.Domain.Generated")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    verify_installed()
    output = Path(args.directory).absolute()
    if output.is_symlink():
        raise ValueError("Refusing a symlink output directory")
    if not args.check and output != ROOT / "csharp/Domain/Generated":
        raise ValueError("Only csharp/Domain/Generated may be replaced; alternate directories are check-only")
    if args.check and not output.parent.is_dir():
        raise ValueError("Check output parent does not exist")
    if not args.check:
        output.parent.mkdir(parents=True, exist_ok=True)
    files = PixlndCSharpGenerator(args.schema, package=args.namespace).render()
    with tempfile.TemporaryDirectory(prefix=".csharp-generation-", dir=output.parent) as temp:
        scratch = Path(temp)
        candidate = scratch / "generated"
        candidate.mkdir()
        for name, content in files.items():
            (candidate / name).write_text(content, encoding="utf-8", newline="\n")
        compile_candidate(candidate, scratch)
        if args.check:
            compare_output(output, files)
        else:
            publish(output, candidate, scratch)
    print(f"Whole-domain {'check' if args.check else 'generation'} passed: {len(files) - 1} C# types")


if __name__ == "__main__":
    main()
