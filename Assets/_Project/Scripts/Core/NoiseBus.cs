// [DEV2-TEMP] Временная заглушка контракта из плейбука. Dev 1: заменить своей версией (можно удалить этот файл).
using System;
using UnityEngine;

namespace Hadal.Core
{
    /// <summary>Шина шума: игрок и инструменты кричат сюда, враги Dev 1 слушают <see cref="OnNoise"/>.</summary>
    public static class NoiseBus
    {
        public static event Action<Vector3, float, NoiseType> OnNoise;

        public static void Emit(Vector3 position, float radius, NoiseType type) => OnNoise?.Invoke(position, radius, type);
    }
}
