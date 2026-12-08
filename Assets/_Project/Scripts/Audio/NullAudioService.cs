using System.Collections.Generic;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Заглушка без звука: нужна, пока FMOD не установлен (и в тестах). Запоминает значения параметров,
    /// чтобы поведение контроллеров можно было проверить: <see cref="GlobalParameters"/>, <see cref="NullEmitter.Parameters"/>.
    /// </summary>
    public sealed class NullAudioService : IAudioService
    {
        public readonly Dictionary<string, float> GlobalParameters = new Dictionary<string, float>();
        public readonly List<string> OneShotLog = new List<string>();

        public bool IsReal => false;
        public Transform Listener { get; private set; }

        public NullAudioService() =>
            Debug.LogWarning("[Hadal/Audio] FMOD не подключён: звук выключен (NullAudioService). См. docs/FMOD_AUDIO_SETUP.md.");

        public void SetListener(Transform listener) => Listener = listener;

        public void SetGlobalParameter(string name, float value) => GlobalParameters[name] = value;

        public void PlayOneShot(string eventPath, Vector3 position)
        {
            if (OneShotLog.Count >= 32) OneShotLog.RemoveAt(0);
            OneShotLog.Add(eventPath);
            Debug.Log($"[Hadal/Audio] (без FMOD) {eventPath} @ {position}");
        }

        public void PlayOneShot(string eventPath, Vector3 position, string parameter, float value) => PlayOneShot(eventPath, position);

        public IAudioEmitter CreateEmitter(string eventPath, Transform follow) => new NullEmitter(eventPath);

        public readonly Dictionary<string, float> BusVolumes = new Dictionary<string, float>();
        public readonly HashSet<string> PausedBuses = new HashSet<string>();

        public void SetBusVolume(string busPath, float linearGain) => BusVolumes[busPath] = linearGain;

        public void SetBusPaused(string busPath, bool paused)
        {
            if (paused) PausedBuses.Add(busPath); else PausedBuses.Remove(busPath);
        }
    }

    public sealed class NullEmitter : IAudioEmitter
    {
        public readonly Dictionary<string, float> Parameters = new Dictionary<string, float>();
        public string EventPath { get; }
        public bool IsPlaying { get; private set; }

        public NullEmitter(string eventPath) => EventPath = eventPath;

        public void Start() => IsPlaying = true;
        public void Stop(bool allowFadeOut = true) => IsPlaying = false;
        public void SetParameter(string name, float value) => Parameters[name] = value;
        public void Dispose() => IsPlaying = false;
    }
}
