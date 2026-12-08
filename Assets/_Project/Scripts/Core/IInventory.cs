// [DEV2-TEMP] Временная заглушка контракта инвентаря: Assets/_Project/Scripts/Inventory/ и LootItemData от Dev 1 пока нет в проекте.
// Dev 1: LootItemData (ScriptableObject) реализует ILootItem, твой рюкзак и лут-контейнеры реализуют IInventory
// (или напиши тонкий адаптер). UI (Hadal.UI.InventoryGridUI) знает только эти типы. После замены файл можно удалить.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalSalvage.Core
{
    /// <summary>Предмет, который можно положить в сетку рюкзака.</summary>
    public interface ILootItem
    {
        string Id { get; }
        string DisplayName { get; }
        Sprite Icon { get; }
        /// <summary>Размер в клетках без поворота (x = ширина, y = высота).</summary>
        Vector2Int Size { get; }
        /// <summary>Вес, кг.</summary>
        float Weight { get; }
        /// <summary>Стоимость при продаже.</summary>
        int Value { get; }
    }

    /// <summary>Предмет, лежащий в сетке: левая верхняя клетка и поворот на 90°.</summary>
    public sealed class InventoryPlacement
    {
        public ILootItem Item;
        public Vector2Int Origin;
        public bool Rotated;

        public Vector2Int Footprint => Rotated ? new Vector2Int(Item.Size.y, Item.Size.x) : Item.Size;
        public RectInt Rect => new RectInt(Origin, Footprint);
    }

    /// <summary>Сетка W×H: рюкзак игрока или открытый лут-контейнер.</summary>
    public interface IInventory
    {
        Vector2Int GridSize { get; }
        /// <summary>Защищённый подсумок (сохраняется при гибели), например 2×1. Нулевая ширина или высота = нет.</summary>
        RectInt ProtectedArea { get; }
        IReadOnlyList<InventoryPlacement> Placements { get; }
        float TotalWeight { get; }
        int TotalValue { get; }

        /// <summary>Любое изменение содержимого (положили, убрали, повернули).</summary>
        event Action Changed;

        /// <summary>Влезает ли предмет; <paramref name="ignore"/> — размещение, которое при проверке считается убранным.</summary>
        bool CanPlace(ILootItem item, Vector2Int origin, bool rotated, InventoryPlacement ignore = null);

        /// <summary>Кладёт предмет; null, если не влез.</summary>
        InventoryPlacement Place(ILootItem item, Vector2Int origin, bool rotated);

        bool Remove(InventoryPlacement placement);
    }
}
