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
        RectTransform NativeHeading(RectTransform parent, string caption, float x, float y, float w, float h)
        {
            var template = Resources.FindObjectsOfTypeAll<TacticalClothingView>()
                .Select(view => view.transform.Find("TacticalClothingView/Header")).FirstOrDefault(header => header);
            if (!template)
                return Label(parent, caption, x, y, w, h, 22, Ink).rectTransform;

            var heading = (RectTransform)Instantiate(template, parent, false);
            heading.name = caption;
            Place(heading, x, y, w, h);
            var title = heading.Find("Title");
            title.GetComponent<LocalizedText>().enabled = false;
            title.GetComponent<TMP_Text>().text = caption;
            heading.Find("Side").gameObject.SetActive(false);
            foreach (var graphic in heading.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            heading.gameObject.SetActive(true);
            return heading;
        }

        RectTransform NativeFittingTab(RectTransform parent, string caption, float x, float y, float w, float h,
            Action click, out Action<bool> setSelected)
        {
            var inventory = overall.GetComponentInParent<InventoryScreen>();
            if (!inventory) inventory = Resources.FindObjectsOfTypeAll<InventoryScreen>().FirstOrDefault();
            var name = caption == "Equipment" ? "Gear" : "Overall";
            var template = inventory ? inventory.transform.Find("Tab Bar/Tabs/" + name) : null;
            if (!template)
            {
                var fallback = ActionButton(parent, caption, x, y, w, h, click);
                var selected = Box(fallback, "Selected", 0, h-2, w, 2);
                Paint(selected, Accent).raycastTarget = false;
                setSelected = selected.gameObject.SetActive;
                return fallback;
            }
            var face = Box(parent, caption, x, y, w, h);
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = Paint(face, Color.clear);
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => click());
            // Clone the native visual states without the inventory Tab controller or its listeners.
            RectTransform Copy(string state)
            {
                var copy = (RectTransform)Instantiate(template.Find(state), face, false);
                copy.name = state;
                foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                var text = copy.Find("Text");
                if (text) text.GetComponent<TMP_Text>().text = caption.ToUpperInvariant();
                return copy;
            }
            Copy("Shadow");
            var normal = Copy("Normal");
            var selectedFace = Copy("Selected");
            var hover = normal.Find("Hover").gameObject;
            var idle = normal.Find("Background").gameObject;
            void Hover(bool over) { hover.SetActive(over); idle.SetActive(!over); }
            var pointer = face.gameObject.AddComponent<OutfitHover>();
            pointer.Enter = () => Hover(true);
            pointer.Exit = () => Hover(false);
            setSelected = selected =>
            {
                normal.gameObject.SetActive(!selected);
                selectedFace.gameObject.SetActive(selected);
                Hover(false);
            };
            setSelected(false);
            return face;
        }
    }
}
