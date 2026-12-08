using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HadalSalvage.Core.Data;
using HadalSalvage.Economy;
using HadalSalvage.Inventory;
using HadalSalvage.SaveSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class EconomyAndSaveTests
    {
        private readonly List<UnityEngine.Object> _createdAssets = new List<UnityEngine.Object>();
        private string _tempSaveRoot;

        [SetUp]
        public void SetUp()
        {
            _tempSaveRoot = Path.Combine(Path.GetTempPath(), "HadalSalvage_Task6Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempSaveRoot);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
                }
            }

            _createdAssets.Clear();

            if (!string.IsNullOrEmpty(_tempSaveRoot) && Directory.Exists(_tempSaveRoot))
            {
                try
                {
                    Directory.Delete(_tempSaveRoot, recursive: true);
                }
                catch
                {
                    // Ignore transient Windows file lock on temp cleanup.
                }
            }
        }

        [Test]
        public void RollActiveContracts_SelectsTwoDistinctContractsDeterministically()
        {
            var pool = CreateSampleContractPool();
            var econA = new SubmarineEconomyService();
            var econB = new SubmarineEconomyService();

            IReadOnlyList<ContractDefinition> rollA = econA.RollActiveContracts(pool, seed: 202606);
            IReadOnlyList<ContractDefinition> rollB = econB.RollActiveContracts(pool, seed: 202606);

            Assert.That(rollA.Count, Is.EqualTo(2));
            Assert.That(rollA[0].ContractId, Is.Not.EqualTo(rollA[1].ContractId));
            Assert.That(rollA[0].ContractId, Is.EqualTo(rollB[0].ContractId));
            Assert.That(rollA[1].ContractId, Is.EqualTo(rollB[1].ContractId));
        }

        [Test]
        public void SellLoadout_AppliesContractBonusX15ToMatchingTagsAcrossBackpackAndPouch()
        {
            var economy = new SubmarineEconomyService(startingCredits: 100);
            economy.SetActiveContracts(new[]
            {
                new ContractDefinition("ctr_medical", "contract.medical", "medical", 1.5f),
                new ContractDefinition("ctr_electronics", "contract.electronics", "electronics", 1.5f)
            });

            LootItemData medKit = CreateLoot("med_module", 2, 1, baseValue: 200, tags: new[] { "Medical", "Valuable" });
            LootItemData chip = CreateLoot("nav_chip", 1, 1, baseValue: 100, tags: new[] { "electronics" });
            LootItemData scrap = CreateLoot("rusty_bolt", 1, 1, baseValue: 80, tags: new[] { "scrap" });

            using (var loadout = new PlayerInventoryLoadout())
            {
                Assert.That(loadout.Backpack.TryPlace(medKit, 0, 0, false, out _), Is.True);
                Assert.That(loadout.Backpack.TryPlace(scrap, 2, 0, false, out _), Is.True);
                Assert.That(loadout.SecurePouch.TryPlace(chip, 0, 0, false, out _), Is.True);

                SaleSummary summary = economy.SellLoadout(loadout, includeSecurePouch: true);

                Assert.That(summary.ItemsSold, Is.EqualTo(3));
                Assert.That(summary.BaseCredits, Is.EqualTo(380));
                Assert.That(summary.ContractBonusCredits, Is.EqualTo(150)); // 100 from medKit + 50 from chip
                Assert.That(summary.TotalCredits, Is.EqualTo(530));
                Assert.That(summary.MatchedContractIds, Contains.Item("ctr_medical"));
                Assert.That(summary.MatchedContractIds, Contains.Item("ctr_electronics"));
                Assert.That(economy.Credits, Is.EqualTo(630));
                Assert.That(loadout.TotalItemCount, Is.EqualTo(0));
            }
        }

        [Test]
        public void Consumables_BuyAllFiveAndRejectInsufficientFunds()
        {
            var economy = new SubmarineEconomyService(startingCredits: 300);

            Assert.That(economy.TryBuyConsumable(ConsumableType.OxygenCanister, 1), Is.True); // -60 -> 240
            Assert.That(economy.TryBuyConsumable(ConsumableType.Battery, 1), Is.True);        // -45 -> 195
            Assert.That(economy.TryBuyConsumable(ConsumableType.Harpoon, 1), Is.True);        // -50 -> 145
            Assert.That(economy.TryBuyConsumable(ConsumableType.RepairKit, 1), Is.True);      // -80 -> 65
            Assert.That(economy.TryBuyConsumable(ConsumableType.Flare, 1), Is.True);          // -35 -> 30

            Assert.That(economy.Credits, Is.EqualTo(30));
            Assert.That(economy.GetConsumableCount(ConsumableType.OxygenCanister), Is.EqualTo(1));
            Assert.That(economy.GetConsumableCount(ConsumableType.Battery), Is.EqualTo(1));
            Assert.That(economy.GetConsumableCount(ConsumableType.Harpoon), Is.EqualTo(1));
            Assert.That(economy.GetConsumableCount(ConsumableType.RepairKit), Is.EqualTo(1));
            Assert.That(economy.GetConsumableCount(ConsumableType.Flare), Is.EqualTo(1));

            // Insufficient funds for another flare (35 > 30)
            Assert.That(economy.TryBuyConsumable(ConsumableType.Flare, 1), Is.False);
            Assert.That(economy.Credits, Is.EqualTo(30));
            Assert.That(economy.GetConsumableCount(ConsumableType.Flare), Is.EqualTo(1));

            // Consuming supply works and rejects over-consumption
            Assert.That(economy.TryConsumeSupply(ConsumableType.OxygenCanister, 1), Is.True);
            Assert.That(economy.GetConsumableCount(ConsumableType.OxygenCanister), Is.EqualTo(0));
            Assert.That(economy.TryConsumeSupply(ConsumableType.OxygenCanister, 1), Is.False);
        }

        [Test]
        public void GearInsurance_ProtectsInsuredBackpackItemsOnDeath()
        {
            var economy = new SubmarineEconomyService(startingCredits: 500, insuranceRate: 0.25f, minimumInsuranceFee: 25);

            LootItemData relic = CreateLoot("abyss_core", 2, 2, baseValue: 400);
            LootItemData scrap = CreateLoot("pipe_valve", 1, 1, baseValue: 120);
            LootItemData keycard = CreateLoot("sector_key", 1, 1, baseValue: 150);

            using (var loadout = new PlayerInventoryLoadout())
            {
                Assert.That(loadout.Backpack.TryPlace(relic, 0, 0, false, out GridItemInstance relicInst), Is.True);
                Assert.That(loadout.Backpack.TryPlace(scrap, 3, 0, false, out GridItemInstance scrapInst), Is.True);
                Assert.That(loadout.SecurePouch.TryPlace(keycard, 0, 0, false, out GridItemInstance keyInst), Is.True);

                // Insure only relic (25% of 400 = 100 credits)
                Assert.That(economy.TryBuyItemInsurance(loadout, relicInst.InstanceId, out int relicFee), Is.True);
                Assert.That(relicFee, Is.EqualTo(100));
                Assert.That(economy.Credits, Is.EqualTo(400));
                Assert.That(relicInst.IsInsured, Is.True);
                Assert.That(scrapInst.IsInsured, Is.False);

                // Remaining backpack insurance only bills the uninsured scrap (25% of 120 = 30 credits)
                Assert.That(economy.CalculateInsuranceCost(loadout.Backpack), Is.EqualTo(30));

                // Simulate death before insuring scrap -> scrap is lost, insured relic & pouch key survive
                IReadOnlyList<GridItemInstance> lost = loadout.OnPlayerDied();
                Assert.That(lost.Count, Is.EqualTo(1));
                Assert.That(lost[0].InstanceId, Is.EqualTo(scrapInst.InstanceId));
                Assert.That(loadout.Backpack.Contains(relicInst.InstanceId), Is.True);
                Assert.That(loadout.SecurePouch.Contains(keyInst.InstanceId), Is.True);

                // Whole-backpack insurance returns false when everything left is already insured
                Assert.That(economy.TryBuyBackpackInsurance(loadout, out int zeroFee), Is.False);
                Assert.That(zeroFee, Is.EqualTo(0));
            }
        }

        [Test]
        public void Upgrades_AllFiveTypesPurchaseRespectSectorLocksAndApplyEffects()
        {
            var economy = new SubmarineEconomyService(startingCredits: 5000);

            UpgradeConfigData armorCfg = CreateUpgradeConfig(
                "upg_armor", UpgradeType.PressureArmor,
                new UpgradeLevelTier { costCredits = 400, primaryFloatValue = 2f, secondaryIntA = 2, requiredUnlockedSector = 1 },
                new UpgradeLevelTier { costCredits = 800, primaryFloatValue = 3f, secondaryIntA = 3, requiredUnlockedSector = 2 },
                new UpgradeLevelTier { costCredits = 1200, primaryFloatValue = 4f, secondaryIntA = 4, requiredUnlockedSector = 3 });

            UpgradeConfigData oxygenCfg = CreateUpgradeConfig(
                "upg_o2", UpgradeType.OxygenTankCapacity,
                new UpgradeLevelTier { costCredits = 300, primaryFloatValue = 150f, requiredUnlockedSector = 1 },
                new UpgradeLevelTier { costCredits = 600, primaryFloatValue = 220f, requiredUnlockedSector = 2 });

            UpgradeConfigData backpackCfg = CreateUpgradeConfig(
                "upg_pack", UpgradeType.BackpackGridSize,
                new UpgradeLevelTier { costCredits = 350, secondaryIntA = 8, secondaryIntB = 5, requiredUnlockedSector = 1 });

            UpgradeConfigData visorCfg = CreateUpgradeConfig(
                "upg_visor", UpgradeType.VisorDurability,
                new UpgradeLevelTier { costCredits = 250, primaryFloatValue = 5f, secondaryIntA = 5, requiredUnlockedSector = 2 });

            UpgradeConfigData bootsCfg = CreateUpgradeConfig(
                "upg_boots", UpgradeType.QuietMagneticBoots,
                new UpgradeLevelTier { costCredits = 300, primaryFloatValue = 0.65f, requiredUnlockedSector = 1 });

            // Visor upgrade requires Sector 2 -> blocked initially
            Assert.That(economy.CanAccessSector(1), Is.True);
            Assert.That(economy.CanAccessSector(2), Is.False);
            Assert.That(economy.TryPurchaseUpgrade(visorCfg, out _), Is.False);

            // Unlock Sector 2 via PressureArmor L1
            Assert.That(economy.TryPurchaseUpgrade(armorCfg, out _), Is.True);
            Assert.That(economy.HighestUnlockedSector, Is.EqualTo(2));
            Assert.That(economy.CanAccessSector(2), Is.True);

            // Now Visor L1, Oxygen L1 + L2, Backpack L1, Boots L1, and Armor L2 + L3 succeed
            Assert.That(economy.TryPurchaseUpgrade(visorCfg, out _), Is.True);
            Assert.That(economy.TryPurchaseUpgrade(oxygenCfg, out _), Is.True);
            Assert.That(economy.TryPurchaseUpgrade(oxygenCfg, out _), Is.True);
            Assert.That(economy.TryPurchaseUpgrade(backpackCfg, out _), Is.True);
            Assert.That(economy.TryPurchaseUpgrade(bootsCfg, out _), Is.True);
            Assert.That(economy.TryPurchaseUpgrade(armorCfg, out _), Is.True);
            Assert.That(economy.TryPurchaseUpgrade(armorCfg, out _), Is.True);

            Assert.That(economy.HighestUnlockedSector, Is.EqualTo(4));
            Assert.That(economy.CanAccessSector(4), Is.True);
            Assert.That(economy.GetUpgradeLevel(UpgradeType.PressureArmor), Is.EqualTo(3));
            Assert.That(economy.GetUpgradeLevel(UpgradeType.OxygenTankCapacity), Is.EqualTo(2));
            Assert.That(economy.GetUpgradeLevel(UpgradeType.BackpackGridSize), Is.EqualTo(1));
            Assert.That(economy.GetUpgradeLevel(UpgradeType.VisorDurability), Is.EqualTo(1));
            Assert.That(economy.GetUpgradeLevel(UpgradeType.QuietMagneticBoots), Is.EqualTo(1));

            // Apply to vitals config, boots noise multiplier, and backpack loadout
            PlayerVitalsConfig upgradedVitals = economy.BuildUpgradedVitalsConfig(
                PlayerVitalsConfig.CreateDefault(),
                oxygenCfg,
                visorCfg);
            Assert.That(upgradedVitals.maxOxygen, Is.EqualTo(220f).Within(0.001f));
            Assert.That(upgradedVitals.maxVisorCrackStage, Is.EqualTo(5));
            Assert.That(economy.GetFootstepNoiseMultiplier(bootsCfg), Is.EqualTo(0.65f).Within(0.001f));

            using (var loadout = new PlayerInventoryLoadout())
            {
                Assert.That(economy.ApplyBackpackUpgrade(loadout, backpackCfg), Is.True);
                Assert.That(loadout.Backpack.Width, Is.EqualTo(8));
                Assert.That(loadout.Backpack.Height, Is.EqualTo(5));
            }
        }

        [Test]
        public void JsonSaveService_RoundTripPreservesEconomyInventoryUpgradesAndLore()
        {
            var saveService = new JsonSaveService(_tempSaveRoot);
            var contractPool = CreateSampleContractPool();

            LootItemData reactor = CreateLoot("reactor_core", 2, 1, baseValue: 900, canRotate: true);
            LootItemData keycard = CreateLoot("keycard_s3", 1, 1, baseValue: 200, canRotate: false);
            var itemCatalog = new Dictionary<string, LootItemData>
            {
                { reactor.ItemId, reactor },
                { keycard.ItemId, keycard }
            };

            var sourceEconomy = new SubmarineEconomyService(startingCredits: 1450, highestUnlockedSector: 3);
            sourceEconomy.SetConsumableCount(ConsumableType.OxygenCanister, 3);
            sourceEconomy.SetConsumableCount(ConsumableType.Harpoon, 5);
            sourceEconomy.SetUpgradeLevel(UpgradeType.OxygenTankCapacity, 2);
            sourceEconomy.SetUpgradeLevel(UpgradeType.BackpackGridSize, 1);
            sourceEconomy.SetUpgradeLevel(UpgradeType.PressureArmor, 2);
            sourceEconomy.SetUpgradeLevel(UpgradeType.VisorDurability, 1);
            sourceEconomy.SetUpgradeLevel(UpgradeType.QuietMagneticBoots, 2);
            sourceEconomy.RollActiveContracts(contractPool, seed: 42);

            var sourceLore = new HashSet<string> { "lore_s1_01", "lore_s2_reactor_log" };

            SaveGameData snapshot;
            using (var sourceLoadout = new PlayerInventoryLoadout(8, 5))
            {
                Assert.That(sourceLoadout.Backpack.TryPlace(reactor, 3, 2, isRotated90: true, out _, isInsured: true), Is.True);
                Assert.That(sourceLoadout.SecurePouch.TryPlace(keycard, 1, 0, isRotated90: false, out _), Is.True);
                snapshot = SaveGameData.Capture(sourceEconomy, sourceLoadout, sourceLore);
            }

            SaveOperationResult saveResult = saveService.Save(snapshot, "slot_main");
            Assert.That(saveResult.Success, Is.True, saveResult.ErrorMessage);
            Assert.That(File.Exists(saveResult.FilePath), Is.True);
            Assert.That(File.Exists(JsonSaveService.GetTempPath(saveResult.FilePath)), Is.False);

            SaveLoadResult loadResult = saveService.Load("slot_main");
            Assert.That(loadResult.IsSuccess, Is.True, loadResult.ErrorMessage);
            Assert.That(loadResult.LoadedFromBackup, Is.False);
            Assert.That(loadResult.Data.SchemaVersion, Is.EqualTo(SaveGameData.CurrentSchemaVersion));

            var restoredEconomy = new SubmarineEconomyService();
            var restoredLore = new HashSet<string>();
            using (var restoredLoadout = new PlayerInventoryLoadout())
            {
                int skipped = loadResult.Data.ApplyTo(
                    restoredEconomy,
                    restoredLoadout,
                    id => itemCatalog.TryGetValue(id, out LootItemData found) ? found : null,
                    restoredLore,
                    contractPool);

                Assert.That(skipped, Is.EqualTo(0));
                Assert.That(restoredEconomy.Credits, Is.EqualTo(1450));
                Assert.That(restoredEconomy.HighestUnlockedSector, Is.EqualTo(3));
                Assert.That(restoredEconomy.GetConsumableCount(ConsumableType.OxygenCanister), Is.EqualTo(3));
                Assert.That(restoredEconomy.GetConsumableCount(ConsumableType.Harpoon), Is.EqualTo(5));
                Assert.That(restoredEconomy.GetUpgradeLevel(UpgradeType.OxygenTankCapacity), Is.EqualTo(2));
                Assert.That(restoredEconomy.GetUpgradeLevel(UpgradeType.QuietMagneticBoots), Is.EqualTo(2));
                Assert.That(restoredEconomy.ActiveContracts.Count, Is.EqualTo(2));
                Assert.That(restoredEconomy.ActiveContracts[0].ContractId, Is.EqualTo(sourceEconomy.ActiveContracts[0].ContractId));

                Assert.That(restoredLoadout.Backpack.Width, Is.EqualTo(8));
                Assert.That(restoredLoadout.Backpack.Height, Is.EqualTo(5));
                Assert.That(restoredLoadout.Backpack.ItemCount, Is.EqualTo(1));
                GridItemInstance restoredReactor = restoredLoadout.Backpack.Items[0];
                Assert.That(restoredReactor.Data.ItemId, Is.EqualTo("reactor_core"));
                Assert.That(restoredReactor.X, Is.EqualTo(3));
                Assert.That(restoredReactor.Y, Is.EqualTo(2));
                Assert.That(restoredReactor.IsRotated90, Is.True);
                Assert.That(restoredReactor.IsInsured, Is.True);

                Assert.That(restoredLoadout.SecurePouch.ItemCount, Is.EqualTo(1));
                Assert.That(restoredLoadout.SecurePouch.Items[0].Data.ItemId, Is.EqualTo("keycard_s3"));
                Assert.That(restoredLoadout.SecurePouch.Items[0].X, Is.EqualTo(1));

                Assert.That(restoredLore, Is.EquivalentTo(sourceLore));
            }
        }

        [Test]
        public void JsonSaveService_AtomicReplaceCreatesBackupAndRecoversFromCorruptPrimary()
        {
            var saveService = new JsonSaveService(_tempSaveRoot);

            var saveOne = new SaveGameData
            {
                Credits = 450,
                HighestUnlockedSector = 2,
                DiscoveredLoreNoteIds = new List<string> { "lore_1" }
            };
            var saveTwo = new SaveGameData
            {
                Credits = 1200,
                HighestUnlockedSector = 3,
                DiscoveredLoreNoteIds = new List<string> { "lore_1", "lore_2" }
            };

            SaveOperationResult res1 = saveService.Save(saveOne, "slot_crash");
            Assert.That(res1.Success, Is.True);

            SaveOperationResult res2 = saveService.Save(saveTwo, "slot_crash");
            Assert.That(res2.Success, Is.True);
            Assert.That(File.Exists(res2.FilePath), Is.True);
            Assert.That(File.Exists(res2.BackupPath), Is.True);
            Assert.That(File.Exists(JsonSaveService.GetTempPath(res2.FilePath)), Is.False);

            // Simulate power-loss truncation / corrupted primary save file
            File.WriteAllText(res2.FilePath, "{\"schemaVersion\": 2, \"credits\": 12", new UTF8Encoding(false));

            SaveLoadResult recovered = saveService.Load("slot_crash");
            Assert.That(recovered.IsSuccess, Is.True, recovered.ErrorMessage);
            Assert.That(recovered.LoadedFromBackup, Is.True);
            Assert.That(recovered.Data.Credits, Is.EqualTo(450));
            Assert.That(recovered.Data.HighestUnlockedSector, Is.EqualTo(2));
            Assert.That(recovered.Data.DiscoveredLoreNoteIds, Contains.Item("lore_1"));
        }

        [Test]
        public void JsonSaveService_MigratesV1SchemaAndRefusesNewerSchemaVersion()
        {
            var saveService = new JsonSaveService(_tempSaveRoot);

            // 1. Legacy v1 save file migrates cleanly to current schema version
            string v1Path = saveService.GetSlotPath("slot_v1");
            const string v1Json =
                "{\n" +
                "  \"schemaVersion\": 1,\n" +
                "  \"money\": 777,\n" +
                "  \"unlockedSector\": 2,\n" +
                "  \"consumableCounts\": { \"Battery\": 4 },\n" +
                "  \"upgradeLevels\": { \"PressureArmor\": 1 }\n" +
                "}";
            File.WriteAllText(v1Path, v1Json, new UTF8Encoding(false));

            SaveLoadResult migrated = saveService.Load("slot_v1");
            Assert.That(migrated.IsSuccess, Is.True, migrated.ErrorMessage);
            Assert.That(migrated.WasMigrated, Is.True);
            Assert.That(migrated.MigratedFromVersion, Is.EqualTo(1));
            Assert.That(migrated.Data.SchemaVersion, Is.EqualTo(SaveGameData.CurrentSchemaVersion));
            Assert.That(migrated.Data.Credits, Is.EqualTo(777));
            Assert.That(migrated.Data.HighestUnlockedSector, Is.EqualTo(2));
            Assert.That(migrated.Data.BackpackWidth, Is.EqualTo(PlayerInventoryLoadout.DefaultBackpackWidth));
            Assert.That(migrated.Data.BackpackHeight, Is.EqualTo(PlayerInventoryLoadout.DefaultBackpackHeight));
            Assert.That(migrated.Data.ConsumableCounts["Battery"], Is.EqualTo(4));
            Assert.That(migrated.Data.UpgradeLevels["PressureArmor"], Is.EqualTo(1));

            // 2. Future schemaVersion > CurrentSchemaVersion is cleanly refused even if an older .bak exists
            string futurePath = saveService.GetSlotPath("slot_future");
            saveService.Save(new SaveGameData { Credits = 100 }, "slot_future");
            saveService.Save(new SaveGameData { Credits = 200 }, "slot_future"); // ensures .bak exists
            File.WriteAllText(futurePath, "{ \"schemaVersion\": 99, \"credits\": 9999 }", new UTF8Encoding(false));

            SaveLoadResult futureResult = saveService.Load("slot_future");
            Assert.That(futureResult.IsSuccess, Is.False);
            Assert.That(futureResult.Status, Is.EqualTo(SaveLoadStatus.NewerVersionUnsupported));
            Assert.That(futureResult.Data, Is.Null);
        }

        private List<ContractDefinition> CreateSampleContractPool()
        {
            return new List<ContractDefinition>
            {
                new ContractDefinition("ctr_medical", "contract.medical", "medical", 1.5f),
                new ContractDefinition("ctr_electronics", "contract.electronics", "electronics", 1.5f),
                new ContractDefinition("ctr_bio", "contract.bio", "biological", 1.5f),
                new ContractDefinition("ctr_reactor", "contract.reactor", "reactor", 1.5f),
                new ContractDefinition("ctr_blackbox", "contract.blackbox", "data", 1.5f)
            };
        }

        private LootItemData CreateLoot(
            string id,
            int width,
            int height,
            int baseValue = 100,
            bool canRotate = true,
            string[] tags = null)
        {
            var asset = ScriptableObject.CreateInstance<LootItemData>();
            var so = new SerializedObject(asset);
            so.FindProperty("itemId").stringValue = id;
            so.FindProperty("width").intValue = width;
            so.FindProperty("height").intValue = height;
            so.FindProperty("baseValue").intValue = baseValue;
            so.FindProperty("canRotate").boolValue = canRotate;

            if (tags != null)
            {
                SerializedProperty tagsProp = so.FindProperty("contractTags");
                tagsProp.arraySize = tags.Length;
                for (int i = 0; i < tags.Length; i++)
                {
                    tagsProp.GetArrayElementAtIndex(i).stringValue = tags[i];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            _createdAssets.Add(asset);
            return asset;
        }

        private UpgradeConfigData CreateUpgradeConfig(
            string id,
            UpgradeType type,
            params UpgradeLevelTier[] tiers)
        {
            var asset = ScriptableObject.CreateInstance<UpgradeConfigData>();
            var so = new SerializedObject(asset);
            so.FindProperty("upgradeId").stringValue = id;
            so.FindProperty("upgradeType").enumValueIndex = (int)type;

            SerializedProperty tiersProp = so.FindProperty("tiers");
            tiersProp.arraySize = tiers.Length;
            for (int i = 0; i < tiers.Length; i++)
            {
                SerializedProperty elem = tiersProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("costCredits").intValue = tiers[i].costCredits;
                elem.FindPropertyRelative("primaryFloatValue").floatValue = tiers[i].primaryFloatValue;
                elem.FindPropertyRelative("secondaryIntA").intValue = tiers[i].secondaryIntA;
                elem.FindPropertyRelative("secondaryIntB").intValue = tiers[i].secondaryIntB;
                elem.FindPropertyRelative("requiredUnlockedSector").intValue = Math.Max(1, tiers[i].requiredUnlockedSector);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            _createdAssets.Add(asset);
            return asset;
        }
    }
}
