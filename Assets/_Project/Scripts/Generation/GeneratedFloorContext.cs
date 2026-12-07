using System.Collections.Generic;
using HadalSalvage.Core.Data;

namespace HadalSalvage.Generation
{
    /// <summary>
    /// Immutable payload broadcast by <see cref="StationFloorGenerator.OnFloorGenerated"/>
    /// after geometry instantiation and runtime NavMesh baking complete.
    /// Loot and Enemy spawners consume the derived sub-seeds and spawn point lists.
    /// </summary>
    public sealed class GeneratedFloorContext
    {
        public int Seed { get; }
        public int LootSubSeed { get; }
        public int EnemySubSeed { get; }
        public BiomeGenerationConfig BiomeConfig { get; }
        public StationLayoutResult Layout { get; }
        public IReadOnlyList<RoomMetadata> SpawnedRooms { get; }
        public RoomMetadata StartRoom { get; }
        public RoomMetadata ExtractionRoom { get; }
        public IReadOnlyList<LootSpawnPoint> LootSpawnPoints { get; }
        public IReadOnlyList<EnemySpawnPoint> EnemySpawnPoints { get; }
        public bool NavMeshBaked { get; }

        public GeneratedFloorContext(
            int seed,
            int lootSubSeed,
            int enemySubSeed,
            BiomeGenerationConfig biomeConfig,
            StationLayoutResult layout,
            IReadOnlyList<RoomMetadata> spawnedRooms,
            RoomMetadata startRoom,
            RoomMetadata extractionRoom,
            IReadOnlyList<LootSpawnPoint> lootSpawnPoints,
            IReadOnlyList<EnemySpawnPoint> enemySpawnPoints,
            bool navMeshBaked)
        {
            Seed = seed;
            LootSubSeed = lootSubSeed;
            EnemySubSeed = enemySubSeed;
            BiomeConfig = biomeConfig;
            Layout = layout;
            SpawnedRooms = spawnedRooms;
            StartRoom = startRoom;
            ExtractionRoom = extractionRoom;
            LootSpawnPoints = lootSpawnPoints;
            EnemySpawnPoints = enemySpawnPoints;
            NavMeshBaked = navMeshBaked;
        }
    }
}
