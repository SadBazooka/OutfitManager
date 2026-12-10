using System;
using System.Threading;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OutfitPresets
{
    [RequireComponent(typeof(RawImage))]
    internal sealed class StudioView : MonoBehaviour, IDragHandler, IScrollHandler
    {
        private static readonly Color Backdrop = new Color(0.105f, 0.12f, 0.12f);
        private static readonly string[] PoseStates = { "GUI.GUI_IDLE", "GUI.LookOut", "GUI.LookOut_Alert" };
        private static readonly string[] PoseNames = { "Idle", "Lookout", "Alert" };

        private RawImage image;
        private CancellationTokenSource loading;
        private PlayerModelLoader model;
        private GameObject stage;
        private Camera studioCamera;
        private RenderTexture target;
        private Vector3 center, front, pan;
        private float yaw, pitch, zoom = 1f;
        private int pose;

        internal Action<string> Status { get; set; }
        internal string PoseName => PoseNames[pose];

        private void Awake()
        {
            image = GetComponent<RawImage>();
            image.color = Backdrop;
        }

        internal void Show(Profile profile, string top, string bottom, InventoryEquipment equipment)
        {
            Clear();
            if (!isActiveAndEnabled)
                return;
            loading = new CancellationTokenSource();
            _ = Load(profile, top, bottom, equipment, loading);
        }

        private async Task Load(Profile profile, string top, string bottom, InventoryEquipment equipment,
            CancellationTokenSource request)
        {
            var next = new PlayerModelLoader();
            var scene = new GameObject("Outfit Studio") { hideFlags = HideFlags.HideAndDontSave };
            scene.transform.position = new Vector3(8200f, 8000f, -8000f);
            bool sceneOwnedByView = false;
            try
            {
                var visual = profile.GetVisualEquipmentState(false);
                var clothes = new BodyCustomization(visual.Customization);
                var solver = Singleton<CustomizationSolver>.Instance;
                if (!string.IsNullOrEmpty(top))
                    solver.GetSuite(new MongoID(top)).SetClothingsToProfile(clothes);
                if (!string.IsNullOrEmpty(bottom))
                    solver.GetSuite(new MongoID(bottom)).SetClothingsToProfile(clothes);
                var dressed = new PlayerVisualRepresentation(visual.Info, clothes, equipment);
                var layer = LayersMaskController.WeaponPreview;
                await next.Load(dressed, null, 0f, ThirdPersonCustomizationFilter.Default, null,
                    request.Token, Vector3.zero, scene.transform, layer, false, null, false);
                request.Token.ThrowIfCancellationRequested();
                var body = next.PlayerBody;
                if (!body || !next.ModelPlayerPoser)
                    throw new InvalidOperationException("The game could not load the PMC model.");

                model = next;
                stage = scene;
                sceneOwnedByView = true;
                CreateCamera(body, layer);
                ApplyPose();
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!request.IsCancellationRequested)
                {
                    if (model == next)
                        ReleaseScene();
                    Debug.LogWarning("[Outfit Presets] Studio preview: " + error);
                    Status?.Invoke("Studio preview unavailable. " + error.Message);
                }
            }
            finally
            {
                if (!sceneOwnedByView)
                {
                    next.Clear();
                    Destroy(scene);
                }
                if (loading == request)
                    loading = null;
                request.Dispose();
            }
        }

        private void CreateCamera(PlayerBody body, int layer)
        {
            var head = body.PlayerBones?.Head;
            var height = head != null ? head.position.y - stage.transform.position.y : 1.7f;
            if (!(height > 1f && height < 2.3f))
                height = 1.7f;
            center = stage.transform.position + Vector3.up * (height * 0.52f);
            front = Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized;
            if (front.sqrMagnitude < 0.5f)
                front = Vector3.back;
            studioCamera = AddChild<Camera>(stage.transform, "Studio camera");
            studioCamera.enabled = false;
            studioCamera.clearFlags = CameraClearFlags.SolidColor;
            studioCamera.backgroundColor = Backdrop;
            studioCamera.cullingMask = 1 << layer;
            studioCamera.orthographic = true;
            studioCamera.nearClipPlane = 0.05f;
            studioCamera.farClipPlane = 10f;

            // Move the softbox lights with the camera so the back of an outfit is also visible.
            AddLight(new Vector3(-1.4f, 1.2f, 1.6f), layer, 3.4f);
            AddLight(new Vector3(1.6f, 0.6f, 1.8f), layer, 1.7f);
            Resize();
            studioCamera.enabled = true;
        }

        private static T AddChild<T>(Transform parent, string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.AddComponent<T>();
        }

        private void AddLight(Vector3 position, int layer, float intensity)
        {
            var light = AddChild<Light>(studioCamera.transform, "Studio light");
            light.type = LightType.Point;
            light.renderMode = LightRenderMode.ForcePixel;
            light.cullingMask = 1 << layer;
            light.range = 6f;
            light.intensity = intensity;
            light.transform.localPosition = position;
        }

        private void LateUpdate()
        {
            if (studioCamera)
                Resize();
        }

        private void Resize()
        {
            var rect = image.rectTransform.rect;
            var scale = image.canvas ? image.canvas.scaleFactor : 1f;
            var width = Mathf.Max(1f, rect.width * scale);
            var height = Mathf.Max(1f, rect.height * scale);
            var reduction = Mathf.Min(1f, 1200f / Mathf.Max(width, height));
            int w = Mathf.Max(1, Mathf.RoundToInt(width * reduction));
            int h = Mathf.Max(1, Mathf.RoundToInt(height * reduction));
            if (target && target.width == w && target.height == h)
                return;

            ReleaseTexture();
            target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                name = "Outfit Studio preview", hideFlags = HideFlags.HideAndDontSave
            };
            studioCamera.targetTexture = target;
            studioCamera.aspect = (float)w / h;
            image.texture = target;
            image.color = Color.white;
            MoveCamera();
        }

        private void MoveCamera()
        {
            var direction = Quaternion.AngleAxis(yaw, Vector3.up) * front;
            var right = Vector3.Cross(direction, Vector3.up).normalized;
            direction = Quaternion.AngleAxis(pitch, right) * direction;
            var focus = center + pan;
            studioCamera.transform.position = focus + direction * 3.8f;
            studioCamera.transform.LookAt(focus, Vector3.up);
            studioCamera.orthographicSize = Mathf.Max(1.12f, 0.55f / studioCamera.aspect) * zoom;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!studioCamera || e.delta == Vector2.zero)
                return;
            if (e.button == PointerEventData.InputButton.Left)
            {
                yaw = Mathf.Repeat(yaw - e.delta.x * 0.4f, 360f);
                pitch = Mathf.Clamp(pitch + e.delta.y * 0.3f, -70f, 70f);
            }
            else
            {
                float pixels = Mathf.Max(1f, image.rectTransform.rect.height * image.canvas.scaleFactor);
                var delta = studioCamera.transform.right * e.delta.x + studioCamera.transform.up * e.delta.y;
                pan = Vector3.ClampMagnitude(pan - delta * (2f * studioCamera.orthographicSize / pixels), 1.5f);
            }
            MoveCamera();
            e.Use();
        }

        public void OnScroll(PointerEventData e)
        {
            if (!studioCamera)
                return;
            zoom = Mathf.Clamp(zoom * Mathf.Pow(0.85f, e.scrollDelta.y), 0.22f, 2.5f);
            MoveCamera();
            e.Use();
        }

        internal void NextPose()
        {
            pose = (pose + 1) % PoseStates.Length;
            if (model != null)
                ApplyPose();
        }

        private void ApplyPose()
        {
            var animator = model.ModelPlayerPoser.GetComponent<Animator>();
            int layer = animator.GetLayerIndex("GUI");
            int state = Animator.StringToHash(PoseStates[pose]);
            if (layer < 0 || !animator.HasState(layer, state))
            {
                Status?.Invoke("This PMC animator does not contain the " + PoseName + " pose.");
                return;
            }
            animator.SetLayerWeight(layer, 1f);
            animator.speed = 1f;
            animator.Play(state, layer, pose == 0 ? 0f : 0.5f);
            animator.Update(0f);
            if (pose != 0)
                animator.speed = 0f;
        }

        private void ReleaseTexture()
        {
            if (!target)
                return;
            studioCamera.targetTexture = null;
            image.texture = null;
            image.color = Backdrop;
            target.Release();
            Destroy(target);
            target = null;
        }

        private void ReleaseScene()
        {
            if (stage)
                stage.SetActive(false);
            ReleaseTexture();
            model?.Clear();
            model = null;
            if (stage)
                Destroy(stage);
            stage = null;
            studioCamera = null;
        }

        private void Clear()
        {
            loading?.Cancel();
            loading = null;
            ReleaseScene();
        }

        private void OnDisable() => Clear();
    }
}
