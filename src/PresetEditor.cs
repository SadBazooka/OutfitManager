using System;
using System.Linq;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace OutfitManager
{
    internal sealed class OutfitCardMenu : MonoBehaviour, IPointerClickHandler
    {
        internal Action<Vector2> Open;
        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Right) Open(data.position);
        }
    }

    internal sealed partial class OutfitPicker
    {
        Outfit editingPreset;
        DefaultUIButton applySaveButton, saveButton;
        TextMeshProUGUI presetMode;
        bool Updating => editingPreset != null && editingPreset.MatchesName(outfitName.text);

        void RefreshPresetMode()
        {
            bool update = Updating;
            // Reset both the caption and the selection without firing the load callback.
            if (update)
            {
                presetChoice.SetLabelText(editingPreset.Name);
                for (int i = 0; i < controller.Outfits.Count; i++)
                    if (controller.Outfits[i].Name == editingPreset.Name) { presetChoice.CurrentIndex = i; break; }
            }
            else
            {
                presetChoice.CurrentIndex = -1;
                presetChoice.SetLabelText(Strings.Get("Load preset"));
            }
            presetMode.text = update ? Strings.Format("EDITING · {0}", editingPreset.Name) : Strings.Get("NEW OUTFIT");
            presetMode.color = update ? new Color32(233,193,111,255) : new Color32(152,207,148,255);
            SetCommandCaption(applySaveButton, Strings.Get(update ? "Apply and update" : "Apply and save"));
            SetCommandCaption(saveButton, Strings.Get(update ? "Update outfit" : "Save outfit"));
        }

        DialogWindowContext presetPrompt;

        float DrawPresetBar(float split,float width,float height,float catalogWidth)
        {
            float w=catalogWidth-16;
            bool compact=w<790;
            float barHeight=compact ? 96 : 60;
            var bar=Box(fittingRoom,"Preset toolbar",split+8,60,w,barHeight);
            Flexible(bar,width,height,wide:true);
            Paint(bar,new Color32(23,25,24,242));
            float actionsWidth=compact ? w-8 : Mathf.Min(504,w*.56f);
            float actionsX=w-actionsWidth-4;
            float actionsY=compact ? 60 : 24;
            float fieldEnd=compact ? w-4 : actionsX-6;
            float loadWidth=Mathf.Min(135,fieldEnd*.34f);
            float labelWidth=Mathf.Min(96,fieldEnd*.25f);
            float nameWidth=fieldEnd-labelWidth-loadWidth-5;
            presetMode=Label(bar,"",9,2,w-18,21,14,Accent);
            Label(bar,Strings.Get("Outfit name"),9,20,labelWidth-14,40,16,Ink);
            outfitName=NativeTextInput(bar,Strings.Get("Outfit name"),labelWidth,24,nameWidth,32);
            var outfits=controller.Outfits.ToArray();
            presetChoice=FittingDropdown(bar,"Load preset",outfits.Select(outfit=>outfit.Name).ToArray(),-1,
                fieldEnd-loadWidth,24,loadWidth,32,false,index=>LoadFittingPreset(outfits[index]));

            DefaultUIButton Command(string key, float fraction, bool apply, bool save)
            {
                float buttonWidth=(actionsWidth-8)*fraction;
                var command=FittingCommand(ItemUiContext.Instance._editBuildNameWindow._saveButtonSpawner,bar,
                    Strings.Get(key),actionsX,actionsY,buttonWidth,32,()=>FinishFitting(apply,save));
                actionsX+=buttonWidth+4;
                return command;
            }
            Command("Apply without saving", .40f, true, false);
            applySaveButton=Command("Apply and save", .33f, true, true);
            saveButton=Command("Save outfit", .27f, false, true);
            outfitName.onValueChanged.AddListener(_ => RefreshPresetMode());
            RefreshPresetMode();
            return barHeight;
        }

        void LoadFittingPreset(Outfit preset)
        {
            editingPreset=preset;
            fittingTop=(rack?.Tops ?? Clothing.Choices(overall,true)).Exists(s=>s.Id.ToString()==preset.Top) ? preset.Top : null;
            fittingBottom=(rack?.Bottoms ?? Clothing.Choices(overall,false)).Exists(s=>s.Id.ToString()==preset.Bottom) ? preset.Bottom : null;
            outfitName.SetTextWithoutNotify(preset.Name);
            RefreshPresetMode();
            refreshCatalog?.Invoke();
            RenderFitting();
            if(fittingTop==null || fittingBottom==null)
                fittingStatus.text=Strings.Get("This preset contains unavailable clothing. Choose a replacement before saving.");
        }

        void AddCardActions(RectTransform row,Outfit outfit)
        {
            row.gameObject.AddComponent<OutfitCardMenu>().Open = position => OpenCardMenu(outfit, position);
            var context=ItemUiContext.Instance;
            var source=context._magPresetWindow._presetsList._presetViewTemplate;
            Add(source._deleteButton,"Delete",new Color32(255,69,60,255),false,()=>ConfirmDelete(outfit));
            Add(source._renameButton,"Edit",Color.white,true,()=>OpenFittingRoomFor(outfit));

            void Add(Button template,string name,Color color,bool right,Action action)
            {
                var button=Instantiate(template,row,false);
                button.name=name;
                button.onClick=new Button.ButtonClickedEvent();
                button.onClick.AddListener(()=>action());
                var rect=(RectTransform)button.transform;
                Place(rect,right ? row.rect.width-34 : 4,4,30,30);
                Flexible(rect,row.rect.width,row.rect.height,right:right);
                var icon=(Image)button.targetGraphic;
                icon.material=cardIconMaterial;
                icon.color=color;
                icon.rectTransform.sizeDelta=new Vector2(20,20);
                button.targetGraphic=Paint(rect,Color.white);
                button.transition=Selectable.Transition.ColorTint;
                var colors=button.colors;
                colors.normalColor=new Color32(29,30,29,255);
                colors.highlightedColor=new Color32(83,82,73,255);
                colors.selectedColor=colors.highlightedColor;
                colors.pressedColor=new Color32(56,55,49,255);
                colors.colorMultiplier=1;
                button.colors=colors;
                button.gameObject.AddComponent<HoverTooltipArea>().SetMessageText(name == "Delete" ? Strings.Get("Delete outfit") : Strings.Get("Edit outfit"),true);
                button.gameObject.SetActive(true);
            }
        }

        RectTransform cardMenu;

        void CloseCardMenu()
        {
            Discard(cardMenu);
            cardMenu = null;
        }

        void OpenCardMenu(Outfit outfit, Vector2 position)
        {
            if (presetPrompt != null) return;
            CloseCardMenu();
            var canvas = root.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, position, camera, out var point)) return;
            cardMenu = Box(blocker, "Outfit actions", 0, 0, 0, 0);
            Stretch(cardMenu);
            Paint(cardMenu, Color.clear);
            cardMenu.gameObject.AddComponent<Button>().onClick.AddListener(CloseCardMenu);
            const float w = 192, h = 104;
            float x = Mathf.Clamp(point.x-root.rect.xMin, 4, root.rect.width-w-4);
            float y = Mathf.Clamp(root.rect.yMax-point.y, 4, root.rect.height-h-4);
            var panel = Box(cardMenu, "Preset menu", x, y, w, h);
            Paint(panel, Panel);
            void Entry(string key, float top, Action action) =>
                MakeButton(panel, Strings.Get(key), 4, top, w-8, 30, () => { CloseCardMenu(); action(); });
            Entry("Edit outfit", 4, () => OpenFittingRoomFor(outfit));
            Entry("Rename outfit", 37, () => RenameOutfit(outfit));
            Entry("Delete outfit", 70, () => ConfirmDelete(outfit));
        }

        void RenameOutfit(Outfit outfit)
        {
            cardMenu = Box(blocker, "Rename", 0, 0, 0, 0);
            Stretch(cardMenu);
            Paint(cardMenu, new Color32(0,0,0,145));
            var panel = Box(cardMenu, "Rename outfit", (root.rect.width-390)/2, (root.rect.height-132)/2, 390, 132);
            Paint(panel, Panel);
            Label(panel, Strings.Get("Rename outfit"), 12, 6, 366, 30, 18, Ink);
            var input = NativeTextInput(panel, Strings.Get("Outfit name"), 12, 40, 366, 34);
            input.SetTextWithoutNotify(outfit.Name);
            input.ActivateInputField();
            MakeButton(panel, Strings.Game("Cancel","Cancel"), 12, 88, 178, 32, CloseCardMenu);
            MakeButton(panel, Strings.Get("Rename outfit"), 200, 88, 178, 32, () =>
            {
                string error = controller.Rename(outfit, input.text);
                if (error != null)
                {
                    EFT.Communications.NotificationManager.DisplayWarningNotification(error);
                    input.ActivateInputField();
                    return;
                }
                saving = false;
                message = Strings.Get("Outfit renamed.");
                RefreshChoices();
                DrawPopup();
            });
        }

        void CancelPrompt()
        {
            var dialog = presetPrompt;
            presetPrompt = null;
            dialog?.Close();
        }

        void ConfirmOverwrite(Outfit original, Action accept)
        {
            ConfirmPreset("Update outfit", "Overwrite the existing outfit “{0}”?", original, accept);
        }

        void ConfirmDelete(Outfit outfit)
        {
            ConfirmPreset("Delete preset", "Delete “{0}”?", outfit, () =>
            {
                var error=controller.Delete(outfit);
                message=error ?? Strings.Get("Outfit deleted.");
                RefreshChoices();
                DrawPopup();
            });
        }

        void ConfirmPreset(string title, string question, Outfit outfit, Action accept)
        {
            var context = ItemUiContext.Instance;
            if (presetPrompt != null || !context || context.MessageWindowActive) return;
            // The fitting room draws on its own sorted canvas. Let the game's modal receive input.
            var layer = fittingRoom ? fittingRoom : blocker;
            var group = layer.GetComponent<CanvasGroup>() ?? layer.gameObject.AddComponent<CanvasGroup>();
            string name = outfit.Name.Replace("<","<\u200B");
            // EFT switches to an OK-only message when the decline callback is null.
            var dialog = context.ShowMessageWindow(Strings.Format(question, name), () =>
            {
                presetPrompt = null;
                accept();
            }, () => presetPrompt = null, Strings.Get(title), forceShow:true);
            if (dialog == null) return;
            presetPrompt = dialog;
            group.blocksRaycasts = false;
            dialog.OnClose += () =>
            {
                if (presetPrompt == dialog) presetPrompt = null;
                if (!group) return;
                group.blocksRaycasts = true;
            };
        }
    }
}
