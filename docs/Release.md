# Release checklist

1. Check the version in the project, plugin declarations, manifest, changelog and README. Verify the two dependency versions and test the LivingMap integration against its exact supported version.
2. Follow [the build and test guide](Testing.md). Use one managed DLL on Windows and macOS. Compare SHA-256 hashes of the tested and packaged DLL.
3. Check a clean profile and an upgrade with existing settings and a populated cache. Run `python3 tools/upgrade.py OLD.zip NEW.zip` for a simulated upgrade. Check real manager behaviour separately.
4. Inspect the six ZIP entries. Include only manifest.json, README.md, CHANGELOG.md, LICENSE, icon.png and plugins/ShoreSync/ShoreSync.dll. Keep saves, credentials, loader files, dependencies and game assemblies out of releases.
5. Review the rendered listing, support links, licence and limitations. Keep the Thunderstore team and package name stable across releases. Tag the reviewed commit and attach the verified ZIP to the matching GitHub release.
6. After publication, check catalogue discovery and a clean install on both platforms. Check update delivery once a newer version is available.
