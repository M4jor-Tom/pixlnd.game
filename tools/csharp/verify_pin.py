"""Verify the immutable generator input before uv installs or runs it."""
import gzip
import hashlib
import json
import os
import subprocess
import tarfile
from pathlib import Path

TOOLS = Path(__file__).resolve().parent


def verify_pin():
    pin = json.loads((TOOLS / "generator-pin.json").read_text())
    archive = TOOLS / pin["archive"]
    payload = archive.read_bytes()
    if hashlib.sha256(payload).hexdigest() != pin["archiveSha256"]:
        raise ValueError("Pinned generator archive hash mismatch")
    source_tar = gzip.decompress(payload)
    if hashlib.sha256(source_tar).hexdigest() != pin["sourceTarSha256"]:
        raise ValueError("Pinned generator source tar hash mismatch")
    sibling = os.environ.get("PIXLND_CSHARP_GENERATOR")
    if sibling:
        revision = subprocess.check_output(["git", "-C", sibling, "rev-parse", "HEAD"], text=True).strip()
        if revision != pin["revision"]:
            raise ValueError(f"Sibling generator revision mismatch: {revision}")
        source = subprocess.check_output(["git", "-C", sibling, "archive", "--format=tar", revision])
        if source != source_tar:
            raise ValueError("Sibling source does not match the pinned archive")
    return pin


def verify_installed():
    import importlib.metadata

    import linkml_csharp.generator

    pin = verify_pin()
    if importlib.metadata.version("linkml-csharp") != pin["packageVersion"]:
        raise ValueError("Installed generator version mismatch")
    if importlib.metadata.version("linkml") != pin["linkmlVersion"]:
        raise ValueError("Installed LinkML version mismatch")
    with tarfile.open(TOOLS / pin["archive"]) as archive:
        for path in Path(linkml_csharp.generator.__file__).parent.rglob("*"):
            if path.suffix not in {".py", ".jinja2"}:
                continue
            member = "src/linkml_csharp/" + str(path.relative_to(Path(linkml_csharp.generator.__file__).parent))
            if archive.extractfile(member).read() != path.read_bytes():
                raise ValueError(f"Installed generator source mismatch: {member}")


if __name__ == "__main__":
    verify_pin()
