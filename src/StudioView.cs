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

namespace OutfitManager
{
    [RequireComponent(typeof(RawImage))]
    internal sealed partial class StudioView : MonoBehaviour, IDragHandler, IScrollHandler
    {
        private const float FieldOfView = 30f;
        private const float ExtraSamplePixels = 2400000f;

        private RawImage image;
        private CancellationTokenSource loading;
        private PlayerModelLoader model;
        private GameObject stage;
        private Camera studioCamera;
        private Transform lightRig;
        private Light keyLight, fillLight, lowerLight;
        private int appliedLightPercent, appliedLightAngle;
        private static int EffectiveLightAngle => Plugin.SculptedLighting.Value ? Plugin.StudioLightAngle.Value : 0;
        private bool sculptedLighting;
        private RenderTexture target;
        private readonly Vector3[] corners = new Vector3[4];
        private LODGroup[] detailGroups = Array.Empty<LODGroup>();
        private Vector3 center, front, pan;
        private float centerHeight, frameHeight, visibleHeight, viewportHeight;
        private float yaw, pitch, zoom = 1f;

        internal Action<string> Status { get; set; }
        internal bool IsLoading => loading != null;

        internal static void AddBackdrop(RectTransform room)
        {
            var background = new GameObject("Fitting room backdrop", typeof(RectTransform), typeof(Image));
            var frame = (RectTransform)background.transform;
            frame.SetParent(room, false);
            frame.SetAsFirstSibling();
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.offsetMin = frame.offsetMax = Vector2.zero;
            background.GetComponent<Image>().color = new Color32(20, 21, 19, 255);

            foreach (var screen in Resources.FindObjectsOfTypeAll<ObtainPrestigeScreen>())
            {
                var source = screen.transform.Find("Content/BackgroundContainer/Background");
                var sprite = source ? source.GetComponent<Image>()?.sprite : null;
                if (!sprite)
                    continue;
                var art = new GameObject("Hideout panorama", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
                art.transform.SetParent(frame, false);
                var picture = art.GetComponent<Image>();
                picture.sprite = sprite;
                picture.raycastTarget = false;
                var fitter = art.GetComponent<AspectRatioFitter>();
                fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                break;
            }
        }

        private void Awake()
        {
            image = GetComponent<RawImage>();
            image.color = Color.clear;
        }

        internal void Show(Profile profile, string top, string bottom, InventoryEquipment equipment)
        {
            loading?.Cancel();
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
            // Keep skinning and camera matrices precise, away from the native preview at the origin.
            // The second position keeps an incoming model outside the current camera's frustum.
            scene.transform.position = new Vector3(stage && stage.transform.position.x == 0f ? 32f : 0f, -64f, 0f);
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
                bool armed = UsesWeapon(PoseIndex) && AddPreviewWeapon(visual, equipment);
                var dressed = new PlayerVisualRepresentation(visual.Info, clothes, equipment);
                var layer = LayersMaskController.WeaponPreview;
                await next.Load(dressed, null, 0f, ThirdPersonCustomizationFilter.Default, null,
                    request.Token, Vector3.zero, scene.transform, layer, armed && PoseIndex==ArmedPose, null, false);
                request.Token.ThrowIfCancellationRequested();
                var body = next.PlayerBody;
                if (!body || !next.ModelPlayerPoser)
                    throw new InvalidOperationException(Strings.Get("The game could not load the PMC model."));

                var poseTime = CapturePoseTime();
                ReleaseModel();
                model = next;
                stage = scene;
                sceneOwnedByView = true;
                CreateCamera(body, layer);
                ApplyPoseAt(poseTime);
                if (UsesWeapon(PoseIndex) && !armed)
                    Status?.Invoke(Strings.Get("Equip a firearm on your PMC to see this pose."));
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!request.IsCancellationRequested)
                {
                    if (model == next)
                        ReleaseScene();
                    Plugin.Log.LogWarning("Studio preview: " + error);
                    Status?.Invoke(Strings.Get("Studio preview unavailable.") + " " + error.Message);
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
            if (!studioCamera)
            {
                centerHeight = Mathf.Max(0.90f, height * 0.52f);
                frameHeight = Mathf.Max(1.065f, height * 0.585f);
            }
            center = stage.transform.position + Vector3.up * centerHeight;
            detailGroups = body.GetComponentsInChildren<LODGroup>(true);
            foreach (var group in detailGroups)
                group.ForceLOD(0);
            front = Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized;
            if (front.sqrMagnitude < 0.5f)
                front = Vector3.back;
            if (studioCamera)
            {
                MoveCamera();
                return;
            }

            studioCamera = new GameObject("Studio camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            studioCamera.enabled = false;
            studioCamera.clearFlags = CameraClearFlags.SolidColor;
            studioCamera.backgroundColor = Color.clear;
            studioCamera.cullingMask = 1 << layer;
            studioCamera.fieldOfView = FieldOfView;
            studioCamera.allowHDR = false;
            studioCamera.allowDynamicResolution = false;
            studioCamera.gameObject.AddComponent<StreamingController>().streamingMipmapBias = -1f;
            studioCamera.nearClipPlane = 0.05f;
            studioCamera.farClipPlane = 10f;

            // Move the softbox lights with the camera so the back of an outfit is also visible.
            lightRig = new GameObject("Studio light rig").transform;
            lightRig.SetParent(studioCamera.transform, false);
            keyLight = AddLight(new Vector3(-1.4f, 1.2f, -2.2f), layer);
            fillLight = AddLight(new Vector3(1.6f, 0.4f, -1.8f), layer);
            // Low frontal fill brings out folds in trousers and the underside of a rig.
            lowerLight = AddLight(new Vector3(0f, -0.85f, -1.8f), layer);
            ApplyLighting();
            Resize();
            studioCamera.enabled = true;
        }

        private static T AddChild<T>(Transform parent, string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.AddComponent<T>();
        }

        private Light AddLight(Vector3 position, int layer)
        {
            var light = AddChild<Light>(lightRig, "Studio light");
            light.type = LightType.Point;
            light.renderMode = LightRenderMode.ForcePixel;
            light.cullingMask = 1 << layer;
            light.range = 6f;
            light.transform.localPosition = position;
            return light;
        }

        private void ApplyLighting()
        {
            appliedLightPercent = Plugin.StudioLightPercent.Value;
            float scale = appliedLightPercent / 100f;
            sculptedLighting = Plugin.SculptedLighting.Value;
            keyLight.transform.localPosition = sculptedLighting ? new Vector3(-1.8f, 1.65f, -1.45f) : new Vector3(-1.4f, 1.2f, -2.2f);
            keyLight.type = sculptedLighting ? LightType.Spot : LightType.Point;
            keyLight.transform.localRotation = Quaternion.LookRotation(-keyLight.transform.localPosition);
            keyLight.spotAngle = 75f;
            keyLight.shadows = sculptedLighting ? LightShadows.Soft : LightShadows.None;
            keyLight.shadowStrength = 0.55f;
            keyLight.intensity = (sculptedLighting ? 4.2f : 2.5f) * scale;
            fillLight.intensity = (sculptedLighting ? 0.85f : 1.45f) * scale;
            // In the sculpted setup the third lamp traces the far shoulder and pack.
            lowerLight.transform.localPosition = sculptedLighting ? new Vector3(1.1f, 1f, 1.35f) : new Vector3(0f, -0.85f, -1.8f);
            lowerLight.intensity = (sculptedLighting ? 2.2f : 0.65f) * scale;
        }

        private void LateUpdate()
        {
            if (!studioCamera) return;
            if (appliedLightAngle != EffectiveLightAngle) PositionLights();
            if (appliedLightPercent != Plugin.StudioLightPercent.Value || sculptedLighting != Plugin.SculptedLighting.Value) ApplyLighting();
            Resize();
        }

        private void Resize()
        {
            var canvas = image.canvas.rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            image.rectTransform.GetWorldCorners(corners);
            var lowerLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var upperLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
            var upperRight = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            float width = Mathf.Max(1f, Vector2.Distance(upperLeft, upperRight));
            float height = viewportHeight = Mathf.Max(1f, Vector2.Distance(lowerLeft, upperLeft));
            // EFT's deferred clothing shaders do not resolve MSAA coverage. Render more samples
            // and let the RawImage's bilinear lookup filter both the fabric and the silhouette.
            float sampleScale = Mathf.Min(2f, Mathf.Sqrt(1f + ExtraSamplePixels / (width * height)));
            sampleScale = Mathf.Min(sampleScale, SystemInfo.maxTextureSize / Mathf.Max(width, height));
            int w = Mathf.Max(1, Mathf.RoundToInt(width * sampleScale));
            int h = Mathf.Max(1, Mathf.RoundToInt(height * sampleScale));
            if (target && target.width == w && target.height == h)
                return;

            ReleaseTexture();
            var descriptor = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = 1, useMipMap = false, autoGenerateMips = false, useDynamicScale = false
            };
            target = new RenderTexture(descriptor)
            {
                name = "Outfit Studio preview", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear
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
            visibleHeight = Mathf.Max(frameHeight, 0.55f / studioCamera.aspect) * zoom;
            var distance = visibleHeight / Mathf.Tan(FieldOfView * Mathf.Deg2Rad * 0.5f);
            studioCamera.transform.position = focus + direction * distance;
            studioCamera.transform.LookAt(focus, Vector3.up);
            studioCamera.farClipPlane = distance + 4f;
            PositionLights();
        }

        private void PositionLights()
        {
            appliedLightAngle = EffectiveLightAngle;
            var rotation = Quaternion.AngleAxis(-appliedLightAngle, Vector3.up) * studioCamera.transform.rotation;
            lightRig.SetPositionAndRotation(center, rotation);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!studioCamera || e.delta == Vector2.zero)
                return;
            if (e.button == PointerEventData.InputButton.Left)
            {
                yaw = Mathf.Repeat(yaw + e.delta.x * 0.4f, 360f);
                pitch = Mathf.Clamp(pitch + e.delta.y * 0.3f, -70f, 70f);
            }
            else
            {
                var delta = studioCamera.transform.right * e.delta.x + studioCamera.transform.up * e.delta.y;
                pan = Vector3.ClampMagnitude(pan - delta * (2f * visibleHeight / viewportHeight), 1.5f);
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

        private void ReleaseTexture()
        {
            if (!target)
                return;
            studioCamera.targetTexture = null;
            image.texture = null;
            image.color = Color.clear;
            if (RenderTexture.active == target)
                RenderTexture.active = null;
            target.Release();
            Destroy(target);
            target = null;
        }

        private void ReleaseModel()
        {
            // Equipment renderers may return to the game's asset pool.
            foreach (var group in detailGroups)
                if (group) group.ForceLOD(-1);
            detailGroups = Array.Empty<LODGroup>();
            if (stage)
                stage.SetActive(false);
            model?.Clear();
            model = null;
            if (stage)
                Destroy(stage);
            stage = null;
        }

        private void ReleaseScene()
        {
            ReleaseModel();
            ReleaseTexture();
            if (studioCamera)
            {
                // Destroy runs at frame end. Remove the old lights before another preview renders.
                studioCamera.gameObject.SetActive(false);
                Destroy(studioCamera.gameObject);
            }
            studioCamera = null;
            lightRig = null;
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
