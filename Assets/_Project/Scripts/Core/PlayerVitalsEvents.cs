using System;
using UnityEngine;

namespace HadalSalvage.Core
{
    /// <summary>
    /// Static vitals event bus published by Dev 1's PlayerVitals system and consumed by
    /// Dev 2's HUD/shaders/audio and Dev 1's Stalker breath-hold detection.
    /// </summary>
    public static class PlayerVitalsEvents
    {
        /// <summary>Fired whenever remaining oxygen changes (normalized 0..1 or current units as agreed by vitals).</summary>
        public static event Action<float> OnOxygenChanged;

        /// <summary>Fired when suit puncture / leak status changes.</summary>
        public static event Action<bool> OnSuitLeakChanged;

        /// <summary>Fired when visor crack level changes (0 = intact, 1..N = cracked stages).</summary>
        public static event Action<int> OnVisorDamageChanged;

        /// <summary>Fired during breath-holding: (holding, normalized panic 0..1).</summary>
        public static event Action<bool, float> OnBreathHoldState;

        /// <summary>Fired once when the player dies (O2 depleted or fatal trauma).</summary>
        public static event Action OnPlayerDied;

        /// <summary>Request from player input/rig to start or stop holding breath.</summary>
        public static event Action<bool> OnBreathHoldRequested;

        /// <summary>True when PlayerVitalsRunner (or another handler) is subscribed to breath-hold requests.</summary>
        public static bool HasBreathHoldListener => OnBreathHoldRequested != null;

        /// <summary>Request from SuitPatchTool to repair suit leak and visor cracks.</summary>
        public static event Action OnSuitPatchRequested;

        /// <summary>True when PlayerVitalsRunner (or another handler) is subscribed to suit-patch requests.</summary>
        public static bool HasSuitPatchListener => OnSuitPatchRequested != null;

        public static void RequestBreathHold(bool hold)
        {
            OnBreathHoldRequested?.Invoke(hold);
        }

        public static void RequestSuitPatch()
        {
            OnSuitPatchRequested?.Invoke();
        }

        public static void RaiseOxygenChanged(float oxygen)
        {
            OnOxygenChanged?.Invoke(oxygen);
        }

        public static void RaiseSuitLeakChanged(bool hasSuitLeak)
        {
            OnSuitLeakChanged?.Invoke(hasSuitLeak);
        }

        public static void RaiseVisorDamageChanged(int visorCrackStage)
        {
            OnVisorDamageChanged?.Invoke(visorCrackStage);
        }

        public static void RaiseBreathHoldState(bool holding, float panic)
        {
            OnBreathHoldState?.Invoke(holding, Mathf.Clamp01(panic));
        }

        public static void RaisePlayerDied()
        {
            OnPlayerDied?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            OnOxygenChanged = null;
            OnSuitLeakChanged = null;
            OnVisorDamageChanged = null;
            OnBreathHoldState = null;
            OnPlayerDied = null;
            OnBreathHoldRequested = null;
            OnSuitPatchRequested = null;
        }
    }
}
