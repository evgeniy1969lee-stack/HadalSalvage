using System;
using System.Collections.Generic;
using HadalSalvage.Core.Data;

namespace HadalSalvage.Inventory
{
    /// <summary>
    /// Coordinates the player's main Tetris backpack and 2x1 protected secure pouch,
    /// exposing real-time combined weight/value and extraction death-loss resolution.
    /// </summary>
    public sealed class PlayerInventoryLoadout : IDisposable
    {
        public const int DefaultBackpackWidth = 6;
        public const int DefaultBackpackHeight = 4;
        public const int SecurePouchWidth = 2;
        public const int SecurePouchHeight = 1;

        public GridInventoryModel Backpack { get; }
        public GridInventoryModel SecurePouch { get; }

        public float TotalWeightKg => Backpack.TotalWeightKg + SecurePouch.TotalWeightKg;
        public int TotalBaseValue => Backpack.TotalBaseValue + SecurePouch.TotalBaseValue;
        public int TotalItemCount => Backpack.ItemCount + SecurePouch.ItemCount;

        /// <summary>Fired whenever either the Backpack or SecurePouch changes.</summary>
        public event Action<PlayerInventoryLoadout> OnLoadoutChanged;

        public PlayerInventoryLoadout(
            int backpackWidth = DefaultBackpackWidth,
            int backpackHeight = DefaultBackpackHeight,
            int securePouchWidth = SecurePouchWidth,
            int securePouchHeight = SecurePouchHeight)
        {
            Backpack = new GridInventoryModel(backpackWidth, backpackHeight, InventoryContainerKind.Backpack);
            SecurePouch = new GridInventoryModel(securePouchWidth, securePouchHeight, InventoryContainerKind.SecurePouch);

            Backpack.OnGridChanged += HandleSubGridChanged;
            SecurePouch.OnGridChanged += HandleSubGridChanged;
        }

        public bool TryLootFromContainer(GridInventoryModel lootContainer, Guid instanceId, bool preferSecurePouch = false)
        {
            if (lootContainer == null)
            {
                return false;
            }

            if (preferSecurePouch)
            {
                if (lootContainer.TryAutoTransferTo(instanceId, SecurePouch))
                {
                    return true;
                }

                return lootContainer.TryAutoTransferTo(instanceId, Backpack);
            }

            if (lootContainer.TryAutoTransferTo(instanceId, Backpack))
            {
                return true;
            }

            return lootContainer.TryAutoTransferTo(instanceId, SecurePouch);
        }

        public bool TryStoreInSecurePouch(Guid backpackItemId)
        {
            return Backpack.TryAutoTransferTo(backpackItemId, SecurePouch);
        }

        public bool TryMoveFromPouchToBackpack(Guid pouchItemId)
        {
            return SecurePouch.TryAutoTransferTo(pouchItemId, Backpack);
        }

        public bool TryAutoAddItem(LootItemData item, out GridItemInstance placed, bool preferSecurePouch = false, bool isInsured = false)
        {
            placed = null;
            if (preferSecurePouch)
            {
                if (SecurePouch.TryAutoPlace(item, out placed, allowRotation: true, isInsured: isInsured))
                {
                    return true;
                }

                return Backpack.TryAutoPlace(item, out placed, allowRotation: true, isInsured: isInsured);
            }

            if (Backpack.TryAutoPlace(item, out placed, allowRotation: true, isInsured: isInsured))
            {
                return true;
            }

            return SecurePouch.TryAutoPlace(item, out placed, allowRotation: true, isInsured: isInsured);
        }

        public bool SetItemInsured(Guid instanceId, bool insured)
        {
            if (Backpack.TryGetItem(instanceId, out GridItemInstance bpItem))
            {
                if (bpItem.IsInsured != insured)
                {
                    bpItem.IsInsured = insured;
                    OnLoadoutChanged?.Invoke(this);
                }

                return true;
            }

            if (SecurePouch.TryGetItem(instanceId, out GridItemInstance pouchItem))
            {
                if (pouchItem.IsInsured != insured)
                {
                    pouchItem.IsInsured = insured;
                    OnLoadoutChanged?.Invoke(this);
                }

                return true;
            }

            return false;
        }

        public bool TryUpgradeBackpackSize(int newWidth, int newHeight)
        {
            return Backpack.TryResize(newWidth, newHeight);
        }

        /// <summary>
        /// Called on player death: clears all uninsured items from the main backpack while
        /// preserving everything inside the 2x1 SecurePouch and all insured items/slots in the backpack.
        /// Returns the list of lost items for post-run UI reporting.
        /// </summary>
        public IReadOnlyList<GridItemInstance> OnPlayerDied()
        {
            return Backpack.RemoveUninsuredItems();
        }

        public void Dispose()
        {
            Backpack.OnGridChanged -= HandleSubGridChanged;
            SecurePouch.OnGridChanged -= HandleSubGridChanged;
        }

        private void HandleSubGridChanged(GridInventoryModel _)
        {
            OnLoadoutChanged?.Invoke(this);
        }
    }
}
