using System;
using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Decision layer of the Stalker Mimic: receives stimuli (sight, noise, lockers, breath, harpoon),
    /// keeps the blackboard and drives the state machine. No MonoBehaviour, no physics.
    /// </summary>
    public sealed class StalkerBrain
    {
        private float _sightStreakStartedAt = float.NegativeInfinity;

        public StalkerBrain(StalkerProfile profile, IStalkerBody body)
        {
            Profile = profile ?? new StalkerProfile();
            Body = body ?? throw new ArgumentNullException(nameof(body));
            Blackboard = new StalkerBlackboard();
            Machine = new StalkerStateMachine(this);
            Machine.StateChanged += (from, to) => StateChanged?.Invoke(from, to);
        }

        public StalkerProfile Profile { get; }
        public IStalkerBody Body { get; }
        public StalkerBlackboard Blackboard { get; }
        public StalkerStateMachine Machine { get; }
        public PatrolState Patrol { get; } = new();
        public InvestigateState Investigate { get; } = new();
        public ChaseState Chase { get; } = new();
        public SearchLockerState SearchLocker { get; } = new();
        public StunnedState Stunned { get; } = new();
        public float NextAttackAt { get; internal set; }

        public StalkerStateId State => Machine.Current != null ? Machine.Current.Id : StalkerStateId.Patrol;

        public event Action<StalkerStateId, StalkerStateId> StateChanged;
        public event Action<Vector3> AttackPerformed;
        public event Action<HidableSpot> HidingWitnessed;
        public event Action<HidableSpot> SniffStarted;
        public event Action<HidableSpot> PanicGaspHeard;
        public event Action<HidableSpot> Growled;
        public event Action<HidableSpot> LockerRipped;
        public event Action<float> StunStarted;
        public event Action StunEnded;

        public void Start(float now)
        {
            if (Machine.Current == null)
            {
                Go(Patrol, now, false);
            }
        }

        public void Tick(float now)
        {
            if (Machine.Current == null)
            {
                Start(now);
                return;
            }

            TryStartSniff(now);
            Machine.Tick(now);
        }

        // ---------------------------------------------------------------- stimuli

        public void ReportSight(bool canSee, Vector3 playerPosition, float now)
        {
            StalkerBlackboard bb = Blackboard;
            if (!canSee)
            {
                bb.CanSeePlayer = false;
                return;
            }

            if (!bb.CanSeePlayer)
            {
                _sightStreakStartedAt = now;
            }

            bb.CanSeePlayer = true;
            bb.LastSeenTime = now;
            bb.LastKnownPlayerPosition = playerPosition;
            switch (State)
            {
                case StalkerStateId.Chase:
                case StalkerStateId.Stunned:
                    return;
                case StalkerStateId.SearchLocker:
                    BeginChase(now);
                    return;
                default:
                    if (now - _sightStreakStartedAt >= Profile.tuning.sightReactionSeconds)
                    {
                        BeginChase(now);
                    }

                    return;
            }
        }

        public void ReportNoise(NoiseEvent noise, float now)
        {
            bool idle = State == StalkerStateId.Patrol ||
                        (State == StalkerStateId.Investigate && !Investigate.IsSniffing);
            if (idle && StalkerPerceptionRules.CanHear(noise, Body.Position, Profile))
            {
                BeginInvestigate(noise.Position, now);
            }
        }

        public void ReportHidableEntered(HidableSpot spot, float now)
        {
            if (!spot.IsValid)
            {
                return;
            }

            StalkerBlackboard bb = Blackboard;
            bool witnessed = StalkerPerceptionRules.WasHidingWitnessed(
                bb.CanSeePlayer, bb.LastSeenTime, now, Profile.lockerMemoryWindowSeconds);
            bb.OccupiedHidable = spot;
            bb.OccupiedWitnessed = witnessed;
            bb.CanSeePlayer = false;
            if (!witnessed)
            {
                return;
            }

            HidingWitnessed?.Invoke(spot);
            if (State != StalkerStateId.Stunned)
            {
                BeginSearchLocker(spot, false, now);
            }
        }

        public void ReportHidableExited(IHidable hidable)
        {
            StalkerBlackboard bb = Blackboard;
            if (bb.OccupiedHidable.Is(hidable))
            {
                bb.OccupiedHidable = default;
                bb.OccupiedWitnessed = false;
            }
        }

        public void ReportBreathHold(bool holding, float panic, Vector3 playerPosition, float now)
        {
            StalkerBlackboard bb = Blackboard;
            bool wasHolding = bb.PlayerHoldingBreath;
            bb.PlayerHoldingBreath = holding;
            if (!StalkerPerceptionRules.IsPanicGasp(wasHolding, holding, panic) || State == StalkerStateId.Stunned)
            {
                return;
            }

            float radius = Profile.panicBreathDetectRadius;
            Vector3 gaspPosition = bb.IsPlayerHidden ? bb.OccupiedHidable.Position : playerPosition;
            if ((gaspPosition - Body.Position).sqrMagnitude > radius * radius)
            {
                return;
            }

            if (bb.IsPlayerHidden)
            {
                PanicGaspHeard?.Invoke(bb.OccupiedHidable);
                BeginSearchLocker(bb.OccupiedHidable, true, now);
            }
            else if (State != StalkerStateId.Chase && State != StalkerStateId.SearchLocker)
            {
                BeginInvestigate(playerPosition, now);
            }
        }

        /// <summary>Harpoon hit: the Stalker cannot die, it only gets stunned. A hit while stunned refreshes the timer.</summary>
        public void Stun(float now)
        {
            if (State == StalkerStateId.Stunned)
            {
                Stunned.Extend(this, now);
                return;
            }

            Go(Stunned, now, false);
        }

        // ---------------------------------------------------------------- transitions used by states

        public void BeginPatrol(Vector3? farFrom, float now)
        {
            Blackboard.RetreatFrom = farFrom;
            Go(Patrol, now, true);
        }

        public void BeginInvestigate(Vector3 point, float now)
        {
            Blackboard.InvestigatePoint = point;
            Blackboard.SniffTarget = default;
            Go(Investigate, now, true);
        }

        public void BeginChase(float now) => Go(Chase, now, false);

        public void BeginSearchLocker(HidableSpot spot, bool snapTurn, float now)
        {
            if (State == StalkerStateId.SearchLocker && Blackboard.SearchTarget.Is(spot.Hidable))
            {
                return;
            }

            Blackboard.SearchTarget = spot;
            Blackboard.SearchSnapTurn = snapTurn;
            Go(SearchLocker, now, true);
        }

        internal void PerformAttack(Vector3 hitPoint, float now)
        {
            NextAttackAt = now + Profile.attackCooldownSeconds;
            AttackPerformed?.Invoke(hitPoint);
        }

        internal void PerformLockerRip(HidableSpot spot, float now)
        {
            StalkerBlackboard bb = Blackboard;
            bb.LastSeenTime = now;
            bb.LastKnownPlayerPosition = spot.ApproachPoint;
            NextAttackAt = now + Profile.attackCooldownSeconds;
            LockerRipped?.Invoke(spot);
            BeginChase(now);
        }

        internal void FinishSniff(HidableSpot spot, float now)
        {
            Blackboard.LastSniffed = spot;
            Blackboard.LastSniffedAt = now;
        }

        internal void RaiseGrowl(HidableSpot spot) => Growled?.Invoke(spot);
        internal void RaiseStunStarted(float seconds) => StunStarted?.Invoke(seconds);
        internal void RaiseStunEnded() => StunEnded?.Invoke();

        private void TryStartSniff(float now)
        {
            bool canSniff = State == StalkerStateId.Patrol ||
                            (State == StalkerStateId.Investigate && !Investigate.IsSniffing);
            StalkerBlackboard bb = Blackboard;
            if (!canSniff || !bb.IsPlayerHidden || bb.OccupiedWitnessed)
            {
                return;
            }

            HidableSpot spot = bb.OccupiedHidable;
            if (bb.LastSniffed.Is(spot.Hidable) && now - bb.LastSniffedAt < Profile.tuning.resniffCooldownSeconds)
            {
                return;
            }

            float radius = Profile.tuning.sniffTriggerRadius;
            if ((spot.Position - Body.Position).sqrMagnitude > radius * radius)
            {
                return;
            }

            bb.InvestigatePoint = spot.Position;
            bb.SniffTarget = spot;
            SniffStarted?.Invoke(spot);
            Go(Investigate, now, true);
        }

        private void Go(StalkerState state, float now, bool restartIfCurrent)
        {
            if (!restartIfCurrent && ReferenceEquals(Machine.Current, state))
            {
                return;
            }

            Machine.Request(state);
            Machine.Apply(now);
        }
    }
}
