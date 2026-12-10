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
        RectTransform frame, display;
        string selected;
        RawImage menuPicture;

        internal static FittingBackdrop Attach(RectTransform room)
        {
            StudioView.AddBackdrop(room);
            var frame = (RectTransform)room.Find("Fitting room backdrop");
            var layer = new GameObject("Studio background", typeof(RectTransform));
            var rect = (RectTransform)layer.transform;
            rect.SetParent(frame, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var graphic = layer.AddComponent<FittingBackdrop>();
            graphic.raycastTarget = false;
            graphic.frame = frame;
            graphic.display = (RectTransform)room.GetComponent<Canvas>().rootCanvas.transform;
            graphic.FitFrameToDisplay();
            graphic.panorama = frame.Find("Hideout panorama");
            Plugin.BackgroundWidth.SettingChanged += graphic.ScaleChanged;
            Plugin.BackgroundHeight.SettingChanged += graphic.ScaleChanged;
            graphic.ApplyScale();
            graphic.Select(Plugin.Background.Value);
            return graphic;
        }

        // InventoryScreen can stay 16:9 while the outer UI canvas resizes around it.
        // Keep the controls in that inventory layout and extend only the painted frame.
        void LateUpdate() => FitFrameToDisplay();

        void FitFrameToDisplay()
        {
            if (!display || !frame) return;
            var room = (RectTransform)frame.parent;
            var bounds = display.rect;
            var min = (Vector2)room.InverseTransformPoint(display.TransformPoint(bounds.min)) - room.rect.min;
            var max = (Vector2)room.InverseTransformPoint(display.TransformPoint(bounds.max)) - room.rect.max;
            if ((frame.offsetMin - min).sqrMagnitude > .0001f) frame.offsetMin = min;
            if ((frame.offsetMax - max).sqrMagnitude > .0001f) frame.offsetMax = max;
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
                    var layer = new GameObject("Menu panorama", typeof(RectTransform), typeof(RawImage));
                    layer.transform.SetParent(transform, false);
                    menuPicture = layer.GetComponent<RawImage>();
                    menuPicture.raycastTarget = false;
                    menuPicture.color = new Color32(205, 205, 205, 255);
                    var rect = menuPicture.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                }
                if (panorama) panorama.gameObject.SetActive(false);
                menuPicture.texture = photo;
                UpdateViewport();
                menuPicture.enabled = true;
            }
            catch (Exception error) { Plugin.Log.LogWarning("Could not display " + name + " panorama: " + error); }
        }

        void ScaleChanged(object sender, EventArgs e) => ApplyScale();

        void ApplyScale()
        {
            if (panorama) panorama.localScale = new Vector3(Plugin.BackgroundWidth.Value / 100f,
                Plugin.BackgroundHeight.Value / 100f, 1f);
            UpdateViewport();
            SetVerticesDirty();
        }

        void UpdateViewport()
        {
            var rect = rectTransform.rect;
            if (menuPicture && rect.width > 0f && rect.height > 0f)
                menuPicture.uvRect = MenuPanorama.Viewport(rect.width / rect.height,
                    Plugin.BackgroundWidth.Value / 100f, Plugin.BackgroundHeight.Value / 100f);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            UpdateViewport();
        }

        protected override void OnDestroy()
        {
            Plugin.BackgroundWidth.SettingChanged -= ScaleChanged;
            Plugin.BackgroundHeight.SettingChanged -= ScaleChanged;
            base.OnDestroy();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            Color32 edge = selected == "Olive" ? new Color32(25,29,22,255) : new Color32(18,23,28,255);
            Color32 light = selected == "Olive" ? new Color32(108,110,83,255) : new Color32(103,117,128,255);
            const int columns = 24, rows = 12;
            float xScale = Plugin.BackgroundWidth.Value / 100f, yScale = Plugin.BackgroundHeight.Value / 100f;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns, v = y / (float)rows;
                    float falloff = Mathf.Clamp01(1f - new Vector2((u-.24f)*1.9f/xScale, (v-.55f)*1.35f/yScale).magnitude);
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
