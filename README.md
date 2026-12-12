# Outfit Manager

Save a top and pants as a named outfit for your PMC in **SPT 4.1.6**. Try on unlocked clothing, dress each Gear Rack mannequin, and equip its outfit with its kit.

[Download Outfit Manager](https://github.com/SadBazooka/OutfitManager/releases/latest) · [Release notes](https://github.com/SadBazooka/OutfitManager/releases)

## Install or update

Close the game and extract the release ZIP into the SPT folder containing `EscapeFromTarkov.exe`. Allow it to replace `BepInEx/plugins/OutfitManager/OutfitManager.dll`, then start the game. Your saved outfits and settings live outside the plugin folder.

## Fitting room

On **Character → Overall**, click **Fitting room** below your stats. Drag to rotate your PMC, right-drag to pan, and scroll to zoom. Use **Try gear** to see how your clothing looks with equipment.

[![Trying on clothing in the fitting room](screenshots/v1.11.2-fitting-room.jpg)](https://imgur.com/yTCPjBJ)

| Action | Result |
| --- | --- |
| **Apply without saving** | Wear the combination immediately. No name required. |
| **Apply and save** | Save the named outfit and wear it. |
| **Save outfit** | Save the combination and keep your current clothes. |

When opened from the Gear Rack, both **Apply** actions dress the selected mannequin.

To make a variation, load a preset and enter a new name. **New outfit** means saving will create a copy. Keep the original name to stay in **Editing** mode. The buttons change to **Apply and update** and **Update outfit**, and you’ll be asked to confirm before overwriting. Names ignore case and surrounding spaces.

## Gear Rack and Kits

Each mannequin has its own clothing selection. Choose any top and pants unlocked for your PMC, including modded clothing and pants normally hidden on mannequins. Hover over a piece to preview it with the other half of that mannequin’s outfit.

| Gear Rack control | What it does |
| --- | --- |
| **Fitting room** below the pose | Try combinations and apply them to this mannequin. |
| **Outfits** below the top | Preview and apply a saved outfit in one click. |
| **Outfit Manager** below the pants | Open the same gallery you use on Overall. Click a card to dress this mannequin. |

In **Kits → Custom**, select a mannequin to see what your PMC will wear. **Equip** applies the outfit along with the gear. Leaving the top or pants at the mannequin default keeps your PMC’s current clothing for that part. **Exchange** swaps gear only.

The game remembers each mannequin’s choices locally. Some clothing that the base game hides on mannequins may clip.

[![Mannequin clothing and outfit controls in the Gear Rack](screenshots/v1.13.0-gear-rack.jpg)](https://imgur.com/QrFET63)

## Gallery and quick switching

Open **Outfit Manager** on Overall to save what you’re wearing or browse your gallery. Click a card to equip it. Use the pencil to edit, or right-click a card to edit, rename, or delete it. **Show gear** adds your equipped gear to previews.

[![Saved outfits in the gallery](screenshots/v1.11.2-gallery.png)](https://imgur.com/ZgWdv4b)

Open **Outfits** and hover over a name to see the combination. Click to equip both pieces.

[![Outfit preview beside the preset dropdown](screenshots/v1.11.2-outfit-hover.png)](https://imgur.com/iyRKz5Y)

Hover over a top or pants in the regular Overall dropdowns to preview the piece with your current clothing.

[![Clothing preview in the Overall dropdown](screenshots/v1.11.2-clothing-hover.png)](https://imgur.com/RKj5Dm4)

## Settings and saves

Adjust the previews under **F12 → Outfit Manager**. Set both background sliders to **100%** for automatic framing.

- Each PMC’s outfits are stored in `BepInEx/config/OutfitManager/<profile-id>.json`.
- Settings are stored in `BepInEx/config/local.spt.outfitmanager.cfg`.

## Build

With .NET SDK 8 or later installed, clone into `<SPT>/source/OutfitManager` and run `dotnet build -c Release` from the repository root. The plugin is written to `bin/OutfitManager.dll`.

If you keep the source elsewhere, point `SptRoot` at your installation with `dotnet build -c Release -p:SptRoot="D:\Games\SPT"`. [MIT license](LICENSE).
