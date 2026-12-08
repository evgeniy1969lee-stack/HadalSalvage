using System;
using System.Collections.Generic;
using Hadal.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Hadal.UI
{
    /// <summary>Экран в стеке меню (пауза, настройки, терминал).</summary>
    public interface IMenuScreen
    {
        /// <summary>Что выделить при показе экрана и когда экран сверху снова становится верхним.</summary>
        GameObject DefaultSelection { get; }

        /// <summary>Esc / B геймпада, когда этот экран сверху.</summary>
        void OnBack();

        /// <summary>Экран под другим: выключить ему клики и навигацию, чтобы фокус не убегал из верхнего окна.</summary>
        void SetInteractable(bool value);
    }

    /// <summary>
    /// Стек экранов меню: ввод получает только верхний, «Назад» снимает его и возвращает фокус нижнему. Пока стек не пуст,
    /// игровой ввод выключен и курсор свободен; с последним экраном ввод возвращается. Вместо булевых флагов
    /// (is_paused / in_settings / confirm_open), которые ломаются на третьем окне.
    /// </summary>
    public static class MenuStack
    {
        static readonly List<IMenuScreen> stack = new List<IMenuScreen>();
        static PlayerInputReader input;
        static int lastBackFrame = -1;

        public static int Count => stack.Count;
        public static IMenuScreen Top => stack.Count > 0 ? stack[stack.Count - 1] : null;

        /// <summary>Кадр последнего открытия/закрытия: Esc, закрывший окно, не должен в тот же кадр открыть паузу.</summary>
        public static int LastChangeFrame { get; private set; } = -1;

        /// <summary>Esc сейчас занят другим (ждём клавишу для переназначения) — «Назад» и пауза его не трогают.</summary>
        public static int BackBlockedUntilFrame { get; set; } = -1;
        public static bool BackBlocked => Time.frameCount <= BackBlockedUntilFrame;

        public static event Action<bool> AnyOpenChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            stack.Clear();
            input = null;
            lastBackFrame = LastChangeFrame = BackBlockedUntilFrame = -1;
            AnyOpenChanged = null;
        }

        public static bool Contains(IMenuScreen screen) => stack.Contains(screen);

        public static void Push(IMenuScreen screen)
        {
            if (screen == null || stack.Contains(screen)) return;
            Top?.SetInteractable(false);
            stack.Add(screen);
            screen.SetInteractable(true);
            LastChangeFrame = Time.frameCount;
            if (stack.Count == 1) SetGameplayInput(false);
            Focus(screen);
        }

        public static void Remove(IMenuScreen screen)
        {
            int index = stack.IndexOf(screen);
            if (index < 0) return;
            bool wasTop = index == stack.Count - 1;
            stack.RemoveAt(index);
            LastChangeFrame = Time.frameCount;
            if (stack.Count == 0) { SetGameplayInput(true); return; }
            if (wasTop)
            {
                Top.SetInteractable(true);
                Focus(Top);
            }
        }

        /// <summary>«Назад» для верхнего экрана; не больше одного раза за кадр. false — нечего закрывать или Esc занят.</summary>
        public static bool TryBack()
        {
            if (BackBlocked || Top == null || lastBackFrame == Time.frameCount) return false;
            lastBackFrame = Time.frameCount;
            Top.OnBack();
            return true;
        }

        public static void Focus(IMenuScreen screen)
        {
            EventSystem es = EventSystem.current;
            if (es != null && screen?.DefaultSelection != null) es.SetSelectedGameObject(screen.DefaultSelection);
        }

        /// <summary>
        /// Зовётся верхним экраном каждый кадр: если мышь кликнула в пустоту и выделение пропало, геймпаду не за что
        /// зацепиться — возвращаем выделение на экран.
        /// </summary>
        public static void KeepFocus(IMenuScreen screen)
        {
            EventSystem es = EventSystem.current;
            if (es == null || Top != screen) return;
            GameObject selected = es.currentSelectedGameObject;
            if (selected == null || !selected.activeInHierarchy) Focus(screen);
        }

        static void SetGameplayInput(bool enabled)
        {
            if (input == null) input = UnityEngine.Object.FindFirstObjectByType<PlayerInputReader>();
            if (input != null)
            {
                input.SetInputEnabled(enabled);
                input.SetCursorFree(!enabled);
            }
            else if (!enabled)
            {
                // Без игрока (будущее главное меню) курсор только освобождаем, захватывать его некому.
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            AnyOpenChanged?.Invoke(!enabled);
        }
    }
}
