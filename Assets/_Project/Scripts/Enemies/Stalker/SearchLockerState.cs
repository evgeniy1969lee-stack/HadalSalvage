using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// The Stalker knows the player is in this locker: walks up, growls, rips the door off and attacks.
    /// If the locker is empty by the end of the growl, it searches the area instead.
    /// </summary>
    public sealed class SearchLockerState : StalkerState
    {
        private const float GrowlFromStuckDistance = 2.5f;

        private bool _growling;
        private float _growlEndsAt;
        private HidableSpot _target;

        public override StalkerStateId Id => StalkerStateId.SearchLocker;

        public HidableSpot Target => _target;
        public bool IsGrowling => _growling;

        public override void Enter(StalkerBrain brain, float now)
        {
            StalkerBlackboard bb = brain.Blackboard;
            IStalkerBody body = brain.Body;
            _target = bb.SearchTarget;
            _growling = false;
            if (bb.SearchSnapTurn)
            {
                body.TurnTowards(_target.Position, true);
            }

            float speed = brain.Profile.chaseSpeed;
            if (!body.MoveTo(_target.ApproachPoint, speed) && !body.MoveTo(_target.Position, speed))
            {
                BeginGrowl(brain, now);
            }
        }

        public override void Tick(StalkerBrain brain, float now)
        {
            IStalkerBody body = brain.Body;
            if (!_growling)
            {
                if (body.HasArrived)
                {
                    BeginGrowl(brain, now);
                }
                else if (body.IsStuck)
                {
                    float reach = GrowlFromStuckDistance;
                    if ((_target.Position - body.Position).sqrMagnitude <= reach * reach)
                    {
                        BeginGrowl(brain, now);
                    }
                    else
                    {
                        brain.BeginInvestigate(_target.Position, now);
                    }
                }

                return;
            }

            if (now < _growlEndsAt)
            {
                return;
            }

            if (brain.Blackboard.OccupiedHidable.Is(_target.Hidable))
            {
                brain.PerformLockerRip(_target, now);
            }
            else
            {
                brain.BeginInvestigate(_target.Position, now);
            }
        }

        public override void Exit(StalkerBrain brain)
        {
            _growling = false;
        }

        private void BeginGrowl(StalkerBrain brain, float now)
        {
            _growling = true;
            _growlEndsAt = now + brain.Profile.tuning.growlSeconds;
            brain.Body.Stop();
            brain.Body.TurnTowards(_target.Position, false);
            brain.RaiseGrowl(_target);
        }
    }
}
