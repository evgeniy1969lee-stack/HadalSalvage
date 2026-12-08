using System;
using HadalSalvage.Core;
using Hadal.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Окно рюкзака: Tab (геймпад Select) открывает и закрывает. Слева сетка игрока, справа — открытый лут-контейнер
    /// (<see cref="OpenContainer"/>, его зовёт код Dev 1 при взаимодействии с ящиком). Внизу подсказки под текущую схему
    /// ввода (мышь / геймпад), описание предмета под курсором и скорость от веса. Время не останавливается: на глубине
    /// рюкзак роется в реальном времени. Пока окно открыто, игровой ввод выключен, курсор свободен.
    /// </summary>
    public class InventoryScreenUI : MonoBehaviour
    {
        [SerializeField] PlayerInputReader input;
        [SerializeField] float gridGap = 40f;

        static readonly Color Ink = new Color(0.75f, 0.95f, 1f, 0.95f);

        InventoryGridUI playerGrid, lootGrid;
        InventoryDragController drag;
        GameObject window;
        TMP_Text hints, info, speed;
        InputAction toggle, close;
        IInventory playerInv;
        int lastKey = -1;

        public bool IsOpen { get; private set; }
        public static event Action<bool> OpenChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => OpenChanged = null;

        void Awake()
        {
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            toggle = new InputAction("InventoryToggle", InputActionType.Button, "<Keyboard>/tab");
            toggle.AddBinding("<Gamepad>/select");
            InputRebindRegistry.Register(toggle, "Рюкзак");
            close = new InputAction("InventoryClose", InputActionType.Button, "<Keyboard>/escape");
            BuildUI();
        }

        void OnEnable()
        {
            toggle.Enable(); close.Enable();
            PlayerVitalsEvents.OnPlayerDied += Close;
        }

        void OnDisable()
        {
            toggle.Disable(); close.Disable();
            PlayerVitalsEvents.OnPlayerDied -= Close;
            if (IsOpen) Close();
        }

        void OnDestroy()
        {
            InputRebindRegistry.Unregister(toggle);
            toggle?.Dispose(); close?.Dispose();
            if (playerInv != null) playerInv.Changed -= RefreshSpeed;
        }

        // ------------------------------------------------------------------ публичный API

        public void SetPlayerInventory(IInventory inventory)
        {
            if (playerInv != null) playerInv.Changed -= RefreshSpeed;
            playerInv = inventory;
            playerGrid.Bind(inventory, "РЮКЗАК");
            if (inventory != null) inventory.Changed += RefreshSpeed;
            RefreshSpeed();
            Layout();
        }

        /// <summary>Показывает контейнер рядом с рюкзаком (и открывает окно, если оно закрыто).</summary>
        public void OpenContainer(IInventory container, string title)
        {
            if (container == null) return;
            lootGrid.Bind(container, title);
            lootGrid.gameObject.SetActive(true);
            if (!IsOpen) Open(); else Layout();
        }

        public void Open()
        {
            if (IsOpen || playerInv == null) return;
            if (input != null && !input.InputEnabled) return;
            if (LockerHidable.PlayerIsHidden) return;
            IsOpen = true;
            if (input != null) { input.SetInputEnabled(false); input.SetCursorFree(true); }
            window.SetActive(true);
            drag.enabled = true;
            lastKey = -1;
            Layout();
            OpenChanged?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            drag.enabled = false;
            window.SetActive(false);
            lootGrid.gameObject.SetActive(false);
            if (input != null) { input.SetCursorFree(false); input.SetInputEnabled(true); }
            OpenChanged?.Invoke(false);
        }

        // ------------------------------------------------------------------ кадр

        void Update()
        {
            if (toggle.WasPressedThisFrame())
            {
                if (IsOpen) Close(); else Open();
            }
            else if (IsOpen && close.WasPressedThisFrame()) Close();
            if (IsOpen) RefreshHints();
        }

        void RefreshHints()
        {
            InventoryPlacement hover = drag.Hovered;
            int key = (drag.UsingGamepad ? 1 : 0) | (drag.IsDragging ? 2 : 0) | (hover != null ? (hover.GetHashCode() & 0xFFFFF) << 2 : 0);
            if (key == lastKey) return;
            lastKey = key;

            if (drag.UsingGamepad)
                hints.text = drag.IsDragging
                    ? "A — положить     X — повернуть на 90°     B — отмена     Левый стик — курсор"
                    : "A — взять предмет     Левый стик — курсор     Select — закрыть";
            else
                hints.text = drag.IsDragging
                    ? "Отпустить ЛКМ — положить     R — повернуть на 90°     ПКМ — отмена"
                    : "Зажать ЛКМ на предмете и тащить     Tab / Esc — закрыть";

            info.text = hover == null ? string.Empty
                : $"{hover.Item.DisplayName}   {hover.Item.Size.x}×{hover.Item.Size.y}   {hover.Item.Weight:0.0} кг   стоимость {hover.Item.Value}";
        }

        void RefreshSpeed() => speed.text = $"Скорость движения: {PlayerMovementEvents.CurrentMultiplier * 100f:0}%  (чем тяжелее рюкзак, тем медленнее)";

        // ------------------------------------------------------------------ вёрстка

        void Layout()
        {
            if (playerGrid == null || playerGrid.Inventory == null) return;
            bool both = lootGrid.gameObject.activeSelf && lootGrid.Inventory != null;
            Vector2 p = playerGrid.PanelSize, l = both ? lootGrid.PanelSize : Vector2.zero;
            float total = both ? p.x + gridGap + l.x : p.x;
            float top = Mathf.Max(p.y, l.y) * 0.5f + 40f;
            playerGrid.Rect.anchoredPosition = new Vector2(-total * 0.5f, top);
            lootGrid.Rect.anchoredPosition = new Vector2(-total * 0.5f + p.x + gridGap, top);
        }

        void BuildUI()
        {
            var canvasGo = new GameObject("InventoryCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 60;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = InventoryUIKit.Box(canvasGo.transform, "Window", new Color(0f, 0.02f, 0.03f, 0.62f), Vector2.zero, Vector2.zero);
            InventoryUIKit.Stretch(root.rectTransform, 0f);
            window = root.gameObject;

            playerGrid = InventoryGridUI.Create(window.transform, "PlayerGrid");
            lootGrid = InventoryGridUI.Create(window.transform, "LootGrid");
            CenterAnchor(playerGrid.Rect); CenterAnchor(lootGrid.Rect);
            lootGrid.gameObject.SetActive(false);

            speed = BottomText(window.transform, "Speed", 17, 150f, new Color(0.6f, 0.85f, 0.9f, 0.8f));
            info = BottomText(window.transform, "Info", 22, 108f, Ink);
            hints = BottomText(window.transform, "Hints", 20, 56f, new Color(1f, 0.85f, 0.45f, 0.95f));

            var dragLayer = InventoryUIKit.Node(window.transform, "DragLayer");
            InventoryUIKit.Stretch(dragLayer, 0f);
            drag = gameObject.AddComponent<InventoryDragController>();
            drag.Setup(dragLayer, playerGrid, lootGrid);
            drag.enabled = false;
            window.SetActive(false);
        }

        static void CenterAnchor(RectTransform rt) => rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

        static TMP_Text BottomText(Transform parent, string name, int size, float y, Color color)
        {
            var t = InventoryUIKit.Label(parent, name, size, TextAnchor.MiddleCenter, color, Vector2.zero, new Vector2(1500f, 36f));
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, y);
            return t;
        }
    }
}
