using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using UnityEngine;

namespace HadalSalvage.Inventory
{
    /// <summary>
    /// Thin <see cref="ILootItem"/> wrapper around a Dev 1 <see cref="LootItemData"/> asset.
    /// </summary>
    public sealed class LootItemUiAdapter : ILootItem
    {
        public LootItemData Data { get; }

        public LootItemUiAdapter(LootItemData data)
        {
            Data = data != null ? data : throw new ArgumentNullException(nameof(data));
        }

        public string Id => Data.ItemId;
        public string DisplayName => string.IsNullOrEmpty(Data.DisplayNameLocKey) ? Data.ItemId : Data.DisplayNameLocKey;
        public Sprite Icon => Data.Icon;
        public Vector2Int Size => new Vector2Int(Data.Width, Data.Height);
        public float Weight => Data.WeightKg;
        public int Value => Data.BaseValue;
    }

    /// <summary>
    /// Thin adapter exposing Dev 1's <see cref="GridInventoryModel"/> or <see cref="PlayerInventoryLoadout"/>
    /// through Dev 2's <see cref="IInventory"/> UI contract and syncing backpack weight to
    /// <see cref="PlayerMovementEvents.SetSpeedMultiplier"/>.
    /// </summary>
    public sealed class GridInventoryUiAdapter : IInventory, IDisposable
    {
        private readonly struct InstanceBinding
        {
            public readonly GridInventoryModel Grid;
            public readonly Guid InstanceId;

            public InstanceBinding(GridInventoryModel grid, Guid instanceId)
            {
                Grid = grid;
                InstanceId = instanceId;
            }
        }

        private readonly GridInventoryModel _primaryGrid;
        private readonly PlayerInventoryLoadout _loadout;
        private readonly float _maxCarryWeightKg;
        private readonly float _minSpeedMultiplier;
        private readonly bool _publishMovementSpeed;
        private readonly List<InventoryPlacement> _placements = new List<InventoryPlacement>();
        private readonly Dictionary<Guid, InventoryPlacement> _placementsById = new Dictionary<Guid, InventoryPlacement>();
        private readonly Dictionary<InventoryPlacement, InstanceBinding> _bindings =
            new Dictionary<InventoryPlacement, InstanceBinding>();
        private readonly HashSet<Guid> _seenIds = new HashSet<Guid>();

        public GridInventoryUiAdapter(
            GridInventoryModel grid,
            float maxCarryWeightKg = 24f,
            float minSpeedMultiplier = 0.4f,
            bool publishMovementSpeed = false)
        {
            _primaryGrid = grid ?? throw new ArgumentNullException(nameof(grid));
            _maxCarryWeightKg = Mathf.Max(1f, maxCarryWeightKg);
            _minSpeedMultiplier = Mathf.Clamp(minSpeedMultiplier, 0.1f, 1f);
            _publishMovementSpeed = publishMovementSpeed;

            _primaryGrid.OnGridChanged += HandleGridChanged;
            RebuildCache();
            PublishMovementSpeedIfEnabled();
        }

        public GridInventoryUiAdapter(
            PlayerInventoryLoadout loadout,
            float maxCarryWeightKg = 24f,
            float minSpeedMultiplier = 0.4f,
            bool publishMovementSpeed = true)
        {
            _loadout = loadout ?? throw new ArgumentNullException(nameof(loadout));
            _primaryGrid = loadout.Backpack;
            _maxCarryWeightKg = Mathf.Max(1f, maxCarryWeightKg);
            _minSpeedMultiplier = Mathf.Clamp(minSpeedMultiplier, 0.1f, 1f);
            _publishMovementSpeed = publishMovementSpeed;

            _loadout.OnLoadoutChanged += HandleLoadoutChanged;
            RebuildCache();
            PublishMovementSpeedIfEnabled();
        }

        public Vector2Int GridSize => _loadout != null
            ? new Vector2Int(
                Mathf.Max(_loadout.Backpack.Width, _loadout.SecurePouch.Width),
                _loadout.Backpack.Height + _loadout.SecurePouch.Height)
            : new Vector2Int(_primaryGrid.Width, _primaryGrid.Height);

        public RectInt ProtectedArea => _loadout != null
            ? new RectInt(0, _loadout.Backpack.Height, _loadout.SecurePouch.Width, _loadout.SecurePouch.Height)
            : new RectInt(0, 0, 0, 0);

        public IReadOnlyList<InventoryPlacement> Placements => _placements;
        public float TotalWeight => _loadout != null ? _loadout.TotalWeightKg : _primaryGrid.TotalWeightKg;
        public int TotalValue => _loadout != null ? _loadout.TotalBaseValue : _primaryGrid.TotalBaseValue;

        public event Action Changed;

        public bool CanPlace(ILootItem item, Vector2Int origin, bool rotated, InventoryPlacement ignore = null)
        {
            LootItemData data = UnwrapItem(item);
            if (data == null)
            {
                return false;
            }

            if (!ResolveTargetGrid(origin, data, rotated, out GridInventoryModel target, out Vector2Int localOrigin))
            {
                return false;
            }

            Guid? ignoreId = null;
            if (ignore != null && _bindings.TryGetValue(ignore, out InstanceBinding binding) && ReferenceEquals(binding.Grid, target))
            {
                ignoreId = binding.InstanceId;
            }

            return target.CanPlace(data, localOrigin.x, localOrigin.y, rotated, ignoreId);
        }

        public InventoryPlacement Place(ILootItem item, Vector2Int origin, bool rotated)
        {
            LootItemData data = UnwrapItem(item);
            if (data == null)
            {
                return null;
            }

            if (!ResolveTargetGrid(origin, data, rotated, out GridInventoryModel target, out Vector2Int localOrigin))
            {
                return null;
            }

            if (!target.TryPlace(data, localOrigin.x, localOrigin.y, rotated, out GridItemInstance placed))
            {
                return null;
            }

            for (int i = 0; i < _placements.Count; i++)
            {
                InventoryPlacement candidate = _placements[i];
                if (_bindings.TryGetValue(candidate, out InstanceBinding b) &&
                    ReferenceEquals(b.Grid, target) && b.InstanceId == placed.InstanceId)
                {
                    return candidate;
                }
            }

            return null;
        }

        public bool Remove(InventoryPlacement placement)
        {
            if (placement == null || !_bindings.TryGetValue(placement, out InstanceBinding binding))
            {
                return false;
            }

            return binding.Grid.TryRemove(binding.InstanceId, out _);
        }

        public void Dispose()
        {
            if (_loadout != null)
            {
                _loadout.OnLoadoutChanged -= HandleLoadoutChanged;
            }
            else if (_primaryGrid != null)
            {
                _primaryGrid.OnGridChanged -= HandleGridChanged;
            }
        }

        private void HandleLoadoutChanged(PlayerInventoryLoadout _) => OnModelChanged();
        private void HandleGridChanged(GridInventoryModel _) => OnModelChanged();

        private void OnModelChanged()
        {
            RebuildCache();
            PublishMovementSpeedIfEnabled();
            Changed?.Invoke();
        }

        private void PublishMovementSpeedIfEnabled()
        {
            if (!_publishMovementSpeed)
            {
                return;
            }

            float t = Mathf.Clamp01(TotalWeight / _maxCarryWeightKg);
            PlayerMovementEvents.SetSpeedMultiplier(Mathf.Lerp(1f, _minSpeedMultiplier, t));
        }

        private void RebuildCache()
        {
            _placements.Clear();
            _bindings.Clear();
            _seenIds.Clear();

            AppendGrid(_primaryGrid, yOffset: 0);
            if (_loadout != null)
            {
                AppendGrid(_loadout.SecurePouch, yOffset: _loadout.Backpack.Height);
            }

            if (_placementsById.Count > _seenIds.Count)
            {
                var stale = new List<Guid>();
                foreach (Guid id in _placementsById.Keys)
                {
                    if (!_seenIds.Contains(id))
                    {
                        stale.Add(id);
                    }
                }

                for (int i = 0; i < stale.Count; i++)
                {
                    _placementsById.Remove(stale[i]);
                }
            }
        }

        private void AppendGrid(GridInventoryModel grid, int yOffset)
        {
            IReadOnlyList<GridItemInstance> items = grid.Items;
            for (int i = 0; i < items.Count; i++)
            {
                GridItemInstance inst = items[i];
                _seenIds.Add(inst.InstanceId);

                if (!_placementsById.TryGetValue(inst.InstanceId, out InventoryPlacement placement))
                {
                    placement = new InventoryPlacement
                    {
                        Item = new LootItemUiAdapter(inst.Data)
                    };
                    _placementsById[inst.InstanceId] = placement;
                }

                placement.Origin = new Vector2Int(inst.X, inst.Y + yOffset);
                placement.Rotated = inst.IsRotated90;
                _placements.Add(placement);
                _bindings[placement] = new InstanceBinding(grid, inst.InstanceId);
            }
        }

        private bool ResolveTargetGrid(
            Vector2Int origin,
            LootItemData data,
            bool rotated,
            out GridInventoryModel target,
            out Vector2Int localOrigin)
        {
            target = _primaryGrid;
            localOrigin = origin;

            if (_loadout == null)
            {
                return true;
            }

            if (!GridInventoryModel.TryGetEffectiveDimensions(data, rotated, out int effW, out int effH))
            {
                return false;
            }

            int backpackH = _loadout.Backpack.Height;
            if (origin.y >= backpackH)
            {
                target = _loadout.SecurePouch;
                localOrigin = new Vector2Int(origin.x, origin.y - backpackH);
                return true;
            }

            // Prevent items from straddling the boundary between Backpack and SecurePouch rows.
            if (origin.y + effH > backpackH)
            {
                return false;
            }

            return true;
        }

        private static LootItemData UnwrapItem(ILootItem item)
        {
            return item is LootItemUiAdapter adapter ? adapter.Data : null;
        }
    }
}
