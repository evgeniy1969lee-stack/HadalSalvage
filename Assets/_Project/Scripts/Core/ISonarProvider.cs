using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Core
{
    /// <summary>
    /// Classification of a detected ping displayed on the wrist sonar.
    /// </summary>
    public enum SonarBlipType
    {
        Unknown = 0,
        Enemy = 1,
        Extraction = 2,
        HighValueLoot = 3,
        Hallucination = 4
    }

    /// <summary>
    /// Immutable radar return entry supplied by <see cref="ISonarProvider"/>.
    /// </summary>
    public readonly struct SonarBlip
    {
        public Vector3 WorldPosition { get; }
        public SonarBlipType Type { get; }
        public float SignalStrength { get; }

        public SonarBlip(Vector3 worldPosition, SonarBlipType type, float signalStrength = 1f)
        {
            WorldPosition = worldPosition;
            Type = type;
            SignalStrength = Mathf.Clamp01(signalStrength);
        }
    }

    /// <summary>
    /// Contract queried by Dev 2's wrist sonar tool to retrieve nearby contacts.
    /// </summary>
    public interface ISonarProvider
    {
        List<SonarBlip> GetBlipsInRadius(Vector3 origin, float radius);
    }
}
