"""Offline package checks. No game or loader required."""
import json
import re
import struct
from pathlib import Path

root = Path(__file__).resolve().parents[1]
pack = root / "thunderstore"
manifest = json.loads((pack / "manifest.json").read_text(encoding="utf8"))
assert manifest["name"] == "ShoreSync"
assert manifest["website_url"].startswith("https://")
assert 0 < len(manifest["description"]) <= 250
assert re.fullmatch(r"\d+\.\d+\.\d+", manifest["version_number"])
assert manifest["dependencies"] == [
    "denikson-BepInExPack_Valheim-5.4.2360", "j1gA-LivingMap-0.19.2"]
icon = (pack / "icon.png").read_bytes()
assert icon.startswith(b"\x89PNG\r\n\x1a\n")
assert struct.unpack(">II", icon[16:24]) == (256, 256)
assert manifest["version_number"] in (root / "CHANGELOG.md").read_text(encoding="utf8")
assert "MIT License" in (root / "LICENSE").read_text(encoding="utf8")
readme = (root / "README.md").read_text(encoding="utf8")
assert all(s in readme for s in ["ShoreSync", "1.0.32", "LivingMap", "Macheim", "r2modman"])
assert not re.search(r"/Users/|[A-Za-z]:\\|local\.valheim\.", readme)
print("PASS metadata, icon dimensions, changelog, license and README")
