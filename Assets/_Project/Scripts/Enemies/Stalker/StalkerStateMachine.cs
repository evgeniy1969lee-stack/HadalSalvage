using System;

namespace HadalSalvage.Enemies.Stalker
{
    public abstract class StalkerState
    {
        public abstract StalkerStateId Id { get; }

        public virtual void Enter(StalkerBrain brain, float now)
        {
        }

        public virtual void Tick(StalkerBrain brain, float now)
        {
        }

        public virtual void Exit(StalkerBrain brain)
        {
        }
    }

    /// <summary>
    /// Queued-transition FSM: a request made inside Enter/Tick/Exit is applied after that call returns,
    /// so states never re-enter the machine and the initial state's Enter runs like any other.
    /// </summary>
    public sealed class StalkerStateMachine
    {
        private const int MaxTransitionsPerApply = 8;

        private readonly StalkerBrain _brain;
        private StalkerState _queued;

        public StalkerStateMachine(StalkerBrain brain)
        {
            _brain = brain;
        }

        public StalkerState Current { get; private set; }
        public float EnteredAt { get; private set; }
        public bool IsBusy { get; private set; }

        /// <summary>(previous, next). Previous equals next for the initial state and for restarts.</summary>
        public event Action<StalkerStateId, StalkerStateId> StateChanged;

        public void Request(StalkerState next)
        {
            if (next != null)
            {
                _queued = next;
            }
        }

        public void Tick(float now)
        {
            IsBusy = true;
            try
            {
                Current?.Tick(_brain, now);
            }
            finally
            {
                IsBusy = false;
            }

            Apply(now);
        }

        public void Apply(float now)
        {
            if (IsBusy)
            {
                return;
            }

            IsBusy = true;
            try
            {
                for (int i = 0; _queued != null && i < MaxTransitionsPerApply; i++)
                {
                    StalkerState next = _queued;
                    _queued = null;
                    StalkerState previous = Current;
                    previous?.Exit(_brain);
                    Current = next;
                    EnteredAt = now;
                    next.Enter(_brain, now);
                    StateChanged?.Invoke(previous != null ? previous.Id : next.Id, next.Id);
                }
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
