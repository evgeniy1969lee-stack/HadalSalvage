using System;
using HadalSalvage.Core;
using Object = UnityEngine.Object;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Door-opening timing, kept free of physics: when a closed, un-welded door is ahead the body holds still
    /// for the pause, then opens it with <c>Toggle(byEnemy: true)</c>. Welded doors are left alone
    /// (they carve the NavMesh, so routes go around them).
    /// </summary>
    public sealed class StalkerDoorOpener
    {
        private const float RetryCooldownSeconds = 1.5f;

        private IDoor _pending;
        private float _openAt;
        private IDoor _lastOpened;
        private float _lastOpenedUntil;

        public bool IsOpening => _pending != null;

        public event Action<IDoor> DoorOpening;

        /// <summary>Returns true while the body must stay still.</summary>
        public bool Tick(float now, IDoor doorAhead, float pauseSeconds)
        {
            if (_pending != null)
            {
                if (!IsAlive(_pending) || _pending.IsOpen || _pending.IsWelded)
                {
                    _pending = null;
                    return false;
                }

                if (now < _openAt)
                {
                    return true;
                }

                IDoor door = _pending;
                _pending = null;
                _lastOpened = door;
                _lastOpenedUntil = now + RetryCooldownSeconds;
                door.Toggle(true);
                return false;
            }

            if (!ShouldOpen(doorAhead, now))
            {
                return false;
            }

            _pending = doorAhead;
            _openAt = now + pauseSeconds;
            DoorOpening?.Invoke(doorAhead);
            return true;
        }

        public void Cancel() => _pending = null;

        private bool ShouldOpen(IDoor door, float now)
        {
            return door != null && IsAlive(door) && !door.IsOpen && !door.IsWelded &&
                   !(ReferenceEquals(door, _lastOpened) && now < _lastOpenedUntil);
        }

        private static bool IsAlive(IDoor door) => !(door is Object unityObject && unityObject == null);
    }
}
