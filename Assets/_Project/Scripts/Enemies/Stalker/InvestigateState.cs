namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Goes to a heard noise or last-known position and looks around. In sniff mode it walks up to an occupied
    /// locker it did NOT see being entered and listens: a held breath makes it leave, calm breathing gives the player away.
    /// A panic gasp is handled by the brain and switches straight to <see cref="SearchLockerState"/>.
    /// </summary>
    public sealed class InvestigateState : StalkerState
    {
        private enum Phase
        {
            Travel,
            LookAround,
            SniffApproach,
            Sniff
        }

        private Phase _phase;
        private HidableSpot _sniffTarget;
        private float _phaseEndsAt;
        private float _lastTickAt;
        private float _calmBreathSeconds;

        public override StalkerStateId Id => StalkerStateId.Investigate;

        public bool IsSniffing => _phase == Phase.SniffApproach || _phase == Phase.Sniff;

        public override void Enter(StalkerBrain brain, float now)
        {
            StalkerBlackboard bb = brain.Blackboard;
            _sniffTarget = bb.SniffTarget;
            _lastTickAt = now;
            if (_sniffTarget.IsValid)
            {
                _phase = Phase.SniffApproach;
                if (!brain.Body.MoveTo(_sniffTarget.ApproachPoint, brain.Profile.investigateSpeed))
                {
                    BeginSniff(brain, now);
                }

                return;
            }

            _phase = Phase.Travel;
            if (!brain.Body.MoveTo(bb.InvestigatePoint, brain.Profile.investigateSpeed))
            {
                BeginLookAround(brain, now);
            }
        }

        public override void Tick(StalkerBrain brain, float now)
        {
            float deltaTime = now - _lastTickAt;
            _lastTickAt = now;
            IStalkerBody body = brain.Body;
            switch (_phase)
            {
                case Phase.Travel:
                    if (body.HasArrived || body.IsStuck)
                    {
                        BeginLookAround(brain, now);
                    }

                    break;
                case Phase.LookAround:
                    if (now >= _phaseEndsAt)
                    {
                        brain.BeginPatrol(null, now);
                    }

                    break;
                case Phase.SniffApproach:
                    if (!brain.Blackboard.OccupiedHidable.Is(_sniffTarget.Hidable))
                    {
                        BeginLookAround(brain, now);
                    }
                    else if (body.HasArrived || body.IsStuck)
                    {
                        BeginSniff(brain, now);
                    }

                    break;
                case Phase.Sniff:
                    TickSniff(brain, now, deltaTime);
                    break;
            }
        }

        public override void Exit(StalkerBrain brain)
        {
            _phase = Phase.Travel;
            _sniffTarget = default;
        }

        private void TickSniff(StalkerBrain brain, float now, float deltaTime)
        {
            StalkerBlackboard bb = brain.Blackboard;
            if (!bb.OccupiedHidable.Is(_sniffTarget.Hidable))
            {
                BeginLookAround(brain, now);
                return;
            }

            StalkerTuning tuning = brain.Profile.tuning;
            if (!bb.PlayerHoldingBreath)
            {
                _calmBreathSeconds += deltaTime;
                if (tuning.hearsCalmBreathing && _calmBreathSeconds > tuning.calmBreathGraceSeconds)
                {
                    brain.FinishSniff(_sniffTarget, now);
                    brain.BeginSearchLocker(_sniffTarget, false, now);
                    return;
                }
            }

            if (now >= _phaseEndsAt)
            {
                brain.FinishSniff(_sniffTarget, now);
                brain.BeginPatrol(_sniffTarget.Position, now);
            }
        }

        private void BeginSniff(StalkerBrain brain, float now)
        {
            _phase = Phase.Sniff;
            _calmBreathSeconds = 0f;
            _phaseEndsAt = now + brain.Profile.tuning.lockerSniffSeconds;
            brain.Body.Stop();
            brain.Body.TurnTowards(_sniffTarget.Position, false);
        }

        private void BeginLookAround(StalkerBrain brain, float now)
        {
            _phase = Phase.LookAround;
            _phaseEndsAt = now + brain.Profile.tuning.lookAroundSeconds;
            brain.Body.Stop();
        }
    }
}
