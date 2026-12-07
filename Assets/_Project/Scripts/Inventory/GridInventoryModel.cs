using System;
using System.Collections.Generic;
using HadalSalvage.Core.Data;

namespace HadalSalvage.Inventory
{
    /// <summary>
    /// Pure C# mathematical core of a Tetris-style WxH grid inventory (zero MonoBehaviour dependency).
    /// Supports bounds/collision validation, 90-degree rotation, auto-fit search, atomic in-place moves,
    /// transactional cross-container transfers, slot/item insurance, and real-time weight/value tracking.
    /// </summary>
    public sealed class GridInventoryModel
    {
        private GridItemInstance[,] _cells;
        private readonly List<GridItemInstance> _items = new List<GridItemInstance>();
        private readonly Dictionary<Guid, GridItemInstance> _itemsById = new Dictionary<Guid, GridItemInstance>();
        private readonly HashSet<long> _insuredSlotKeys = new HashSet<long>();

        public int Width { get; private set; }
        public int Height { get; private set; }
        public InventoryContainerKind ContainerKind { get; }

        public IReadOnlyList<GridItemInstance> Items => _items;
        public int ItemCount => _items.Count;
        public int TotalCellCount => Width * Height;
        public int OccupiedCellCount { get; private set; }
        public int FreeCellCount => TotalCellCount - OccupiedCellCount;
        public float TotalWeightKg { get; private set; }
        public int TotalBaseValue { get; private set; }

        /// <summary>Fired whenever grid contents, placements, dimensions, or insurance state change.</summary>
        public event Action<GridInventoryModel> OnGridChanged;

        public GridInventoryModel(int width, int height, InventoryContainerKind containerKind = InventoryContainerKind.Backpack)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Grid width must be >= 1.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Grid height must be >= 1.");
            }

            Width = width;
            Height = height;
            ContainerKind = containerKind;
            _cells = new GridItemInstance[width, height];
        }

        public bool IsCellInBounds(int x, int y)
        {
            return x >= 0 && y >= 0 && x < Width && y < Height;
        }

        public GridItemInstance GetItemAt(int x, int y)
        {
            return IsCellInBounds(x, y) ? _cells[x, y] : null;
        }

        public bool TryGetItem(Guid instanceId, out GridItemInstance instance)
        {
            return _itemsById.TryGetValue(instanceId, out instance);
        }

        public bool Contains(Guid instanceId)
        {
            return _itemsById.ContainsKey(instanceId);
        }

        public bool CanAcceptItem(LootItemData item)
        {
            if (item == null)
            {
                return false;
            }

            if (ContainerKind == InventoryContainerKind.SecurePouch && !item.AllowedInSecurePouch)
            {
                return false;
            }

            return true;
        }

        public static bool TryGetEffectiveDimensions(LootItemData item, bool isRotated90, out int effWidth, out int effHeight)
        {
            effWidth = 0;
            effHeight = 0;

            if (item == null)
            {
                return false;
            }

            if (isRotated90 && !item.CanRotate)
            {
                return false;
            }

            effWidth = isRotated90 ? item.Height : item.Width;
            effHeight = isRotated90 ? item.Width : item.Height;
            return effWidth > 0 && effHeight > 0;
        }

        public bool CanPlace(LootItemData item, int x, int y, bool isRotated90, Guid? ignoreInstanceId = null)
        {
            if (!CanAcceptItem(item))
            {
                return false;
            }

            if (!TryGetEffectiveDimensions(item, isRotated90, out int effW, out int effH))
            {
                return false;
            }

            if (x < 0 || y < 0 || x + effW > Width || y + effH > Height)
            {
                return false;
            }

            for (int cy = y; cy < y + effH; cy++)
            {
                for (int cx = x; cx < x + effW; cx++)
                {
                    GridItemInstance occupant = _cells[cx, cy];
                    if (occupant != null && (!ignoreInstanceId.HasValue || occupant.InstanceId != ignoreInstanceId.Value))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool TryFindFirstFit(LootItemData item, out GridPlacement placement, bool allowRotation = true, Guid? ignoreInstanceId = null)
        {
            placement = default;

            if (!CanAcceptItem(item))
            {
                return false;
            }

            // First pass: prefer natural unrotated orientation across top-left row-major order.
            if (TryScanForOrientation(item, false, ignoreInstanceId, out placement))
            {
                return true;
            }

            // Second pass: if rotation is allowed and changes footprint, scan 90-degree rotated orientation.
            if (allowRotation && item.CanRotate && item.Width != item.Height)
            {
                if (TryScanForOrientation(item, true, ignoreInstanceId, out placement))
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryPlace(LootItemData item, int x, int y, bool isRotated90, out GridItemInstance placed, bool isInsured = false)
        {
            placed = null;
            if (!CanPlace(item, x, y, isRotated90))
            {
                return false;
            }

            var instance = new GridItemInstance(item, x, y, isRotated90, isInsured);
            InsertVerified(instance);
            placed = instance;
            NotifyChanged();
            return true;
        }

        public bool TryAutoPlace(LootItemData item, out GridItemInstance placed, bool allowRotation = true, bool isInsured = false)
        {
            placed = null;
            if (!TryFindFirstFit(item, out GridPlacement fit, allowRotation))
            {
                return false;
            }

            return TryPlace(item, fit.X, fit.Y, fit.IsRotated90, out placed, isInsured);
        }

        public bool TryPlaceExisting(GridItemInstance existing, int x, int y, bool isRotated90)
        {
            if (existing == null || _itemsById.ContainsKey(existing.InstanceId))
            {
                return false;
            }

            if (!CanPlace(existing.Data, x, y, isRotated90))
            {
                return false;
            }

            existing.SetPlacement(x, y, isRotated90);
            InsertVerified(existing);
            NotifyChanged();
            return true;
        }

        public bool TryAutoPlaceExisting(GridItemInstance existing, bool allowRotation = true)
        {
            if (existing == null || _itemsById.ContainsKey(existing.InstanceId))
            {
                return false;
            }

            if (!TryFindFirstFit(existing.Data, out GridPlacement fit, allowRotation))
            {
                return false;
            }

            return TryPlaceExisting(existing, fit.X, fit.Y, fit.IsRotated90);
        }

        public bool TryMoveOrRotate(Guid instanceId, int newX, int newY, bool newIsRotated90)
        {
            if (!_itemsById.TryGetValue(instanceId, out GridItemInstance instance))
            {
                return false;
            }

            if (instance.X == newX && instance.Y == newY && instance.IsRotated90 == newIsRotated90)
            {
                return true;
            }

            if (!CanPlace(instance.Data, newX, newY, newIsRotated90, ignoreInstanceId: instanceId))
            {
                return false;
            }

            ClearCellsFor(instance);
            instance.SetPlacement(newX, newY, newIsRotated90);
            FillCellsFor(instance);
            NotifyChanged();
            return true;
        }

        public bool TryRemove(Guid instanceId, out GridItemInstance removed)
        {
            if (!_itemsById.TryGetValue(instanceId, out removed))
            {
                return false;
            }

            RemoveInternal(removed);
            NotifyChanged();
            return true;
        }

        /// <summary>
        /// Transactionally moves an item to a specific position in <paramref name="target"/>.
        /// If placement in <paramref name="target"/> fails, neither container is mutated and no events fire.
        /// </summary>
        public bool TryTransferTo(Guid instanceId, GridInventoryModel target, int targetX, int targetY, bool targetRotated90)
        {
            if (target == null || !_itemsById.TryGetValue(instanceId, out GridItemInstance instance))
            {
                return false;
            }

            if (ReferenceEquals(this, target))
            {
                return TryMoveOrRotate(instanceId, targetX, targetY, targetRotated90);
            }

            if (!target.CanPlace(instance.Data, targetX, targetY, targetRotated90))
            {
                return false;
            }

            RemoveInternal(instance);
            instance.SetPlacement(targetX, targetY, targetRotated90);
            target.InsertVerified(instance);

            NotifyChanged();
            target.NotifyChanged();
            return true;
        }

        /// <summary>
        /// Transactionally moves an item into the first available slot of <paramref name="target"/>.
        /// If <paramref name="target"/> has no free space (or rejects the item), both containers stay untouched.
        /// </summary>
        public bool TryAutoTransferTo(Guid instanceId, GridInventoryModel target, bool allowRotation = true)
        {
            if (target == null || !_itemsById.TryGetValue(instanceId, out GridItemInstance instance))
            {
                return false;
            }

            if (ReferenceEquals(this, target))
            {
                return true;
            }

            if (!target.TryFindFirstFit(instance.Data, out GridPlacement fit, allowRotation))
            {
                return false;
            }

            return TryTransferTo(instanceId, target, fit.X, fit.Y, fit.IsRotated90);
        }

        public bool SetSlotInsured(int x, int y, bool insured)
        {
            if (!IsCellInBounds(x, y))
            {
                return false;
            }

            long key = PackCoord(x, y);
            bool changed = insured ? _insuredSlotKeys.Add(key) : _insuredSlotKeys.Remove(key);
            if (changed)
            {
                NotifyChanged();
            }

            return true;
        }

        public bool IsSlotInsured(int x, int y)
        {
            return IsCellInBounds(x, y) && _insuredSlotKeys.Contains(PackCoord(x, y));
        }

        public bool IsItemProtectedByInsurance(GridItemInstance instance)
        {
            if (instance == null)
            {
                return false;
            }

            if (instance.IsInsured)
            {
                return true;
            }

            // An item is also protected if every cell it occupies lies inside insured slots.
            int endX = instance.X + instance.OccupiedWidth;
            int endY = instance.Y + instance.OccupiedHeight;
            for (int cy = instance.Y; cy < endY; cy++)
            {
                for (int cx = instance.X; cx < endX; cx++)
                {
                    if (!_insuredSlotKeys.Contains(PackCoord(cx, cy)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Removes all items not protected by item insurance or insured slots. Returns removed items.
        /// </summary>
        public List<GridItemInstance> RemoveUninsuredItems()
        {
            var removed = new List<GridItemInstance>();
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                GridItemInstance item = _items[i];
                if (!IsItemProtectedByInsurance(item))
                {
                    RemoveInternal(item);
                    removed.Add(item);
                }
            }

            if (removed.Count > 0)
            {
                NotifyChanged();
            }

            return removed;
        }

        public void Clear()
        {
            if (_items.Count == 0)
            {
                return;
            }

            Array.Clear(_cells, 0, _cells.Length);
            _items.Clear();
            _itemsById.Clear();
            RecalculateAggregates();
            NotifyChanged();
        }

        /// <summary>
        /// Resizes the grid (e.g. backpack upgrade) if every currently placed item stays in bounds.
        /// </summary>
        public bool TryResize(int newWidth, int newHeight)
        {
            if (newWidth <= 0 || newHeight <= 0)
            {
                return false;
            }

            if (newWidth == Width && newHeight == Height)
            {
                return true;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                GridItemInstance item = _items[i];
                if (item.X + item.OccupiedWidth > newWidth || item.Y + item.OccupiedHeight > newHeight)
                {
                    return false;
                }
            }

            var newCells = new GridItemInstance[newWidth, newHeight];
            for (int i = 0; i < _items.Count; i++)
            {
                GridItemInstance item = _items[i];
                int endX = item.X + item.OccupiedWidth;
                int endY = item.Y + item.OccupiedHeight;
                for (int cy = item.Y; cy < endY; cy++)
                {
                    for (int cx = item.X; cx < endX; cx++)
                    {
                        newCells[cx, cy] = item;
                    }
                }
            }

            Width = newWidth;
            Height = newHeight;
            _cells = newCells;
            PruneOutOfBoundsInsuredSlots();
            NotifyChanged();
            return true;
        }

        private bool TryScanForOrientation(LootItemData item, bool isRotated90, Guid? ignoreInstanceId, out GridPlacement placement)
        {
            placement = default;
            if (!TryGetEffectiveDimensions(item, isRotated90, out int effW, out int effH))
            {
                return false;
            }

            int maxX = Width - effW;
            int maxY = Height - effH;
            if (maxX < 0 || maxY < 0)
            {
                return false;
            }

            for (int y = 0; y <= maxY; y++)
            {
                for (int x = 0; x <= maxX; x++)
                {
                    if (CanPlace(item, x, y, isRotated90, ignoreInstanceId))
                    {
                        placement = new GridPlacement(x, y, isRotated90);
                        return true;
                    }
                }
            }

            return false;
        }

        private void InsertVerified(GridItemInstance instance)
        {
            _items.Add(instance);
            _itemsById.Add(instance.InstanceId, instance);
            FillCellsFor(instance);
            RecalculateAggregates();
        }

        private void RemoveInternal(GridItemInstance instance)
        {
            ClearCellsFor(instance);
            _itemsById.Remove(instance.InstanceId);
            _items.Remove(instance);
            RecalculateAggregates();
        }

        private void FillCellsFor(GridItemInstance instance)
        {
            int endX = instance.X + instance.OccupiedWidth;
            int endY = instance.Y + instance.OccupiedHeight;
            for (int cy = instance.Y; cy < endY; cy++)
            {
                for (int cx = instance.X; cx < endX; cx++)
                {
                    _cells[cx, cy] = instance;
                }
            }
        }

        private void ClearCellsFor(GridItemInstance instance)
        {
            int endX = instance.X + instance.OccupiedWidth;
            int endY = instance.Y + instance.OccupiedHeight;
            for (int cy = instance.Y; cy < endY; cy++)
            {
                for (int cx = instance.X; cx < endX; cx++)
                {
                    if (ReferenceEquals(_cells[cx, cy], instance))
                    {
                        _cells[cx, cy] = null;
                    }
                }
            }
        }

        private void RecalculateAggregates()
        {
            float weight = 0f;
            int value = 0;
            int cells = 0;

            for (int i = 0; i < _items.Count; i++)
            {
                GridItemInstance item = _items[i];
                weight += item.Data.WeightKg;
                value += item.Data.BaseValue;
                cells += item.CellArea;
            }

            TotalWeightKg = weight;
            TotalBaseValue = value;
            OccupiedCellCount = cells;
        }

        private void PruneOutOfBoundsInsuredSlots()
        {
            if (_insuredSlotKeys.Count == 0)
            {
                return;
            }

            var toRemove = new List<long>();
            foreach (long key in _insuredSlotKeys)
            {
                int x = (int)(key >> 32);
                int y = (int)(key & 0xFFFFFFFFL);
                if (!IsCellInBounds(x, y))
                {
                    toRemove.Add(key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                _insuredSlotKeys.Remove(toRemove[i]);
            }
        }

        private void NotifyChanged()
        {
            OnGridChanged?.Invoke(this);
        }

        private static long PackCoord(int x, int y)
        {
            return ((long)x << 32) | (uint)y;
        }
    }
}
