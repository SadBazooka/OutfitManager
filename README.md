# Outfit Manager

Save your PMC’s top and pants as a named outfit in SPT 4.1.6. Use the fitting room to try unlocked clothing with your gear before saving.

[![BEAR PMC wearing the Cultist Hunter top and P-40 pants in the Factory fitting room](screenshots/v1.11.2-fitting-room.jpg)](https://i.imgur.com/sQTgnnv.jpeg)

**Gallery.** Open **Outfit Manager** from the Overall screen to see your saved sets. Click a card to equip it, use the pencil to edit it, or toggle **Show gear** to preview your equipped gear over the clothing.

![Four outfits in the gallery with the PMC standing at ease](screenshots/v1.11.2-gallery.png)

**Quick switch.** On **Character → Overall**, open **Outfits** and hover over a name to see its preview beside the list. Click to equip the top and pants together.

![Expanded Outfits dropdown with Island scout highlighted and its preview beside the list](screenshots/v1.11.2-outfit-hover.png)

**Clothing preview.** Hover over a top or a pair of pants in the regular Overall dropdowns to see it together with the other half of your current outfit.

![Slipknot tee previewed with the PMC’s current pants](screenshots/v1.11.2-clothing-hover.png)

## Install

Close the client, extract the ZIP into the SPT folder containing `EscapeFromTarkov.exe`, then start the game. [Download the latest release](https://github.com/SadBazooka/OutfitManager/releases/latest).

## Use

- **Save** your current clothing from **Overall → Outfit Manager → Save current outfit**.
- **Create new outfit** opens the fitting room with your unlocked clothing, including modded items. Drag to rotate your PMC, scroll to zoom, and use **Try gear** to try on equipment.
- **Adjust the preview** under **F12 → Outfit Manager**. Set both background sliders to **100%** for automatic framing.

Each PMC’s outfits are stored in `BepInEx/config/OutfitManager/<profile-id>.json`. Settings are in `BepInEx/config/local.spt.outfitmanager.cfg`.

## Build

With .NET SDK 8 or later installed, clone into `<SPT>/source/OutfitManager` and run `dotnet build -c Release` from the repository root. The plugin is written to `bin/OutfitManager.dll`.

If you keep the source elsewhere, pass the path to your SPT 4.1.6 installation with `dotnet build -c Release -p:SptRoot="D:\Games\SPT"`. [MIT license](LICENSE).
