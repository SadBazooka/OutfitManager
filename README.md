# Outfit Manager

Save your PMC's top and pants as a named outfit in SPT 4.1.6. Hover over an outfit on **Character → Overall** to preview it, then click to equip both pieces. Open the fitting room to browse your unlocked clothing and see how it looks with your gear.

![PMC and clothing catalog in the Woods fitting room at 3440×1440](screenshots/v1.11.1-woods-3440.jpg)

Fitting room views at 3440×1440 · [Woods](screenshots/v1.11.1-woods-3440.jpg) · [Factory](screenshots/v1.11.1-factory-3440.jpg) · [The Lab](screenshots/v1.11.1-the-lab-3440.jpg)

## Install on SPT 4.1.6

1. Close the game client and download the Outfit Manager ZIP from the [latest release](https://github.com/SadBazooka/OutfitManager/releases/latest).
2. Extract the archive into the SPT folder containing EscapeFromTarkov.exe. The plugin belongs at `BepInEx/plugins/OutfitManager/OutfitManager.dll`.
3. Start the client and open **Character → Overall**.

**Upgrading from 1.10.0 or earlier?** With the client closed, remove the previous plugin DLL before extracting the new ZIP. Leave the files in `BepInEx/config` in place. On first launch, Outfit Manager moves your settings and all PMC preset files to their new paths. If both versions already have data for the same profile, the current file takes priority and the previous file is kept in a backup folder.

## Use

Choose a top and pants, open **Outfit Manager**, click **Save current outfit**, and enter a name. Each PMC has a separate preset list. The outfit selector sits below the clothing controls or below the optional head and voice controls when present.

The **Outfits** dropdown shows up to six presets at once. With more than six, use the mouse wheel or drag the scrollbar to reach the rest.

Use the gallery to compare outfits. Drag the title bar to move the manager, drag the corner to resize it, or adjust thumbnail size with the slider. The gear checkbox shows or hides equipped items in previews.

Click a picture to equip the outfit. The white pencil in the upper-right corner opens that preset in the fitting room. The red trash can in the upper-left corner asks for confirmation before deleting it.

![Overall clothing preset selector and hover preview](screenshots/v1.9.1-selector.png)

![Outfit Manager gallery](screenshots/v1.9-manager.png)

### Fitting room

Hover over a top or bottom in the standard clothing dropdowns to see it with the other piece your PMC is wearing.

In **Outfit Manager**, select **Create new outfit** to open the full-screen fitting room. Browse the **Clothing** catalog or search for a piece by name. Select a card to try it on. The upper- and lower-body lists come from your PMC's clothing selectors, including available pieces registered by clothing mods.

Drag the model to rotate it, right-drag to pan, and scroll to zoom. Under **Pose**, select **Inspect weapon** to watch the PMC examine the equipped firearm. The animation repeats while selected. **Weapon in hands** uses the usual menu stance.

Under **Background**, choose **Factory**, **Woods** or **The Lab** for a blurred view of Tarkov's own menu panoramas. The PMC and clothing catalog stay sharp. These options work with or without Menu Overhaul. **Hideout**, **Slate** and **Olive** are also available. The fitting room remembers its own selection.

The fitting room background reaches both screen edges even when Tarkov centers the inventory controls in a narrower area. At 3440×1440, Factory, Woods and The Lab show more of the panorama on either side at the same vertical framing as 16:9. To adjust the background while the room is open, go to **F12 → Outfit Manager → FittingRoom** and move **Background width (%)** or **Background height (%)**. Each slider ranges from 75% to 150%. Set both to 100% to restore automatic framing.

[Compare The Lab before and after the ultrawide fix at 3440×1440](screenshots/v1.11.1-lab-ultrawide.jpg)

[Compare the Woods menu panorama with the fitting room blur](screenshots/v1.10-menu-blur.jpg)

Open **Try gear** and pick a slot to open the game's **Available** window, the same picker used on the Gear screen. Drag the title bar, search by name, or switch between the grid and text list. Click an item to try it on. Visually identical copies share a tile. **Show gear** controls the worn equipment independently of the pose.

With **Equip From Weapon Rack** installed, you can also try items from the rack. The fitting room hides the source labels on these cards.

Enter a name above the catalog and select **Save outfit** to create a preset. To change an existing one, select **Load preset**, choose its name, and use **Save changes** when ready. **Back** discards unsaved changes. Only the name, top and pants are stored in the preset.

![Inspecting an AKS-74U in the fitting room](screenshots/v1.9.1-inspect.png)

![Trying on headwear with the game's Available window](screenshots/v1.9-gear.png)

[View the armed pose with Show gear off](screenshots/v1.6-armed-pose.png)

[Compare the fitting room's previous and updated antialiasing](screenshots/v1.7-antialiasing.png)

## Presets and settings

Press **F12** and open **Outfit Manager** to adjust preview settings. Both paths below are relative to the SPT folder containing `EscapeFromTarkov.exe`.

- **Saved outfits** — `BepInEx/config/OutfitManager/<profile-id>.json`. The mod creates a file for each PMC when you save that PMC's first outfit. Back up this folder to keep your named presets.
- **Preview settings** — `BepInEx/config/local.spt.outfitmanager.cfg`. In `[Preview]`, `ShowGear` controls whether equipped gear appears in previews (default `false`). In `[Gallery]`, `PreviewSize` sets thumbnail size from 1 to 5 (default 3). In `[FittingRoom]`, `Background` stores your selected backdrop (default `Hideout`).

## VirusTotal

[View the VirusTotal report for the original 1.3.0 binary](https://www.virustotal.com/gui/file/56b430b46b750da26e5bd07dd46366bdf610326021179bf713fd0742190854f5/detection)

## Build

Clone this repository into `<SPT>/source/OutfitManager`. With a .NET SDK installed, run `.\build.ps1` in PowerShell. It builds against your installed game and BepInEx assemblies and writes `bin/OutfitManager.dll`.

## License

[MIT](LICENSE)
