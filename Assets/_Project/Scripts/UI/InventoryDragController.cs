using System.Collections.Generic;
using HadalSalvage.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Drag &amp; Drop между сетками. Указатель — мышь или виртуальный курсор геймпада (левый стик), схема переключается сама.
    /// Мышь: зажать ЛКМ на предмете, тащить, отпустить. Геймпад: A — взять, A — положить. R / X — повернуть на 90° в полёте,
    /// ПКМ / B — отмена. Предмет остаётся в исходной сетке, пока не будет принят целевой: при неудаче ничего не меняется.
    /// </summary>
    public class InventoryDragController : MonoBehaviour
    {
        [SerializeField] float cursorSpeed = 900f;

        readonly List<InventoryGridUI> grids = new List<InventoryGridUI>(2);
        RectTransform layer;
        Image cursor;
        InputAction pick, rotate, cancel, stick;

        InventoryItemView ghost;
        InventoryGridUI sourceGrid;
        InventoryPlacement dragged;
        bool rotated, dragByMouse, padMode;
        Vector2 pointer, virtualPos;

        public bool IsDragging => dragged != null;
        public bool UsingGamepad => padMode;
        public InventoryPlacement Hovered { get; private set; }

        public void Setup(RectTransform dragLayer, params InventoryGridUI[] gridsToUse)
        {
            layer = dragLayer;
            grids.Clear(); grids.AddRange(gridsToUse);
            cursor = InventoryUIKit.Box(layer, "PadCursor", new Color(1f, 1f, 1f, 0.9f), Vector2.zero, new Vector2(14f, 14f));
            cursor.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            cursor.enabled = false;
        }

        void Awake()
        {
            pick = new InputAction("InvPick", InputActionType.Button, "<Mouse>/leftButton");
            pick.AddBinding("<Gamepad>/buttonSouth");
            rotate = new InputAction("InvRotate", InputActionType.Button, "<Keyboard>/r");
            rotate.AddBinding("<Gamepad>/buttonWest");
            cancel = new InputAction("InvCancel", InputActionType.Button, "<Mouse>/rightButton");
            cancel.AddBinding("<Gamepad>/buttonEast");
            stick = new InputAction("InvCursor", InputActionType.Value, "<Gamepad>/leftStick");
        }

        void OnEnable()
        {
            pick.Enable(); rotate.Enable(); cancel.Enable(); stick.Enable();
            var mouse = Mouse.current;
            if (mouse != null) { pointer = virtualPos = mouse.position.ReadValue(); }
        }

        void OnDisable()
        {
            pick.Disable(); rotate.Disable(); cancel.Disable(); stick.Disable();
            if (dragged != null) EndDrag();
            if (cursor != null) cursor.enabled = false;
            Hovered = null;
        }

        void OnDestroy()
        {
            pick?.Dispose(); rotate?.Dispose(); cancel?.Dispose(); stick?.Dispose();
        }

        void Update()
        {
            UpdatePointer();
            if (dragged == null) Hover();
            else Drag();
        }

        void UpdatePointer()
        {
            var mouse = Mouse.current;
            Vector2 st = stick.ReadValue<Vector2>();
            if (mouse != null && mouse.delta.ReadValue().sqrMagnitude > 0.25f) padMode = false;
            else if (st.sqrMagnitude > 0.09f || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame))
            {
                if (!padMode && mouse != null) virtualPos = mouse.position.ReadValue();
                padMode = true;
            }

            if (padMode)
            {
                virtualPos += st * (cursorSpeed * Time.unscaledDeltaTime);
                virtualPos = new Vector2(Mathf.Clamp(virtualPos.x, 0f, Screen.width), Mathf.Clamp(virtualPos.y, 0f, Screen.height));
                pointer = virtualPos;
            }
            else if (mouse != null) pointer = mouse.position.ReadValue();

            cursor.enabled = padMode;
            if (padMode) cursor.rectTransform.position = pointer;
        }

        InventoryGridUI GridAt(Vector2 screen)
        {
            foreach (var g in grids) if (g.Inventory != null && g.ContainsScreenPoint(screen)) return g;
            return null;
        }

        void Hover()
        {
            InventoryGridUI g = GridAt(pointer);
            Hovered = g != null ? g.PlacementAt(pointer) : null;
            if (Hovered != null && pick.WasPressedThisFrame()) BeginDrag(g, Hovered);
        }

        void BeginDrag(InventoryGridUI grid, InventoryPlacement placement)
        {
            sourceGrid = grid; dragged = placement; rotated = placement.Rotated; dragByMouse = !padMode;
            grid.SetDimmed(placement);
            ghost = InventoryItemView.Create(layer);
            ghost.Rect.pivot = new Vector2(0.5f, 0.5f);
            ghost.Show(placement.Item, rotated, grid.Step, grid.Spacing);
            ghost.SetState(ItemViewState.Ghost);
            ghost.transform.SetAsFirstSibling();
        }

        void Drag()
        {
            if (cancel.WasPressedThisFrame()) { EndDrag(); return; }

            ILootItem item = dragged.Item;
            if (rotate.WasPressedThisFrame() && item.Size.x != item.Size.y)
            {
                rotated = !rotated;
                ghost.Show(item, rotated, sourceGrid.Step, sourceGrid.Spacing);
            }
            ghost.Rect.position = pointer;

            Vector2Int fp = rotated ? new Vector2Int(item.Size.y, item.Size.x) : item.Size;
            InventoryGridUI target = GridAt(pointer);
            foreach (var g in grids) if (g != target && g.Inventory != null) g.ClearPreview();

            Vector2Int origin = default;
            bool fits = false;
            if (target != null)
            {
                origin = target.OriginFor(pointer, fp);
                fits = target.Inventory.CanPlace(item, origin, rotated, target == sourceGrid ? dragged : null);
                target.ShowPreview(origin, fp, fits);
            }

            bool drop = dragByMouse ? pick.WasReleasedThisFrame() : pick.WasPressedThisFrame();
            if (!drop) return;
            if (target != null && fits) Commit(target, origin);
            EndDrag();
        }

        void Commit(InventoryGridUI target, Vector2Int origin)
        {
            var from = sourceGrid.Inventory;
            if (target == sourceGrid && origin == dragged.Origin && rotated == dragged.Rotated) return;
            ILootItem item = dragged.Item;
            Vector2Int oldOrigin = dragged.Origin;
            bool oldRotated = dragged.Rotated;
            from.Remove(dragged);
            if (target.Inventory.Place(item, origin, rotated) == null) from.Place(item, oldOrigin, oldRotated);   // откат
        }

        void EndDrag()
        {
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
            foreach (var g in grids) if (g.Inventory != null) g.ClearPreview();
            if (sourceGrid != null) sourceGrid.SetDimmed(null);
            dragged = null; sourceGrid = null;
        }
    }
}
