using System.Collections.Generic;
using HadalSalvage.Core.Data;
using HadalSalvage.Inventory;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class GridInventoryTests
    {
        private readonly List<LootItemData> _createdAssets = new List<LootItemData>();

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
        }

        private LootItemData CreateLoot(
            string id,
            int width,
            int height,
            float weightKg = 1f,
            int baseValue = 100,
            bool canRotate = true,
            bool allowedInSecurePouch = true)
        {
            var asset = ScriptableObject.CreateInstance<LootItemData>();
            var so = new SerializedObject(asset);
            so.FindProperty("itemId").stringValue = id;
            so.FindProperty("width").intValue = width;
            so.FindProperty("height").intValue = height;
            so.FindProperty("weightKg").floatValue = weightKg;
            so.FindProperty("baseValue").intValue = baseValue;
            so.FindProperty("canRotate").boolValue = canRotate;
            so.FindProperty("allowedInSecurePouch").boolValue = allowedInSecurePouch;
            so.ApplyModifiedPropertiesWithoutUndo();
            _createdAssets.Add(asset);
            return asset;
        }

        [Test]
        public void Placement_ValidatesBoundsAndCellCollisions()
        {
            var grid = new GridInventoryModel(4, 3, InventoryContainerKind.Backpack);
            var item2x2 = CreateLoot("battery_pack", 2, 2, weightKg: 2.5f, baseValue: 250);
            var item1x1 = CreateLoot("fuse", 1, 1, weightKg: 0.2f, baseValue: 40);

            int events = 0;
            grid.OnGridChanged += _ => events++;

            // Out-of-bounds placements rejected without firing events
            Assert.That(grid.TryPlace(item2x2, -1, 0, false, out _), Is.False);
            Assert.That(grid.TryPlace(item2x2, 3, 0, false, out _), Is.False);
            Assert.That(grid.TryPlace(item2x2, 0, 2, false, out _), Is.False);
            Assert.That(events, Is.EqualTo(0));

            // Valid placement at (2, 1) occupies (2,1),(3,1),(2,2),(3,2)
            Assert.That(grid.TryPlace(item2x2, 2, 1, false, out GridItemInstance placed), Is.True);
            Assert.That(events, Is.EqualTo(1));
            Assert.That(grid.GetItemAt(2, 1), Is.SameAs(placed));
            Assert.That(grid.GetItemAt(3, 2), Is.SameAs(placed));
            Assert.That(grid.GetItemAt(1, 1), Is.Null);
            Assert.That(grid.OccupiedCellCount, Is.EqualTo(4));
            Assert.That(grid.FreeCellCount, Is.EqualTo(8));

            // Overlapping collision rejected
            Assert.That(grid.TryPlace(item1x1, 3, 2, false, out _), Is.False);
            Assert.That(grid.TryPlace(item2x2, 1, 0, false, out _), Is.False);
            Assert.That(events, Is.EqualTo(1));
            Assert.That(grid.ItemCount, Is.EqualTo(1));
        }

        [Test]
        public void Rotation_AtGridEdge_RejectsOverflowAndAllowsSelfOverlapRotation()
        {
            var grid = new GridInventoryModel(6, 4, InventoryContainerKind.Backpack);
            var harpoonTube = CreateLoot("harpoon_tube", 2, 1, weightKg: 3.0f, baseValue: 300);

            int events = 0;
            grid.OnGridChanged += _ => events++;

            // Place 2x1 along bottom edge at (4, 3) -> occupies (4,3) and (5,3)
            Assert.That(grid.TryPlace(harpoonTube, 4, 3, false, out GridItemInstance inst), Is.True);
            Assert.That(events, Is.EqualTo(1));

            // Rotating to 1x2 at (4, 3) would spill to y=4 (out of bounds): must fail cleanly
            Assert.That(grid.TryMoveOrRotate(inst.InstanceId, 4, 3, true), Is.False);
            Assert.That(inst.X, Is.EqualTo(4));
            Assert.That(inst.Y, Is.EqualTo(3));
            Assert.That(inst.IsRotated90, Is.False);
            Assert.That(grid.GetItemAt(4, 3), Is.SameAs(inst));
            Assert.That(grid.GetItemAt(5, 3), Is.SameAs(inst));
            Assert.That(events, Is.EqualTo(1));

            // Move up one row to (4, 2), then rotate in-place to 1x2 occupying (4,2) and (4,3)
            Assert.That(grid.TryMoveOrRotate(inst.InstanceId, 4, 2, false), Is.True);
            Assert.That(grid.TryMoveOrRotate(inst.InstanceId, 4, 2, true), Is.True);
            Assert.That(inst.IsRotated90, Is.True);
            Assert.That(inst.OccupiedWidth, Is.EqualTo(1));
            Assert.That(inst.OccupiedHeight, Is.EqualTo(2));
            Assert.That(grid.GetItemAt(4, 2), Is.SameAs(inst));
            Assert.That(grid.GetItemAt(4, 3), Is.SameAs(inst));
            Assert.That(grid.GetItemAt(5, 2), Is.Null);
            Assert.That(events, Is.EqualTo(3));
        }

        [Test]
        public void AutoPlace_FindsFirstFreeSlotAndFallsBackToRotationWhenNeeded()
        {
            var pouch = new GridInventoryModel(2, 1, InventoryContainerKind.SecurePouch);
            var verticalCanister = CreateLoot("o2_canister", 1, 2, weightKg: 1.5f, baseValue: 180, canRotate: true);
            var nonRotatableTall = CreateLoot("tall_gyro", 1, 2, weightKg: 2.0f, baseValue: 400, canRotate: false);

            // Non-rotatable 1x2 cannot fit in 2x1 pouch
            Assert.That(pouch.TryAutoPlace(nonRotatableTall, out _), Is.False);
            Assert.That(pouch.ItemCount, Is.EqualTo(0));

            // Rotatable 1x2 automatically rotates 90 deg into 2x1 at (0, 0)
            Assert.That(pouch.TryAutoPlace(verticalCanister, out GridItemInstance placed), Is.True);
            Assert.That(placed.X, Is.EqualTo(0));
            Assert.That(placed.Y, Is.EqualTo(0));
            Assert.That(placed.IsRotated90, Is.True);
            Assert.That(pouch.FreeCellCount, Is.EqualTo(0));

            // Full grid rejects additional items
            var smallChip = CreateLoot("chip", 1, 1);
            Assert.That(pouch.TryAutoPlace(smallChip, out _), Is.False);
        }

        [Test]
        public void Transfer_BetweenCrateBackpackAndSecurePouch_RollsBackAtomicallyOnFailure()
        {
            var crate = new GridInventoryModel(4, 4, InventoryContainerKind.LootCrate);
            var loadout = new PlayerInventoryLoadout(backpackWidth: 3, backpackHeight: 2);

            var dataCore = CreateLoot("data_core", 2, 1, weightKg: 1.2f, baseValue: 600, allowedInSecurePouch: true);
            var reactorCore = CreateLoot("reactor_core", 3, 3, weightKg: 25f, baseValue: 5000, allowedInSecurePouch: false);
            var restrictedRelic = CreateLoot("abyss_egg", 1, 1, weightKg: 0.8f, baseValue: 1200, allowedInSecurePouch: false);

            Assert.That(crate.TryPlace(dataCore, 0, 0, false, out GridItemInstance coreInst), Is.True);
            Assert.That(crate.TryPlace(reactorCore, 0, 1, false, out GridItemInstance reactorInst), Is.True);
            Assert.That(crate.TryPlace(restrictedRelic, 3, 0, false, out GridItemInstance relicInst), Is.True);

            int crateEvents = 0;
            int backpackEvents = 0;
            int pouchEvents = 0;
            crate.OnGridChanged += _ => crateEvents++;
            loadout.Backpack.OnGridChanged += _ => backpackEvents++;
            loadout.SecurePouch.OnGridChanged += _ => pouchEvents++;

            // 1) Reactor core (3x3) does NOT fit in 3x2 backpack: must roll back completely
            Assert.That(crate.TryAutoTransferTo(reactorInst.InstanceId, loadout.Backpack), Is.False);
            Assert.That(crate.Contains(reactorInst.InstanceId), Is.True);
            Assert.That(crate.GetItemAt(0, 1), Is.SameAs(reactorInst));
            Assert.That(loadout.Backpack.ItemCount, Is.EqualTo(0));
            Assert.That(crateEvents, Is.EqualTo(0));
            Assert.That(backpackEvents, Is.EqualTo(0));

            // 2) Restricted 1x1 item rejected by SecurePouch despite fitting dimensionally
            Assert.That(crate.TryAutoTransferTo(relicInst.InstanceId, loadout.SecurePouch), Is.False);
            Assert.That(crate.Contains(relicInst.InstanceId), Is.True);
            Assert.That(loadout.SecurePouch.ItemCount, Is.EqualTo(0));
            Assert.That(crateEvents, Is.EqualTo(0));
            Assert.That(pouchEvents, Is.EqualTo(0));

            // 3) Valid transfer: Crate -> Backpack -> SecurePouch preserves InstanceId and updates weight/value
            Assert.That(crate.TryAutoTransferTo(coreInst.InstanceId, loadout.Backpack), Is.True);
            Assert.That(crate.Contains(coreInst.InstanceId), Is.False);
            Assert.That(loadout.Backpack.Contains(coreInst.InstanceId), Is.True);
            Assert.That(loadout.TotalWeightKg, Is.EqualTo(1.2f).Within(0.0001f));
            Assert.That(loadout.TotalBaseValue, Is.EqualTo(600));
            Assert.That(crateEvents, Is.EqualTo(1));
            Assert.That(backpackEvents, Is.EqualTo(1));

            Assert.That(loadout.TryStoreInSecurePouch(coreInst.InstanceId), Is.True);
            Assert.That(loadout.Backpack.ItemCount, Is.EqualTo(0));
            Assert.That(loadout.SecurePouch.Contains(coreInst.InstanceId), Is.True);
            Assert.That(loadout.TotalWeightKg, Is.EqualTo(1.2f).Within(0.0001f));
            Assert.That(loadout.TotalBaseValue, Is.EqualTo(600));
            Assert.That(backpackEvents, Is.EqualTo(2));
            Assert.That(pouchEvents, Is.EqualTo(1));

            loadout.Dispose();
        }

        [Test]
        public void OnPlayerDied_ClearsUninsuredBackpack_KeepsSecurePouchInsuredItemsAndInsuredSlots()
        {
            var loadout = new PlayerInventoryLoadout(backpackWidth: 6, backpackHeight: 4);

            var uninsuredScrap = CreateLoot("scrap", 2, 2, weightKg: 4.0f, baseValue: 200);
            var insuredHarpoon = CreateLoot("harpoon_gun", 2, 1, weightKg: 3.5f, baseValue: 900);
            var slotInsuredMed = CreateLoot("medkit", 1, 1, weightKg: 0.5f, baseValue: 150);
            var halfSlotItem = CreateLoot("cable_coil", 2, 1, weightKg: 1.5f, baseValue: 120);
            var pouchRelic = CreateLoot("black_box", 2, 1, weightKg: 1.0f, baseValue: 2500);

            // Place items in backpack
            Assert.That(loadout.Backpack.TryPlace(uninsuredScrap, 0, 0, false, out GridItemInstance scrapInst, isInsured: false), Is.True);
            Assert.That(loadout.Backpack.TryPlace(insuredHarpoon, 2, 0, false, out GridItemInstance harpoonInst, isInsured: true), Is.True);
            Assert.That(loadout.Backpack.TryPlace(slotInsuredMed, 4, 0, false, out GridItemInstance medInst, isInsured: false), Is.True);
            Assert.That(loadout.Backpack.TryPlace(halfSlotItem, 0, 2, false, out GridItemInstance cableInst, isInsured: false), Is.True);

            // Insure slot (4,0) fully covering medkit, and only (0,2) half-covering cable_coil (occupies (0,2) and (1,2))
            Assert.That(loadout.Backpack.SetSlotInsured(4, 0, true), Is.True);
            Assert.That(loadout.Backpack.SetSlotInsured(0, 2, true), Is.True);

            // Place high-value uninsured relic inside 2x1 SecurePouch
            Assert.That(loadout.SecurePouch.TryPlace(pouchRelic, 0, 0, false, out GridItemInstance relicInst, isInsured: false), Is.True);

            Assert.That(loadout.TotalWeightKg, Is.EqualTo(10.5f).Within(0.0001f));
            Assert.That(loadout.TotalBaseValue, Is.EqualTo(3870));

            int loadoutEvents = 0;
            loadout.OnLoadoutChanged += _ => loadoutEvents++;

            // Trigger player death
            IReadOnlyList<GridItemInstance> lost = loadout.OnPlayerDied();

            Assert.That(lost.Count, Is.EqualTo(2));
            Assert.That(lost, Does.Contain(scrapInst));
            Assert.That(lost, Does.Contain(cableInst));

            // Main backpack keeps ONLY item-insured harpoon & fully slot-insured medkit
            Assert.That(loadout.Backpack.ItemCount, Is.EqualTo(2));
            Assert.That(loadout.Backpack.Contains(harpoonInst.InstanceId), Is.True);
            Assert.That(loadout.Backpack.Contains(medInst.InstanceId), Is.True);
            Assert.That(loadout.Backpack.GetItemAt(0, 0), Is.Null);
            Assert.That(loadout.Backpack.GetItemAt(0, 2), Is.Null);
            Assert.That(loadout.Backpack.GetItemAt(2, 0), Is.SameAs(harpoonInst));
            Assert.That(loadout.Backpack.GetItemAt(4, 0), Is.SameAs(medInst));

            // SecurePouch 2x1 remains completely intact
            Assert.That(loadout.SecurePouch.ItemCount, Is.EqualTo(1));
            Assert.That(loadout.SecurePouch.Contains(relicInst.InstanceId), Is.True);

            // Real-time combined totals updated immediately
            Assert.That(loadout.TotalWeightKg, Is.EqualTo(5.0f).Within(0.0001f));
            Assert.That(loadout.TotalBaseValue, Is.EqualTo(3550));
            Assert.That(loadoutEvents, Is.EqualTo(1));

            loadout.Dispose();
        }

        [Test]
        public void Resize_SupportsBackpackUpgradeAndPreventsClippingPlacedItems()
        {
            var loadout = new PlayerInventoryLoadout(backpackWidth: 4, backpackHeight: 3);
            var item = CreateLoot("dive_sensor", 2, 2, weightKg: 2.0f, baseValue: 500);

            Assert.That(loadout.Backpack.TryPlace(item, 2, 1, false, out GridItemInstance inst), Is.True);

            // Shrink below item bounds fails safely
            Assert.That(loadout.TryUpgradeBackpackSize(3, 3), Is.False);
            Assert.That(loadout.Backpack.Width, Is.EqualTo(4));
            Assert.That(loadout.Backpack.GetItemAt(3, 2), Is.SameAs(inst));

            // Upgrade 4x3 -> 6x5 succeeds and preserves existing item
            Assert.That(loadout.TryUpgradeBackpackSize(6, 5), Is.True);
            Assert.That(loadout.Backpack.Width, Is.EqualTo(6));
            Assert.That(loadout.Backpack.Height, Is.EqualTo(5));
            Assert.That(loadout.Backpack.GetItemAt(2, 1), Is.SameAs(inst));
            Assert.That(loadout.Backpack.GetItemAt(3, 2), Is.SameAs(inst));
            Assert.That(loadout.Backpack.FreeCellCount, Is.EqualTo(26));

            // Removing last item resets weight/value to exact zero
            Assert.That(loadout.Backpack.TryRemove(inst.InstanceId, out _), Is.True);
            Assert.That(loadout.TotalWeightKg, Is.EqualTo(0f));
            Assert.That(loadout.TotalBaseValue, Is.EqualTo(0));

            loadout.Dispose();
        }
    }
}
