using System;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed partial class OutfitPicker
    {
        void OpenEquipmentMenu(RectTransform button)
        {
            var panel = Array.Find(Resources.FindObjectsOfTypeAll<EquipmentBuildGear>(),p=>p._headwearSlot && p._headwearSlot._slotHeader);
            if (!panel) return;
            var menu = MenuAbove(button,"Try equipment",556,284);
            float cell=(menu.rect.width-8)/4;
            var closeTemplate = ItemUiContext.Instance._equipItemWindow.CloseButton;
            void AddSlot(EquipmentSlot slot,SlotView source,int column,int row)
            {
                var view = Instantiate(source,menu,false);
                // Retain the authored slot art and header, without subscribing to inventory drag/drop events.
                view.enabled = false;
                var tile = (RectTransform)view.transform;
                tile.name=slot.ToString();
                Place(tile,4+column*cell,4+row*140,cell-4,136);
                view.gameObject.SetActive(true);
                var selected=fittingGear.ItemAt(slot,fittingGear.Selected(slot));
                foreach (var prior in view.GetComponentsInChildren<ItemView>(true)) prior.gameObject.SetActive(false);
                view._slotHeader.Show(fittingProfile.Inventory.Equipment.GetSlot(slot),true);
                view._slotHeader.OnSelected += open=> { if (open) OpenAvailableGear(slot,tile); };
                view._slotHeader.gameObject.SetActive(true);
                var place=view._slotPlace;
                var face=Box(place,"Choose "+slot,0,0,0,0);
                Stretch(face);
                Paint(face,Color.clear);
                face.gameObject.AddComponent<Button>().onClick.AddListener(()=>OpenAvailableGear(slot,tile));
                if(view.FullBorder) view.FullBorder.gameObject.SetActive(selected!=null);
                if(view._emptyBorder) view._emptyBorder.gameObject.SetActive(selected==null);
                if(view._selectedBorder) view._selectedBorder.gameObject.SetActive(false);
                if(view.SlotBackImage) view.SlotBackImage.gameObject.SetActive(selected==null);
                if(selected==null) return;
                var icon=Box(face,"Item",0,0,0,0);
                icon.pivot=Vector2.one*.5f;
                Stretch(icon);
                icon.gameObject.AddComponent<FittingSlotImage>().Show(selected);
                var remove=Instantiate(closeTemplate,face,false);
                remove.name="Clear "+slot;
                remove.onClick=new Button.ButtonClickedEvent();
                remove.onClick.AddListener(()=>SelectGear(slot,0));
                var removeRect=(RectTransform)remove.transform;
                removeRect.anchorMin=removeRect.anchorMax=removeRect.pivot=Vector2.one;
                removeRect.anchoredPosition=Vector2.zero;
                removeRect.sizeDelta=new Vector2(25,20);
                remove.gameObject.SetActive(true);
            }
            AddSlot(EquipmentSlot.Earpiece,panel._earpieceSlot,0,0);
            AddSlot(EquipmentSlot.Headwear,panel._headwearSlot,1,0);
            AddSlot(EquipmentSlot.FaceCover,panel._faceCoverSlot,2,0);
            AddSlot(EquipmentSlot.Eyewear,panel._eyewearSlot,3,0);
            AddSlot(EquipmentSlot.TacticalVest,panel._tacticalVestSlot,0,1);
            AddSlot(EquipmentSlot.ArmorVest,panel._armorSlot,1,1);
            AddSlot(EquipmentSlot.Backpack,panel._backpackSlot,2,1);
            AddSlot(EquipmentSlot.ArmBand,panel._armbandSlot,3,1);
        }

        EquipItemWindow nativeGearWindow;

        void OpenAvailableGear(EquipmentSlot slot,RectTransform tileAnchor)
        {
            var corner = tileAnchor.TransformPoint(new Vector3(tileAnchor.rect.xMax,tileAnchor.rect.yMax));
            CloseFittingChoices();
            choiceLayer = Box(fittingRoom,"Choose "+slot,0,0,0,0);
            Stretch(choiceLayer);
            Paint(choiceLayer,Color.clear);
            choiceLayer.gameObject.AddComponent<Button>().onClick.AddListener(CloseFittingChoices);

            var context = ItemUiContext.Instance;
            nativeGearWindow = Instantiate(context._equipItemWindow,choiceLayer,false);
            var source = nativeGearWindow.gameObject.AddComponent<FittingGearSelection>();
            source.IncludeAvailable = items => fittingGear.IncludeAvailable(slot,items);
            source.Selected = fittingGear.ItemAt(slot,fittingGear.Selected(slot));
            source.Choose = item => SelectGear(slot,fittingGear.IndexOf(slot,item));
            try
            {
                var inventory = NativeInventory(context);
                var handle = nativeGearWindow.Show(fittingProfile.Inventory.Equipment.GetSlot(slot),
                    inventory,context.Session,fittingProfile.Skills,corner);
                handle.OnClose += CloseFittingChoices;
            }
            catch
            {
                CloseFittingChoices();
                throw;
            }
        }

        static readonly AccessTools.FieldRef<ItemUiContext,InventoryController> NativeInventory =
            AccessTools.FieldRefAccess<ItemUiContext,InventoryController>("_inventoryController");

        void SelectGear(EquipmentSlot slot,int index)
        {
            fittingGear.Select(slot,index);
            showFittingGear=true;
            fittingGearToggle.SetIsOnWithoutNotify(true);
            CloseFittingChoices();
            RenderFitting();
        }

        void CloseNativeGearWindow()
        {
            if (!nativeGearWindow) return;
            var window = nativeGearWindow;
            nativeGearWindow = null;
            if (window.WindowContext != null)
            {
                window.WindowContext.OnClose -= CloseFittingChoices;
                window.Close();
            }
        }
    }
}
