#!/usr/bin/env python3
"""Owned loopback ENet processes, bounded by the caller's aggregate native service."""

import argparse
import json
import shutil
import socket
import subprocess
import time
from pathlib import Path


def stop(process):
    # Only direct unreaped children owned by this invocation are signalled.
    if process.poll() is None:
        process.terminate()
        try:
            process.wait(timeout=15)
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait(timeout=5)


def check_native_logs(output, processes):
    for _, stream, label in processes:
        stream.flush()
        text = (output / (label + ".log")).read_text()
        if label != "invalid-server" and any(marker in text for marker in ("ERROR:", "SCRIPT ERROR", "Unhandled exception", "WARNING:")):
            raise RuntimeError("Native error in " + label)


def run(output, godot, party_only=False, lifecycle_only=False):
    root = Path(__file__).resolve().parents[2]
    if not output.is_absolute() or not output.is_dir() or any(output.iterdir()):
        raise ValueError("--output must be an existing, empty absolute test directory")
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as probe:
        probe.bind(("127.0.0.1", 0))
        port = probe.getsockname()[1]
    blackhole = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    blackhole.bind(("127.0.0.1", 0))
    unreachable = blackhole.getsockname()[1]
    processes = []
    records = []
    timeline = []

    def mark(event):
        timeline.append({"event": event, "utc_ns": time.time_ns(), "monotonic_ns": time.monotonic_ns()})

    def start(label, *args, expected=0):
        command = [godot, "--headless", "--path", str(root / "csharp/Game"), "--", *args]
        stream = (output / (label + ".log")).open("w")
        process = subprocess.Popen(command, cwd=root, stdout=stream, stderr=subprocess.STDOUT)
        processes.append((process, stream, label))
        records.append({"label": label, "command": command, "pid": process.pid, "expected_exit": expected})
        mark("started " + label)
        return process

    def wait_for(condition, seconds, detail, watched=()):
        deadline = time.monotonic() + seconds
        while time.monotonic() < deadline:
            if condition():
                mark(detail)
                return
            if any(p.poll() is not None for p in watched):
                raise RuntimeError("Process exited before " + detail)
            time.sleep(0.05)
        raise TimeoutError(detail)

    def play_phase(phase):
        server = start(phase + "-server", "--server", "--listen=127.0.0.1", f"--port={port}",
                       "--max-players=2", "--seed=26879", f"--save-dir={output / 'world'}")
        log = output / (phase + "-server.log")
        wait_for(lambda: "SERVER READY" in log.read_text(), 25, "server readiness", [server])
        extra = ["--resume"] if phase == "resume" else []
        if party_only:
            extra.append("--party-only")
        if lifecycle_only:
            extra.append("--lifecycle-only")
        alice = start(phase + "-alice", "--coop-client=Alice", f"--port={port}", f"--unreachable-port={unreachable}", f"--save-dir={output}", *extra)
        if phase == "live":
            wait_for(lambda: (output / "alice-ready").exists(), 55, "Alice readiness", [server, alice])
        bob = start(phase + "-bob", "--coop-client=Bob", f"--port={port}", f"--save-dir={output}", *extra)
        wait_for(lambda: alice.poll() is not None and bob.poll() is not None, 75, "two independent clients finish", [server])
        if alice.returncode != 0 or bob.returncode != 0:
            raise RuntimeError("Client check failed in " + phase)
        stop(server)
        if server.returncode != 0 or "SERVER STOPPED saved world=" not in log.read_text():
            raise RuntimeError("Server did not perform graceful durable shutdown")

    def reject_invalid_save():
        invalid = output / "invalid-world"
        shutil.copytree(output / "world", invalid)
        original = b'{"version":99}'
        (invalid / "checkpoint.json").write_bytes(original)
        bad = start("invalid-server", "--server", "--listen=127.0.0.1", f"--port={port}", f"--save-dir={invalid}", expected=1)
        wait_for(lambda: bad.poll() is not None, 25, "invalid save startup rejection")
        if bad.returncode != 1 or (invalid / "checkpoint.json").read_bytes() != original:
            raise RuntimeError("Invalid save was admitted or modified")
        if "SERVER READY" in (output / "invalid-server.log").read_text():
            raise RuntimeError("Server listened before save admission")

    try:
        for phase in (("live",) if party_only or lifecycle_only else ("live", "resume")):
            play_phase(phase)
        if not party_only and not lifecycle_only:
            reject_invalid_save()
        check_native_logs(output, processes)
        if lifecycle_only:
            print("PASS valid-action lifecycle: both peers save, leave durably and rejoin the same world with fresh sessions")
        elif party_only:
            print("PASS late join: both peers observe two players before normal movement/save and fresh snapshots")
        else:
            print("PASS separate-process ENet admission, two peers, authoritative movement/progress, session/replay, capacity, live/cold reconnect and invalid-save original protection")
    finally:
        blackhole.close()
        for process, stream, _ in reversed(processes):
            stop(process)
            stream.close()
        for record, (process, _, _) in zip(records, processes):
            record["exit"] = process.returncode
            record["reaped"] = process.poll() is not None
            mark("reaped " + record["label"] + " exit=" + str(process.returncode))
        (output / "processes.json").write_text(json.dumps(records, indent=2) + "\n")
        (output / "timeline.json").write_text(json.dumps(timeline, indent=2) + "\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--godot", default=shutil.which("godot-mono"))
    parser.add_argument("--party-only", action="store_true", help="Minimized normal-action late-join snapshot regression")
    parser.add_argument("--lifecycle-only", action="store_true", help="Valid actions, both durable departures and fresh-session live reconnects")
    args = parser.parse_args()
    if not args.godot:
        parser.error("Put the pinned Godot .NET executable on PATH")
    run(args.output, args.godot, args.party_only, args.lifecycle_only)


if __name__ == "__main__":
    main()
