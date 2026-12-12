using System;
using System.Linq;
using TMPro;
using EFT.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed partial class OutfitPicker
    {
        const int MaxVisiblePresets = 6;
        DropDownBox lowerPicker, outfitDropdown;
        RectTransform fittingShortcut, clothingRow, wttRow, wttControl, managerButton, outfitButton, rowIcon;
        OverallScreen overall;
        Transform backportUpperCell;
        Action unsubscribeLocale;
        int lastTop, lastBottom;
        float nextRowLookup, outfitListHeight;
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
            fittingShortcut = SelectorButton(root, lowerPicker, "Fitting room", OpenFittingShortcut);
            BuildPresetControls();
            nextRowLookup = 0;
            UpdateRow();
        }

        void OpenFittingShortcut()
        {
            ClearChoices();
            ClearClothingHover();
            if (blocker) ClosePopup();
            if (rack != null) activeRack = this;
            OpenFittingRoom();
        }

        void BuildPresetControls()
        {
            outfitDropdown = Instantiate(nativePicker,trigger,false);
            outfitDropdown.name = "Outfits";
            outfitButton = (RectTransform)outfitDropdown.transform;
            outfitDropdown._currentValueText.richText = false;
            // Some EFT dropdowns reference a shared row prefab. Preset names must be literal.
            if (outfitDropdown._elementTemplate == nativePicker._elementTemplate)
                outfitDropdown._elementTemplate = Instantiate(nativePicker._elementTemplate,outfitButton,false);
            outfitDropdown._elementTemplate.gameObject.SetActive(false);
            outfitDropdown._elementTemplate.GetComponentInChildren<TMP_Text>(true).richText = false;
            var layout = outfitDropdown.ElementsContainer.GetComponent<VerticalLayoutGroup>();
            float rowHeight = ((RectTransform)outfitDropdown._elementTemplate.transform).rect.height;
            outfitListHeight = layout.padding.vertical + MaxVisiblePresets*rowHeight + (MaxVisiblePresets-1)*layout.spacing;
            // The clothing prefab puts the masked scroll area in front of the scrollbar.
            // Keep its handle above the rows so it also receives drag events.
            outfitDropdown._scrollBar.SetAsLastSibling();
            var wheel = outfitDropdown._scrollBar.gameObject.AddComponent<OutfitScrollbarWheel>();
            wheel.List = outfitDropdown.OpenPanel.GetComponentInChildren<ScrollRect>(true);
            outfitDropdown.gameObject.SetActive(true);
            managerButton = SelectorButton(trigger, lowerPicker, "Outfit manager", OpenManager);
            RefreshChoices();
            var culture = EFT.LocalizationManager.Instance.Culture;
            unsubscribeLocale = EFT.LocalizationManager.Instance.AddLocaleUpdateListener(() => {
                var current = EFT.LocalizationManager.Instance.Culture;
                if (current == culture || !managerButton) return;
                culture = current;
                if (fittingShortcut) fittingShortcut.GetComponentInChildren<TMP_Text>(true).text = Strings.Get("Fitting room");
                managerButton.GetComponentInChildren<TMP_Text>(true).text = Strings.Get("Outfit manager");
                RefreshChoices();
                if (!surface || fittingRoom) return;
                var draft = nameField ? nameField.text : null;
                message = "";
                DrawPopup();
                if (nameField && draft != null) nameField.SetTextWithoutNotify(draft);
            });
        }

        void RefreshChoices()
        {
            ClearChoices();
            var outfits = displayedOutfits = controller.Outfits;
            bool empty = outfits.Count == 0;
            outfitDropdown.Show(empty ? new[]{Strings.Get("No saved outfits")} : outfits.Select(o=>o.Name), index=>!empty);
            DropdownOverlay(outfitDropdown) = root;
            outfitDropdown.AddDisposable(outfitDropdown.OnValueChanged.Subscribe(Equip));
            outfitDropdown.AddDisposable(outfitDropdown.OnDropdownClosed.Subscribe(index=>ClearClothingHover()));
            SyncLabel();
        }

        void SyncLabel()
        {
            lastTop = nativePicker.CurrentIndex;
            lastBottom = lowerPicker.CurrentIndex;
            try
            {
                string top, bottom;
                if (rack == null) controller.Current(out top, out bottom);
                else if (!rack.TryCurrent(out top, out bottom))
                {
                    outfitDropdown.SetLabelText(Strings.Get("Outfits"));
                    return;
                }
                for (int i=0; i<controller.Outfits.Count; ++i)
                {
                    var outfit = controller.Outfits[i];
                    if (outfit.Top == top && outfit.Bottom == bottom)
                    {
                        outfitDropdown.UpdateValue(i,false);
                        return;
                    }
                }
            }
            catch (InvalidOperationException) { }
            outfitDropdown.SetLabelText(Strings.Get("Outfits"));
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
            if (rack != null) { UpdateRack(); return; }
            if (!root || !anchor || !trigger) return;
            // Interface 1.1 Backport hides the vanilla dropdown but keeps its geometry.
            if (!anchor.gameObject.activeInHierarchy && !backportUpperCell)
                backportUpperCell = anchor.parent.Find("InventoryCustomizationSelector10");
            bool visible = anchor.gameObject.activeInHierarchy ||
                (backportUpperCell && backportUpperCell.gameObject.activeInHierarchy);
            if (trigger.gameObject.activeSelf != visible) trigger.gameObject.SetActive(visible);
            if (fittingShortcut.gameObject.activeSelf != visible) fittingShortcut.gameObject.SetActive(visible);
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
            var stats = overall.PlayerModelWithStatsWindow._shortStatsPanel;
            var line = stats && stats._onlineTime
                ? InRoot((RectTransform)stats._onlineTime.transform)
                : new Rect(panel.xMax - 24, InRoot((RectTransform)overall.PlayerModelWithStatsWindow.transform).y + 100, 0, 0);
            float shortcutWidth = Mathf.Clamp(panel.width * .30f, 132, 185);
            float right = Mathf.Min(panel.xMax - 12, line.xMax);
            if (right < panel.center.x + shortcutWidth) right = panel.xMax - 24;
            Place(fittingShortcut, right - shortcutWidth, line.yMax + 12, shortcutWidth, 32);
            // Repeat the actual Clothing -> WTT displacement in the same canvas space.
            float pitch = wttControl && wttControl.gameObject.activeInHierarchy
                ? InRoot(wttControl).center.y - upper.center.y : 0;
            float dy = pitch > 0 ? 2 * pitch : panel.height + 4;
            Place(trigger, panel.x, panel.y + dy, panel.width, panel.height);
            Place(outfitButton, upper.x-panel.x, upper.y-panel.y, upper.width, upper.height);
            Place(managerButton, lower.x-panel.x, lower.y-panel.y, lower.width, lower.height);
            var iconRect = InRoot((RectTransform)nativePicker.transform.parent.Find("Icon"));
            Place(rowIcon,iconRect.x-panel.x,iconRect.y-panel.y,iconRect.width,iconRect.height);
            if (outfitDropdown.CurrentState)
            {
                if (blocker) ClosePopup();
            }
            else
            {
                float above = Mathf.Max(1,upper.y + dy - 6);
                float below = Mathf.Max(1,root.rect.height - upper.yMax - dy - 6);
                bool opensUp = above > below;
                float height = Mathf.Min(outfitListHeight,Mathf.Max(above,below));
                if (outfitDropdown._maxVisibleHeight != height || outfitDropdown.OpenPanel.pivot.y != (opensUp ? 0f : 1f))
                    PositionDropdown(outfitDropdown,opensUp,height);
            }
            if (nativePicker.CurrentIndex != lastTop || lowerPicker.CurrentIndex != lastBottom) SyncLabel();
        }

        void ClearChoices()
        {
            if (outfitDropdown && outfitDropdown.CurrentState) outfitDropdown.ToggleMenu(false);
        }

        void ReleaseRow()
        {
            unsubscribeLocale?.Invoke();
            unsubscribeLocale = null;
            if (outfitDropdown) outfitDropdown.Close();
            outfitDropdown = null;
            wttControl = wttRow = null;
            backportUpperCell = null;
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
                    SetCommandCaption(command,title);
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
            FitCaption(label);
            var row = (RectTransform)entry.transform;
            Place(row,x,y,w,h);
            entry.gameObject.SetActive(true);
            return row;
        }

        RectTransform SelectorButton(RectTransform parent, DropDownBox source, string title, Action click)
        {
            var face = Box(parent,title,0,0,1,1);
            var backdrop = Paint(face,Color.clear);
            var button = face.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (Comfort.Common.Singleton<GUISounds>.Instantiated)
                    Comfort.Common.Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.ButtonClick);
                click();
            });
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
            var label = Instantiate(source._currentValueText,face,false);
            label.richText = false;
            label.raycastTarget = false;
            label.text = Strings.Get(title);
            FitCaption(label);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(5,0);
            label.rectTransform.offsetMax = new Vector2(-5,0);
            label.alignment = TextAlignmentOptions.Center;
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

    // The native scrollbar is a sibling of the ScrollRect, so wheel events on its handle need forwarding.
    internal sealed class OutfitScrollbarWheel : MonoBehaviour, IScrollHandler
    {
        internal ScrollRect List;
        public void OnScroll(PointerEventData eventData) => List.OnScroll(eventData);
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
