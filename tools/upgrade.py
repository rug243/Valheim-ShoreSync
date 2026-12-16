"""Check a local package upgrade using only files in a temporary profile."""
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import zipfile

plugin = "plugins/ShoreSync/ShoreSync.dll"
expected = {plugin, "CHANGELOG.md", "README.md", "LICENSE", "icon.png", "manifest.json"}

def package(path):
    with zipfile.ZipFile(path) as archive:
        if sorted(archive.namelist()) != sorted(expected) or archive.testzip():
            raise ValueError("Unexpected package contents")
        return json.loads(archive.read("manifest.json")), archive.read(plugin)

def check(old, new):
    first, before = package(old)
    second, after = package(new)
    if first["name"] != second["name"] or second["name"] != "ShoreSync":
        raise ValueError("Package identity changed")
    if [int(x) for x in first["version_number"].split(".")] >= [int(x) for x in second["version_number"].split(".")]:
        raise ValueError("Expected a newer version")
    with tempfile.TemporaryDirectory() as directory:
        root = Path(directory)
        dll = root / plugin
        dll.parent.mkdir(parents=True)
        dll.write_bytes(before)
        keep = {"config/rug243.shoresync.cfg": b"[Map]\nEnabled = false\n",
                "config/rug243.shoresync.water.cfg": b"[Water]\nEnabled = false\n",
                "config/ShoreSync/example.bin.gz": b"cache sentinel"}
        for name, data in keep.items():
            path = root / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        dll.write_bytes(after)
        if dll.read_bytes() != after or list(root.rglob("*.dll")) != [dll]:
            raise ValueError("Upgrade failed")
        dll.unlink()
        if {p.relative_to(root).as_posix(): p.read_bytes() for p in root.rglob("*") if p.is_file()} != keep:
            raise ValueError("Unexpected profile changes")
    print("PASS simulated file replacement and removal", hashlib.sha256(after).hexdigest())

if __name__ == "__main__":
    check(*sys.argv[1:])
