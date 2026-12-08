using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadal.Art.Editor
{
    /// <summary>
    /// Создаёт материалы Сектора 2 (URP) и переназначает ими слоты FBX из Art/Models/Sector2.
    /// Запускается сам один раз (пока нет M_Water) либо из меню Hadal/Art/Setup Sector 2 Materials.
    /// </summary>
    public static class Sector2MaterialSetup
    {
        const string MatDir = "Assets/_Project/Art/Materials";
        const string FbxDir = "Assets/_Project/Art/Models/Sector2";

        [InitializeOnLoadMethod]
        static void AutoRun()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Water.mat") != null) return;
            EditorApplication.delayCall += Run;
        }

        [MenuItem("Hadal/Art/Setup Sector 2 Materials")]
        public static void Run()
        {
            Material steel = Lit("M_RustySteel", new Color(0.30f, 0.17f, 0.10f), 0.8f, 0.35f);
            Material grate = Lit("M_GrateFloor", new Color(0.10f, 0.12f, 0.12f), 0.7f, 0.3f);
            Material brass = Lit("M_Brass", new Color(0.62f, 0.45f, 0.16f), 0.9f, 0.6f);
            Material wood = Lit("M_Wood", new Color(0.33f, 0.22f, 0.12f), 0f, 0.1f);
            Material glass = Lit("M_CrackedGlass", new Color(0.45f, 0.70f, 0.75f, 0.35f), 0f, 0.95f, true);

            Shader waterShader = Shader.Find("Hadal/AquatisWater");
            if (waterShader == null)
            {
                Debug.LogWarning("Sector2MaterialSetup: шейдер Hadal/AquatisWater ещё не импортирован — запусти Hadal/Art/Setup Sector 2 Materials позже.");
                return;
            }
            Material water = GetOrCreate("M_Water", waterShader);

            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { FbxDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not ModelImporter imp) continue;
                Remap(imp, "M_RustySteel", steel);
                Remap(imp, "M_GrateFloor", grate);
                Remap(imp, "M_Brass", brass);
                Remap(imp, "M_Wood", wood);
                Remap(imp, "M_CrackedGlass", glass);
                Remap(imp, "M_Water", water);
                imp.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Sector2MaterialSetup: материалы созданы, FBX Сектора 2 перенастроены.");
        }

        static void Remap(ModelImporter imp, string slot, Material mat) =>
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);

        static Material GetOrCreate(string name, Shader shader)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Directory.CreateDirectory(MatDir);
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material Lit(string name, Color color, float metallic, float smooth, bool transparent = false)
        {
            Material m = GetOrCreate(name, Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
