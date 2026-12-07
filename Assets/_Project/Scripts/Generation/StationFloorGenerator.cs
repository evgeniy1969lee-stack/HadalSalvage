using System;
using System.Collections.Generic;
using HadalSalvage.Core.Data;
using HadalSalvage.Inventory;
using Unity.AI.Navigation;
using UnityEngine;

namespace HadalSalvage.Generation
{
    /// <summary>
    /// Thin MonoBehaviour orchestrating deterministic floor generation from a <see cref="BiomeGenerationConfig"/>,
    /// spawning room prefabs &amp; bulkhead caps, baking <see cref="NavMeshSurface"/> at runtime,
    /// and notifying loot/enemy spawn systems via <see cref="OnFloorGenerated"/>.
    /// </summary>
    public sealed class StationFloorGenerator : MonoBehaviour
    {
        private const uint LootSubSeedSalt = 0x51A7C0DEu;
        private const uint EnemySubSeedSalt = 0xE4E3A11Fu;

        [Header("Generation Config")]
        [SerializeField] private BiomeGenerationConfig biomeConfig;
        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private Transform generatedRoot;
        [SerializeField] private bool generateOnStart;
        [SerializeField] private int defaultSeed = 1337;

        private readonly List<GameObject> _spawnedObjects = new List<GameObject>();
        private GeneratedFloorContext _currentFloor;

        public GeneratedFloorContext CurrentFloor => _currentFloor;
        public NavMeshSurface NavMeshSurface => navMeshSurface;

        /// <summary>Notifies loot, enemy, and objective spawners once the floor &amp; NavMesh are ready.</summary>
        public event Action<GeneratedFloorContext> OnFloorGenerated;

        private void Start()
        {
            if (generateOnStart && biomeConfig != null)
            {
                GenerateFloor(defaultSeed);
            }
        }

        public void ConfigureRuntimeReferences(BiomeGenerationConfig config, NavMeshSurface surface, Transform root = null)
        {
            biomeConfig = config;
            navMeshSurface = surface;
            generatedRoot = root != null ? root : transform;
        }

        public GeneratedFloorContext GenerateFloor(int seed, BiomeGenerationConfig configOverride = null, bool bakeNavMesh = true)
        {
            BiomeGenerationConfig activeConfig = configOverride != null ? configOverride : biomeConfig;
            if (activeConfig == null)
            {
                throw new InvalidOperationException("StationFloorGenerator requires a BiomeGenerationConfig.");
            }

            ClearFloor();

            StationLayoutRequest request = BuildLayoutRequest(activeConfig);
            StationLayoutResult layout = StationLayoutSolver.Generate(seed, request);
            if (!layout.IsValid)
            {
                Debug.LogError($"[HadalSalvage] Floor generation failed for seed {seed}: {layout.FailureReason}");
                return null;
            }

            Transform parent = generatedRoot != null ? generatedRoot : transform;
            var spawnedRooms = new List<RoomMetadata>(layout.Rooms.Count);
            var lootPoints = new List<LootSpawnPoint>();
            var enemyPoints = new List<EnemySpawnPoint>();
            var rootRng = new DeterministicRng(seed);
            int lootSubSeed = rootRng.DeriveSubSeed(LootSubSeedSalt);
            int enemySubSeed = rootRng.DeriveSubSeed(EnemySubSeedSalt);
            var lootRng = new DeterministicRng(lootSubSeed);
            RoomMetadata startRoom = null;
            RoomMetadata extractionRoom = null;
            ExtractionPodInteractable extractionPod = null;

            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                PlacedRoomNode node = layout.Rooms[i];
                GameObject roomObj = Instantiate(node.Blueprint.SourcePrefab, node.WorldPosition, node.WorldRotation, parent);
                roomObj.name = $"Room_{i:00}_{node.Blueprint.RoomId}_D{node.GraphDepth}";
                _spawnedObjects.Add(roomObj);

                foreach (var container in roomObj.GetComponentsInChildren<LootContainerInteractable>(true))
                {
                    container.Configure(activeConfig, unchecked((int)lootRng.NextU64()));
                }

                RoomMetadata meta = roomObj.GetComponent<RoomMetadata>();
                if (i == layout.StartRoomIndex)
                {
                    startRoom = meta;
                }

                if (i == layout.ExtractionRoomIndex)
                {
                    extractionRoom = meta;
                    extractionPod = roomObj.GetComponentInChildren<ExtractionPodInteractable>(true);
                    if (extractionPod == null)
                    {
                        extractionPod = roomObj.AddComponent<ExtractionPodInteractable>();
                    }
                }

                if (meta != null)
                {
                    meta.InvalidateCaches();
                    ApplySocketStates(meta, node);
                    spawnedRooms.Add(meta);
                    lootPoints.AddRange(meta.GetLootSpawnPoints());
                    enemyPoints.AddRange(meta.GetEnemySpawnPoints());
                }
            }

            SpawnBulkheadCaps(activeConfig.DeadEndBulkheadPrefab, layout.CappedSockets, parent);

            bool navBaked = false;
            if (bakeNavMesh && navMeshSurface != null)
            {
                Physics.SyncTransforms();
                navMeshSurface.BuildNavMesh();
                navBaked = true;
            }

            _currentFloor = new GeneratedFloorContext(
                seed,
                lootSubSeed,
                enemySubSeed,
                activeConfig,
                layout,
                spawnedRooms,
                startRoom,
                extractionRoom,
                lootPoints,
                enemyPoints,
                navBaked,
                extractionPod);

            OnFloorGenerated?.Invoke(_currentFloor);
            return _currentFloor;
        }

        public void ClearFloor()
        {
            if (navMeshSurface != null)
            {
                navMeshSurface.RemoveData();
            }

            for (int i = _spawnedObjects.Count - 1; i >= 0; i--)
            {
                GameObject obj = _spawnedObjects[i];
                if (obj == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    obj.SetActive(false);
                    obj.transform.SetParent(null);
                    Destroy(obj);
                }
                else
                {
                    DestroyImmediate(obj);
                }
            }

            _spawnedObjects.Clear();
            _currentFloor = null;
        }

        private static StationLayoutRequest BuildLayoutRequest(BiomeGenerationConfig config)
        {
            RoomBlueprint startBp = RoomBlueprint.FromPrefab(config.StartAirlockPrefab, RoomRole.StartAirlock);
            RoomBlueprint extractBp = RoomBlueprint.FromPrefab(config.ExtractionPodPrefab, RoomRole.ExtractionPod);

            var pool = new List<RoomBlueprint>(config.RoomPool.Count);
            for (int i = 0; i < config.RoomPool.Count; i++)
            {
                WeightedRoomEntry entry = config.RoomPool[i];
                if (entry.roomPrefab == null)
                {
                    continue;
                }

                pool.Add(RoomBlueprint.FromPrefab(entry.roomPrefab, RoomRole.Standard, entry.weight, entry.maxInstances));
            }

            return new StationLayoutRequest(
                startBp,
                extractBp,
                pool,
                config.TargetRoomCount,
                config.MinExtractionDepth,
                config.BoundsCollisionTolerance,
                config.MaxPlacementAttempts);
        }

        private void SpawnBulkheadCaps(GameObject bulkheadPrefab, IReadOnlyList<CappedSocketPlacement> caps, Transform parent)
        {
            if (bulkheadPrefab == null || caps == null)
            {
                return;
            }

            for (int i = 0; i < caps.Count; i++)
            {
                CappedSocketPlacement cap = caps[i];
                GameObject capObj = Instantiate(bulkheadPrefab, cap.WorldPosition, cap.WorldRotation, parent);
                capObj.name = $"BulkheadCap_R{cap.RoomIndex:00}_S{cap.SocketIndex}";
                _spawnedObjects.Add(capObj);
            }
        }

        private static void ApplySocketStates(RoomMetadata meta, PlacedRoomNode node)
        {
            IReadOnlyList<DoorSocket> sockets = meta.GetSockets();
            int count = Mathf.Min(sockets.Count, node.SocketStates.Length);
            for (int i = 0; i < count; i++)
            {
                sockets[i].SetState(node.SocketStates[i]);
            }
        }
    }
}
