using System;
using System.Collections.Generic;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed class OutfitHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action Enter, Exit;
        public void OnPointerEnter(PointerEventData data) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData data) => Exit?.Invoke();
    }

    internal sealed partial class OutfitPicker : MonoBehaviour
    {
        static readonly Color Panel = new Color32(27, 29, 27, 255);
        static readonly Color ButtonColor = new Color32(62, 64, 58, 255);
        static readonly Color Ink = new Color32(223, 221, 205, 255);
        static readonly Color Accent = new Color32(186, 172, 138, 255);
        readonly Vector3[] corners = new Vector3[4];
        readonly List<PreviewCard> cards = new List<PreviewCard>();
        OutfitController controller;
        OutfitPreview preview;
        RectTransform root, anchor, lowerAnchor, trigger, blocker, surface, tip, viewport;
        TextMeshProUGUI status;
        DropDownBox nativePicker;
        TMP_InputField nameField;
        Material cardIconMaterial;
        bool saving;
        string message;
        PreviewCard hoverCard;

        sealed class PreviewCard
        {
            internal Outfit Outfit;
            internal RawImage Image;
            internal TextMeshProUGUI Placeholder;
            internal RectTransform Row;
        }

        public void Bind(OverallScreen screen, OutfitController controller, OutfitPreview preview)
        {
            Close();
            var panel = screen.PlayerModelWithStatsWindow._clothingPanel;
            if (!panel) return;
            nativePicker = panel._upperButtonDropDown;
            anchor = nativePicker.transform as RectTransform;
            lowerAnchor = panel._lowerButtonDropDown.transform as RectTransform;
            this.controller = controller;
            this.preview = preview;
            root = Box(screen.transform, "Outfit Manager", 0, 0, 0, 0);
            Stretch(root);
            BuildRow(screen, panel);
        }

        public void Close()
        {
            if (activeRack == this) activeRack = null;
            CloseFittingRoom();
            ClearClothingHover();
            ClosePopup();
            ReleaseRow();
            Discard(root);
            root = anchor = lowerAnchor = trigger = null;
        }

        void LateUpdate()
        {
            if (fittingRoom)
            {
                if (loadingPreview && loadingPreview.enabled && !studio.IsLoading)
                    loadingPreview.enabled = false;
                return;
            }
            if (preview && preview.RefreshLighting()) ResetCardImages();
            UpdateRow();
            UpdateClothingHover(Input.mousePosition);
            if (hoverCard != null) Refresh(hoverCard);
            if (!surface) return;
            foreach (var card in cards)
                if (!card.Image.texture && viewport && viewport.rect.Overlaps(RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, card.Image.rectTransform).ToRect()))
                    Refresh(card);
        }

        void Refresh(PreviewCard card)
        {
            if (card.Image.texture) return;
            var texture = preview.Get(card.Outfit.Top, card.Outfit.Bottom, controller.ShowGear);
            if (!texture)
            {
                if (preview.Failed(card.Outfit.Top, card.Outfit.Bottom, controller.ShowGear))
                    card.Placeholder.text = Strings.Get("Preview unavailable");
                return;
            }
            card.Image.texture = texture;
            card.Image.color = Color.white;
            card.Placeholder.enabled = false;
            var fit = card.Image.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = (float)texture.width / Mathf.Max(1, texture.height);
        }

        void OpenManager()
        {
            ClearChoices();
            if (rack != null) activeRack = this;
            saving = false;
            message = "";
            DrawPopup();
        }

        void ClosePopup()
        {
            CloseCardMenu();
            CancelPrompt();
            HideTip();
            Discard(blocker);
            if (cardIconMaterial) Destroy(cardIconMaterial);
            cardIconMaterial=null;
            blocker = surface = tip = viewport = null;
            status = null;
            nameField = null;
            hoverCard = null;
            cards.Clear();
        }

        static void Discard(RectTransform item)
        {
            if (!item) return;
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        void DrawPopup()
        {
            ClosePopup();
            blocker = Box(root, "Dismiss outfits", 0, 0, 0, 0);
            Stretch(blocker);
            if (rack != null) Paint(blocker, new Color32(0, 0, 0, 105));
            var bounds = ManagerBounds();
            var width = bounds.width;
            var height = bounds.height;
            surface = Box(blocker, "Outfit manager", bounds.x, bounds.y, width, height);
            var context = ItemUiContext.Instance;
            var presets = context._magPresetWindow;
            var presetList = presets._presetsList.transform;
            var source = presets._presetsList._presetViewTemplate;
            // The native icon textures contain gray ink. Brighten the ink while retaining its alpha.
            cardIconMaterial=new Material(source._deleteButton.targetGraphic.material);
            cardIconMaterial.SetColor("_Color",new Color(3,3,3,1));
            CopyDecoration(context._gridWindowTemplate.transform,"Shadow",surface);
            var body = Box(surface,"Window background",0,0,0,0);
            Stretch(body);
            Paint(body,new Color32(25,26,25,255));
            var header = (RectTransform)Instantiate(presetList.Find("Caption Panel"),surface,false);
            header.name="Title bar";
            Place(header,1,1,width-2,31);
            header.GetComponent<Image>().raycastTarget=true;
            header.gameObject.AddComponent<OutfitWindowDrag>().Bind(this,false);
            Flexible(header,width,height,wide:true);
            var caption=header.GetComponentInChildren<TMP_Text>(true);
            var title = Strings.Get("Outfit manager");
            if (rack != null) title += "  /  " + GetComponent<EFT.Hideout.MannequinVisualSwitcher>()._title.text;
            SetNativeCaption(caption,title.ToUpperInvariant());
            caption.alignment=TextAlignmentOptions.MidlineLeft;
            caption.fontSize=19;
            Place(caption.rectTransform,10,0,width-58,31);
            Flexible(caption.rectTransform,width-2,31,wide:true);
            var gear=(RectTransform)NativeToggle(surface,116,controller.ShowGear,ToggleGear).transform;
            Place(gear,width-128,39,116,26);
            Flexible(gear,width,height,right:true);
            var button=Instantiate(context._gridWindowTemplate._closeButton,surface,false);
            button.onClick=new Button.ButtonClickedEvent();
            button.onClick.AddListener(ClosePopup);
            button.gameObject.SetActive(true);
            var close=(RectTransform)button.transform;
            Place(close,width-37,1,36,31);
            Flexible(close,width,height,right:true);
            AddSizeSlider(width);
            float listTop = 75, listBottom = height - (saving ? 112 : 76);
            viewport = Box(surface, "Outfits viewport", 8, listTop, width - 16, listBottom - listTop);
            Flexible(viewport,width,height,wide:true,tall:true);
            Paint(viewport,new Color32(16,17,16,255));
            var separator = Box(surface,"Gallery separator",8,listTop-2,width-16,1);
            Skin(separator,ImageAt(presetList,"Separator"),Accent);
            Flexible(separator,width,height,wide:true);
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = viewport.gameObject.AddComponent<ScrollRect>();
            list.viewport = viewport;
            list.horizontal = false;
            list.movementType = ScrollRect.MovementType.Clamped;
            list.scrollSensitivity = 34;
            float available = width - 16;
            var outfits = controller.Outfits;
            var content = Box(viewport, "Outfit entries", 0, 0, available, viewport.rect.height);
            list.content = content;
            for (int i=0; i<outfits.Count; ++i)
            {
                int index = i;
                var outfit = outfits[index];
                var row = MakeButton(content, "", 0, 0, 120, 160, () => Equip(index));
                row.name=outfit.Name;
                var tile=row.GetComponent<Image>();
                tile.sprite=null;
                tile.color=new Color32(33,36,36,255);
                var card = MakePreview(row, outfit, 1, 1, 118, 126);
                var captionBar = Box(row,"Name plate",0,0,0,26);
                captionBar.anchorMin = Vector2.zero;
                captionBar.anchorMax = new Vector2(1,0);
                captionBar.pivot = Vector2.zero;
                Skin(captionBar,source._selectedBackground.GetComponent<Image>(),Panel);
                captionBar.GetComponent<Image>().raycastTarget=false;
                card.Row = row;
                var name=Instantiate(source._buildName,captionBar,false);
                SetNativeCaption(name,outfit.Name);
                name.raycastTarget=false;
                name.alignment=TextAlignmentOptions.MidlineLeft;
                name.fontSize=16;
                name.enableWordWrapping=false;
                name.overflowMode=TextOverflowModes.Ellipsis;
                Stretch(name.rectTransform);
                name.rectTransform.offsetMin=new Vector2(8,0);
                name.rectTransform.offsetMax=new Vector2(-5,0);
                CopyDecoration(source.transform,"BGBorder",row);
                AddCardActions(row,outfit);
                cards.Add(card);
            }
            ResizeGallery(Plugin.GallerySize.Value);
            if (outfits.Count == 0)
                Label(content, Strings.Get("No saved outfits yet."), 8, 0, available-16, 34, 14, Ink);
            float footerY=height-40;
            var footerLine=Box(surface,"Footer separator",8,listBottom+3,width-16,1);
            Skin(footerLine,ImageAt(presetList,"Separator"),Accent);
            Flexible(footerLine,width,height,wide:true,bottom:true);
            var command=context._editBuildNameWindow._saveButtonSpawner;
            RectTransform Command(string title,float x,float y,float w,Action action)
            {
                var rect=(RectTransform)FittingCommand(command,surface,title,x,y,w,30,action).transform;
                CopyDecoration(source.transform,"BGBorder",rect);
                return rect;
            }
            var save=Command(Strings.Get("Save current outfit"),10,footerY,174,()=>{ saving=true; DrawPopup(); });
            Flexible(save,width,height,bottom:true);
            var create=Command(Strings.Get("Create new outfit"),192,footerY,168,OpenFittingRoom);
            Flexible(create,width,height,bottom:true);
            string count=Strings.Format("Saved outfits: {0}", outfits.Count);
            status = Label(surface, string.IsNullOrEmpty(message) ? count : message, 12, footerY - 28, width - 24, 23, 14, Ink);
            Flexible(status.rectTransform,width,height,wide:true,bottom:true);
            if (saving)
            {
                nameField = NativeTextInput(surface,Strings.Get("Outfit name"),10,footerY-64,width-92,31);
                Flexible((RectTransform)nameField.transform,width,height,wide:true,bottom:true);
                var confirm=Command(Strings.Game("UI/MagPreset/Save", "Save"),width-76,footerY-64,66,Save);
                Flexible(confirm,width,height,right:true,bottom:true);
                nameField.ActivateInputField();
            }
            CopyDecoration(presets.transform,"Content/Border",surface);
            var grip = Box(surface, "Resize outfit manager", width-22,height-22,22,22);
            Paint(grip, Color.clear);
            for(int i=0;i<3;i++)
            {
                var mark=Box(grip,"Grip",4+i*5,18,15-i*4,1);
                mark.localRotation=Quaternion.Euler(0,0,45);
                Paint(mark,Accent).raycastTarget=false;
            }
            Flexible(grip,width,height,right:true,bottom:true);
            grip.gameObject.AddComponent<OutfitWindowDrag>().Bind(this,true);
        }

        void AddSizeSlider(float width)
        {
            Label(surface, Strings.Get("Preview size"), 12, 38, 96, 28, 14, Ink);
            AddNumberSlider(surface,"Preview size",110,42,Mathf.Min(120,width-275),29,1,5,Plugin.GallerySize.Value,value =>
            {
                Plugin.GallerySize.Value = value;
                ResizeGallery(value);
            });
        }

        void AddNumberSlider(RectTransform parent,string name,float x,float y,float width,float inputWidth,
            int min,int max,int current,Action<int> changed)
        {
            var template=Array.Find(Resources.FindObjectsOfTypeAll<NumberSlider>(),s=>s.name=="Mouse Sensitivity");
            var control=Instantiate(template,parent,false);
            control.name=name;
            Place((RectTransform)control.transform,x,y,width,20);
            // The stock slider includes a numeric field anchored outside the end of its track.
            Place((RectTransform)control._valueInput.transform,control.RectTransform.rect.width+6,-3,inputWidth,26);
            control.gameObject.SetActive(true);
            control.Show(min,max,"0");
            control._slider.wholeNumbers=true;
            control.SetCurrentValue(current);
            var knob=control._slider.handleRect;
            Stretch((RectTransform)knob.parent);
            knob.anchoredPosition=new Vector2(knob.anchoredPosition.x,0);
            knob.sizeDelta=new Vector2(knob.sizeDelta.x,-2);
            control.Bind(value => changed(Mathf.RoundToInt(value)));
        }

        void ResizeGallery(int size)
        {
            var scroll = viewport.GetComponent<ScrollRect>();
            float pictureHeight = Mathf.Lerp(96, 312, (size - 1) / 4f);
            float width = viewport.rect.width;
            int columns = Mathf.Max(1, Mathf.FloorToInt(width / (pictureHeight * .7f + 10)));
            float cell = width / columns;
            float stride = pictureHeight + 34;
            int rows = (cards.Count + columns - 1) / columns;
            scroll.content.sizeDelta = new Vector2(width, Mathf.Max(viewport.rect.height, rows * stride));
            scroll.StopMovement();
            var pos = scroll.content.anchoredPosition;
            pos.y = Mathf.Clamp(pos.y, 0, scroll.content.sizeDelta.y - viewport.rect.height);
            scroll.content.anchoredPosition = pos;
            for (int i = 0; i < cards.Count; ++i)
            {
                var card = cards[i];
                card.Row.anchoredPosition = new Vector2(i % columns * cell+4, -(i / columns) * stride-4);
                card.Row.sizeDelta = new Vector2(cell - 8, stride - 8);
                var frame = (RectTransform)card.Image.transform.parent;
                frame.sizeDelta = new Vector2(cell - 10, pictureHeight-1);
                Stretch(card.Placeholder.rectTransform);
            }
        }

        void ToggleGear(bool selected)
        {
            controller.ShowGear = selected;
            ResetCardImages();
        }

        void ResetCardImages()
        {
            foreach (var card in cards) ResetImage(card);
            if (hoverCard != null) ResetImage(hoverCard);
        }

        static void ResetImage(PreviewCard card)
        {
            card.Image.texture = null;
            card.Image.color = Color.clear;
            card.Placeholder.text = Strings.Get("Loading preview…");
            card.Placeholder.enabled = true;
        }

        void ShowTip(Outfit outfit, RectTransform row)
        {
            HideTip();
            float width = 180, height = 250;
            row.GetWorldCorners(corners);
            var pos = root.InverseTransformPoint(corners[1]);
            float sx = root.InverseTransformPoint(corners[1]).x - root.rect.xMin;
            float x = root.InverseTransformPoint(corners[2]).x - root.rect.xMin + 4;
            if (x + width > root.rect.width) x = sx - width - 4;
            float y = Mathf.Clamp(root.rect.yMax - pos.y, 4, root.rect.height-height-4);
            tip = Box(root, "Outfit preview", Mathf.Max(0,x), y, width, height);
            Paint(tip, Panel).raycastTarget = false;
            hoverCard = MakePreview(tip, outfit, 3, 3, width-6, height-33);
            Label(tip, outfit.Name, 4, height-29, width-8, 26, 14, Ink, TextAnchor.MiddleCenter);
        }

        void HideTip()
        {
            Discard(tip);
            tip = null;
            hoverCard = null;
        }

        PreviewCard MakePreview(RectTransform parent, Outfit outfit, float x, float y, float w, float h)
        {
            var frame = Box(parent, "Thumbnail", x, y, w, h);
            var holder = Box(frame, "Image", 0, 0, w, h);
            holder.pivot = new Vector2(.5f,.5f);
            var raw = holder.gameObject.AddComponent<RawImage>();
            raw.color = Color.clear;
            raw.raycastTarget = false;
            var fit = holder.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = .7f;
            var placeholder = Label(frame, Strings.Get("Loading preview…"), 0, 0, w, h, 12, Accent, TextAnchor.MiddleCenter);
            return new PreviewCard { Image = raw, Outfit = outfit, Placeholder = placeholder };
        }

        void Save()
        {
            string error = controller.Save(nameField.text);
            if (error != null)
            {
                status.text = error;
                EFT.Communications.NotificationManager.DisplayWarningNotification(error);
                nameField.Select();
                nameField.ActivateInputField();
                return;
            }
            saving = false;
            message = Strings.Get("Outfit saved.");
            RefreshChoices();
            DrawPopup();
        }

        void Equip(int index)
        {
            if (index < 0 || index >= controller.Outfits.Count) return;
            string error = controller.Equip(controller.Outfits[index]);
            if (error == null)
            {
                lastTop = nativePicker.CurrentIndex;
                lastBottom = lowerPicker.CurrentIndex;
                outfitDropdown.UpdateValue(index,false);
                ClosePopup();
            }
            else
            {
                ClearChoices();
                SyncLabel();
                message = error;
                DrawPopup();
            }
        }

        RectTransform MakeButton(RectTransform parent, string caption, float x,float y,float w,float h, Action action)
        {
            var box = Box(parent, caption.Length == 0 ? "Outfit control" : caption, x,y,w,h);
            var template = nativePicker._background;
            var image = Paint(box, template ? template.color : ButtonColor);
            if (template)
            {
                image.sprite = template.sprite;
                image.type = template.type;
                image.pixelsPerUnitMultiplier = template.pixelsPerUnitMultiplier;
            }
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.32f,1.29f,1.18f,1);
            colors.pressedColor = new Color(.79f,.79f,.75f,1);
            button.colors = nativePicker._button ? nativePicker._button.colors : colors;
            button.onClick.AddListener(() => action());
            if (caption.Length > 0) Label(box, caption, 4, 0, w-8,h, 14, Ink, TextAnchor.MiddleCenter);
            return box;
        }

        TextMeshProUGUI Label(RectTransform parent, string caption, float x, float y, float w, float h,
            int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var box = Box(parent, "Label", x, y, w, h);
            var label = box.gameObject.AddComponent<TextMeshProUGUI>();
            var source = nativePicker._currentValueText;
            if (source && source.font)
            {
                label.font = source.font;
                label.fontSharedMaterial = source.fontSharedMaterial;
            }
            label.raycastTarget = false;
            label.richText = false;
            label.alignment = align == TextAnchor.MiddleCenter ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = size;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.color = color;
            label.text = caption;
            return label;
        }

        static RectTransform Box(Transform parent,string title,float x,float y,float w,float h)
        {
            var box = (RectTransform)new GameObject(title, typeof(RectTransform)).transform;
            box.SetParent(parent,false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0,1);
            box.anchoredPosition = new Vector2(x,-y);
            box.sizeDelta = new Vector2(w,h);
            return box;
        }

        static Image Paint(RectTransform box, Color color)
        {
            var image = box.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        static void Stretch(RectTransform box)
        {
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.one;
            box.offsetMin = box.offsetMax = Vector2.zero;
        }
    }

    internal static class OutfitBounds
    {
        internal static Rect ToRect(this Bounds bounds) => Rect.MinMaxRect(bounds.min.x,bounds.min.y,bounds.max.x,bounds.max.y);
    }
}
