using System.IO;
using Hadal.Player;
using Hadal.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hadal.Art.Editor
{
    /// <summary>
    /// Hadal/Art/Build Sector 2 Prefabs: собирает из FBX префабы Prefabs/RoomArt (корень + вложенная модель, коллайдеры,
    /// шкаф с LockerHidable, аварийная лампа с мерцанием) и расставляет их витриной в Sandbox_Dev2.
    /// Повторный запуск пересобирает префабы и витрину. Все модули уходят вглубь по -Z (вход в начале координат).
    /// </summary>
    public static class Sector2PrefabBuilder
    {
        const string FbxDir = "Assets/_Project/Art/Models/Sector2";
        const string PrefabDir = "Assets/_Project/Prefabs/RoomArt";
        const string GlassPath = "Assets/_Project/Art/Materials/M_CrackedGlass.mat";
        const string ShowcaseName = "Sector2_Showcase";

        [MenuItem("Hadal/Art/Build Sector 2 Prefabs")]
        public static void Run()
        {
            Directory.CreateDirectory(PrefabDir);
            EnableGlassEmission();

            string[] statics = { "Corridor_Straight_4m", "Corridor_Window_4m", "Corridor_Corner_L", "Corridor_T_Junction", "Room_PowerBay_8x8" };
            foreach (string n in statics) Save(n, BuildStatic(n));
            Save("Prop_Crate_Aquatis", BuildCrate());
            Save("Prop_EmergencyLight", BuildLamp());
            Save("Prop_Locker", BuildLocker());

            AssetDatabase.SaveAssets();
            PlaceShowcase();
            Debug.Log("[Hadal] Префабы Сектора 2 собраны в " + PrefabDir + ", витрина " + ShowcaseName + " поставлена в Sandbox_Dev2.");
        }

        // ------------------------------------------------------------------ префабы
        static GameObject Root(string name, out GameObject model)
        {
            var root = new GameObject(name);
            model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{FbxDir}/{name}.fbx"));
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            return root;
        }

        // Коридоры и зал: статика с точными MeshCollider; вода и стекло без своих коллайдеров не разделить, стекло в общем меше.
        static GameObject BuildStatic(string name)
        {
            var root = Root(name, out var model);
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                // Вода на полу внутри отсеков убрана (решение 2026-12-08): корпус держит давление, внутри сухо.
                if (mf.name.EndsWith("_Water")) { mf.gameObject.SetActive(false); continue; }
                mf.gameObject.AddComponent<MeshCollider>();
            }
            SetStatic(root);
            return root;
        }

        static GameObject BuildCrate()
        {
            var root = Root("Prop_Crate_Aquatis", out _);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.43f, 0f); box.size = new Vector3(1.05f, 0.85f, 1.05f);
            SetStatic(root);
            return root;
        }

        static GameObject BuildLamp()
        {
            var root = Root("Prop_EmergencyLight", out var model);
            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.3f);   // чуть перед линзой
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 7f; light.color = new Color(1f, 0.12f, 0.05f);
            light.intensity = 0f; light.shadows = LightShadows.None;

            var lens = model.transform.Find("Prop_EmergencyLight_Lens");
            var flicker = root.AddComponent<EmergencyLampFlicker>();
            Set(flicker, "lampLight", light);
            Set(flicker, "lampRenderer", lens != null ? lens.GetComponent<Renderer>() : null);
            return root;
        }

        // Шкаф: фасад смотрит на -Z, шарнир створки слева (x=-0.42), створка открывается на себя, поэтому знак углов плюс.
        static GameObject BuildLocker()
        {
            var root = Root("Prop_Locker", out var model);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1f, 0f); box.size = new Vector3(0.9f, 2f, 0.6f);

            var point = new GameObject("HideCameraPoint").transform;
            point.SetParent(root.transform, false);
            point.localPosition = new Vector3(0f, 1.55f, 0.02f);
            point.localRotation = Quaternion.LookRotation(Vector3.back);   // смотрит наружу, сквозь створку
            var exit = new GameObject("ExitPoint").transform;
            exit.SetParent(root.transform, false);
            exit.localPosition = new Vector3(0f, 0.02f, -0.95f);

            var locker = root.AddComponent<LockerHidable>();
            Set(locker, "hideCameraPoint", point);
            Set(locker, "exitPoint", exit);
            Set(locker, "doorPivot", model.transform.Find("Prop_Locker_Door"));
            var so = new SerializedObject(locker);
            so.FindProperty("openAngle").floatValue = 105f;
            so.FindProperty("ajarAngle").floatValue = 4f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        static void Save(string name, GameObject root)
        {
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(root);
        }

        static void SetStatic(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
        }

        // Линза лампы делит материал с окнами: включаем ключ эмиссии (цвет по умолчанию чёрный, окна не светятся).
        static void EnableGlassEmission()
        {
            var glass = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
            if (glass == null) return;
            glass.EnableKeyword("_EMISSION");
            glass.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(glass);
        }

        // ------------------------------------------------------------------ витрина
        static void PlaceShowcase()
        {
            Scene scene = SceneManager.GetSceneByName("Sandbox_Dev2");
            if (!scene.IsValid() || !scene.isLoaded) { Debug.LogWarning("[Hadal] Sandbox_Dev2 не открыта: витрина не поставлена."); return; }
            foreach (var go in scene.GetRootGameObjects()) if (go.name == ShowcaseName) Object.DestroyImmediate(go);

            var root = new GameObject(ShowcaseName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(40f, 0f, 0f);   // в стороне от игрока и тестовых объектов

            // Ряд модулей вдоль X; каждый уходит от входа к -Z.
            string[] row = { "Corridor_Straight_4m", "Corridor_Window_4m", "Corridor_Corner_L", "Corridor_T_Junction" };
            for (int i = 0; i < row.Length; i++) Spawn(row[i], root.transform, new Vector3(i * 6f, 0f, 0f));
            Spawn("Room_PowerBay_8x8", root.transform, new Vector3(0f, 0f, -14f));

            // Пропсы внутри первого коридора.
            Spawn("Prop_Locker", root.transform, new Vector3(1.1f, 0f, -1.2f), 90f);
            Spawn("Prop_Crate_Aquatis", root.transform, new Vector3(-0.9f, 0f, -2.6f), 20f);
            Spawn("Prop_EmergencyLight", root.transform, new Vector3(0f, 3.0f, -1.9f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void Spawn(string name, Transform parent, Vector3 pos, float yaw = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
