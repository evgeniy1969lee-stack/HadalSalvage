using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HadalSalvage.EditorTools
{
    /// <summary>
    /// Creates clean empty sandbox scenes for Dev 1 and Dev 2 via Unity's EditorSceneManager
    /// (never hand-editing .unity YAML). Run from menu "Hadal/Setup Sandbox Scenes"
    /// or via CLI: -executeMethod HadalSalvage.EditorTools.SandboxSceneSetupTool.CreateSandboxScenes
    /// </summary>
    public static class SandboxSceneSetupTool
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string Dev1ScenePath = ScenesFolder + "/Sandbox_Dev1.unity";
        private const string Dev2ScenePath = ScenesFolder + "/Sandbox_Dev2.unity";

        [MenuItem("Hadal/Setup Sandbox Scenes")]
        public static void CreateSandboxScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            EnsureFolderExists(ScenesFolder);

            int createdCount = 0;
            if (CreateSceneIfMissing(Dev1ScenePath))
            {
                createdCount++;
            }

            if (CreateSceneIfMissing(Dev2ScenePath))
            {
                createdCount++;
            }

            AssetDatabase.Refresh();

            if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
            else if (File.Exists(Dev1ScenePath))
            {
                EditorSceneManager.OpenScene(Dev1ScenePath, OpenSceneMode.Single);
            }

            Debug.Log($"[HadalSalvage] Sandbox scene setup complete. Created {createdCount} new scene(s).");
        }

        private static bool CreateSceneIfMissing(string sceneAssetPath)
        {
            if (File.Exists(sceneAssetPath))
            {
                Debug.Log($"[HadalSalvage] Scene already exists, skipping: {sceneAssetPath}");
                return false;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            bool saved = EditorSceneManager.SaveScene(scene, sceneAssetPath);
            if (!saved)
            {
                Debug.LogError($"[HadalSalvage] Failed to save scene: {sceneAssetPath}");
            }

            return saved;
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
            {
                return;
            }

            string[] segments = assetFolderPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }

                current = next;
            }
        }
    }
}
