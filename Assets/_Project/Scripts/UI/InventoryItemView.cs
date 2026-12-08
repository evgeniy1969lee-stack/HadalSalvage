using Hadal.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hadal.UI
{
    public enum ItemViewState { Normal, Dimmed, Ghost }

    /// <summary>
    /// Картинка одного предмета в сетке: рамка, фон, иконка (повёрнутая на 90° по часовой, если предмет повёрнут) и подпись.
    /// Сама ничего не читает и не двигает: ввод и логику перетаскивания ведёт <see cref="InventoryDragController"/>.
    /// </summary>
    public class InventoryItemView : MonoBehaviour
    {
        static readonly Color Edge = new Color(0.45f, 0.85f, 0.9f, 0.9f);

        RectTransform rt, iconRt;
        Image fill, icon;
        TMP_Text label;
        CanvasGroup group;

        /// <summary>Какое размещение рисует этот вид (для поиска под курсором и подсветки).</summary>
        public InventoryPlacement Placement { get; set; }
        public RectTransform Rect => rt;

        public static InventoryItemView Create(Transform parent)
        {
            var node = InventoryUIKit.Node(parent, "Item");
            var view = node.gameObject.AddComponent<InventoryItemView>();
            view.Build(node);
            return view;
        }

        void Build(RectTransform node)
        {
            rt = node;
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;

            var border = gameObject.AddComponent<Image>();
            border.color = Edge; border.raycastTarget = false;

            fill = InventoryUIKit.Box(rt, "Fill", Color.gray, Vector2.zero, Vector2.zero);
            InventoryUIKit.Stretch(fill.rectTransform, 2f);

            var iconNode = InventoryUIKit.Node(rt, "Icon");
            iconRt = iconNode;
            iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = Vector2.zero;
            icon = iconNode.gameObject.AddComponent<Image>();
            icon.raycastTarget = false; icon.preserveAspect = true;

            label = InventoryUIKit.Label(rt, "Label", 13, TextAnchor.LowerLeft, Color.white, Vector2.zero, Vector2.zero);
            InventoryUIKit.Stretch(label.rectTransform, 4f);
            label.enableAutoSizing = true; label.fontSizeMin = 8; label.fontSizeMax = 14;
            // Тёмная подложка букв средствами TMP (Outline-компонент uGUI на TMP не работает).
            label.outlineWidth = 0.25f; label.outlineColor = new Color32(0, 0, 0, 230);
        }

        /// <summary>Подгоняет размер и содержимое под предмет; <paramref name="step"/> = клетка + зазор.</summary>
        public void Show(ILootItem item, bool rotated, float step, float spacing)
        {
            Vector2Int fp = rotated ? new Vector2Int(item.Size.y, item.Size.x) : item.Size;
            rt.sizeDelta = new Vector2(fp.x * step - spacing, fp.y * step - spacing);

            // Иконка рисуется в неповёрнутой рамке и поворачивается целиком: так картинка не плющится.
            iconRt.sizeDelta = new Vector2(item.Size.x * step - spacing - 8f, item.Size.y * step - spacing - 8f);
            iconRt.localRotation = Quaternion.Euler(0f, 0f, rotated ? -90f : 0f);
            icon.sprite = item.Icon;
            icon.enabled = item.Icon != null;

            fill.color = Color.HSVToRGB(Hue(item.Id), 0.38f, 0.30f);
            label.text = item.DisplayName;
        }

        public void PlaceAt(Vector2Int origin, float step) => rt.anchoredPosition = new Vector2(origin.x * step, -origin.y * step);

        public void SetState(ItemViewState state)
        {
            group.alpha = state == ItemViewState.Dimmed ? 0.25f : state == ItemViewState.Ghost ? 0.85f : 1f;
        }

        // Стабильный оттенок по Id, чтобы предметы без иконки различались цветом.
        static float Hue(string id)
        {
            uint h = 2166136261u;
            if (!string.IsNullOrEmpty(id)) foreach (char c in id) h = (h ^ c) * 16777619u;
            return (h % 360u) / 360f;
        }
    }
}
