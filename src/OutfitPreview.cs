using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using Loader = EFT.Hideout.InventoryEquipmentStashLoader;
using EFT.UI;
using UnityEngine;

namespace OutfitManager
{
    internal sealed class OutfitPreview : MonoBehaviour
    {
        private readonly Dictionary<string, Texture2D> thumbnails = new Dictionary<string, Texture2D>();
        private readonly HashSet<string> failed = new HashSet<string>();
        private Profile profile;
        private int lightingPercent;
        private CancellationTokenSource loading;

        public void Bind(OverallScreen screen) => Bind(Clothing.GetProfile(screen));

        internal void Bind(Profile current)
        {
            Clear();
            lightingPercent = Plugin.StudioLightPercent.Value;
            profile = current;
        }

        public bool RefreshLighting()
        {
            int current = Plugin.StudioLightPercent.Value;
            if (lightingPercent == current) return false;
            lightingPercent = current;
            ClearThumbnails();
            return true;
        }

        private static string Key(string top, string bottom, bool gear) =>
            top + "/" + bottom + (gear ? "/gear" : "/clothing");

        public bool Failed(string top, string bottom, bool gear) => failed.Contains(Key(top, bottom, gear));

        public Texture Get(string top, string bottom, bool gear)
        {
            var key = Key(top, bottom, gear);
            if (thumbnails.TryGetValue(key, out var texture))
                return texture;

            if (profile != null && loading == null && !failed.Contains(key))
            {
                loading = new CancellationTokenSource();
                _ = Render(top, bottom, gear, key, loading);
            }
            return null;
        }

        private async Task Render(string top, string bottom, bool gear, string key, CancellationTokenSource request)
        {
            var loader = new PlayerModelLoader();
            GameObject stage = null;
            try
            {
                var visual = profile.GetVisualEquipmentState(false);
                var clothes = new BodyCustomization(visual.Customization);
                var solver = Singleton<CustomizationSolver>.Instance;
                // Mannequin defaults identify meshes directly, without a wearable suite.
                if (top == Loader.MANNEQUIN_BODY_SUIT_ID) clothes[EBodyModelPart.Body] = new MongoID(top);
                else solver.GetSuite(new MongoID(top)).SetClothingsToProfile(clothes);
                if (bottom == Loader.MANNEQUIN_LOWER_SUIT_ID) clothes[EBodyModelPart.Feet] = new MongoID(bottom);
                else solver.GetSuite(new MongoID(bottom)).SetClothingsToProfile(clothes);

                var equipment = PortraitEquipment(visual.Equipment, gear);
                var dressed = new PlayerVisualRepresentation(visual.Info, clothes, equipment);

                stage = new GameObject("Outfit thumbnail studio");
                stage.hideFlags = HideFlags.HideAndDontSave;
                stage.transform.position = new Vector3(8000f, 8000f, -8000f);
                var layer = LayersMaskController.WeaponPreview;
                await loader.Load(dressed, null, 0f, ThirdPersonCustomizationFilter.Default, null,
                    request.Token, Vector3.zero, stage.transform, layer, false, null, false);
                request.Token.ThrowIfCancellationRequested();
                thumbnails[key] = Capture(stage, loader.PlayerBody, loader.ModelPlayerPoser.GetComponent<Animator>(), layer, lightingPercent);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!request.IsCancellationRequested)
                {
                    failed.Add(key);
                    Plugin.Log.LogWarning("Could not preview " + key + ": " + error);
                }
            }
            finally
            {
                try { loader.Clear(); }
                finally
                {
                    if (stage != null)
                        Destroy(stage);
                    if (loading == request)
                        loading = null;
                    request.Dispose();
                }
            }
        }

        private static InventoryEquipment PortraitEquipment(InventoryEquipment worn, bool showGear)
        {
            var copy = new InventoryEquipment(MongoID.Generate(), (InventoryEquipmentTemplate)worn.Template);
            if (!showGear)
                return copy;

            // Only worn gear enters the portrait. The native loader draws any weapon it finds.
            foreach (var slot in InventoryEquipment.AllVisualSlotNames)
            {
                var item = worn.GetSlot(slot)?.ContainedItem;
                if (item != null)
                    copy.GetSlot(slot).AddWithoutRestrictions(item.CloneVisibleItem());
            }
            return copy;
        }

        private static Texture2D Capture(GameObject stage, PlayerBody body, Animator animator, int layer, int lightingPercent)
        {
            const int width = 224;
            const int height = 320;
            // This offscreen model has no active camera until the still is taken.
            var previousCulling = animator.cullingMode;
            try
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var gui = animator.GetLayerIndex("GUI");
                var idle = Animator.StringToHash(StudioView.IdleState);
                if (gui < 0 || !animator.HasState(gui, idle))
                    throw new InvalidOperationException("The PMC animator has no menu idle pose.");
                animator.SetLayerWeight(gui, 1f);
                animator.Play(idle, gui, 0f);
                animator.Update(0f);
            }
            finally { animator.cullingMode = previousCulling; }
            var origin = stage.transform.position;
            var head = body.PlayerBones?.Head;
            var headHeight = head != null ? head.position.y - origin.y : 1.7f;
            if (!(headHeight > 1.0f && headHeight < 2.3f))
                headHeight = 1.7f;
            var center = origin + Vector3.up * (headHeight * 0.52f);
            // The native menu loader rotates its model 180 degrees around the vertical axis.
            var front = body.transform.forward;
            front.y = 0f;
            front.Normalize();
            var camera = Child(stage, "Portrait camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.14f, 0.14f);
            camera.cullingMask = 1 << layer;
            camera.orthographic = true;
            camera.orthographicSize = headHeight * 0.65f;
            camera.aspect = (float)width / height;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 10f;
            camera.transform.position = center + front * 3f;
            camera.transform.LookAt(center, Vector3.up);
            var right = camera.transform.right;
            float scale = lightingPercent / 100f;
            AddLight(stage, center + front * 2f - right + Vector3.up * 1.4f, layer, 4f * scale);
            AddLight(stage, center + front + right * 1.6f, layer, 2.1f * scale);

            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply(false, true);
                return texture;
            }
            catch
            {
                if (texture != null)
                    Destroy(texture);
                throw;
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static GameObject Child(GameObject stage, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(stage.transform, false);
            return child;
        }

        private static void AddLight(GameObject stage, Vector3 position, int layer, float intensity)
        {
            var light = Child(stage, "Portrait light").AddComponent<Light>();
            light.type = LightType.Point;
            light.renderMode = LightRenderMode.ForcePixel;
            light.cullingMask = 1 << layer;
            light.range = 5f;
            light.intensity = intensity;
            light.transform.position = position;
        }

        public void Clear()
        {
            profile = null;
            ClearThumbnails();
        }

        private void ClearThumbnails()
        {
            loading?.Cancel();
            loading = null;
            foreach (var texture in thumbnails.Values)
                Destroy(texture);
            thumbnails.Clear();
            failed.Clear();
        }

        private void OnDestroy() => Clear();
    }
}


