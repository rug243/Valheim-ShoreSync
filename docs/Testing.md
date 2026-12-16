# Build and test ShoreSync

Open ShoreSync.slnx in Rider or work from the repository root. Use Python 3.12 and the .NET 10 SDK. On Windows use python in place of python3.

## Offline checks

Run `python3 tools/verify.py`. This checks package metadata, exercises the assembly reader and runs the terrain, cache and depth tests. These checks need no Valheim installation. The GitHub workflow runs the same checks on Windows and macOS.

Tests cover partial terrain coverage, shared corners and edges, repeated edits, returning to the original ground level, legacy cache reads and cache round trips. They cannot verify rendered map pixels or in-game water behaviour.

## Local build

Use your own installation of Valheim 1.0.32 and BepInEx 5.4.23.6. The project reads reference assemblies locally. It does not include game libraries.

1. Set the ValheimRoot environment variable to the Valheim install directory. The standard Steam library on macOS is detected automatically.
2. If your loader lives in a manager profile, set CoreDir to that profile's BepInEx/core directory. It must contain BepInEx.dll and 0Harmony.dll.
3. Run `python3 tools/package.py`. It builds the managed plugin, runs tests, verifies the packaged assembly and simulates reinstall and removal in a temporary folder. Find the ZIP in dist.
4. To inspect integration targets, run `dotnet tests/AssemblyChecks/bin/Release/net10.0/AssemblyChecks.dll PATH --api` separately with the paths to assembly_valheim.dll and LivingMap.dll. The checks inspect metadata without executing either file.

## Field checks

Use fresh disposable local saves, hosting off and a separate test profile. Compare LivingMap alone and with ShoreSync at the same zoom, position and simulation settings. Check both maps, pins and exploration. Cross a tile boundary in each direction, wait at least 30 seconds on each side and fully restart. Compare only samples with matching coverage. Check a second world for isolation.

On a separate test shore, raise a visible bank, restart, then excavate the same bank. Confirm the second shape before moving, after returning and after restart. Compare the ground and the map separately. A narrow channel can be smaller than a map pixel. Check water depth with the Water switch on and off in comparable weather. Keep saves and raw logs private.
