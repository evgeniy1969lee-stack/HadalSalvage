using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// Sight check, cheap to expensive: range (x2.5 when the player's light is on), view cone (skipped while chasing),
    /// then rays to the head and chest. Hidden players are filtered out by the caller.
    /// </summary>
    public sealed class StalkerSenses
    {
        private const float ChestHeight = 1f;

        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private readonly Transform _self;

        public StalkerSenses(Transform self)
        {
            _self = self;
        }

        public bool CanSee(PlayerContext target, Transform eyes, StalkerProfile profile, bool chasing, LayerMask sightMask)
        {
            Transform player = target?.PlayerTransform;
            if (player == null)
            {
                return false;
            }

            Vector3 eye = eyes != null ? eyes.position : _self.position + Vector3.up * 1.6f;
            float range = StalkerPerceptionRules.SightRange(profile, IsLightOn(target.LightState));
            Vector3 chest = player.position + Vector3.up * ChestHeight;
            Vector3 toChest = chest - eye;
            if (toChest.sqrMagnitude > range * range)
            {
                return false;
            }

            if (!chasing && toChest.sqrMagnitude > 0.0001f)
            {
                Vector3 forward = eyes != null ? eyes.forward : _self.forward;
                float cosHalfAngle = Mathf.Cos(profile.visionHalfAngleDeg * Mathf.Deg2Rad);
                if (Vector3.Dot(forward, toChest.normalized) < cosHalfAngle)
                {
                    return false;
                }
            }

            Transform playerRoot = target.PlayerObject != null ? target.PlayerObject.transform : player;
            Transform camera = target.CameraTransform;
            Vector3 head = camera != null ? camera.position : player.position + Vector3.up * 1.6f;
            return HasLineOfSight(eye, head, playerRoot, sightMask) || HasLineOfSight(eye, chest, playerRoot, sightMask);
        }

        private bool HasLineOfSight(Vector3 origin, Vector3 point, Transform playerRoot, LayerMask sightMask)
        {
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance <= Mathf.Epsilon)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(origin, offset / distance, _hits, distance, sightMask,
                QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Transform nearestHit = null;
            for (int i = 0; i < count; i++)
            {
                Collider hit = _hits[i].collider;
                if (hit == null || hit.transform.IsChildOf(_self) || _hits[i].distance >= nearest)
                {
                    continue;
                }

                nearest = _hits[i].distance;
                nearestHit = hit.transform;
            }

            return nearestHit == null || nearestHit.IsChildOf(playerRoot);
        }

        private static bool IsLightOn(IPlayerLightState light)
        {
            return light != null && !(light is Object source && source == null) && light.IsLightOn;
        }
    }
}
