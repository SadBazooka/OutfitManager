# Outfit Presets

Save your PMC's top and pants together under a name. Hover over a preset on **Character → Overall** to preview it, then click to equip both pieces.

## Install on SPT 4.1.6

1. Close the game client and download **OutfitPresets-1.3.0.zip** from [Releases](https://github.com/SadBazooka/SPT-OutfitPresets/releases).
2. Extract the archive into the SPT folder containing EscapeFromTarkov.exe. The plugin belongs at `BepInEx/plugins/OutfitPresets/OutfitPresets.dll`.
3. Start the client and open **Character → Overall**.

## Use

Choose a top and pants, open **Outfit Manager**, click **Save current outfit**, and enter a name. Each PMC has a separate preset list. The outfit selector sits below the clothing controls or below the optional head and voice controls when present.

Use the gallery to compare outfits. Drag the title bar to move the manager, drag the corner to resize it, or adjust thumbnail size with the slider. The gear checkbox shows or hides equipped items in previews.

![Overall screen controls](screenshots/v1.3-rows.png)

![Outfit Manager](screenshots/v1.3-manager.png)

## Build

Clone this repository into `<SPT>/source/OutfitPresets`. With a .NET SDK installed, run `.\build.ps1` in PowerShell. It builds against your installed game and BepInEx assemblies and writes `bin/OutfitPresets.dll`.

## License

[MIT](LICENSE)
