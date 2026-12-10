using System;
using System.Collections.Generic;
using EFT.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OutfitPresets
{
    internal sealed partial class OutfitPicker
    {
        readonly List<RaycastResult> clothingHits = new List<RaycastResult>();
        PointerEventData clothingPointer;
        RectTransform hoveredClothingRow, clothingTip;

        void UpdateClothingHover()
        {
            var box = root && !blocker && !menuLayer
                ? OpenClothingBox() : null;
            var events = EventSystem.current;
            RectTransform row = null;
            if (box && events)
            {
                if (clothingPointer == null || clothingPointer.currentInputModule != events.currentInputModule)
                    clothingPointer = new PointerEventData(events);
                clothingPointer.position = Input.mousePosition;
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
            bool upper = box == nativePicker;
            try
            {
                var suites = Clothing.Choices(overall, upper);
                // ToggleMenu appends one button per suite. Previous buttons can await end-of-frame destruction.
                int firstButton = box._elementsContainer.childCount - suites.Count;
                int index = row.GetSiblingIndex() - firstButton;
                if (firstButton < 0 || index < 0 || index >= suites.Count) return;
                var suite = suites[index];
                var selected = suite.Id.ToString();
                var worn = Clothing.WornSuite(overall, !upper);
                ShowTip(new Outfit { Name = Clothing.DisplayName(suite),
                    Top = upper ? selected : worn, Bottom = upper ? worn : selected }, row);
                clothingTip = tip;
                // EFT moves its open dropdown into a separate overlay canvas.
                clothingTip.SetParent(box._openPanel.parent, true);
            }
            catch (InvalidOperationException) { } // No available counterpart to render on this PMC.
        }

        DropDownBox OpenClothingBox()
        {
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
