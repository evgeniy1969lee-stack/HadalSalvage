using System;
using UnityEngine;

namespace Hadal.UI
{
    /// <summary>
    /// Настройки игрока (без MonoBehaviour): значения, границы, загрузка и сохранение в PlayerPrefs.
    /// Меню меняет поля и зовёт <see cref="NotifyChanged"/> — <see cref="GameSettingsApplier"/> применяет их к игре;
    /// <see cref="Save"/> — при закрытии меню. Клавиши хранит отдельно <c>Hadal.Player.InputRebindRegistry</c>.
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const float MinFov = 65f, MaxFov = 100f;
        public const float MinSensitivity = 0.2f, MaxSensitivity = 3f;
        const string Prefix = "hadal.settings.";

        public float MouseSensitivity = 1f;   // множитель к базовой чувствительности камеры
        public float Fov = 75f;
        public bool InvertY;
        public float MasterVolume = 1f;       // положение слайдера 0..1 (усиление = квадрат)
        public float SfxVolume = 1f;
        public float AmbienceVolume = 1f;
        public int FogQuality = 2;            // 0 низкое, 1 среднее, 2 высокое
        public int ShadowQuality = 3;         // 0 выкл, 1 низкое, 2 среднее, 3 высокое

        static GameSettings current;

        /// <summary>Текущие настройки (лениво загружаются из PlayerPrefs).</summary>
        public static GameSettings Current => current ??= Load();

        /// <summary>Настройки изменились (живое применение, пока игрок двигает слайдеры).</summary>
        public static event Action<GameSettings> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            current = null;
            Changed = null;
        }

        public static void NotifyChanged()
        {
            Current.Clamp();
            Changed?.Invoke(Current);
        }

        public void Clamp()
        {
            MouseSensitivity = Mathf.Clamp(MouseSensitivity, MinSensitivity, MaxSensitivity);
            Fov = Mathf.Clamp(Mathf.Round(Fov), MinFov, MaxFov);
            MasterVolume = Mathf.Clamp01(MasterVolume);
            SfxVolume = Mathf.Clamp01(SfxVolume);
            AmbienceVolume = Mathf.Clamp01(AmbienceVolume);
            FogQuality = Mathf.Clamp(FogQuality, 0, 2);
            ShadowQuality = Mathf.Clamp(ShadowQuality, 0, 3);
        }

        public static GameSettings Load()
        {
            var d = new GameSettings();
            var s = new GameSettings
            {
                MouseSensitivity = PlayerPrefs.GetFloat(Prefix + "sensitivity", d.MouseSensitivity),
                Fov = PlayerPrefs.GetFloat(Prefix + "fov", d.Fov),
                InvertY = PlayerPrefs.GetInt(Prefix + "invertY", d.InvertY ? 1 : 0) != 0,
                MasterVolume = PlayerPrefs.GetFloat(Prefix + "volMaster", d.MasterVolume),
                SfxVolume = PlayerPrefs.GetFloat(Prefix + "volSfx", d.SfxVolume),
                AmbienceVolume = PlayerPrefs.GetFloat(Prefix + "volAmbience", d.AmbienceVolume),
                FogQuality = PlayerPrefs.GetInt(Prefix + "fog", d.FogQuality),
                ShadowQuality = PlayerPrefs.GetInt(Prefix + "shadows", d.ShadowQuality),
            };
            s.Clamp();
            return s;
        }

        public void Save()
        {
            Clamp();
            PlayerPrefs.SetFloat(Prefix + "sensitivity", MouseSensitivity);
            PlayerPrefs.SetFloat(Prefix + "fov", Fov);
            PlayerPrefs.SetInt(Prefix + "invertY", InvertY ? 1 : 0);
            PlayerPrefs.SetFloat(Prefix + "volMaster", MasterVolume);
            PlayerPrefs.SetFloat(Prefix + "volSfx", SfxVolume);
            PlayerPrefs.SetFloat(Prefix + "volAmbience", AmbienceVolume);
            PlayerPrefs.SetInt(Prefix + "fog", FogQuality);
            PlayerPrefs.SetInt(Prefix + "shadows", ShadowQuality);
            PlayerPrefs.Save();
        }

        /// <summary>Сбрасывает значения (кроме клавиш) к заводским, не сохраняя.</summary>
        public void ResetToDefaults()
        {
            var d = new GameSettings();
            MouseSensitivity = d.MouseSensitivity; Fov = d.Fov; InvertY = d.InvertY;
            MasterVolume = d.MasterVolume; SfxVolume = d.SfxVolume; AmbienceVolume = d.AmbienceVolume;
            FogQuality = d.FogQuality; ShadowQuality = d.ShadowQuality;
        }
    }
}
