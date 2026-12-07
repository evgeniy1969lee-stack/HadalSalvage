using UnityEngine;

namespace HadalSalvage.Core
{
    /// <summary>
    /// Lightweight context passed from the player controller to interactables and hiding spots.
    /// Shared contract between Dev 1 (systems) and Dev 2 (player/tools).
    /// </summary>
    public sealed class PlayerContext
    {
        public GameObject PlayerObject { get; }
        public Transform PlayerTransform { get; }
        public Transform CameraTransform { get; }
        public IDamageable Damageable { get; }
        public IPlayerLightState LightState { get; }
        public bool HasCutter { get; set; }
        public float CarryWeightKg { get; set; }

        public PlayerContext(
            GameObject playerObject = null,
            Transform playerTransform = null,
            Transform cameraTransform = null,
            IDamageable damageable = null,
            IPlayerLightState lightState = null,
            bool hasCutter = false,
            float carryWeightKg = 0f)
        {
            PlayerObject = playerObject;
            PlayerTransform = playerTransform != null ? playerTransform : (playerObject != null ? playerObject.transform : null);
            CameraTransform = cameraTransform;
            Damageable = damageable;
            LightState = lightState;
            HasCutter = hasCutter;
            CarryWeightKg = carryWeightKg;
        }
    }
}
