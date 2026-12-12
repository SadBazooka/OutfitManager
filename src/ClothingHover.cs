using System;
using System.Collections.Generic;
using EFT.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OutfitManager
{
    internal sealed partial class OutfitPicker
    {
        readonly List<RaycastResult> clothingHits = new List<RaycastResult>();
        PointerEventData clothingPointer;
        RectTransform hoveredClothingRow, clothingTip;

        void UpdateClothingHover(Vector2 pointerPosition)
        {
            var box = root && !blocker
                ? OpenClothingBox() : null;
            var events = EventSystem.current;
            RectTransform row = null;
            if (box && events)
            {
                if (clothingPointer == null || clothingPointer.currentInputModule != events.currentInputModule)
                    clothingPointer = new PointerEventData(events);
                clothingPointer.position = pointerPosition;
                events.RaycastAll(clothingPointer, clothingHits);
                if (clothingHits.Count > 0)
                {
                    var hit = clothingHits[0].gameObject.transform;
                    while (hit && hit.parent != box._elementsContainer) hit = hit.parent;
                    row = hit as RectTransform;
                }
                clothingHits.Clear();
            }
            if (!row)
            {
                ClearClothingHover();
                return;
            }
            if (row == hoveredClothingRow) return;
            ClearClothingHover();
            hoveredClothingRow = row;
            try
            {
                // EFT appends the current rows while old rows can await end-of-frame destruction.
                int fromEnd = box.ElementsContainer.childCount - row.GetSiblingIndex();
                Outfit outfit;
                if (box == outfitDropdown)
                {
                    var presets = controller.Outfits;
                    if (fromEnd > presets.Count) return;
                    outfit = presets[presets.Count-fromEnd];
                }
                else if (rack != null)
                {
                    if (!rack.TryHover(box == nativePicker, fromEnd, out var top, out var bottom)) return;
                    var label = row.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                    outfit = new Outfit { Name = label ? label.text : "", Top = top, Bottom = bottom };
                }
                else
                {
                    bool upper = box == nativePicker;
                    var suites = Clothing.Choices(overall, upper);
                    if (fromEnd > suites.Count) return;
                    var suite = suites[suites.Count-fromEnd];
                    var selected = suite.Id.ToString();
                    var worn = Clothing.WornSuite(overall, !upper);
                    outfit = new Outfit { Name = Clothing.DisplayName(suite),
                        Top = upper ? selected : worn, Bottom = upper ? worn : selected };
                }
                ShowTip(outfit,row);
                clothingTip = tip;
                // EFT moves its open dropdown into a separate overlay canvas.
                clothingTip.SetParent(box._openPanel.parent, true);
            }
            catch (InvalidOperationException) { } // No available counterpart to render on this PMC.
        }

        DropDownBox OpenClothingBox()
        {
            if (outfitDropdown && outfitDropdown.isActiveAndEnabled && outfitDropdown.CurrentState) return outfitDropdown;
            if (nativePicker && nativePicker.isActiveAndEnabled && nativePicker.CurrentState) return nativePicker;
            if (lowerPicker && lowerPicker.isActiveAndEnabled && lowerPicker.CurrentState) return lowerPicker;
            return null;
        }

        void ClearClothingHover()
        {
            if (clothingTip && tip == clothingTip) HideTip();
            hoveredClothingRow = clothingTip = null;
        }
    }
}
