# ShoreSync changes

## 0.3.2 · First public beta

- Update LivingMap coastlines as nearby modified terrain loads.
- Keep better measurements when terrain leaves the active area and reconcile shared edges between adjacent tiles.
- Refresh earlier edits when the surrounding terrain is fully loaded. Revisit a changed shoreline to update the local map.
- Save corrections per world. Older cache files remain available for rollback.
- Refresh local water depth after terrain changes to help reduce incorrect flooding.
- Control map updates and water refresh independently.

Tested on Windows and macOS with Valheim 1.0.32, LivingMap 0.19.2 and BepInEx 5.4.23.6.
