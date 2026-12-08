using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Economy;
using HadalSalvage.EditorTools;
using HadalSalvage.Generation;
using HadalSalvage.Inventory;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class IntegrationBridgeTests
    {
        private readonly List<Object> _createdAssets = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            PlayerMovementEvents.Clear();
            PlayerVitalsEvents.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    Object.DestroyImmediate(_createdAssets[i]);
                }
            }

            _createdAssets.Clear();
            PlayerMovementEvents.Clear();
            PlayerVitalsEvents.Clear();
        }

        [Test]
        public void TagManager_HasNavMeshWalkableOnLayer8()
        {
            Assert.That(LayerMask.NameToLayer("NavMeshWalkable"), Is.EqualTo(8));
        }

        [Test]
        public void GridInventoryUiAdapter_RoutesProtectedAreaToSecurePouchAndUpdatesMovementSpeed()
        {
            LootItemData heavyCore = CreateLoot("core_heavy", 2, 2, weightKg: 12f, baseValue: 500);
            LootItemData keycard = CreateLoot("key_s2", 1, 1, weightKg: 0.5f, baseValue: 200);

            using (var loadout = new PlayerInventoryLoadout(6, 4))
            using (var adapter = new GridInventoryUiAdapter(loadout, maxCarryWeightKg: 24f, minSpeedMultiplier: 0.4f))
            {
                Assert.That(adapter.GridSize, Is.EqualTo(new Vector2Int(6, 5)));
                Assert.That(adapter.ProtectedArea, Is.EqualTo(new RectInt(0, 4, 2, 1)));
                Assert.That(PlayerMovementEvents.CurrentMultiplier, Is.EqualTo(1f).Within(0.001f));

                var coreItem = new LootItemUiAdapter(heavyCore);
                var keyItem = new LootItemUiAdapter(keycard);

                // Place into backpack (y = 0..3)
                InventoryPlacement corePlacement = adapter.Place(coreItem, new Vector2Int(0, 0), false);
                Assert.That(corePlacement, Is.Not.Null);
                Assert.That(loadout.Backpack.ItemCount, Is.EqualTo(1));
                Assert.That(PlayerMovementEvents.CurrentMultiplier, Is.EqualTo(0.7f).Within(0.001f));

                // Place into protected secure pouch row (y = 4, x = 0..1)
                InventoryPlacement keyPlacement = adapter.Place(keyItem, new Vector2Int(0, 4), false);
                Assert.That(keyPlacement, Is.Not.Null);
                Assert.That(loadout.SecurePouch.ItemCount, Is.EqualTo(1));
                Assert.That(adapter.Placements.Count, Is.EqualTo(2));

                // Cannot place outside pouch width on row 4
                Assert.That(adapter.CanPlace(keyItem, new Vector2Int(3, 4), false), Is.False);

                // Removing restores speed multiplier
                Assert.That(adapter.Remove(corePlacement), Is.True);
                Assert.That(loadout.Backpack.ItemCount, Is.EqualTo(0));
                Assert.That(PlayerMovementEvents.CurrentMultiplier, Is.GreaterThan(0.95f));
            }
        }

        [Test]
        public void SubmarineEconomyTerminalModel_DrivesConsumablesUpgradesInsuranceAndDive()
        {
            var service = new SubmarineEconomyService(startingCredits: 2000);
            UpgradeConfigData armorCfg = CreateUpgradeConfig(
                "upg_armor", UpgradeType.PressureArmor,
                new UpgradeLevelTier { costCredits = 400, primaryFloatValue = 2f, secondaryIntA = 2, requiredUnlockedSector = 1 });
            LootItemData relic = CreateLoot("relic", 1, 1, weightKg: 1f, baseValue: 400);

            using (var loadout = new PlayerInventoryLoadout())
            using (var model = new SubmarineEconomyTerminalModel(service, loadout, new[] { armorCfg }))
            {
                Assert.That(loadout.Backpack.TryPlace(relic, 0, 0, false, out _), Is.True);

                Assert.That(model.BuyItem(ConsumableType.Flare.ToString(), out _), Is.True);
                Assert.That(service.GetConsumableCount(ConsumableType.Flare), Is.EqualTo(1));

                Assert.That(model.BuyInsurance("ins_backpack", out _), Is.True);
                Assert.That(loadout.Backpack.Items[0].IsInsured, Is.True);

                Assert.That(model.SelectSector("s2", out _), Is.False);
                Assert.That(model.BuyUpgrade("upg_armor", out _), Is.True);
                Assert.That(model.SelectSector("s2", out _), Is.True);

                int divedSector = 0;
                model.OnDiveRequested += s => divedSector = s;
                Assert.That(model.CanDive(out _), Is.True);
                model.Dive();
                Assert.That(divedSector, Is.EqualTo(2));
            }
        }

        [Test]
        public void RoomValidator_IgnoresPropPrefabsAndWrapsDev2RoomArtNames()
        {
            Assert.That(RoomValidatorWindow.IsIgnoredRoomArtPrefab("Assets/_Project/Prefabs/RoomArt/Prop_Locker.prefab"), Is.True);
            Assert.That(RoomValidatorWindow.IsIgnoredRoomArtPrefab("Assets/_Project/Prefabs/RoomArt/Corridor_Straight_4m.prefab"), Is.False);

            Assert.That(RoomValidatorWindow.GetWrapperNameForAssetPath("Assets/_Project/Prefabs/RoomArt/Prop_Crate_Aquatis.prefab"), Is.Null);
            Assert.That(RoomValidatorWindow.GetWrapperNameForAssetPath("Assets/_Project/Prefabs/RoomArt/Corridor_Corner_L.prefab"), Is.EqualTo("Room_Corridor_Corner_L"));
            Assert.That(RoomValidatorWindow.GetWrapperNameForAssetPath("Assets/_Project/Prefabs/RoomArt/Room_PowerBay_8x8.prefab"), Is.EqualTo("Room_PowerBay_8x8"));
            Assert.That(RoomValidatorWindow.GetWrapperNameForAssetPath("Assets/_Project/Prefabs/RoomArt/Room_MedBay_Art.prefab"), Is.EqualTo("Room_MedBay"));
        }

        [Test]
        public void Sector2DemoBiome_GeneratesValidNavMeshWalkableFloorFromStartToExtraction()
        {
            var biome = AssetDatabase.LoadAssetAtPath<BiomeGenerationConfig>("Assets/_Project/Data/Biomes/Sector2_DemoBiome.asset");
            Assert.That(biome, Is.Not.Null, "Sector2_DemoBiome.asset must exist.");
            Assert.That(biome.RoomPool.Count, Is.EqualTo(5));
            Assert.That(biome.LootTable.Count, Is.GreaterThanOrEqualTo(5));

            int navLayer = LayerMask.NameToLayer("NavMeshWalkable");
            Assert.That(navLayer, Is.EqualTo(8));
            Assert.That(RoomPrefabValidation.Validate(biome.StartAirlockPrefab, navLayer), Is.All.Null);
            Assert.That(RoomPrefabValidation.Validate(biome.ExtractionPodPrefab, navLayer), Is.All.Null);
            for (int i = 0; i < biome.RoomPool.Count; i++)
            {
                Assert.That(RoomPrefabValidation.Validate(biome.RoomPool[i].roomPrefab, navLayer), Is.All.Null,
                    $"Room {biome.RoomPool[i].roomPrefab.name} failed validation.");
            }

            var root = new GameObject("DemoBiomeGenTest");
            try
            {
                var surface = root.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.layerMask = 1 << navLayer;

                var generator = root.AddComponent<StationFloorGenerator>();
                generator.ConfigureRuntimeReferences(biome, surface, root.transform);

                GeneratedFloorContext floor = generator.GenerateFloor(202608, biome, bakeNavMesh: true);
                Assert.That(floor, Is.Not.Null);
                Assert.That(floor.NavMeshBaked, Is.True);
                Assert.That(floor.SpawnedRooms.Count, Is.GreaterThanOrEqualTo(10));
                Assert.That(floor.ExtractionPod, Is.Not.Null);
                Assert.That(floor.Layout.ExtractionGraphDepth, Is.GreaterThanOrEqualTo(4));
                Assert.That(floor.EnemySpawnPoints.Count, Is.GreaterThanOrEqualTo(2));

                Assert.That(NavMesh.SamplePosition(floor.StartRoom.transform.position, out NavMeshHit startHit, 2f, NavMesh.AllAreas), Is.True);
                Assert.That(NavMesh.SamplePosition(floor.ExtractionRoom.transform.position, out NavMeshHit extractHit, 2f, NavMesh.AllAreas), Is.True);

                var path = new NavMeshPath();
                Assert.That(NavMesh.CalculatePath(startHit.position, extractHit.position, NavMesh.AllAreas, path), Is.True);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete),
                    "StartAirlock and ExtractionPod must be connected by a complete baked NavMesh across Dev 2 RoomArt prefabs.");

                generator.ClearFloor();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private LootItemData CreateLoot(string id, int width, int height, float weightKg, int baseValue)
        {
            var asset = ScriptableObject.CreateInstance<LootItemData>();
            var so = new SerializedObject(asset);
            so.FindProperty("itemId").stringValue = id;
            so.FindProperty("width").intValue = width;
            so.FindProperty("height").intValue = height;
            so.FindProperty("weightKg").floatValue = weightKg;
            so.FindProperty("baseValue").intValue = baseValue;
            so.ApplyModifiedPropertiesWithoutUndo();
            _createdAssets.Add(asset);
            return asset;
        }

        private UpgradeConfigData CreateUpgradeConfig(string id, UpgradeType type, params UpgradeLevelTier[] tiers)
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
                elem.FindPropertyRelative("requiredUnlockedSector").intValue = Mathf.Max(1, tiers[i].requiredUnlockedSector);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            _createdAssets.Add(asset);
            return asset;
        }
    }
}
