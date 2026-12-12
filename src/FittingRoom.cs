using System;
using EFT;
using EFT.InputSystem;
using EFT.Communications;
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
                fittingProfile = rack?.Profile ?? Clothing.GetProfile(overall);
                var tops = rack?.Tops ?? Clothing.Choices(overall, true);
                var bottoms = rack?.Bottoms ?? Clothing.Choices(overall, false);
                if (tops.Count == 0 || bottoms.Count == 0)
                    throw new InvalidOperationException(Strings.Get("No clothing is available for this PMC."));
                // A removed mod can leave a profile wearing a suite absent from its picker.
                int offset = rack == null ? 0 : 1;
                int top = Mathf.Clamp(nativePicker.CurrentIndex - offset, 0, tops.Count - 1);
                int bottom = Mathf.Clamp(lowerPicker.CurrentIndex - offset, 0, bottoms.Count - 1);
                try
                {
                    controller.Current(out var wornTop, out var wornBottom);
                    top = tops.FindIndex(s => s.Id.ToString() == wornTop);
                    bottom = bottoms.FindIndex(s => s.Id.ToString() == wornBottom);
                }
                catch (InvalidOperationException) { }
                fittingTop = tops[top].Id.ToString();
                fittingBottom = bottoms[bottom].Id.ToString();
                fittingGear = new FittingGear(fittingProfile);
                showFittingGear = controller.ShowGear;
                if (blocker) blocker.gameObject.SetActive(false);
                MountFittingRoom();
                var backdrop=FittingBackdrop.Attach(fittingRoom);
                Canvas.ForceUpdateCanvases();
                float w = fittingRoom.rect.width, h = fittingRoom.rect.height;
                float split = Mathf.Round(w * .46f);

                var header = NativeHeading(fittingRoom,Strings.Get("Fitting room"),12,8,w-24,46);
                Flexible(header,w,h,wide:true);
                var back=FittingCommand(rack == null ? overall._backButton : ItemUiContext.Instance._editBuildNameWindow._saveButtonSpawner,header,Strings.Game("Back", "Back"),w-132,6,96,34,ReturnToManager);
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

                float catalogWidth = w-split-18;
                float catalogY = 63 + DrawPresetBar(split,w,h,catalogWidth);
                float catalogHeight = h-catalogY-67;
                var catalogPage = Box(fittingRoom,"Clothing catalog",split,catalogY,catalogWidth,catalogHeight);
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

        void FinishFitting(bool apply, bool save)
        {
            if (presetPrompt != null) return;
            if (save && string.IsNullOrWhiteSpace(outfitName.text))
            {
                Warn(Strings.Get("Enter an outfit name."));
                outfitName.Select();
                outfitName.ActivateInputField();
                return;
            }
            if (string.IsNullOrEmpty(fittingTop) || string.IsNullOrEmpty(fittingBottom))
            {
                Warn(Strings.Get("Select a top and bottom first."));
                return;
            }

            var selected = new Outfit { Top = fittingTop, Bottom = fittingBottom, Name = outfitName.text.Trim() };
            var original = save && Updating ? editingPreset : null;
            if (original != null)
            {
                ConfirmOverwrite(original, () => CommitFitting(selected, original, apply, save));
                return;
            }
            CommitFitting(selected, null, apply, save);
        }

        void Warn(string error)
        {
            fittingStatus.text = error;
            NotificationManager.DisplayWarningNotification(error);
        }

        void CommitFitting(Outfit selected, Outfit original, bool apply, bool save)
        {
            if (!fittingRoom) return;
            string result = null;
            if (save)
            {
                // Finish validation and disk I/O before changing the character.
                string error = controller.SaveCombination(selected.Name,selected.Top,selected.Bottom,original);
                if (error != null) { Warn(error); return; }
                result = Strings.Get(original == null ? "Outfit saved." : "Outfit updated.");
                editingPreset = selected;
                RefreshPresetMode();
                RefreshChoices();
            }
            if (apply)
            {
                string error = controller.Equip(selected);
                if (error != null) { Warn(save ? result + " " + error : error); return; }
                SyncLabel();
            }

            CloseFittingRoom();
            saving = false;
            if (apply) ClosePopup();
            else if (blocker) { message = result; DrawPopup(); }
            if (save && !blocker) NotificationManager.DisplayMessageNotification(result);
        }

        void CloseFittingChoices() { CloseNativeGearWindow(); Discard(choiceLayer); choiceLayer=null; }

        void ReturnToManager()
        {
            CloseFittingRoom();
            if(blocker) blocker.gameObject.SetActive(true);
        }

        void CloseFittingRoom()
        {
            CancelPrompt();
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
            presetMode=null;
            applySaveButton=saveButton=null;
            fittingProfile=null;
            fittingGear=null;
        }

        void OnDisable()
        {
            if (rack != null && root)
            {
                ClearChoices();
                CloseFittingRoom();
                ClosePopup();
            }
            else if (fittingRoom) ReturnToManager();
        }

        void OnDestroy() { if (rack != null && root) Close(); }

        [HarmonyPatch(typeof(InventoryScreen),"TranslateCommand")]
        static class FittingInput
        {
            static bool Prefix(InventoryScreen __instance,ECommand __0,ref InputNode.ETranslateResult __result)
            {
                if (__0!=ECommand.Escape && __0!=ECommand.ToggleInventory) return true;
                var picker=__instance.GetComponentInChildren<OutfitPicker>();
                if(!picker) return true;
                if (picker.cardMenu && __0 == ECommand.Escape)
                {
                    picker.CloseCardMenu();
                    __result = InputNode.ETranslateResult.BlockAll;
                    return false;
                }
                if(picker.presetPrompt!=null)
                {
                    if (__0==ECommand.Escape) picker.CancelPrompt();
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
