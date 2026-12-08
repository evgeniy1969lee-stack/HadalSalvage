using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// A hiding spot snapshot the brain can reason about without touching Unity objects.
    /// </summary>
    public readonly struct HidableSpot
    {
        public IHidable Hidable { get; }
        public Vector3 Position { get; }

        /// <summary>Where the Stalker stands to growl at and rip open the locker door.</summary>
        public Vector3 ApproachPoint { get; }

        public bool IsValid => Hidable != null;

        public HidableSpot(IHidable hidable, Vector3 position, Vector3 approachPoint)
        {
            Hidable = hidable;
            Position = position;
            ApproachPoint = approachPoint;
        }

        public bool Is(IHidable other) => Hidable != null && ReferenceEquals(Hidable, other);

        /// <summary>
        /// Builds a spot in front of the locker. <see cref="IHidable.HideCameraPoint"/> looks out through the door,
        /// so its forward axis points to the side the Stalker should stand on.
        /// </summary>
        public static HidableSpot From(IHidable hidable, float approachDistance)
        {
            if (hidable == null || (hidable is Object destroyed && destroyed == null))
            {
                return default;
            }

            Transform hidePoint = hidable.HideCameraPoint;
            Transform root = hidable is Component component ? component.transform : hidePoint;
            Vector3 position = root != null ? root.position : Vector3.zero;
            Vector3 forward = hidePoint != null ? hidePoint.forward : (root != null ? root.forward : Vector3.forward);
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }

            Vector3 approach = position + forward.normalized * approachDistance;
            return new HidableSpot(hidable, position, approach);
        }
    }
}
