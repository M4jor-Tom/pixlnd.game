"""Bounded, serial Godot .NET gate. Nonzero exits and native diagnostics fail closed."""

import argparse
import fcntl
import json
import os
import re
import shlex
import subprocess
import tempfile
import time
from pathlib import Path

from csharp_commands import GROUPS, ROOT, commands

DIAGNOSTICS = re.compile(r"ERROR:|SCRIPT ERROR|WARNING:|Unhandled exception|ObjectDB instances leaked")


def verify_tools():
    for command, expected in ((["dotnet", "--version"], "8.0.427"), (["godot-mono", "--version"], "4.7.2.stable.mono")):
        actual = subprocess.check_output(command, text=True, timeout=15).strip()
        if actual != expected and not actual.startswith(expected + "."):
            raise RuntimeError(f"Expected {expected}, got {actual}: {command[0]}")


def available_memory():
    values = dict(line.split(":", 1) for line in Path("/proc/meminfo").read_text().splitlines())
    return int(values["MemAvailable"].split()[0]) * 1024


def run_command(command, directory, large=False):
    memory, seconds, payload = (3, 240, 225) if large else (2, 180, 170)
    if available_memory() < (memory + 1) * 1024**3:
        raise RuntimeError(f"Need {memory + 1} GiB available before starting {command}")
    unit = f"pixlnd-csharp-{directory.name}-{time.time_ns()}"
    env = dict(os.environ)
    env.pop("LD_LIBRARY_PATH", None)
    env.update(NUGET_PACKAGES=str(ROOT / "tools/csharp/.nuget/packages"),
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    invocation = [
        "systemd-run", "--user", "--wait", "--pipe", f"--unit={unit}", f"--working-directory={ROOT}",
        f"--setenv=PATH={env['PATH']}", f"--setenv=NUGET_PACKAGES={env['NUGET_PACKAGES']}",
        "-p", f"MemoryMax={memory}G", "-p", "MemorySwapMax=0", "-p", "TasksMax=128",
        "-p", f"RuntimeMaxSec={seconds}", "-p", "TimeoutStopSec=5", "-p", "KillMode=control-group",
        "env", "-u", "LD_LIBRARY_PATH", "timeout", "-k", "5", str(payload), *command,
    ]
    for name in ("PIXLND_SCHEMA_LIBRARY_PATH", "UV_PYTHON", "UV_PYTHON_DOWNLOADS", "DOTNET_CLI_TELEMETRY_OPTOUT", "DOTNET_NOLOGO", "DISPLAY", "XAUTHORITY", "WAYLAND_DISPLAY", "XDG_RUNTIME_DIR"):
        if name in env:
            invocation.insert(-len(command) - 7, f"--setenv={name}={env[name]}")
    (directory / "command.json").write_text(json.dumps({"argv": invocation, "path": env["PATH"],
                                                     "memory_before": Path("/proc/meminfo").read_text()}, indent=2))
    print(shlex.join(command), flush=True)
    with (directory / "output.log").open("w") as log:
        result = subprocess.run(invocation, env=env, stdout=log, stderr=subprocess.STDOUT, timeout=seconds + 30, check=False)
    state = subprocess.check_output(["systemctl", "--user", "show", unit, "-p", "Result", "-p", "ExecMainStatus",
                                     "-p", "MemoryPeak", "-p", "MemorySwapPeak", "-p", "ActiveState", "-p", "TasksCurrent"], text=True)
    (directory / "service.status").write_text(state)
    text = (directory / "output.log").read_text()
    print(text, end="", flush=True)
    (directory / "exit.json").write_text(json.dumps({"wait_exit": result.returncode, "unit": unit}))
    if result.returncode != 0 or "ExecMainStatus=0\n" not in state or "Result=success\n" not in state:
        raise RuntimeError(f"Command failed; inspect {directory}")
    if DIAGNOSTICS.search(text):
        raise RuntimeError(f"Strict diagnostic failure; inspect {directory}")
    if "ActiveState=active\n" in state or "ActiveState=activating\n" in state:
        raise RuntimeError(f"Service not drained: {unit}")


def run_group(group, output):
    target = output / group
    target.mkdir()
    for index, command in enumerate(commands(group, target)):
        directory = target / str(index)
        directory.mkdir()
        # Native runners insist on existing empty absolute output roots.
        if group in ("native", "coop"):
            Path(command[-1].removeprefix("--save-dir=") if group == "native" else command[command.index("--output") + 1]).mkdir(exist_ok=True)
        run_command(command, directory, group in ("coop", "frontend"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--group", choices=("all", *GROUPS), default="all")
    parser.add_argument("--output", type=Path)
    parser.add_argument("--list", action="store_true", help="Print manifest without executing checks")
    args = parser.parse_args()
    if args.list:
        for group in GROUPS if args.group == "all" else (args.group,):
            print(group, json.dumps(commands(group, Path("/isolated") / group)))
        return
    output = args.output or Path(tempfile.mkdtemp(prefix="pixlnd-csharp-"))
    if not output.is_absolute() or (output.exists() and any(output.iterdir())):
        parser.error("--output must be an absolute fresh/empty artifact directory")
    output.mkdir(parents=True, exist_ok=True)
    os.chdir(ROOT)
    print(f"C# gate receipts: {output}", flush=True)
    # One lock for this checkout; systemd owns descendant lifetime if the caller disappears.
    lock_path = ROOT / "tools/csharp/.gate.lock"
    with lock_path.open("w") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        live = subprocess.check_output(["systemctl", "--user", "list-units", "pixlnd-csharp-*", "--state=active,activating,deactivating", "--no-legend"], text=True)
        if live.strip():
            raise RuntimeError("Another C# service is not drained; inspect systemctl --user: " + live)
        verify_tools()
        for group in GROUPS if args.group == "all" else (args.group,):
            run_group(group, output)
    print("PASS C# gate " + args.group)


if __name__ == "__main__":
    main()
