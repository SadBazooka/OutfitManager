using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OutfitPresets
{
    internal sealed partial class OutfitPicker
    {
        void MountFittingRoom()
        {
            // EFT's InventoryScreen owns a raycaster. Its outer Common UI canvas only draws.
            var screenCanvas = root.GetComponentInParent<Canvas>();
            fittingRoom = Box(screenCanvas.transform, "Outfit fitting room", 0, 0, 0, 0);
            Stretch(fittingRoom);
            var overlay = fittingRoom.gameObject.AddComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingLayerID = screenCanvas.sortingLayerID;
            overlay.sortingOrder = screenCanvas.sortingOrder + 1;
            fittingRoom.gameObject.AddComponent<GraphicRaycaster>();
            // Catch unhandled pointer events at the modal boundary before they reach InventoryScreen.
            fittingRoom.gameObject.AddComponent<EventTrigger>();
            Paint(fittingRoom, new Color32(22, 24, 23, 255)).raycastTarget = true;
            Canvas.ForceUpdateCanvases();
        }
    }
}
