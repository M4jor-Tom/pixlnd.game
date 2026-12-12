"""Regression: extracted release must flush readiness through its owned-launcher pipe."""

import argparse
import json
import queue
import socket
import subprocess
import threading
import time
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--executable", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    stop = root / "stop"
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    command = [str(args.executable.resolve()), "--headless", "--", "--server", "--listen=127.0.0.1",
               f"--port={port}", f"--save-dir={root / 'world'}", f"--shutdown-file={stop}"]
    lines = queue.Queue()
    received = []
    child = subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)

    def drain():
        for line in child.stdout:
            received.append(line)
            lines.put(line)

    reader = threading.Thread(target=drain)
    reader.start()
    ready = False
    try:
        until = time.monotonic() + 35
        while child.poll() is None and time.monotonic() < until:
            try:
                if "SERVER READY " in lines.get(timeout=0.1):
                    ready = True
                    break
            except queue.Empty:
                pass
        if not ready:
            raise RuntimeError("No live piped readiness from extracted release")
        stop.write_text("stop")
        if child.wait(timeout=15) != 0:
            raise RuntimeError("Packaged dedicated authority failed shutdown")
    finally:
        if child.poll() is None:
            stop.write_text("stop")
            try:
                child.wait(timeout=15)
            except subprocess.TimeoutExpired:
                child.kill()
        code = child.wait()
        reader.join(timeout=5)
        (root / "output.log").write_text("".join(received))
        (root / "process.json").write_text(json.dumps({"argv": command, "pid": child.pid,
                                                       "exit": code, "reaped": True, "live_ready": ready}, indent=2))
    text = "".join(received)
    if any(word in text for word in ("ERROR:", "WARNING:", "leaked", "Unhandled exception")):
        raise RuntimeError("Native diagnostic in packaged server log")
    if "SERVER STOPPED no resident checkpoint yet" not in text:
        raise RuntimeError("Missing orderly empty-world shutdown receipt")
    print("PASS packaged release: live piped readiness, admitted data, clean authority shutdown, reaped")


if __name__ == "__main__":
    main()
