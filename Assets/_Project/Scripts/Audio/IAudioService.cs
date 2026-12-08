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
