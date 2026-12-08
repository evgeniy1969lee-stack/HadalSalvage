using System;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Чистый интерфейс звука игры. Геймплейный код (PlayerAudioController, EnemyAudioOcclusion, AudioAmbienceDirector)
    /// знает только его, а не FMOD: реализация — <c>FmodAudioService</c> (при включённом HADAL_FMOD) или тихая <see cref="NullAudioService"/>.
    /// </summary>
    public interface IAudioService
    {
        /// <summary>true — звук идёт через настоящий движок (FMOD).</summary>
        bool IsReal { get; }

        /// <summary>Слушатель (камера игрока). Нужен врагам, чтобы пускать луч окклюзии.</summary>
        Transform Listener { get; }

        /// <summary>Назначить слушателя; FMOD-реализация сама повесит на него StudioListener.</summary>
        void SetListener(Transform listener);

        /// <summary>Глобальный FMOD-параметр (виден всем событиям и шинам, например OxygenRatio, HoldBreath).</summary>
        void SetGlobalParameter(string name, float value);

        /// <summary>Разовый 3D-звук «выстрелил и забыл».</summary>
        void PlayOneShot(string eventPath, Vector3 position);

        /// <summary>Разовый звук с одним локальным параметром (например Intensity у шагов).</summary>
        void PlayOneShot(string eventPath, Vector3 position, string parameter, float value);

        /// <summary>
        /// Создаёт управляемое событие (петля, радио монстра). Не запускает его: вызови <see cref="IAudioEmitter.Start"/>.
        /// <paramref name="follow"/> — за чем двигается 3D-звук; null — 2D-событие без позиции.
        /// </summary>
        IAudioEmitter CreateEmitter(string eventPath, Transform follow);

        /// <summary>
        /// Громкость шины (<see cref="AudioBuses"/>) как линейное усиление 0..1. Слайдеры переводят положение в усиление
        /// квадратом (<see cref="AudioBuses.SliderToGain"/>), т.е. дБ = 20·log10(слайдер²).
        /// </summary>
        void SetBusVolume(string busPath, float linearGain);

        /// <summary>Пауза шины (меню паузы глушит эффекты и окружение, а шина UI продолжает звучать).</summary>
        void SetBusPaused(string busPath, bool paused);
    }

    /// <summary>Пути шин FMOD-проекта (см. FMODProject/Scripts/BuildHadalProject.js) и перевод слайдера в дБ.</summary>
    public static class AudioBuses
    {
        public const string Master = "bus:/";
        public const string Sfx = "bus:/SFX";
        public const string Ambience = "bus:/Ambience";
        public const string Music = "bus:/Music";
        public const string UI = "bus:/UI";

        /// <summary>Ниже этого уровня считаем шину выключенной (как пол микшера −80 дБ).</summary>
        public const float MinDb = -80f;

        /// <summary>Квадрат слайдера: слышимое изменение распределено по всему ходу, 0 = полная тишина.</summary>
        public static float SliderToGain(float slider01)
        {
            float s = Mathf.Clamp01(slider01);
            return s * s;
        }

        public static float GainToDb(float gain) => gain <= 0.0001f ? MinDb : Mathf.Max(MinDb, 20f * Mathf.Log10(gain));
    }

    /// <summary>Один экземпляр события. Dispose останавливает и освобождает его.</summary>
    public interface IAudioEmitter : IDisposable
    {
        bool IsPlaying { get; }
        void Start();
        void Stop(bool allowFadeOut = true);

        /// <summary>Локальный параметр события (например Occlusion у радио Сталкера).</summary>
        void SetParameter(string name, float value);
    }
}
