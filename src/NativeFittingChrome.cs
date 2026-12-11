using System;
using System.Linq;
using EFT.UI;
using EFT.UI.WeaponModding;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed partial class OutfitPicker
    {
        static readonly AccessTools.FieldRef<DropDownBox, RectTransform> DropdownOverlay =
            AccessTools.FieldRefAccess<DropDownBox, RectTransform>("_overlayLayer");
        static readonly AccessTools.FieldRef<BaseDropDownBox, Vector2> ClosedPanelPosition =
            AccessTools.FieldRefAccess<BaseDropDownBox, Vector2>("_openPanelPosition");
        DropDownBox backgroundChoice, poseChoice, presetChoice;
        Toggle fittingGearToggle;

        RectTransform NativeHeading(RectTransform parent, string caption, float x, float y, float w, float h)
        {
            var template = Resources.FindObjectsOfTypeAll<TacticalClothingView>()
                .Select(view => view._sideTitle).First(side => side).transform.parent;
            var heading = (RectTransform)Instantiate(template, parent, false);
            heading.name = caption;
            Place(heading, x, y, w, h);
            SetNativeCaption(heading.Find("Title").GetComponent<TMP_Text>(),caption);
            heading.Find("Side").GetComponent<TMP_Text>().text = fittingProfile.Info.Side.ToString().ToUpperInvariant();
            var side = (RectTransform)heading.Find("Side");
            Place(side,w-184,0,62,h);
            Flexible(side,w,h,right:true);
            foreach (var graphic in heading.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget=false;
            heading.gameObject.SetActive(true);
            return heading;
        }

        static void SetNativeCaption(TMP_Text label,string caption)
        {
            var localized = label.GetComponent<LocalizedText>();
            if(localized) localized.enabled=false;
            label.richText=false;
            label.text=caption;
            FitCaption(label);
        }

        static void FitCaption(TMP_Text label)
        {
            if (!label) return;
            if (!label.enableAutoSizing) label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Min(10, label.fontSizeMax);
            label.enableAutoSizing = true;
        }

        static void SetCommandCaption(DefaultUIButton button, string caption)
        {
            button.SetRawText(caption,16);
            foreach (var label in button.GetComponentsInChildren<TMP_Text>(true)) FitCaption(label);
        }

        DefaultUIButton FittingCommand(DefaultUIButton template,RectTransform parent,string caption,
            float x,float y,float width,float height,Action action)
        {
            var button=Instantiate(template,parent,false);
            button.name=caption;
            button.OnClick.RemoveAllListeners();
            button.OnClick.AddListener(()=>action());
            // The Overall back button normally reserves a 250px column through its fitter.
            var fitter=button.GetComponent<ContentSizeFitter>();
            if(fitter) fitter.horizontalFit=ContentSizeFitter.FitMode.Unconstrained;
            SetCommandCaption(button,caption);
            Place((RectTransform)button.transform,x,y,width,height);
            button.gameObject.SetActive(true);
            return button;
        }

        Toggle NativeToggle(RectTransform parent,float width,bool selected,Action<bool> change,string caption="Show gear")
        {
            var template=Resources.FindObjectsOfTypeAll<WeaponModdingScreen>()
                .Select(screen=>screen._allClassesToggle).First(toggle=>toggle);
            var toggle=Instantiate(template,parent,false);
            toggle.name=caption;
            Place((RectTransform)toggle.transform,0,8,width,24);
            toggle.group=null;
            toggle.onValueChanged=new Toggle.ToggleEvent();
            SetNativeCaption(toggle.GetComponentInChildren<TMP_Text>(true),Strings.Get(caption));
            toggle.SetIsOnWithoutNotify(selected);
            toggle.onValueChanged.AddListener(value=>change(value));
            toggle.gameObject.SetActive(true);
            return toggle;
        }

        // The equipment-builds field has EFT's dark inset frame and readable text in every focus state.
        TMP_InputField NativeTextInput(RectTransform parent,string placeholder,float x,float y,float w,float h,bool search=false)
        {
            var template=Resources.FindObjectsOfTypeAll<EquipmentBuildsScreen>()
                .Select(screen=>screen._searchInputField).First(input=>input);
            var field=Instantiate(template,parent,false);
            field.name=placeholder;
            Place((RectTransform)field.transform,x,y,w,h);
            field.characterLimit=search ? (template.characterLimit>0 ? template.characterLimit : 256) : 48;
            field.SetTextWithoutNotify("");
            SetNativeCaption((TMP_Text)field.placeholder,search ? placeholder : Strings.Game("EquipItemWindow/EnterName", "Enter name"));
            field.textComponent.richText=false;
            var loader=field.transform.Find("Loader");
            if(loader) loader.gameObject.SetActive(false);
            field.gameObject.SetActive(true);
            if(!search)
            {
                field.transform.Find("SearchIcon").gameObject.SetActive(false);
                var fill=field.GetComponent<Image>();
                fill.enabled=true;
                fill.sprite=null;
                fill.color=nativePicker._background.color;
                var edge=Instantiate(nativePicker.transform.Find("Border").GetComponent<Image>(),field.transform,false);
                Stretch(edge.rectTransform);
                edge.raycastTarget=false;
                field.targetGraphic=edge;
                var colors=field.colors;
                colors.normalColor=new Color32(115,118,112,255);
                colors.highlightedColor=colors.selectedColor=Color.white;
                field.colors=colors;
                field.textViewport.offsetMin=new Vector2(9,field.textViewport.offsetMin.y);
                field.textViewport.offsetMax=new Vector2(-9,field.textViewport.offsetMax.y);
                // OutfitStore validates names on save and accepts punctuation in existing presets.
                if(field is ValidationInputField input)
                    field.onValueChanged.RemoveListener(input.ValidateEnteredString);
            }
            return field;
        }

        DropDownBox FittingDropdown(RectTransform parent,string name,string[] labels,int current,
            float x,float y,float width,float height,bool above,Action<int> select)
        {
            var dropdown=Instantiate(nativePicker,parent,false);
            dropdown.name=name;
            Place((RectTransform)dropdown.transform,x,y,width,height);
            dropdown.gameObject.SetActive(true);
            var face=dropdown._currentValueText;
            face.richText=false;
            face.enableAutoSizing=true;
            face.fontSizeMax=face.fontSize;
            face.fontSizeMin=12;
            face.enableWordWrapping=false;
            face.overflowMode=TextOverflowModes.Ellipsis;
            var textRect=face.rectTransform;
            var arrow=(RectTransform)dropdown._button.transform;
            textRect.offsetMin=new Vector2(6,textRect.offsetMin.y);
            textRect.offsetMax=new Vector2(-arrow.rect.width-16,textRect.offsetMax.y);
            dropdown._elementTemplate.GetComponentInChildren<TMP_Text>(true).richText=false;
            if (name != "Load preset") labels = labels.Select(OptionCaption).ToArray();
            var title = Strings.Get(name);
            dropdown.Show(labels);
            // This modal has its own sorted canvas. EFT reparents its expanded panel into this layer.
            DropdownOverlay(dropdown)=fittingRoom;
            PositionDropdown(dropdown,above,Mathf.Min(240,fittingRoom.rect.height*.45f));
            dropdown.Interactable=labels.Length>0;
            dropdown.UpdateValue(Mathf.Max(current,0),false);
            if(current<0 || labels.Length==0) dropdown.SetLabelText(title);
            string Caption(int index) => name=="Load preset" || (name=="Pose" && labels[index].Length>10)
                ? labels[index] : title+" / "+labels[index];
            if(current>=0 && current<labels.Length) dropdown.SetLabelText(Caption(current));
            dropdown.AddDisposable(dropdown.OnValueChanged.Subscribe(index=>{
                dropdown.SetLabelText(Caption(index));
                select(index);
            }));
            return dropdown;
        }

        static string OptionCaption(string option) => option switch
        {
            "Hideout" => Strings.Game("EWishlistGroup/Hideout", option),
            "Factory" => Strings.Game("FactoryEnvironmentUiType", option),
            "Woods" => Strings.Game("WoodEnvironmentUiType", option),
            "The Lab" => Strings.Game("LaboratoryEnvironmentUiType", option),
            _ => Strings.Get(option)
        };

        static void PositionDropdown(DropDownBox dropdown,bool above,float maxHeight)
        {
            var panel=dropdown.OpenPanel;
            panel.anchorMin=new Vector2(0,above ? 1 : 0);
            panel.anchorMax=new Vector2(1,above ? 1 : 0);
            panel.pivot=new Vector2(.5f,above ? 0 : 1);
            panel.anchoredPosition=new Vector2(0,above ? 1 : -1);
            ClosedPanelPosition(dropdown)=panel.anchoredPosition;
            dropdown._maxVisibleHeight=maxHeight;
        }

        bool DismissFittingDropdown()
        {
            foreach(var drop in new[]{backgroundChoice,poseChoice,presetChoice})
                if(drop && drop.CurrentState) { drop.ToggleMenu(false); return true; }
            return false;
        }
    }
}
