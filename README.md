# Outfit Manager

Save your PMC’s top and pants as a named outfit in SPT 4.1.6. Hover to preview it on **Character → Overall**, then click to equip both pieces.

![PMC trying on clothing in the Woods fitting room](screenshots/v1.11.1-woods-1920.jpg)

## Install

Close the client, extract the ZIP into the SPT folder containing `EscapeFromTarkov.exe`, then start the game. [Download the latest release](https://github.com/SadBazooka/OutfitManager/releases/latest).

Upgrading from **1.10.0 or earlier**? Remove the old plugin DLL first. Keep `BepInEx/config` so your outfits and settings migrate.

## Use

- **Save** your current clothing from **Overall → Outfit Manager → Save current outfit**.
- **Edit** a saved outfit with the pencil in the gallery, or select **Create new outfit** to browse unlocked clothing, including modded items. **Try gear** lets you preview equipment.
- **Adjust the preview** under **F12 → Outfit Manager**. Set both background sliders to **100%** for automatic framing.

Each PMC’s outfits are stored in `BepInEx/config/OutfitManager/<profile-id>.json`. Settings are in `BepInEx/config/local.spt.outfitmanager.cfg`.

## Build

Clone into `<SPT>/source/OutfitManager` and run `.\build.ps1` with the .NET SDK installed. The output is `bin/OutfitManager.dll`. [MIT license](LICENSE).
