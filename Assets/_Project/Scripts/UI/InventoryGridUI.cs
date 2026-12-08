using System.Collections.Generic;
using HadalSalvage.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Одна сетка W×H (рюкзак или открытый контейнер): панель с заголовком, клетки, виды предметов, золотая рамка защищённого
    /// подсумка, подсветка превью (зелёный — влезает, красный — занято или за краем) и сводка «вес / стоимость».
    /// Строится из кода; превращает экранную точку в клетку, перетаскиванием управляет <see cref="InventoryDragController"/>.
    /// </summary>
    public class InventoryGridUI : MonoBehaviour
    {
        const float Pad = 10f, HeaderH = 34f, FooterH = 30f, EdgeThickness = 3f;

        static readonly Color PanelColor = new Color(0.03f, 0.07f, 0.09f, 0.92f);
        static readonly Color CellNormal = new Color(0.12f, 0.22f, 0.26f, 0.85f);
        static readonly Color CellPouch = new Color(0.30f, 0.26f, 0.12f, 0.9f);
        static readonly Color PreviewOk = new Color(0.20f, 0.95f, 0.45f, 0.75f);
        static readonly Color PreviewBad = new Color(1f, 0.22f, 0.22f, 0.75f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.25f, 1f);
        static readonly Color Ink = new Color(0.75f, 0.95f, 1f, 0.95f);

        [SerializeField] float cellSize = 64f;
        [SerializeField] float spacing = 3f;

        RectTransform panel, gridRect;
        TMP_Text title, pouchCaption, footer;
        Image[] cells = System.Array.Empty<Image>();
        readonly List<GameObject> pouchEdges = new List<GameObject>(4);
        readonly List<InventoryItemView> views = new List<InventoryItemView>();
        readonly List<int> previewed = new List<int>();
        IInventory inv;
        InventoryPlacement dimmed;

        public IInventory Inventory => inv;
        public RectTransform Rect => panel;
        public float Step => cellSize + spacing;
        public float Spacing => spacing;
        public Vector2 PanelSize => panel.sizeDelta;

        public static InventoryGridUI Create(Transform parent, string name)
        {
            var node = InventoryUIKit.Node(parent, name);
            var grid = node.gameObject.AddComponent<InventoryGridUI>();
            grid.BuildFrame(node);
            return grid;
        }

        void BuildFrame(RectTransform node)
        {
            panel = node;
            node.gameObject.AddComponent<Image>().color = PanelColor;
            node.GetComponent<Image>().raycastTarget = false;
            gridRect = InventoryUIKit.Node(panel, "Grid");
            title = InventoryUIKit.Label(panel, "Title", 20, TextAnchor.MiddleLeft, Ink, new Vector2(Pad, -Pad), new Vector2(240f, HeaderH));
            pouchCaption = InventoryUIKit.Label(panel, "PouchCaption", 13, TextAnchor.MiddleRight, Gold, Vector2.zero, new Vector2(10f, HeaderH));
            footer = InventoryUIKit.Label(panel, "Footer", 18, TextAnchor.MiddleLeft, Ink, Vector2.zero, new Vector2(10f, FooterH));
        }

        public void Bind(IInventory inventory, string titleText)
        {
            if (inv != null) inv.Changed -= Rebuild;
            inv = inventory;
            dimmed = null;
            title.text = titleText;
            BuildCells();
            if (inv != null) inv.Changed += Rebuild;
            Rebuild();
        }

        void OnDestroy()
        {
            if (inv != null) inv.Changed -= Rebuild;
        }

        // ------------------------------------------------------------------ геометрия

        void BuildCells()
        {
            foreach (var c in cells) if (c != null) Destroy(c.gameObject);
            foreach (var e in pouchEdges) Destroy(e);
            pouchEdges.Clear();
            previewed.Clear();
            if (inv == null) { cells = System.Array.Empty<Image>(); return; }

            Vector2Int size = inv.GridSize;
            float step = Step;
            float gw = size.x * step - spacing, gh = size.y * step - spacing;
            panel.sizeDelta = new Vector2(gw + Pad * 2f, gh + HeaderH + FooterH + Pad * 2f);
            gridRect.anchoredPosition = new Vector2(Pad, -(Pad + HeaderH));
            gridRect.sizeDelta = new Vector2(gw, gh);
            title.rectTransform.sizeDelta = new Vector2(Mathf.Min(240f, gw), HeaderH);
            pouchCaption.rectTransform.anchoredPosition = new Vector2(Pad, -Pad);
            pouchCaption.rectTransform.sizeDelta = new Vector2(gw, HeaderH);
            footer.rectTransform.anchoredPosition = new Vector2(Pad, -(Pad + HeaderH + gh + 2f));
            footer.rectTransform.sizeDelta = new Vector2(gw, FooterH);

            RectInt pouch = inv.ProtectedArea;
            cells = new Image[size.x * size.y];
            for (int y = 0; y < size.y; y++)
                for (int x = 0; x < size.x; x++)
                    cells[y * size.x + x] = InventoryUIKit.Box(gridRect, "Cell", BaseColor(x, y), new Vector2(x * step, -y * step), new Vector2(cellSize, cellSize));

            bool hasPouch = pouch.width > 0 && pouch.height > 0;
            pouchCaption.text = hasPouch ? "Золотая рамка — защищённый подсумок (не теряется при гибели)" : string.Empty;
            if (hasPouch) BuildPouchFrame(pouch, step);
        }

        // Рамка лежит в зазорах вокруг клеток подсумка, поэтому предметы её не закрывают.
        void BuildPouchFrame(RectInt a, float step)
        {
            float l = a.x * step - EdgeThickness, t = a.y * step - EdgeThickness;
            float r = (a.x + a.width) * step - spacing, b = (a.y + a.height) * step - spacing;
            float w = r - l + EdgeThickness, h = b - t + EdgeThickness;
            AddEdge(new Vector2(l, -t), new Vector2(w, EdgeThickness));
            AddEdge(new Vector2(l, -b), new Vector2(w, EdgeThickness));
            AddEdge(new Vector2(l, -t), new Vector2(EdgeThickness, h));
            AddEdge(new Vector2(r, -t), new Vector2(EdgeThickness, h));
        }

        void AddEdge(Vector2 pos, Vector2 size) =>
            pouchEdges.Add(InventoryUIKit.Box(gridRect, "PouchEdge", Gold, pos, size).gameObject);

        Color BaseColor(int x, int y) => inv.ProtectedArea.Contains(new Vector2Int(x, y)) ? CellPouch : CellNormal;

        // ------------------------------------------------------------------ содержимое

        void Rebuild()
        {
            if (inv == null) return;
            var list = inv.Placements;
            for (int i = 0; i < list.Count; i++)
            {
                if (i >= views.Count) views.Add(InventoryItemView.Create(gridRect));
                var v = views[i];
                v.gameObject.SetActive(true);
                v.Placement = list[i];
                v.Show(list[i].Item, list[i].Rotated, Step, spacing);
                v.PlaceAt(list[i].Origin, Step);
                v.SetState(list[i] == dimmed ? ItemViewState.Dimmed : ItemViewState.Normal);
            }
            for (int i = list.Count; i < views.Count; i++) { views[i].Placement = null; views[i].gameObject.SetActive(false); }
            footer.text = $"Вес: {inv.TotalWeight:0.0} кг      Стоимость: {inv.TotalValue}";
        }

        /// <summary>Затемняет вид переносимого предмета в исходной сетке; null — вернуть как было.</summary>
        public void SetDimmed(InventoryPlacement placement)
        {
            dimmed = placement;
            foreach (var v in views)
                if (v.gameObject.activeSelf) v.SetState(v.Placement == dimmed && dimmed != null ? ItemViewState.Dimmed : ItemViewState.Normal);
        }

        // ------------------------------------------------------------------ точка → клетка

        public bool ContainsScreenPoint(Vector2 screen) =>
            panel != null && panel.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(panel, screen, null);

        Vector2 ToCell(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(gridRect, screen, null, out Vector2 local);
            return new Vector2(local.x / Step, -local.y / Step);
        }

        /// <summary>Левая верхняя клетка предмета такого размера, если держать его центром над точкой.</summary>
        public Vector2Int OriginFor(Vector2 screen, Vector2Int footprint)
        {
            Vector2 c = ToCell(screen);
            return new Vector2Int(Mathf.FloorToInt(c.x - footprint.x * 0.5f + 0.5f), Mathf.FloorToInt(c.y - footprint.y * 0.5f + 0.5f));
        }

        public InventoryPlacement PlacementAt(Vector2 screen)
        {
            if (inv == null) return null;
            Vector2 c = ToCell(screen);
            var cell = new Vector2Int(Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y));
            foreach (var p in inv.Placements)
                if (p.Rect.Contains(cell)) return p;
            return null;
        }

        // ------------------------------------------------------------------ подсветка

        public void ShowPreview(Vector2Int origin, Vector2Int footprint, bool fits)
        {
            ClearPreview();
            Vector2Int size = inv.GridSize;
            for (int y = origin.y; y < origin.y + footprint.y; y++)
                for (int x = origin.x; x < origin.x + footprint.x; x++)
                {
                    if (x < 0 || y < 0 || x >= size.x || y >= size.y) continue;
                    int i = y * size.x + x;
                    cells[i].color = fits ? PreviewOk : PreviewBad;
                    previewed.Add(i);
                }
        }

        public void ClearPreview()
        {
            if (previewed.Count == 0) return;
            int w = inv.GridSize.x;
            foreach (int i in previewed) cells[i].color = BaseColor(i % w, i / w);
            previewed.Clear();
        }
    }
}
