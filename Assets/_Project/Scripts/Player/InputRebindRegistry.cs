using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Player
{
    /// <summary>
    /// Общий список клавиш, которые игрок может переназначить. Наши действия собираются в коде у каждого инструмента,
    /// поэтому каждый владелец регистрирует своё действие в Awake (<see cref="Register"/>) и снимает в OnDestroy.
    /// Переназначаются только клавиатурные привязки; геймпад и кнопки мыши (огонь на ЛКМ) остаются как есть.
    /// Переопределения хранятся в PlayerPrefs (<see cref="PrefsKey"/>) строками «Действие/индекс → путь» и
    /// накладываются при регистрации, так что новый экземпляр игрока сразу получает раскладку игрока.
    /// </summary>
    public static class InputRebindRegistry
    {
        public const string PrefsKey = "hadal.bindings";

        public sealed class Entry
        {
            public string Key;          // "Interact/0" — ключ сохранения
            public string Label;        // «Взаимодействие», «Движение: вперёд»
            public InputAction Action;
            public int BindingIndex;

            public string Path => Action.bindings[BindingIndex].effectivePath;
            /// <summary>
            /// Имя физической клавиши латиницей («W», «Left Shift»), независимо от раскладки ОС: GetBindingDisplayString
            /// на русской раскладке показал бы «Ц» вместо W, а все подсказки игры пишутся латиницей.
            /// </summary>
            public string Display => InputControlPath.ToHumanReadableString(Path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        }

        static readonly List<Entry> entries = new List<Entry>();
        static Dictionary<string, string> saved;

        public static IReadOnlyList<Entry> Entries => entries;

        /// <summary>Список или назначения изменились (регистрация, переназначение, сброс).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            entries.Clear();
            saved = null;
            Changed = null;
        }

        /// <summary>
        /// Регистрирует клавиатурные привязки действия. Для составных (WASD) <paramref name="partLabels"/> подписывают
        /// части по порядку: «вперёд», «назад»...; иначе берётся имя части.
        /// </summary>
        public static void Register(InputAction action, string label, params string[] partLabels)
        {
            if (action == null) return;
            Unregister(action);
            int part = 0, plain = 0;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite || !IsKeyboard(b.path)) continue;
                string text;
                if (b.isPartOfComposite)
                    text = label + ": " + (part < partLabels.Length ? partLabels[part] : b.name);
                else
                    text = plain == 0 ? label : label + " (доп.)";
                if (b.isPartOfComposite) part++; else plain++;

                var entry = new Entry { Key = action.name + "/" + i, Label = text, Action = action, BindingIndex = i };
                if (Saved.TryGetValue(entry.Key, out string path)) action.ApplyBindingOverride(i, path);
                entries.Add(entry);
            }
            Changed?.Invoke();
        }

        public static void Unregister(InputAction action)
        {
            if (entries.RemoveAll(e => e.Action == action) > 0) Changed?.Invoke();
        }

        /// <summary>Другая запись с той же клавишей (для обмена местами при переназначении).</summary>
        public static Entry FindConflict(Entry self, string path)
        {
            foreach (Entry e in entries)
                if (e != self && string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        /// <summary>Записывает текущие переопределения всех зарегистрированных действий в PlayerPrefs.</summary>
        public static void Save()
        {
            Dictionary<string, string> map = Saved;
            foreach (Entry e in entries)
            {
                string over = e.Action.bindings[e.BindingIndex].overridePath;
                if (string.IsNullOrEmpty(over)) map.Remove(e.Key); else map[e.Key] = over;
            }
            var sb = new StringBuilder();
            foreach (KeyValuePair<string, string> kv in map) sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\n');
            PlayerPrefs.SetString(PrefsKey, sb.ToString());
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Возвращает раскладку по умолчанию и стирает сохранение.</summary>
        public static void ResetAll()
        {
            foreach (Entry e in entries) e.Action.RemoveBindingOverride(e.BindingIndex);
            Saved.Clear();
            Save();
        }

        static Dictionary<string, string> Saved
        {
            get
            {
                if (saved != null) return saved;
                saved = new Dictionary<string, string>();
                foreach (string line in PlayerPrefs.GetString(PrefsKey, string.Empty).Split('\n'))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) saved[line.Substring(0, eq)] = line.Substring(eq + 1);
                }
                return saved;
            }
        }

        static bool IsKeyboard(string path) => path != null && path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase);
    }
}
