// [DEV2-TEMP] Временная заглушка контракта из плейбука. Dev 1: заменить своей версией (можно удалить этот файл).
// Dev 1 (PlayerVitals): подпишись на OnBreathHoldRequested, реши, можно ли задержать дыхание, и ответь через RaiseBreathHoldState.
using System;

namespace Hadal.Core
{
    public static class PlayerVitalsEvents
    {
        // ---- события от систем Dev 1 (слушает Dev 2) ----
        public static event Action<float> OnOxygenChanged;       // 0..1
        public static event Action<float> OnSuitLeakChanged;     // 0..1
        public static event Action<float> OnVisorDamageChanged;  // 0..1
        public static event Action<bool> OnBreathHoldState;      // true = игрок реально задерживает дыхание
        public static event Action OnPlayerDied;

        // ---- запрос от игрока к PlayerVitals (Dev 2 -> Dev 1) ----
        public static event Action<bool> OnBreathHoldRequested;

        /// <summary>true, если PlayerVitals уже подписан и сам решает, можно ли задержать дыхание.</summary>
        public static bool HasBreathHoldListener => OnBreathHoldRequested != null;

        public static void RequestBreathHold(bool hold) => OnBreathHoldRequested?.Invoke(hold);

        // ---- запрос на ремонт скафандра (SuitPatchTool -> PlayerVitals) ----
        // Dev 1 (PlayerVitals): подпишись, обнули течь и трещины визора и вызови RaiseSuitLeakChanged(0) / RaiseVisorDamageChanged(0).
        public static event Action OnSuitPatchRequested;

        /// <summary>true, если PlayerVitals уже подписан и сам снимает повреждения.</summary>
        public static bool HasSuitPatchListener => OnSuitPatchRequested != null;

        public static void RequestSuitPatch() => OnSuitPatchRequested?.Invoke();

        public static void RaiseOxygenChanged(float v) => OnOxygenChanged?.Invoke(v);
        public static void RaiseSuitLeakChanged(float v) => OnSuitLeakChanged?.Invoke(v);
        public static void RaiseVisorDamageChanged(float v) => OnVisorDamageChanged?.Invoke(v);
        public static void RaiseBreathHoldState(bool v) => OnBreathHoldState?.Invoke(v);
        public static void RaisePlayerDied() => OnPlayerDied?.Invoke();
    }
}
