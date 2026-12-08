#if UNITY_EDITOR
using Hadal.Audio;
using Hadal.Tools;
using Hadal.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>
    /// Ставит звук Задачи 7: аудио-компоненты на PlayerRig (префаб), петли на шашку и аварийные лампы (префабы),
    /// AudioAmbienceDirector в сцену. Идемпотентно. Меню Tools/Hadal/Add Audio To Scene;
    /// Add / AddAmbience вызываются из CreatePlayerRig и сборщиков сцен.
    /// </summary>
    public static class Task7AudioBuilder
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Player/PlayerRig.prefab";
        const string FlarePath = "Assets/_Project/Prefabs/Player/Flare.prefab";
        const string RoomArtDir = "Assets/_Project/Prefabs/RoomArt";
        const string AmbienceName = "Audio_Ambience";

        public static void Add(GameObject root)
        {
            Ensure<PlayerAudioController>(root);
            Ensure<ToolAudio>(root);
            Ensure<PlayerMovementAudio>(root);
            Ensure<InteractionAudio>(root);
        }

        static void Ensure<T>(GameObject root) where T : Component
        {
            if (root.GetComponent<T>() == null) root.AddComponent<T>();
        }

        /// <summary>Ставит режиссёра эмбиента. replace = true пересоздаёт его, чтобы подтянуть новые звуки по умолчанию.</summary>
        public static void AddAmbience(Transform parent = null, bool replace = false)
        {
            var existing = Object.FindFirstObjectByType<AudioAmbienceDirector>(FindObjectsInactive.Include);
            if (existing != null)
            {
                if (!replace) return;
                if (parent == null) parent = existing.transform.parent;
                Object.DestroyImmediate(existing.gameObject);
            }
            var go = new GameObject(AmbienceName);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<AudioAmbienceDirector>();
        }

        [MenuItem("Tools/Hadal/Add Audio To Scene")]
        public static void Apply()
        {
            EditPrefab(PrefabPath, Add);
            EditPrefab(FlarePath, go => AddLoop(go.GetComponentInChildren<FlareProjectile>(true)?.gameObject, AudioEvents.FlareBurn));
            int lamps = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { RoomArtDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponentInChildren<EmergencyLampFlicker>(true) == null) continue;
                EditPrefab(path, go =>
                {
                    foreach (EmergencyLampFlicker lamp in go.GetComponentsInChildren<EmergencyLampFlicker>(true)) AddLoop(lamp.gameObject, AudioEvents.LampBuzz);
                });
                lamps++;
            }

            AddAmbience(null, true);
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Hadal] Аудио добавлено: компоненты на PlayerRig, горение шашки, гудение ламп ({lamps} префаб.), {AmbienceName} в сцене {scene.name}.");
        }

        static void AddLoop(GameObject go, string eventPath)
        {
            if (go == null) return;
            var loop = go.GetComponent<AudioLoopEmitter>();
            if (loop == null) loop = go.AddComponent<AudioLoopEmitter>();
            loop.EventPath = eventPath;
        }

        static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[Hadal] Нет префаба " + path); return; }
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }
    }
}
#endif
