using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace Hadal.Audio.Editor
{
    /// <summary>
    /// Включает скриптовый символ HADAL_FMOD, когда в проекте есть FMOD for Unity (тип FMODUnity.RuntimeManager),
    /// и снимает его, если плагин удалён. Так <c>FmodAudioService</c> компилируется только при наличии FMOD.
    /// </summary>
    [InitializeOnLoad]
    static class FmodDefineSync
    {
        const string Define = "HADAL_FMOD";

        static FmodDefineSync() => EditorApplication.delayCall += Sync;

        static void Sync()
        {
            bool hasFmod = AppDomain.CurrentDomain.GetAssemblies()
                .Any(a => a.GetType("FMODUnity.RuntimeManager", false) != null);

            NamedBuildTarget target = NamedBuildTarget.Standalone;
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] defines);
            bool has = defines.Contains(Define);
            if (has == hasFmod) return;

            string[] updated = hasFmod ? defines.Append(Define).ToArray() : defines.Where(d => d != Define).ToArray();
            PlayerSettings.SetScriptingDefineSymbols(target, updated);
            UnityEngine.Debug.Log("[Hadal/Audio] " + (hasFmod ? "FMOD найден: включён " : "FMOD не найден: снят ") + Define + " (перекомпиляция).");
        }
    }
}
