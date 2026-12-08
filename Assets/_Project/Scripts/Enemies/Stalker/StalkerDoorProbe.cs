using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Finds a closed, un-welded door straight ahead. A door only counts when no solid (non-trigger) collider
    /// that is not part of a door stands closer, so the Stalker never opens a door behind a thin wall or around a corner.
    /// </summary>
    public sealed class StalkerDoorProbe
    {
        // Door frames and leaves sit at almost the same depth; don't let the frame hide its own door.
        private const float FrameTolerance = 0.1f;

        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private readonly Dictionary<Collider, IDoor> _doorCache = new();
        private readonly Transform _self;

        public StalkerDoorProbe(Transform self)
        {
            _self = self;
        }

        public IDoor FindClosedDoor(Vector3 origin, Vector3 direction, float distance, LayerMask mask)
        {
            if (direction.sqrMagnitude < 0.0001f || distance <= 0f)
            {
                return null;
            }

            int count = Physics.RaycastNonAlloc(origin, direction.normalized, _hits, distance, mask,
                QueryTriggerInteraction.Collide);
            IDoor nearestDoor = null;
            float doorDistance = float.PositiveInfinity;
            float wallDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Collider hit = _hits[i].collider;
                if (hit == null || (_self != null && hit.transform.IsChildOf(_self)))
                {
                    continue;
                }

                float hitDistance = _hits[i].distance;
                IDoor door = LookupDoor(hit);
                if (door != null && !door.IsOpen && !door.IsWelded)
                {
                    if (hitDistance < doorDistance)
                    {
                        nearestDoor = door;
                        doorDistance = hitDistance;
                    }
                }
                else if (!hit.isTrigger && hitDistance < wallDistance)
                {
                    wallDistance = hitDistance;
                }
            }

            return doorDistance <= wallDistance + FrameTolerance ? nearestDoor : null;
        }

        private IDoor LookupDoor(Collider collider)
        {
            if (!_doorCache.TryGetValue(collider, out IDoor door))
            {
                door = collider.GetComponentInParent<IDoor>();
                _doorCache[collider] = door;
            }

            return door != null && !(door is Object unityObject && unityObject == null) ? door : null;
        }
    }
}
