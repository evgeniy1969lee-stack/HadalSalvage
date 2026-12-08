using System;
using System.Collections.Generic;
using System.Globalization;
using HadalSalvage.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>Действие экономики над строкой: принять, купить, выбрать. message — для строки статуса.</summary>
    public delegate bool EntryAction(string id, out string message);

    /// <summary>
    /// Прокручиваемый список строк терминала с пулом (строки не пересоздаются при каждом изменении экономики).
    /// Строка — одна кнопка: заголовок и цена, описание, пометка состояния. Заголовки разделов не выделяются.
    /// Заполнение: <see cref="Begin"/> → <see cref="AddHeader"/>/<see cref="AddEntry"/> → <see cref="End"/>.
    /// </summary>
    public sealed class TerminalEntryList
    {
        sealed class EntryRow
        {
            public Button Button;
            public TMP_Text Title, Price, Details, Note;
            public Action OnClick;
        }

        readonly RectTransform content, viewport;
        readonly List<EntryRow> entries = new List<EntryRow>();
        readonly List<TMP_Text> headers = new List<TMP_Text>();
        int usedEntries, usedHeaders, sibling;

        public Selectable First { get; private set; }

        public TerminalEntryList(Transform parent, float height)
        {
            content = MenuUIKit.ScrollList(parent, "EntryScroll", height, 10f, new Color(0f, 0.06f, 0.03f, 0.5f), out viewport);
        }

        public void Begin()
        {
            usedEntries = usedHeaders = sibling = 0;
            First = null;
        }

        public void AddHeader(string text)
        {
            if (usedHeaders == headers.Count)
            {
                TMP_Text t = MenuUIKit.Text(content, string.Empty, 22, MenuUIKit.Amber);
                headers.Add(t);
            }
            TMP_Text h = headers[usedHeaders++];
            h.text = text;
            h.gameObject.SetActive(true);
            h.transform.SetSiblingIndex(sibling++);
        }

        public void AddEntry(in EconomyEntry e, string price, bool affordable, string stateText, Color stateColor, Action onClick)
        {
            if (usedEntries == entries.Count) entries.Add(CreateRow(entries.Count));
            EntryRow row = entries[usedEntries++];
            row.Title.text = (e.State == EconomyEntryState.Active ? "» " : "  ") + e.Title;
            row.Price.text = price;
            row.Price.color = affordable ? MenuUIKit.Phosphor : MenuUIKit.Amber;
            row.Details.text = e.Details ?? string.Empty;
            row.Note.text = stateText;
            row.Note.color = stateColor;
            row.OnClick = onClick;
            row.Button.gameObject.SetActive(true);
            row.Button.transform.SetSiblingIndex(sibling++);
            if (First == null) First = row.Button;
        }

        public void End()
        {
            for (int i = usedEntries; i < entries.Count; i++) entries[i].Button.gameObject.SetActive(false);
            for (int i = usedHeaders; i < headers.Count; i++) headers[i].gameObject.SetActive(false);
        }

        /// <summary>«12 500» — разряды пробелом.</summary>
        public static string Money(int value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ');

        public void ScrollToTop() => content.anchoredPosition = Vector2.zero;

        public void Tick() => MenuUIKit.ScrollToSelected(content, viewport);

        EntryRow CreateRow(int index)
        {
            var row = new EntryRow();
            row.Button = MenuUIKit.Button(content, string.Empty, -1f, 126f, () => row.OnClick?.Invoke());
            row.Button.name = "Entry_" + index;
            Transform rt = row.Button.transform;
            UnityEngine.Object.Destroy(rt.Find("Label").gameObject);   // вместо одной подписи — своя раскладка

            var col = MenuUIKit.Column(rt, "Lines", 2f, new RectOffset(16, 16, 8, 8));
            InventoryUIKit.Stretch((RectTransform)col.transform, 0f);
            var top = MenuUIKit.Row(col.transform, "Top", 32f);
            row.Title = MenuUIKit.Text(top.transform, string.Empty, 24, MenuUIKit.Phosphor);
            row.Price = MenuUIKit.Text(top.transform, string.Empty, 24, MenuUIKit.Phosphor, TextAnchor.MiddleRight, 220f);
            row.Details = MenuUIKit.Text(col.transform, string.Empty, 22, MenuUIKit.PhosphorDim);
            row.Note = MenuUIKit.Text(col.transform, string.Empty, 21, MenuUIKit.PhosphorDim);
            return row;
        }
    }
}
