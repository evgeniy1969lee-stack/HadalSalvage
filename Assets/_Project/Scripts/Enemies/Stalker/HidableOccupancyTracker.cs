using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Watches known hiding spots and reports the moment one becomes occupied or free.
    /// <see cref="IHidable"/> has no events, so the Stalker polls at its perception rate.
    /// </summary>
    public sealed class HidableOccupancyTracker
    {
        private readonly List<IHidable> _hidables = new();
        private readonly List<bool> _wasOccupied = new();

        public int Count => _hidables.Count;

        /// <summary>The spot the player is in right now, or null.</summary>
        public IHidable Occupied { get; private set; }

        public void Clear()
        {
            _hidables.Clear();
            _wasOccupied.Clear();
            Occupied = null;
        }

        /// <summary>A spot that is already occupied is reported as entered on the next poll (unwitnessed).</summary>
        public void Add(IHidable hidable)
        {
            if (hidable == null || _hidables.Contains(hidable))
            {
                return;
            }

            _hidables.Add(hidable);
            _wasOccupied.Add(false);
        }

        public bool Poll(out IHidable entered, out IHidable exited)
        {
            entered = null;
            exited = null;
            Occupied = null;
            for (int i = 0; i < _hidables.Count; i++)
            {
                IHidable hidable = _hidables[i];
                bool occupied = IsAlive(hidable) && hidable.IsOccupied;
                if (occupied && Occupied == null)
                {
                    Occupied = hidable;
                }

                if (occupied == _wasOccupied[i])
                {
                    continue;
                }

                _wasOccupied[i] = occupied;
                if (occupied)
                {
                    entered = hidable;
                }
                else
                {
                    exited = hidable;
                }
            }

            return entered != null || exited != null;
        }

        private static bool IsAlive(IHidable hidable) => !(hidable is Object unityObject && unityObject == null);
    }
}
