using System;
using UnityEngine;

namespace HadalSalvage.Core
{
    public static class PlayerMovementEvents
    {
        /// <summary>Текущий множитель скорости от веса рюкзака: 1 = налегке, меньше = тяжелее.</summary>
        public static float CurrentMultiplier { get; private set; } = 1f;

        public static event Action<float> OnSpeedMultiplierChanged;

        public static void SetSpeedMultiplier(float multiplier)
        {
            CurrentMultiplier = Mathf.Max(0f, multiplier);
            OnSpeedMultiplierChanged?.Invoke(CurrentMultiplier);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            CurrentMultiplier = 1f;
            OnSpeedMultiplierChanged = null;
        }
    }
}
