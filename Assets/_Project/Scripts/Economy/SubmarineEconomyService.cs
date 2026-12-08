using System;
using System.Collections.Generic;
using HadalSalvage.Core.Data;
using HadalSalvage.Generation;
using HadalSalvage.Inventory;
using UnityEngine;

namespace HadalSalvage.Economy
{
    /// <summary>
    /// Pure C# submarine terminal economy service (no MonoBehaviour):
    /// handles salvage sales with active x1.5 tag contracts, consumable purchases,
    /// pre-dive gear insurance, and all 5 submarine/suit upgrades.
    /// </summary>
    public sealed class SubmarineEconomyService
    {
        public const int DefaultActiveContractCount = 2;
        public const float DefaultContractBonusMultiplier = 1.5f;
        public const float DefaultInsuranceRate = 0.25f;
        public const int DefaultMinimumInsuranceFee = 25;

        private readonly Dictionary<ConsumableType, int> _consumablePrices;
        private readonly Dictionary<ConsumableType, int> _consumableStock = new Dictionary<ConsumableType, int>();
        private readonly Dictionary<UpgradeType, int> _upgradeLevels = new Dictionary<UpgradeType, int>();
        private readonly List<ContractDefinition> _activeContracts = new List<ContractDefinition>();

        private readonly float _insuranceRate;
        private readonly int _minimumInsuranceFee;

        public int Credits { get; private set; }
        public int HighestUnlockedSector { get; private set; } = 1;
        public IReadOnlyList<ContractDefinition> ActiveContracts => _activeContracts;

        public event Action<int> OnCreditsChanged;
        public event Action<UpgradeType, int> OnUpgradePurchased;

        public SubmarineEconomyService(
            int startingCredits = 0,
            int highestUnlockedSector = 1,
            IDictionary<ConsumableType, int> customConsumablePrices = null,
            float insuranceRate = DefaultInsuranceRate,
            int minimumInsuranceFee = DefaultMinimumInsuranceFee)
        {
            Credits = Mathf.Max(0, startingCredits);
            HighestUnlockedSector = Mathf.Clamp(highestUnlockedSector, 1, 4);
            _insuranceRate = Mathf.Clamp(insuranceRate, 0.01f, 2f);
            _minimumInsuranceFee = Mathf.Max(0, minimumInsuranceFee);

            _consumablePrices = customConsumablePrices != null
                ? new Dictionary<ConsumableType, int>(customConsumablePrices)
                : CreateDefaultConsumablePrices();

            foreach (ConsumableType type in Enum.GetValues(typeof(ConsumableType)))
            {
                _consumableStock[type] = 0;
            }

            foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
            {
                _upgradeLevels[type] = 0;
            }
        }

        public static Dictionary<ConsumableType, int> CreateDefaultConsumablePrices()
        {
            return new Dictionary<ConsumableType, int>
            {
                { ConsumableType.OxygenCanister, 60 },
                { ConsumableType.Battery, 45 },
                { ConsumableType.Harpoon, 50 },
                { ConsumableType.RepairKit, 80 },
                { ConsumableType.Flare, 35 }
            };
        }

        public void AddCredits(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Credits += amount;
            OnCreditsChanged?.Invoke(Credits);
        }

        public bool TrySpendCredits(int amount)
        {
            if (amount < 0 || Credits < amount)
            {
                return false;
            }

            if (amount > 0)
            {
                Credits -= amount;
                OnCreditsChanged?.Invoke(Credits);
            }

            return true;
        }

        // ------------------------------------------------------------------ Contracts

        /// <summary>
        /// Deterministically selects up to <paramref name="count"/> distinct contracts (default 2) from <paramref name="pool"/>.
        /// </summary>
        public IReadOnlyList<ContractDefinition> RollActiveContracts(
            IReadOnlyList<ContractDefinition> pool,
            int seed,
            int count = DefaultActiveContractCount)
        {
            _activeContracts.Clear();
            if (pool == null || pool.Count == 0 || count <= 0)
            {
                return _activeContracts;
            }

            var candidates = new List<ContractDefinition>(pool.Count);
            for (int i = 0; i < pool.Count; i++)
            {
                candidates.Add(pool[i]);
            }

            var rng = new DeterministicRng(seed);
            rng.Shuffle(candidates);

            int pickCount = Mathf.Min(count, candidates.Count);
            for (int i = 0; i < pickCount; i++)
            {
                _activeContracts.Add(candidates[i]);
            }

            return _activeContracts;
        }

        public void SetActiveContracts(IEnumerable<ContractDefinition> contracts)
        {
            _activeContracts.Clear();
            if (contracts == null)
            {
                return;
            }

            foreach (ContractDefinition c in contracts)
            {
                _activeContracts.Add(c);
            }
        }

        public int EvaluateItemSalePrice(LootItemData item, out string matchedContractId)
        {
            matchedContractId = null;
            if (item == null || item.BaseValue <= 0)
            {
                return 0;
            }

            float bestMultiplier = 1f;
            IReadOnlyList<string> tags = item.ContractTags;

            if (tags != null && tags.Count > 0 && _activeContracts.Count > 0)
            {
                for (int c = 0; c < _activeContracts.Count; c++)
                {
                    ContractDefinition contract = _activeContracts[c];
                    if (string.IsNullOrEmpty(contract.TargetTag))
                    {
                        continue;
                    }

                    for (int t = 0; t < tags.Count; t++)
                    {
                        if (string.Equals(tags[t], contract.TargetTag, StringComparison.OrdinalIgnoreCase) &&
                            contract.BonusMultiplier > bestMultiplier)
                        {
                            bestMultiplier = contract.BonusMultiplier;
                            matchedContractId = contract.ContractId;
                        }
                    }
                }
            }

            return Mathf.RoundToInt(item.BaseValue * bestMultiplier);
        }

        public SaleSummary SellLoadout(PlayerInventoryLoadout loadout, bool includeSecurePouch = true)
        {
            if (loadout == null)
            {
                return new SaleSummary(0, 0, 0, Array.Empty<string>());
            }

            int sold = 0;
            int baseCredits = 0;
            int bonusCredits = 0;
            var matchedIds = new List<string>();

            SellAllFromGridInternal(loadout.Backpack, ref sold, ref baseCredits, ref bonusCredits, matchedIds);
            if (includeSecurePouch)
            {
                SellAllFromGridInternal(loadout.SecurePouch, ref sold, ref baseCredits, ref bonusCredits, matchedIds);
            }

            int total = baseCredits + bonusCredits;
            if (total > 0)
            {
                AddCredits(total);
            }

            return new SaleSummary(sold, baseCredits, bonusCredits, matchedIds);
        }

        public SaleSummary SellGrid(GridInventoryModel grid)
        {
            if (grid == null)
            {
                return new SaleSummary(0, 0, 0, Array.Empty<string>());
            }

            int sold = 0;
            int baseCredits = 0;
            int bonusCredits = 0;
            var matchedIds = new List<string>();

            SellAllFromGridInternal(grid, ref sold, ref baseCredits, ref bonusCredits, matchedIds);

            int total = baseCredits + bonusCredits;
            if (total > 0)
            {
                AddCredits(total);
            }

            return new SaleSummary(sold, baseCredits, bonusCredits, matchedIds);
        }

        public bool TrySellSingleItem(GridInventoryModel grid, Guid instanceId, out int earnedCredits)
        {
            earnedCredits = 0;
            if (grid == null || !grid.TryGetItem(instanceId, out GridItemInstance inst))
            {
                return false;
            }

            int payout = EvaluateItemSalePrice(inst.Data, out _);
            if (!grid.TryRemove(instanceId, out _))
            {
                return false;
            }

            earnedCredits = payout;
            AddCredits(payout);
            return true;
        }

        // ------------------------------------------------------------------ Consumables & Insurance

        public int GetConsumablePrice(ConsumableType type)
        {
            return _consumablePrices.TryGetValue(type, out int price) ? Mathf.Max(0, price) : 0;
        }

        public int GetConsumableCount(ConsumableType type)
        {
            return _consumableStock.TryGetValue(type, out int count) ? count : 0;
        }

        public bool TryBuyConsumable(ConsumableType type, int quantity = 1)
        {
            if (quantity <= 0)
            {
                return false;
            }

            int unitPrice = GetConsumablePrice(type);
            int totalCost = unitPrice * quantity;
            if (!TrySpendCredits(totalCost))
            {
                return false;
            }

            _consumableStock[type] = GetConsumableCount(type) + quantity;
            return true;
        }

        public bool TryConsumeSupply(ConsumableType type, int quantity = 1)
        {
            if (quantity <= 0)
            {
                return false;
            }

            int current = GetConsumableCount(type);
            if (current < quantity)
            {
                return false;
            }

            _consumableStock[type] = current - quantity;
            return true;
        }

        public void SetConsumableCount(ConsumableType type, int count)
        {
            _consumableStock[type] = Mathf.Max(0, count);
        }

        public int CalculateInsuranceCost(GridInventoryModel backpack)
        {
            if (backpack == null || backpack.ItemCount == 0)
            {
                return 0;
            }

            int uninsuredValue = 0;
            IReadOnlyList<GridItemInstance> items = backpack.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (!backpack.IsItemProtectedByInsurance(items[i]))
                {
                    uninsuredValue += items[i].Data.BaseValue;
                }
            }

            if (uninsuredValue <= 0)
            {
                return 0;
            }

            return Mathf.Max(_minimumInsuranceFee, Mathf.RoundToInt(uninsuredValue * _insuranceRate));
        }

        public int CalculateItemInsuranceCost(GridItemInstance instance)
        {
            if (instance == null || instance.IsInsured || instance.Data == null)
            {
                return 0;
            }

            return Mathf.Max(_minimumInsuranceFee, Mathf.RoundToInt(instance.Data.BaseValue * _insuranceRate));
        }

        public bool TryBuyBackpackInsurance(PlayerInventoryLoadout loadout, out int paidCost)
        {
            paidCost = 0;
            if (loadout == null)
            {
                return false;
            }

            int cost = CalculateInsuranceCost(loadout.Backpack);
            if (cost <= 0 || !TrySpendCredits(cost))
            {
                return false;
            }

            IReadOnlyList<GridItemInstance> items = loadout.Backpack.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].IsInsured)
                {
                    loadout.SetItemInsured(items[i].InstanceId, true);
                }
            }

            paidCost = cost;
            return true;
        }

        public bool TryBuyItemInsurance(PlayerInventoryLoadout loadout, Guid instanceId, out int paidCost)
        {
            paidCost = 0;
            if (loadout == null || !loadout.Backpack.TryGetItem(instanceId, out GridItemInstance inst) || inst.IsInsured)
            {
                return false;
            }

            int cost = CalculateItemInsuranceCost(inst);
            if (!TrySpendCredits(cost))
            {
                return false;
            }

            loadout.SetItemInsured(instanceId, true);
            paidCost = cost;
            return true;
        }

        // ------------------------------------------------------------------ 5 Upgrades & Sector Access

        public int GetUpgradeLevel(UpgradeType type)
        {
            return _upgradeLevels.TryGetValue(type, out int level) ? level : 0;
        }

        public void SetUpgradeLevel(UpgradeType type, int level)
        {
            _upgradeLevels[type] = Mathf.Max(0, level);
            if (type == UpgradeType.PressureArmor)
            {
                HighestUnlockedSector = Mathf.Clamp(Mathf.Max(HighestUnlockedSector, 1 + _upgradeLevels[type]), 1, 4);
            }
        }

        public bool CanAccessSector(int sectorIndex)
        {
            return sectorIndex >= 1 && sectorIndex <= HighestUnlockedSector;
        }

        public bool CanPurchaseUpgrade(UpgradeConfigData config, out UpgradeLevelTier nextTier)
        {
            nextTier = default;
            if (config == null)
            {
                return false;
            }

            int currentLevel = GetUpgradeLevel(config.UpgradeType);
            if (!config.TryGetTier(currentLevel, out nextTier))
            {
                return false;
            }

            if (HighestUnlockedSector < nextTier.requiredUnlockedSector)
            {
                return false;
            }

            return Credits >= nextTier.costCredits;
        }

        public bool TryPurchaseUpgrade(UpgradeConfigData config, out UpgradeLevelTier appliedTier)
        {
            if (!CanPurchaseUpgrade(config, out appliedTier))
            {
                return false;
            }

            if (!TrySpendCredits(appliedTier.costCredits))
            {
                return false;
            }

            int nextLevel = GetUpgradeLevel(config.UpgradeType) + 1;
            _upgradeLevels[config.UpgradeType] = nextLevel;

            if (config.UpgradeType == UpgradeType.PressureArmor)
            {
                int tierSector = appliedTier.secondaryIntA > 0
                    ? appliedTier.secondaryIntA
                    : Mathf.RoundToInt(appliedTier.primaryFloatValue);
                int unlocked = tierSector >= 1 ? tierSector : 1 + nextLevel;
                HighestUnlockedSector = Mathf.Clamp(Mathf.Max(HighestUnlockedSector, unlocked), 1, 4);
            }

            OnUpgradePurchased?.Invoke(config.UpgradeType, nextLevel);
            return true;
        }

        /// <summary>
        /// Applies purchased BackpackGridSize upgrade (if any) directly to <paramref name="loadout"/>.
        /// </summary>
        public bool ApplyBackpackUpgrade(PlayerInventoryLoadout loadout, UpgradeConfigData backpackConfig)
        {
            if (loadout == null || backpackConfig == null || backpackConfig.UpgradeType != UpgradeType.BackpackGridSize)
            {
                return false;
            }

            if (!TryGetActiveTier(backpackConfig, out UpgradeLevelTier tier))
            {
                return false;
            }

            if (tier.secondaryIntA <= 0 || tier.secondaryIntB <= 0)
            {
                return false;
            }

            return loadout.TryUpgradeBackpackSize(tier.secondaryIntA, tier.secondaryIntB);
        }

        /// <summary>
        /// Returns a <see cref="PlayerVitalsConfig"/> updated with OxygenTankCapacity and VisorDurability upgrades.
        /// </summary>
        public PlayerVitalsConfig BuildUpgradedVitalsConfig(
            PlayerVitalsConfig baseConfig,
            UpgradeConfigData oxygenConfig = null,
            UpgradeConfigData visorConfig = null)
        {
            PlayerVitalsConfig result = baseConfig;

            if (oxygenConfig != null && oxygenConfig.UpgradeType == UpgradeType.OxygenTankCapacity &&
                TryGetActiveTier(oxygenConfig, out UpgradeLevelTier o2Tier) && o2Tier.primaryFloatValue > 0f)
            {
                result.maxOxygen = o2Tier.primaryFloatValue;
            }

            if (visorConfig != null && visorConfig.UpgradeType == UpgradeType.VisorDurability &&
                TryGetActiveTier(visorConfig, out UpgradeLevelTier visorTier))
            {
                int stages = visorTier.secondaryIntA > 0
                    ? visorTier.secondaryIntA
                    : Mathf.RoundToInt(visorTier.primaryFloatValue);
                if (stages >= 1)
                {
                    result.maxVisorCrackStage = stages;
                }
            }

            return result;
        }

        /// <summary>
        /// Returns the footstep noise radius multiplier from QuietMagneticBoots (1.0f at level 0).
        /// </summary>
        public float GetFootstepNoiseMultiplier(UpgradeConfigData bootsConfig)
        {
            if (bootsConfig != null && bootsConfig.UpgradeType == UpgradeType.QuietMagneticBoots &&
                TryGetActiveTier(bootsConfig, out UpgradeLevelTier tier) && tier.primaryFloatValue > 0f)
            {
                return Mathf.Clamp01(tier.primaryFloatValue);
            }

            return 1f;
        }

        public bool TryGetActiveTier(UpgradeConfigData config, out UpgradeLevelTier activeTier)
        {
            activeTier = default;
            if (config == null)
            {
                return false;
            }

            int level = GetUpgradeLevel(config.UpgradeType);
            return level > 0 && config.TryGetTier(level - 1, out activeTier);
        }

        public void RestoreProgressState(
            int credits,
            int highestUnlockedSector,
            IReadOnlyDictionary<ConsumableType, int> consumables,
            IReadOnlyDictionary<UpgradeType, int> upgrades)
        {
            Credits = Mathf.Max(0, credits);
            HighestUnlockedSector = Mathf.Clamp(highestUnlockedSector, 1, 4);

            foreach (ConsumableType type in Enum.GetValues(typeof(ConsumableType)))
            {
                int count = consumables != null && consumables.TryGetValue(type, out int v) ? Mathf.Max(0, v) : 0;
                _consumableStock[type] = count;
            }

            foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
            {
                int level = upgrades != null && upgrades.TryGetValue(type, out int v) ? Mathf.Max(0, v) : 0;
                _upgradeLevels[type] = level;
            }

            OnCreditsChanged?.Invoke(Credits);
        }

        private void SellAllFromGridInternal(
            GridInventoryModel grid,
            ref int soldCount,
            ref int baseCredits,
            ref int bonusCredits,
            List<string> matchedContractIds)
        {
            if (grid == null || grid.ItemCount == 0)
            {
                return;
            }

            var snapshot = new List<GridItemInstance>(grid.Items);
            for (int i = 0; i < snapshot.Count; i++)
            {
                GridItemInstance item = snapshot[i];
                int baseVal = item.Data != null ? item.Data.BaseValue : 0;
                int finalVal = EvaluateItemSalePrice(item.Data, out string contractId);

                if (grid.TryRemove(item.InstanceId, out _))
                {
                    soldCount++;
                    baseCredits += baseVal;
                    bonusCredits += Mathf.Max(0, finalVal - baseVal);
                    if (!string.IsNullOrEmpty(contractId) && !matchedContractIds.Contains(contractId))
                    {
                        matchedContractIds.Add(contractId);
                    }
                }
            }
        }
    }
}
