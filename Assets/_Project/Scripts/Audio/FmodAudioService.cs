#if HADAL_FMOD
using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Реализация <see cref="IAudioService"/> поверх FMOD Studio (FMOD for Unity 2.x). Компилируется только при HADAL_FMOD.
    /// Параметры шлём с ignoreSeekSpeed = true: плавность делают наши контроллеры, а не Seek Speed в Studio (иначе двойное сглаживание).
    /// </summary>
    public sealed class FmodAudioService : IAudioService
    {
        readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>По просьбе пользователя (2026-12-08) звучат ТОЛЬКО шаги. Поставь false — вернутся все звуки.</summary>
        public static bool FootstepsOnly = true;
        static bool Allowed(string eventPath) => !FootstepsOnly || eventPath == AudioEvents.Footstep;

        public bool IsReal => true;
        public Transform Listener { get; private set; }

        public void SetListener(Transform listener)
        {
            Listener = listener;
            if (listener != null && listener.GetComponent<StudioListener>() == null)
                listener.gameObject.AddComponent<StudioListener>();
        }

        public void SetGlobalParameter(string name, float value)
        {
            FMOD.RESULT r = RuntimeManager.StudioSystem.setParameterByName(name, value, true);
            if (r != FMOD.RESULT.OK) WarnOnce("глобальный параметр " + name + ": " + r);
        }

        public void PlayOneShot(string eventPath, Vector3 position)
        {
            if (Allowed(eventPath)) RuntimeManager.PlayOneShot(eventPath, position);
        }

        public void PlayOneShot(string eventPath, Vector3 position, string parameter, float value)
        {
            if (!Allowed(eventPath)) return;
            try
            {
                EventInstance instance = RuntimeManager.CreateInstance(eventPath);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(position));
                instance.setParameterByName(parameter, value, true);
                instance.start();
                instance.release();
            }
            catch (EventNotFoundException) { WarnOnce("нет события " + eventPath); }
        }

        public IAudioEmitter CreateEmitter(string eventPath, Transform follow) =>
            Allowed(eventPath) ? new FmodEmitter(this, eventPath, follow) : (IAudioEmitter)new NullEmitter(eventPath);

        public void SetBusVolume(string busPath, float linearGain)
        {
            if (TryGetBus(busPath, out Bus bus)) bus.setVolume(Mathf.Max(0f, linearGain));
        }

        public void SetBusPaused(string busPath, bool paused)
        {
            if (TryGetBus(busPath, out Bus bus)) bus.setPaused(paused);
        }

        bool TryGetBus(string path, out Bus bus)
        {
            FMOD.RESULT r = RuntimeManager.StudioSystem.getBus(path, out bus);
            if (r == FMOD.RESULT.OK && bus.isValid()) return true;
            WarnOnce("нет шины " + path + ": " + r);
            return false;
        }

        internal void WarnOnce(string message)
        {
            if (warned.Add(message)) Debug.LogWarning("[Hadal/Audio] FMOD: " + message);
        }
    }

    sealed class FmodEmitter : IAudioEmitter
    {
        readonly FmodAudioService owner;
        readonly string path;
        EventInstance instance;
        bool created;

        public FmodEmitter(FmodAudioService owner, string path, Transform follow)
        {
            this.owner = owner;
            this.path = path;
            try
            {
                instance = RuntimeManager.CreateInstance(path);
                created = true;
                if (follow != null) RuntimeManager.AttachInstanceToGameObject(instance, follow.gameObject, true);
            }
            catch (EventNotFoundException e)
            {
                owner.WarnOnce("нет события " + path + " (" + e.Message + ")");
            }
        }

        public bool IsPlaying
        {
            get
            {
                if (!created || !instance.isValid()) return false;
                instance.getPlaybackState(out PLAYBACK_STATE s);
                return s == PLAYBACK_STATE.PLAYING || s == PLAYBACK_STATE.STARTING;
            }
        }

        public void Start()
        {
            if (created && instance.isValid()) instance.start();
        }

        public void Stop(bool allowFadeOut = true)
        {
            if (created && instance.isValid()) instance.stop(allowFadeOut ? FMOD.Studio.STOP_MODE.ALLOWFADEOUT : FMOD.Studio.STOP_MODE.IMMEDIATE);
        }

        public void SetParameter(string name, float value)
        {
            if (!created || !instance.isValid()) return;
            FMOD.RESULT r = instance.setParameterByName(name, value, true);
            if (r != FMOD.RESULT.OK) owner.WarnOnce(path + ": параметр " + name + ": " + r);
        }

        public void Dispose()
        {
            if (!created) return;
            created = false;
            if (!instance.isValid()) return;
            RuntimeManager.DetachInstanceFromGameObject(instance);
            instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            instance.release();
        }
    }
}
#endif
