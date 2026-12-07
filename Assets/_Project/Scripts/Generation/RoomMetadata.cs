using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Generation
{
    public enum RoomRole
    {
        Standard = 0,
        Connector = 1,
        StartAirlock = 2,
        ExtractionPod = 3
    }

    /// <summary>
    /// Root metadata component required on every procedural room prefab in Assets/_Project/Prefabs/Rooms/.
    /// Provides local collision Bounds (multiples of 4.0m on X/Z) and caches child sockets/spawn anchors.
    /// </summary>
    public sealed class RoomMetadata : MonoBehaviour
    {
        [Header("Room Identity")]
        [SerializeField] private string roomId = "room_unnamed";
        [SerializeField] private RoomRole role = RoomRole.Standard;

        [Header("Footprint Bounds (Local Space)")]
        [SerializeField] private BoxCollider boundsCollider;
        [SerializeField] private Bounds localBounds = new Bounds(new Vector3(0f, 2f, 0f), new Vector3(8f, 4f, 8f));

        private DoorSocket[] _cachedSockets;
        private LootSpawnPoint[] _cachedLootPoints;
        private EnemySpawnPoint[] _cachedEnemyPoints;

        public string RoomId => string.IsNullOrEmpty(roomId) ? gameObject.name : roomId;
        public RoomRole Role => role;
        public BoxCollider BoundsCollider => boundsCollider;

        /// <summary>
        /// Returns the room's local-space bounding volume, preferring <see cref="boundsCollider"/> if assigned.
        /// </summary>
        public Bounds GetLocalBounds()
        {
            if (boundsCollider != null)
            {
                Vector3 center = boundsCollider.transform == transform
                    ? boundsCollider.center
                    : transform.InverseTransformPoint(boundsCollider.transform.TransformPoint(boundsCollider.center));

                Vector3 scale = boundsCollider.transform == transform
                    ? Vector3.one
                    : boundsCollider.transform.localScale;

                Vector3 size = new Vector3(
                    Mathf.Abs(boundsCollider.size.x * scale.x),
                    Mathf.Abs(boundsCollider.size.y * scale.y),
                    Mathf.Abs(boundsCollider.size.z * scale.z));

                return new Bounds(center, size);
            }

            return localBounds;
        }

        public void ConfigureForProceduralSetup(string id, RoomRole roomRole, Bounds bounds, BoxCollider collider = null)
        {
            roomId = id;
            role = roomRole;
            localBounds = bounds;
            boundsCollider = collider;
            InvalidateCaches();
        }

        public IReadOnlyList<DoorSocket> GetSockets()
        {
            if (_cachedSockets == null)
            {
                _cachedSockets = GetComponentsInChildren<DoorSocket>(true);
            }

            return _cachedSockets;
        }

        public IReadOnlyList<LootSpawnPoint> GetLootSpawnPoints()
        {
            if (_cachedLootPoints == null)
            {
                _cachedLootPoints = GetComponentsInChildren<LootSpawnPoint>(true);
            }

            return _cachedLootPoints;
        }

        public IReadOnlyList<EnemySpawnPoint> GetEnemySpawnPoints()
        {
            if (_cachedEnemyPoints == null)
            {
                _cachedEnemyPoints = GetComponentsInChildren<EnemySpawnPoint>(true);
            }

            return _cachedEnemyPoints;
        }

        public void InvalidateCaches()
        {
            _cachedSockets = null;
            _cachedLootPoints = null;
            _cachedEnemyPoints = null;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Bounds b = GetLocalBounds();
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.1f, 0.9f, 0.6f, 0.85f);
            Gizmos.DrawWireCube(b.center, b.size);
            Gizmos.matrix = Matrix4x4.identity;
        }
#endif
    }
}
