using Hadal.Audio;
using Hadal.Player;
using Hadal.Visuals;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hadal.UI
{
    /// <summary>
    /// Применяет <see cref="GameSettings"/> к игре: камера (чувствительность, FOV, инверсия Y), шины FMOD
    /// (Master/SFX/Ambience: усиление = слайдер², дБ = 20·log10(слайдер²)), туман и тени (<see cref="GraphicsQuality"/>).
    /// Запускается сам при старте игры и повторяет применение после каждой загрузки сцены — новый PlayerRig и
    /// частицы уровня сразу получают настройки игрока. Ни одной правки в сценах не требует.
    /// </summary>
    public static class GameSettingsApplier
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameSettings.Changed += Apply;
            Apply(GameSettings.Current);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply(GameSettings.Current);

        public static void Apply(GameSettings s)
        {
            ApplyCamera(s);
            ApplyAudio(s);
            GraphicsQuality.ApplyFog(s.FogQuality);
            GraphicsQuality.ApplyShadows(s.ShadowQuality);
        }

        public static void ApplyCamera(GameSettings s)
        {
            foreach (PlayerCameraRig rig in Object.FindObjectsByType<PlayerCameraRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                rig.LookSensitivityScale = s.MouseSensitivity;
                rig.BaseFov = s.Fov;
                rig.InvertY = s.InvertY;
            }
        }

        public static void ApplyAudio(GameSettings s)
        {
            IAudioService audio = AudioService.Current;
            audio.SetBusVolume(AudioBuses.Master, AudioBuses.SliderToGain(s.MasterVolume));
            audio.SetBusVolume(AudioBuses.Sfx, AudioBuses.SliderToGain(s.SfxVolume));
            audio.SetBusVolume(AudioBuses.Ambience, AudioBuses.SliderToGain(s.AmbienceVolume));
        }

        /// <summary>Подпись слайдера громкости: «−12.0 дБ» или «выкл.».</summary>
        public static string VolumeLabel(float slider01)
        {
            float gain = AudioBuses.SliderToGain(slider01);
            return gain <= 0.0001f ? "выкл." : AudioBuses.GainToDb(gain).ToString("0.0") + " дБ";
        }
    }
}
