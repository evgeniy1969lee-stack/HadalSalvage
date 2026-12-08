using System;
using System.Collections.Generic;
using Hadal.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hadal.UI
{
    /// <summary>
    /// Список клавиш из <see cref="InputRebindRegistry"/> с интерактивным переназначением (New Input System Rebinding).
    /// Клик/A по строке ждёт новую клавишу клавиатуры, Esc отменяет. Если клавиша уже занята — действия меняются
    /// местами, чтобы ни одно не осталось без клавиши. Всё сохраняется в PlayerPrefs сразу после назначения.
    /// Не MonoBehaviour: живёт внутри <see cref="SettingsMenuUI"/>, который зовёт <see cref="Tick"/> каждый кадр.
    /// </summary>
    public sealed class KeyRebindPanel
    {
        sealed class Row
        {
            public InputRebindRegistry.Entry Entry;
            public GameObject Root;
            public TMP_Text Label, Value;
            public Button Button;
        }

        readonly RectTransform content, viewport;
        readonly List<Row> rows = new List<Row>();
        readonly Action<string> status;
        InputActionRebindingExtensions.RebindingOperation op;
        bool dirty = true;

        public bool IsRebinding => op != null;
        public Selectable First => rows.Count > 0 ? rows[0].Button : null;

        public KeyRebindPanel(Transform parent, float height, Action<string> status)
        {
            this.status = status;
            content = MenuUIKit.ScrollList(parent, "KeyScroll", height, 6f, new Color(0f, 0.08f, 0.05f, 0.6f), out viewport);
            InputRebindRegistry.Changed += MarkDirty;
        }

        public void Dispose()
        {
            InputRebindRegistry.Changed -= MarkDirty;
            Cancel();
        }

        void MarkDirty() => dirty = true;

        public void Tick()
        {
            if (dirty && op == null) Rebuild();
            if (op != null) MenuStack.BackBlockedUntilFrame = Time.frameCount + 1;
            ScrollToSelected();
        }

        public void Cancel()
        {
            op?.Cancel();
        }

        public void ResetAll()
        {
            Cancel();
            InputRebindRegistry.ResetAll();
            status("Клавиши сброшены к стандартным.");
        }

        void Rebuild()
        {
            dirty = false;
            IReadOnlyList<InputRebindRegistry.Entry> entries = InputRebindRegistry.Entries;
            while (rows.Count < entries.Count) rows.Add(CreateRow(rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < entries.Count;
                rows[i].Root.SetActive(used);
                if (!used) continue;
                rows[i].Entry = entries[i];
                rows[i].Label.text = entries[i].Label;
                rows[i].Value.text = entries[i].Display;
            }
            if (entries.Count == 0) status("Нет клавиш для переназначения: на сцене нет игрока.");
        }

        Row CreateRow(int index)
        {
            var row = new Row();
            var h = MenuUIKit.Row(content, "Key_" + index, 40f);
            row.Root = h.gameObject;
            row.Label = MenuUIKit.Text(h.transform, string.Empty, 22, MenuUIKit.PhosphorDim);
            row.Button = MenuUIKit.Button(h.transform, string.Empty, 230f, 40f, () => StartRebind(row), 20);
            row.Value = row.Button.GetComponentInChildren<TMP_Text>();
            return row;
        }

        void StartRebind(Row row)
        {
            // Enter/Пробел, которым завершили прошлое назначение, тот же кадр снова «нажимает» кнопку — игнорируем.
            if (op != null || MenuStack.BackBlocked || row.Entry == null) return;
            InputRebindRegistry.Entry entry = row.Entry;
            InputAction action = entry.Action;
            string oldPath = entry.Path;
            bool wasEnabled = action.enabled;
            action.Disable();   // активное действие переназначать нельзя
            row.Value.text = "> нажмите клавишу <";
            status("Esc — отмена.");

            op = action.PerformInteractiveRebinding(entry.BindingIndex)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.08f)
                .OnComplete(_ => Finish(entry, oldPath, wasEnabled, true))
                .OnCancel(_ => Finish(entry, oldPath, wasEnabled, false))
                .Start();
        }

        void Finish(InputRebindRegistry.Entry entry, string oldPath, bool wasEnabled, bool completed)
        {
            op?.Dispose();
            op = null;
            MenuStack.BackBlockedUntilFrame = Time.frameCount + 1;
            if (wasEnabled) entry.Action.Enable();

            if (!completed) status("Отменено.");
            else
            {
                string newPath = entry.Path;
                InputRebindRegistry.Entry other = InputRebindRegistry.FindConflict(entry, newPath);
                if (other != null)
                {
                    other.Action.ApplyBindingOverride(other.BindingIndex, oldPath);
                    status($"«{entry.Display}» была у «{other.Label}» — поменяли местами (теперь там {other.Display}).");
                }
                else status($"«{entry.Label}» → {entry.Display}");
            }
            InputRebindRegistry.Save();
            dirty = true;
        }

        void ScrollToSelected() => MenuUIKit.ScrollToSelected(content, viewport);
    }
}
