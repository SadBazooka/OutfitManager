using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EFT;
using EFT.Customization;
using EFT.Hideout;
using EFT.InputSystem;
using EFT.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using static OutfitManager.MannequinClothes;

namespace OutfitManager
{
    // The rack dropdowns both include a mannequin-only model at index zero.
    // Keep it out of the PMC catalog and out of saved outfits.
    internal sealed class RackTarget
    {
        internal readonly DropDownBox Upper, Lower;
        internal readonly List<CustomizationSuite> Tops, Bottoms;
        internal Profile Profile;

        internal RackTarget(DropDownBox upper, DropDownBox lower, IEnumerable<CustomizationSuite> tops,
            IEnumerable<CustomizationSuite> bottoms)
        {
            Upper = upper;
            Lower = lower;
            Tops = tops.Skip(1).ToList();
            Bottoms = bottoms.Skip(1).ToList();
        }

        internal bool TryCurrent(out string top, out string bottom)
        {
            int i = Upper.CurrentIndex - 1, j = Lower.CurrentIndex - 1;
            if (i < 0 || j < 0 || i >= Tops.Count || j >= Bottoms.Count)
            {
                top = bottom = null;
                return false;
            }
            top = Tops[i].Id.ToString();
            bottom = Bottoms[j].Id.ToString();
            return true;
        }

        internal bool TryHover(bool upper, int fromEnd, out string top, out string bottom)
        {
            // The open list includes the mannequin default before the wearable suites.
            int i = upper ? Tops.Count + 1 - fromEnd : Upper.CurrentIndex;
            int j = upper ? Lower.CurrentIndex : Bottoms.Count + 1 - fromEnd;
            if (i < 0 || j < 0 || i > Tops.Count || j > Bottoms.Count)
            {
                top = bottom = null;
                return false;
            }
            top = i == 0 ? InventoryEquipmentStashLoader.MANNEQUIN_BODY_SUIT_ID : Tops[i - 1].Id.ToString();
            bottom = j == 0 ? InventoryEquipmentStashLoader.MANNEQUIN_LOWER_SUIT_ID : Bottoms[j - 1].Id.ToString();
            return true;
        }

        internal void Equip(Outfit outfit)
        {
            int i = Tops.FindIndex(s => s.Id.ToString() == outfit.Top);
            int j = Bottoms.FindIndex(s => s.Id.ToString() == outfit.Bottom);
            if (i < 0 || j < 0)
                throw new InvalidOperationException(Strings.Get("This outfit contains clothing no longer available to this PMC."));
            if (Upper.CurrentIndex != i + 1) Upper.UpdateValue(i + 1, true);
            if (Lower.CurrentIndex != j + 1) Lower.UpdateValue(j + 1, true);
        }
    }

    internal sealed partial class OutfitPicker
    {
        internal RackTarget rack;
        IReadOnlyList<Outfit> displayedOutfits;
        static OutfitPicker activeRack;

        [HarmonyPatch(typeof(EquipmentPresetsPanel), nameof(EquipmentPresetsPanel.Show))]
        static class RackPanel
        {
            static void Postfix(EquipmentPresetsPanel __instance, IEftSession session)
            {
                try
                {
                    var profile = session.Profile;
                    var store = new OutfitStore(Path.Combine(BepInEx.Paths.ConfigPath, "OutfitManager"), profile.Id);
                    var preview = __instance.GetComponent<OutfitPreview>() ?? __instance.gameObject.AddComponent<OutfitPreview>();
                    preview.Bind(profile);
                    __instance.AddDisposable(preview.Clear);
                    foreach (var picker in __instance._root.GetComponentsInChildren<OutfitPicker>(true))
                    {
                        if (picker.rack == null || picker.rack.Profile != null) continue;
                        picker.BindRack(profile, store, preview);
                    }
                }
                catch (Exception ex) { Plugin.Log.LogError(ex); }
            }
        }

        void BindRack(Profile profile, OutfitStore store, OutfitPreview sharedPreview)
        {
            rack.Profile = profile;
            controller = new OutfitController(rack, store);
            preview = sharedPreview;
            nativePicker = rack.Upper;
            lowerPicker = rack.Lower;
            var canvas = GetComponentInParent<Canvas>(true).rootCanvas;
            root = Box(canvas.transform, "Gear Rack outfits", 0, 0, 0, 0);
            Stretch(root);
            var overlay = root.gameObject.AddComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingLayerID = canvas.sortingLayerID;
            overlay.sortingOrder = canvas.sortingOrder + 1;
            root.gameObject.AddComponent<GraphicRaycaster>();

            // Mirror the pose, top and pants columns in the same switcher.
            var view = GetComponent<MannequinVisualSwitcher>();
            const float topX = PoseWidth + ColumnGap;
            const float pantsX = topX + ClothingWidth + ColumnGap;
            trigger = Box(transform, "Mannequin presets", 0, 0, 0, 0);
            var layout = trigger.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = pantsX + ClothingWidth;
            layout.preferredHeight = ControlHeight;
            view.AddDisposable(Close);
            fittingShortcut = SelectorButton(trigger, view._poseDropdown, "Fitting room", OpenFittingShortcut);
            BuildPresetControls();
            Place(fittingShortcut, 0, 0, PoseWidth, ControlHeight);
            Place(outfitButton, topX, 0, ClothingWidth, ControlHeight);
            Place(managerButton, pantsX, 0, ClothingWidth, ControlHeight);
        }

        void UpdateRack()
        {
            if (!root || !outfitDropdown) return;
            if (displayedOutfits != controller.Outfits) RefreshChoices();
            if (nativePicker.CurrentIndex != lastTop || lowerPicker.CurrentIndex != lastBottom) SyncLabel();
            if (outfitDropdown.CurrentState || blocker)
            {
                activeRack = this;
                return;
            }
            var bounds = InRoot(outfitButton);
            bool above = bounds.y > root.rect.height - bounds.yMax;
            if (outfitDropdown._maxVisibleHeight != outfitListHeight || outfitDropdown.OpenPanel.pivot.y != (above ? 0 : 1))
                PositionDropdown(outfitDropdown, above, outfitListHeight);
        }

        [HarmonyPatch(typeof(HideoutScreenOverlay), "TranslateCommand")]
        static class RackInput
        {
            static bool Prefix(ECommand __0, ref InputNode.ETranslateResult __result)
            {
                var picker = activeRack;
                if (!picker || !picker.isActiveAndEnabled || !picker.root) return true;
                if (!picker.fittingRoom && !picker.blocker && !picker.outfitDropdown.CurrentState) return true;
                if (__0 == ECommand.Escape)
                {
                    if (picker.presetPrompt != null) picker.CancelPrompt();
                    else if (picker.cardMenu) picker.CloseCardMenu();
                    else if (picker.fittingRoom)
                    {
                        if (!picker.DismissFittingDropdown())
                        {
                            if (picker.choiceLayer) picker.CloseFittingChoices();
                            else picker.ReturnToManager();
                        }
                    }
                    else if (picker.blocker) picker.ClosePopup();
                    else picker.ClearChoices();
                }
                else if (__0 != ECommand.ToggleInventory && __0 != ECommand.Enter) return true;
                __result = InputNode.ETranslateResult.BlockAll;
                return false;
            }
        }
    }
}
