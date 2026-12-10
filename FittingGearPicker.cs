using System;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OutfitPresets
{
    internal sealed partial class OutfitPicker
    {
        static readonly (EquipmentSlot slot, string title)[] GearCategories = {
            (EquipmentSlot.Earpiece,"Earpiece"), (EquipmentSlot.Headwear,"Headwear"),
            (EquipmentSlot.FaceCover,"Face cover"), (EquipmentSlot.Eyewear,"Eyewear"),
            (EquipmentSlot.TacticalVest,"Chest rig"), (EquipmentSlot.ArmorVest,"Body armor"),
            (EquipmentSlot.Backpack,"Backpack"), (EquipmentSlot.ArmBand,"Armband")
        };

        void OpenEquipmentMenu(RectTransform button)
        {
            var menu = MenuAbove(button,"Try equipment",452,232);
            var sources = Resources.FindObjectsOfTypeAll<SlotView>();
            float width = (menu.rect.width - 10) / 4;
            for (int i=0; i<GearCategories.Length; i++)
            {
                var (slot,title) = GearCategories[i];
                var native = Array.Find(sources,s => s.name.IndexOf(slot.ToString(),StringComparison.OrdinalIgnoreCase)>=0 && s._slotBackground);
                var tile = MakeButton(menu,"",5+i%4*width,5+i/4*112,width-3,109,
                    () => OpenAvailableGear(slot,title,native));
                tile.name = title;
                var item = fittingGear.ItemAt(slot,fittingGear.Selected(slot));
                GearSquare(tile,native,item,0,20,width-3,89);
                Label(tile,title,5,0,width-12,20,14,Ink);
            }
        }

        void GearSquare(RectTransform tile,SlotView native,Item item,float x,float y,float w,float h)
        {
            var square = Box(tile,"Slot background",x,y,w,h);
            if(item == null)
                Skin(square,native ? native._slotBackground : null,new Color32(57,60,58,255));
            else
            {
                var tint = JsonType.TaxonomyColorExtension.ToColor(item.Template.BackgroundColor);
                Paint(square,Color.Lerp(new Color32(52,54,53,255),new Color(tint.r,tint.g,tint.b,1),.35f));
            }
            square.GetComponent<Image>().raycastTarget = false;
            var icon = Box(square,"Item",0,0,0,0);
            icon.pivot = Vector2.one*.5f;
            Stretch(icon);
            icon.offsetMin = new Vector2(5,5);
            icon.offsetMax = new Vector2(-5,-5);
            if (item != null)
                icon.gameObject.AddComponent<FittingSlotImage>().Show(item);
            else if (native && native.SlotBackImage && native.SlotBackImage.sprite)
            {
                Skin(icon,native.SlotBackImage,Color.white);
                var silhouette = icon.GetComponent<Image>();
                silhouette.preserveAspect = true;
                silhouette.raycastTarget = false;
            }
            if (native && native._emptyBorder)
            {
                var border = Box(square,"Slot border",0,0,0,0);
                Stretch(border);
                Skin(border,native._emptyBorder,Accent);
                border.GetComponent<Image>().raycastTarget = false;
            }
        }

        void OpenAvailableGear(EquipmentSlot slot,string title,SlotView native)
        {
            CloseFittingChoices();
            choiceLayer = Box(fittingRoom,"Choose "+title,0,0,0,0);
            Stretch(choiceLayer);
            Paint(choiceLayer,Color.clear);
            choiceLayer.gameObject.AddComponent<Button>().onClick.AddListener(CloseFittingChoices);
            float w = Mathf.Min(680,choiceLayer.rect.width-16);
            var values = fittingGear.Labels(slot);
            int columns = Mathf.Max(1,Mathf.FloorToInt((w-12)/102));
            float cell = (w-12)/columns;
            int rows = Mathf.Clamp(Mathf.CeilToInt((float)values.Count/columns),1,3);
            float h = Mathf.Min(45+cell*rows,choiceLayer.rect.height-16);
            var window = Box(choiceLayer,"Available",Mathf.Max(8,(choiceLayer.rect.width-w)*.65f),
                Mathf.Max(8,(choiceLayer.rect.height-h)*.45f),w,h);
            Paint(window,new Color32(19,21,20,250));
            window.gameObject.AddComponent<EventTrigger>();
            var header = Box(window,"Drag window",0,0,w,34);
            Skin(header,nativePicker._background,new Color32(42,44,41,255));
            header.gameObject.AddComponent<FittingGearDrag>();
            Label(header,"Available  /  "+title,8,0,w*.48f,34,18,Ink);
            float searchWidth = Mathf.Min(190,w*.4f);
            var search = MakeInput(header,w-searchWidth-37,3,searchWidth,28,"Enter name");
            search.name = "Search gear";
            ActionButton(header,"×",w-33,2,31,30,CloseFittingChoices);
            var clip = Box(window,"Gear grid",6,39,w-12,h-45);
            Paint(clip,new Color32(12,13,12,240));
            clip.gameObject.AddComponent<RectMask2D>();
            var scroll = clip.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.viewport = clip;
            var content = Box(clip,"Available items",0,0,clip.rect.width,0);
            scroll.content = content;
            void Filter(string query)
            {
                for(int c=content.childCount-1;c>=0;c--) Discard((RectTransform)content.GetChild(c));
                int count=0;
                for (int i=0;i<values.Count;i++)
                {
                    var item = fittingGear.ItemAt(slot,i);
                    string label = values[i];
                    if (label.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)<0 &&
                        (item==null || item.Name.Localized().IndexOf(query,StringComparison.CurrentCultureIgnoreCase)<0)) continue;
                    int index=i;
                    var tile = MakeButton(content,"",count%columns*cell+1,count/columns*cell+1,cell-2,cell-2,() => {
                        fittingGear.Select(slot,index);
                        showFittingGear=true;
                        gearIndicator.SetActive(true);
                        CloseFittingChoices();
                        RenderFitting();
                    });
                    tile.name = label;
                    GearSquare(tile,native,item,0,0,cell-2,cell-2);
                    if (item!=null)
                        Label(tile,label,4,2,cell-10,20,14,Ink).alignment=TMPro.TextAlignmentOptions.TopRight;
                    else
                        Label(tile,label,2,0,cell-6,cell-2,16,Ink,TextAnchor.MiddleCenter);
                    if (i==fittingGear.Selected(slot))
                        Paint(Box(tile,"Selected",0,cell-5,cell-2,3),Accent).raycastTarget=false;
                    count++;
                }
                if(count==0) Label(content,"No matching gear",8,4,clip.rect.width-16,30,16,Ink);
                content.sizeDelta = new Vector2(clip.rect.width,Mathf.Max(32,Mathf.CeilToInt((float)count/columns)*cell));
                content.anchoredPosition=Vector2.zero;
                scroll.StopMovement();
            }
            Filter("");
            search.onValueChanged.AddListener(Filter);
        }
    }

    internal sealed class FittingGearDrag : MonoBehaviour, IDragHandler
    {
        public void OnDrag(PointerEventData data)
        {
            var window=(RectTransform)transform.parent;
            var parent=(RectTransform)window.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,data.position,data.pressEventCamera,out var current)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,data.position-data.delta,data.pressEventCamera,out var previous)) return;
            var p=window.anchoredPosition+current-previous;
            window.anchoredPosition=new Vector2(Mathf.Clamp(p.x,0,parent.rect.width-window.rect.width),
                Mathf.Clamp(p.y,window.rect.height-parent.rect.height,0));
        }
    }
}
