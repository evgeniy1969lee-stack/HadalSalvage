using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Enemies;
using HadalSalvage.Generation;
using UnityEngine;

namespace HadalSalvage.Inventory
{
    public sealed class LootContainerInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private BiomeGenerationConfig sector;
        [SerializeField, Min(1)] private int width = 4;
        [SerializeField, Min(1)] private int height = 4;
        [SerializeField, Min(0)] private int itemCount = 4;
        [SerializeField] private string promptText = "Open loot container";

        private int? _seed;

        public string PromptText => promptText;
        public GridInventoryModel Inventory { get; private set; }

        /// <summary>Raised after opening any container, with its live grid for the player's loot UI.</summary>
        public static event Action<PlayerContext, GridInventoryModel> OnLootPanelRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents() => OnLootPanelRequested = null;

        private void OnEnable() => SonarProvider.RegisterTarget(this, SonarBlipType.HighValueLoot);

        private void OnDisable() => SonarProvider.UnregisterTarget(this);

        public void Configure(BiomeGenerationConfig sectorConfig, int seed)
        {
            sector = sectorConfig;
            _seed = seed;
        }

        public bool CanInteract(PlayerContext ctx) =>
            isActiveAndEnabled && ctx != null && (Inventory != null || sector != null);

        public GridInventoryModel EnsurePopulated()
        {
            if (Inventory == null && sector != null)
            {
                var grid = new GridInventoryModel(Mathf.Max(1, width), Mathf.Max(1, height), InventoryContainerKind.LootCrate);
                int seed = _seed ?? UnityEngine.Random.Range(0, int.MaxValue);
                LootContainerFill.Populate(grid, sector.LootTable, sector.SectorIndex, itemCount, seed);
                Inventory = grid;
            }

            return Inventory;
        }

        public bool HasHighValueLoot()
        {
            GridInventoryModel grid = EnsurePopulated();
            IReadOnlyList<GridItemInstance> items = grid?.Items;
            for (int i = 0; items != null && i < items.Count; i++)
            {
                if (items[i].Data != null && items[i].Data.IsHighValueSonarTarget)
                {
                    return true;
                }
            }

            return false;
        }

        public void Interact(PlayerContext ctx)
        {
            if (!CanInteract(ctx))
            {
                return;
            }

            EnsurePopulated();
            OnLootPanelRequested?.Invoke(ctx, Inventory);
        }
    }

    internal static class LootContainerFill
    {
        public static void Populate(GridInventoryModel grid, IReadOnlyList<WeightedLootEntry> table, int sector, int itemCount, int seed)
        {
            var rng = new DeterministicRng(seed);
            var candidates = new List<(LootItemData Item, float Weight, GridPlacement Fit)>(table.Count);
            for (int roll = 0; roll < itemCount; roll++)
            {
                candidates.Clear();
                double totalWeight = 0d;
                foreach (WeightedLootEntry entry in table)
                {
                    if (entry.item != null && entry.item.MinSectorTier <= sector && entry.weight > 0f &&
                        !float.IsInfinity(entry.weight) && grid.TryFindFirstFit(entry.item, out GridPlacement fit))
                    {
                        candidates.Add((entry.item, entry.weight, fit));
                        totalWeight += entry.weight;
                    }
                }

                if (candidates.Count == 0)
                {
                    return;
                }

                double remaining = rng.NextFloat() * totalWeight;
                var selected = candidates[candidates.Count - 1];
                foreach (var candidate in candidates)
                {
                    remaining -= candidate.Weight;
                    if (remaining < 0d)
                    {
                        selected = candidate;
                        break;
                    }
                }

                grid.TryPlace(selected.Item, selected.Fit.X, selected.Fit.Y, selected.Fit.IsRotated90, out _);
            }
        }
    }
}
