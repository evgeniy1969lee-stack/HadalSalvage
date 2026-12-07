using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Generation
{
    /// <summary>
    /// Pure C# deterministic procedural floor layout solver (zero MonoBehaviour/Scene coupling).
    /// Mates rooms by DoorSocket (+Z outward, 180-deg Y alignment), enforces Bounds collision
    /// checks with 0.05m wall-touch tolerance, guarantees exactly 1 ExtractionPod in the farthest
    /// graph zone from StartAirlock, and caps all remaining open sockets with bulkheads.
    /// </summary>
    public static class StationLayoutSolver
    {
        private const float FlushSocketPositionEpsilon = 0.08f;
        private const float OppositeFacingDotThreshold = -0.98f;

        private struct OpenSocketRef
        {
            public int RoomIndex;
            public int SocketIndex;

            public OpenSocketRef(int roomIndex, int socketIndex)
            {
                RoomIndex = roomIndex;
                SocketIndex = socketIndex;
            }
        }

        public static StationLayoutResult Generate(int seed, StationLayoutRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (request.StartAirlock.Sockets.Count == 0)
            {
                return new StationLayoutResult(seed, 0, Array.Empty<PlacedRoomNode>(), Array.Empty<CappedSocketPlacement>(), -1, -1, Array.Empty<int>(), 0, false, "StartAirlock has 0 DoorSockets.");
            }

            if (request.ExtractionPod.Sockets.Count == 0)
            {
                return new StationLayoutResult(seed, 0, Array.Empty<PlacedRoomNode>(), Array.Empty<CappedSocketPlacement>(), -1, -1, Array.Empty<int>(), 0, false, "ExtractionPod has 0 DoorSockets.");
            }

            StationLayoutResult bestResult = null;
            var rootRng = new DeterministicRng(seed);

            for (int retry = 0; retry < request.MaxSeedRetries; retry++)
            {
                int attemptSeed = retry == 0 ? seed : rootRng.DeriveSubSeed((uint)(0x1000 + retry));
                var rng = new DeterministicRng(attemptSeed);

                StationLayoutResult candidate = GenerateSingleAttempt(seed, retry, request, ref rng);
                if (candidate.IsValid)
                {
                    if (candidate.ExtractionGraphDepth >= request.MinExtractionDepth || retry == request.MaxSeedRetries - 1)
                    {
                        return candidate;
                    }

                    if (bestResult == null || candidate.ExtractionGraphDepth > bestResult.ExtractionGraphDepth)
                    {
                        bestResult = candidate;
                    }
                }
                else if (bestResult == null)
                {
                    bestResult = candidate;
                }
            }

            return bestResult;
        }

        private static StationLayoutResult GenerateSingleAttempt(
            int originalSeed,
            int retryIndex,
            StationLayoutRequest request,
            ref DeterministicRng rng)
        {
            var rooms = new List<PlacedRoomNode>(request.TargetRoomCount + 2);
            var openFrontier = new List<OpenSocketRef>();
            var blueprintCounts = new Dictionary<RoomBlueprint, int>();

            // 1. Place Start Airlock at world origin
            Bounds startBounds = RoomBoundsMath.ComputeWorldBounds(request.StartAirlock.LocalBounds, Vector3.zero, Quaternion.identity);
            var startNode = new PlacedRoomNode(0, request.StartAirlock, Vector3.zero, Quaternion.identity, startBounds);
            startNode.GraphDepth = 0;
            rooms.Add(startNode);
            EnqueueOpenSockets(startNode, openFrontier);

            // 2. Iteratively attach regular rooms up to TargetRoomCount - 1 (reserving 1 slot for ExtractionPod)
            int targetRegularCount = Mathf.Max(1, request.TargetRoomCount - 1);
            int attempts = 0;

            while (rooms.Count < targetRegularCount && openFrontier.Count > 0 && attempts < request.MaxPlacementAttempts)
            {
                attempts++;
                int frontierIdx = PickFrontierSocketIndex(rooms, openFrontier, ref rng);
                OpenSocketRef openRef = openFrontier[frontierIdx];
                openFrontier.RemoveAt(frontierIdx);

                PlacedRoomNode parentRoom = rooms[openRef.RoomIndex];
                if (parentRoom.SocketStates[openRef.SocketIndex] != DoorSocketState.Open)
                {
                    continue;
                }

                bool preferMultiSocket = openFrontier.Count == 0 && rooms.Count + 1 < targetRegularCount;
                List<RoomBlueprint> orderedCandidates = BuildWeightedCandidateOrder(request.RoomPool, blueprintCounts, preferMultiSocket, ref rng);

                bool placed = false;
                for (int c = 0; c < orderedCandidates.Count && !placed; c++)
                {
                    RoomBlueprint bp = orderedCandidates[c];
                    if (TryAttachBlueprint(rooms, openFrontier, parentRoom, openRef.SocketIndex, bp, request.BoundsCollisionTolerance, ref rng, out PlacedRoomNode newNode))
                    {
                        blueprintCounts.TryGetValue(bp, out int curCount);
                        blueprintCounts[bp] = curCount + 1;
                        LinkAdjacentFlushSockets(rooms, newNode, request.BoundsCollisionTolerance);
                        placed = true;
                    }
                }

                // All candidates collided -> roll back and seal this socket with a bulkhead
                if (!placed)
                {
                    parentRoom.SocketStates[openRef.SocketIndex] = DoorSocketState.Capped;
                }
            }

            // 3. Recompute exact BFS depths from Start (node 0)
            ComputeBfsDepths(rooms, 0, out _);

            // 4. Guarantee exactly 1 ExtractionPod placed in the truly farthest graph zone from Start
            int extractionIndex = TryPlaceExtractionInFarthestZone(rooms, request.ExtractionPod, request.BoundsCollisionTolerance, ref rng);

            if (extractionIndex < 0)
            {
                return BuildVerifiedResult(originalSeed, retryIndex, rooms, -1, request.BoundsCollisionTolerance, "Could not place ExtractionPod without Bounds collision.");
            }

            // 5. Seal all remaining open sockets with dead-end bulkheads
            return BuildVerifiedResult(originalSeed, retryIndex, rooms, extractionIndex, request.BoundsCollisionTolerance, null);
        }

        private static int PickFrontierSocketIndex(List<PlacedRoomNode> rooms, List<OpenSocketRef> frontier, ref DeterministicRng rng)
        {
            if (frontier.Count <= 1)
            {
                return 0;
            }

            // 70% bias toward deeper frontier sockets to elongate the station; 30% uniform branching
            if (rng.NextFloat() < 0.70f)
            {
                int bestDepth = -1;
                var deepest = new List<int>();
                for (int i = 0; i < frontier.Count; i++)
                {
                    int d = rooms[frontier[i].RoomIndex].GraphDepth;
                    if (d > bestDepth)
                    {
                        bestDepth = d;
                        deepest.Clear();
                        deepest.Add(i);
                    }
                    else if (d == bestDepth)
                    {
                        deepest.Add(i);
                    }
                }

                return deepest[rng.NextInt(deepest.Count)];
            }

            return rng.NextInt(frontier.Count);
        }

        private static List<RoomBlueprint> BuildWeightedCandidateOrder(
            IReadOnlyList<RoomBlueprint> pool,
            Dictionary<RoomBlueprint, int> counts,
            bool preferMultiSocket,
            ref DeterministicRng rng)
        {
            var eligibleMulti = new List<RoomBlueprint>();
            var eligibleSingle = new List<RoomBlueprint>();

            for (int i = 0; i < pool.Count; i++)
            {
                RoomBlueprint bp = pool[i];
                if (bp == null || bp.Sockets.Count == 0)
                {
                    continue;
                }

                if (bp.MaxInstances > 0 && counts.TryGetValue(bp, out int used) && used >= bp.MaxInstances)
                {
                    continue;
                }

                if (bp.Sockets.Count >= 2)
                {
                    eligibleMulti.Add(bp);
                }
                else
                {
                    eligibleSingle.Add(bp);
                }
            }

            var ordered = new List<RoomBlueprint>(eligibleMulti.Count + eligibleSingle.Count);
            if (preferMultiSocket && eligibleMulti.Count > 0)
            {
                AppendWeightedShuffle(eligibleMulti, ordered, ref rng);
                AppendWeightedShuffle(eligibleSingle, ordered, ref rng);
            }
            else
            {
                var combined = new List<RoomBlueprint>(eligibleMulti.Count + eligibleSingle.Count);
                combined.AddRange(eligibleMulti);
                combined.AddRange(eligibleSingle);
                AppendWeightedShuffle(combined, ordered, ref rng);
            }

            return ordered;
        }

        private static void AppendWeightedShuffle(List<RoomBlueprint> source, List<RoomBlueprint> dest, ref DeterministicRng rng)
        {
            var remaining = new List<RoomBlueprint>(source);
            while (remaining.Count > 0)
            {
                float totalWeight = 0f;
                for (int i = 0; i < remaining.Count; i++)
                {
                    totalWeight += remaining[i].Weight;
                }

                float roll = rng.NextFloat() * totalWeight;
                float accum = 0f;
                int picked = remaining.Count - 1;
                for (int i = 0; i < remaining.Count; i++)
                {
                    accum += remaining[i].Weight;
                    if (roll < accum)
                    {
                        picked = i;
                        break;
                    }
                }

                dest.Add(remaining[picked]);
                remaining.RemoveAt(picked);
            }
        }

        private static bool TryAttachBlueprint(
            List<PlacedRoomNode> rooms,
            List<OpenSocketRef> openFrontier,
            PlacedRoomNode parentRoom,
            int parentSocketIndex,
            RoomBlueprint candidate,
            float tolerance,
            ref DeterministicRng rng,
            out PlacedRoomNode createdNode,
            int ignoreRoomIndex = -1)
        {
            createdNode = null;
            RoomSocketSpec parentSpec = parentRoom.Blueprint.Sockets[parentSocketIndex];

            var socketOrder = new List<int>(candidate.Sockets.Count);
            for (int i = 0; i < candidate.Sockets.Count; i++)
            {
                socketOrder.Add(i);
            }

            rng.Shuffle(socketOrder);

            for (int i = 0; i < socketOrder.Count; i++)
            {
                int childSocketIdx = socketOrder[i];
                RoomSocketSpec childSpec = candidate.Sockets[childSocketIdx];
                if (!string.Equals(parentSpec.SocketTag, childSpec.SocketTag, StringComparison.Ordinal))
                {
                    continue;
                }

                RoomBoundsMath.ComputeAlignedTransform(
                    parentRoom.WorldPosition,
                    parentRoom.WorldRotation,
                    parentSpec,
                    childSpec,
                    out Vector3 childPos,
                    out Quaternion childRot);

                Bounds childBounds = RoomBoundsMath.ComputeWorldBounds(candidate.LocalBounds, childPos, childRot);

                if (IntersectsAnyPlacedRoom(rooms, childBounds, tolerance, ignoreRoomIndex))
                {
                    continue;
                }

                int newIndex = ignoreRoomIndex >= 0 ? ignoreRoomIndex : rooms.Count;
                createdNode = new PlacedRoomNode(newIndex, candidate, childPos, childRot, childBounds);
                createdNode.GraphDepth = parentRoom.GraphDepth + 1;
                createdNode.SocketStates[childSocketIdx] = DoorSocketState.Connected;
                parentRoom.SocketStates[parentSocketIndex] = DoorSocketState.Connected;

                if (ignoreRoomIndex >= 0)
                {
                    rooms[ignoreRoomIndex] = createdNode;
                }
                else
                {
                    rooms.Add(createdNode);
                }

                ConnectGraphEdge(parentRoom, createdNode);

                if (openFrontier != null)
                {
                    EnqueueOpenSockets(createdNode, openFrontier);
                }

                return true;
            }

            return false;
        }

        private static bool IntersectsAnyPlacedRoom(List<PlacedRoomNode> rooms, Bounds candidateBounds, float tolerance, int ignoreIndex = -1)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                if (i == ignoreIndex || rooms[i] == null)
                {
                    continue;
                }

                if (RoomBoundsMath.OverlapsBeyondTolerance(rooms[i].WorldBounds, candidateBounds, tolerance))
                {
                    return true;
                }
            }

            return false;
        }

        private static void LinkAdjacentFlushSockets(List<PlacedRoomNode> rooms, PlacedRoomNode newNode, float tolerance)
        {
            float posSqEps = FlushSocketPositionEpsilon * FlushSocketPositionEpsilon;

            for (int ns = 0; ns < newNode.Blueprint.Sockets.Count; ns++)
            {
                if (newNode.SocketStates[ns] != DoorSocketState.Open)
                {
                    continue;
                }

                Vector3 newPos = newNode.GetSocketWorldPosition(ns);
                Vector3 newFwd = newNode.GetSocketWorldForward(ns);
                string newTag = newNode.Blueprint.Sockets[ns].SocketTag;

                for (int r = 0; r < rooms.Count; r++)
                {
                    PlacedRoomNode other = rooms[r];
                    if (other == null || other.Index == newNode.Index)
                    {
                        continue;
                    }

                    for (int os = 0; os < other.Blueprint.Sockets.Count; os++)
                    {
                        if (other.SocketStates[os] != DoorSocketState.Open)
                        {
                            continue;
                        }

                        if (!string.Equals(newTag, other.Blueprint.Sockets[os].SocketTag, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        Vector3 otherPos = other.GetSocketWorldPosition(os);
                        if ((newPos - otherPos).sqrMagnitude > posSqEps)
                        {
                            continue;
                        }

                        Vector3 otherFwd = other.GetSocketWorldForward(os);
                        if (Vector3.Dot(newFwd, otherFwd) <= OppositeFacingDotThreshold)
                        {
                            newNode.SocketStates[ns] = DoorSocketState.Connected;
                            other.SocketStates[os] = DoorSocketState.Connected;
                            ConnectGraphEdge(newNode, other);
                            break;
                        }
                    }

                    if (newNode.SocketStates[ns] == DoorSocketState.Connected)
                    {
                        break;
                    }
                }
            }
        }

        private static int TryPlaceExtractionInFarthestZone(
            List<PlacedRoomNode> rooms,
            RoomBlueprint extractionBp,
            float tolerance,
            ref DeterministicRng rng)
        {
            int maxRegularDepth = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].GraphDepth > maxRegularDepth)
                {
                    maxRegularDepth = rooms[i].GraphDepth;
                }
            }

            // First try open sockets whose resulting extraction depth is at least maxRegularDepth
            int atMaxDepth = TryPlaceExtractionAtFarthestSocket(rooms, extractionBp, tolerance, ref rng, minParentDepth: maxRegularDepth - 1);
            if (atMaxDepth >= 0)
            {
                return atMaxDepth;
            }

            // If deepest rooms are dead-end leaves without open sockets (or blocked), swap the farthest leaf
            int swappedLeaf = TrySwapFarthestLeafWithExtraction(rooms, extractionBp, tolerance, ref rng);
            if (swappedLeaf >= 0)
            {
                return swappedLeaf;
            }

            // Final fallback: attach to the deepest open socket anywhere in the graph
            return TryPlaceExtractionAtFarthestSocket(rooms, extractionBp, tolerance, ref rng, minParentDepth: 0);
        }

        private static int TryPlaceExtractionAtFarthestSocket(
            List<PlacedRoomNode> rooms,
            RoomBlueprint extractionBp,
            float tolerance,
            ref DeterministicRng rng,
            int minParentDepth = 0)
        {
            Vector3 startCenter = rooms[0].WorldBounds.center;
            var openCandidates = new List<OpenSocketRef>();

            for (int r = 0; r < rooms.Count; r++)
            {
                PlacedRoomNode node = rooms[r];
                if (node.GraphDepth < minParentDepth)
                {
                    continue;
                }

                for (int s = 0; s < node.SocketStates.Length; s++)
                {
                    if (node.SocketStates[s] == DoorSocketState.Open)
                    {
                        openCandidates.Add(new OpenSocketRef(r, s));
                    }
                }
            }

            // Sort descending by graph depth, then descending by XZ distance from start
            openCandidates.Sort((a, b) =>
            {
                int depthCmp = rooms[b.RoomIndex].GraphDepth.CompareTo(rooms[a.RoomIndex].GraphDepth);
                if (depthCmp != 0)
                {
                    return depthCmp;
                }

                Vector3 pa = rooms[a.RoomIndex].GetSocketWorldPosition(a.SocketIndex) - startCenter;
                Vector3 pb = rooms[b.RoomIndex].GetSocketWorldPosition(b.SocketIndex) - startCenter;
                float distSqA = pa.x * pa.x + pa.z * pa.z;
                float distSqB = pb.x * pb.x + pb.z * pb.z;
                return distSqB.CompareTo(distSqA);
            });

            for (int i = 0; i < openCandidates.Count; i++)
            {
                OpenSocketRef openRef = openCandidates[i];
                PlacedRoomNode parentRoom = rooms[openRef.RoomIndex];
                if (TryAttachBlueprint(rooms, null, parentRoom, openRef.SocketIndex, extractionBp, tolerance, ref rng, out PlacedRoomNode extractionNode))
                {
                    return extractionNode.Index;
                }
            }

            return -1;
        }

        private static int TrySwapFarthestLeafWithExtraction(
            List<PlacedRoomNode> rooms,
            RoomBlueprint extractionBp,
            float tolerance,
            ref DeterministicRng rng)
        {
            var leaves = new List<PlacedRoomNode>();
            for (int i = 1; i < rooms.Count; i++)
            {
                if (rooms[i].NeighborRoomIndices.Count == 1)
                {
                    leaves.Add(rooms[i]);
                }
            }

            leaves.Sort((a, b) => b.GraphDepth.CompareTo(a.GraphDepth));

            for (int i = 0; i < leaves.Count; i++)
            {
                PlacedRoomNode leaf = leaves[i];
                int parentIdx = leaf.NeighborRoomIndices[0];
                PlacedRoomNode parent = rooms[parentIdx];

                // Locate which parent socket connected to this leaf
                int parentSocketIdx = FindConnectedSocketToNeighbor(parent, leaf);
                if (parentSocketIdx < 0)
                {
                    continue;
                }

                parent.NeighborRoomIndices.Remove(leaf.Index);
                parent.SocketStates[parentSocketIdx] = DoorSocketState.Open;

                if (TryAttachBlueprint(rooms, null, parent, parentSocketIdx, extractionBp, tolerance, ref rng, out PlacedRoomNode swapped, ignoreRoomIndex: leaf.Index))
                {
                    return swapped.Index;
                }

                // Restore original leaf if swap did not fit
                parent.SocketStates[parentSocketIdx] = DoorSocketState.Connected;
                parent.NeighborRoomIndices.Add(leaf.Index);
            }

            return -1;
        }

        private static int FindConnectedSocketToNeighbor(PlacedRoomNode parent, PlacedRoomNode child)
        {
            float epsSq = FlushSocketPositionEpsilon * FlushSocketPositionEpsilon;
            for (int ps = 0; ps < parent.Blueprint.Sockets.Count; ps++)
            {
                if (parent.SocketStates[ps] != DoorSocketState.Connected)
                {
                    continue;
                }

                Vector3 pPos = parent.GetSocketWorldPosition(ps);
                for (int cs = 0; cs < child.Blueprint.Sockets.Count; cs++)
                {
                    if ((pPos - child.GetSocketWorldPosition(cs)).sqrMagnitude <= epsSq)
                    {
                        return ps;
                    }
                }
            }

            return -1;
        }

        private static StationLayoutResult BuildVerifiedResult(
            int seed,
            int retryIndex,
            List<PlacedRoomNode> rooms,
            int extractionIndex,
            float tolerance,
            string failureReason)
        {
            // Seal all remaining open sockets cleanly
            var capped = new List<CappedSocketPlacement>();
            for (int r = 0; r < rooms.Count; r++)
            {
                PlacedRoomNode node = rooms[r];
                for (int s = 0; s < node.SocketStates.Length; s++)
                {
                    if (node.SocketStates[s] == DoorSocketState.Open)
                    {
                        node.SocketStates[s] = DoorSocketState.Capped;
                    }

                    if (node.SocketStates[s] == DoorSocketState.Capped)
                    {
                        Vector3 pos = node.GetSocketWorldPosition(s);
                        Vector3 fwd = node.GetSocketWorldForward(s);
                        Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
                        capped.Add(new CappedSocketPlacement(r, s, pos, rot));
                    }
                }
            }

            int[] parents;
            int reachableCount = ComputeBfsDepths(rooms, 0, out parents);
            bool allReachable = reachableCount == rooms.Count;

            List<int> extractionPath = ReconstructPath(parents, 0, extractionIndex);
            int overlaps = CountPairwiseBoundsOverlaps(rooms, tolerance);

            if (string.IsNullOrEmpty(failureReason))
            {
                if (overlaps > 0)
                {
                    failureReason = $"Detected {overlaps} overlapping room Bounds pair(s).";
                }
                else if (extractionIndex < 0 || extractionPath.Count < 2)
                {
                    failureReason = "No valid path from StartAirlock to ExtractionPod.";
                }
                else if (!allReachable)
                {
                    failureReason = $"Only {reachableCount}/{rooms.Count} rooms reachable from StartAirlock.";
                }
            }

            return new StationLayoutResult(
                seed,
                retryIndex,
                rooms,
                capped,
                0,
                extractionIndex,
                extractionPath,
                overlaps,
                allReachable,
                failureReason);
        }

        private static int ComputeBfsDepths(List<PlacedRoomNode> rooms, int startIndex, out int[] parentMap)
        {
            parentMap = new int[rooms.Count];
            for (int i = 0; i < rooms.Count; i++)
            {
                rooms[i].GraphDepth = -1;
                parentMap[i] = -1;
            }

            if (rooms.Count == 0 || startIndex < 0 || startIndex >= rooms.Count)
            {
                return 0;
            }

            var queue = new Queue<int>();
            rooms[startIndex].GraphDepth = 0;
            queue.Enqueue(startIndex);
            int visited = 0;

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                visited++;
                PlacedRoomNode node = rooms[cur];

                for (int i = 0; i < node.NeighborRoomIndices.Count; i++)
                {
                    int next = node.NeighborRoomIndices[i];
                    if (next >= 0 && next < rooms.Count && rooms[next].GraphDepth < 0)
                    {
                        rooms[next].GraphDepth = node.GraphDepth + 1;
                        parentMap[next] = cur;
                        queue.Enqueue(next);
                    }
                }
            }

            return visited;
        }

        private static List<int> ReconstructPath(int[] parentMap, int startIndex, int targetIndex)
        {
            var path = new List<int>();
            if (targetIndex < 0 || targetIndex >= parentMap.Length)
            {
                return path;
            }

            int cur = targetIndex;
            int guard = parentMap.Length + 1;
            while (cur >= 0 && guard-- > 0)
            {
                path.Add(cur);
                if (cur == startIndex)
                {
                    path.Reverse();
                    return path;
                }

                cur = parentMap[cur];
            }

            path.Clear();
            return path;
        }

        private static int CountPairwiseBoundsOverlaps(List<PlacedRoomNode> rooms, float tolerance)
        {
            int count = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    if (RoomBoundsMath.OverlapsBeyondTolerance(rooms[i].WorldBounds, rooms[j].WorldBounds, tolerance))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static void EnqueueOpenSockets(PlacedRoomNode node, List<OpenSocketRef> frontier)
        {
            for (int s = 0; s < node.SocketStates.Length; s++)
            {
                if (node.SocketStates[s] == DoorSocketState.Open)
                {
                    frontier.Add(new OpenSocketRef(node.Index, s));
                }
            }
        }

        private static void ConnectGraphEdge(PlacedRoomNode a, PlacedRoomNode b)
        {
            if (!a.NeighborRoomIndices.Contains(b.Index))
            {
                a.NeighborRoomIndices.Add(b.Index);
            }

            if (!b.NeighborRoomIndices.Contains(a.Index))
            {
                b.NeighborRoomIndices.Add(a.Index);
            }
        }
    }
}
