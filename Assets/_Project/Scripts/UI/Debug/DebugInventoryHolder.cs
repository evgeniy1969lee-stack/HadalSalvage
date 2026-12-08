// [DEV2-TEMP] Отладка песочницы: Inventory/ Dev 1 ещё нет. Удалить вместе с DebugInventory.cs и Core/IInventory.cs.
using HadalSalvage.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.UI.Debugging
{
    /// <summary>
    /// Подставляет в <see cref="InventoryScreenUI"/> рюкзак 10×6 с подсумком 2×1 и набором предметов; F8 открывает тестовый
    /// ящик рядом. Вес пересчитывается в множитель скорости (<see cref="PlayerMovementEvents"/>), как это будет делать Dev 1.
    /// </summary>
    public class DebugInventoryHolder : MonoBehaviour
    {
        [SerializeField] float maxWeight = 24f;

        DebugInventory backpack, crate;
        InventoryScreenUI screen;

        static DebugLootItem Item(string id, string name, int w, int h, float kg, int value) =>
            new DebugLootItem { Id = id, DisplayName = name, Size = new Vector2Int(w, h), Weight = kg, Value = value };

        void Start()
        {
            screen = FindFirstObjectByType<InventoryScreenUI>();
            backpack = new DebugInventory(new Vector2Int(10, 6), new RectInt(0, 5, 2, 1));
            crate = new DebugInventory(new Vector2Int(6, 4), new RectInt(0, 0, 0, 0));

            backpack.Place(Item("coil", "Кабельная бухта", 3, 1, 1.2f, 60), new Vector2Int(0, 0), false);
            backpack.Place(Item("tank", "Баллон", 1, 2, 2.5f, 120), new Vector2Int(4, 0), false);
            backpack.Place(Item("medal", "Медальон", 1, 1, 0.2f, 150), new Vector2Int(0, 5), false);

            crate.Place(Item("core", "Сердечник реактора", 2, 2, 6f, 400), new Vector2Int(0, 0), false);
            crate.Place(Item("box", "Чёрный ящик", 2, 1, 1.5f, 300), new Vector2Int(3, 0), false);
            crate.Place(Item("cell", "Аккумулятор", 1, 1, 0.8f, 40), new Vector2Int(5, 3), false);
            crate.Place(Item("pipe", "Труба", 1, 3, 3f, 90), new Vector2Int(5, 0), false);

            backpack.Changed += UpdateSpeed;
            UpdateSpeed();
            if (screen != null) screen.SetPlayerInventory(backpack);
        }

        void OnDestroy()
        {
            if (backpack != null) backpack.Changed -= UpdateSpeed;
            PlayerMovementEvents.SetSpeedMultiplier(1f);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame && screen != null && !screen.IsOpen) screen.OpenContainer(crate, "ЯЩИК С ГРУЗОМ");
        }

        void UpdateSpeed() =>
            PlayerMovementEvents.SetSpeedMultiplier(Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(backpack.TotalWeight / maxWeight)));
    }
}
