using System;
using EFT;
using EFT.InputSystem;
using EFT.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed partial class OutfitPicker
    {
        RectTransform fittingRoom, choiceLayer;
        StudioView studio;
        FittingGear fittingGear;
        Profile fittingProfile;
        TMP_InputField outfitName;
        TextMeshProUGUI fittingStatus, loadingPreview;
        string fittingTop, fittingBottom;
        bool showFittingGear;
        EventHandler lightingModeChanged;

        void OpenFittingRoom()
        {
            OpenFittingRoomFor(null);
        }

        void OpenFittingRoomFor(Outfit preset)
        {
            if (fittingRoom) return;
            try
            {
                fittingProfile = Clothing.GetProfile(overall);
                var tops = Clothing.Choices(overall, true);
                var bottoms = Clothing.Choices(overall, false);
                if (tops.Count == 0 || bottoms.Count == 0)
                    throw new InvalidOperationException(Strings.Get("No clothing is available for this PMC."));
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
                var backdrop=FittingBackdrop.Attach(fittingRoom);
                Canvas.ForceUpdateCanvases();
                float w = fittingRoom.rect.width, h = fittingRoom.rect.height;
                float split = Mathf.Round(w * .46f);

                var header = NativeHeading(fittingRoom,Strings.Get("Fitting room"),12,8,w-24,46);
                Flexible(header,w,h,wide:true);
                var back=FittingCommand(overall._backButton,header,Strings.Game("Back", "Back"),w-132,6,96,34,ReturnToManager);
                Flexible((RectTransform)back.transform,w-24,46,right:true);
                backgroundChoice=FittingDropdown(header,"Background",FittingBackdrop.Names,
                    Array.IndexOf(FittingBackdrop.Names,Plugin.Background.Value),w-430,7,205,32,false,index=>{
                        Plugin.Background.Value=FittingBackdrop.Names[index];
                        backdrop.Select(Plugin.Background.Value);
                    });
                Flexible((RectTransform)backgroundChoice.transform,w-24,46,right:true);

                var view = Box(fittingRoom,"Character preview",4,58,split-8,h-186);
                Flexible(view,w,h,tall:true);
                studio = view.gameObject.AddComponent<StudioView>();
                studio.ReloadForPose = RenderFitting;
                loadingPreview = Label(view,Strings.Get("Loading preview…"),0,0,0,0,18,Ink,TextAnchor.MiddleCenter);
                Stretch(loadingPreview.rectTransform);
                var hints = Label(fittingRoom,Strings.Get("Drag to rotate   •   Right-drag to pan   •   Scroll to zoom"),
                    8,h-77,split-16,28,13,Ink,TextAnchor.MiddleCenter);
                Flexible(hints.rectTransform,w,h,bottom:true);

                float catalogWidth = w-split-18, catalogHeight = h-170;
                DrawPresetBar(split,w,h,catalogWidth);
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
                var angle = Box(footer,"Light direction",0,-66,controlsWidth,30);
                Label(angle,Strings.Get("Light angle (°)"),0,0,controlsWidth*.57f,28,14,Ink,TextAnchor.MiddleRight);
                AddNumberSlider(angle,"Light angle",controlsWidth*.57f+8,4,controlsWidth*.43f-60,44,
                    -180,180,Plugin.StudioLightAngle.Value,value => Plugin.StudioLightAngle.Value=value);
                var lighting = Box(footer,"Character lighting",0,-34,controlsWidth,30);
                var lightingToggle=NativeToggle(lighting,controlsWidth*.32f,Plugin.SculptedLighting.Value,
                    value => Plugin.SculptedLighting.Value=value,"3D lighting");
                angle.gameObject.SetActive(Plugin.SculptedLighting.Value);
                lightingModeChanged = (_, __) => {
                    bool enabled = Plugin.SculptedLighting.Value;
                    angle.gameObject.SetActive(enabled);
                    lightingToggle.SetIsOnWithoutNotify(enabled);
                };
                Plugin.SculptedLighting.SettingChanged += lightingModeChanged;
                Label(lighting,Strings.Get("Lighting (%)"),controlsWidth*.32f,0,controlsWidth*.25f,28,14,Ink,TextAnchor.MiddleRight);
                AddNumberSlider(lighting,"Lighting",controlsWidth*.57f+8,4,controlsWidth*.43f-60,44,
                    20,400,Plugin.StudioLightPercent.Value,value => Plugin.StudioLightPercent.Value=value);
                fittingGearToggle=NativeToggle(footer,gearWidth,showFittingGear,value=>{
                    showFittingGear=value;
                    RenderFitting();
                });
                poseChoice=FittingDropdown(footer,"Pose",StudioView.PoseNames,studio.PoseIndex,
                    gearWidth+6,3,poseWidth,34,true,studio.SetPose);
                RectTransform tryButton=null;
                tryButton=ActionButton(footer,Strings.Get("Try gear"),gearWidth+poseWidth+12,3,tryWidth,34,
                    ()=>OpenEquipmentMenu(tryButton),true);
                fittingStatus=Label(fittingRoom,"",split,h-61,catalogWidth,23,13,Accent);
                Flexible(fittingStatus.rectTransform,w,h,bottom:true,wide:true);
                studio.Status = s => {
                    if (fittingStatus) fittingStatus.text = s;
                    if (loadingPreview) loadingPreview.enabled = false;
                };
                if(preset==null) RenderFitting();
                else LoadFittingPreset(preset);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError(ex);
                CloseFittingRoom();
                message = ex.Message;
                DrawPopup();
            }
        }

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

        void RenderFitting()
        {
            fittingStatus.text = "";
            loadingPreview.enabled = true;
            try { studio.Show(fittingProfile,fittingTop,fittingBottom,fittingGear.Build(showFittingGear)); }
            catch (Exception ex) { loadingPreview.enabled=false; fittingStatus.text=ex.Message; Plugin.Log.LogError(ex); }
        }

        void SaveFitting()
        {
            string error=controller.SaveCombination(outfitName.text,fittingTop,fittingBottom,editingPreset);
            if(error!=null) { fittingStatus.text=error; return; }
            string result=editingPreset==null ? Strings.Get("Outfit saved.") : Strings.Get("Outfit updated.");
            CloseFittingRoom();
            saving=false;
            message=result;
            RefreshChoices();
            DrawPopup();
        }

        void CloseFittingChoices() { CloseNativeGearWindow(); Discard(choiceLayer); choiceLayer=null; }

        void ReturnToManager()
        {
            CloseFittingRoom();
            if(blocker) blocker.gameObject.SetActive(true);
        }

        void CloseFittingRoom()
        {
            Plugin.SculptedLighting.SettingChanged -= lightingModeChanged;
            lightingModeChanged = null;
            CloseFittingChoices();
            ClearCatalog();
            foreach(var drop in new[]{backgroundChoice,poseChoice,presetChoice})
                if(drop) drop.Close();
            backgroundChoice=poseChoice=presetChoice=null;
            fittingGearToggle=null;
            Discard(fittingRoom);
            fittingRoom=null;
            studio=null;
            fittingStatus=loadingPreview=null;
            outfitName=null;
            editingPreset=null;
            fittingSave=null;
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
                if(!picker) return true;
                if(picker.deletePrompt!=null)
                {
                    if (__0==ECommand.Escape) picker.CancelDelete();
                    __result=InputNode.ETranslateResult.BlockAll;
                    return false;
                }
                if(!picker.fittingRoom)
                {
                    if(__0!=ECommand.Escape || !picker.outfitDropdown || !picker.outfitDropdown.CurrentState) return true;
                    picker.ClearChoices();
                    __result=InputNode.ETranslateResult.BlockAll;
                    return false;
                }
                if(__0==ECommand.Escape && !picker.DismissFittingDropdown())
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
