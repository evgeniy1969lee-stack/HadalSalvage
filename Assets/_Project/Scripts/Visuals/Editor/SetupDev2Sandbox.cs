#if UNITY_EDITOR
using System.IO;
using Hadal.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>Tools/Hadal/SetupDev2Sandbox — проверяет окружение (URP, Cinemachine 3, Shader Graph, DOTween) и собирает
    /// эталонную сцену света Sandbox_Dev2.unity: комната 3.0 x 3.2 x 12 м, Global Volume, красная аварийная лампа, камера с фонарём.</summary>
    public static class SetupDev2Sandbox
    {
        const string ScenePath = "Assets/_Project/Scenes/Sandbox_Dev2.unity";
        const string MatDir = "Assets/_Project/Art/Materials";
        const string VolumeDir = "Assets/_Project/Art/Volumes";

        // Палитра: глубокий тёмный teal, аварийный красный, потёртая латунь.
        static readonly Color Teal = new Color(0.02f, 0.10f, 0.12f);
        static readonly Color FogTeal = new Color(0.03f, 0.13f, 0.15f);

        [MenuItem("Tools/Hadal/SetupDev2Sandbox")]
        public static void Run()
        {
            CheckEnvironment();
            EnsureDir(MatDir); EnsureDir(VolumeDir); EnsureDir("Assets/_Project/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            var wallMat = MakeMat("M_Sandbox_Wall", new Color(0.16f, 0.17f, 0.17f), 0.75f, 0.5f, null);
            var floorMat = MakeMat("M_Sandbox_Floor", new Color(0.08f, 0.09f, 0.09f), 0.6f, 0.8f, null);
            var lampMat = MakeMat("M_Sandbox_LampGlass", new Color(0.3f, 0.02f, 0.01f), 0.2f, 0f, new Color(1f, 0.1f, 0.04f) * 2f);

            BuildRoom(wallMat, floorMat);
            BuildEmergencyLamp(lampMat);
            BuildVolume();
            BuildCamera();
            SetupRenderSettings();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Hadal] Sandbox_Dev2 собрана: " + ScenePath);
        }

        // ------------------------------------------------------------------ проверка окружения (п.1 Задачи 0)
        static void CheckEnvironment()
        {
            var rp = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
            bool urp = rp is UniversalRenderPipelineAsset;
            Report("Unity " + Application.unityVersion, true);
            Report("URP активен (" + (rp != null ? rp.GetType().Name : "нет pipeline-ассета") + ")", urp);
            Report("Cinemachine 3", System.Type.GetType("Unity.Cinemachine.CinemachineCamera, Unity.Cinemachine") != null);
            Report("Shader Graph", System.Type.GetType("UnityEditor.ShaderGraph.GraphData, Unity.ShaderGraph.Editor") != null);
            Report("DOTween (нужен для Задач 3+, ставится вручную из Asset Store)", System.Type.GetType("DG.Tweening.DOTween, DOTween") != null
                || System.Type.GetType("DG.Tweening.DOTween, DOTween.Modules") != null);
        }

        static void Report(string what, bool ok)
        {
            if (ok) Debug.Log("[Hadal] OK: " + what); else Debug.LogWarning("[Hadal] НЕТ: " + what);
        }

        // ------------------------------------------------------------------ сцена
        static void BuildRoom(Material wall, Material floor)
        {
            var root = new GameObject("Room_3x3.2x12").transform;
            // Внутри: X -1.5..1.5, Y 0..3.2, Z 0..12. Толщина оболочки 0.2.
            Cube(root, "Floor", new Vector3(0, -0.1f, 6), new Vector3(3.4f, 0.2f, 12.4f), floor);
            Cube(root, "Ceiling", new Vector3(0, 3.3f, 6), new Vector3(3.4f, 0.2f, 12.4f), wall);
            Cube(root, "Wall_L", new Vector3(-1.6f, 1.6f, 6), new Vector3(0.2f, 3.2f, 12.4f), wall);
            Cube(root, "Wall_R", new Vector3(1.6f, 1.6f, 6), new Vector3(0.2f, 3.2f, 12.4f), wall);
            Cube(root, "Wall_Start", new Vector3(0, 1.6f, -0.1f), new Vector3(3.0f, 3.2f, 0.2f), wall);
            Cube(root, "Wall_End", new Vector3(0, 1.6f, 12.1f), new Vector3(3.0f, 3.2f, 0.2f), wall);
            for (int i = 1; i <= 5; i++) // силовые рёбра для читаемости света
            {
                float z = i * 2f;
                Cube(root, "Rib_L_" + i, new Vector3(-1.4f, 1.6f, z), new Vector3(0.2f, 3.2f, 0.3f), wall);
                Cube(root, "Rib_R_" + i, new Vector3(1.4f, 1.6f, z), new Vector3(0.2f, 3.2f, 0.3f), wall);
            }
            Cube(root, "Crate_Test", new Vector3(0.7f, 0.4f, 7f), new Vector3(0.8f, 0.8f, 0.8f), wall);
        }

        static void BuildEmergencyLamp(Material glass)
        {
            var lamp = new GameObject("EmergencyLamp_Red");
            lamp.transform.position = new Vector3(0f, 2.9f, 6f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "Glass";
            body.transform.SetParent(lamp.transform, false);
            body.transform.localScale = Vector3.one * 0.22f;
            body.GetComponent<MeshRenderer>().sharedMaterial = glass;
            Object.DestroyImmediate(body.GetComponent<Collider>());

            var l = new GameObject("RedPointLight").AddComponent<Light>();
            l.transform.SetParent(lamp.transform, false);
            l.type = LightType.Point; l.color = new Color(1f, 0.12f, 0.05f);
            l.range = 9f; l.intensity = 6f; l.shadows = LightShadows.None;

            var flicker = lamp.AddComponent<EmergencyLampFlicker>();
            var so = new SerializedObject(flicker);
            so.FindProperty("lampLight").objectReferenceValue = l;
            so.FindProperty("lampRenderer").objectReferenceValue = body.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildVolume()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var path = VolumeDir + "/VP_Sandbox_Abyss.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f); bloom.intensity.Override(1.6f); bloom.scatter.Override(0.7f);
            bloom.tint.Override(new Color(0.8f, 1f, 1f));
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.35f); vig.smoothness.Override(0.5f); vig.color.Override(Color.black);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.15f); ca.contrast.Override(16f); ca.saturation.Override(-15f);
            ca.colorFilter.Override(new Color(0.75f, 0.95f, 1f));
            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.2f);

            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var go = new GameObject("Global Volume");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;
        }

        static void BuildCamera()
        {
            var cam = new GameObject("TestCamera");
            cam.tag = "MainCamera";
            cam.transform.position = new Vector3(0f, 1.6f, 0.6f);
            var c = cam.AddComponent<Camera>();
            c.fieldOfView = 75f; c.nearClipPlane = 0.05f; c.farClipPlane = 80f;
            c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Teal;
            cam.AddComponent<AudioListener>();
            cam.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            cam.AddComponent<SandboxFlyCam>();

            var fl = new GameObject("Flashlight").AddComponent<Light>();
            fl.transform.SetParent(cam.transform, false);
            fl.type = LightType.Spot; fl.range = 14f; fl.spotAngle = 52f; fl.innerSpotAngle = 20f;
            fl.intensity = 12f; fl.color = new Color(0.85f, 0.97f, 1f); fl.shadows = LightShadows.Soft;
        }

        static void SetupRenderSettings()
        {
            // URP не имеет встроенного Volumetric Fog — используем экспоненциальный туман; объёмный свет позже отдельным RenderFeature.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogTeal;
            RenderSettings.fogDensity = 0.045f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.02f, 0.05f, 0.06f);
            RenderSettings.skybox = null;
        }

        static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name; g.transform.SetParent(parent, false);
            g.transform.position = pos; g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return g;
        }

        static Material MakeMat(string name, Color baseColor, float smooth, float metal, Color? emission)
        {
            var path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureDir(string assetPath)
        {
            if (!Directory.Exists(assetPath)) Directory.CreateDirectory(assetPath);
        }
    }
}
#endif
