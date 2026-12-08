using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Сборка меню uGUI из кода (префабы руками не правим): холст 1920×1080 с масштабом 0.5, строки на
    /// Layout-группах (ничего не прибито к пикселям), кнопки/слайдеры/переключатели с навигацией для геймпада.
    /// Фокус (selected) отличается от наведения мышью (highlighted): янтарный против зелёного.
    /// </summary>
    public static class MenuUIKit
    {
        public static readonly Color Phosphor = new Color(0.45f, 1f, 0.62f, 1f);
        public static readonly Color PhosphorDim = new Color(0.3f, 0.7f, 0.45f, 0.85f);
        public static readonly Color Amber = new Color(1f, 0.76f, 0.3f, 1f);
        public static readonly Color Alarm = new Color(1f, 0.38f, 0.28f, 1f);
        // Окна — строго непрозрачные: в Linear-пространстве альфа 0.9 у тёмной панели на глаз даёт ~50% прозрачности.
        public static readonly Color Panel = new Color(0.01f, 0.05f, 0.04f, 1f);
        static readonly Color ControlBg = new Color(0.05f, 0.16f, 0.11f, 1f);

        static Sprite white;
        static Sprite White => white != null ? white : (white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));

        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>uGUI без EventSystem не кликается. Ставим его с модулем New Input System (Standalone при activeInputHandler=1 падает).</summary>
        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            UnityEngine.Object.DontDestroyOnLoad(go);
        }

        public static Image Fill(Transform parent, string name, Color color, float inset = 0f)
        {
            var img = InventoryUIKit.Box(parent, name, color, Vector2.zero, Vector2.zero);
            InventoryUIKit.Stretch(img.rectTransform, inset);
            return img;
        }

        /// <summary>Прямоугольник по центру родителя.</summary>
        public static Image CenteredPanel(Transform parent, string name, Vector2 size, Color color)
        {
            var img = InventoryUIKit.Box(parent, name, color, Vector2.zero, size);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            img.raycastTarget = true;   // клики не проходят сквозь окно в мир
            return img;
        }

        public static VerticalLayoutGroup Column(Transform parent, string name, float spacing, RectOffset padding = null)
        {
            var rt = InventoryUIKit.Node(parent, name);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset(0, 0, 0, 0);
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup Row(Transform parent, string name, float height, float spacing = 16f)
        {
            var rt = InventoryUIKit.Node(parent, name);
            Size(rt.gameObject, -1f, height);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            return h;
        }

        public static LayoutElement Size(GameObject go, float width, float height, float flexibleWidth = -1f)
        {
            if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
            if (width >= 0f) le.preferredWidth = le.minWidth = width;
            if (height >= 0f) le.preferredHeight = le.minHeight = height;
            le.flexibleWidth = flexibleWidth;
            return le;
        }

        public static Text Text(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, float width = -1f)
        {
            var t = InventoryUIKit.Label(parent, "Text", size, anchor, color, Vector2.zero, Vector2.zero);
            t.text = text;
            Glow(t);
            Size(t.gameObject, width, size + 10f, width < 0f ? 1f : -1f);
            return t;
        }

        /// <summary>Свечение люминофора: мягкий контур того же цвета.</summary>
        public static void Glow(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(t.color.r, t.color.g, t.color.b, 0.18f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        public static Button Button(Transform parent, string label, float width, float height, Action onClick, int fontSize = 24)
        {
            var rt = InventoryUIKit.Node(parent, "Button_" + label);
            Size(rt.gameObject, width, height);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = White; img.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.colors = Colors();
            var t = InventoryUIKit.Label(rt, "Label", fontSize, TextAnchor.MiddleCenter, Phosphor, Vector2.zero, Vector2.zero);
            InventoryUIKit.Stretch(t.rectTransform, 6f);
            t.text = label;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static Slider Slider(Transform parent, float min, float max, bool whole, float width)
        {
            var rt = InventoryUIKit.Node(parent, "Slider");
            Size(rt.gameObject, width, 30f);
            var bg = Fill(rt, "Background", ControlBg, 0f);
            bg.rectTransform.offsetMin = new Vector2(0f, 9f); bg.rectTransform.offsetMax = new Vector2(0f, -9f);

            var fillArea = InventoryUIKit.Node(rt, "FillArea");
            InventoryUIKit.Stretch(fillArea, 0f);
            fillArea.offsetMin = new Vector2(0f, 9f); fillArea.offsetMax = new Vector2(-12f, -9f);
            var fill = Fill(fillArea, "Fill", PhosphorDim, 0f);

            var handleArea = InventoryUIKit.Node(rt, "HandleArea");
            InventoryUIKit.Stretch(handleArea, 0f);
            handleArea.offsetMin = new Vector2(12f, 0f); handleArea.offsetMax = new Vector2(-12f, 0f);
            var handle = InventoryUIKit.Box(handleArea, "Handle", Color.white, Vector2.zero, new Vector2(24f, 0f));
            handle.sprite = White;
            handle.rectTransform.anchorMin = new Vector2(0f, 0f); handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            handle.raycastTarget = true;

            var s = rt.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.colors = HandleColors();
            s.minValue = min; s.maxValue = max; s.wholeNumbers = whole;
            return s;
        }

        public static Toggle Toggle(Transform parent, float size)
        {
            var rt = InventoryUIKit.Node(parent, "Toggle");
            Size(rt.gameObject, size, size);
            var bg = Fill(rt, "Background", Color.white, 0f);
            bg.sprite = White; bg.raycastTarget = true;
            var check = Fill(bg.transform, "Check", Phosphor, 7f);
            var t = rt.gameObject.AddComponent<Toggle>();
            t.targetGraphic = bg;
            t.graphic = check;
            t.colors = Colors();
            return t;
        }

        /// <summary>Наведение мышью — зелёный, фокус клавиатуры/геймпада — янтарный, чтобы было видно, где «курсор».</summary>
        static ColorBlock Colors()
        {
            ColorBlock c = ColorBlock.defaultColorBlock;
            c.normalColor = ControlBg;
            c.highlightedColor = new Color(0.12f, 0.38f, 0.24f, 1f);
            c.selectedColor = new Color(0.17f, 0.11f, 0.02f, 1f);   // тёмный янтарь: зелёный текст на нём читается
            c.pressedColor = Phosphor;
            c.disabledColor = new Color(0.08f, 0.1f, 0.09f, 0.6f);
            c.fadeDuration = 0.05f;
            return c;
        }

        /// <summary>Прокручиваемый вертикальный список: возвращает content (Column, растёт по содержимому), viewport — маска.</summary>
        public static RectTransform ScrollList(Transform parent, string name, float height, float spacing, Color background, out RectTransform viewport)
        {
            var scrollRt = InventoryUIKit.Node(parent, name);
            Size(scrollRt.gameObject, -1f, height, 1f);
            Fill(scrollRt, "Bg", background);
            viewport = InventoryUIKit.Node(scrollRt, "Viewport");
            InventoryUIKit.Stretch(viewport, 4f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var col = Column(viewport, "Content", spacing, new RectOffset(8, 8, 6, 6));
            var content = (RectTransform)col.transform;
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            return content;
        }

        /// <summary>Геймпад/стрелки ушли за край списка — докручиваем, чтобы выделенная строка была видна.</summary>
        public static void ScrollToSelected(RectTransform content, RectTransform viewport)
        {
            EventSystem es = EventSystem.current;
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            if (sel == null || !sel.transform.IsChildOf(content)) return;
            Transform t = sel.transform;
            while (t.parent != content) t = t.parent;   // строка — прямой ребёнок content
            var row = (RectTransform)t;
            float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
            float bottom = top + row.rect.height;
            float view = viewport.rect.height;
            Vector2 pos = content.anchoredPosition;
            if (top < pos.y) pos.y = top;
            else if (bottom > pos.y + view) pos.y = bottom - view;
            content.anchoredPosition = pos;
        }

        /// <summary>Ручка слайдера светлая (на тёмной дорожке), в фокусе — янтарная.</summary>
        static ColorBlock HandleColors()
        {
            ColorBlock c = Colors();
            c.normalColor = new Color(0.45f, 0.85f, 0.6f, 1f);
            c.highlightedColor = Phosphor;
            c.selectedColor = Amber;
            c.pressedColor = Color.white;
            return c;
        }

        /// <summary>Строки развёртки ЭЛТ поверх экрана: тайловая текстура 1×4 с одной тёмной строкой.</summary>
        public static RawImage Scanlines(Transform parent, float alpha)
        {
            var tex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            tex.SetPixels(new[] { new Color(0, 0, 0, alpha), Color.clear, Color.clear, new Color(0, 0, 0, alpha * 0.4f) });
            tex.Apply();
            var rt = InventoryUIKit.Node(parent, "Scanlines");
            InventoryUIKit.Stretch(rt, 0f);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.uvRect = new Rect(0f, 0f, 1f, 1080f / 4f);
            raw.raycastTarget = false;
            return raw;
        }
    }
}
