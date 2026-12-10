using System;
using TMPro;
using EFT.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OutfitPresets
{
    internal sealed partial class OutfitPicker
    {
        DropDownBox lowerPicker;
        RectTransform clothingRow, wttRow, wttControl, managerButton, outfitButton, rowIcon, menuLayer;
        TextMeshProUGUI currentName;
        OverallScreen overall;
        int lastTop, lastBottom;
        float nextRowLookup;
        Rect managerRect;

        void BuildRow(OverallScreen screen, InventoryClothingSelectionPanel panel)
        {
            overall = screen;
            clothingRow = (RectTransform)panel.transform;
            lowerPicker = panel._lowerButtonDropDown;
            trigger = Box(root, "Outfit row", 0, 0, 1, 1);
            Skin(trigger, clothingRow.GetComponent<Image>(), new Color32(0,0,0,150));
            trigger.GetComponent<Image>().raycastTarget = false;
            rowIcon = Box(trigger, "Outfit icon", 0, 0, 1, 1);
            var icon = anchor.parent.Find("Icon").GetComponent<Image>();
            Skin(rowIcon, icon, Color.white);
            rowIcon.GetComponent<Image>().raycastTarget = false;
            outfitButton = SelectorFace(nativePicker, "Outfits", ToggleChoices, true, out currentName);
            managerButton = SelectorFace(lowerPicker, "Outfit manager", OpenManager, false, out _);
            RefreshChoices();
            nextRowLookup = 0;
            UpdateRow();
        }

        void RefreshChoices() => SyncLabel();

        void SyncLabel()
        {
            lastTop = nativePicker.CurrentIndex;
            lastBottom = lowerPicker.CurrentIndex;
            currentName.text = "Outfits";
            try
            {
                Clothing.Current(overall, out var top, out var bottom);
                foreach (var outfit in controller.Outfits)
                    if (outfit.Top == top && outfit.Bottom == bottom) { currentName.text = outfit.Name; break; }
            }
            catch (InvalidOperationException) { }
        }

        Rect InRoot(RectTransform source)
        {
            source.GetWorldCorners(corners);
            var lo = root.InverseTransformPoint(corners[0]);
            var hi = root.InverseTransformPoint(corners[2]);
            return new Rect(lo.x-root.rect.xMin,root.rect.yMax-hi.y,hi.x-lo.x,hi.y-lo.y);
        }

        void UpdateRow()
        {
            if (!root || !anchor || !trigger) return;
            bool visible = anchor.gameObject.activeInHierarchy;
            if (trigger.gameObject.activeSelf != visible) trigger.gameObject.SetActive(visible);
            if (!visible) { ClearChoices(); if (blocker) ClosePopup(); return; }
            if (!wttControl && Time.unscaledTime >= nextRowLookup)
            {
                wttRow = overall.transform.Find("LeftSide/NewHeadVoiceCustomizationDrawers") as RectTransform;
                var head = wttRow ? wttRow.GetComponentInChildren<DropDownBox>(true) : null;
                wttControl = head ? (RectTransform)head.transform : null;
                nextRowLookup = Time.unscaledTime + .25f;
            }
            var upper = InRoot(anchor);
            var lower = InRoot(lowerAnchor);
            var panel = InRoot(clothingRow);
            // Repeat the actual Clothing -> WTT displacement in the same canvas space.
            float pitch = wttControl && wttControl.gameObject.activeInHierarchy
                ? InRoot(wttControl).center.y - upper.center.y : 0;
            float dy = pitch > 0 ? 2 * pitch : panel.height + 4;
            Place(trigger, panel.x, panel.y + dy, panel.width, panel.height);
            Place(outfitButton, upper.x-panel.x, upper.y-panel.y, upper.width, upper.height);
            Place(managerButton, lower.x-panel.x, lower.y-panel.y, lower.width, lower.height);
            var iconRect = InRoot((RectTransform)nativePicker.transform.parent.Find("Icon"));
            Place(rowIcon,iconRect.x-panel.x,iconRect.y-panel.y,iconRect.width,iconRect.height);
            if (nativePicker.CurrentIndex != lastTop || lowerPicker.CurrentIndex != lastBottom) SyncLabel();
        }

        void ToggleChoices()
        {
            if (menuLayer) { ClearChoices(); return; }
            ClosePopup();
            var rect = InRoot(outfitButton);
            const float rowHeight = 30;
            float availableAbove = rect.y - 6;
            float availableBelow = root.rect.height - rect.yMax - 6;
            bool above = availableAbove >= rowHeight*2 || availableAbove >= availableBelow;
            int count = controller.Outfits.Count;
            float height = Mathf.Min((Mathf.Max(1,count)*rowHeight)+4, rowHeight*8+4,
                Mathf.Max(1,above ? availableAbove : availableBelow));
            menuLayer = Box(root,"Dismiss preset list",0,0,0,0);
            Stretch(menuLayer);
            Paint(menuLayer,Color.clear);
            menuLayer.gameObject.AddComponent<Button>().onClick.AddListener(ClearChoices);
            var list = Box(menuLayer,"Saved outfits",rect.x,above ? rect.y-height-2 : rect.yMax+2,rect.width,height);
            Paint(list,new Color32(28,30,27,255));
            list.gameObject.AddComponent<RectMask2D>();
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = rowHeight;
            var entries = Box(list,"Preset choices",0,0,rect.width,Mathf.Max(height,count*rowHeight+4));
            scroll.content = entries;
            if (count == 0) Label(entries,"No saved outfits",6,2,rect.width-12,rowHeight,14,Ink);
            for (int i=0; i<count; ++i)
            {
                var outfit = controller.Outfits[i];
                var row = ActionButton(entries,outfit.Name,2,2+i*rowHeight,rect.width-4,rowHeight-1,
                    () => { ClearChoices(); Equip(outfit); });
                var hover = row.gameObject.AddComponent<OutfitHover>();
                hover.Enter = () => ShowTip(outfit,row);
                hover.Exit = HideTip;
            }
        }

        void ClearChoices()
        {
            if (!menuLayer) return;
            HideTip();
            Discard(menuLayer);
            menuLayer = null;
        }

        void ReleaseRow()
        {
            ClearChoices();
            wttControl = wttRow = null;
        }

        RectTransform ActionButton(RectTransform parent,string title,float x,float y,float w,float h,Action action,bool commandStyle=false)
        {
            var ctx = ItemUiContext.Instance;
            if ((parent == surface || commandStyle) && ctx && ctx._messageWindow)
            {
                var template = ctx._messageWindow.GetComponentInChildren<DefaultUIButton>(true);
                if (template)
                {
                    var command = Instantiate(template,parent,false);
                    command.name = title;
                    command.OnClick.RemoveAllListeners();
                    command.OnClick.AddListener(() => action());
                    command.SetRawText(title,16);
                    command.gameObject.SetActive(true);
                    var rect = (RectTransform)command.transform;
                    Place(rect,x,y,w,h);
                    return rect;
                }
            }
            var entry = Instantiate(nativePicker._elementTemplate,parent,false);
            entry.name = title;
            entry.onClick = new Button.ButtonClickedEvent();
            entry.onClick.AddListener(() => action());
            var label = entry.GetComponentInChildren<TMP_Text>(true);
            label.richText = false;
            label.text = title;
            var row = (RectTransform)entry.transform;
            Place(row,x,y,w,h);
            entry.gameObject.SetActive(true);
            return row;
        }

        // Copy only the visuals. The original controls keep all their selection callbacks.
        RectTransform SelectorFace(DropDownBox source, string title, Action click, bool arrow, out TextMeshProUGUI label)
        {
            var face = Box(trigger,title,0,0,1,1);
            var backdrop = Paint(face,Color.clear);
            var button = face.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => click());
            Image background = null;
            foreach (RectTransform layer in source.transform)
            {
                if (layer == source._currentValueText.transform || layer == source.OpenPanel ||
                    layer == source._elementTemplate.transform || layer == source._button.transform) continue;
                var image = layer.GetComponent<Image>();
                if (!image || !layer.gameObject.activeSelf) continue;
                var copy = Instantiate(image,face,false);
                copy.name = image.name;
                copy.gameObject.SetActive(true);
                copy.raycastTarget = false;
                if (image == source._background) background = copy;
            }
            button.targetGraphic = background ? background : backdrop;
            if (source._button) button.colors = source._button.colors;
            label = Instantiate(source._currentValueText,face,false);
            label.richText = false;
            label.raycastTarget = false;
            label.text = title;
            if (arrow)
            {
                var arrowView = Instantiate(source._button,face,false);
                arrowView.enabled = false;
                foreach (var graphic in arrowView.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                // Both states are serialized in the native control; we only need the upward arrow.
                var opened = arrowView.transform.Find(source._buttonOpen.name);
                var closed = arrowView.transform.Find(source._buttonClosed.name);
                if (opened) opened.gameObject.SetActive(true);
                if (closed) closed.gameObject.SetActive(false);
            }
            else
            {
                Stretch(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(5,0);
                label.rectTransform.offsetMax = new Vector2(-5,0);
                label.alignment = TextAlignmentOptions.Center;
            }
            return face;
        }

        static Image ImageAt(Transform parent,string path)
        {
            var target = parent ? parent.Find(path) : null;
            return target ? target.GetComponent<Image>() : null;
        }

        static void CopyDecoration(Transform template,string path,RectTransform parent)
        {
            var source = ImageAt(template,path);
            if (!source) return;
            var copy = Instantiate(source,parent,false);
            copy.name = source.name;
            copy.gameObject.SetActive(true);
            copy.raycastTarget = false;
        }

        static void Skin(RectTransform rect, Image source, Color fallback)
        {
            var image = Paint(rect,source ? source.color : fallback);
            if (!source) return;
            image.sprite = source.sprite;
            image.type = source.type;
            image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        }

        static void Place(RectTransform target,float x,float y,float w,float h)
        {
            target.anchorMin = target.anchorMax = target.pivot = new Vector2(0,1);
            target.anchoredPosition = new Vector2(x,-y);
            target.sizeDelta = new Vector2(w,h);
        }

        static void Flexible(RectTransform rect,float w,float h,bool right=false,bool bottom=false,bool wide=false,bool tall=false)
        {
            var position = rect.anchoredPosition;
            var size = rect.sizeDelta;
            rect.anchorMin = new Vector2(right ? 1 : 0, bottom || tall ? 0 : 1);
            rect.anchorMax = new Vector2(right || wide ? 1 : 0,bottom ? 0 : 1);
            rect.sizeDelta = size - new Vector2(wide ? w : 0,tall ? h : 0);
            rect.anchoredPosition = position + new Vector2(right ? -w : 0,bottom ? h : 0);
        }

        Rect ManagerBounds()
        {
            var space = root.rect.size;
            if (managerRect.width == 0)
                managerRect = new Rect((space.x-750)/2,(space.y-536)/2,750,536);
            float w = Mathf.Max(1,space.x-8), h = Mathf.Max(1,space.y-8);
            managerRect.width = Mathf.Clamp(managerRect.width,Mathf.Min(400,w),w);
            managerRect.height = Mathf.Clamp(managerRect.height,Mathf.Min(290,h),h);
            managerRect.x = Mathf.Clamp(managerRect.x,4,space.x-managerRect.width-4);
            managerRect.y = Mathf.Clamp(managerRect.y,4,space.y-managerRect.height-4);
            return managerRect;
        }

        internal void DragWindow(Vector2 delta,bool resize)
        {
            if (!surface) return;
            if (resize)
            {
                managerRect.width = Mathf.Min(managerRect.width+delta.x, root.rect.width-managerRect.x-4);
                managerRect.height = Mathf.Min(managerRect.height-delta.y,root.rect.height-managerRect.y-4);
            }
            else managerRect.position += new Vector2(delta.x,-delta.y);
            var rect = ManagerBounds();
            Place(surface,rect.x,rect.y,rect.width,rect.height);
            if (resize) ResizeGallery(Plugin.GallerySize.Value);
        }
    }

    internal sealed class OutfitWindowDrag : MonoBehaviour, IDragHandler
    {
        OutfitPicker picker;
        bool resize;
        public void Bind(OutfitPicker owner,bool corner) { picker=owner; resize=corner; }
        public void OnDrag(PointerEventData e)
        {
            var root = (RectTransform)picker.transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root,e.position,e.pressEventCamera,out var current)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(root,e.position-e.delta,e.pressEventCamera,out var previous))
                picker.DragWindow(current-previous,resize);
        }
    }
}
