using System;
using Hadal.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Tools
{
    /// <summary>Инструменты, делящие ЛКМ: гарпун, плазменный резак, ремкомплект скафандра (заплатка), поднятый сонар.</summary>
    public enum ToolSlot { Harpoon, Cutter, Patch, Sonar }

    /// <summary>
    /// Арбитр ЛКМ-инструментов. 1 — гарпун, 2 — резак, 3 — заплатка, колесо мыши / D-pad ←→ — по кругу. Сонар (Q) не
    /// заменяет основной инструмент, а «перекрывает» его, пока рука поднята; выбор основного инструмента опускает руку.
    /// Заодно считает общий флаг <see cref="CanAct"/> (курсор захвачен, не в шкафчике, ввод включён), чтобы клик,
    /// возвращающий захват курсора, не стрелял. Выполняется раньше инструментов.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ToolSelector : MonoBehaviour
    {
        [SerializeField] PlayerInputReader input;

        public static ToolSlot Primary { get; private set; } = ToolSlot.Harpoon;
        public static bool SonarRaised { get; private set; }
        public static ToolSlot Active => SonarRaised ? ToolSlot.Sonar : Primary;
        /// <summary>Игрок может действовать инструментами в этом кадре.</summary>
        public static bool CanAct { get; private set; }

        public static event Action<ToolSlot> ActiveChanged;

        public static bool IsActive(ToolSlot slot) => Active == slot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Primary = ToolSlot.Harpoon;
            SonarRaised = false;
            CanAct = false;
            ActiveChanged = null;
        }

        InputAction selectHarpoon, selectCutter, selectPatch, scroll, cycleNext, cyclePrev;
        bool cursorWasLocked;

        public static void SetSonarRaised(bool raised)
        {
            if (SonarRaised == raised) return;
            SonarRaised = raised;
            ActiveChanged?.Invoke(Active);
        }

        public static void SelectPrimary(ToolSlot slot)
        {
            if (slot == ToolSlot.Sonar) return;
            bool changed = Primary != slot || SonarRaised;
            Primary = slot;
            SonarRaised = false;
            if (changed) ActiveChanged?.Invoke(Active);
        }

        void Awake()
        {
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            selectHarpoon = new InputAction("SelectHarpoon", InputActionType.Button, "<Keyboard>/1");
            selectCutter = new InputAction("SelectCutter", InputActionType.Button, "<Keyboard>/2");
            selectPatch = new InputAction("SelectPatch", InputActionType.Button, "<Keyboard>/3");
            scroll = new InputAction("CycleScroll", InputActionType.Value, "<Mouse>/scroll/y");
            cycleNext = new InputAction("CycleNext", InputActionType.Button, "<Gamepad>/dpad/right");
            cyclePrev = new InputAction("CyclePrev", InputActionType.Button, "<Gamepad>/dpad/left");
            InputRebindRegistry.Register(selectHarpoon, "Инструмент: гарпун");
            InputRebindRegistry.Register(selectCutter, "Инструмент: резак");
            InputRebindRegistry.Register(selectPatch, "Инструмент: заплатка");
        }

        void OnEnable()
        {
            selectHarpoon.Enable(); selectCutter.Enable(); selectPatch.Enable(); scroll.Enable(); cycleNext.Enable(); cyclePrev.Enable();
        }

        void OnDisable()
        {
            selectHarpoon.Disable(); selectCutter.Disable(); selectPatch.Disable(); scroll.Disable(); cycleNext.Disable(); cyclePrev.Disable();
            CanAct = false;
        }

        void OnDestroy()
        {
            InputRebindRegistry.Unregister(selectHarpoon); InputRebindRegistry.Unregister(selectCutter); InputRebindRegistry.Unregister(selectPatch);
            selectHarpoon?.Dispose(); selectCutter?.Dispose(); selectPatch?.Dispose(); scroll?.Dispose(); cycleNext?.Dispose(); cyclePrev?.Dispose();
        }

        void Update()
        {
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            CanAct = locked && cursorWasLocked && (input == null || input.InputEnabled) && !LockerHidable.PlayerIsHidden;
            cursorWasLocked = locked;

            if (LockerHidable.PlayerIsHidden) SetSonarRaised(false);
            if (!CanAct) return;

            float wheel = scroll.ReadValue<float>();
            if (selectHarpoon.WasPressedThisFrame()) SelectPrimary(ToolSlot.Harpoon);
            else if (selectCutter.WasPressedThisFrame()) SelectPrimary(ToolSlot.Cutter);
            else if (selectPatch.WasPressedThisFrame()) SelectPrimary(ToolSlot.Patch);
            else if (cycleNext.WasPressedThisFrame() || wheel < -0.1f) SelectPrimary(Step(1));
            else if (cyclePrev.WasPressedThisFrame() || wheel > 0.1f) SelectPrimary(Step(-1));
        }

        // Основные инструменты по кругу: гарпун → резак → заплатка.
        static ToolSlot Step(int dir) => (ToolSlot)(((int)Primary + dir + 3) % 3);
    }
}
