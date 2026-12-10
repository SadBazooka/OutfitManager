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
    }
}
