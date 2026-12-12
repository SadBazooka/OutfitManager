using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using EFT;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyTitle(OutfitManager.Plugin.DisplayName)]
[assembly: AssemblyProduct(OutfitManager.Plugin.DisplayName)]
[assembly: AssemblyVersion(OutfitManager.Plugin.Version)]
[assembly: AssemblyFileVersion(OutfitManager.Plugin.Version)]

namespace OutfitManager
{
    [BepInPlugin(Id, DisplayName, Version)]
    [BepInIncompatibility(PreviousInstall.PluginId)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "local.spt.outfitmanager";
        internal const string DisplayName = "Outfit Manager";
        internal const string Version = "1.13.0";
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Gear;
        internal static ConfigEntry<bool> SculptedLighting;
        internal static ConfigEntry<int> GallerySize, StudioLightPercent, StudioLightAngle;
        internal static ConfigEntry<string> Background;
        internal static ConfigEntry<int> BackgroundWidth, BackgroundHeight;
        void Awake()
        {
            Log = Logger;
            PreviousInstall.Migrate(Config, Log);
            Gear = Config.Bind("Preview", "ShowGear", false, "Show your equipped gear in outfit previews.");
            Background = Config.Bind("FittingRoom", "Background", "Hideout",
                new ConfigDescription("Background used in the fitting room.", new AcceptableValueList<string>(FittingBackdrop.Names)));
            var scaleRange = new AcceptableValueRange<int>(75, 150);
            BackgroundWidth = Config.Bind("FittingRoom", "Background width (%)", 100, new ConfigDescription(
                "Horizontal scale of the fitting room background. 100 fits the current window automatically.", scaleRange));
            BackgroundHeight = Config.Bind("FittingRoom", "Background height (%)", 100, new ConfigDescription(
                "Vertical scale of the fitting room background. 100 fits the current window automatically.", scaleRange));
            SculptedLighting = Config.Bind("FittingRoom", "3D lighting", false, "Use a side key light, soft shadows and rim lighting on the fitting room model.");
            StudioLightAngle = Config.Bind("FittingRoom", "Light angle (degrees)", 0, new ConfigDescription(
                "Rotate the lights around the PMC relative to the camera. Zero restores the original direction.",
                new AcceptableValueRange<int>(-180, 180)));
            StudioLightPercent = Config.Bind("FittingRoom", "Lighting (%)", 100, new ConfigDescription(
                "Intensity of the lights on the fitting room character.", new AcceptableValueRange<int>(20, 400)));
            GallerySize = Config.Bind("Gallery", "PreviewSize", 3, new ConfigDescription(
                "Size of outfit pictures in the gallery.", new AcceptableValueRange<int>(1, 5)));
            new Harmony(Id).PatchAll(typeof(Plugin).Assembly);
            Log.LogInfo($"{Info.Metadata.Name} loaded.");
        }
    }

    [HarmonyPatch(typeof(OverallScreen), nameof(OverallScreen.Show))]
    internal static class ShowOutfits
    {
        static void Postfix(OverallScreen __instance, Profile currentProfile, bool isInMatching)
        {
            try
            {
                CloseOutfits.Clean(__instance);
                if (isInMatching || currentProfile == null || currentProfile.Info.Side == EPlayerSide.Savage)
                    return;
                Clothing.Bind(__instance, currentProfile);
                var store = new OutfitStore(Path.Combine(BepInEx.Paths.ConfigPath, "OutfitManager"), currentProfile.Id);
                var preview = Component<OutfitPreview>(__instance.gameObject);
                preview.Bind(__instance);
                Component<OutfitPicker>(__instance.gameObject).Bind(__instance, new OutfitController(__instance, store), preview);
            }
            catch (Exception ex) { Plugin.Log.LogError(ex); }
        }

        static T Component<T>(GameObject host) where T : Component
        {
            return host.GetComponent<T>() ?? host.AddComponent<T>();
        }
    }

    [HarmonyPatch(typeof(OverallScreen), nameof(OverallScreen.Close))]
    internal static class CloseOutfits
    {
        static void Prefix(OverallScreen __instance) => Clean(__instance);

        internal static void Clean(OverallScreen screen)
        {
            screen.GetComponent<OutfitPicker>()?.Close();
            screen.GetComponent<OutfitPreview>()?.Clear();
        }
    }

    internal sealed class OutfitController
    {
        readonly OverallScreen screen;
        readonly RackTarget rack;
        internal OutfitController(RackTarget rack, OutfitStore store)
        {
            this.rack = rack;
            this.store = store;
        }

        internal void Current(out string top, out string bottom)
        {
            if (rack == null) Clothing.Current(screen, out top, out bottom);
            else if (!rack.TryCurrent(out top, out bottom))
                throw new InvalidOperationException(Strings.Get("Choose an available top and bottom before saving."));
        }

        readonly OutfitStore store;
        internal OutfitController(OverallScreen screen, OutfitStore store)
        {
            this.screen = screen;
            this.store = store;
        }
        public IReadOnlyList<Outfit> Outfits => store.Outfits;
        public bool ShowGear { get => Plugin.Gear.Value; set => Plugin.Gear.Value = value; }

        public string Save(string name)
        {
            try
            {
                Current(out var top, out var bottom);
                store.Save(name, top, bottom);
                return null;
            }
            catch (Exception ex) { return Report(ex); }
        }

        public string Equip(Outfit outfit)
        {
            try
            {
                if (rack != null) rack.Equip(outfit);
                else Clothing.Equip(screen, outfit.Top, outfit.Bottom);
                return null;
            }
            catch (Exception ex) { return Report(ex); }
        }

        internal string SaveCombination(string name, string top, string bottom, Outfit original = null)
        {
            try
            {
                if (original == null || !original.MatchesName(name)) store.Save(name, top, bottom);
                else store.Update(original, name, top, bottom);
                return null;
            }
            catch (Exception ex) { return Report(ex); }
        }

        internal string Rename(Outfit outfit, string name)
        {
            try { store.Update(outfit, name, outfit.Top, outfit.Bottom); return null; }
            catch (Exception ex) { return Report(ex); }
        }

        internal string Delete(Outfit outfit)
        {
            try { store.Delete(outfit); return null; }
            catch (Exception ex) { return Report(ex); }
        }

        static string Report(Exception ex)
        {
            Plugin.Log.LogWarning(ex.Message);
            return ex.Message;
        }
    }
}
