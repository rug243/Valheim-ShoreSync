"""Build a local package using local references. Never install or upload."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
os.chdir(root)
os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1",
                  DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true",
                  DOTNET_CLI_HOME=str(root / "private/cli"))
sdk = shutil.which("dotnet") or str(Path.home() / ".dotnet/dotnet")
def run(*args):
    subprocess.run(args, check=True)

run(sys.executable, "tools/check.py")
for project in ("src", "tests/CoreChecks", "tests/AssemblyChecks"):
    run(sdk, "build", project, "-c", "Release", "-m:1", "-warnaserror",
        "-p:UseSharedCompilation=false")
run(sdk, "tests/CoreChecks/bin/Release/net10.0/CoreChecks.dll")
manifest = Path("thunderstore/manifest.json")
version = json.loads(manifest.read_text(encoding="utf8"))["version_number"]
dll = Path("src/bin/Release/netstandard2.1/ShoreSync.dll")
check = "tests/AssemblyChecks/bin/Release/net10.0/AssemblyChecks.dll"
run(sdk, check, dll, "--release", version)
plugin = "plugins/ShoreSync/ShoreSync.dll"
files = {name: Path(name).read_bytes() for name in ("README.md", "CHANGELOG.md", "LICENSE")}
files.update({"manifest.json": manifest.read_bytes(), "icon.png": Path("thunderstore/icon.png").read_bytes(),
              plugin: dll.read_bytes()})
for name, data in files.items():
    for marker in ("/Users/", "/home/", "\\Users\\", str(root)):
        if any(marker.encode(enc) in data for enc in ("utf-8", "utf-16le")):
            raise ValueError(f"Local path in {name}")
dest = Path("dist") / f"ShoreSync-{version}.zip"
dest.parent.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=dest.parent) as tmp:
    stage = Path(tmp)
    archive = stage / dest.name
    with ZipFile(archive, "w") as z:
        for name, data in sorted(files.items()):
            entry = ZipInfo(name)
            entry.create_system = 3
            entry.external_attr = 0o100644 << 16
            z.writestr(entry, data, compress_type=ZIP_DEFLATED, compresslevel=9)
    with ZipFile(archive) as z:
        if z.namelist() != sorted(files) or z.testzip() is not None:
            raise ValueError("Unexpected archive layout or damaged entry")
        z.extractall(stage)
        for name, data in files.items():
            if (stage / name).read_bytes() != data:
                raise ValueError(name)
        run(sdk, check, stage / plugin, "--release", version)
        sentinel = stage / "config/rug243.shoresync.cfg"
        sentinel.parent.mkdir()
        sentinel.write_bytes(b"[Map]\nEnabled = false\n")
        z.extractall(stage)
        (stage / plugin).unlink()
        if list(stage.rglob("*.dll")) or sentinel.read_bytes() != b"[Map]\nEnabled = false\n":
            raise ValueError("Mock removal or config preservation failed")
    archive.replace(dest)
print("PASS ZIP readback, mock reinstall and removal", dest, hashlib.sha256(dest.read_bytes()).hexdigest())
