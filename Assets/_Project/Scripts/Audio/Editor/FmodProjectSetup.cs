#if UNITY_EDITOR && HADAL_FMOD
using FMODUnity;
using UnityEditor;
using UnityEngine;

namespace Hadal.Audio.Editor
{
    /// <summary>
    /// Прописывает в FMOD Settings путь к проекту Studio из репозитория (FMODProject/HadalSalvage) и банкам в Build/.
    /// Сам плагин FMOD for Unity в git не лежит (лицензия FMOD запрещает публичную раздачу), поэтому на новой машине его качают с fmod.com,
    /// а пути выставляются автоматически один раз; вручную — меню Tools/Hadal/Setup FMOD Paths.
    /// </summary>
    [InitializeOnLoad]
    static class FmodProjectSetup
    {
        const string ProjectPath = "FMODProject/HadalSalvage/HadalSalvage.fspro";
        const string BankPath = "FMODProject/HadalSalvage/Build";

        // Settings нельзя трогать из InitializeOnLoad (EditorSettings ещё не готов), поэтому откладываем.
        static FmodProjectSetup() => EditorApplication.delayCall += AutoApply;

        static void AutoApply()
        {
            try
            {
                Settings s = Settings.Instance;
                if (s != null && string.IsNullOrEmpty(s.SourceProjectPath)) Apply(false);
            }
            catch (System.Exception e) { Debug.LogWarning("[Hadal/Audio] Авто-настройка FMOD не удалась: " + e.Message); }
        }

        [MenuItem("Tools/Hadal/Setup FMOD Paths")]
        static void ApplyMenu() => Apply(true);

        static void Apply(bool verbose)
        {
            Settings s = Settings.Instance;
            s.HasSourceProject = true;
            s.HasPlatforms = true;
            s.SourceProjectPath = ProjectPath;
            s.SourceBankPath = BankPath;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            EventManager.RefreshBanks();
            if (verbose) Debug.Log("[Hadal/Audio] FMOD Settings: проект " + ProjectPath + ", банки " + BankPath);
        }
    }
}
#endif
