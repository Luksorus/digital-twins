using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Editor-only preparation tool. Does not build the city or alter the build scene list.
public static class UnityAssetPreparation
{
    const string Root = "Assets/ThirdParty/Kenney";
    const string TestRoot = "Assets/Preparation";
    static readonly string Output = Path.GetFullPath("../practical-04-05/verification");

    public static void OpenSample()
    {
        EditorSceneManager.OpenScene(TestRoot + "/KenneyURPSample.unity");
        EditorApplication.ExecuteMenuItem("Window/General/Game");
    }

    [MenuItem("VirtualCity/Preparation/Capture game view _F9")]
    public static void CaptureGameView()
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play Mode before capture");
        Directory.CreateDirectory(Output);
        ScreenCapture.CaptureScreenshot(Path.Combine(Output, "urp-playmode.png"));
        File.WriteAllText(Path.Combine(Output, "playmode-capture.txt"),
            "Capture requested in Unity Play Mode\nUTC: " + DateTime.UtcNow.ToString("O") +
            "\nEditor: " + Application.unityVersion + "\nGraphics: " + SystemInfo.graphicsDeviceType +
            "\nScene: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path +
            "\nFrame: " + Time.frameCount + "\nImage: urp-playmode.png\n");
        Debug.Log("VIRTUALCITY_PLAYMODE_CAPTURE_REQUESTED");
    }

    [MenuItem("VirtualCity/Preparation/Create and verify asset sample")]
    public static void Run()
    {
        Directory.CreateDirectory(Output);
        var report = new StringBuilder();
        try
        {
            report.AppendLine("Unity asset preparation verification");
            report.AppendLine("UTC: " + DateTime.UtcNow.ToString("O"));
            report.AppendLine("Editor: " + Application.unityVersion);
            report.AppendLine("Graphics: " + SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || !shader.isSupported) throw new Exception("URP Lit shader missing or unsupported");
            // Use synchronous compilation; batch captures still require visual review.
            ShaderUtil.allowAsyncCompilation = false;
            var pipeline = QualitySettings.renderPipeline != null
                ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
            if (!(pipeline is UniversalRenderPipelineAsset)) throw new Exception("Active quality does not use URP");
            report.AppendLine("Render pipeline: " + pipeline.name + " / " + pipeline.GetType().FullName);

            Directory.CreateDirectory(TestRoot + "/Materials");
            var paths = AssetDatabase.FindAssets("t:Model", new[] {Root})
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToArray();
            if (paths.Length != 542) throw new Exception("Expected 542 FBX files, found " + paths.Length);
            int remaps = 0;
            foreach (var path in paths)
            {
                var pack = path.Substring(Root.Length + 1).Split('/')[0];
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/" + pack + "/Models/Textures/colormap.png");
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                bool changed = false;
                foreach (var source in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                {
                    var safeName = string.Concat(source.name.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_'));
                    var folder = Root + "/" + pack + "/Materials";
                    Directory.CreateDirectory(folder);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    var materialPath = folder + "/" + safeName + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                    if (material == null)
                    {
                        material = new Material(shader) {name = safeName};
                        material.SetColor("_BaseColor", texture != null ? Color.white : source.color);
                        if (texture != null) material.SetTexture("_BaseMap", texture);
                        material.SetFloat("_Smoothness", 0.15f);
                        AssetDatabase.CreateAsset(material, materialPath);
                    }
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), material);
                    changed = true;
                    remaps++;
                }
                if (changed) importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            report.AppendLine("Imported FBX: " + paths.Length);
            report.AppendLine("Material remaps assigned this run: " + remaps);
            int rendererCount = 0;
            foreach (var path in paths)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) throw new Exception("Model did not import: " + path);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    rendererCount++;
                    foreach (var material in renderer.sharedMaterials)
                    {
                        if (material == null || material.shader != shader) throw new Exception("Non-URP or missing material: " + path);
                        if (!path.Contains("/Nature/") && material.GetTexture("_BaseMap") == null)
                            throw new Exception("Missing color texture: " + path);
                    }
                }
            }
            report.AppendLine("Renderer material check: PASS (" + rendererCount + " renderers)");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.68f, 0.74f);
            RenderSettings.fog = false;
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.7f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(45, -35, 0);
            RenderSettings.sun = light;
            var groundMat = new Material(shader) {name = "SampleGround"};
            groundMat.color = new Color(0.32f, 0.39f, 0.42f);
            groundMat.SetFloat("_Smoothness", 0.1f);
            var groundMatPath = TestRoot + "/Materials/SampleGround.mat";
            var existingGroundMat = AssetDatabase.LoadAssetAtPath<Material>(groundMatPath);
            if (existingGroundMat == null) AssetDatabase.CreateAsset(groundMat, groundMatPath);
            else { UnityEngine.Object.DestroyImmediate(groundMat); groundMat = existingGroundMat; }
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Sample display ground (not city layout)";
            ground.transform.localScale = new Vector3(3.6f, 1, 2.8f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            Place("Roads", "road-straight", new Vector3(-9, 0, -6), 7, false, report);
            Place("Suburban", "building-type-a", new Vector3(-10, 0, 4), 5, true, report);
            Place("Commercial", "building-a", new Vector3(0, 0, 4), 7, true, report);
            Place("Industrial", "building-a", new Vector3(10, 0, 4), 5, true, report);
            Place("Nature", "tree_oak", new Vector3(7, 0, -6), 5, true, report);

            var camera = new GameObject("Sample Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(25, 26, -36);
            camera.transform.LookAt(new Vector3(0, 1.5f, 0));
            camera.orthographic = true;
            camera.orthographicSize = 18.5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 150;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.16f, 0.21f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            camera.gameObject.AddComponent<AudioListener>();
            var scenePath = TestRoot + "/KenneyURPSample.unity";
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), scenePath);
            report.AppendLine("Scene saved: " + scenePath);
            AssetDatabase.SaveAssets();

            var target = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest {destination = target};
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new Exception("URP camera render request not supported");
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var capture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            capture.Apply();
            File.WriteAllBytes(Path.Combine(Output, "urp-sample-render.png"), capture.EncodeToPNG());
            int magenta = capture.GetPixels32().Count(c => c.r > 200 && c.b > 200 && c.g < 70);
            report.AppendLine("Rendered image: 1600x1000, urp-sample-render.png");
            report.AppendLine("Magenta candidate pixels: " + magenta + " / " + (target.width * target.height));
            report.AppendLine("Pixel scan is supplemental; visual inspection must be recorded separately.");
            RenderTexture.active = previous;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(capture);
            report.AppendLine("Automated import/material-reference checks: PASS");
            report.AppendLine("Batch render visual result: REQUIRES REVIEW (not an automatic visual pass)");
            report.AppendLine("City layout, collisions and gameplay: NOT TESTED (outside this preparation task)");
            File.WriteAllText(Path.Combine(Output, "unity-asset-check.txt"), report.ToString());
            Debug.Log("VIRTUALCITY_ASSET_PREPARATION_PASS\n" + report);
        }
        catch (Exception ex)
        {
            report.AppendLine("FAILED: " + ex);
            File.WriteAllText(Path.Combine(Output, "unity-asset-check.txt"), report.ToString());
            Debug.LogException(ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw;
        }
    }

    static void Place(string pack, string modelName, Vector3 position, float size, bool useHeight, StringBuilder report)
    {
        string path = Root + "/" + pack + "/Models/" + modelName + ".fbx";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new Exception("Sample model missing: " + path);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = pack + " - " + modelName;
        var renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) throw new Exception("No sample renderers: " + path);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
        report.AppendLine(pack + " original bounds: " + bounds.size.ToString("F4"));
        float factor = size / (useHeight ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.z));
        instance.transform.localScale *= factor;
        bounds = renderers[0].bounds;
        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
        instance.transform.position += position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) + Vector3.up * 0.03f;
        report.AppendLine(pack + " display scale factor: " + factor.ToString("F4") + " (sample display only)");
    }
}
