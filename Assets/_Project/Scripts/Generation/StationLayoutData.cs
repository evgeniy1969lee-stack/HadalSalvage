using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Generation
{
    /// <summary>
    /// Immutable socket geometry extracted from a room prefab for pure-C# layout solving.
    /// </summary>
    public readonly struct RoomSocketSpec
    {
        public Vector3 LocalPosition { get; }
        public Vector3 LocalForward { get; }
        public string SocketTag { get; }

        public RoomSocketSpec(Vector3 localPosition, Vector3 localForward, string socketTag = "Standard")
        {
            LocalPosition = localPosition;
            Vector3 flat = new Vector3(localForward.x, 0f, localForward.z);
            LocalForward = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
            SocketTag = string.IsNullOrEmpty(socketTag) ? "Standard" : socketTag;
        }
    }

    /// <summary>
    /// Pure-data representation of a room archetype used by <see cref="StationLayoutSolver"/>.
    /// Can be constructed directly in EditMode tests or extracted from a Unity room prefab.
    /// </summary>
    public sealed class RoomBlueprint
    {
        public string RoomId { get; }
        public RoomRole Role { get; }
        public Bounds LocalBounds { get; }
        public IReadOnlyList<RoomSocketSpec> Sockets { get; }
        public float Weight { get; }
        public int MaxInstances { get; }
        public GameObject SourcePrefab { get; }

        public RoomBlueprint(
            string roomId,
            RoomRole role,
            Bounds localBounds,
            IReadOnlyList<RoomSocketSpec> sockets,
            float weight = 1f,
            int maxInstances = 0,
            GameObject sourcePrefab = null)
        {
            RoomId = string.IsNullOrEmpty(roomId) ? "room" : roomId;
            Role = role;
            LocalBounds = localBounds;
            Sockets = sockets ?? Array.Empty<RoomSocketSpec>();
            Weight = Mathf.Max(0.01f, weight);
            MaxInstances = Mathf.Max(0, maxInstances);
            SourcePrefab = sourcePrefab;
        }

        public static RoomBlueprint FromPrefab(GameObject prefab, RoomRole fallbackRole, float weight = 1f, int maxInstances = 0)
        {
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }

            RoomMetadata meta = prefab.GetComponent<RoomMetadata>();
            if (meta == null)
            {
                throw new InvalidOperationException($"Room prefab '{prefab.name}' is missing required RoomMetadata component.");
            }

            meta.InvalidateCaches();
            IReadOnlyList<DoorSocket> doorSockets = meta.GetSockets();
            var specs = new List<RoomSocketSpec>(doorSockets.Count);

            Transform root = prefab.transform;
            for (int i = 0; i < doorSockets.Count; i++)
            {
                DoorSocket ds = doorSockets[i];
                if (ds == null)
                {
                    continue;
                }

                Vector3 localPos = root.InverseTransformPoint(ds.transform.position);
                Vector3 localFwd = root.InverseTransformDirection(ds.transform.forward);
                specs.Add(new RoomSocketSpec(localPos, localFwd, ds.SocketTag));
            }

            RoomRole role = meta.Role != RoomRole.Standard ? meta.Role : fallbackRole;
            return new RoomBlueprint(meta.RoomId, role, meta.GetLocalBounds(), specs, weight, maxInstances, prefab);
        }
    }

    public sealed class StationLayoutRequest
    {
        public RoomBlueprint StartAirlock { get; }
        public RoomBlueprint ExtractionPod { get; }
        public IReadOnlyList<RoomBlueprint> RoomPool { get; }
        public int TargetRoomCount { get; }
        public int MinExtractionDepth { get; }
        public float BoundsCollisionTolerance { get; }
        public int MaxPlacementAttempts { get; }
        public int MaxSeedRetries { get; }

        public StationLayoutRequest(
            RoomBlueprint startAirlock,
            RoomBlueprint extractionPod,
            IReadOnlyList<RoomBlueprint> roomPool,
            int targetRoomCount = 12,
            int minExtractionDepth = 4,
            float boundsCollisionTolerance = 0.05f,
            int maxPlacementAttempts = 250,
            int maxSeedRetries = 16)
        {
            StartAirlock = startAirlock ?? throw new ArgumentNullException(nameof(startAirlock));
            ExtractionPod = extractionPod ?? throw new ArgumentNullException(nameof(extractionPod));
            RoomPool = roomPool ?? Array.Empty<RoomBlueprint>();
            TargetRoomCount = Mathf.Max(2, targetRoomCount);
            MinExtractionDepth = Mathf.Clamp(minExtractionDepth, 1, TargetRoomCount - 1);
            BoundsCollisionTolerance = Mathf.Clamp(boundsCollisionTolerance, 0f, 0.25f);
            MaxPlacementAttempts = Mathf.Max(10, maxPlacementAttempts);
            MaxSeedRetries = Mathf.Max(1, maxSeedRetries);
        }
    }

    public sealed class PlacedRoomNode
    {
        public int Index { get; }
        public RoomBlueprint Blueprint { get; }
        public Vector3 WorldPosition { get; }
        public Quaternion WorldRotation { get; }
        public Bounds WorldBounds { get; }
        public int GraphDepth { get; internal set; }
        public DoorSocketState[] SocketStates { get; }
        public List<int> NeighborRoomIndices { get; } = new List<int>();

        public PlacedRoomNode(int index, RoomBlueprint blueprint, Vector3 worldPos, Quaternion worldRot, Bounds worldBounds)
        {
            Index = index;
            Blueprint = blueprint;
            WorldPosition = worldPos;
            WorldRotation = worldRot;
            WorldBounds = worldBounds;
            GraphDepth = -1;
            SocketStates = new DoorSocketState[blueprint.Sockets.Count];
        }

        public Vector3 GetSocketWorldPosition(int socketIndex)
        {
            return WorldPosition + WorldRotation * Blueprint.Sockets[socketIndex].LocalPosition;
        }

        public Vector3 GetSocketWorldForward(int socketIndex)
        {
            Vector3 fwd = WorldRotation * Blueprint.Sockets[socketIndex].LocalForward;
            fwd.y = 0f;
            return fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
        }
    }

    public readonly struct CappedSocketPlacement
    {
        public int RoomIndex { get; }
        public int SocketIndex { get; }
        public Vector3 WorldPosition { get; }
        public Quaternion WorldRotation { get; }

        public CappedSocketPlacement(int roomIndex, int socketIndex, Vector3 worldPosition, Quaternion worldRotation)
        {
            RoomIndex = roomIndex;
            SocketIndex = socketIndex;
            WorldPosition = worldPosition;
            WorldRotation = worldRotation;
        }
    }

    public sealed class StationLayoutResult
    {
        public int Seed { get; }
        public int RetryIndexUsed { get; }
        public IReadOnlyList<PlacedRoomNode> Rooms { get; }
        public IReadOnlyList<CappedSocketPlacement> CappedSockets { get; }
        public int StartRoomIndex { get; }
        public int ExtractionRoomIndex { get; }
        public IReadOnlyList<int> ExtractionPathRoomIndices { get; }
        public int BoundsOverlapCount { get; }
        public bool AllRoomsReachable { get; }
        public bool IsValid { get; }
        public string FailureReason { get; }

        public bool HasExtractionPath => ExtractionRoomIndex >= 0 && ExtractionPathRoomIndices != null && ExtractionPathRoomIndices.Count >= 2;
        public int ExtractionGraphDepth => ExtractionRoomIndex >= 0 && ExtractionRoomIndex < Rooms.Count ? Rooms[ExtractionRoomIndex].GraphDepth : -1;

        public StationLayoutResult(
            int seed,
            int retryIndexUsed,
            IReadOnlyList<PlacedRoomNode> rooms,
            IReadOnlyList<CappedSocketPlacement> cappedSockets,
            int startRoomIndex,
            int extractionRoomIndex,
            IReadOnlyList<int> extractionPathRoomIndices,
            int boundsOverlapCount,
            bool allRoomsReachable,
            string failureReason = null)
        {
            Seed = seed;
            RetryIndexUsed = retryIndexUsed;
            Rooms = rooms;
            CappedSockets = cappedSockets;
            StartRoomIndex = startRoomIndex;
            ExtractionRoomIndex = extractionRoomIndex;
            ExtractionPathRoomIndices = extractionPathRoomIndices;
            BoundsOverlapCount = boundsOverlapCount;
            AllRoomsReachable = allRoomsReachable;
            FailureReason = failureReason;
            IsValid = string.IsNullOrEmpty(failureReason)
                && rooms != null
                && rooms.Count >= 2
                && extractionRoomIndex > 0
                && HasExtractionPath
                && boundsOverlapCount == 0
                && allRoomsReachable;
        }
    }

    /// <summary>
    /// Exact socket alignment (180-degree Y-axis mating) and world AABB intersection math.
    /// </summary>
    public static class RoomBoundsMath
    {
        public static void ComputeAlignedTransform(
            Vector3 parentRoomPos,
            Quaternion parentRoomRot,
            RoomSocketSpec parentSocket,
            RoomSocketSpec childSocket,
            out Vector3 childRoomPos,
            out Quaternion childRoomRot)
        {
            Vector3 parentWorldPos = parentRoomPos + parentRoomRot * parentSocket.LocalPosition;
            Vector3 parentWorldFwd = parentRoomRot * parentSocket.LocalForward;
            parentWorldFwd.y = 0f;
            parentWorldFwd = parentWorldFwd.sqrMagnitude > 1e-6f ? parentWorldFwd.normalized : Vector3.forward;

            Vector3 childLocalFwd = childSocket.LocalForward;
            childLocalFwd.y = 0f;
            childLocalFwd = childLocalFwd.sqrMagnitude > 1e-6f ? childLocalFwd.normalized : Vector3.forward;

            float parentYaw = Mathf.Atan2(parentWorldFwd.x, parentWorldFwd.z) * Mathf.Rad2Deg;
            float childLocalYaw = Mathf.Atan2(childLocalFwd.x, childLocalFwd.z) * Mathf.Rad2Deg;
            float targetYaw = NormalizeAngle360(parentYaw + 180f - childLocalYaw);

            // Snap to exact 90-degree multiples when within 0.05 deg to eliminate floating-point drift on modular grids.
            float nearest90 = Mathf.Round(targetYaw / 90f) * 90f;
            if (Mathf.Abs(Mathf.DeltaAngle(targetYaw, nearest90)) < 0.05f)
            {
                targetYaw = NormalizeAngle360(nearest90);
            }

            childRoomRot = Quaternion.Euler(0f, targetYaw, 0f);
            childRoomPos = parentWorldPos - (childRoomRot * childSocket.LocalPosition);
        }

        public static Bounds ComputeWorldBounds(Bounds localBounds, Vector3 worldPos, Quaternion worldRot)
        {
            Vector3 worldCenter = worldPos + worldRot * localBounds.center;
            Vector3 half = localBounds.extents;

            Vector3 right = worldRot * Vector3.right;
            Vector3 up = worldRot * Vector3.up;
            Vector3 forward = worldRot * Vector3.forward;

            float ex = Mathf.Abs(right.x) * half.x + Mathf.Abs(up.x) * half.y + Mathf.Abs(forward.x) * half.z;
            float ey = Mathf.Abs(right.y) * half.x + Mathf.Abs(up.y) * half.y + Mathf.Abs(forward.y) * half.z;
            float ez = Mathf.Abs(right.z) * half.x + Mathf.Abs(up.z) * half.y + Mathf.Abs(forward.z) * half.z;

            return new Bounds(worldCenter, new Vector3(ex * 2f, ey * 2f, ez * 2f));
        }

        /// <summary>
        /// Returns true iff penetration depth exceeds <paramref name="tolerance"/> on all 3 axes.
        /// Flush walls (overlap == 0) and minor trim overlaps (<= tolerance) are permitted.
        /// </summary>
        public static bool OverlapsBeyondTolerance(Bounds a, Bounds b, float tolerance)
        {
            float ox = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            if (ox <= tolerance)
            {
                return false;
            }

            float oy = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
            if (oy <= tolerance)
            {
                return false;
            }

            float oz = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
            return oz > tolerance;
        }

        public static float NormalizeAngle360(float angleDeg)
        {
            float mod = angleDeg % 360f;
            return mod < 0f ? mod + 360f : mod;
        }
    }
}
