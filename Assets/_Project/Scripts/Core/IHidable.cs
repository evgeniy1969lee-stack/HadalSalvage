using UnityEngine;

namespace HadalSalvage.Core
{
    /// <summary>
    /// Contract for lockers and hiding spots used by the player and inspected by the Stalker Mimic.
    /// </summary>
    public interface IHidable
    {
        bool IsOccupied { get; }
        bool IsDoorClosed { get; }
        Transform HideCameraPoint { get; }
        void Enter(PlayerContext ctx);
        void Exit(PlayerContext ctx);
    }
}
