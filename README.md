# Outfit Manager

Save your PMC’s top and pants as a named outfit in SPT 4.1.6. Use the fitting room to try unlocked clothing with your gear before saving.

![PMC trying on clothing in the Woods fitting room](screenshots/v1.11.1-woods-1920.jpg)

![Outfit Manager gallery with four saved sets, edit buttons and the Show gear checkbox](screenshots/v1.9-manager.png)

**Gallery.** Open **Outfit Manager** from the Overall screen to see your saved sets. Click a card to equip it, use the pencil to edit it, or toggle **Show gear** to preview your equipped gear over the clothing.

![Expanded Outfits dropdown with Island scout highlighted and its preview beside the list](screenshots/v1.9.1-selector.png)

**Quick switch.** On **Character → Overall**, open **Outfits** and hover over a name to see its preview beside the list. Click to equip the top and pants together.

## Install

Close the client, extract the ZIP into the SPT folder containing `EscapeFromTarkov.exe`, then start the game. [Download the latest release](https://github.com/SadBazooka/OutfitManager/releases/latest).

Upgrading from **1.10.0 or earlier**? Remove the old plugin DLL first. Keep `BepInEx/config` so your outfits and settings migrate.

## Use

- **Save** your current clothing from **Overall → Outfit Manager → Save current outfit**.
- **Create new outfit** opens the fitting room with your unlocked clothing, including modded items. Drag to rotate your PMC, scroll to zoom, and use **Try gear** to try on equipment.
- **Adjust the preview** under **F12 → Outfit Manager**. Set both background sliders to **100%** for automatic framing.

Each PMC’s outfits are stored in `BepInEx/config/OutfitManager/<profile-id>.json`. Settings are in `BepInEx/config/local.spt.outfitmanager.cfg`.

## Build

With .NET SDK 8 or later installed, clone into `<SPT>/source/OutfitManager` and run `dotnet build -c Release` from the repository root. The plugin is written to `bin/OutfitManager.dll`.

If you keep the source elsewhere, pass the path to your SPT 4.1.6 installation with `dotnet build -c Release -p:SptRoot="D:\Games\SPT"`. [MIT license](LICENSE).
