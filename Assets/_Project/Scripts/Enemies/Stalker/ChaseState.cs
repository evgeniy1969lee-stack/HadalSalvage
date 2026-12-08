using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Runs at the player while visible and bites in range. After losing sight it only goes to the
    /// last-known position (never the live one), then hands over to <see cref="InvestigateState"/>.
    /// </summary>
    public sealed class ChaseState : StalkerState
    {
        private const float RetryMoveSeconds = 0.25f;

        private bool _moving;
        private Vector3 _destination;
        private float _retryMoveAt;

        public override StalkerStateId Id => StalkerStateId.Chase;

        public override void Enter(StalkerBrain brain, float now)
        {
            _moving = false;
            _retryMoveAt = now;
        }

        public override void Tick(StalkerBrain brain, float now)
        {
            StalkerBlackboard bb = brain.Blackboard;
            IStalkerBody body = brain.Body;
            Vector3 target = bb.LastKnownPlayerPosition;
            float range = brain.Profile.attackRange;
            if (bb.CanSeePlayer && (target - body.Position).sqrMagnitude <= range * range)
            {
                if (_moving)
                {
                    body.Stop();
                    _moving = false;
                }

                body.TurnTowards(target, false);
                if (now >= brain.NextAttackAt)
                {
                    brain.PerformAttack(target, now);
                }

                return;
            }

            if (!bb.CanSeePlayer && _moving && (body.HasArrived || body.IsStuck))
            {
                if (now - bb.LastSeenTime > brain.Profile.tuning.chaseLostGraceSeconds)
                {
                    brain.BeginInvestigate(target, now);
                }

                return;
            }

            float repath = brain.Profile.tuning.repathDistance;
            if (_moving ? (target - _destination).sqrMagnitude < repath * repath : now < _retryMoveAt)
            {
                return;
            }

            _destination = target;
            _moving = body.MoveTo(target, brain.Profile.chaseSpeed);
            if (_moving)
            {
                return;
            }

            // Visible but unreachable (behind a welded window, off the NavMesh): don't path-query every frame.
            _retryMoveAt = now + RetryMoveSeconds;
            if (!bb.CanSeePlayer)
            {
                brain.BeginInvestigate(target, now);
            }
        }
    }
}
