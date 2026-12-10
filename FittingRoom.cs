using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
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
                var canvas = root.GetComponentInParent<Canvas>().rootCanvas;
                fittingRoom = Box(canvas.transform, "Outfit fitting room", 0, 0, 0, 0);
                Stretch(fittingRoom);
                Paint(fittingRoom, new Color32(22,24,23,255));
                Canvas.ForceUpdateCanvases();
                float w = fittingRoom.rect.width, h = fittingRoom.rect.height;
                float side = Mathf.Clamp(w * .26f, 270, 400);
                var holder = ItemUiContext.Instance ? ItemUiContext.Instance._magPresetWindow : null;
                var presetList = holder ? holder.transform.Find("Content/PresetListContainer/PresetList") : null;
                var header = Box(fittingRoom, "Title bar", 0, 0, w, 55);
                Flexible(header,w,h,wide:true);
                Skin(header, ImageAt(presetList,"Caption Panel"), new Color32(17,19,18,255));
                Label(header,"OUTFIT MANAGER   /   CREATE NEW OUTFIT",22,0,w-156,55,22,Ink);
                var back = ActionButton(header,"Back",w-110,12,94,30,ReturnToManager,true);
                Flexible(back,w,h,right:true);

                var view = Box(fittingRoom,"Character preview",0,56,w-side-1,h-102);
                Flexible(view,w,h,wide:true,tall:true);
                var picture = view.gameObject.AddComponent<RawImage>();
                picture.color = Color.white;
                studio = view.gameObject.AddComponent<StudioView>();
                loadingPreview = Label(view,"Loading preview…",0,0,0,0,18,Ink,TextAnchor.MiddleCenter);
                Stretch(loadingPreview.rectTransform);
                var hints = Label(fittingRoom,"Drag to rotate     •     Right-drag to pan     •     Scroll to zoom",
                    16,h-45,w-side-32,44,14,Ink,TextAnchor.MiddleCenter);
                Flexible(hints.rectTransform,w,h,wide:true,bottom:true);

                var rail = Box(fittingRoom,"Fitting controls",w-side,56,side,h-56);
                Flexible(rail,w,h,right:true,tall:true);
                Skin(rail,ImageAt(holder ? holder.transform : null,"Background"),new Color32(35,37,34,255));
                if (holder) CopyDecoration(holder.transform,"Content/Border",rail);
                var controls = Box(rail,"Scroll area",0,0,side,h-56-126);
                Flexible(controls,side,h-56,tall:true);
                Paint(controls, Color.clear);
                controls.gameObject.AddComponent<RectMask2D>();
                var scroll = controls.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = controls;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 32;
                var body = Box(controls,"Options",0,0,side,500);
                scroll.content = body;
                float sw = side-32;
                Section(body,"CLOTHING",16,10,sw);
                FittingChoice(body,"Top",42,sw,tops.Select(Clothing.DisplayName).ToArray(),top,
                    i => { fittingTop=tops[i].Id.ToString(); RenderFitting(); });
                FittingChoice(body,"Bottom",102,sw,bottoms.Select(Clothing.DisplayName).ToArray(),bottom,
                    i => { fittingBottom=bottoms[i].Id.ToString(); RenderFitting(); });
                Section(body,"EQUIPMENT",16,174,sw);
                RectTransform mark = null;
                var toggle = MakeButton(body,"",16,211,sw,30,() => {
                    showFittingGear = !showFittingGear;
                    mark.gameObject.SetActive(showFittingGear);
                    RenderFitting();
                });
                var checkbox = Box(toggle,"Checkbox",8,6,18,18);
                Paint(checkbox, new Color32(109,110,98,255)).raycastTarget = false;
                Paint(Box(checkbox,"Inset",1,1,16,16),Panel).raycastTarget = false;
                mark = Box(checkbox,"Check",2,1,14,14);
                CheckStroke(mark,0,7,6,-40);
                CheckStroke(mark,4,10,12,48);
                mark.gameObject.SetActive(showFittingGear);
                Label(toggle,"Show gear",34,0,sw-42,30,15,Ink);
                void GearChoice(string title, EquipmentSlot slot, float y)
                {
                    FittingChoice(body,title,y,sw,fittingGear.Labels(slot),fittingGear.Selected(slot),i => {
                        fittingGear.Select(slot,i);
                        showFittingGear = true;
                        mark.gameObject.SetActive(true);
                        RenderFitting();
                    });
                }
                GearChoice("Body armor",EquipmentSlot.ArmorVest,249);
                GearChoice("Chest rig",EquipmentSlot.TacticalVest,309);
                GearChoice("Headwear",EquipmentSlot.Headwear,369);
                var poseButton = MakeButton(body,"",16,448,sw,32,() => {
                    studio.NextPose(); poseText.text = "Pose    /    " + studio.PoseName + "    ›";
                });
                poseText = Label(poseButton,"Pose    /    "+studio.PoseName+"    ›",8,0,sw-16,32,15,Ink);

                float footerY = h-56-120;
                var footer = Box(rail,"Save outfit",0,footerY,side,120);
                Flexible(footer,side,h-56,bottom:true);
                Paint(footer,new Color32(25,27,25,255));
                outfitName = MakeInput(footer,16,12,sw,32);
                ActionButton(footer,"Save outfit",16,52,sw,32,SaveFitting,true);
                fittingStatus = Label(footer,"",16,86,sw,30,13,Accent);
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

        void Section(RectTransform parent,string title,float x,float y,float width)
        {
            Label(parent,title,x,y,width,25,17,Accent);
            var line = Box(parent,"Separator",x,y+26,width,1);
            Paint(line,new Color32(90,91,80,255)).raycastTarget = false;
        }

        void FittingChoice(RectTransform parent,string title,float y,float width,
            IReadOnlyList<string> values,int index,Action<int> changed)
        {
            Label(parent,title,16,y,width,19,13,Accent);
            TextMeshProUGUI value = null;
            var button = MakeButton(parent,"",16,y+20,width,29,() => {
                PickFittingValue(title, values, index, next => {
                    index=next;
                    value.text=values[next];
                    changed(next);
                });
            });
            value = Label(button,values[index],8,0,width-38,29,16,Ink);
            Label(button,"▾",width-27,0,22,29,16,Ink,TextAnchor.MiddleCenter);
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
            Label(panel,title.ToUpperInvariant(),12,3,width-62,36,17,Accent);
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
