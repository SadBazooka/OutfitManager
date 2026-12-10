using System;
using System.IO;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace OutfitManager
{
    internal static class PreviousInstall
    {
        internal const string PluginId = "local.spt.outfitpresets";
        private const string PresetFolder = "OutfitPresets";

        internal static void Migrate(ConfigFile config, ManualLogSource log)
        {
            var directory = Path.GetDirectoryName(config.ConfigFilePath);
            var previousConfig = Path.Combine(directory, PluginId + ".cfg");
            if (File.Exists(previousConfig))
            {
                if (!File.Exists(config.ConfigFilePath))
                {
                    File.Move(previousConfig, config.ConfigFilePath);
                    config.Reload();
                }
                else
                {
                    var backup = config.ConfigFilePath + ".previous-" + Guid.NewGuid().ToString("N") + ".bak";
                    File.Move(previousConfig, backup);
                    log.LogWarning("Kept the current settings and saved the previous settings at " + backup);
                }
            }

            var previous = Path.Combine(directory, PresetFolder);
            if (!Directory.Exists(previous)) return;
            var current = Path.Combine(directory, "OutfitManager");
            if (!Directory.Exists(current))
            {
                Directory.Move(previous, current);
                return;
            }

            foreach (var file in Directory.GetFiles(previous))
            {
                var target = Path.Combine(current, Path.GetFileName(file));
                if (!File.Exists(target)) File.Move(file, target);
            }
            if (Directory.GetFileSystemEntries(previous).Length == 0)
                Directory.Delete(previous);
            else
            {
                var backup = Path.Combine(current, "PreviousInstall-" + Guid.NewGuid().ToString("N"));
                Directory.Move(previous, backup);
                log.LogWarning("Kept the current presets and saved the remaining previous files at " + backup);
            }
        }
    }
}
