using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using EFT;
using EFT.Customization;
using EFT.UI;
using HarmonyLib;

namespace OutfitManager
{
    internal static class Clothing
    {
        private sealed class Options
        {
            public List<CustomizationSuite> Tops;
            public List<CustomizationSuite> Bottoms;
        }

        private static readonly ConditionalWeakTable<OverallScreen, Profile> Profiles =
            new ConditionalWeakTable<OverallScreen, Profile>();
        private static readonly ConditionalWeakTable<InventoryClothingSelectionPanel, Options> Pickers =
            new ConditionalWeakTable<InventoryClothingSelectionPanel, Options>();

        internal static void Bind(OverallScreen screen, Profile currentProfile)
        {
            Profiles.Remove(screen);
            if (currentProfile != null && currentProfile.Info.Side != EPlayerSide.Savage)
                Profiles.Add(screen, currentProfile);
        }

        internal static Profile GetProfile(OverallScreen screen)
        {
            if (!screen || !Profiles.TryGetValue(screen, out var profile))
                throw new InvalidOperationException(Strings.Get("Open your PMC’s Overall screen to use outfits."));
            return profile;
        }

        internal static string ProfileId(OverallScreen screen) => GetProfile(screen).Id;

        internal static List<CustomizationSuite> Choices(OverallScreen screen, bool upper)
        {
            var options = GetOptions(screen, out _);
            return upper ? options.Tops : options.Bottoms;
        }

        internal static string DisplayName(CustomizationSuite suite) => suite.NameLocalizationKey.Localized();

        internal static string WornSuite(OverallScreen screen, bool upper)
        {
            var options = GetOptions(screen, out var panel);
            var body = GetProfile(screen).Customization;
            return upper ? WornSuite(options.Tops, panel._upperButtonDropDown, body, EBodyModelPart.Body)
                : WornSuite(options.Bottoms, panel._lowerButtonDropDown, body, EBodyModelPart.Feet);
        }

        // Keep precisely the lists bound to the vanilla pickers, including modded options and order.
        [HarmonyPatch(typeof(InventoryClothingSelectionPanel), nameof(InventoryClothingSelectionPanel.Show))]
        private static class CaptureOptions
        {
            private static void Postfix(InventoryClothingSelectionPanel __instance,
                List<CustomizationSuite> __0, List<CustomizationSuite> __2)
            {
                Pickers.Remove(__instance);
                Pickers.Add(__instance, new Options { Tops = __0, Bottoms = __2 });
            }
        }

        private static Options GetOptions(OverallScreen screen, out InventoryClothingSelectionPanel panel)
        {
            panel = screen.PlayerModelWithStatsWindow._clothingPanel;
            if (!panel || !panel.isActiveAndEnabled || !Pickers.TryGetValue(panel, out var options))
                throw new InvalidOperationException(Strings.Get("The clothing picker is unavailable here."));
            return options;
        }

        internal static void Current(OverallScreen screen, out string top, out string bottom)
        {
            var body = GetProfile(screen).Customization;
            var options = GetOptions(screen, out var panel);
            top = WornSuite(options.Tops, panel._upperButtonDropDown, body, EBodyModelPart.Body);
            bottom = WornSuite(options.Bottoms, panel._lowerButtonDropDown, body, EBodyModelPart.Feet);
        }

        private static string WornSuite(List<CustomizationSuite> options, DropDownBox box,
            BodyCustomization body, EBodyModelPart part)
        {
            // The vanilla picker displays its first entry even if the current piece is unavailable.
            if (body.TryGetValue(part, out var id))
            {
                var index = box.CurrentIndex;
                var suite = index >= 0 && index < options.Count && options[index].MainBodyPartItem == id
                    ? options[index] : options.Find(candidate => candidate.MainBodyPartItem == id);
                if (suite != null)
                    return suite.Id.ToString();
            }
            throw new InvalidOperationException(Strings.Get("Choose an available top and bottom before saving."));
        }

        internal static void Equip(OverallScreen screen, string top, string bottom)
        {
            var body = GetProfile(screen).Customization;
            var options = GetOptions(screen, out var panel);
            var upper = panel._upperButtonDropDown;
            var lower = panel._lowerButtonDropDown;
            if (!upper.Interactable || !lower.Interactable)
                throw new InvalidOperationException(Strings.Get("The game has temporarily disabled clothing changes."));

            int upperIndex = options.Tops.FindIndex(suite => suite.Id.ToString() == top);
            int lowerIndex = options.Bottoms.FindIndex(suite => suite.Id.ToString() == bottom);
            if (upperIndex < 0 || lowerIndex < 0)
                throw new InvalidOperationException(Strings.Get("This outfit contains clothing no longer available to this PMC."));

            // UpdateValue(true) invokes the same callbacks as selecting rows in the native menus.
            Select(upper, upperIndex, options.Tops[upperIndex], body);
            Select(lower, lowerIndex, options.Bottoms[lowerIndex], body);
        }

        private static void Select(DropDownBox box, int index, CustomizationSuite suite, BodyCustomization body)
        {
            if (box.CurrentIndex != index || !body.TryGetValue(suite.MainBodyPart, out var worn) ||
                worn != suite.MainBodyPartItem)
                box.UpdateValue(index, true);
        }
    }
}
