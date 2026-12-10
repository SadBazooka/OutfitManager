using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OutfitPresets
{
    internal sealed class FittingGearSelection : MonoBehaviour, SelectableItemContext.ISelectionContext
    {
        internal Func<IEnumerable<Item>,IEnumerable<Item>> IncludeAvailable;
        internal Item Selected;
        internal Action<Item> Choose;
        FirstLevelSelectableItemContext rootContext;
        public event Action<Item,bool> OnItemSelected;

        static bool checkedRackTags;
        void Awake()
        {
            if (checkedRackTags) return;
            checkedRackTags = true;
            // By the time a preview opens, optional plugins have registered their patches.
            var rackTags = Type.GetType("DrakiaXYZ.EquipFromWeaponRack.Patches.TagWeaponRackPatch, DrakiaXYZ-EquipFromWeaponRack");
            var writer = rackTags == null ? null : AccessTools.DeclaredMethod(rackTags,"PatchPostfix",new[] {typeof(object)});
            if (writer != null)
                new Harmony("local.spt.outfitpresets").Patch(writer,
                    prefix:new HarmonyMethod(typeof(FittingGearSelection),nameof(ShowRackTags)));
        }

        static bool ShowRackTags(object __0) =>
            !(__0 is EquipItemWindow window && window.TryGetComponent<FittingGearSelection>(out _));

        void OnDestroy() => rootContext?.Dispose();

        public bool IsActive(ItemContext context,out string reason) { reason=null; return true; }
        public bool IsSelected(Item item) => item == Selected;
        public void ToggleSelection(SelectableItemContext context)
        {
            OnItemSelected?.Invoke(context.Item,true);
            Choose(context.Item);
        }

        [HarmonyPatch(typeof(EquipItemWindow),"GetAvailableItems")]
        static class AvailableItems
        {
            // A sequence-returning postfix sees the native candidates plus items appended by rack mods.
            [HarmonyPriority(Priority.Last)]
            static IEnumerable<Item> Postfix(IEnumerable<Item> __result,EquipItemWindow __instance) =>
                __instance.TryGetComponent<FittingGearSelection>(out var preview)
                    ? preview.IncludeAvailable(__result) : __result;
        }

        // Stock selection runs EquipItemInSlot and a network transaction. Give only our copied window
        // its own selection context before native slot item views subscribe to it.
        [HarmonyPatch(typeof(EquipItemWindow),"CreateItemViews")]
        static class SelectionContext
        {
            static void Prefix(EquipItemWindow __instance,ref FirstLevelSelectableItemContext ____itemContext)
            {
                if (__instance.TryGetComponent<FittingGearSelection>(out var preview))
                {
                    var type = ____itemContext.ViewType;
                    ____itemContext.Dispose();
                    preview.rootContext?.Dispose();
                    preview.rootContext = new FirstLevelSelectableItemContext(type,preview);
                    ____itemContext = preview.rootContext;
                }
            }
        }

        [HarmonyPatch(typeof(SelectableSlotItemView),"OnClick")]
        static class PreviewClick
        {
            static bool Prefix(SelectableSlotItemView __instance,PointerEventData.InputButton __0) =>
                __0 == PointerEventData.InputButton.Left || !__instance.GetComponentInParent<FittingGearSelection>();
        }
    }
}
