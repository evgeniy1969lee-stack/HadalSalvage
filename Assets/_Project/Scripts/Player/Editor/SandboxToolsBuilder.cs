#if UNITY_EDITOR
using Hadal.Player;
using UnityEditor;
using UnityEngine;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>Собирает из примитивов тестовый шкафчик с жалюзийной створкой и мишень для гарпуна (только песочница).</summary>
    public static class SandboxToolsBuilder
    {
        const string MatDir = "Assets/_Project/Art/Materials";

        public static void Build(Transform parent)
        {
            Material metal = GetMaterial("M_Dev2_LockerMetal", new Color(0.22f, 0.27f, 0.3f));
            Material door = GetMaterial("M_Dev2_LockerDoor", new Color(0.3f, 0.36f, 0.34f));
            Material target = GetMaterial("M_Dev2_Target", new Color(0.6f, 0.15f, 0.12f));
            BuildLocker(parent, metal, door);
            BuildTarget(parent, target);
        }

        // Шкафчик: 0.8 x 2.0 x 0.6 м, у правой стены, фасад смотрит на -X (на игрока).
        static void BuildLocker(Transform parent, Material metal, Material doorMat)
        {
            var root = new GameObject("Debug_Locker").transform;
            root.SetParent(parent, false);
            root.position = new Vector3(1.0f, 0f, 5.0f);
            root.rotation = Quaternion.Euler(0f, -90f, 0f);   // локальный +Z смотрит наружу

            Part(root, "Back", new Vector3(0f, 1f, -0.28f), new Vector3(0.8f, 2f, 0.04f), metal);
            Part(root, "Side_L", new Vector3(-0.38f, 1f, 0f), new Vector3(0.04f, 2f, 0.6f), metal);
            Part(root, "Side_R", new Vector3(0.38f, 1f, 0f), new Vector3(0.04f, 2f, 0.6f), metal);
            Part(root, "Top", new Vector3(0f, 1.98f, 0f), new Vector3(0.8f, 0.04f, 0.6f), metal);
            Part(root, "Bottom", new Vector3(0f, 0.02f, 0f), new Vector3(0.8f, 0.04f, 0.6f), metal);

            // Створка: шарнир на левой кромке, жалюзи — наклонные пластины с зазорами между ними.
            var pivot = new GameObject("DoorPivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(-0.4f, 0f, 0.3f);
            Part(pivot, "Stile_L", new Vector3(0.02f, 1f, 0f), new Vector3(0.04f, 1.96f, 0.03f), doorMat);
            Part(pivot, "Stile_R", new Vector3(0.78f, 1f, 0f), new Vector3(0.04f, 1.96f, 0.03f), doorMat);
            for (int i = 0; i < 13; i++)
            {
                var slat = Part(pivot, "Slat_" + i, new Vector3(0.4f, 0.2f + i * 0.13f, 0f), new Vector3(0.72f, 0.07f, 0.012f), doorMat);
                slat.localRotation = Quaternion.Euler(-38f, 0f, 0f);
            }

            var point = new GameObject("HideCameraPoint").transform;
            point.SetParent(root, false);
            point.localPosition = new Vector3(0f, 1.6f, -0.05f);
            var exit = new GameObject("ExitPoint").transform;
            exit.SetParent(root, false);
            exit.localPosition = new Vector3(0f, 0.02f, 0.95f);

            var locker = root.gameObject.AddComponent<LockerHidable>();
            Set(locker, "hideCameraPoint", point);
            Set(locker, "exitPoint", exit);
            Set(locker, "doorPivot", pivot);
        }

        static void BuildTarget(Transform parent, Material mat)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Debug_HarpoonTarget";
            cube.transform.SetParent(parent, false);
            cube.transform.position = new Vector3(-0.6f, 1.2f, 10.5f);
            cube.transform.localScale = new Vector3(0.6f, 1.2f, 0.6f);
            cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
            cube.AddComponent<DebugDamageable>();
        }

        static Transform Part(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Material GetMaterial(string name, Color color)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
