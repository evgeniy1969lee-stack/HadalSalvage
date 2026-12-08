using System;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Stalker-only numbers that <see cref="EnemyConfigData"/> does not cover. Serialized on <see cref="StalkerMimicAI"/>.
    /// </summary>
    [Serializable]
    public sealed class StalkerTuning
    {
        [Header("Perception")]
        [Tooltip("Continuous sight needed before the Stalker commits to a chase from Patrol/Investigate.")]
        [Min(0f)] public float sightReactionSeconds = 0.3f;
        [Tooltip("Cutter and sonar pings carry through half the station regardless of their emitted radius.")]
        [Min(0f)] public float longRangeHearingMeters = 60f;

        [Header("Movement")]
        [Min(0f)] public float patrolPauseSeconds = 1.5f;
        [Min(0f)] public float lookAroundSeconds = 3f;
        [Min(0.1f)] public float repathDistance = 1f;
        [Min(0f)] public float chaseLostGraceSeconds = 1f;
        [Min(0f)] public float lastKnownMemorySeconds = 10f;
        [Min(1f)] public float turnSpeedDegrees = 360f;

        [Header("Doors")]
        [Min(0.1f)] public float doorProbeDistance = 1.6f;
        [Min(0f)] public float doorOpenPauseSeconds = 1f;

        [Header("Lockers")]
        [Min(0.3f)] public float lockerApproachDistance = 1.2f;
        [Min(0f)] public float growlSeconds = 1.5f;
        [Min(0f)] public float lockerRipDamage = 35f;
        public DamageType lockerRipDamageType = DamageType.PhysicalBite;
        public bool ejectPlayerOnRip = true;
        [Tooltip("An occupied locker the Stalker did not see being entered gets sniffed when it passes this close.")]
        [Min(0f)] public float sniffTriggerRadius = 4f;
        [Min(0f)] public float lockerSniffSeconds = 3f;
        [Min(0f)] public float resniffCooldownSeconds = 20f;
        [Tooltip("When on, breathing normally next to a sniffing Stalker gives the player away: holding breath is mandatory.")]
        public bool hearsCalmBreathing = true;
        [Min(0f)] public float calmBreathGraceSeconds = 1f;

        [Header("Stun")]
        [Min(0f)] public float harpoonStunSeconds = 4.5f;
    }

    /// <summary>
    /// Resolved numbers the brain reads. Shared values come from <see cref="EnemyConfigData"/> when assigned.
    /// </summary>
    public sealed class StalkerProfile
    {
        public float patrolSpeed = 2.2f;
        public float investigateSpeed = 3.4f;
        public float chaseSpeed = 5f;
        public float hearingMultiplier = 1f;
        public float visionRangeDark = 8f;
        public float visionRangeLitMultiplier = 2.5f;
        public float visionHalfAngleDeg = 55f;
        public float lockerMemoryWindowSeconds = 2.5f;
        public float panicBreathDetectRadius = 3.5f;
        public float attackRange = 1.8f;
        public float attackCooldownSeconds = 1.5f;
        public float attackDamage = 25f;
        public DamageType attackDamageType = DamageType.PhysicalBite;
        public StalkerTuning tuning = new();

        public void Load(EnemyConfigData config, StalkerTuning stalkerTuning)
        {
            tuning = stalkerTuning ?? new StalkerTuning();
            if (config == null)
            {
                return;
            }

            patrolSpeed = config.PatrolSpeed;
            investigateSpeed = config.InvestigateSpeed;
            chaseSpeed = config.ChaseSpeed;
            hearingMultiplier = config.HearingMultiplier;
            visionRangeDark = config.VisionRangeDark;
            visionRangeLitMultiplier = config.VisionRangeLitMultiplier;
            visionHalfAngleDeg = config.VisionHalfAngleDeg;
            lockerMemoryWindowSeconds = config.LockerMemoryWindowSeconds;
            panicBreathDetectRadius = config.PanicBreathDetectRadius;
            attackRange = config.AttackRange;
            attackCooldownSeconds = config.AttackCooldownSeconds;
            attackDamage = config.DamageAmount;
            attackDamageType = config.PrimaryDamageType;
        }
    }
}
