using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Петля FMOD на объекте: играет, пока объект включён, и затухает при выключении или уничтожении.
    /// Используется для горящей шашки (Tools/Flare/Burn) и гудения аварийных ламп (Ambience/LampBuzz).
    /// </summary>
    public class AudioLoopEmitter : MonoBehaviour
    {
        [SerializeField] string eventPath = AudioEvents.LampBuzz;

        IAudioEmitter emitter;

        public string EventPath { get => eventPath; set => eventPath = value; }

        void OnEnable()
        {
            if (string.IsNullOrEmpty(eventPath)) return;
            emitter = AudioService.Current.CreateEmitter(eventPath, transform);
            emitter.Start();
        }

        void OnDisable()
        {
            emitter?.Dispose();
            emitter = null;
        }
    }
}
