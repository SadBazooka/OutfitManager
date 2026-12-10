using System;
using System.Collections.Generic;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitPresets
{
    internal sealed partial class OutfitPicker
    {
        RectTransform fittingRoom, choiceLayer;
        StudioView studio;
        FittingGear fittingGear;
        Profile fittingProfile;
        InputField outfitName;
        TextMeshProUGUI fittingStatus, poseText, loadingPreview;
        string fittingTop, fittingBottom;
        bool showFittingGear;

        void OpenFittingRoom()
        {
            if (fittingRoom) return;
            try
            {
                fittingProfile = Clothing.GetProfile(overall);
                var tops = Clothing.Choices(overall, true);
                var bottoms = Clothing.Choices(overall, false);
                if (tops.Count == 0 || bottoms.Count == 0)
                    throw new InvalidOperationException("No clothing is available for this PMC.");
                // A removed mod can leave a profile wearing a suite absent from its picker.
                int top = Mathf.Clamp(nativePicker.CurrentIndex, 0, tops.Count - 1);
                int bottom = Mathf.Clamp(lowerPicker.CurrentIndex, 0, bottoms.Count - 1);
                try
                {
                    Clothing.Current(overall, out var wornTop, out var wornBottom);
                    top = tops.FindIndex(s => s.Id.ToString() == wornTop);
                    bottom = bottoms.FindIndex(s => s.Id.ToString() == wornBottom);
                }
                catch (InvalidOperationException) { }
                fittingTop = tops[top].Id.ToString();
                fittingBottom = bottoms[bottom].Id.ToString();
                fittingGear = new FittingGear(fittingProfile);
                showFittingGear = controller.ShowGear;
                blocker.gameObject.SetActive(false);
                MountFittingRoom();
                StudioView.AddBackdrop(fittingRoom);
                Canvas.ForceUpdateCanvases();
                float w = fittingRoom.rect.width, h = fittingRoom.rect.height;
                float split = Mathf.Round(w * .40f);
                var ctx = ItemUiContext.Instance;
                var holder = ctx ? ctx._magPresetWindow : null;
                var presetList = holder ? holder.transform.Find("Content/PresetListContainer/PresetList") : null;

                var header = NativeHeading(fittingRoom,"Fitting room",12,8,w-24,46);
                Flexible(header,w,h,wide:true);
                var side = Label(header,fittingProfile.Info.Side.ToString().ToUpperInvariant(),
                    w-224,0,74,46,18,Ink,TextAnchor.MiddleCenter);
                Flexible(side.rectTransform,w-24,46,right:true);
                var back = ActionButton(header,"Back",w-132,6,96,34,ReturnToManager,true);
                Flexible(back,w-24,46,right:true);

                var view = Box(fittingRoom,"Character preview",4,58,split-8,h-158);
                Flexible(view,w,h,tall:true);
                studio = view.gameObject.AddComponent<StudioView>();
                loadingPreview = Label(view,"Loading preview…",0,0,0,0,18,Ink,TextAnchor.MiddleCenter);
                Stretch(loadingPreview.rectTransform);
                var hints = Label(fittingRoom,"Drag to rotate   •   Right-drag to pan   •   Scroll to zoom",
                    8,h-104,split-16,28,13,Ink,TextAnchor.MiddleCenter);
                Flexible(hints.rectTransform,w,h,bottom:true);

                float catalogWidth = w-split-18, catalogHeight = h-153;
                var catalogPage = Box(fittingRoom,"Clothing catalog",split,64,catalogWidth,catalogHeight);
                Flexible(catalogPage,w,h,wide:true,tall:true);
                var equipmentPage = Box(fittingRoom,"Equipment fitting",split,64,catalogWidth,catalogHeight);
                Flexible(equipmentPage,w,h,wide:true,tall:true);
                var tabs = Box(header,"Fitting tabs",split-12,3,292,40);
                Action<bool> setClothing=null, setEquipment=null;
                void SelectPage(bool equipment)
                {
                    catalogPage.gameObject.SetActive(!equipment);
                    equipmentPage.gameObject.SetActive(equipment);
                    setClothing(!equipment);
                    setEquipment(equipment);
                }
                NativeFittingTab(tabs,"Clothing",0,0,140,40,()=>SelectPage(false),out setClothing);
                NativeFittingTab(tabs,"Equipment",144,0,140,40,()=>SelectPage(true),out setEquipment);
                DrawClothingCatalog(catalogPage,catalogWidth,catalogHeight,tops,bottoms,(upper,i)=>{
                    if (upper) fittingTop=tops[i].Id.ToString();
                    else fittingBottom=bottoms[i].Id.ToString();
                    RenderFitting();
                });

                var footer = Box(fittingRoom,"Fitting actions",12,h-70,w-24,60);
                Flexible(footer,w,h,wide:true,bottom:true);
                Skin(footer,ImageAt(presetList,"Caption Panel"), new Color32(26,28,27,245));
                float gearWidth = Mathf.Min(147,(split-34)*.46f);
                var gearButton = MakeButton(footer,"",8,12,gearWidth,34,()=>{
                    showFittingGear=!showFittingGear; gearIndicator.SetActive(showFittingGear); RenderFitting();
                });
                var modding = Array.Find(Resources.FindObjectsOfTypeAll<EFT.UI.WeaponModding.WeaponModdingScreen>(),
                    screen => screen._allClassesToggle && screen._allClassesToggle.targetGraphic is Image);
                var nativeCheck = modding ? modding._allClassesToggle : null;
                var checkbox=Box(gearButton,"Checkbox",7,7,20,20);
                Skin(checkbox,nativeCheck ? nativeCheck.targetGraphic as Image : nativePicker._background,Panel);
                checkbox.GetComponent<Image>().raycastTarget=false;
                var mark=Box(checkbox,"Check",1,1,18,18);
                if (nativeCheck && nativeCheck.graphic is Image tick)
                {
                    Skin(mark,tick,Ink);
                    mark.GetComponent<Image>().raycastTarget=false;
                }
                else
                {
                    CheckStroke(mark,1,7,6,-40);
                    CheckStroke(mark,5,10,12,48);
                }
                gearIndicator=mark.gameObject;
                gearIndicator.SetActive(showFittingGear);
                Label(gearButton,"Show gear",31,0,gearWidth-35,34,15,Ink);
                float poseWidth = Mathf.Min(196,split-gearWidth-34);
                var poseButton=MakeButton(footer,"",gearWidth+14,12,poseWidth,34,()=>{
                    studio.NextPose(); poseText.text="Pose   /   "+studio.PoseName+"   ›";
                });
                poseText=Label(poseButton,"Pose   /   "+studio.PoseName+"   ›",7,0,poseWidth-10,34,15,Ink);
                float nameWidth = Mathf.Min(310,(w-split)*.55f);
                outfitName=MakeInput(footer,w-180-nameWidth,12,nameWidth,35);
                Flexible((RectTransform)outfitName.transform,w-24,60,right:true);
                var saveButton=ActionButton(footer,"Save outfit",w-170,12,135,35,SaveFitting,true);
                Flexible(saveButton,w-24,60,right:true);
                fittingStatus=Label(fittingRoom,"",split,h-91,catalogWidth,20,13,Accent);
                Flexible(fittingStatus.rectTransform,w,h,bottom:true,wide:true);

                SelectPage(false);
                DrawEquipmentPage(equipmentPage,catalogWidth);
                studio.Status = s => {
                    if (fittingStatus) fittingStatus.text = s;
                    if (loadingPreview) loadingPreview.enabled = false;
                };
                RenderFitting();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError(ex);
                CloseFittingRoom();
                message = ex.Message;
                DrawPopup();
            }
        }

        GameObject gearIndicator;

        void DrawEquipmentPage(RectTransform parent,float width)
        {
            var slots = Resources.FindObjectsOfTypeAll<SlotView>();
            float rowWidth=Mathf.Min(width,680);
            void SlotRow(string title,EquipmentSlot slot,int rowIndex)
            {
                TextMeshProUGUI caption=null;
                FittingSlotImage icon=null;
                var values=fittingGear.Labels(slot);
                var row=MakeButton(parent,"",0,12+rowIndex*90,rowWidth,80,()=>{
                    PickFittingValue(title,values,fittingGear.Selected(slot),next=>{
                        fittingGear.Select(slot,next);
                        caption.text=values[next];
                        icon.Show(fittingGear.ItemAt(slot,next));
                        showFittingGear=true;
                        gearIndicator.SetActive(true);
                        RenderFitting();
                    });
                });
                var native = Array.Find(slots,s=>s.name.IndexOf(slot.ToString(),StringComparison.OrdinalIgnoreCase)>=0
                    && s._slotBackground && s._emptyBorder);
                if (!native) native=Array.Find(slots,s=>s._slotBackground && s._emptyBorder);
                var tile=Box(row,title+" icon",5,5,72,70);
                Skin(tile,native ? native._slotBackground : null,new Color32(90,94,91,120));
                tile.GetComponent<Image>().raycastTarget=false;
                var graphic=Box(tile,"Item",2,2,68,66);
                icon=graphic.gameObject.AddComponent<FittingSlotImage>();
                icon.Show(fittingGear.ItemAt(slot,fittingGear.Selected(slot)));
                if (native)
                {
                    var frame=Box(tile,"Slot border",0,0,0,0);
                    Stretch(frame);
                    Skin(frame,native._emptyBorder,Accent);
                    frame.GetComponent<Image>().raycastTarget=false;
                }
                Label(row,title.ToUpperInvariant(),89,7,rowWidth-110,22,13,Accent);
                caption=Label(row,values[fittingGear.Selected(slot)],89,31,rowWidth-130,34,20,Ink);
                Label(row,"›",rowWidth-36,12,28,56,20,Ink,TextAnchor.MiddleCenter);
            }
            SlotRow("Body armor",EquipmentSlot.ArmorVest,0);
            SlotRow("Chest rig",EquipmentSlot.TacticalVest,1);
            SlotRow("Headwear",EquipmentSlot.Headwear,2);
        }
        void PickFittingValue(string title,IReadOnlyList<string> values,int selected,Action<int> choose)
        {
            CloseFittingChoices();
            choiceLayer=Box(fittingRoom,"Choose "+title,0,0,0,0);
            Stretch(choiceLayer);
            Paint(choiceLayer,new Color32(0,0,0,100));
            choiceLayer.gameObject.AddComponent<Button>().onClick.AddListener(CloseFittingChoices);
            float w=choiceLayer.rect.width,h=choiceLayer.rect.height;
            float width=Mathf.Min(420,w-32),height=Mathf.Min(h-48, Mathf.Min(540,values.Count*32+52));
            var panel=Box(choiceLayer,title,w-width-16,Mathf.Max(16,(h-height)*.5f),width,height);
            Paint(panel,new Color32(30,32,29,255));
            NativeHeading(panel,title,0,0,width,36);
            ActionButton(panel,"×",width-43,5,35,27,CloseFittingChoices);
            var clip=Box(panel,"Choices",6,42,width-12,height-48);
            Paint(clip,new Color32(19,21,20,255));
            clip.gameObject.AddComponent<RectMask2D>();
            var scroll=clip.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal=false;
            scroll.scrollSensitivity=32;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.viewport=clip;
            var content=Box(clip,"Available items",0,0,width-12,values.Count*32);
            scroll.content=content;
            for(int i=0;i<values.Count;i++)
            {
                int index=i;
                var row=ActionButton(content,values[i],0,i*32,width-12,31,() => {
                    CloseFittingChoices();
                    choose(index);
                });
                if(i==selected) Paint(Box(row,"Selected",0,0,3,31),Accent).raycastTarget=false;
            }
            float travel=Mathf.Max(0,values.Count*32-clip.rect.height);
            content.anchoredPosition=new Vector2(0,Mathf.Clamp(selected*32-clip.rect.height*.5f,0,travel));
        }

        void RenderFitting()
        {
            fittingStatus.text = "";
            loadingPreview.enabled = true;
            try { studio.Show(fittingProfile,fittingTop,fittingBottom,fittingGear.Build(showFittingGear)); }
            catch (Exception ex) { loadingPreview.enabled=false; fittingStatus.text=ex.Message; Plugin.Log.LogError(ex); }
        }

        void SaveFitting()
        {
            string error=controller.SaveCombination(outfitName.text,fittingTop,fittingBottom);
            if(error!=null) { fittingStatus.text=error; return; }
            CloseFittingRoom();
            saving=false;
            message="Outfit saved.";
            RefreshChoices();
            DrawPopup();
        }

        void CloseFittingChoices() { Discard(choiceLayer); choiceLayer=null; }

        void ReturnToManager()
        {
            CloseFittingRoom();
            if(blocker) blocker.gameObject.SetActive(true);
        }

        void CloseFittingRoom()
        {
            CloseFittingChoices();
            ClearCatalog();
            gearIndicator=null;
            Discard(fittingRoom);
            fittingRoom=null;
            studio=null;
            fittingStatus=poseText=loadingPreview=null;
            outfitName=null;
            fittingProfile=null;
            fittingGear=null;
        }

        void OnDisable() { if (fittingRoom) ReturnToManager(); }

        [HarmonyPatch(typeof(InventoryScreen),"TranslateCommand")]
        static class FittingInput
        {
            static bool Prefix(InventoryScreen __instance,ECommand __0,ref InputNode.ETranslateResult __result)
            {
                if (__0!=ECommand.Escape && __0!=ECommand.ToggleInventory) return true;
                var picker=__instance.GetComponentInChildren<OutfitPicker>();
                if(!picker || !picker.fittingRoom) return true;
                if(__0==ECommand.Escape)
                {
                    if(picker.choiceLayer) picker.CloseFittingChoices();
                    else picker.ReturnToManager();
                }
                __result=InputNode.ETranslateResult.BlockAll;
                return false;
            }
        }
    }
}
