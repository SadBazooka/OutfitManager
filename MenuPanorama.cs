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
        private static readonly (string Name, string Scene, string Path)[] views = {
            ("Factory", "EnvironmentUISceneFactory", "FactoryLayout/panorama"),
            ("Woods", "EnvironmentUISceneWood", "WoodsLayout/panorama"),
            ("The Lab", "EnvironmentUISceneLab", "LabaLayout/panorama")
        };
        internal static readonly string[] Names = Array.ConvertAll(views, view => view.Name);
        private static readonly Task<Texture2D>[] pictures = new Task<Texture2D>[views.Length];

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
            const int width = 384, height = 216;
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
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;
            camera.renderingPath = RenderingPath.Forward;
            camera.fieldOfView = 60f;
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
                image = new Texture2D(width, height, TextureFormat.RGB24, false);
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
    }
}
