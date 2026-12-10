using System;
using System.Linq;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitPresets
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
            Paint(bar,new Color32(36,38,36,244));
            float actionWidth=Mathf.Min(118,w*.20f);
            float labelWidth=Mathf.Min(58,w*.12f);
            float nameWidth=w-labelWidth-actionWidth*2-16;
            Label(bar,"PRESET",6,0,labelWidth-6,40,13,Accent);
            outfitName=NativeTextInput(bar,"Outfit name",labelWidth,4,nameWidth,32);
            var outfits=controller.Outfits.ToArray();
            presetChoice=FittingDropdown(bar,"Load preset",outfits.Select(outfit=>outfit.Name).ToArray(),-1,
                labelWidth+nameWidth+4,4,actionWidth,32,false,index=>LoadFittingPreset(outfits[index]));
            fittingSave=ActionButton(bar,"Save outfit",w-actionWidth-4,4,actionWidth,32,SaveFitting,true);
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
            if(command) command.SetRawText("Save changes",16);
            else fittingSave.GetComponentInChildren<TMP_Text>(true).text="Save changes";
            refreshCatalog?.Invoke();
            RenderFitting();
            if(fittingTop==null || fittingBottom==null)
                fittingStatus.text="This preset contains unavailable clothing. Choose a replacement before saving.";
        }

        void AddCardActions(RectTransform row,Outfit outfit)
        {
            var remove=MakeButton(row,"Delete",2,2,39,22,()=>ConfirmDelete(outfit));
            var edit=MakeButton(row,"Edit",row.rect.width-32,2,30,22,()=>OpenFittingRoomFor(outfit));
            Flexible(edit,row.rect.width,row.rect.height,right:true);
            foreach(var action in new[]{remove,edit})
            {
                var image=action.GetComponent<Image>();
                image.sprite=null;
                image.color=new Color32(30,32,31,247);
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
            var dialog=context.ShowMessageWindow("Delete “"+name+"”?",()=>{
                deletePrompt=null;
                var error=controller.Delete(outfit);
                message=error ?? "Outfit deleted.";
                RefreshChoices();
                DrawPopup();
            },()=>deletePrompt=null,"Delete preset",forceShow:true);
            deletePrompt=dialog;
            dialog.OnClose+=()=>{ if(deletePrompt==dialog) deletePrompt=null; };
        }
    }
}
