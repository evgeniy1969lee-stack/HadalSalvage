// [DEV2-TEMP] Отладочный инвентарь для песочницы: Inventory/ Dev 1 ещё нет. Удалить вместе с Core/IInventory.cs, когда появится настоящий.
using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;

namespace Hadal.UI.Debugging
{
    public class DebugLootItem : ILootItem
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public Sprite Icon => null;
        public Vector2Int Size { get; set; }
        public float Weight { get; set; }
        public int Value { get; set; }
    }

    /// <summary>Простая сетка с проверкой границ и пересечений.</summary>
    public class DebugInventory : IInventory
    {
        readonly List<InventoryPlacement> items = new List<InventoryPlacement>();

        public DebugInventory(Vector2Int size, RectInt protectedArea) { GridSize = size; ProtectedArea = protectedArea; }

        public Vector2Int GridSize { get; }
        public RectInt ProtectedArea { get; }
        public IReadOnlyList<InventoryPlacement> Placements => items;
        public float TotalWeight { get { float w = 0f; foreach (var p in items) w += p.Item.Weight; return w; } }
        public int TotalValue { get { int v = 0; foreach (var p in items) v += p.Item.Value; return v; } }
        public event Action Changed;

        public bool CanPlace(ILootItem item, Vector2Int origin, bool rotated, InventoryPlacement ignore = null)
        {
            var rect = new RectInt(origin, rotated ? new Vector2Int(item.Size.y, item.Size.x) : item.Size);
            if (rect.xMin < 0 || rect.yMin < 0 || rect.xMax > GridSize.x || rect.yMax > GridSize.y) return false;
            foreach (var p in items)
                if (p != ignore && p.Rect.Overlaps(rect)) return false;
            return true;
        }

        public InventoryPlacement Place(ILootItem item, Vector2Int origin, bool rotated)
        {
            if (!CanPlace(item, origin, rotated)) return null;
            var p = new InventoryPlacement { Item = item, Origin = origin, Rotated = rotated };
            items.Add(p);
            Changed?.Invoke();
            return p;
        }

        public bool Remove(InventoryPlacement placement)
        {
            bool ok = items.Remove(placement);
            if (ok) Changed?.Invoke();
            return ok;
        }
    }
}
