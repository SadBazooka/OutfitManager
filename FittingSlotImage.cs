using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitManager
{
    [RequireComponent(typeof(Image))]
    internal sealed class FittingSlotImage : MonoBehaviour
    {
        Image image;
        ItemIcon icon;
        Item pending;

        internal void Show(Item item)
        {
            image = GetComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.useSpriteMesh = false;
            pending = item;
            icon = null;
            enabled = item != null;
            image.enabled = false;
        }

        void Update()
        {
            if (pending != null)
            {
                try { icon = ItemViewFactory.LoadItemIcon(pending, 1, false); }
                catch (System.Exception ex) { Plugin.Log.LogWarning("Equipment icon: "+ex.Message); }
                pending = null;
                if (icon == null) { enabled = false; return; }
            }
            if (icon == null || !icon.Sprite) return;
            image.sprite = icon.Sprite;
            image.enabled = true;
            enabled = false;
        }
    }
}
