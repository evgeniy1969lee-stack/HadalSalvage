using System.Collections.Generic;
using System.Text;
using HadalSalvage.Core.Data;
using HadalSalvage.Generation;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class GeneratorStressTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();
        private Transform _templateHolder;

        [SetUp]
        public void SetUp()
        {
            var holderGo = new GameObject("_TestRoomTemplates");
            holderGo.SetActive(false);
            _templateHolder = holderGo.transform;
            _createdObjects.Add(holderGo);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
            NavMesh.RemoveAllNavMeshData();
        }

        private GameObject CreateGreyboxRoomPrefab(
            string roomId,
            RoomRole role,
            Vector3 size,
            Vector3[] socketLocalPositions,
            Vector3[] socketLocalForwards,
            bool addLootPoint = true,
            bool addEnemyPoint = false)
        {
            var root = new GameObject(roomId);
            root.transform.SetParent(_templateHolder, false);

            // Bounds collider (trigger so it defines footprint without blocking NavMesh interior)
            var boundsCol = root.AddComponent<BoxCollider>();
            boundsCol.isTrigger = true;
            boundsCol.center = new Vector3(0f, size.y * 0.5f, 0f);
            boundsCol.size = size;

            // Walkable solid floor slab (spans full room footprint so adjacent rooms meet flush for NavMesh)
            var floor = new GameObject("Floor");
            floor.transform.SetParent(root.transform, false);
            var floorCol = floor.AddComponent<BoxCollider>();
            floorCol.center = new Vector3(0f, -0.25f, 0f);
            floorCol.size = new Vector3(size.x, 0.5f, size.z);

            var meta = root.AddComponent<RoomMetadata>();
            meta.ConfigureForProceduralSetup(roomId, role, new Bounds(boundsCol.center, boundsCol.size), boundsCol);

            for (int i = 0; i < socketLocalPositions.Length; i++)
            {
                var socketGo = new GameObject($"DoorSocket_{i}");
                socketGo.transform.SetParent(root.transform, false);
                socketGo.transform.localPosition = socketLocalPositions[i];
                socketGo.transform.localRotation = Quaternion.LookRotation(socketLocalForwards[i], Vector3.up);
                socketGo.AddComponent<DoorSocket>();
            }

            if (addLootPoint)
            {
                var lootGo = new GameObject("LootSpawnPoint");
                lootGo.transform.SetParent(root.transform, false);
                lootGo.transform.localPosition = Vector3.zero;
                lootGo.AddComponent<LootSpawnPoint>();
            }

            if (addEnemyPoint)
            {
                var enemyGo = new GameObject("EnemySpawnPoint");
                enemyGo.transform.SetParent(root.transform, false);
                enemyGo.transform.localPosition = Vector3.zero;
                enemyGo.AddComponent<EnemySpawnPoint>();
            }

            meta.InvalidateCaches();
            return root;
        }

        private BiomeGenerationConfig CreateGreyboxBiomeConfig(int targetRoomCount = 12, int minExtractionDepth = 4)
        {
            // All room footprints are multiples of 4.0m on X/Z with DoorSockets facing strictly outward (+Z)
            var startAirlock = CreateGreyboxRoomPrefab(
                "Start_Airlock",
                RoomRole.StartAirlock,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, 4f) },
                new[] { Vector3.forward },
                addLootPoint: false,
                addEnemyPoint: false);

            var extractionPod = CreateGreyboxRoomPrefab(
                "Extraction_Pod",
                RoomRole.ExtractionPod,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, -4f) },
                new[] { Vector3.back },
                addLootPoint: false,
                addEnemyPoint: false);

            var bulkheadCap = new GameObject("DeadEnd_Bulkhead");
            bulkheadCap.transform.SetParent(_templateHolder, false);

            var straightCorridor = CreateGreyboxRoomPrefab(
                "Corridor_Straight",
                RoomRole.Connector,
                new Vector3(4f, 4f, 8f),
                new[] { new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 4f) },
                new[] { Vector3.back, Vector3.forward },
                addLootPoint: false,
                addEnemyPoint: true);

            var cornerTurn = CreateGreyboxRoomPrefab(
                "Corridor_LTurn",
                RoomRole.Connector,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, -4f), new Vector3(4f, 0f, 0f) },
                new[] { Vector3.back, Vector3.right },
                addLootPoint: true,
                addEnemyPoint: true);

            var tJunction = CreateGreyboxRoomPrefab(
                "Junction_T",
                RoomRole.Standard,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, -4f), new Vector3(-4f, 0f, 0f), new Vector3(4f, 0f, 0f) },
                new[] { Vector3.back, Vector3.left, Vector3.right },
                addLootPoint: true,
                addEnemyPoint: true);

            var crossHub = CreateGreyboxRoomPrefab(
                "Hub_4Way",
                RoomRole.Standard,
                new Vector3(12f, 4f, 12f),
                new[] { new Vector3(0f, 0f, -6f), new Vector3(0f, 0f, 6f), new Vector3(-6f, 0f, 0f), new Vector3(6f, 0f, 0f) },
                new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right },
                addLootPoint: true,
                addEnemyPoint: true);

            var labRoom = CreateGreyboxRoomPrefab(
                "MedBay_8x12",
                RoomRole.Standard,
                new Vector3(8f, 4f, 12f),
                new[] { new Vector3(0f, 0f, -6f), new Vector3(0f, 0f, 6f) },
                new[] { Vector3.back, Vector3.forward },
                addLootPoint: true,
                addEnemyPoint: true);

            var lockerDeadEnd = CreateGreyboxRoomPrefab(
                "Locker_Bay",
                RoomRole.Standard,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, -4f) },
                new[] { Vector3.back },
                addLootPoint: true,
                addEnemyPoint: false);

            var cfg = ScriptableObject.CreateInstance<BiomeGenerationConfig>();
            _createdObjects.Add(cfg);

            var so = new SerializedObject(cfg);
            so.FindProperty("targetRoomCount").intValue = targetRoomCount;
            so.FindProperty("minExtractionDepth").intValue = minExtractionDepth;
            so.FindProperty("gridStepMeters").floatValue = 4.0f;
            so.FindProperty("boundsCollisionTolerance").floatValue = 0.05f;
            so.FindProperty("maxPlacementAttempts").intValue = 250;
            so.FindProperty("startAirlockPrefab").objectReferenceValue = startAirlock;
            so.FindProperty("extractionPodPrefab").objectReferenceValue = extractionPod;
            so.FindProperty("deadEndBulkheadPrefab").objectReferenceValue = bulkheadCap;

            var poolProp = so.FindProperty("roomPool");
            var entries = new (GameObject prefab, float weight, int maxInstances)[]
            {
                (straightCorridor, 2.5f, 0),
                (cornerTurn, 2.2f, 0),
                (tJunction, 2.0f, 0),
                (crossHub, 1.0f, 2),
                (labRoom, 1.5f, 3),
                (lockerDeadEnd, 1.2f, 3)
            };

            poolProp.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                SerializedProperty elem = poolProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("roomPrefab").objectReferenceValue = entries[i].prefab;
                elem.FindPropertyRelative("weight").floatValue = entries[i].weight;
                elem.FindPropertyRelative("maxInstances").intValue = entries[i].maxInstances;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return cfg;
        }

        [Test]
        public void DeterministicRng_SplitMix64_MatchesReferenceVectors()
        {
            var rng = new DeterministicRng(0);
            Assert.That(rng.NextU64(), Is.EqualTo(0xE220A8397B1DCDAFUL));
            Assert.That(rng.NextU64(), Is.EqualTo(0x6E789E6AA1B965F4UL));
            Assert.That(rng.NextU64(), Is.EqualTo(0x06C45D188009454FUL));
        }

        [Test]
        public void StressTest_100Seeds_ZeroBoundsOverlapsAnd100PercentExtractionPath()
        {
            BiomeGenerationConfig config = CreateGreyboxBiomeConfig(targetRoomCount: 12, minExtractionDepth: 4);

            var genGo = new GameObject("StressGenerator");
            _createdObjects.Add(genGo);
            var generator = genGo.AddComponent<StationFloorGenerator>();
            generator.ConfigureRuntimeReferences(config, surface: null, root: genGo.transform);

            const int totalSeeds = 100;
            var layoutSignatures = new HashSet<string>();
            int totalExtractionRooms = 0;
            int minDepthObserved = int.MaxValue;
            int maxDepthObserved = 0;

            for (int i = 0; i < totalSeeds; i++)
            {
                int seed = 10000 + i * 7919;
                GeneratedFloorContext ctx = generator.GenerateFloor(seed, config, bakeNavMesh: false);

                Assert.That(ctx, Is.Not.Null, $"Seed {seed} failed to produce a floor.");
                StationLayoutResult layout = ctx.Layout;

                Assert.That(layout.IsValid, Is.True, $"Seed {seed} invalid: {layout.FailureReason}");
                Assert.That(layout.BoundsOverlapCount, Is.EqualTo(0), $"Seed {seed} had overlapping Bounds.");
                Assert.That(layout.HasExtractionPath, Is.True, $"Seed {seed} has no extraction path.");
                Assert.That(layout.AllRoomsReachable, Is.True, $"Seed {seed} has unreachable rooms.");

                // Independently verify exactly 1 StartAirlock and exactly 1 ExtractionPod, and 0 pairwise overlaps
                int startCount = 0;
                int extractionCount = 0;
                int maxGraphDepth = 0;
                var sig = new StringBuilder();

                for (int r = 0; r < layout.Rooms.Count; r++)
                {
                    PlacedRoomNode node = layout.Rooms[r];
                    if (node.Blueprint.Role == RoomRole.StartAirlock) startCount++;
                    if (node.Blueprint.Role == RoomRole.ExtractionPod) extractionCount++;
                    if (node.GraphDepth > maxGraphDepth) maxGraphDepth = node.GraphDepth;

                    sig.Append(node.Blueprint.RoomId)
                       .Append('@')
                       .Append(Mathf.RoundToInt(node.WorldPosition.x)).Append(',')
                       .Append(Mathf.RoundToInt(node.WorldPosition.z)).Append('|');

                    for (int other = r + 1; other < layout.Rooms.Count; other++)
                    {
                        bool overlaps = RoomBoundsMath.OverlapsBeyondTolerance(
                            node.WorldBounds,
                            layout.Rooms[other].WorldBounds,
                            config.BoundsCollisionTolerance);
                        Assert.That(overlaps, Is.False, $"Seed {seed}: room {r} ({node.Blueprint.RoomId}) overlaps room {other}.");
                    }
                }

                Assert.That(startCount, Is.EqualTo(1), $"Seed {seed} must have exactly 1 StartAirlock.");
                Assert.That(extractionCount, Is.EqualTo(1), $"Seed {seed} must have exactly 1 ExtractionPod.");
                Assert.That(layout.ExtractionGraphDepth, Is.GreaterThanOrEqualTo(2), $"Seed {seed} extraction too close to start.");
                Assert.That(layout.ExtractionPathRoomIndices[0], Is.EqualTo(layout.StartRoomIndex));
                Assert.That(layout.ExtractionPathRoomIndices[layout.ExtractionPathRoomIndices.Count - 1], Is.EqualTo(layout.ExtractionRoomIndex));

                // Extraction must sit in the deep/farthest zone (at least maxGraphDepth - 1, usually == maxGraphDepth)
                Assert.That(layout.ExtractionGraphDepth, Is.GreaterThanOrEqualTo(maxGraphDepth - 1),
                    $"Seed {seed}: extraction depth {layout.ExtractionGraphDepth} vs max depth {maxGraphDepth}.");

                totalExtractionRooms += extractionCount;
                minDepthObserved = Mathf.Min(minDepthObserved, layout.ExtractionGraphDepth);
                maxDepthObserved = Mathf.Max(maxDepthObserved, layout.ExtractionGraphDepth);
                layoutSignatures.Add(sig.ToString());
            }

            generator.ClearFloor();

            Assert.That(totalExtractionRooms, Is.EqualTo(totalSeeds));
            Assert.That(layoutSignatures.Count, Is.GreaterThanOrEqualTo(85),
                $"Expected high layout diversity across 100 seeds, got only {layoutSignatures.Count} distinct layouts.");

            Debug.Log($"[GeneratorStressTests] 100/100 seeds PASSED | 0 overlaps | {layoutSignatures.Count} distinct maps | Extraction depth range: {minDepthObserved}..{maxDepthObserved}");
        }

        [Test]
        public void Determinism_SameSeedProducesIdenticalLayoutAndSubSeeds()
        {
            BiomeGenerationConfig config = CreateGreyboxBiomeConfig(targetRoomCount: 12, minExtractionDepth: 4);

            var genGo = new GameObject("DeterminismGenerator");
            _createdObjects.Add(genGo);
            var generator = genGo.AddComponent<StationFloorGenerator>();
            generator.ConfigureRuntimeReferences(config, surface: null, root: genGo.transform);

            GeneratedFloorContext first = generator.GenerateFloor(20261207, config, bakeNavMesh: false);
            var firstPositions = new List<Vector3>();
            var firstRotations = new List<Quaternion>();
            var firstIds = new List<string>();
            for (int i = 0; i < first.Layout.Rooms.Count; i++)
            {
                firstPositions.Add(first.Layout.Rooms[i].WorldPosition);
                firstRotations.Add(first.Layout.Rooms[i].WorldRotation);
                firstIds.Add(first.Layout.Rooms[i].Blueprint.RoomId);
            }

            int firstLootSeed = first.LootSubSeed;
            int firstEnemySeed = first.EnemySubSeed;
            int firstExtractionIdx = first.Layout.ExtractionRoomIndex;

            // Interleave a completely different seed to prove no shared mutable state leaks
            generator.GenerateFloor(999999, config, bakeNavMesh: false);

            GeneratedFloorContext second = generator.GenerateFloor(20261207, config, bakeNavMesh: false);
            Assert.That(second.Layout.Rooms.Count, Is.EqualTo(firstIds.Count));
            Assert.That(second.LootSubSeed, Is.EqualTo(firstLootSeed));
            Assert.That(second.EnemySubSeed, Is.EqualTo(firstEnemySeed));
            Assert.That(second.Layout.ExtractionRoomIndex, Is.EqualTo(firstExtractionIdx));

            for (int i = 0; i < firstIds.Count; i++)
            {
                Assert.That(second.Layout.Rooms[i].Blueprint.RoomId, Is.EqualTo(firstIds[i]));
                Assert.That(Vector3.Distance(second.Layout.Rooms[i].WorldPosition, firstPositions[i]), Is.LessThan(0.0001f));
                Assert.That(Quaternion.Angle(second.Layout.Rooms[i].WorldRotation, firstRotations[i]), Is.LessThan(0.01f));
            }

            generator.ClearFloor();
        }

        [Test]
        public void RuntimeNavMeshBake_BuildsWalkablePathFromStartToExtractionAndNotifiesListeners()
        {
            BiomeGenerationConfig config = CreateGreyboxBiomeConfig(targetRoomCount: 10, minExtractionDepth: 3);

            var genGo = new GameObject("NavMeshGenerator");
            _createdObjects.Add(genGo);

            var surface = genGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            var generator = genGo.AddComponent<StationFloorGenerator>();
            generator.ConfigureRuntimeReferences(config, surface, genGo.transform);

            GeneratedFloorContext notified = null;
            int notifyCount = 0;
            generator.OnFloorGenerated += ctx =>
            {
                notified = ctx;
                notifyCount++;
            };

            GeneratedFloorContext result = generator.GenerateFloor(4242, config, bakeNavMesh: true);

            Assert.That(result, Is.Not.Null);
            Assert.That(notifyCount, Is.EqualTo(1));
            Assert.That(notified, Is.SameAs(result));
            Assert.That(result.NavMeshBaked, Is.True);
            Assert.That(result.StartRoom, Is.Not.Null);
            Assert.That(result.ExtractionRoom, Is.Not.Null);
            Assert.That(result.LootSpawnPoints.Count, Is.GreaterThan(0));

            // Verify NavMesh triangulation is non-empty
            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            Assert.That(tri.indices.Length, Is.GreaterThan(0), "NavMeshSurface.BuildNavMesh produced 0 triangles.");

            // Verify a complete walkable NavMeshPath exists from Start Airlock floor to Extraction Pod floor
            Vector3 startPos = result.StartRoom.transform.position;
            Vector3 extractPos = result.ExtractionRoom.transform.position;

            Assert.That(NavMesh.SamplePosition(startPos, out NavMeshHit startHit, 2.0f, NavMesh.AllAreas), Is.True,
                "StartRoom floor is not on baked NavMesh.");
            Assert.That(NavMesh.SamplePosition(extractPos, out NavMeshHit extractHit, 2.0f, NavMesh.AllAreas), Is.True,
                "ExtractionRoom floor is not on baked NavMesh.");

            var navPath = new NavMeshPath();
            bool pathCalculated = NavMesh.CalculatePath(startHit.position, extractHit.position, NavMesh.AllAreas, navPath);
            Assert.That(pathCalculated, Is.True);
            Assert.That(navPath.status, Is.EqualTo(NavMeshPathStatus.PathComplete),
                $"Expected PathComplete from Start to Extraction, got {navPath.status}.");

            generator.ClearFloor();
        }

        [Test]
        public void CollisionRollback_CapsBlockedSocketAndPreservesValidZeroOverlapLayout()
        {
            // U-turn pool where corners naturally loop back toward StartAirlock and trigger Bounds collision rollbacks
            var startAirlock = CreateGreyboxRoomPrefab(
                "Start_Compact",
                RoomRole.StartAirlock,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, 4f) },
                new[] { Vector3.forward },
                addLootPoint: false);

            var extractionPod = CreateGreyboxRoomPrefab(
                "Extract_Compact",
                RoomRole.ExtractionPod,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, -4f) },
                new[] { Vector3.back },
                addLootPoint: false);

            var tightCross = CreateGreyboxRoomPrefab(
                "Tight_Cross",
                RoomRole.Standard,
                new Vector3(8f, 4f, 8f),
                new[] { new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 4f), new Vector3(-4f, 0f, 0f), new Vector3(4f, 0f, 0f) },
                new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right });

            var oversizedWing = CreateGreyboxRoomPrefab(
                "Huge_Lab_16x16",
                RoomRole.Standard,
                new Vector3(16f, 4f, 16f),
                new[] { new Vector3(0f, 0f, -8f), new Vector3(0f, 0f, 8f) },
                new[] { Vector3.back, Vector3.forward });

            var req = new StationLayoutRequest(
                RoomBlueprint.FromPrefab(startAirlock, RoomRole.StartAirlock),
                RoomBlueprint.FromPrefab(extractionPod, RoomRole.ExtractionPod),
                new[]
                {
                    RoomBlueprint.FromPrefab(tightCross, RoomRole.Standard, weight: 2f),
                    RoomBlueprint.FromPrefab(oversizedWing, RoomRole.Standard, weight: 3f)
                },
                targetRoomCount: 10,
                minExtractionDepth: 3,
                boundsCollisionTolerance: 0.05f);

            StationLayoutResult result = StationLayoutSolver.Generate(777, req);

            Assert.That(result.IsValid, Is.True, result.FailureReason);
            Assert.That(result.BoundsOverlapCount, Is.EqualTo(0));
            Assert.That(result.HasExtractionPath, Is.True);
            Assert.That(result.CappedSockets.Count, Is.GreaterThan(0), "Expected remaining/blocked sockets to be capped with bulkheads.");

            // Verify zero sockets remain left Open
            for (int r = 0; r < result.Rooms.Count; r++)
            {
                DoorSocketState[] states = result.Rooms[r].SocketStates;
                for (int s = 0; s < states.Length; s++)
                {
                    Assert.That(states[s], Is.Not.EqualTo(DoorSocketState.Open),
                        $"Room {r} socket {s} was left unsealed.");
                }
            }
        }
    }
}
