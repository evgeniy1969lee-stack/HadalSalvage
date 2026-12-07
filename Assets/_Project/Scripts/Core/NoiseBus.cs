using System;
using UnityEngine;

namespace HadalSalvage.Core
{
    /// <summary>
    /// Acoustic signature types broadcast through <see cref="NoiseBus"/>.
    /// </summary>
    public enum NoiseType
    {
        Footstep = 0,
        SonarPing = 1,
        HarpoonShot = 2,
        Cutter = 3,
        DoorOpen = 4,
        Alarm = 5
    }

    /// <summary>
    /// Immutable payload describing a world-space sound emission for AI hearing.
    /// </summary>
    public readonly struct NoiseEvent
    {
        public Vector3 Position { get; }
        public float Radius { get; }
        public NoiseType Type { get; }

        public NoiseEvent(Vector3 position, float radius, NoiseType type)
        {
            Position = position;
            Radius = Mathf.Max(0f, radius);
            Type = type;
        }
    }

    /// <summary>
    /// Static acoustic event bus decoupling sound emitters (Dev 2 tools/player, Dev 1 alarms)
    /// from AI listeners (Blind Scavenger, Stalker Mimic).
    /// </summary>
    public static class NoiseBus
    {
        public static event Action<NoiseEvent> OnNoiseEmitted;

        public static void Emit(Vector3 pos, float radius, NoiseType type)
        {
            if (radius <= 0f)
            {
                return;
            }

            OnNoiseEmitted?.Invoke(new NoiseEvent(pos, radius, type));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            OnNoiseEmitted = null;
        }
    }
}
