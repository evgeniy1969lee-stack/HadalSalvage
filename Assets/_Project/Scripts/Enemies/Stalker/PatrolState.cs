using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Walks between patrol points with short pauses. After leaving a sniffed locker the first point is picked
    /// away from it, so the Stalker visibly "gives up" and walks off.
    /// </summary>
    public sealed class PatrolState : StalkerState
    {
        private bool _hasRoute;
        private float _nextPickAt;

        public override StalkerStateId Id => StalkerStateId.Patrol;

        public override void Enter(StalkerBrain brain, float now)
        {
            _hasRoute = false;
            _nextPickAt = now;
        }

        public override void Tick(StalkerBrain brain, float now)
        {
            IStalkerBody body = brain.Body;
            if (_hasRoute)
            {
                if (!body.HasArrived && !body.IsStuck)
                {
                    return;
                }

                _hasRoute = false;
                body.Stop();
                _nextPickAt = now + brain.Profile.tuning.patrolPauseSeconds;
                return;
            }

            if (now < _nextPickAt)
            {
                return;
            }

            Vector3? farFrom = brain.Blackboard.RetreatFrom;
            brain.Blackboard.RetreatFrom = null;
            if (body.TryGetPatrolPoint(farFrom, out Vector3 point) && body.MoveTo(point, brain.Profile.patrolSpeed))
            {
                _hasRoute = true;
                return;
            }

            _nextPickAt = now + 1f;
        }
    }
}
