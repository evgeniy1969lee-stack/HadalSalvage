using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Pure perception math shared by the brain and senses, kept separate so it is covered by EditMode tests.
    /// </summary>
    public static class StalkerPerceptionRules
    {
        private const float PanicGaspThreshold = 0.999f;

        public static float SightRange(StalkerProfile profile, bool playerLightOn)
        {
            return profile.visionRangeDark * (playerLightOn ? profile.visionRangeLitMultiplier : 1f);
        }

        public static float HearingRange(NoiseEvent noise, StalkerProfile profile)
        {
            float range = noise.Radius * profile.hearingMultiplier;
            if (noise.Type == NoiseType.Cutter || noise.Type == NoiseType.SonarPing)
            {
                range = Mathf.Max(range, profile.tuning.longRangeHearingMeters);
            }

            return range;
        }

        public static bool CanHear(NoiseEvent noise, Vector3 listener, StalkerProfile profile)
        {
            float range = HearingRange(noise, profile);
            return range > 0f && (noise.Position - listener).sqrMagnitude <= range * range;
        }

        /// <summary>
        /// The Stalker knows which locker the player used if it saw the player at that moment
        /// or lost sight of them no more than <paramref name="memoryWindow"/> seconds earlier.
        /// </summary>
        public static bool WasHidingWitnessed(bool canSeePlayer, float lastSeenTime, float now, float memoryWindow)
        {
            return canSeePlayer || now - lastSeenTime <= memoryWindow;
        }

        /// <summary>
        /// PlayerVitalsModel publishes (false, 1) when a breath hold breaks from panic and (false, 0) on a calm release.
        /// </summary>
        public static bool IsPanicGasp(bool wasHolding, bool holding, float panic)
        {
            return wasHolding && !holding && panic >= PanicGaspThreshold;
        }
    }
}
