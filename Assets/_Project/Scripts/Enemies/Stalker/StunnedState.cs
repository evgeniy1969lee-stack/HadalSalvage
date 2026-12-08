using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Harpoon stun. The Stalker is unkillable: after the timer it resumes based on what it still knows,
    /// including a locker it saw the player enter while it was stunned.
    /// </summary>
    public sealed class StunnedState : StalkerState
    {
        private float _stunnedUntil;

        public override StalkerStateId Id => StalkerStateId.Stunned;

        public float StunnedUntil => _stunnedUntil;

        public override void Enter(StalkerBrain brain, float now)
        {
            float seconds = brain.Profile.tuning.harpoonStunSeconds;
            _stunnedUntil = now + seconds;
            brain.Body.Stop();
            brain.RaiseStunStarted(seconds);
        }

        public void Extend(StalkerBrain brain, float now)
        {
            float seconds = brain.Profile.tuning.harpoonStunSeconds;
            _stunnedUntil = Mathf.Max(_stunnedUntil, now + seconds);
            brain.RaiseStunStarted(seconds);
        }

        public override void Tick(StalkerBrain brain, float now)
        {
            if (now < _stunnedUntil)
            {
                return;
            }

            brain.RaiseStunEnded();
            StalkerBlackboard bb = brain.Blackboard;
            if (bb.IsPlayerHidden && bb.OccupiedWitnessed)
            {
                brain.BeginSearchLocker(bb.OccupiedHidable, false, now);
            }
            else if (bb.CanSeePlayer)
            {
                brain.BeginChase(now);
            }
            else if (now - bb.LastSeenTime <= brain.Profile.tuning.lastKnownMemorySeconds)
            {
                brain.BeginInvestigate(bb.LastKnownPlayerPosition, now);
            }
            else
            {
                brain.BeginPatrol(null, now);
            }
        }
    }
}
