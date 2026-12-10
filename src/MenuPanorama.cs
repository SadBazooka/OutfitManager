using System;
using System.Threading.Tasks;
using EFT.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OutfitManager
{
    internal static class MenuPanorama
    {
        // One capture covers 32:9 at the minimum 75% scale on both axes.
        private const int CaptureWidth = 1024, CaptureHeight = 288;
        private const float DefaultViewHeight = 216f;

        private static readonly (string Name, string Scene, string Path)[] views = {
            ("Factory", "EnvironmentUISceneFactory", "FactoryLayout/panorama"),
            ("Woods", "EnvironmentUISceneWood", "WoodsLayout/panorama"),
            ("The Lab", "EnvironmentUISceneLab", "LabaLayout/panorama")
        };
        internal static readonly string[] Names = Array.ConvertAll(views, view => view.Name);
        private static readonly Task<Texture2D>[] pictures = new Task<Texture2D>[views.Length];

        internal static Rect Viewport(float aspect, float widthScale, float heightScale)
        {
            float viewHeight = Mathf.Min(DefaultViewHeight, CaptureWidth / aspect);
            float u = Mathf.Min(1f, viewHeight * aspect / (CaptureWidth * widthScale));
            float v = Mathf.Min(1f, viewHeight / (CaptureHeight * heightScale));
            return new Rect((1f - u) * .5f, (1f - v) * .5f, u, v);
        }

        internal static Task<Texture2D> Get(int index)
        {
            if (pictures[index] == null || pictures[index].IsFaulted)
                pictures[index] = Load(index);
            return pictures[index];
        }

        private static async Task<Texture2D> Load(int index)
        {
            var view = views[index];
            var existing = SceneManager.GetSceneByName(view.Scene);
            while (existing.IsValid() && !existing.isLoaded)
                await Task.Yield();
            foreach (var root in Resources.FindObjectsOfTypeAll<EnvironmentUIRoot>())
            {
                var panorama = root.transform.Find(view.Path);
                if (panorama && root.gameObject.scene.isLoaded)
                    return Capture(root.transform, panorama);
            }

            // Unity registers the additive scene handle when queuing the load. Match that
            // handle so even a second copy of the same scene belongs to its own caller.
            var operation = SceneManager.LoadSceneAsync(view.Scene, LoadSceneMode.Additive);
            if (operation == null) throw new InvalidOperationException("Cannot load " + view.Scene);
            var owned = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            if (owned.name != view.Scene) throw new InvalidOperationException("Cannot identify " + view.Scene);
            var result = new TaskCompletionSource<Texture2D>();
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene != owned) return;
                SceneManager.sceneLoaded -= OnLoaded;
                Texture2D photo;
                try
                {
                    var roots = scene.GetRootGameObjects();
                    foreach (var root in roots) root.SetActive(false);
                    var stage = Array.Find(roots, go => go.GetComponent<EnvironmentUIRoot>());
                    var panorama = stage ? stage.transform.Find(view.Path) : null;
                    if (!panorama) throw new InvalidOperationException("Missing " + view.Path + " in " + scene.name);
                    photo = Capture(stage.transform, panorama);
                }
                catch (Exception ex) { result.SetException(ex); return; }
                finally { SceneManager.UnloadSceneAsync(scene); }
                result.SetResult(photo);
            }
            SceneManager.sceneLoaded += OnLoaded;
            return await result.Task;
        }

        private static Texture2D Capture(Transform root, Transform panorama)
        {
            const int width = CaptureWidth, height = CaptureHeight;
            var panelShader = Shader.Find("Unlit/Texture");
            var blurShader = Shader.Find("Hidden/FastBlur");
            if (!panelShader || !blurShader || !blurShader.isSupported)
                throw new InvalidOperationException("Menu panorama shaders are unavailable.");
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var scratch = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var camera = new GameObject("Menu panorama capture").AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.cullingMask = 0;
            camera.renderingPath = RenderingPath.Forward;
            // The default viewport retains the native 60-degree vertical field of view.
            camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(30f * Mathf.Deg2Rad) * height / DefaultViewHeight);
            camera.aspect = (float)width / height;
            camera.targetTexture = target;
            var unlit = new Material(panelShader);
            var blur = new Material(blurShader);
            var properties = new MaterialPropertyBlock();
            var draw = new CommandBuffer();
            Texture2D image = null;
            try
            {
                // The game's soft focus is baked into the panorama panels' emission maps.
                foreach (var renderer in panorama.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    var matrix = root.worldToLocalMatrix * renderer.localToWorldMatrix;
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < mesh.subMeshCount; i++)
                    {
                        properties.SetTexture("_MainTex", materials[i].GetTexture("_EmissionMap"));
                        draw.DrawMesh(mesh, matrix, unlit, i, 0, properties);
                    }
                }
                camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, draw);
                camera.Render();
                image = new Texture2D(width, height, TextureFormat.RGBA32, false);
                FillMissingSkyAndFloor(target, image);
                target.filterMode = scratch.filterMode = FilterMode.Bilinear;
                target.wrapMode = scratch.wrapMode = TextureWrapMode.Clamp;
                for (int pass = 1; pass <= 2; pass++)
                {
                    float radius = pass * 2.5f;
                    blur.SetVector("_Parameter", new Vector4(radius, -radius, 0f, 0f));
                    Graphics.Blit(target, scratch, blur, 1);
                    Graphics.Blit(scratch, target, blur, 2);
                }
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.wrapMode = TextureWrapMode.Clamp;
                image.Apply(false, true);
                return image;
            }
            catch
            {
                if (image) UnityEngine.Object.Destroy(image);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque, draw);
                draw.Release();
                UnityEngine.Object.Destroy(camera.gameObject);
                UnityEngine.Object.Destroy(unlit);
                UnityEngine.Object.Destroy(blur);
                RenderTexture.ReleaseTemporary(target);
                RenderTexture.ReleaseTemporary(scratch);
            }
        }

        // Woods and The Lab have open panorama meshes. Extend their last painted
        // texel into the overscan before blurring, so zooming out reveals no black rim.
        private static void FillMissingSkyAndFloor(RenderTexture target, Texture2D image)
        {
            int width = image.width, height = image.height;
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            var pixels = image.GetRawTextureData<Color32>();
            bool changed = false;
            for (int x = 0; x < width; x++)
            {
                int bottom = x, top = x + (height - 1) * width;
                if (pixels[bottom].a != 0 && pixels[top].a != 0) continue;
                while (bottom <= top && pixels[bottom].a == 0) bottom += width;
                if (bottom > top) continue;
                while (pixels[top].a == 0) top -= width;
                for (int i = bottom - width; i >= 0; i -= width) pixels[i] = pixels[bottom];
                for (int i = top + width; i < pixels.Length; i += width) pixels[i] = pixels[top];
                changed = true;
            }
            if (!changed) return;
            image.Apply(false, false);
            Graphics.Blit(image, target);
        }
    }
}
