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
                float split = Mathf.Round(w * .46f);

                var header = NativeHeading(fittingRoom,"Fitting room",12,8,w-24,46);
                Flexible(header,w,h,wide:true);
                var side = Label(header,fittingProfile.Info.Side.ToString().ToUpperInvariant(),
                    w-224,0,74,46,18,Ink,TextAnchor.MiddleCenter);
                Flexible(side.rectTransform,w-24,46,right:true);
                var back = ActionButton(header,"Back",w-132,6,96,34,ReturnToManager,true);
                Flexible(back,w-24,46,right:true);

                var view = Box(fittingRoom,"Character preview",4,58,split-8,h-186);
                Flexible(view,w,h,tall:true);
                studio = view.gameObject.AddComponent<StudioView>();
                studio.ReloadForPose = RenderFitting;
                loadingPreview = Label(view,"Loading preview…",0,0,0,0,18,Ink,TextAnchor.MiddleCenter);
                Stretch(loadingPreview.rectTransform);
                var hints = Label(fittingRoom,"Drag to rotate   •   Right-drag to pan   •   Scroll to zoom",
                    8,h-77,split-16,28,13,Ink,TextAnchor.MiddleCenter);
                Flexible(hints.rectTransform,w,h,bottom:true);

                float catalogWidth = w-split-18, catalogHeight = h-170;
                var saveBar = Box(fittingRoom,"Save current design",split,63,catalogWidth,38);
                Flexible(saveBar,w,h,wide:true);
                float saveWidth=Mathf.Min(142,catalogWidth*.36f);
                outfitName=MakeInput(saveBar,0,1,catalogWidth-saveWidth-6,34);
                Flexible((RectTransform)outfitName.transform,catalogWidth,38,wide:true);
                var saveButton=ActionButton(saveBar,"Save outfit",catalogWidth-saveWidth,1,saveWidth,34,SaveFitting,true);
                Flexible(saveButton,catalogWidth,38,right:true);
                var catalogPage = Box(fittingRoom,"Clothing catalog",split,103,catalogWidth,catalogHeight);
                Flexible(catalogPage,w,h,wide:true,tall:true);
                DrawClothingCatalog(catalogPage,catalogWidth,catalogHeight,tops,bottoms,(upper,i)=>{
                    if (upper) fittingTop=tops[i].Id.ToString();
                    else fittingBottom=bottoms[i].Id.ToString();
                    RenderFitting();
                });

                float controlsWidth=Mathf.Min(428,split-18);
                float gearWidth=controlsWidth*.29f;
                float poseWidth=controlsWidth*.405f;
                float tryWidth=controlsWidth-gearWidth-poseWidth-12;
                var footer = Box(fittingRoom,"Preview controls",(split-controlsWidth)*.5f,h-120,controlsWidth,40);
                Flexible(footer,w,h,bottom:true);
                var gearButton = MakeButton(footer,"",0,3,gearWidth,34,()=>{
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
                RectTransform poseButton=null;
                poseButton=MakeButton(footer,"",gearWidth+6,3,poseWidth,34,()=>OpenPoseMenu(poseButton));
                poseButton.name="Choose pose";
                poseText=Label(poseButton,"Pose   /   "+studio.PoseName,7,0,poseWidth-26,34,15,Ink);
                Label(poseButton,"▴",poseWidth-23,0,20,34,14,Accent,TextAnchor.MiddleCenter);
                RectTransform tryButton=null;
                tryButton=ActionButton(footer,"Try gear",gearWidth+poseWidth+12,3,tryWidth,34,
                    ()=>OpenEquipmentMenu(tryButton),true);
                fittingStatus=Label(fittingRoom,"",split,h-61,catalogWidth,23,13,Accent);
                Flexible(fittingStatus.rectTransform,w,h,bottom:true,wide:true);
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

        RectTransform MenuAbove(RectTransform button,string title,float width,float height)
        {
            CloseFittingChoices();
            choiceLayer=Box(fittingRoom,"Dismiss "+title,0,0,0,0);
            Stretch(choiceLayer);
            Paint(choiceLayer,Color.clear);
            choiceLayer.gameObject.AddComponent<Button>().onClick.AddListener(CloseFittingChoices);
            var anchor=choiceLayer.InverseTransformPoint(button.TransformPoint(
                new Vector3(button.rect.xMin,button.rect.yMax)));
            var bounds=choiceLayer.rect;
            width=Mathf.Min(width,bounds.width-12);
            float x=Mathf.Clamp(anchor.x-bounds.xMin,6,bounds.width-width-6);
            float y=Mathf.Max(6,bounds.yMax-anchor.y-height-4);
            var menu=Box(choiceLayer,title,x,y,width,height);
            Paint(menu,new Color32(24,26,25,252));
            return menu;
        }

        void OpenPoseMenu(RectTransform button)
        {
            var names=StudioView.PoseNames;
            var menu=MenuAbove(button,"Pose menu",Mathf.Max(190,button.rect.width),names.Length*32+6);
            for(int i=0;i<names.Length;i++)
            {
                int index=i;
                var row=ActionButton(menu,names[i],3,3+i*32,menu.rect.width-6,31,()=>{
                    CloseFittingChoices();
                    studio.SetPose(index);
                    poseText.text="Pose   /   "+studio.PoseName;
                });
                var label=row.GetComponentInChildren<TMP_Text>();
                if(label) label.color=Ink;
                if(i==studio.PoseIndex)
                    Paint(Box(row,"Selected",0,0,3,31),Accent).raycastTarget=false;
            }
        }

        void OpenEquipmentMenu(RectTransform button)
        {
            var menu=MenuAbove(button,"Try equipment",360,278);
            DrawEquipmentPage(menu,menu.rect.width);
        }

        void DrawEquipmentPage(RectTransform parent,float width)
        {
            var slots = Resources.FindObjectsOfTypeAll<SlotView>();
            float rowWidth=Mathf.Min(width,680);
            void SlotRow(string title,EquipmentSlot slot,int rowIndex)
            {
                var values=fittingGear.Labels(slot);
                var row=MakeButton(parent,"",0,12+rowIndex*90,rowWidth,80,()=>{
                    PickFittingValue(title,values,fittingGear.Selected(slot),next=>{
                        fittingGear.Select(slot,next);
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
                var icon=graphic.gameObject.AddComponent<FittingSlotImage>();
                icon.Show(fittingGear.ItemAt(slot,fittingGear.Selected(slot)));
                if (native)
                {
                    var frame=Box(tile,"Slot border",0,0,0,0);
                    Stretch(frame);
                    Skin(frame,native._emptyBorder,Accent);
                    frame.GetComponent<Image>().raycastTarget=false;
                }
                Label(row,title.ToUpperInvariant(),89,7,rowWidth-110,22,13,Accent);
                Label(row,values[fittingGear.Selected(slot)],89,31,rowWidth-130,34,20,Ink);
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
