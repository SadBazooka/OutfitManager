using System;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitPresets
{
    internal sealed partial class OutfitPicker
    {
        Outfit editingPreset;
        RectTransform fittingSave, deletePrompt;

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
            outfitName=MakeInput(bar,labelWidth,4,nameWidth,32,"Outfit name",true);
            RectTransform load=null;
            load=ActionButton(bar,"Load preset",labelWidth+nameWidth+4,4,actionWidth,32,()=>{
                var outfits=controller.Outfits;
                OpenFittingList(load,"Load preset",outfits.Count,i=>outfits[i].Name,i=>LoadFittingPreset(outfits[i]),editingPreset?.Name);
            },true);
            fittingSave=ActionButton(bar,"Save outfit",w-actionWidth-4,4,actionWidth,32,SaveFitting,true);
        }

        void LoadFittingPreset(Outfit preset)
        {
            editingPreset=preset;
            fittingTop=Clothing.Choices(overall,true).Exists(s=>s.Id.ToString()==preset.Top) ? preset.Top : null;
            fittingBottom=Clothing.Choices(overall,false).Exists(s=>s.Id.ToString()==preset.Bottom) ? preset.Bottom : null;
            outfitName.text=preset.Name;
            fittingSave.name="Save changes";
            var command=fittingSave.GetComponent<DefaultUIButton>();
            if(command) command.SetRawText("Save changes",16);
            else fittingSave.GetComponentInChildren<TMP_Text>(true).text="Save changes";
            refreshCatalog?.Invoke();
            RenderFitting();
            if(fittingTop==null || fittingBottom==null)
                fittingStatus.text="This preset contains unavailable clothing. Choose a replacement before saving.";
        }

        void OpenFittingList(RectTransform anchor,string title,int count,Func<int,string> name,Action<int> choose,string selected)
        {
            CloseFittingChoices();
            choiceLayer=Box(fittingRoom,"Dismiss "+title,0,0,0,0);
            Stretch(choiceLayer);
            Paint(choiceLayer,Color.clear);
            choiceLayer.gameObject.AddComponent<Button>().onClick.AddListener(CloseFittingChoices);
            var bounds=choiceLayer.rect;
            var corner=choiceLayer.InverseTransformPoint(anchor.TransformPoint(new Vector3(anchor.rect.xMax,anchor.rect.yMin)));
            float width=Mathf.Min(bounds.width-12,Mathf.Max(232,anchor.rect.width));
            float x=Mathf.Clamp(corner.x-bounds.xMin-width,6,bounds.width-width-6);
            float y=bounds.yMax-corner.y+3;
            const int step=32;
            float height=Mathf.Min(Mathf.Clamp(count,1,8)*step+6,Mathf.Max(1,bounds.height-y-6));
            var list=Box(choiceLayer,title+" choices",x,y,width,height);
            Paint(list,new Color32(24,26,25,255));
            list.gameObject.AddComponent<RectMask2D>();
            var scroll=list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=list;
            scroll.horizontal=false;
            scroll.scrollSensitivity=step;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            var content=Box(list,"Choices",0,0,width,Mathf.Max(height,count*step+6));
            scroll.content=content;
            if(count==0) Label(content,"No saved outfits",8,3,width-16,step,14,Ink);
            for(int i=0;i<count;i++)
            {
                int index=i;
                string caption=name(i);
                var row=ActionButton(content,caption,3,3+i*step,width-6,step-1,()=>{
                    CloseFittingChoices();
                    choose(index);
                });
                if(caption==selected)
                    Paint(Box(row,"Selected",0,0,3,step-1),Accent).raycastTarget=false;
            }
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
            Discard(deletePrompt);
            deletePrompt=null;
        }

        void ConfirmDelete(Outfit outfit)
        {
            CancelDelete();
            deletePrompt=Box(blocker,"Confirm deletion",0,0,0,0);
            Stretch(deletePrompt);
            Paint(deletePrompt,new Color32(0,0,0,125));
            deletePrompt.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            const float height=142;
            float width=Mathf.Min(360,deletePrompt.rect.width-16);
            var panel=Box(deletePrompt,"Delete preset",0,0,width,height);
            panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,.5f);
            Skin(panel,null,new Color32(26,28,27,255));
            var header=Box(panel,"Header",0,0,width,30);
            Paint(header,new Color32(54,56,53,255));
            Label(header,"DELETE PRESET",10,0,width-20,30,15,Ink);
            var question=Label(panel,"Delete “"+outfit.Name+"”?",12,33,width-24,57,17,Ink);
            question.enableWordWrapping=true;
            float half=(width-30)*.5f;
            ActionButton(panel,"Cancel",12,98,half,32,CancelDelete,true);
            ActionButton(panel,"Delete",18+half,98,half,32,()=>{
                var error=controller.Delete(outfit);
                message=error ?? "Outfit deleted.";
                CancelDelete();
                RefreshChoices();
                DrawPopup();
            },true);
        }
    }
}
