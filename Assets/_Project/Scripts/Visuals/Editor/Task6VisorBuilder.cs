#if UNITY_EDITOR
using Hadal.Player;
using Hadal.UI;
using Hadal.Visuals;
using Hadal.Visuals.Debugging;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>
    /// Собирает визор Задачи 6 на основной камере PlayerRig: стекло (меш-чаша + M_VisorGlass), строку O2/глубины (TMP)
    /// и SuitVisorController. Вызывается из CreatePlayerRig; BuildSandbox добавляет отладку F10/F11/F12.
    /// </summary>
    public static class Task6VisorBuilder
    {
        const string MatPath = "Assets/_Project/Art/Materials/M_VisorGlass.mat";
        const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        public static SuitVisorController Add(GameObject root, GameObject camGo, Camera cam)
        {
            VisorTextureBaker.EnsureBaked();

            var visor = new GameObject("Visor");
            visor.transform.SetParent(camGo.transform, false);

            var glassGo = new GameObject("VisorGlass");
            glassGo.transform.SetParent(visor.transform, false);
            var filter = glassGo.AddComponent<MeshFilter>();        // меш строит SuitVisorController под near plane камеры
            var glass = glassGo.AddComponent<MeshRenderer>();
            glass.sharedMaterial = MakeMaterial();
            Quiet(glass);

            VisorReadout readout = MakeReadout(visor.transform, cam);

            var ctrl = visor.AddComponent<SuitVisorController>();
            Task3ToolsBuilder.Set(ctrl, "viewCamera", cam);
            Task3ToolsBuilder.Set(ctrl, "glassMesh", filter);
            Task3ToolsBuilder.Set(ctrl, "glassRenderer", glass);
            Task3ToolsBuilder.Set(ctrl, "readout", readout);
            Task3ToolsBuilder.Set(ctrl, "breath", root.GetComponentInChildren<BreathHoldController>(true));
            Task3ToolsBuilder.Set(ctrl, "cameraRig", root.GetComponentInChildren<PlayerCameraRig>(true));
            return ctrl;
        }

        public static void BuildSandbox(Transform parent)
        {
            var go = new GameObject("Debug_Visor");
            go.transform.SetParent(parent, false);
            go.AddComponent<DebugVisorVitals>();
        }

        static VisorReadout MakeReadout(Transform parent, Camera cam)
        {
            var go = new GameObject("VisorReadout");
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshPro>();
            TMP_FontAsset font = LoadFont();
            if (font != null) tmp.font = font;
            else Debug.LogWarning("[Hadal] Нет шрифта TMP: Window → TextMeshPro → Import TMP Essential Resources, затем пересобери PlayerRig.");
            tmp.fontSize = 10f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 6f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.alignment = TextAlignmentOptions.BottomRight;
            tmp.rectTransform.pivot = new Vector2(1f, 0f);
            tmp.rectTransform.sizeDelta = new Vector2(40f, 2f);
            tmp.text = "O2: 100% | DEPTH: 400m";
            Quiet(go.GetComponent<MeshRenderer>());

            var readout = go.AddComponent<VisorReadout>();
            Task3ToolsBuilder.Set(readout, "viewCamera", cam);
            return readout;
        }

        static TMP_FontAsset LoadFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font != null) return font;
            TMP_PackageResourceImporter.ImportResources(true, false, false);   // TMP Essential Resources (шрифт, шейдеры, настройки)
            AssetDatabase.Refresh();
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        }

        // Если материал уже есть (например, его перевели на Shader Graph), шейдер не трогаем: только текстуры и очередь.
        static Material MakeMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Hadal/VisorGlass"));
                AssetDatabase.CreateAsset(m, MatPath);
            }
            m.SetTexture("_DropsTex", AssetDatabase.LoadAssetAtPath<Texture2D>(VisorTextureBaker.DropsPath));
            m.SetTexture("_CrackTex", AssetDatabase.LoadAssetAtPath<Texture2D>(VisorTextureBaker.CracksPath));
            m.renderQueue = (int)RenderQueue.Transparent + 50;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
        }
    }
}
#endif
