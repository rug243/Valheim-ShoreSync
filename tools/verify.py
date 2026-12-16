"""Run checks without game libraries."""
import os
from pathlib import Path
import shutil
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1",
                  DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true",
                  DOTNET_CLI_HOME=str(root / "private/cli"))
sdk = shutil.which("dotnet") or str(Path.home() / ".dotnet/dotnet")
def run(*cmd):
    subprocess.run(cmd, cwd=root, check=True)

run(sys.executable, "tools/check.py")
project = "tests/AssemblyChecks"
run(sdk, "run", "--project", project, "-c", "Release", "-p:UseSharedCompilation=false")
run(sdk, "run", "--project", "tests/CoreChecks", "-c", "Release", "-p:UseSharedCompilation=false")
