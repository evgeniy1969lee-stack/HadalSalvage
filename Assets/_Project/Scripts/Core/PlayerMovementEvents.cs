// [DEV2-TEMP] Временная заглушка контракта. Dev 1: рюкзак/инвентарь вызывает SetSpeedMultiplier при смене веса.
// Заменить своей версией или оставить как есть — контроллер игрока читает CurrentMultiplier и слушает событие.
using System;
using UnityEngine;

namespace Hadal.Core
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

        // Статические данные переживают выход из Play Mode, если отключён Domain Reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => CurrentMultiplier = 1f;
    }
}
