using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Movement layer used by Stalker states. The NavMesh implementation handles doors and stuck detection,
    /// so states only say where to go; EditMode tests substitute a fake.
    /// </summary>
    public interface IStalkerBody
    {
        Vector3 Position { get; }

        /// <summary>Returns false when no complete path to the destination exists.</summary>
        bool MoveTo(Vector3 destination, float speed);

        /// <summary>True when stopped or the current route is finished.</summary>
        bool HasArrived { get; }

        /// <summary>True when the current route made no progress for a while (door pauses excluded).</summary>
        bool IsStuck { get; }

        void Stop();

        void TurnTowards(Vector3 point, bool instant);

        /// <summary>Picks a patrol destination; with <paramref name="farFrom"/> it prefers points away from it.</summary>
        bool TryGetPatrolPoint(Vector3? farFrom, out Vector3 point);
    }
}
