using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Economy;
using HadalSalvage.Enemies.Stalker;
using HadalSalvage.Generation;
using UnityEngine;
using UnityEngine.AI;

namespace HadalSalvage.Enemies
{
    /// <summary>
    /// Subscribes to <see cref="StationFloorGenerator.OnFloorGenerated"/> and spawns
    /// 1 <see cref="BlindScavengerAI"/> and 1 <see cref="StalkerMimicAI"/> on distant
    /// <see cref="EnemySpawnPoint"/>s, wiring both with <see cref="PlayerContext"/> and floor lockers/patrols.
    /// </summary>
    public sealed class DemoEncounterSpawner : MonoBehaviour
    {
        [Header("Scene Links")]
        [SerializeField] private StationFloorGenerator floorGenerator;
        [SerializeField] private DemoPlayerBootstrap playerBootstrap;

        [Header("Enemy Prefabs & Configs")]
        [SerializeField] private GameObject blindScavengerPrefab;
        [SerializeField] private EnemyConfigData blindScavengerConfig;
        [SerializeField] private GameObject stalkerMimicPrefab;
        [SerializeField] private EnemyConfigData stalkerMimicConfig;

        [Header("Spawn Rules")]
        [SerializeField, Min(0f)] private float minDistanceFromStart = 8f;

        private readonly List<GameObject> _spawnedEnemies = new List<GameObject>();
        private bool _spawnedForCurrentFloor;

        public IReadOnlyList<GameObject> SpawnedEnemies => _spawnedEnemies;

        private void OnEnable()
        {
            if (floorGenerator == null)
            {
                floorGenerator = FindFirstObjectByType<StationFloorGenerator>();
            }

            if (floorGenerator != null)
            {
                floorGenerator.OnFloorGenerated += HandleFloorGenerated;
            }
        }

        private void Start()
        {
            if (!_spawnedForCurrentFloor && floorGenerator != null && floorGenerator.CurrentFloor != null)
            {
                HandleFloorGenerated(floorGenerator.CurrentFloor);
            }
        }

        private void OnDisable()
        {
            if (floorGenerator != null)
            {
                floorGenerator.OnFloorGenerated -= HandleFloorGenerated;
            }
        }

        private void OnDestroy()
        {
            ClearSpawnedEnemies();
        }

        public void HandleFloorGenerated(GeneratedFloorContext floor)
        {
            if (floor == null)
            {
                return;
            }

            _spawnedForCurrentFloor = true;
            ClearSpawnedEnemies();

            PlayerContext playerCtx = ResolvePlayerContext();
            Vector3 startPos = floor.StartRoom != null ? floor.StartRoom.transform.position : Vector3.zero;
            List<Vector3> sortedCandidates = CollectFarSpawnPositions(floor, startPos);
            if (sortedCandidates.Count == 0)
            {
                Debug.LogWarning("[HadalSalvage] DemoEncounterSpawner: no valid EnemySpawnPoint positions found on floor.");
                return;
            }

            // Farthest point -> Stalker Mimic; second-farthest (or farthest if only 1) -> Blind Scavenger.
            Vector3 stalkerPos = SampleNavMeshOrFallback(sortedCandidates[0]);
            Vector3 scavengerPos = SampleNavMeshOrFallback(sortedCandidates.Count > 1 ? sortedCandidates[1] : sortedCandidates[0]);

            SpawnStalker(stalkerPos, floor, playerCtx);
            SpawnScavenger(scavengerPos, floor, playerCtx);
        }

        private void SpawnStalker(Vector3 position, GeneratedFloorContext floor, PlayerContext playerCtx)
        {
            GameObject instance = stalkerMimicPrefab != null
                ? Instantiate(stalkerMimicPrefab, position, Quaternion.identity, transform)
                : CreateFallbackEnemyObject("Demo_StalkerMimic", position, new Color(0.35f, 0.08f, 0.55f), 2.1f);

            var stalker = instance.GetComponent<StalkerMimicAI>();
            if (stalker == null)
            {
                stalker = instance.AddComponent<StalkerMimicAI>();
            }

            stalker.Configure(stalkerMimicConfig, playerCtx, floor.EnemySpawnPoints);
            stalker.ConfigureFloor(floor);
            _spawnedEnemies.Add(instance);
        }

        private void SpawnScavenger(Vector3 position, GeneratedFloorContext floor, PlayerContext playerCtx)
        {
            GameObject instance = blindScavengerPrefab != null
                ? Instantiate(blindScavengerPrefab, position, Quaternion.identity, transform)
                : CreateFallbackEnemyObject("Demo_BlindScavenger", position, new Color(0.55f, 0.22f, 0.14f), 1.6f);

            var scavenger = instance.GetComponent<BlindScavengerAI>();
            if (scavenger == null)
            {
                scavenger = instance.AddComponent<BlindScavengerAI>();
            }

            scavenger.Configure(blindScavengerConfig, playerCtx, floor.EnemySpawnPoints);
            _spawnedEnemies.Add(instance);
        }

        private PlayerContext ResolvePlayerContext()
        {
            if (playerBootstrap == null)
            {
                playerBootstrap = FindFirstObjectByType<DemoPlayerBootstrap>();
            }

            return playerBootstrap != null ? playerBootstrap.EnsureInitialized() : null;
        }

        private List<Vector3> CollectFarSpawnPositions(GeneratedFloorContext floor, Vector3 startPos)
        {
            var points = new List<Vector3>();
            if (floor.EnemySpawnPoints != null)
            {
                for (int i = 0; i < floor.EnemySpawnPoints.Count; i++)
                {
                    if (floor.EnemySpawnPoints[i] != null)
                    {
                        points.Add(floor.EnemySpawnPoints[i].transform.position);
                    }
                }
            }

            if (points.Count == 0 && floor.SpawnedRooms != null)
            {
                for (int i = 0; i < floor.SpawnedRooms.Count; i++)
                {
                    RoomMetadata room = floor.SpawnedRooms[i];
                    if (room != null && room != floor.StartRoom)
                    {
                        points.Add(room.transform.position);
                    }
                }
            }

            points.Sort((a, b) => (b - startPos).sqrMagnitude.CompareTo((a - startPos).sqrMagnitude));

            float minSqr = minDistanceFromStart * minDistanceFromStart;
            var distant = new List<Vector3>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                if ((points[i] - startPos).sqrMagnitude >= minSqr)
                {
                    distant.Add(points[i]);
                }
            }

            return distant.Count > 0 ? distant : points;
        }

        private static Vector3 SampleNavMeshOrFallback(Vector3 position)
        {
            return NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas)
                ? hit.position
                : position;
        }

        private GameObject CreateFallbackEnemyObject(string enemyName, Vector3 position, Color color, float height)
        {
            var go = new GameObject(enemyName);
            go.transform.SetParent(transform, false);
            go.transform.position = position;

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.42f;
            agent.height = height;

            var collider = go.AddComponent<CapsuleCollider>();
            collider.radius = 0.42f;
            collider.height = height;
            collider.center = new Vector3(0f, height * 0.5f, 0f);

            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Visual";
            visual.transform.SetParent(go.transform, false);
            visual.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            visual.transform.localScale = new Vector3(0.75f, height * 0.5f, 0.75f);
            Destroy(visual.GetComponent<Collider>());
            Renderer r = visual.GetComponent<Renderer>();
            if (r != null && r.material != null)
            {
                r.material.color = color;
            }

            return go;
        }

        private void ClearSpawnedEnemies()
        {
            for (int i = _spawnedEnemies.Count - 1; i >= 0; i--)
            {
                GameObject enemy = _spawnedEnemies[i];
                if (enemy == null) continue;
                if (Application.isPlaying) Destroy(enemy);
                else DestroyImmediate(enemy);
            }

            _spawnedEnemies.Clear();
        }
    }
}
