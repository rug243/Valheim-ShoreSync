# ShoreSync

**A Valheim mod that keeps your map and local water depth in sync with your changing coastline.**

When you raise a harbour wall, dig a canal or reclaim a beach, Valheim doesn't automatically update its map to reflect those changes.

ShoreSync measures the ground as you explore and sends the updated shoreline to [LivingMap](https://thunderstore.io/c/valheim/p/j1gA/LivingMap/) for display on your map and minimap. It also refreshes local water depth to help reduce incorrect flooding after terraforming.

**Beta 0.3.3** · Client-side · Windows and macOS · No server installation

## Install and update

Tested with **Valheim 1.0.32**, **LivingMap 0.19.2** and **BepInEx 5.4.23.6**. The map integration checks for that exact LivingMap version. Check compatibility before updating LivingMap.

1. Open your Valheim profile in **r2modman** on Windows or **Macheim** on Mac. Complete the loader setup for your platform.
2. Search for **ShoreSync** in the Thunderstore catalogue. Install it with dependencies and check that LivingMap is enabled.
3. Launch modded Valheim. Visit a changed shoreline and let nearby terrain load. Give it about 30 seconds, then reopen your map.

Each player who wants the effect installs ShoreSync. In Macheim, select Thunderstore in Browse Mods, then use Installed Mods → Check updates to choose updates. In r2modman, check your installed mods for updates. If you tried a manual build, back up your profile and remove the manual copy before installing through the catalogue. Keep just one ShoreSync.dll.

## What to expect

- **Your map remembers each world.** ShoreSync keeps measurements locally. If someone reshapes a bay while you're away, revisit it to refresh the coast. Stand close enough for the surrounding terrain to load.
- **You can reshape the same spot again.** A clear view of the surrounding terrain lets ShoreSync replace earlier measurements. When only part of the area is loaded, it keeps the better reading.
- **Map resolution matters.** Narrow cuts can fit inside a single map pixel. Straight edges can remain where terrain has yet to load. A small inlet is easier to see on the full map than on the minimap.
- **Water still moves.** The depth refresh addresses stale readings after terrain changes. Waves and storms can still flood low ground. ShoreSync leaves terrain, buildings and structural support unchanged.

## Settings and troubleshooting

Both features start enabled. To turn one off, quit Valheim and set the corresponding switch to false under your profile's BepInEx/config folder. Restart the game.

| File | Section | Switch |
| --- | --- | --- |
| rug243.shoresync.cfg | Map | Enabled |
| rug243.shoresync.water.cfg | Water | Enabled |

**Old coastline?** Revisit the area, check the LivingMap version and look for ShoreSync and Living Map in the BepInEx startup log. Other mods that replace map textures can interfere.

**Unexpected flooding?** Compare the same spot in similar weather with the Water switch off. Include the weather and what you changed when [reporting a problem](https://github.com/rug243/Valheim-ShoreSync/issues). Keep world saves, server details and personal paths private.

To uninstall, quit Valheim and remove ShoreSync through your manager. Keep dependencies used by other mods.

## Credits

Thanks to j1gA for LivingMap and the BepInEx community for the plugin framework. ShoreSync is an independent community project released under the MIT License.
