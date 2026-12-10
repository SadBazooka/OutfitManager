using System;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitPresets
{
    internal sealed class FittingBackdrop : MaskableGraphic
    {
        static readonly (string Name, string Banner, float Focus)[] Views = {
            ("Hideout", null, 0f), ("Slate", null, 0f), ("Olive", null, 0f),
            ("Customs", "bigmap", .45f), ("Factory", "factory4", .36f),
            ("Ground Zero", "sandbox", .44f), ("Interchange", "interchange", .52f),
            ("Lighthouse", "lighthouse", .39f), ("Reserve", "rezervbase", .45f),
            ("Shoreline", "shoreline", .43f), ("Streets", "tarkovstreets", .50f),
            ("The Lab", "laboratory", .46f), ("Woods", "woods", .49f)
        };
        internal static readonly string[] Names = Array.ConvertAll(Views, view => view.Name);
        Transform panorama;
        string selected;
        Texture2D photo;
        float focus;

        public override Texture mainTexture => photo ? photo : base.mainTexture;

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

        internal void Select(string name)
        {
            var view = Views[Math.Max(0, Array.IndexOf(Names, name))];
            selected = view.Name;
            focus = view.Focus;
            photo = view.Banner == null ? null : Resources.Load<Texture2D>("ui/banners/banner_" + view.Banner);
            if (panorama) panorama.gameObject.SetActive(selected == Names[0]);
            SetMaterialDirty();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            if (photo)
            {
                DrawPhoto(mesh, rect);
                return;
            }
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

        void DrawPhoto(VertexHelper mesh, Rect rect)
        {
            // Crop to the stage, with the scene's focal point behind the character at 23% of the room.
            const float stageWidth = .76f;
            float aspect = rect.width * stageWidth / rect.height;
            float sourceAspect = (float)photo.width / photo.height;
            float spanX = Mathf.Min(1f, aspect / sourceAspect);
            float spanY = Mathf.Min(1f, sourceAspect / aspect);
            float left = Mathf.Clamp(focus - spanX * (.23f / stageWidth), 0, 1f - spanX);
            // Fade into the frame below the controls and across the catalog.
            float[] columns = { 0f, .10f, .32f, .46f, .58f, stageWidth };
            float[] across = { .70f, 1f, 1f, .32f, .08f, 0f };
            float[] rows = { 0f, .13f, .24f, .42f, .83f, 1f };
            float[] vertical = { .02f, .07f, .48f, .85f, .85f, .38f };
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < columns.Length; x++)
                {
                    float u = columns[x], v = rows[y];
                    var position = new Vector3(rect.xMin + rect.width*u, rect.yMin + rect.height*v);
                    var uv = new Vector2(left + spanX*u/stageWidth, (1f-spanY)*.5f + spanY*v);
                    mesh.AddVert(position, new Color(.82f, .82f, .82f, across[x]*vertical[y]), uv);
                    if (x == 0 || y == 0) continue;
                    int i = y * columns.Length + x;
                    mesh.AddTriangle(i-columns.Length-1, i-1, i);
                    mesh.AddTriangle(i-columns.Length-1, i, i-columns.Length);
                }
        }
    }
}
