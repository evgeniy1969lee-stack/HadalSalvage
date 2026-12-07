using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Core.Data
{
    [Serializable]
    public struct WeightedRoomEntry
    {
        public GameObject roomPrefab;
        [Min(0.01f)] public float weight;
        [Min(0)] public int maxInstances;
    }

    [Serializable]
    public struct WeightedLootEntry
    {
        public LootItemData item;
        [Min(0.01f)] public float weight;
    }

    [Serializable]
    public struct EnemySpawnEntry
    {
        public EnemyConfigData enemy;
        [Min(0)] public int minCount;
        [Min(0)] public int maxCount;
    }

    [CreateAssetMenu(fileName = "BiomeGenerationConfig", menuName = "Hadal Salvage/Data/Biome Generation Config")]
    public class BiomeGenerationConfig : ScriptableObject
    {
        [Header("Sector Identity & Pressure")]
        [SerializeField, Range(1, 4)] private int sectorIndex = 1;
        [SerializeField] private string biomeId = "sector_1_shelf";
        [SerializeField] private string displayNameLocKey = "sector.1.name";
        [SerializeField, Min(0.5f)] private float pressureOxygenMultiplier = 1.0f;
        [SerializeField] private bool enablePanicHallucinations;

        [Header("Layout Parameters")]
        [SerializeField, Min(3)] private int targetRoomCount = 12;
        [SerializeField, Min(2)] private int minExtractionDepth = 4;
        [SerializeField, Min(1f)] private float gridStepMeters = 4.0f;
        [SerializeField, Range(0f, 0.25f)] private float boundsCollisionTolerance = 0.05f;
        [SerializeField, Min(1)] private int maxPlacementAttempts = 250;

        [Header("Required Room Prefabs")]
        [SerializeField] private GameObject startAirlockPrefab;
        [SerializeField] private GameObject extractionPodPrefab;
        [SerializeField] private GameObject deadEndBulkheadPrefab;

        [Header("Pools")]
        [SerializeField] private List<WeightedRoomEntry> roomPool = new List<WeightedRoomEntry>();
        [SerializeField] private List<WeightedLootEntry> lootTable = new List<WeightedLootEntry>();
        [SerializeField] private List<EnemySpawnEntry> enemySpawns = new List<EnemySpawnEntry>();

        public int SectorIndex => sectorIndex;
        public string BiomeId => biomeId;
        public string DisplayNameLocKey => displayNameLocKey;
        public float PressureOxygenMultiplier => pressureOxygenMultiplier;
        public bool EnablePanicHallucinations => enablePanicHallucinations;
        public int TargetRoomCount => targetRoomCount;
        public int MinExtractionDepth => minExtractionDepth;
        public float GridStepMeters => gridStepMeters;
        public float BoundsCollisionTolerance => boundsCollisionTolerance;
        public int MaxPlacementAttempts => maxPlacementAttempts;
        public GameObject StartAirlockPrefab => startAirlockPrefab;
        public GameObject ExtractionPodPrefab => extractionPodPrefab;
        public GameObject DeadEndBulkheadPrefab => deadEndBulkheadPrefab;
        public IReadOnlyList<WeightedRoomEntry> RoomPool => roomPool;
        public IReadOnlyList<WeightedLootEntry> LootTable => lootTable;
        public IReadOnlyList<EnemySpawnEntry> EnemySpawns => enemySpawns;

        private void OnValidate()
        {
            sectorIndex = Mathf.Clamp(sectorIndex, 1, 4);
            pressureOxygenMultiplier = Mathf.Max(0.5f, pressureOxygenMultiplier);
            targetRoomCount = Mathf.Max(3, targetRoomCount);
            minExtractionDepth = Mathf.Clamp(minExtractionDepth, 1, targetRoomCount - 1);
            gridStepMeters = Mathf.Max(1f, gridStepMeters);
            boundsCollisionTolerance = Mathf.Clamp(boundsCollisionTolerance, 0f, 0.25f);
            maxPlacementAttempts = Mathf.Max(1, maxPlacementAttempts);
        }
    }
}
