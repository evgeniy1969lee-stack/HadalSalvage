using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Точка доступа к <see cref="IAudioService"/>. С HADAL_FMOD (его сам ставит редакторский FmodDefineSync, когда в проекте есть
    /// FMOD for Unity) — FMOD, иначе — тихая заглушка. <see cref="Override"/> подменяет сервис в тестах.
    /// </summary>
    public static class AudioService
    {
        static IAudioService current;

        public static IAudioService Current => current ??= Create();

        public static void Override(IAudioService service) => current = service;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => current = null;

        static IAudioService Create()
        {
#if HADAL_FMOD
            return new FmodAudioService();
#else
            return new NullAudioService();
#endif
        }
    }
}
