using System;
using System.Collections.Generic;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OutfitPresets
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
        RectTransform gearCheck;
        InputField nameField;
        Font font;
        bool saving;
        string message;
        PreviewCard hoverCard;

        sealed class PreviewCard
        {
            internal Outfit Outfit;
            internal RawImage Image;
            internal TextMeshProUGUI Placeholder;
            internal RectTransform Row, Caption;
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
            var nativeFont = nativePicker._currentValueText ? nativePicker._currentValueText.font : null;
            font = nativeFont && nativeFont.sourceFontFile ? nativeFont.sourceFontFile : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            root = Box(screen.transform, "Outfit presets", 0, 0, 0, 0);
            Stretch(root);
            BuildRow(screen, panel);
        }

        public void Close()
        {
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
            UpdateRow();
            UpdateClothingHover();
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
                    card.Placeholder.text = "Preview unavailable";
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
            saving = false;
            message = "";
            DrawPopup();
        }

        void ClosePopup()
        {
            CancelDelete();
            HideTip();
            Discard(blocker);
            blocker = surface = tip = viewport = null;
            status = null;
            gearCheck = null;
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
            var bounds = ManagerBounds();
            var width = bounds.width;
            var height = bounds.height;
            surface = Box(blocker, "Outfit manager", bounds.x, bounds.y, width, height);
            var template = ItemUiContext.Instance ? ItemUiContext.Instance._gridWindowTemplate : null;
            var presets = ItemUiContext.Instance ? ItemUiContext.Instance._magPresetWindow : null;
            var presetList = presets ? presets.transform.Find("Content/PresetListContainer/PresetList") : null;
            var nativeHeader = presetList ? presetList.Find("Caption Panel") : null;
            Skin(surface, ImageAt(presets ? presets.transform : null, "Background"), new Color32(19,19,19,255));

            if (presets) CopyDecoration(presets.transform,"Content/Border",surface);
            var header = Box(surface, "Title bar", 1, 1, width-2, 25);
            Skin(header, nativeHeader ? nativeHeader.GetComponent<Image>() : null, new Color32(25,27,27,255));
            header.gameObject.AddComponent<OutfitWindowDrag>().Bind(this, false);
            Flexible(header, width, height, wide:true);
            var caption = Label(header, "OUTFIT MANAGER", 10, 0, width - 68, 25, 17, Ink);
            var titleStyle = nativeHeader ? nativeHeader.GetComponentInChildren<TMP_Text>(true) : null;
            if (titleStyle) {
                caption.font = titleStyle.font;
                caption.fontSharedMaterial = titleStyle.fontSharedMaterial;
                caption.color = titleStyle.color;
                caption.fontStyle = titleStyle.fontStyle;
                caption.fontSizeMax = titleStyle.fontSize;
            }
            Flexible(caption.rectTransform, width, height, wide:true);
            var gear = MakeButton(surface, "", width - 122, 32, 114, 26, ToggleGear);
            Label(gear, "Show gear", 27, 0, 84, 26, 14, Ink);
            var checkbox = Box(gear, "Checkbox", 3, 2, 20, 21);
            var settingsToggle = Array.Find(Resources.FindObjectsOfTypeAll<Toggle>(), t => t.name == "VSync" && t.targetGraphic is Image && t.graphic is Image);
            Skin(checkbox,settingsToggle ? (Image)settingsToggle.targetGraphic : null,Panel);
            checkbox.GetComponent<Image>().raycastTarget = false;
            gearCheck = Box(checkbox,"Check",3,4,14,12);
            if (settingsToggle) Skin(gearCheck,(Image)settingsToggle.graphic,Ink);
            else CheckStroke(gearCheck,1,6,10,40);
            gearCheck.gameObject.SetActive(controller.ShowGear);
            Flexible(gear,width,height,right:true);
            RectTransform close;
            if (template && template._closeButton)
            {
                var button = Instantiate(template._closeButton, surface, false);
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(ClosePopup);
                button.gameObject.SetActive(true);
                close = (RectTransform)button.transform;
                Place(close, width-37, 1, 36, 25);
            }
            else close = MakeButton(surface, "×", width-37, 1, 36, 25, ClosePopup);
            Flexible(close,width,height,right:true);
            AddSizeSlider(width);
            float listTop = 71, listBottom = height - (saving ? 99 : 65);
            viewport = Box(surface, "Outfits viewport", 8, listTop, width - 16, listBottom - listTop);
            Flexible(viewport,width,height,wide:true,tall:true);
            Skin(viewport,ImageAt(presetList,"Scroll Area/ContentArea"),new Color32(13,13,14,255));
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
            foreach (var outfit in outfits)
            {
                var row = MakeButton(content, "", 0, 0, 120, 160, () => Equip(outfit));
                var card = MakePreview(row, outfit, 4, 3, 110, 126);
                var captionBar = Box(row,"Name plate",0,0,0,26);
                captionBar.anchorMin = Vector2.zero;
                captionBar.anchorMax = new Vector2(1,0);
                captionBar.pivot = Vector2.zero;
                Skin(captionBar,nativeHeader ? nativeHeader.GetComponent<Image>() : null,Panel);
                captionBar.GetComponent<Image>().raycastTarget=false;
                card.Row = row;
                card.Caption = Label(row, outfit.Name, 5, 130, 108, 26, 14, Ink, TextAnchor.MiddleCenter).rectTransform;
                AddCardActions(row,outfit);
                cards.Add(card);
            }
            ResizeGallery(Plugin.GallerySize.Value);
            if (outfits.Count == 0)
                Label(content, "No saved outfits yet.", 8, 0, available-16, 34, 14, Ink);
            int footerY = Mathf.RoundToInt(height - 36);
            var save = ActionButton(surface, "Save current outfit", 12, footerY, 190, 28, () => { saving = true; DrawPopup(); });
            Flexible(save,width,height,bottom:true);
            var create = ActionButton(surface, "Create new outfit", 207, footerY, Mathf.Min(185,width-237), 28, OpenFittingRoom);
            Flexible(create,width,height,bottom:true);
            status = Label(surface, message, 10, footerY - 27, width - 20, 25, 13, Ink);
            Flexible(status.rectTransform,width,height,wide:true,bottom:true);
            if (saving)
            {
                nameField = MakeInput(surface, 8, footerY-61, width-84, 30);
                Flexible((RectTransform)nameField.transform,width,height,wide:true,bottom:true);
                var confirm = ActionButton(surface, "Save", width-70, footerY-61, 62, 30, Save);
                Flexible(confirm,width,height,right:true,bottom:true);
                nameField.ActivateInputField();
            }
            var grip = Box(surface, "Resize outfit manager", width-22,height-22,22,22);
            Paint(grip, Color.clear);
            Label(grip,"◢",0,0,22,22,16,Accent,TextAnchor.MiddleCenter);
            Flexible(grip,width,height,right:true,bottom:true);
            grip.gameObject.AddComponent<OutfitWindowDrag>().Bind(this,true);
        }

        void AddSizeSlider(float width)
        {
            Label(surface, "Preview size", 12, 38, 96, 28, 14, Ink);
            var ctx = ItemUiContext.Instance;
            var template = ctx && ctx._infoWindowTemplate ? ctx._infoWindowTemplate.GetComponentInChildren<Slider>(true) : null;
            Slider slider;
            float sliderWidth = Mathf.Min(220,width-245);
            if (template)
            {
                slider = Instantiate(template,surface,false);
                slider.onValueChanged = new Slider.SliderEvent();
                slider.gameObject.SetActive(true);
                slider.enabled = true;
                slider.interactable = true;
                foreach (var track in new[]{slider.handleRect, slider.fillRect})
                    if (track) { track.parent.gameObject.SetActive(true); track.gameObject.SetActive(true); }
                if (slider.handleRect && slider.handleRect.TryGetComponent<Image>(out var knob))
                {
                    knob.color = Color.white;
                    slider.targetGraphic = knob;
                }
                Place((RectTransform)slider.transform,110,38,sliderWidth,23);
            }
            else
            {
                var control = Box(surface,"Preview size",110,38,sliderWidth,24);
                Paint(control,Color.clear);
                Paint(Box(control,"Track",0,10,sliderWidth,4),ButtonColor);
                var area = Box(control,"Handle area",5,2,sliderWidth-10,20);
                var handle = Box(area,"Handle",0,0,10,0);
                handle.pivot = Vector2.one*.5f;
                slider = control.gameObject.AddComponent<Slider>();
                slider.targetGraphic = Paint(handle,Accent);
                slider.handleRect = handle;
            }
            slider.minValue = 1;
            slider.maxValue = 5;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(Plugin.GallerySize.Value);
            slider.onValueChanged.AddListener(value =>
            {
                Plugin.GallerySize.Value = Mathf.RoundToInt(value);
                ResizeGallery(Plugin.GallerySize.Value);
            });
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
                card.Row.anchoredPosition = new Vector2(i % columns * cell, -(i / columns) * stride);
                card.Row.sizeDelta = new Vector2(cell - 2, stride - 2);
                var frame = (RectTransform)card.Image.transform.parent;
                frame.sizeDelta = new Vector2(cell - 10, pictureHeight);
                Stretch(card.Placeholder.rectTransform);
                card.Caption.anchoredPosition = new Vector2(5, 30 - stride);
                card.Caption.sizeDelta = new Vector2(cell - 12, 26);
            }
        }

        void ToggleGear()
        {
            controller.ShowGear = !controller.ShowGear;
            gearCheck.gameObject.SetActive(controller.ShowGear);
            foreach (var card in cards) ResetImage(card);
            if (hoverCard != null) ResetImage(hoverCard);
        }

        static void CheckStroke(RectTransform parent, float x, float y, float length, float degrees)
        {
            var stroke = Box(parent, "Check stroke", x, y, length, 2);
            stroke.localRotation = Quaternion.Euler(0, 0, degrees);
            Paint(stroke, Ink).raycastTarget = false;
        }

        static void ResetImage(PreviewCard card)
        {
            card.Image.texture = null;
            card.Image.color = Color.clear;
            card.Placeholder.text = "Loading preview…";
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
            var placeholder = Label(frame, "Loading preview…", 0, 0, w, h, 12, Accent, TextAnchor.MiddleCenter);
            return new PreviewCard { Image = raw, Outfit = outfit, Placeholder = placeholder };
        }

        void Save()
        {
            string error = controller.Save(nameField.text);
            if (error != null) { status.text = error; return; }
            saving = false;
            message = "Outfit saved.";
            RefreshChoices();
            DrawPopup();
        }

        void Equip(Outfit outfit)
        {
            string error = controller.Equip(outfit);
            if (error == null)
            {
                currentName.text = outfit.Name;
                ClosePopup();
            }
            else
            {
                message = error;
                DrawPopup();
            }
        }

        InputField MakeInput(RectTransform parent, float x,float y,float width,float height, string placeholder = "Outfit name", bool inset = false)
        {
            var box = Box(parent, placeholder, x,y,width,height);
            if (inset)
            {
                Paint(box,new Color32(15,18,18,245));
                Paint(Box(box,"Baseline",0,height-1,width,1),new Color32(107,108,96,255)).raycastTarget=false;
            }
            else
            {
                Skin(box,nativePicker._background,new Color32(35,36,34,245));
                CopyDecoration(nativePicker.transform,"Border",box);
            }
            var image = box.GetComponent<Image>();
            var input = box.gameObject.AddComponent<InputField>();
            input.targetGraphic = image;
            input.textComponent = InputLabel(box, "", 6, 0, width-12, height, 14, Ink);
            input.placeholder = InputLabel(box, placeholder, 6, 0, width-12, height, 14, Accent);
            input.characterLimit = 48;
            return input;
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

        Text InputLabel(RectTransform parent,string caption,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var box = Box(parent,"Label",x,y,w,h);
            var label = box.gameObject.AddComponent<Text>();
            label.raycastTarget = false;
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = size;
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
