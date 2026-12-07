using System;
using HadalSalvage.Core.Data;

namespace HadalSalvage.Inventory
{
    /// <summary>
    /// Semantic role of a grid container, used to enforce rules such as secure pouch restrictions.
    /// </summary>
    public enum InventoryContainerKind
    {
        Backpack = 0,
        SecurePouch = 1,
        LootCrate = 2,
        SubmarineStash = 3
    }

    /// <summary>
    /// Coordinate + orientation tuple returned by grid placement searches.
    /// </summary>
    public readonly struct GridPlacement : IEquatable<GridPlacement>
    {
        public int X { get; }
        public int Y { get; }
        public bool IsRotated90 { get; }

        public GridPlacement(int x, int y, bool isRotated90)
        {
            X = x;
            Y = y;
            IsRotated90 = isRotated90;
        }

        public bool Equals(GridPlacement other)
        {
            return X == other.X && Y == other.Y && IsRotated90 == other.IsRotated90;
        }

        public override bool Equals(object obj)
        {
            return obj is GridPlacement other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y, IsRotated90);
        }

        public override string ToString()
        {
            return $"({X}, {Y}, rot90={IsRotated90})";
        }
    }

    /// <summary>
    /// Runtime instance of a <see cref="LootItemData"/> placed inside a <see cref="GridInventoryModel"/>.
    /// </summary>
    public sealed class GridItemInstance
    {
        public Guid InstanceId { get; }
        public LootItemData Data { get; }
        public int X { get; private set; }
        public int Y { get; private set; }
        public bool IsRotated90 { get; private set; }
        public bool IsInsured { get; set; }

        public int OccupiedWidth => IsRotated90 ? Data.Height : Data.Width;
        public int OccupiedHeight => IsRotated90 ? Data.Width : Data.Height;
        public int CellArea => Data.Width * Data.Height;

        public GridItemInstance(LootItemData data, int x, int y, bool isRotated90, bool isInsured = false, Guid? instanceId = null)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            InstanceId = instanceId ?? Guid.NewGuid();
            X = x;
            Y = y;
            IsRotated90 = isRotated90;
            IsInsured = isInsured;
        }

        internal void SetPlacement(int x, int y, bool isRotated90)
        {
            X = x;
            Y = y;
            IsRotated90 = isRotated90;
        }
    }
}
