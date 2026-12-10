using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed class FittingBackdrop : MaskableGraphic
    {
        internal static readonly string[] Names = new[] { "Hideout", "Slate", "Olive" }.Concat(MenuPanorama.Names).ToArray();
        Transform panorama;
        string selected;
        RawImage menuPicture;

        internal static FittingBackdrop Attach(RectTransform room)
        {
            StudioView.AddBackdrop(room);
            var frame = room.Find("Fitting room backdrop");
            var layer = new GameObject("Studio background", typeof(RectTransform));
            var rect = (RectTransform)layer.transform;
            rect.SetParent(frame, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var graphic = layer.AddComponent<FittingBackdrop>();
            graphic.raycastTarget = false;
            graphic.panorama = frame.Find("Hideout panorama");
            graphic.Select(Plugin.Background.Value);
            return graphic;
        }

        internal async void Select(string name)
        {
            selected = Array.IndexOf(Names, name) >= 0 ? name : Names[0];
            var index = Array.IndexOf(MenuPanorama.Names, selected);
            if (panorama) panorama.gameObject.SetActive(selected == Names[0] || index >= 0);
            if (menuPicture) menuPicture.enabled = false;
            SetVerticesDirty();
            if (index < 0) return;
            try
            {
                var photo = await MenuPanorama.Get(index);
                if (!this || selected != name) return;
                if (!menuPicture)
                {
                    var layer = new GameObject("Menu panorama", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                    layer.transform.SetParent(transform, false);
                    menuPicture = layer.GetComponent<RawImage>();
                    menuPicture.raycastTarget = false;
                    menuPicture.color = new Color32(205, 205, 205, 255);
                    var fitter = layer.GetComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fitter.aspectRatio = (float)photo.width / photo.height;
                }
                if (panorama) panorama.gameObject.SetActive(false);
                menuPicture.texture = photo;
                menuPicture.enabled = true;
            }
            catch (Exception error) { Plugin.Log.LogWarning("Could not display " + name + " panorama: " + error); }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            Color32 edge = selected == "Olive" ? new Color32(25,29,22,255) : new Color32(18,23,28,255);
            Color32 light = selected == "Olive" ? new Color32(108,110,83,255) : new Color32(103,117,128,255);
            const int columns = 24, rows = 12;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns, v = y / (float)rows;
                    float falloff = Mathf.Clamp01(1f - new Vector2((u-.24f)*1.9f, (v-.55f)*1.35f).magnitude);
                    mesh.AddVert(new Vector3(rect.xMin + u*rect.width, rect.yMin + v*rect.height),
                        Color32.Lerp(edge, light, Mathf.SmoothStep(0f,1f,falloff)), Vector2.zero);
                    if (x == 0 || y == 0) continue;
                    int i = y*(columns+1)+x;
                    mesh.AddTriangle(i-columns-2,i-1,i);
                    mesh.AddTriangle(i-columns-2,i,i-columns-1);
                }
        }
    }
}
