#!/usr/bin/env python3
"""One aggregate bounded service owns windowed clients and the launcher's server child."""

import argparse
import json
import shutil
import socket
import subprocess
import time
from pathlib import Path


def wait_file(path, child, seconds=60):
    until = time.monotonic() + seconds
    while not path.exists() and child.poll() is None and time.monotonic() < until:
        time.sleep(0.1)
    if not path.exists():
        raise RuntimeError(f"Missing barrier {path.name}; owner exit={child.poll()}")


def choose_port(root, resume):
    path = root / "port.json"
    if resume:
        return json.loads(path.read_text())
    if path.exists():
        raise RuntimeError("Live scenario requires a fresh output directory")
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    path.write_text(json.dumps(port))
    return port


def start_client(executable, root, port, phase, name, extra, source_project=True, isolated_displays=False):
    command = [
        executable, *(["--path", "csharp/Game"] if source_project else []), "--audio-driver", "Dummy",
        "--position", "20,40" if name == "Alice" else "700,60",
        "--resolution", "1280x720", "--",
        "--interactive-client=" + name, "--port=" + str(port),
        "--save-dir=" + str(root), "--client-dir=" + str(root / (name + "-private")),
        *extra,
    ]
    if isolated_displays:
        command = ["xvfb-run", "-a", "-e", str(root / f"{name}-{phase}.xvfb.log"),
                   "-s", "-screen 0 1920x1080x24 -nolisten tcp", *command]
    stdout = (root / f"{name}-{phase}.stdout").open("w")
    stderr = (root / f"{name}-{phase}.stderr").open("w")
    child = subprocess.Popen(command, stdout=stdout, stderr=stderr)
    record = {"argv": command, "pid": child.pid, "started_utc_ns": time.time_ns()}
    (root / f"{name}-{phase}.command.json").write_text(json.dumps(record))
    return child, [stdout, stderr]


def check_logs(root, phase, children):
    for name, child in children:
        if child.poll() != 0:
            raise RuntimeError(f"{name} viewport failed or did not finish: {child.poll()}")
        text = (root / f"{name}-{phase}.stdout").read_text() + (root / f"{name}-{phase}.stderr").read_text()
        if "PASS interactive-client" not in text or any(word in text for word in ("ERROR:", "Unhandled exception", "leaked", "WARNING:")):
            raise RuntimeError(f"{name} native log requires inspection")
    for log in (root / "Alice-private/server-logs").iterdir():
        status = json.loads((log / "exit.json").read_text())
        text = (log / "server.stdout").read_text() + (log / "server.stderr").read_text()
        if status["exit"] != 0 or not status["reaped"] or "SERVER STOPPED saved world=" not in text:
            raise RuntimeError("Owned dedicated child did not save and exit cleanly")
        if any(word in text for word in ("ERROR:", "Unhandled exception", "leaked", "WARNING:")):
            raise RuntimeError("Dedicated native log requires inspection")


def reap(root, phase, children, streams):
    exits = []
    for name, child in children:
        if child.poll() is None:
            child.terminate()
            try:
                child.wait(timeout=8)
            except subprocess.TimeoutExpired:
                child.kill()
        code = child.wait()
        exits.append({"name": name, "pid": child.pid, "exit": code, "reaped": True})
    for stream in streams:
        stream.close()
    (root / f"processes-{phase}.json").write_text(json.dumps(exits, indent=2))


def run(args, executable):
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=True)
    phase = "cold" if args.resume else "live"
    port = choose_port(root, args.resume)
    extra = ["--address=" + args.address] + (["--resume"] if args.resume else []) + (["--solo"] if args.solo else [])
    if args.lifecycle_only:
        extra.append("--lifecycle-only")
    children, streams = [], []
    try:
        for name in (("Alice",) if args.solo else ("Alice", "Bob")):
            child, logs = start_client(executable, root, port, phase, name, extra, not args.executable, args.isolated_displays)
            children.append((name, child))
            streams.extend(logs)
            if name == "Alice":
                wait_file(root / f"alice-{phase}-ready", child)
        until = time.monotonic() + 140
        while any(child.poll() is None for _, child in children) and time.monotonic() < until:
            time.sleep(0.2)
        for stream in streams:
            stream.flush()
        check_logs(root, phase, children)
        print(f"PASS interactive {phase}: separate dedicated child and snapshot-only windowed clients")
    finally:
        reap(root, phase, children, streams)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--executable", type=Path, help="Extracted self-contained game, not a source editor")
    parser.add_argument("--resume", action="store_true")
    parser.add_argument("--isolated-displays", action="store_true", help="Own a separate temporary Xvfb display per client")
    parser.add_argument("--solo", action="store_true")
    parser.add_argument("--address", default="127.0.0.1", choices=("127.0.0.1", "127.0.0.2"))
    parser.add_argument("--lifecycle-only", action="store_true", help="Focus menu/save/leave/Resume lifecycle without the separate vendor expedition")
    args = parser.parse_args()
    executable = str(args.executable.resolve()) if args.executable else shutil.which("godot-mono")
    if not executable:
        parser.error("Pinned godot-mono must be on explicit PATH")
    run(args, executable)


if __name__ == "__main__":
    main()
