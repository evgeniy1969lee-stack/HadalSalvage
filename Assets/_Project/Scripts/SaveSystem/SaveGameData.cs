using System;
using System.Collections.Generic;
using HadalSalvage.Core.Data;
using HadalSalvage.Economy;
using HadalSalvage.Inventory;
using Newtonsoft.Json;
using UnityEngine;

namespace HadalSalvage.SaveSystem
{
    /// <summary>
    /// Plain serializable DTO for an item stored inside a Tetris grid container.
    /// Never references UnityEngine.Object; links to assets via stable <see cref="ItemId"/>.
    /// </summary>
    [Serializable]
    public sealed class SavedGridItem
    {
        [JsonProperty("itemId")]
        public string ItemId;

        [JsonProperty("x")]
        public int X;

        [JsonProperty("y")]
        public int Y;

        [JsonProperty("isRotated90")]
        public bool IsRotated90;

        [JsonProperty("isInsured")]
        public bool IsInsured;

        public SavedGridItem()
        {
        }

        public SavedGridItem(string itemId, int x, int y, bool isRotated90, bool isInsured)
        {
            ItemId = itemId;
            X = x;
            Y = y;
            IsRotated90 = isRotated90;
            IsInsured = isInsured;
        }
    }

    /// <summary>
    /// Versioned plain-data save snapshot for HADAL SALVAGE.
    /// Stores credits, base/backpack inventory, secure pouch, unlocked sectors,
    /// all 5 upgrade levels, consumable stock, discovered lore notes, and active contracts.
    /// </summary>
    [Serializable]
    public sealed class SaveGameData
    {
        public const int CurrentSchemaVersion = 2;

        [JsonProperty("schemaVersion")]
        public int SchemaVersion = CurrentSchemaVersion;

        [JsonProperty("savedUtcIso")]
        public string SavedUtcIso = string.Empty;

        [JsonProperty("credits")]
        public int Credits;

        [JsonProperty("highestUnlockedSector")]
        public int HighestUnlockedSector = 1;

        [JsonProperty("backpackWidth")]
        public int BackpackWidth = PlayerInventoryLoadout.DefaultBackpackWidth;

        [JsonProperty("backpackHeight")]
        public int BackpackHeight = PlayerInventoryLoadout.DefaultBackpackHeight;

        [JsonProperty("baseStashItems")]
        public List<SavedGridItem> BaseStashItems = new List<SavedGridItem>();

        [JsonProperty("securePouchItems")]
        public List<SavedGridItem> SecurePouchItems = new List<SavedGridItem>();

        [JsonProperty("consumableCounts")]
        public Dictionary<string, int> ConsumableCounts = new Dictionary<string, int>();

        [JsonProperty("upgradeLevels")]
        public Dictionary<string, int> UpgradeLevels = new Dictionary<string, int>();

        [JsonProperty("discoveredLoreNoteIds")]
        public List<string> DiscoveredLoreNoteIds = new List<string>();

        [JsonProperty("activeContractIds")]
        public List<string> ActiveContractIds = new List<string>();

        /// <summary>
        /// Normalizes collections and clamps numeric fields to valid domain bounds.
        /// </summary>
        public void Sanitize()
        {
            Credits = Mathf.Max(0, Credits);
            HighestUnlockedSector = Mathf.Clamp(HighestUnlockedSector, 1, 4);
            BackpackWidth = Mathf.Max(1, BackpackWidth);
            BackpackHeight = Mathf.Max(1, BackpackHeight);

            if (SavedUtcIso == null)
            {
                SavedUtcIso = string.Empty;
            }

            BaseStashItems = SanitizeGridItems(BaseStashItems);
            SecurePouchItems = SanitizeGridItems(SecurePouchItems);
            ConsumableCounts = SanitizeNonNegativeMap(ConsumableCounts);
            UpgradeLevels = SanitizeNonNegativeMap(UpgradeLevels);
            DiscoveredLoreNoteIds = SanitizeUniqueIds(DiscoveredLoreNoteIds);
            ActiveContractIds = SanitizeUniqueIds(ActiveContractIds);
        }

        public static List<SavedGridItem> CaptureGrid(GridInventoryModel grid)
        {
            var result = new List<SavedGridItem>();
            if (grid == null)
            {
                return result;
            }

            IReadOnlyList<GridItemInstance> items = grid.Items;
            for (int i = 0; i < items.Count; i++)
            {
                GridItemInstance inst = items[i];
                if (inst == null || inst.Data == null || string.IsNullOrEmpty(inst.Data.ItemId))
                {
                    continue;
                }

                result.Add(new SavedGridItem(
                    inst.Data.ItemId,
                    inst.X,
                    inst.Y,
                    inst.IsRotated90,
                    inst.IsInsured));
            }

            return result;
        }

        public static int RestoreGrid(
            IReadOnlyList<SavedGridItem> savedItems,
            GridInventoryModel targetGrid,
            Func<string, LootItemData> itemResolver)
        {
            if (targetGrid == null)
            {
                return 0;
            }

            targetGrid.Clear();
            if (savedItems == null || itemResolver == null)
            {
                return 0;
            }

            int skipped = 0;
            for (int i = 0; i < savedItems.Count; i++)
            {
                SavedGridItem entry = savedItems[i];
                if (entry == null || string.IsNullOrEmpty(entry.ItemId))
                {
                    skipped++;
                    continue;
                }

                LootItemData data = itemResolver(entry.ItemId);
                if (data == null)
                {
                    skipped++;
                    continue;
                }

                bool placed = targetGrid.TryPlace(data, entry.X, entry.Y, entry.IsRotated90, out _, entry.IsInsured);
                if (!placed)
                {
                    placed = targetGrid.TryAutoPlace(data, out _, allowRotation: true, isInsured: entry.IsInsured);
                }

                if (!placed)
                {
                    skipped++;
                }
            }

            return skipped;
        }

        public static SaveGameData Capture(
            SubmarineEconomyService economy,
            PlayerInventoryLoadout loadout,
            IEnumerable<string> discoveredLoreNoteIds = null,
            GridInventoryModel baseStashOverride = null)
        {
            var data = new SaveGameData
            {
                SchemaVersion = CurrentSchemaVersion,
                SavedUtcIso = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
            };

            if (economy != null)
            {
                data.Credits = economy.Credits;
                data.HighestUnlockedSector = economy.HighestUnlockedSector;

                foreach (ConsumableType type in Enum.GetValues(typeof(ConsumableType)))
                {
                    data.ConsumableCounts[type.ToString()] = economy.GetConsumableCount(type);
                }

                foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
                {
                    data.UpgradeLevels[type.ToString()] = economy.GetUpgradeLevel(type);
                }

                IReadOnlyList<ContractDefinition> contracts = economy.ActiveContracts;
                for (int i = 0; i < contracts.Count; i++)
                {
                    if (!string.IsNullOrEmpty(contracts[i].ContractId))
                    {
                        data.ActiveContractIds.Add(contracts[i].ContractId);
                    }
                }
            }

            if (loadout != null)
            {
                data.BackpackWidth = loadout.Backpack.Width;
                data.BackpackHeight = loadout.Backpack.Height;
                data.BaseStashItems = CaptureGrid(baseStashOverride ?? loadout.Backpack);
                data.SecurePouchItems = CaptureGrid(loadout.SecurePouch);
            }
            else if (baseStashOverride != null)
            {
                data.BaseStashItems = CaptureGrid(baseStashOverride);
            }

            if (discoveredLoreNoteIds != null)
            {
                foreach (string noteId in discoveredLoreNoteIds)
                {
                    if (!string.IsNullOrEmpty(noteId))
                    {
                        data.DiscoveredLoreNoteIds.Add(noteId);
                    }
                }
            }

            data.Sanitize();
            return data;
        }

        /// <summary>
        /// Restores saved economy, upgrades, consumables, backpack/pouch items, lore notes, and active contracts.
        /// Returns the number of saved items that could not be resolved or placed.
        /// </summary>
        public int ApplyTo(
            SubmarineEconomyService economy,
            PlayerInventoryLoadout loadout,
            Func<string, LootItemData> itemResolver,
            ISet<string> targetLoreNotes = null,
            IReadOnlyList<ContractDefinition> contractPool = null,
            GridInventoryModel baseStashOverride = null)
        {
            Sanitize();

            if (economy != null)
            {
                var consumables = new Dictionary<ConsumableType, int>();
                foreach (KeyValuePair<string, int> kvp in ConsumableCounts)
                {
                    if (Enum.TryParse(kvp.Key, ignoreCase: true, out ConsumableType parsed))
                    {
                        consumables[parsed] = Mathf.Max(0, kvp.Value);
                    }
                }

                var upgrades = new Dictionary<UpgradeType, int>();
                foreach (KeyValuePair<string, int> kvp in UpgradeLevels)
                {
                    if (Enum.TryParse(kvp.Key, ignoreCase: true, out UpgradeType parsed))
                    {
                        upgrades[parsed] = Mathf.Max(0, kvp.Value);
                    }
                }

                economy.RestoreProgressState(Credits, HighestUnlockedSector, consumables, upgrades);

                if (contractPool != null)
                {
                    var restoredContracts = new List<ContractDefinition>();
                    for (int i = 0; i < ActiveContractIds.Count; i++)
                    {
                        string id = ActiveContractIds[i];
                        for (int p = 0; p < contractPool.Count; p++)
                        {
                            if (string.Equals(contractPool[p].ContractId, id, StringComparison.Ordinal))
                            {
                                restoredContracts.Add(contractPool[p]);
                                break;
                            }
                        }
                    }

                    economy.SetActiveContracts(restoredContracts);
                }
            }

            int skippedItems = 0;
            if (loadout != null)
            {
                loadout.Backpack.Clear();
                loadout.TryUpgradeBackpackSize(BackpackWidth, BackpackHeight);

                GridInventoryModel stashTarget = baseStashOverride ?? loadout.Backpack;
                skippedItems += RestoreGrid(BaseStashItems, stashTarget, itemResolver);
                skippedItems += RestoreGrid(SecurePouchItems, loadout.SecurePouch, itemResolver);
            }
            else if (baseStashOverride != null)
            {
                skippedItems += RestoreGrid(BaseStashItems, baseStashOverride, itemResolver);
            }

            if (targetLoreNotes != null)
            {
                targetLoreNotes.Clear();
                for (int i = 0; i < DiscoveredLoreNoteIds.Count; i++)
                {
                    targetLoreNotes.Add(DiscoveredLoreNoteIds[i]);
                }
            }

            return skippedItems;
        }

        private static List<SavedGridItem> SanitizeGridItems(List<SavedGridItem> items)
        {
            var clean = new List<SavedGridItem>();
            if (items == null)
            {
                return clean;
            }

            for (int i = 0; i < items.Count; i++)
            {
                SavedGridItem item = items[i];
                if (item != null && !string.IsNullOrEmpty(item.ItemId))
                {
                    item.X = Mathf.Max(0, item.X);
                    item.Y = Mathf.Max(0, item.Y);
                    clean.Add(item);
                }
            }

            return clean;
        }

        private static Dictionary<string, int> SanitizeNonNegativeMap(Dictionary<string, int> source)
        {
            var clean = new Dictionary<string, int>(StringComparer.Ordinal);
            if (source == null)
            {
                return clean;
            }

            foreach (KeyValuePair<string, int> kvp in source)
            {
                if (!string.IsNullOrEmpty(kvp.Key))
                {
                    clean[kvp.Key] = Mathf.Max(0, kvp.Value);
                }
            }

            return clean;
        }

        private static List<string> SanitizeUniqueIds(List<string> ids)
        {
            var clean = new List<string>();
            if (ids == null)
            {
                return clean;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (!string.IsNullOrEmpty(id) && seen.Add(id))
                {
                    clean.Add(id);
                }
            }

            return clean;
        }
    }
}
