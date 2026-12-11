using System;
using System.Linq;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed partial class OutfitPicker
    {
        Outfit editingPreset;
        RectTransform fittingSave;
        DialogWindowContext deletePrompt;

        void DrawPresetBar(float split,float width,float height,float catalogWidth)
        {
            float w=catalogWidth-16;
            var bar=Box(fittingRoom,"Preset toolbar",split+8,60,w,40);
            Flexible(bar,width,height,wide:true);
            Paint(bar,new Color32(23,25,24,242));
            float actionWidth=Mathf.Min(118,w*.20f);
            float labelWidth=Mathf.Min(90,w*.15f);
            float nameWidth=w-labelWidth-actionWidth*2-16;
            Label(bar,Strings.Get("Outfit name"),9,0,labelWidth-14,40,16,Ink);
            outfitName=NativeTextInput(bar,Strings.Get("Outfit name"),labelWidth,4,nameWidth,32);
            var outfits=controller.Outfits.ToArray();
            presetChoice=FittingDropdown(bar,"Load preset",outfits.Select(outfit=>outfit.Name).ToArray(),-1,
                labelWidth+nameWidth+4,4,actionWidth,32,false,index=>LoadFittingPreset(outfits[index]));
            fittingSave=ActionButton(bar,Strings.Get("Save outfit"),w-actionWidth-4,4,actionWidth,32,SaveFitting,true);
        }

        void LoadFittingPreset(Outfit preset)
        {
            editingPreset=preset;
            fittingTop=Clothing.Choices(overall,true).Exists(s=>s.Id.ToString()==preset.Top) ? preset.Top : null;
            fittingBottom=Clothing.Choices(overall,false).Exists(s=>s.Id.ToString()==preset.Bottom) ? preset.Bottom : null;
            outfitName.SetTextWithoutNotify(preset.Name);
            for(int i=0;i<controller.Outfits.Count;i++)
                if(controller.Outfits[i].Name==preset.Name) { presetChoice.UpdateValue(i,false); break; }
            fittingSave.name="Save changes";
            var command=fittingSave.GetComponent<DefaultUIButton>();
            if(command) SetCommandCaption(command,Strings.Get("Save changes"));
            else fittingSave.GetComponentInChildren<TMP_Text>(true).text=Strings.Get("Save changes");
            refreshCatalog?.Invoke();
            RenderFitting();
            if(fittingTop==null || fittingBottom==null)
                fittingStatus.text=Strings.Get("This preset contains unavailable clothing. Choose a replacement before saving.");
        }

        void AddCardActions(RectTransform row,Outfit outfit)
        {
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

        void CancelDelete()
        {
            var dialog=deletePrompt;
            deletePrompt=null;
            dialog?.Close();
        }

        void ConfirmDelete(Outfit outfit)
        {
            var context=ItemUiContext.Instance;
            if(deletePrompt!=null || !context || context.MessageWindowActive) return;
            // The native prompt supports TMP markup; display user-entered names literally.
            string name=outfit.Name.Replace("<","<\u200B");
            var dialog=context.ShowMessageWindow(Strings.Format("Delete “{0}”?", name),()=>{
                deletePrompt=null;
                var error=controller.Delete(outfit);
                message=error ?? Strings.Get("Outfit deleted.");
                RefreshChoices();
                DrawPopup();
            },()=>deletePrompt=null,Strings.Get("Delete preset"),forceShow:true);
            deletePrompt=dialog;
            dialog.OnClose+=()=>{ if(deletePrompt==dialog) deletePrompt=null; };
        }
    }
}
