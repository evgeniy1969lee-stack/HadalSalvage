#if UNITY_EDITOR
using HadalSalvage.Core;
using Hadal.UI;
using Hadal.UI.Debugging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>
    /// Задача 8: пауза и настройки — на PlayerRig (префаб), настенный ЭЛТ-терминал подлодки — в открытую сцену перед игроком
    /// (с отладочной экономикой, если настоящей ISubmarineEconomy в сцене нет). Идемпотентно.
    /// Меню Tools/Hadal/Add Menus And Terminal; <see cref="Add"/> вызывается из CreatePlayerRig.
    /// </summary>
    public static class Task8UIBuilder
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Player/PlayerRig.prefab";
        const string TerminalName = "SubmarineTerminal";

        public static void Add(GameObject root)
        {
            if (root.GetComponent<SettingsMenuUI>() == null) root.AddComponent<SettingsMenuUI>();
            var pause = root.GetComponent<PauseMenuUI>();
            if (pause == null) pause = root.AddComponent<PauseMenuUI>();
            Task3ToolsBuilder.Set(pause, "settings", root.GetComponent<SettingsMenuUI>());
        }

        [MenuItem("Tools/Hadal/Add Menus And Terminal")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Hadal] Сначала выйдите из Play Mode."); return; }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                try { Add(contents); PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath); }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            else Debug.LogWarning("[Hadal] Нет префаба " + PrefabPath);

            Transform player = Object.FindFirstObjectByType<Hadal.Player.PlayerInputReader>()?.transform;
            Vector3 origin = player != null ? player.position : Vector3.zero;
            Vector3 forward = player != null ? Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            BuildTerminal(null, origin + forward * 2.2f + Vector3.up * 1.45f, Quaternion.LookRotation(-forward, Vector3.up), true);

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Hadal] Пауза/настройки добавлены в PlayerRig, терминал подлодки поставлен в {scene.name}.");
        }

        /// <summary>Монитор на стене: корпус, экран со свечением, зелёный свет, коллайдер для луча взаимодействия.</summary>
        public static GameObject BuildTerminal(Transform parent, Vector3 position, Quaternion rotation, bool replace)
        {
            var existing = Object.FindFirstObjectByType<SubmarineTerminalUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                if (!replace) return existing.gameObject;
                Object.DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject(TerminalName);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);

            Material body = Task3ToolsBuilder.Lit("M_Dev2_TerminalBody", new Color(0.16f, 0.14f, 0.1f), 0.35f);
            Material screen = Task3ToolsBuilder.Lit("M_Dev2_TerminalScreen", new Color(0.02f, 0.08f, 0.05f), 0.9f);
            screen.EnableKeyword("_EMISSION");
            screen.SetColor("_EmissionColor", new Color(0.2f, 1f, 0.45f) * 1.6f);
            screen.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(screen);

            // Ось +Z монитора смотрит на игрока; корпус — «пузатый» ЭЛТ, утопленный в стену за ним.
            Task3ToolsBuilder.Part(root.transform, "Housing", PrimitiveType.Cube, new Vector3(0f, 0f, -0.18f), new Vector3(0.82f, 0.64f, 0.42f), body);
            Task3ToolsBuilder.Part(root.transform, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.04f), new Vector3(0.86f, 0.06f, 0.16f), body);
            Task3ToolsBuilder.Part(root.transform, "Screen", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.035f), new Vector3(0.62f, 0.46f, 0.02f), screen);
            Task3ToolsBuilder.Part(root.transform, "Keyboard", PrimitiveType.Cube, new Vector3(0f, -0.4f, 0.16f), new Vector3(0.7f, 0.05f, 0.26f), body);
            foreach (Collider c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.05f, -0.06f);
            box.size = new Vector3(0.9f, 0.9f, 0.5f);

            var lightGo = new GameObject("ScreenGlow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 2.6f; light.intensity = 1.2f;
            light.color = new Color(0.35f, 1f, 0.55f); light.shadows = LightShadows.None;

            var terminal = root.AddComponent<SubmarineTerminalUI>();
            if (!HasEconomy()) Task3ToolsBuilder.Set(terminal, "economySource", root.AddComponent<DebugSubmarineEconomy>());
            return root;
        }

        static bool HasEconomy()
        {
            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mb is ISubmarineEconomy) return true;
            return false;
        }
    }
}
#endif
