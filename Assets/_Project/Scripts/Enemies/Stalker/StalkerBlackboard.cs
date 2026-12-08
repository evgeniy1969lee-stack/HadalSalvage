using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Facts written by perception and read by states. States never raycast; they only read these.
    /// </summary>
    public sealed class StalkerBlackboard
    {
        public bool CanSeePlayer { get; internal set; }
        public float LastSeenTime { get; internal set; } = float.NegativeInfinity;
        public Vector3 LastKnownPlayerPosition { get; internal set; }

        /// <summary>The locker the player currently sits in, or an invalid spot.</summary>
        public HidableSpot OccupiedHidable { get; internal set; }
        public bool OccupiedWitnessed { get; internal set; }
        public bool IsPlayerHidden => OccupiedHidable.IsValid;
        public bool PlayerHoldingBreath { get; internal set; }

        public Vector3 InvestigatePoint { get; internal set; }
        public HidableSpot SniffTarget { get; internal set; }
        public HidableSpot SearchTarget { get; internal set; }
        public bool SearchSnapTurn { get; internal set; }
        public Vector3? RetreatFrom { get; internal set; }

        /// <summary>Locker already sniffed during this hiding session, so passing by again does not re-trigger.</summary>
        public HidableSpot LastSniffed { get; internal set; }
        public float LastSniffedAt { get; internal set; } = float.NegativeInfinity;
    }
}
